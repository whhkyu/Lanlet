using System;
using System.IO;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Diagnostics;

namespace JinChuan
{
    // Link-local IPv4 mDNS for the transfer application's own temporary host label.
    // Only the primary LAN is advertised. No resolver or network settings are changed.
    sealed class ShortLink : IDisposable
    {
        static readonly IPAddress Group = IPAddress.Parse("224.0.0.251");
        static readonly IPEndPoint Channel = new IPEndPoint(Group, 5353);
        readonly Link nic;
        readonly byte[] myAddress;
        readonly ManualResetEvent ready = new ManualResetEvent(false);
        Thread worker;
        volatile bool stopping;
        UdpClient udp;
        volatile string active;
        public string Name
        {
            get {
                return active;
            }
        }
        public ShortLink(Link link)
        {
            nic = link;
            myAddress = link.Addr.GetAddressBytes();
            worker = new Thread(Run) { IsBackground = true, Name = "JinChuan local link" };
            worker.Start();
            ready.WaitOne(1150);
        }
        public void Dispose()
        {
            stopping = true;
            if (worker != null && !worker.Join(450))
                try
                {
                    if (udp != null)
                        udp.Close();
                }
                catch
                {
                }
        }
        static void Put(Stream s, int n)
        {
            s.WriteByte((byte)(n >> 8));
            s.WriteByte((byte)n);
        }
        static void Label(Stream s, string fqdn)
        {
            foreach (var label in fqdn.Split('.'))
            {
                var bytes = Encoding.ASCII.GetBytes(label);
                s.WriteByte((byte)bytes.Length);
                s.Write(bytes, 0, bytes.Length);
            }
            s.WriteByte(0);
        }
        static int Number(byte[] b, ref int i)
        {
            if (i < 0 || i > b.Length - 2)
                throw new InvalidDataException();
            int n = (b[i] << 8) + b[i + 1];
            i += 2;
            return n;
        }
        static string ReadLabel(byte[] b, ref int i)
        {
            int j = i, after = -1;
            var name = new StringBuilder();
            for (int hops = 0; hops < 64; hops++)
            {
                if (j >= b.Length || name.Length > 253)
                    break;
                int n = b[j++];
                if (n == 0)
                {
                    i = after == -1 ? j : after;
                    return name.ToString();
                }
                if ((n & 192) == 192)
                {
                    if (j >= b.Length)
                        break;
                    int pos = ((n & 63) << 8) + b[j++];
                    if (pos < 12 || pos >= j - 2)
                        break;
                    if (after < 0)
                        after = j;
                    j = pos;
                    continue;
                }
                if (n > 63 || j + n > b.Length)
                    break;
                if (name.Length != 0)
                    name.Append('.');
                name.Append(Encoding.ASCII.GetString(b, j, n));
                j += n;
            }
            throw new InvalidDataException();
        }
        void Send(string name, bool probe, int ttl, IPEndPoint dst, int id = 0, int question = 1, int cls = 1)
        {
            bool legacy = dst.Port != 5353;
            using (var b = new MemoryStream())
            {
                Put(b, legacy ? id : 0);
                Put(b, probe ? 0 : 0x8400);
                Put(b, probe || legacy ? 1 : 0);
                Put(b, probe ? 0 : 1);
                Put(b, probe ? 1 : 0);
                Put(b, 0);
                if (probe || legacy)
                {
                    Label(b, name);
                    Put(b, probe ? 255 : question);
                    Put(b, probe ? 1 : cls);
                }
                Label(b, name);
                Put(b, 1);
                Put(b, legacy || probe ? 1 : 0x8001);
                Put(b, 0);
                Put(b, legacy ? 10 : ttl);
                Put(b, 4);
                b.Write(myAddress, 0, 4);
                byte[] packet = b.ToArray();
                udp.Send(packet, packet.Length, dst);
            }
        }
        // A conflicting address makes us yield the name. Nothing is logged or persisted.
        bool Packet(string name, byte[] b, IPEndPoint source, bool claimed, ref long last, Stopwatch clock)
        {
            if (!nic.Allows(source.Address) || b.Length < 12 || b.Length > 9000 ||
                source.Address.Equals(IPAddress.Any))
                return false;
            int p = 0, tx = Number(b, ref p), flags = Number(b, ref p);
            bool reply = (flags & 0x8000) != 0;
            if ((flags & 0x780f) != 0 || (reply && source.Port != 5353))
                return false;
            int nq = Number(b, ref p), nr = Number(b, ref p) + Number(b, ref p) + Number(b, ref p);
            if (nq > 80 || nr > 200)
                return false;
            int query = 0, cls = 0;
            for (int k = 0; k < nq; k++)
            {
                var label = ReadLabel(b, ref p);
                int t = Number(b, ref p), c = Number(b, ref p);
                if ((t == 1 || t == 255) && (c & 0x7fff) == 1 &&
                    String.Equals(label, name, StringComparison.OrdinalIgnoreCase))
                {
                    query = t;
                    cls = c;
                }
            }
            if (!reply && query == 0)
                return false;
            bool known = false;
            for (int k = 0; k < nr; k++)
            {
                string label = ReadLabel(b, ref p);
                int t = Number(b, ref p), c = Number(b, ref p);
                long ttl = Number(b, ref p) * 65536L + Number(b, ref p);
                int len = Number(b, ref p);
                if (len > b.Length - p)
                    return false;
                if ((c & 32767) == 1 && String.Equals(label, name, StringComparison.OrdinalIgnoreCase) &&
                    ttl > 0)
                {
                    if (t == 1 && len == 4)
                    {
                        int cmp = 0;
                        for (int a = 0; a < 4 && cmp == 0; a++)
                            cmp = b[p + a] - myAddress[a];
                        if (cmp != 0 && (reply || (!claimed && cmp > 0)))
                            return true;
                        if (cmp == 0 && ttl >= 30)
                            known = true;
                    }
                    else if (reply && (t == 28 || t == 5))
                        return true;
                }
                p += len;
            }
            if (!claimed || reply || known || query == 0)
                return false;
            bool single = source.Port != 5353 || (cls & 0x8000) != 0;
            if (clock.ElapsedMilliseconds - last > 45)
            {
                Send(name, false, 60, single ? source : Channel, tx, query, cls & 32767);
                last = clock.ElapsedMilliseconds;
            }
            return false;
        }
        void Run()
        {
            try
            {
                using (udp = new UdpClient(AddressFamily.InterNetwork))
                {
                    udp.ExclusiveAddressUse = false;
                    udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    udp.Client.Bind(new IPEndPoint(IPAddress.Any, 5353));
                    udp.JoinMulticastGroup(Group, nic.Addr);
                    udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface,
                                               myAddress);
                    udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive,
                                               255);
                    udp.Ttl = 255;
                    udp.MulticastLoopback = true;
                    var rng = new Random();
                    for (int idx = 1; !stopping && idx <= 9; idx++)
                    {
                        string name = "jc" + (idx == 1 ? "" : idx.ToString()) + ".local";
                        if (String.Equals(name, Environment.MachineName + ".local",
                                          StringComparison.OrdinalIgnoreCase))
                            continue;
                        var clock = Stopwatch.StartNew();
                        long next = rng.Next(25, 211), last = -100;
                        int sent = 0;
                        bool claimed = false, conflict = false;
                        while (!stopping && !conflict)
                        {
                            if (sent < 5 && clock.ElapsedMilliseconds >= next)
                            {
                                Send(name, sent < 3, 60, Channel);
                                if (sent >= 3)
                                {
                                    active = name;
                                    claimed = true;
                                    ready.Set();
                                }
                                next = clock.ElapsedMilliseconds + (sent < 3 ? 250 : 1000);
                                sent++;
                            }
                            if (!udp.Client.Poll(40000, SelectMode.SelectRead))
                                continue;
                            IPEndPoint source = null;
                            var b = udp.Receive(ref source);
                            try
                            {
                                conflict = Packet(name, b, source, claimed, ref last, clock);
                            }
                            catch (InvalidDataException)
                            {
                            }
                        }
                        active = null;
                        if (stopping && claimed && !conflict)
                            Send(name, false, 0, Channel);
                    }
                }
            }
            catch (Exception)
            {
                // e.g. multicast unavailable. The direct IP address always stays usable.
            }
            finally
            {
                active = null;
                ready.Set();
            }
        }
    }
}
