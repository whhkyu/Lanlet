using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Drawing;
[assembly: AssemblyTitle("Lanlet · 近传")]
[assembly: AssemblyProduct("Lanlet")]
[assembly: AssemblyDescription("Lanlet 近传 · Windows 局域网文件互传")]
[assembly: AssemblyVersion("1.1.0.0")]
namespace JinChuan
{
    sealed class Problem : Exception
    {
        public int Code;
        public Problem(int code, string msg) : base(msg)
        {
            Code = code;
        }
    }
    // One local listener per interface. Only clients on its IPv4 subnet may connect.
    class Link
    {
        public IPAddress Addr, Mask;
        public string Name;
        public int Rank;
        public bool Allows(IPAddress other)
        {
            if (IPAddress.IsLoopback(Addr))
                return IPAddress.IsLoopback(other);
            if (!Local(other))
                return false;
            byte[] x = Addr.GetAddressBytes(), y = other.GetAddressBytes(), mask = Mask.GetAddressBytes();
            for (int i = 0; i < 4; i++)
                if ((x[i] & mask[i]) != (y[i] & mask[i]))
                    return false;
            return true;
        }
        static bool Local(IPAddress ip)
        {
            var b = ip.GetAddressBytes();
            return b.Length == 4 && (b[0] == 10 || b[0] == 192 && b[1] == 168 ||
                                     b[0] == 172 && b[1] >= 16 && b[1] <= 31 || b[0] == 169 && b[1] == 254);
        }
        public static List<Link> Get()
        {
            var list = new List<Link>();
            list.Add(new Link { Addr = IPAddress.Loopback, Mask = IPAddress.Parse("255.0.0.0"),
                                Name = "本机", Rank = 1000 });
#if !TEST
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                try
                {
                    if (nic.OperationalStatus != OperationalStatus.Up ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;
                    var prop = nic.GetIPProperties();
                    bool gateway = prop.GatewayAddresses.Any(g => g.Address.AddressFamily ==
                                                                      AddressFamily.InterNetwork &&
                                                                  !g.Address.Equals(IPAddress.Any));
                    bool wifi = nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                    foreach (var uni in prop.UnicastAddresses)
                    {
                        IPAddress ip = uni.Address;
                        if (ip.AddressFamily != AddressFamily.InterNetwork || !Local(ip) ||
                            list.Any(l => l.Addr.Equals(ip)))
                            continue;
                        var mask = uni.IPv4Mask;
                        if (mask == null || mask.Equals(IPAddress.Any))
                            continue;
                        var rank = (wifi ? 40 : 0) + (gateway ? 80 : 0) +
                                   (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? 5 : 0);
                        if (Regex.IsMatch(nic.Description, "virtual|vmware|hyper-v|vpn|tun[0-9]|wintun",
                                          RegexOptions.IgnoreCase))
                            rank -= 90;
                        list.Add(new Link { Addr = ip, Mask = mask, Name = wifi ? "Wi-Fi" : nic.Name,
                                            Rank = rank });
                    }
                }
                catch (NetworkInformationException)
                {
                }
                catch (NotSupportedException)
                {
                }
#endif
            return list.OrderByDescending(x => x.Rank).ToList();
        }
    }
    // One HTTP request per TCP connection. Validate the authority before routing.
    sealed class Request
    {
        public Stream Net, Input;
        public string Method, Path, Peer;
        public bool Loop, HeadSent;
        public long Length;
        public Dictionary<string, string> Headers =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        public static JavaScriptSerializer Jsoner()
        {
            return new JavaScriptSerializer { MaxJsonLength = 8000000, RecursionLimit = 12 };
        }
        public string Get(string name)
        {
            string s;
            return Headers.TryGetValue(name, out s) ? s : "";
        }
        public Request(NetworkStream net, string peer, bool loop)
        {
            Net = net;
            Input = new BufferedStream(net, 32768);
            Peer = peer;
            Loop = loop;
        }
        public void Read(string authority, string alias, int port)
        {
            var b = new byte[24576];
            int n = 0;
            DateTime stop = DateTime.UtcNow.AddSeconds(14);
            for (;;)
            {
                if (n >= b.Length || DateTime.UtcNow > stop)
                    throw new Problem(400, "请求头过长或已超时");
                int x = Input.ReadByte();
                if (x < 0)
                    throw new EndOfStreamException();
                b[n++] = (byte)x;
                if (n >= 4 && x == 10 && b[n - 2] == 13 && b[n - 3] == 10 && b[n - 4] == 13)
                    break;
            }
            var lines =
                Encoding.ASCII.GetString(b, 0, n - 4).Split(new[] { "\r\n" }, StringSplitOptions.None);
            var start = lines[0].Split(' ');
            if (start.Length != 3 || !start[1].StartsWith("/") || start[2] != "HTTP/1.1")
                throw new Problem(400, "请求格式错误");
            Method = start[0];
            Path = start[1];
            if (Method != "GET" && Method != "POST" && Method != "HEAD")
                throw new Problem(405, "不支持此请求");
            for (int i = 1; i < lines.Length; i++)
            {
                int sep = lines[i].IndexOf(':');
                if (sep < 1)
                    throw new Problem(400, "请求格式错误");
                string key = lines[i].Substring(0, sep).Trim();
                if (Headers.ContainsKey(key))
                    throw new Problem(400, "请求头重复");
                Headers.Add(key, lines[i].Substring(sep + 1).Trim());
            }
            string actual = Get("Host");
            if (port == 80 && actual.EndsWith(":80", StringComparison.Ordinal))
                actual = actual.Substring(0, actual.Length - 3);
            if (!String.Equals(actual, authority, StringComparison.OrdinalIgnoreCase) &&
                (String.IsNullOrEmpty(alias) ||
                 !String.Equals(actual, alias, StringComparison.OrdinalIgnoreCase)))
                throw new Problem(403, "请使用屏幕上显示的地址");
            if (Get("Origin") != "" &&
                !String.Equals(Get("Origin"), "http://" + actual, StringComparison.OrdinalIgnoreCase))
                throw new Problem(403, "请在本页面操作");
            if (Get("Transfer-Encoding") != "" ||
                (Get("Content-Length") != "" &&
                 (!long.TryParse(Get("Content-Length"), out Length) || Length < 0)))
                throw new Problem(400, "无效的文件长度");
            if (Length > Hub.Chunk)
                throw new Problem(413, "分块过大");
            if (Get("Expect").Equals("100-continue", StringComparison.OrdinalIgnoreCase))
                Raw("HTTP/1.1 100 Continue\r\n\r\n");
        }
        public Dictionary<string, object> Data()
        {
            if (Length > 8192)
                throw new Problem(413, "参数过长");
            if (Length == 0)
                return new Dictionary<string, object>();
            byte[] b = new byte[Length];
            int n = 0;
            while (n < b.Length)
            {
                int len = Input.Read(b, n, b.Length - n);
                if (len < 1)
                    throw new EndOfStreamException();
                n += len;
            }
            try
            {
                var d = Jsoner().Deserialize<Dictionary<string, object>>(Utf8.GetString(b));
                if (d != null)
                    return d;
            }
            catch (Exception)
            {
            }
            throw new Problem(400, "无效参数");
        }
        void Raw(string s)
        {
            byte[] b = Encoding.ASCII.GetBytes(s);
            Net.Write(b, 0, b.Length);
        }
        public void Start(int code, string type, long size, string extra)
        {
            if (HeadSent)
                return;
            HeadSent = true;
            string status = code == 200   ? "OK"
                            : code == 206 ? "Partial Content"
                            : code == 401 ? "Unauthorized"
                            : code == 404 ? "Not Found"
                                          : "Error";
            Raw("HTTP/1.1 " + code + " " + status + "\r\nConnection: close\r\nContent-Type: " + type +
                "\r\nContent-Length: " + size +
                "\r\nX-Content-Type-Options: nosniff\r\nCache-Control: private, no-store\r\nReferrer-Policy: no-referrer\r\nX-Frame-Options: DENY\r\nCross-Origin-Resource-Policy: same-origin\r\n" +
                "Content-Security-Policy: default-src 'self'; frame-ancestors 'none'; form-action 'self'; img-src 'self' data: blob:; style-src 'self' 'unsafe-inline'; object-src 'none'; base-uri 'none'\r\n" +
                extra + "\r\n");
        }
        public void Bytes(byte[] b, string type, int code, string extra)
        {
            Start(code, type, b.Length, extra);
            if (Method != "HEAD")
                Net.Write(b, 0, b.Length);
        }
        public void Json(object data, int code = 200, string extra = "")
        {
            Bytes(Utf8.GetBytes(Jsoner().Serialize(data)), "application/json; charset=utf-8", code, extra);
        }
        public void Error(int code, string message)
        {
            if (HeadSent)
                return;
            try
            {
                Json(new { error = message }, code);
            }
            catch (Exception)
            {
            }
        }
    }
    sealed class Member
    {
        public string Id, Key, Name, Kind;
        public bool Host;
        public DateTime Last;
    }
    sealed class Shared
    {
        public string Id, Owner, OwnerName, Title, Path;
        public long Size, When, Stamp;
    }
    sealed class Pending
    {
        public string Id, Owner, Name, Temp;
        public long Total, Offset;
        public int Busy;
        public DateTime Touched;
    }
    // Session state lives in memory. Completed files stay on disk after shutdown.
    sealed class Hub
    {
        public const int Chunk = 8 * 1024 * 1024;
        readonly object gate = new object();
        public readonly string Root;
        public int Port;
        readonly Dictionary<string, Member> members = new Dictionary<string, Member>();
        readonly Dictionary<string, Pending> pending = new Dictionary<string, Pending>();
        readonly List<Shared> files = new List<Shared>();
        readonly Dictionary<string, Queue<DateTime>> failures = new Dictionary<string, Queue<DateTime>>();
        readonly List<TcpListener> listeners = new List<TcpListener>();
        readonly List<Link> links = new List<Link>();
        readonly SemaphoreSlim slots = new SemaphoreSlim(48);
        readonly Dictionary<string, byte[]> assets = new Dictionary<string, byte[]>();
        readonly Member host =
            new Member { Key = Token(), Id = Token(), Name = "我的电脑", Host = true, Kind = "pc" };
        string invitation, pin;
        string Cookie
        {
            get {
                return "jc_" + Port;
            }
        }
        ShortLink mdns;
        Link primary;
        string Suffix
        {
            get {
                return Port == 80 ? "" : ":" + Port;
            }
        }
        string Alias(Link link)
        {
            string a = (link == primary && mdns != null) ? mdns.Name : null;
            return String.IsNullOrEmpty(a) ? null : a + Suffix;
        }
        public string Home
        {
            get {
                return "http://127.0.0.1" + Suffix + "/#host=" + host.Key;
            }
        }
        volatile bool stopped;
        public Action End = delegate { };
        public System.Threading.Timer Cleanup;
        static string Token()
        {
            byte[] b = new byte[18];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
            return Convert.ToBase64String(b).Replace('+', '-').Replace('/', '_');
        }
        void Codes()
        {
            invitation = Token();
            using (var rng = RandomNumberGenerator.Create())
            {
                byte[] b = new byte[4];
                uint x;
                do
                {
                    rng.GetBytes(b);
                    x = BitConverter.ToUInt32(b, 0);
                } while (x >= 4294000000u);
                pin = (x % 1000000).ToString("D6");
            }
            failures.Clear();
        }
        public Hub(string path)
        {
            Root = Path.GetFullPath(path);
            Codes();
            members[host.Key] = host;
            var asm = Assembly.GetExecutingAssembly();
            foreach (string key in new[] { "index.html", "app.js", "style.css", "qr.js", "logo.svg",
                                           "plane.svg", "empty.svg", "licenses.txt" })
            {
                using (var src = asm.GetManifestResourceStream(key)) using (var buf = new MemoryStream())
                {
                    if (src == null)
                        throw new Exception("缺少资源 " + key);
                    src.CopyTo(buf);
                    assets["/" + key] = buf.ToArray();
                }
            }
        }
        public void Start()
        {
            var all = Link.Get();
            for (int n = 0; n < 42; n++)
            {
#if TEST
                int candidate = 0;
#else
                int candidate = n == 0 ? 80 : n == 1 ? 81 : n == 2 ? 88 : 8965 + n - 3;
#endif
                try
                {
                    foreach (var item in all)
                    {
                        var srv = new TcpListener(item.Addr, candidate);
                        try
                        {
                            srv.ExclusiveAddressUse = true;
                            srv.Start(48);
                        }
                        catch (SocketException e)
                        {
                            srv.Stop();
                            if (item == all[0] || (all.Count > 1 && item == all[1]) ||
                                e.SocketErrorCode == SocketError.AddressAlreadyInUse)
                                throw;
                            continue;
                        }
                        listeners.Add(srv);
                        links.Add(item);
                    }
                    Port = ((IPEndPoint)listeners[0].LocalEndpoint).Port;
                    break;
                }
                catch (SocketException)
                {
                    foreach (var s in listeners)
                        s.Stop();
                    listeners.Clear();
                    links.Clear();
                }
            }
            if (links.Count == 0)
                throw new InvalidOperationException("无法启动本地服务，请检查网络和可用端口。");
            primary = links.FirstOrDefault(l => !IPAddress.IsLoopback(l.Addr));
            if (primary != null)
                mdns = new ShortLink(primary);
            for (int i = 0; i < links.Count; i++)
            {
                var link = links[i];
                var server = listeners[i];
                new Thread(() => Accept(server, link)) { IsBackground = true }.Start();
            }
            Cleanup = new System.Threading.Timer(
                _ =>
                {
                    try
                    {
                        Sweep();
                    }
                    catch
                    {
                    }
                },
                null, 30000, 30000);
        }
        void Accept(TcpListener server, Link link)
        {
            while (!stopped)
            {
                try
                {
                    TcpClient c = server.AcceptTcpClient();
                    var peer = ((IPEndPoint)c.Client.RemoteEndPoint).Address;
                    if (!link.Allows(peer) || !slots.Wait(0))
                    {
                        c.Close();
                        continue;
                    }
                    ThreadPool.QueueUserWorkItem(
                        _ =>
                        {
                            using (c)
                            try
                            {
                                c.ReceiveTimeout = 22000;
                                c.SendTimeout = 30000;
                                c.NoDelay = true;
                                using (var net = c.GetStream())
                                {
                                    var r =
                                        new Request(net, peer.ToString(), IPAddress.IsLoopback(link.Addr));
                                    try
                                    {
                                        r.Read(link.Addr + Suffix, Alias(link), Port);
                                        Handle(r);
                                    }
                                    catch (Problem e)
                                    {
                                        r.Error(e.Code, e.Message);
                                    }
                                    catch (UnauthorizedAccessException)
                                    {
                                        r.Error(403, "无法访问收件文件夹，请把程序放在可写的位置。");
                                    }
                                    catch (IOException)
                                    {
                                        r.Error(500, "读写中断，请检查网络和剩余空间。");
                                    }
                                    catch (Exception)
                                    {
                                        r.Error(500, "操作未完成，请重试。");
                                    }
                                }
                            }
                            catch (Exception)
                            {
                            }
                            finally
                            {
                                slots.Release();
                            }
                        });
                }
                catch (Exception)
                {
                    if (!stopped)
                        Thread.Sleep(80);
                }
            }
        }
        void Sweep()
        {
            lock (gate)
            {
                var now = DateTime.UtcNow;
                foreach (var entry in members.Values
                             .Where(m => !m.Host && now - m.Last > TimeSpan.FromHours(4))
                             .ToArray())
                    members.Remove(entry.Key);
                foreach (var p in pending.Values.Where(x => now - x.Touched > TimeSpan.FromMinutes(90))
                             .ToArray())
                    Drop(p);
            }
        }
        public void Shutdown()
        {
            stopped = true;
            foreach (var s in listeners)
                s.Stop();
            if (mdns != null)
                mdns.Dispose();
            if (Cleanup != null)
                Cleanup.Dispose();
            lock (gate)
            {
                foreach (var item in pending.Values.ToArray())
                    Drop(item);
            }
        }
        static string Str(Dictionary<string, object> dic, string field)
        {
            object x;
            return dic.TryGetValue(field, out x) ? Convert.ToString(x) : "";
        }
        static string Safe(string name, int max)
        {
            var s = Regex.Replace((name ?? "").Normalize(), @"[\p{Cc}\p{Cf}<>:""/\\|?*]", "_")
                        .Trim()
                        .TrimEnd(' ', '.');
            if (s.Length > max)
            {
                var ext = Path.GetExtension(s.Substring(Math.Max(0, s.Length - 20)));
                if (ext.Length > 16 || ext.Length >= max)
                    ext = "";
                int n = max - ext.Length;
                if (n > 0 && char.IsHighSurrogate(s[n - 1]))
                    n--;
                s = s.Substring(0, n).TrimEnd(' ', '.') + ext;
            }
            if (Regex.IsMatch(
                    s, @"^(?:CON|AUX|PRN|NUL|COM[0-9¹²³]|LPT[0-9¹²³]|CLOCK\$|CONIN\$|CONOUT\$)\s*(\.|$)",
                    RegexOptions.IgnoreCase))
                s = "_" + s;
            return s;
        }
        static string DeviceName(string s)
        {
            string name = Safe(s, 24);
            return name.Length == 0 ? "访客设备" : name;
        }
        void Join(Request r)
        {
            var data = r.Data();
            string code = Str(data, "code"), secret = Str(data, "secret");
            Member member;
            lock (gate)
            {
                if (r.Loop && secret == host.Key)
                    member = host;
                else
                {
                    if (secret != invitation)
                    {
                        Queue<DateTime> tries;
                        if (!failures.TryGetValue(r.Peer, out tries))
                            failures[r.Peer] = tries = new Queue<DateTime>();
                        var now = DateTime.UtcNow;
                        while (tries.Count > 0 && now - tries.Peek() > TimeSpan.FromMinutes(1))
                            tries.Dequeue();
                        if (tries.Count >= 6)
                            throw new Problem(429, "尝试次数较多，请稍等一分钟或重新扫码。");
                        if (code != pin)
                        {
                            tries.Enqueue(now);
                            throw new Problem(403, "连接码不正确或已失效，请查看主机上的新码。");
                        }
                        tries.Clear();
                    }
                    if (members.Count >= 100)
                        throw new Problem(429, "当前连接数已满，请让主机更换连接码。");
                    string kind = Str(data, "kind");
                    if (!new[] { "phone", "pc", "pad", "game" }.Contains(kind))
                        kind = "pc";
                    member = new Member { Key = Token(), Id = Token(), Name = DeviceName(Str(data, "name")),
                                          Kind = kind };
                    members[member.Key] = member;
                }
                member.Last = DateTime.UtcNow;
            }
            r.Json(new { ok = true }, 200,
                   "Set-Cookie: " + Cookie + "=" + member.Key + "; Path=/; HttpOnly; SameSite=Strict\r\n");
        }
        Member Auth(Request r)
        {
            string key = "";
            foreach (var t in r.Get("Cookie").Split(';'))
                if (t.Trim().StartsWith(Cookie + "=", StringComparison.Ordinal))
                    key = t.Trim().Substring(Cookie.Length + 1);
            Member m;
            lock (gate)
            {
                if (!members.TryGetValue(key, out m) || (m.Host && !r.Loop))
                    throw new Problem(401, "请重新连接主机");
                m.Last = DateTime.UtcNow;
            }
            return m;
        }
        long Free()
        {
            try
            {
                return new DriveInfo(Path.GetPathRoot(Root)).AvailableFreeSpace;
            }
            catch
            {
                return -1;
            }
        }
        long Capacity()
        {
            try
            {
                return new DriveInfo(Path.GetPathRoot(Root)).TotalSize;
            }
            catch
            {
                return -1;
            }
        }
        object State(Member me)
        {
            lock (gate)
            {
                var now = DateTime.UtcNow;
                var invites = links.Where(l => !IPAddress.IsLoopback(l.Addr))
                                  .Select(l => new { url = "http://" + l.Addr + Suffix, name = l.Name,
                                                     alias = Alias(l) })
                                  .ToList();
#if TEST
                invites.Add(new { url = "http://127.0.0.1:" + Port, name = "回环测试", alias = "jc.local" });
#endif
                return new {
                    me = new { id = me.Id, name = me.Name, host = me.Host, kind = me.Kind },
                    free = me.Host ? Free() : -1,
                    capacity = me.Host ? Capacity() : -1,
                    chunk = Chunk,
                    invite = me.Host ? new { code = pin, secret = invitation, urls = invites } : null,
                    members = members.Values.Where(x => now - x.Last < TimeSpan.FromSeconds(27))
                                  .OrderByDescending(x => x.Host)
                                  .Select(x => new { id = x.Id, name = x.Name, kind = x.Kind, host = x.Host })
                                  .ToArray(),
                    files = files
                                .Select(f => new { id = f.Id, name = f.Title, size = f.Size, time = f.When,
                                                   sender = f.OwnerName, mine = f.Owner == me.Id })
                                .ToArray()
                };
            }
        }
        public void EnsureRoot()
        {
            if (Root.Length > 205)
                throw new Problem(400, "文件夹路径太长，请将程序移到较短的路径。");
            Directory.CreateDirectory(Root);
            if ((File.GetAttributes(Root) & FileAttributes.ReparsePoint) != 0)
                throw new Problem(400, "收件目录不可使用链接。");
        }
        public void OpenFolder()
        {
            EnsureRoot();
#if !TEST
            Process.Start(
                new ProcessStartInfo("explorer.exe", "\"" + Root + "\"") { UseShellExecute = true });
#endif
        }
        void Begin(Request r, Member m, Dictionary<string, object> data)
        {
            long count;
            if (!long.TryParse(Str(data, "size"), out count) || count < 0 ||
                count > 8L * 1024 * 1024 * 1024 * 1024)
                throw new Problem(400, "不支持的文件大小");
            EnsureRoot();
            var name = Safe(Str(data, "name"), Math.Min(155, 240 - Root.Length));
            if (name.Length == 0)
                throw new Problem(400, "文件名无效");
            var p = new Pending { Id = Token(), Owner = m.Id, Name = name, Total = count,
                                  Touched = DateTime.UtcNow };
            lock (gate)
            {
                if (!members.ContainsKey(m.Key))
                    throw new Problem(401, "连接已失效");
                if (pending.Count >= 48 || pending.Values.Count(t => t.Owner == m.Id) >= 6 ||
                    files.Count >= 5000)
                    throw new Problem(429, "当前任务较多，请稍后再试。");
                long space = Free();
                if (space >= 0 &&
                    space - pending.Values.Sum(t => t.Total - t.Offset) - count < 128L * 1024 * 1024)
                    throw new Problem(507, "主机空间不足，需预留 128 MB。");
                p.Temp = Path.Combine(Root, ".jc-" + p.Id + ".part");
                using (File.Open(p.Temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {}
                pending[p.Id] = p;
            }
            r.Json(new { id = p.Id });
        }
        void Drop(Pending p)
        {
            pending.Remove(p.Id);
            try
            {
                File.Delete(p.Temp);
            }
            catch
            {
            }
        }
        Pending GetPending(string id, Member m)
        {
            Pending p;
            if (!pending.TryGetValue(id, out p) || p.Owner != m.Id)
                throw new Problem(404, "上传任务已失效，请重新选择文件。");
            return p;
        }
        void Part(Request r, Member m, string id, long at)
        {
            Pending p;
            lock (gate)
            {
                p = GetPending(id, m);
                if (p.Busy != 0)
                    throw new Problem(409, "上一分块正在写入");
                if (at != p.Offset || r.Length <= 0 || at > p.Total - r.Length)
                    throw new Problem(400, "传输进度不一致");
                p.Busy = 1;
                p.Touched = DateTime.UtcNow;
            }
            try
            {
                using (var dst = new FileStream(p.Temp, FileMode.Open, FileAccess.Write, FileShare.Delete,
                                                65536, FileOptions.SequentialScan))
                {
                    dst.Position = at;
                    long left = r.Length;
                    byte[] buf = new byte[65536];
                    while (left > 0)
                    {
                        int n = r.Input.Read(buf, 0, (int)Math.Min(left, buf.Length));
                        if (n <= 0)
                            throw new EndOfStreamException();
                        dst.Write(buf, 0, n);
                        left -= n;
                    }
                    dst.SetLength(at + r.Length);
                }
                lock (gate)
                {
                    GetPending(id, m);
                    p.Offset += r.Length;
                    p.Touched = DateTime.UtcNow;
                }
            }
            finally
            {
                lock (gate)
                {
                    p.Busy = 0;
                    if (!pending.ContainsKey(p.Id))
                        try
                        {
                            File.Delete(p.Temp);
                        }
                        catch
                        {
                        }
                }
            }
            r.Json(new { offset = at + r.Length });
        }
        void Finish(Request r, Member m, string id)
        {
            string title;
            lock (gate)
            {
                var done = files.FirstOrDefault(x => x.Id == id && x.Owner == m.Id);
                if (done != null)
                    title = done.Title;
                else
                {
                    var p = GetPending(id, m);
                    if (p.Busy != 0 || p.Offset != p.Total || new FileInfo(p.Temp).Length != p.Total)
                        throw new Problem(409, "文件上传尚未结束");
                    string path;
                    int n = 0;
                    do
                    {
                        title = n == 0 ? p.Name
                                       : Path.GetFileNameWithoutExtension(p.Name) + " (" + n + ")" +
                                             Path.GetExtension(p.Name);
                        path = Path.Combine(Root, title);
                        n++;
                    } while (File.Exists(path) || Directory.Exists(path));
                    File.Move(p.Temp, path);
                    pending.Remove(id);
                    files.Insert(0, new Shared {
                        Id = id, Path = path, Title = title,
                        When = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds,
                        Owner = m.Id, OwnerName = m.Name, Size = p.Total,
                        Stamp = File.GetLastWriteTimeUtc(path).Ticks
                    });
                }
            }
            r.Json(new { ok = true, name = title });
        }
        void Download(Request r, string id)
        {
            Shared f;
            FileStream src;
            lock (gate)
            {
                f = files.FirstOrDefault(t => t.Id == id);
                if (f == null)
                    throw new Problem(404, "文件已停止共享");
                var fi = new FileInfo(f.Path);
                if (!fi.Exists || fi.Length != f.Size || fi.LastWriteTimeUtc.Ticks != f.Stamp ||
                    (fi.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    files.Remove(f);
                    throw new Problem(404, "文件已被移动或修改");
                }
                src = new FileStream(f.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 131072,
                                     FileOptions.SequentialScan);
            }
            using (src)
            {
                long a = 0, b = f.Size - 1;
                int status = 200;
                string headers = "Content-Disposition: attachment; filename=\"download\"; filename*=UTF-8''" +
                                 Uri.EscapeDataString(f.Title).Replace("'", "%27") +
                                 "\r\nAccept-Ranges: bytes\r\n";
                var range = r.Get("Range");
                if (range != "")
                {
                    var match = Regex.Match(range, @"^bytes=(\d{0,16})-(\d{0,16})$");
                    string from = match.Groups[1].Value, to = match.Groups[2].Value;
                    if (!match.Success || (from == "" && to == ""))
                        throw new Problem(416, "范围无效");
                    if (from == "")
                        a = Math.Max(0, f.Size - long.Parse(to));
                    else
                    {
                        a = long.Parse(from);
                        if (to != "")
                            b = Math.Min(b, long.Parse(to));
                    }
                    if (a > b)
                    {
                        r.Start(416, "text/plain", 0, "Content-Range: bytes */" + f.Size + "\r\n");
                        return;
                    }
                    status = 206;
                    headers += "Content-Range: bytes " + a + "-" + b + "/" + f.Size + "\r\n";
                }
                long left = b - a + 1;
                r.Start(status, "application/octet-stream", left, headers);
                if (r.Method == "HEAD")
                    return;
                src.Position = a;
                var buf = new byte[131072];
                while (left > 0 && !stopped)
                {
                    int n = src.Read(buf, 0, (int)Math.Min(buf.Length, left));
                    if (n <= 0)
                        break;
                    r.Net.Write(buf, 0, n);
                    left -= n;
                }
            }
        }
        void Revoke(Member m)
        {
            members.Remove(m.Key);
            foreach (var p in pending.Values.Where(p => p.Owner == m.Id).ToArray())
                Drop(p);
        }
        void Handle(Request r)
        {
            bool post = r.Method == "POST";
            if (!post)
            {
                var path = r.Path == "/" ? "/index.html" : r.Path;
                byte[] asset;
                if (assets.TryGetValue(path, out asset))
                {
                    var ext = Path.GetExtension(path);
                    r.Bytes(asset,
                            (ext == ".js"     ? "application/javascript"
                             : ext == ".css"  ? "text/css"
                             : ext == ".html" ? "text/html"
                             : ext == ".svg"  ? "image/svg+xml"
                                              : "text/plain") +
                                "; charset=utf-8",
                            200, "");
                    return;
                }
                if (path.StartsWith("/file/"))
                {
                    DownloadAsMember(r, path.Substring(6));
                    return;
                }
            }
            if (r.Get("X-Jinchuan") != "1")
                throw new Problem(403, "请通过近传页面访问");
            if (post && r.Path == "/api/join")
            {
                Join(r);
                return;
            }
            Member m = Auth(r);
            if (!post && r.Path == "/api/state")
            {
                r.Json(State(m));
                return;
            }
            if (!post)
                throw new Problem(404, "页面不存在");
            var part = Regex.Match(r.Path, @"^/api/part/([a-zA-Z0-9_-]{24})/(\d{1,16})$");
            if (part.Success)
            {
                Part(r, m, part.Groups[1].Value, long.Parse(part.Groups[2].Value));
                return;
            }
            var data = r.Data();
            var id = Str(data, "id");
            if (r.Path == "/api/begin")
            {
                Begin(r, m, data);
                return;
            }
            if (r.Path == "/api/finish")
            {
                Finish(r, m, id);
                return;
            }
            if (r.Path == "/api/folder" && m.Host)
            {
                OpenFolder();
                r.Json(new { ok = true });
                return;
            }
            if (r.Path == "/api/stop" && m.Host)
            {
                r.Json(new { ok = true });
                End();
                return;
            }
            if (r.Path == "/api/offset")
            {
                long offset;
                lock (gate)
                {
                    offset = GetPending(id, m).Offset;
                }
                r.Json(new { offset = offset });
                return;
            }
            lock (gate)
            {
                switch (r.Path)
                {
                case "/api/name":
                    m.Name = DeviceName(Str(data, "name"));
                    break;
                case "/api/cancel":
                    if (pending.ContainsKey(id))
                        Drop(GetPending(id, m));
                    break;
                case "/api/remove":
                    var f = files.FirstOrDefault(t => t.Id == id);
                    if (f != null)
                    {
                        if (f.Owner != m.Id && !m.Host)
                            throw new Problem(403, "只能撤回自己发送的文件");
                        files.Remove(f);
                    }
                    break;
                case "/api/rekey":
                    if (!m.Host)
                        throw new Problem(403, "仅主机可更换连接码");
                    Codes();
                    foreach (var item in members.Values.Where(x => !x.Host).ToArray())
                        Revoke(item);
                    break;
                case "/api/leave":
                    if (!m.Host)
                        Revoke(m);
                    break;
                default:
                    throw new Problem(404, "操作不存在");
                }
            }
            r.Json(new { ok = true });
        }
        void DownloadAsMember(Request r, string id)
        {
            Auth(r);
            Download(r, id);
        }
    }
}
