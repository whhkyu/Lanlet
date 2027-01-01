using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace JinChuan
{
    // Only the digest is persisted. Device names and IDs are labels, never credentials.
    internal sealed class TrustedDevice
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Kind { get; set; }
        public string Digest { get; set; }
        public long ExpiresUtc { get; set; }
    }

    // All changes are serialized by Hub.gate. Publish a new snapshot only after the
    // atomic replace succeeds, so a failed revocation cannot look successful.
    internal sealed class TrustStore
    {
        readonly string path;
        List<TrustedDevice> entries = new List<TrustedDevice>();
        public bool Unavailable { get; private set; }
        public const int Days = 90;

        public TrustStore(string directory)
        {
            try
            {
                if (directory == null)
                {
                    var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    if (String.IsNullOrEmpty(local)) throw new IOException();
                    directory = Path.Combine(local, "Lanlet");
                }
                path = Path.Combine(directory, "trusted-devices.json");
                if (!File.Exists(path)) return;
                if (new FileInfo(path).Length > 131072) throw new InvalidDataException();
                var saved = Request.Jsoner().Deserialize<List<TrustedDevice>>(File.ReadAllText(path));
                if (saved == null || saved.Count > 64 || saved.Any(d =>
                    d == null || String.IsNullOrEmpty(d.Id) || String.IsNullOrEmpty(d.Name) ||
                    String.IsNullOrEmpty(d.Digest) || d.Id.Length != 24 || d.Digest.Length != 44 ||
                    d.ExpiresUtc > DateTime.MaxValue.Ticks || d.ExpiresUtc <= 0 ||
                    !new[] { "pc", "pad", "phone", "game" }.Contains(d.Kind)))
                    throw new InvalidDataException();
                entries = saved;
            }
            catch (Exception)
            {
                // Malformed/unreadable settings must never grant access or block PIN pairing.
                Unavailable = true;
                entries.Clear();
            }
        }

        public IEnumerable<TrustedDevice> Active()
        {
            var now = DateTime.UtcNow.Ticks;
            return entries.Where(d => d.ExpiresUtc > now);
        }

        public TrustedDevice Find(string id) { return Active().FirstOrDefault(d => d.Id == id); }

        public TrustedDevice Match(string token)
        {
            if (token.Length != 48) return null;
            string digest = Hash(token);
            return Active().FirstOrDefault(d => d.Digest == digest);
        }

        static string Hash(string token)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(token)));
        }

        public void EnsureSpace()
        {
            if (Unavailable) throw new Problem(503, "无法读取信任列表，请检查主机的本地设置。");
            if (Active().Count() >= 64) throw new Problem(409, "信任列表已满，请先移除不再使用的设备。");
        }

        void Save(List<TrustedDevice> next)
        {
            if (Unavailable) throw new Problem(503, "无法读取信任列表。");
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(tmp, Request.Jsoner().Serialize(next), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
                entries = next;
            }
            catch (Exception)
            {
                throw new Problem(503, "无法保存信任列表，请检查主机是否有权写入设置文件夹。");
            }
            finally
            {
                try { File.Delete(tmp); } catch (IOException) {} catch (UnauthorizedAccessException) {}
            }
        }

        public void Add(string id, Member member)
        {
            EnsureSpace();
            var next = Active().ToList();
            next.Add(new TrustedDevice { Id = id, Name = member.Name, Kind = member.Kind,
                Digest = Hash(member.Proposal), ExpiresUtc = DateTime.UtcNow.AddDays(Days).Ticks });
            Save(next);
        }

        public void Rename(string id, string name)
        {
            var original = Find(id);
            if (original == null) throw new Problem(401, "信任期限已过");
            var next = Active().Where(d => d.Id != id).ToList();
            next.Add(new TrustedDevice { Id = id, Name = name, Kind = original.Kind,
                Digest = original.Digest, ExpiresUtc = original.ExpiresUtc });
            Save(next);
        }

        public void Remove(string id)
        {
            if (Find(id) == null) throw new Problem(404, "设备已被移除或信任期限已过");
            Save(Active().Where(d => d.Id != id).ToList());
        }
    }

    sealed partial class Hub
    {
        readonly TrustStore trusted;
        const string DeviceCookieName = "lanlet_device_v1";
        const int CookieLifetime = TrustStore.Days * 86400;
        static string ReadCookie(Request r, string name)
        {
            foreach (var part in r.Get("Cookie").Split(';'))
            {
                string pair = part.Trim();
                if (pair.StartsWith(name + "=", StringComparison.Ordinal))
                    return pair.Substring(name.Length + 1);
            }
            return "";
        }

        string SessionCookie(string key)
        {
            return "Set-Cookie: " + Cookie + "=" + key + "; Path=/; HttpOnly; SameSite=Strict" +
                   (key.Length == 0 ? "; Max-Age=0" : "") + "\r\n";
        }

        static string DeviceCookie(string token, int seconds)
        {
            // Only the two resume endpoints need the long-term cookie.
            return "Set-Cookie: " + DeviceCookieName + "=" + token +
                   "; Path=/api/resume; HttpOnly; SameSite=Strict; Max-Age=" + seconds + "\r\n";
        }

        static void RequireHost(Member m)
        {
            if (!m.Host) throw new Problem(403, "此操作只能在主机上完成");
        }

        // The member receives the proposal on its own next poll. Nothing becomes
        // trusted until the browser returns that exact cookie on the same session.
        void ProposeTrust(Member owner, string id, bool cancel)
        {
            RequireHost(owner);
            var member = members.Values.FirstOrDefault(m => m.Id == id && !m.Host);
            if (member == null || (!cancel && DateTime.UtcNow - member.Last >= TimeSpan.FromSeconds(27)))
                throw new Problem(404, "设备已离线，请在该设备上重新打开近传。");
            if (member.TrustId != null) throw new Problem(409, "已信任此设备");
            if (cancel) { member.Proposal = null; return; }
            trusted.EnsureSpace();
            if (member.Proposal == null || member.ProposalDeadline <= DateTime.UtcNow)
                member.Proposal = Token() + Token();
            member.ProposalDeadline = DateTime.UtcNow.AddMinutes(2);
        }

        static string ProposalCookie(Member member, DateTime now)
        {
            if (member.ProposalDeadline <= now) member.Proposal = null;
            return member.Proposal == null ? "" : DeviceCookie(member.Proposal, CookieLifetime);
        }

        void ConfirmTrust(Member member, Request r)
        {
            if (member.Host) throw new Problem(403, "主机不能作为访客设备加入");
            if (member.TrustId != null) return; // simultaneous tabs
            if (member.Proposal == null || member.ProposalDeadline <= DateTime.UtcNow)
                throw new Problem(403, "主机尚未确认，或信任请求已过期");
            if (member.Proposal != ReadCookie(r, DeviceCookieName))
                throw new Problem(403, "无法记住此浏览器，请允许保存 Cookie。");
            string id = Token();
            trusted.Add(id, member);
            member.TrustId = id;
            member.Proposal = null;
        }

        void Resume(Request r)
        {
            Member member;
            lock (gate)
            {
                var device = trusted.Match(ReadCookie(r, DeviceCookieName));
                if (device == null) throw new Problem(401, "请扫码或输入连接码");
                member = members.Values.FirstOrDefault(m => !m.Host && m.TrustId == device.Id);
                if (member == null)
                {
                    if (members.Count >= 100) throw new Problem(429, "已达到设备连接上限");
                    member = new Member { Key = Token(), Id = Token(), Name = device.Name,
                                          Kind = device.Kind, TrustId = device.Id };
                    members.Add(member.Key, member);
                }
                member.Last = DateTime.UtcNow;
            }
            r.Json(new { ok = true }, 200, SessionCookie(member.Key));
        }

        object TrustList(Member owner)
        {
            RequireHost(owner);
            lock (gate)
            {
                var now = DateTime.UtcNow;
                return new { devices = trusted.Active().OrderBy(d => d.Name).Select(d => new {
                    id = d.Id, name = d.Name, kind = d.Kind,
                    expires = (d.ExpiresUtc - 621355968000000000L) / TimeSpan.TicksPerMillisecond,
                    online = members.Values.Any(m => m.TrustId == d.Id &&
                                                      now - m.Last < TimeSpan.FromSeconds(27))
                }).ToArray() };
            }
        }

        void Untrust(string id)
        {
            trusted.Remove(id);
            foreach (var member in members.Values.Where(m => m.TrustId == id).ToArray())
                Revoke(member);
        }

        void ExpireTrust(DateTime now)
        {
            foreach (var member in members.Values.ToArray())
            {
                if (member.ProposalDeadline <= now) member.Proposal = null;
                if (member.TrustId != null && trusted.Find(member.TrustId) == null) Revoke(member);
            }
        }
    }
}
