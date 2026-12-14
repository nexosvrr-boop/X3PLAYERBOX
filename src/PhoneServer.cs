using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

namespace PlayParaXbox
{
    internal sealed class PhoneNetwork
    {
        internal readonly IPAddress Address, Mask;
        internal readonly string Name;
        public override string ToString() { return Name + "   ·   " + Address; }
        internal PhoneNetwork(string name, IPAddress address, IPAddress mask)
        {
            Name = name; Address = address; Mask = mask;
        }

        internal static bool IsPrivate(IPAddress ip)
        {
            var b = ip.GetAddressBytes();
            return b.Length == 4 && (b[0] == 10 || b[0] == 172 && b[1] >= 16 && b[1] <= 31 || b[0] == 192 && b[1] == 168);
        }

        public bool Allows(IPAddress peer)
        {
            if (IPAddress.IsLoopback(Address)) return Address.Equals(peer);
            if (!IsPrivate(peer) || !IsPrivate(Address)) return false;
            var a = Address.GetAddressBytes(); var b = peer.GetAddressBytes(); var m = Mask.GetAddressBytes();
            for (int i = 0; i < 4; i++) if ((a[i] & m[i]) != (b[i] & m[i])) return false;
            return m[0] == 255;
        }

        public static IEnumerable<PhoneNetwork> List()
        {
            var seen = new HashSet<IPAddress>();
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up ||
                    (adapter.NetworkInterfaceType != NetworkInterfaceType.Wireless80211 &&
                    adapter.NetworkInterfaceType != NetworkInterfaceType.Ethernet &&
                    adapter.NetworkInterfaceType != NetworkInterfaceType.GigabitEthernet)) continue;
                IPInterfaceProperties info;
                try { info = adapter.GetIPProperties(); } catch (NetworkInformationException) { continue; }
                foreach (var ip in info.UnicastAddresses)
                    if (IsPrivate(ip.Address) && ip.IPv4Mask != null && ip.IPv4Mask.GetAddressBytes()[0] == 255 && seen.Add(ip.Address))
                        yield return new PhoneNetwork(adapter.Name, ip.Address, ip.IPv4Mask);
            }
        }
    }

    internal sealed class PhoneServer : IDisposable
    {
        private readonly PhoneNetwork network;
        private readonly TcpListener listener;
        private readonly HashSet<TcpClient> sockets = new HashSet<TcpClient>();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly X509Certificate2 certificate;
        private readonly string authority;
        private volatile bool stopped;
        private int handshakes;
        private long rateStart;
        private readonly Thread watch;
        private const int Port = 42836;
        public readonly PhoneHub Hub;
        public readonly string Fingerprint;
        public string Origin { get { return "https://" + authority; } }
        public bool Stopped { get { return stopped; } }

        // New end-entity certificate per activation. Never add a root to Windows or to the phone.
        internal static X509Certificate2 LocalCertificate(IPAddress address)
        {
            using (var key = RSA.Create())
            {
                key.KeySize = 2048;
                var request = new CertificateRequest("CN=X3PLAYERBOX", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                var san = new SubjectAlternativeNameBuilder();
                san.AddIpAddress(address);
                request.CertificateExtensions.Add(san.Build());
                request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
                request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature |
                    X509KeyUsageFlags.KeyEncipherment, true));
                request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
                    new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, false));
                using (var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-10), DateTimeOffset.UtcNow.AddDays(1)))
                {
                    // Schannel on .NET Framework needs a key container. Default import deletes it when disposed.
                    string password = PhoneHub.Secret();
                    byte[] data = cert.Export(X509ContentType.Pfx, password);
                    try { return new X509Certificate2(data, password); }
                    finally { Array.Clear(data, 0, data.Length); }
                }
            }
        }

        public PhoneServer(PhoneNetwork network, X509Certificate2 supplied, Func<IPhonePad> factory)
        {
            this.network = network;
            Hub = new PhoneHub(factory, () => clock.ElapsedMilliseconds);
            listener = new TcpListener(network.Address, IPAddress.IsLoopback(network.Address) ? 0 : Port);
            certificate = supplied == null ? LocalCertificate(network.Address) : new X509Certificate2(supplied);
            try
            {
                string host = network.Address.ToString();
                if (supplied != null)
                {
                    host = certificate.GetNameInfo(X509NameType.DnsName, false);
                    if (!certificate.HasPrivateKey || !certificate.Verify() || Uri.CheckHostName(host) != UriHostNameType.Dns ||
                        !Dns.GetHostAddresses(host).Contains(network.Address))
                        throw new InvalidOperationException("Escolha um certificado confiável com chave privada e nome DNS que aponte para o IP selecionado.");
                }
                using (var hash = SHA256.Create())
                    Fingerprint = BitConverter.ToString(hash.ComputeHash(certificate.RawData)).Replace("-", ":");
                listener.ExclusiveAddressUse = true;
                listener.Start(12);
                authority = host.ToLowerInvariant() + ":" + ((IPEndPoint)listener.LocalEndpoint).Port;
                watch = Start(Watch);
                Start(Accept);
            }
            catch { Dispose(); throw; }
        }

        private static Thread Start(ThreadStart action)
        {
            var thread = new Thread(action) { IsBackground = true };
            thread.Start();
            return thread;
        }

        private void Watch()
        {
            long check = 2000;
            try
            {
                while (!stopped)
                {
                    Hub.Tick();
                    if (clock.ElapsedMilliseconds >= check && !IPAddress.IsLoopback(network.Address))
                    {
                        // Network enumeration must not delay button release when Windows changes adapters.
                        ThreadPool.QueueUserWorkItem(_ => CheckBinding());
                        check = clock.ElapsedMilliseconds + 2000;
                    }
                    Thread.Sleep(15);
                }
            }
            catch (Exception) { Dispose(); }
        }

        private void CheckBinding()
        {
            if (stopped) return;
            try
            {
                if (!PhoneNetwork.List().Any(n => n.Address.Equals(network.Address) && n.Mask.Equals(network.Mask)))
                    Dispose();
            }
            catch (Exception) { Dispose(); }
        }

        private void Accept()
        {
            try
            {
                while (!stopped)
                {
                    var socket = listener.AcceptTcpClient();
                    IPAddress remote = ((IPEndPoint)socket.Client.RemoteEndPoint).Address;
                    lock (sockets)
                    {
                        if (clock.ElapsedMilliseconds - rateStart >= 10000) { rateStart = clock.ElapsedMilliseconds; handshakes = 0; }
                        if (stopped || !network.Allows(remote) || sockets.Count >= 20 || ++handshakes > 90)
                        { socket.Close(); continue; }
                        sockets.Add(socket);
                    }
                    Start(() => Serve(socket, remote.ToString()));
                }
            }
            catch (Exception) { Dispose(); }
        }

        private void Serve(TcpClient socket, string address)
        {
            try
            {
                socket.NoDelay = true;
                socket.SendTimeout = 2000;
                socket.ReceiveTimeout = 4500;
                using (socket)
                using (var tls = new SslStream(socket.GetStream(), false))
                using (var timeout = new Timer(_ => socket.Close(), null, 8000, Timeout.Infinite))
                {
                    tls.AuthenticateAsServer(certificate, false, SslProtocols.Tls12, false);
                    if (!PhoneWire.Upgrade(tls, authority)) return;
                    PhoneWire.Run(tls, Hub, address, clock, timeout);
                }
            }
            catch (Exception) { /* Refuse a failed handshake, closed transport or malformed request. */ }
            finally
            {
                socket.Close();
                lock (sockets) sockets.Remove(socket);
            }
        }

        public void Dispose()
        {
            lock (sockets)
            {
                if (stopped) return;
                stopped = true;
                listener.Stop();
                foreach (var socket in sockets) socket.Close();
            }
            Hub.Dispose();
            if (watch != null && Thread.CurrentThread != watch) watch.Join(500);
            certificate.Dispose();
        }
    }

    internal static class PhoneWire
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>
        {
            { "/", Asset("phone.html") }, { "/pad.js", Asset("pad.js") }, { "/pad.css", Asset("pad.css") }
        };

        private static byte[] Asset(string name)
        {
            using (Stream input = typeof(PhoneWire).Assembly.GetManifestResourceStream("PlayParaXbox." + name))
            using (var output = new MemoryStream())
            {
                input.CopyTo(output);
                return output.ToArray();
            }
        }

        private static void Write(Stream stream, string message)
        {
            var raw = Encoding.ASCII.GetBytes(message);
            stream.Write(raw, 0, raw.Length);
        }

        private static string HeaderLine(Stream stream, ref int remaining)
        {
            var line = new StringBuilder();
            while (--remaining > 0)
            {
                int c = stream.ReadByte();
                if (c == 13 && stream.ReadByte() == 10) return line.ToString();
                if (c < 32 || c > 126) break;
                line.Append((char)c);
            }
            throw new InvalidDataException();
        }

        private static string Get(Dictionary<string,string> headers, string key)
        {
            string value;
            return headers.TryGetValue(key, out value) ? value : "";
        }

        // One HTTP request per TLS connection. The only public content is the embedded gamepad.
        internal static bool Upgrade(Stream stream, string host)
        {
            int budget = 8192;
            string[] request = HeaderLine(stream, ref budget).Split(' ');
            if (request.Length != 3 || request[0] != "GET" || request[2] != "HTTP/1.1") return false;
            var headers = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            string line;
            while ((line = HeaderLine(stream, ref budget)).Length != 0)
            {
                int colon = line.IndexOf(':');
                if (colon <= 0 || headers.Count >= 60) return false;
                string key = line.Substring(0, colon);
                if (key.Trim() != key || headers.ContainsKey(key)) return false;
                headers[key] = line.Substring(colon + 1).Trim();
            }
            if (!String.Equals(Get(headers, "Host"), host, StringComparison.OrdinalIgnoreCase)
                || headers.ContainsKey("Transfer-Encoding") || headers.ContainsKey("Content-Length")) return false;
            byte[] body;
            if (Files.TryGetValue(request[1], out body))
            {
                string mime = request[1] == "/" ? "text/html" : request[1] == "/pad.js" ? "application/javascript" : "text/css";
                Write(stream, "HTTP/1.1 200 OK\r\nContent-Type: " + mime + "; charset=utf-8\r\nCache-Control: no-store\r\n" +
                    "X-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\n" +
                    "Permissions-Policy: camera=(),microphone=(),geolocation=(),payment=(),usb=()\r\n" +
                    "Content-Security-Policy: default-src 'none'; script-src 'self'; style-src 'self'; connect-src wss://" + host +
                    "; frame-ancestors 'none'; base-uri 'none'; form-action 'none'\r\nConnection: close\r\nContent-Length: " + body.Length + "\r\n\r\n");
                stream.Write(body, 0, body.Length);
                return false;
            }
            if (request[1] != "/pad" || Get(headers,"Origin") != "https://" + host ||
                Get(headers, "Sec-WebSocket-Version") != "13" || !Get(headers, "Upgrade").Equals("websocket", StringComparison.OrdinalIgnoreCase)
                || !Get(headers, "Connection").Split(',').Any(s => s.Trim().Equals("Upgrade",StringComparison.OrdinalIgnoreCase))) return false;
            string nonce = Get(headers, "Sec-WebSocket-Key");
            if (nonce.Length != 24 || Convert.FromBase64String(nonce).Length != 16) return false;
            using (var hash = SHA1.Create())
            {
                // RFC 6455 handshake only. Authentication is separate and uses the single-use ticket.
                string accept = Convert.ToBase64String(hash.ComputeHash(Encoding.ASCII.GetBytes(nonce + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                Write(stream, "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n");
            }
            return true;
        }

        private static void Reply(Stream stream, string msg)
        {
            byte[] payload = Utf8.GetBytes(msg);
            Frame(stream, 1, payload);
        }

        private static void Frame(Stream stream, int opcode, byte[] data)
        {
            if (data.Length > 125) throw new InvalidDataException();
            var packet = new byte[data.Length + 2];
            packet[0] = (byte)(128 | opcode);
            packet[1] = (byte)data.Length;
            Buffer.BlockCopy(data, 0, packet, 2, data.Length);
            stream.Write(packet, 0, packet.Length);
        }

        private static void Fill(Stream stream, byte[] buffer)
        {
            int count;
            for (int offset = 0; offset < buffer.Length; offset += count)
            {
                count = stream.Read(buffer, offset, buffer.Length - offset);
                if (count <= 0) throw new EndOfStreamException();
            }
        }

        // The client sends only short, masked, unfragmented frames. No compression or extensions.
        internal static int Read(Stream stream, out byte[] data)
        {
            int first = stream.ReadByte(), second = stream.ReadByte();
            if (first < 128 || first > 143 || second < 128 || second > 253) throw new InvalidDataException();
            var mask = new byte[4];
            Fill(stream, mask);
            data = new byte[second - 128];
            Fill(stream, data);
            for (int i = 0; i < data.Length; i++) data[i] ^= mask[i & 3];
            return first & 15;
        }

        internal static XboxReport Decode(byte[] data)
        {
            if (data.Length != 12) throw new InvalidDataException();
            ushort mask = BitConverter.ToUInt16(data, 0);
            if ((mask & 0x0C00) != 0 || (mask & 3) == 3 || (mask & 12) == 12) throw new InvalidDataException();
            return new XboxReport { Buttons = mask, LT = data[2], RT = data[3], LX = BitConverter.ToInt16(data, 4),
                LY = BitConverter.ToInt16(data, 6), RX = BitConverter.ToInt16(data, 8), RY = BitConverter.ToInt16(data, 10) };
        }

        public static void Run(Stream stream, PhoneHub hub, string address, Stopwatch clock, Timer timeout)
        {
            byte[] data;
            if (Read(stream, out data) != 1) return;
            string[] fields = Utf8.GetString(data).Split(':');
            var owner = new object();
            PhoneHub.Phone phone = null;
            try
            {
                if (fields.Length == 3 && fields[0] == "join")
                    phone = hub.Join(fields[1], fields[2], owner, address);
                else if (fields.Length == 2 && fields[0] == "resume")
                    phone = hub.Resume(fields[1], owner, address);
                if (phone == null) { Reply(stream, "denied"); return; }
                timeout.Change(PhoneHub.ApprovalMs + 6000, Timeout.Infinite);
                if (fields[0] == "join") Reply(stream, "wait " + phone.Code);
                string state;
                while ((state = hub.Ready(phone, owner)) == "") Thread.Sleep(30);
                if (state == null) { Reply(stream, "denied"); return; }
                // A fresh post-approval challenge keeps queued pre-approval input out of the game.
                string challenge = PhoneHub.Secret();
                Reply(stream, state + " " + challenge);
                timeout.Change(3000, Timeout.Infinite);
                if (Read(stream, out data) != 1 || Utf8.GetString(data) != "confirm " + challenge)
                { hub.Leave(phone, owner); return; }
                timeout.Change(Timeout.Infinite, Timeout.Infinite);
                long ping = 0, window = clock.ElapsedMilliseconds;
                int latency = -1, count = 0, motors = 0;
                bool waiting = false;
                while (true)
                {
                    int op = Read(stream, out data);
                    long now = clock.ElapsedMilliseconds;
                    if (now - window >= 1000) { window = now; count = 0; }
                    if (++count > 230) return;
                    if (op == 8) { Frame(stream, 8, new byte[0]); return; }
                    if (op == 9) { Frame(stream, 10, data); continue; }
                    if (op == 1 && Utf8.GetString(data) == "leave")
                    { hub.Leave(phone, owner); return; }
                    if (op == 1 && waiting && Utf8.GetString(data) == "pong " + ping)
                    { latency = (int)(now - ping); waiting = false; }
                    else if (op != 2 || !hub.Input(phone, owner, Decode(data)))
                    {
                        if (hub.Revoked(phone)) Reply(stream, "revoked");
                        return;
                    }
                    int next = hub.Feedback(phone, owner, latency);
                    if (next < 0 || waiting && now - ping > 1500) return;
                    if (next != motors) { motors = next; Reply(stream, "rumble " + motors); }
                    if (!waiting && (ping == 0 || now - ping >= 700))
                    {
                        ping = now;
                        waiting = true;
                        Reply(stream, "ping " + ping + " " + latency);
                    }
                }
            }
            finally { hub.Lost(phone, owner); }
        }
    }
}
