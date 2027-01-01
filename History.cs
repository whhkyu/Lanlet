using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace JinChuan
{
    sealed partial class Hub
    {
        // Only the host can request a snapshot. Its opaque IDs never double as
        // download IDs, and no path from the browser is used for a file operation.
        const int PageSize = 100;
        readonly object historyGate = new object();
        Dictionary<string, Receipt> receipts;

        sealed class Receipt
        {
            public string Id, Path;
            public DiskInfo Info;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DiskInfo
        {
            public FileAttributes Attributes;
            public uint CreatedLow, CreatedHigh, AccessLow, AccessHigh, WrittenLow, WrittenHigh;
            public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;

            public long Size { get { return ((long)SizeHigh << 32) | SizeLow; } }
            public long Written { get { return ((long)WrittenHigh << 32) | WrittenLow; } }

            public bool SameFile(DiskInfo other)
            {
                return Volume == other.Volume && IndexLow == other.IndexLow &&
                       IndexHigh == other.IndexHigh && CreatedLow == other.CreatedLow &&
                       CreatedHigh == other.CreatedHigh && Written == other.Written && Size == other.Size;
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string name, int access, FileShare share,
            IntPtr security, FileMode mode, int flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle handle, out DiskInfo info);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetFileInformationByHandle(SafeFileHandle handle, int kind, ref int value, int size);

        static SafeFileHandle OpenEntry(string path, bool folder, bool deleting)
        {
            const int readAttributes = 0x80, deleteAccess = 0x10000;
            const int openReparsePoint = 0x00200000, backupSemantics = 0x02000000;
            // Keep both enclosing directories pinned until the file handle is closed.
            return CreateFileW(path, readAttributes | (deleting ? deleteAccess : 0),
                               deleting ? FileShare.Read : FileShare.ReadWrite, IntPtr.Zero, FileMode.Open,
                               openReparsePoint | (folder ? backupSemantics : 0), IntPtr.Zero);
        }
        static bool Regular(SafeFileHandle handle, bool folder, out DiskInfo info)
        {
            info = new DiskInfo();
            if (handle.IsInvalid || !GetFileInformationByHandle(handle, out info))
                return false;
            var skip = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System;
            return (info.Attributes & skip) == 0 &&
                   ((info.Attributes & FileAttributes.Directory) != 0) == folder &&
                   (folder || info.Links == 1);
        }
        static bool SessionFolder(string path)
        {
            string name = Path.GetFileName(path);
            DateTime stamp;
            return Regex.IsMatch(name, @"\A[0-9]{4}-[0-9]{2}-[0-9]{2}_[0-9]{6}_[a-f0-9]{4}\z") &&
                   DateTime.TryParseExact(name.Substring(0, 17), "yyyy-MM-dd_HHmmss",
                                          CultureInfo.InvariantCulture, DateTimeStyles.None, out stamp);
        }
        void ScanInbox()
        {
            var previous = receipts == null ? new Dictionary<string, Receipt>()
                                            : receipts.Values.ToDictionary(f => f.Path);
            var next = new Dictionary<string, Receipt>();
            var inbox = Path.GetDirectoryName(Root);
            if (!Directory.Exists(inbox))
            {
                receipts = next;
                return;
            }
            DiskInfo info;
            using (var parent = OpenEntry(inbox, true, false))
            {
                if (!Regular(parent, true, out info))
                    throw new Problem(409, "无法读取收件箱");
                foreach (var dir in Directory.EnumerateDirectories(inbox))
                {
                    if (!SessionFolder(dir)) continue;
                    using (var folder = OpenEntry(dir, true, false))
                    {
                        if (!Regular(folder, true, out info)) continue;
                        foreach (var path in Directory.EnumerateFiles(dir))
                        {
                            var name = Path.GetFileName(path);
                            if (name != name.TrimEnd(' ', '.') ||
                                (name.StartsWith(".jc-", StringComparison.OrdinalIgnoreCase) &&
                                 name.EndsWith(".part", StringComparison.OrdinalIgnoreCase))) continue;
                            using (var file = OpenEntry(path, false, false))
                            {
                                if (!Regular(file, false, out info)) continue;
                            }
                            Receipt old;
                            string id = previous.TryGetValue(path, out old) && old.Info.SameFile(info)
                                            ? old.Id : Token();
                            next.Add(id, new Receipt { Id = id, Path = path, Info = info });
                        }
                    }
                }
            }
            receipts = next;
        }
        object HistoryPage(string query, int page, bool refresh)
        {
            lock (historyGate)
            {
                if (refresh || receipts == null) ScanInbox();
                var matches = receipts.Values.Where(f =>
                    Path.GetFileName(f.Path).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderByDescending(f => f.Info.Written).ThenBy(f => f.Path, StringComparer.Ordinal).ToList();
                page = Math.Min(page, Math.Max(0, (matches.Count - 1) / PageSize));
                HashSet<string> live;
                lock (gate) live = new HashSet<string>(files.Select(f => f.Path));
                return new {
                    page, pageSize = PageSize, count = matches.Count, size = matches.Sum(f => f.Info.Size),
                    items = matches.Skip(page * PageSize).Take(PageSize).Select(f => new {
                        id = f.Id, name = Path.GetFileName(f.Path), size = f.Info.Size,
                        time = f.Info.Written / 10000 - 11644473600000L, shared = live.Contains(f.Path)
                    }).ToArray()
                };
            }
        }
        bool EraseReceipt(Receipt item)
        {
            var dir = Path.GetDirectoryName(item.Path);
            DiskInfo info;
            using (var parent = OpenEntry(Path.GetDirectoryName(Root), true, false))
            {
                if (!Regular(parent, true, out info)) return false;
                using (var folder = OpenEntry(dir, true, false))
                {
                    if (!Regular(folder, true, out info)) return false;
                    using (var file = OpenEntry(item.Path, false, true))
                    {
                        // Delete the verified handle, not whatever may later occupy this name.
                        if (!Regular(file, false, out info) || !item.Info.SameFile(info)) return false;
                        const int fileDispositionInfo = 4;
                        int delete = 1;
                        return SetFileInformationByHandle(file, fileDispositionInfo, ref delete, sizeof(int));
                    }
                }
            }
        }
        object DeleteHistory(string selection)
        {
            var ids = selection.Split(',');
            if (ids.Length > PageSize || ids.Any(id => !Regex.IsMatch(id, @"\A[A-Za-z0-9_-]{24}\z")) ||
                ids.Distinct().Count() != ids.Length)
                throw new Problem(400, "请选择要删除的文件");
            lock (historyGate)
            {
                if (receipts == null || ids.Any(id => !receipts.ContainsKey(id)))
                    throw new Problem(409, "文件列表已更新，请重新选择");
                var deleted = new List<string>();
                foreach (var id in ids)
                {
                    var item = receipts[id];
                    lock (gate)
                    {
                        if (!EraseReceipt(item)) continue;
                        files.RemoveAll(f => f.Path == item.Path);
                    }
                    receipts.Remove(id);
                    deleted.Add(id);
                }
                return new { deleted = deleted.ToArray(), failed = ids.Length - deleted.Count };
            }
        }
    }
}
