using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace PlayParaXbox
{
    // VIIPER 0.7.3 uses 14-byte frames. Never pass through the XInput gap at bit 11 or the Guide bit.
    internal static class GipReport
    {
        private static void Word(byte[] frame, int index, int value)
        {
            frame[index] = (byte)value;
            frame[index + 1] = (byte)(value >> 8);
        }

        public static void Encode(XboxReport source, byte[] frame)
        {
            Word(frame, 0, (source.Buttons & 0x03FF) | ((source.Buttons & 0xF000) >> 1));
            Word(frame, 2, (source.LT * 1023 + 127) / 255);
            Word(frame, 4, (source.RT * 1023 + 127) / 255);
            Word(frame, 6, source.LX);
            Word(frame, 8, source.LY);
            Word(frame, 10, source.RX);
            Word(frame, 12, source.RY);
        }

        // Only one new virtual device is attached at a time. Never claim an existing player's slot.
        public static int NewSlot(int before, int after)
        {
            int added = after & ~before;
            if ((before & after) != before) return -1;
            for (int i = 0; i < XInput.PlayerLimit; i++)
                if (added == 1 << i) return i;
            return -1;
        }
    }

    internal sealed class GipServer : IDisposable
    {
        internal const string EngineSha256 = "2d3597d620a96c2d41f1cf40320d67a0dcc278054e6eef8cf592fb0442e3c392";
        internal static string Engine { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VIIPER", "viiper.exe"); } }
        public readonly bool Series;
        public string Model { get { return Series ? "Xbox Series X|S" : "Xbox One"; } }
        public string Profile { get { return Series ? "xboxseries-gip" : "xboxone-gip"; } }
        private readonly object sync = new object();
        private volatile bool closing;
        private int api, usb;
        private Process process;

        public static string PrerequisiteError()
        {
            try
            {
                if (!File.Exists(Engine)) return "Extraia também a pasta VIIPER do ZIP do programa.";
                if (!File.Exists(DriverPackage.UsbTool) || !DriverInventory.HasService("usbip2_ude"))
                    return "Xbox One e Series exigem USB/IP 0.9.8.0. Abra a Central de Drivers.";
                var version = FileVersionInfo.GetVersionInfo(DriverPackage.UsbTool);
                if (DriverPackage.Usb.ParseVersion(version.FileVersion) != DriverPackage.Usb.Bundled)
                    return "Outro USB/IP instalado. Preserve o driver atual e use Xbox 360.";
                using (var file = File.OpenRead(Engine))
                    if (DriverFiles.Digest(file) != EngineSha256) return "VIIPER alterado. Extraia o ZIP original.";
                return null;
            }
            catch (Exception error) { return "Não foi possível conferir o VIIPER e o USB/IP. " + error.Message; }
        }

        public GipServer(bool series) { Series = series; }

        private static ProcessStartInfo StartInfo(string file, string args)
        {
            return new ProcessStartInfo(file, args) { WorkingDirectory = Path.GetDirectoryName(file),
                CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden };
        }

        private static int FreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            try { listener.Start(); return ((IPEndPoint)listener.LocalEndpoint).Port; }
            finally { listener.Stop(); }
        }

        private void Start()
        {
            if (process != null && !process.HasExited) return;
            var driver = DriverInventory.Scan()[DriverPackage.Usb];
            if (driver.Incomplete || driver.Installed != DriverPackage.Usb.Bundled)
                throw new InvalidOperationException("É necessário USB/IP 0.9.8.0 na pasta padrão. Confira a Central de Drivers.");
            api = FreePort();
            do { usb = FreePort(); } while (usb == api);
            using (var locked = File.OpenRead(Engine))
            {
                if (DriverFiles.Digest(locked) != EngineSha256)
                    throw new InvalidDataException("O VIIPER não corresponde à versão verificada. Extraia o ZIP original.");
                process = Process.Start(StartInfo(Engine, "server --usb.addr=127.0.0.1:" + usb +
                    " --api.addr=127.0.0.1:" + api + " --api.auto-attach-local-client=false"));
            }
            var clock = Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < 9000 && !closing && !process.HasExited)
            {
                try
                {
                    if (Field(Request("server/status"), "state") == "running") return;
                }
                catch (SocketException) { }
                catch (IOException) { }
                Thread.Sleep(75);
            }
            throw new IOException("O VIIPER não iniciou. Verifique o USB/IP 0.9.8.0 e reinicie o Windows se o instalador solicitou.");
        }

        private TcpClient Connect(string command)
        {
            var client = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true, ReceiveTimeout = 1500, SendTimeout = 100 };
            try
            {
                client.Connect(IPAddress.Loopback, api);
                byte[] request = Encoding.ASCII.GetBytes(command + "\0");
                client.GetStream().Write(request, 0, request.Length);
                return client;
            }
            catch { client.Close(); throw; }
        }

        private string Request(string command)
        {
            using (var client = Connect(command))
            {
                var stream = client.GetStream();
                var line = new StringBuilder();
                int ch;
                while ((ch = stream.ReadByte()) > 0 && ch != '\n' && line.Length < 65536) line.Append((char)ch);
                return line.ToString();
            }
        }

        internal static string Field(string json, string field)
        {
            var match = Regex.Match(json, "\"" + field + "\"\\s*:\\s*\"?([a-zA-Z0-9.-]+)");
            return match.Success ? match.Groups[1].Value : "";
        }

        public TcpClient Attach(GipDevice device)
        {
            lock (sync)
            {
                if (closing || device.Closed) throw new OperationCanceledException();
                Start();
                string bus = Field(Request("bus/create"), "busId");
                if (!Regex.IsMatch(bus, "^[0-9]+$")) throw new IOException("VIIPER não criou o barramento.");
                device.Bus = bus;
                string response = Request("bus/" + bus + "/add {\"type\":\"" + Profile + "\"}");
                string id = Field(response, "devId");
                if (!Regex.IsMatch(id, "^[0-9]+$")) throw new IOException("Falha ao criar " + Model + " no VIIPER.");
                string usbId = Field(response, "usbipBusId");
                if (usbId == "") usbId = bus + "-" + id;
                var client = Connect("bus/" + bus + "/" + id);
                try
                {
                    if (closing || device.Closed) throw new OperationCanceledException();
                    client.GetStream().Write(new byte[14], 0, 14);
                    device.Before = XInput.ConnectedSlots();
                    using (var attach = Process.Start(StartInfo(DriverPackage.UsbTool,
                        "-t " + usb + " attach -r 127.0.0.1 -b " + usbId + " --once")))
                    {
                        var timer = Stopwatch.StartNew();
                        while (!attach.WaitForExit(100))
                        {
                            if (!closing && !device.Closed && timer.ElapsedMilliseconds < 20000) continue;
                            attach.Kill();
                            throw new IOException("Tempo excedido ao conectar o USB/IP.");
                        }
                        if (attach.ExitCode != 0)
                            throw new IOException("USB/IP recusou a conexão local. Confira a instalação e as permissões.");
                    }
                    if (closing || device.Closed) throw new OperationCanceledException();
                    return client;
                }
                catch { client.Close(); throw; }
            }
        }

        public void Remove(GipDevice device)
        {
            lock (sync)
            {
                if (closing || device.Bus == null || process == null || process.HasExited) return;
                try { Request("bus/remove " + device.Bus); }
                catch (IOException) { }
                catch (SocketException) { }
            }
        }

        public void Dispose()
        {
            if (closing) return;
            closing = true;
            lock (sync)
            {
                if (process == null) return;
                using (process)
                {
                    if (!process.HasExited)
                    {
                        try { Request("server/shutdown"); }
                        catch (SocketException) { }
                        catch (IOException) { }
                        if (!process.WaitForExit(1500))
                            try { process.Kill(); } catch (InvalidOperationException) { }
                    }
                }
            }
        }
    }

    internal sealed class GipDevice : IDisposable
    {
        private readonly GipServer server;
        private readonly Task<TcpClient> join;
        private GipChannel channel;
        private int slot = -1;
        private long connectedAt;
        public volatile bool Closed;
        public int Before;
        public string Bus;
        public int Motors { get { return channel == null ? 0 : channel.Motors; } }

        public GipDevice(GipServer server)
        {
            this.server = server;
            join = Task.Run(() => server.Attach(this));
        }

        public int CheckSlot(long now)
        {
            if (!join.IsCompleted) return -1;
            if (channel == null) { channel = new GipChannel(join.GetAwaiter().GetResult()); connectedAt = now; }
            int connected = XInput.ConnectedSlots();
            if (slot < 0)
            {
                if ((connected & Before) != Before || XInput.CountSlots(connected & ~Before) > 1)
                    throw new IOException("As vagas mudaram durante a conexão. Ative novamente com os controles já conectados.");
                slot = GipReport.NewSlot(Before, connected);
                if (slot < 0 && now - connectedAt > 9500)
                    throw new IOException("O Windows não confirmou uma vaga exclusiva para " + server.Model + ". Verifique o driver e as vagas XInput.");
            }
            else if ((connected & (1 << slot)) == 0)
                throw new IOException("A saída " + server.Model + " foi desconectada do Windows.");
            return slot;
        }

        public void Submit(XboxReport report, bool changed)
        {
            if (slot >= 0) channel.Submit(report, changed);
        }

        public void Dispose()
        {
            Closed = true;
            join.ContinueWith(task =>
            {
                if (task.Status == TaskStatus.RanToCompletion) task.Result.Close();
                else if (task.IsFaulted) task.Exception.Handle(e => true);
                server.Remove(this);
            }, TaskScheduler.Default);
        }
    }

    internal sealed class GipChannel
    {
        private readonly byte[] frame = new byte[14];
        private readonly byte[] feedback = new byte[2];
        private readonly TcpClient client;
        private int received;
        public int Motors { get; private set; }
        public GipChannel(TcpClient client) { this.client = client; }

        public void Submit(XboxReport report, bool changed)
        {
            var stream = client.GetStream();
            if (changed)
            {
                GipReport.Encode(report, frame);
                stream.Write(frame, 0, frame.Length);
            }
            if (client.Available == 0 && client.Client.Poll(0, SelectMode.SelectRead) && client.Available == 0)
                throw new IOException("Conexão com o VIIPER encerrada.");
            for (int i = 0; i < 16 && client.Available > 0; i++)
            {
                int read = stream.Read(feedback, received, 2 - received);
                if (read == 0) throw new IOException("Retorno de vibração interrompido.");
                received += read;
                if (received < 2) break;
                Motors = feedback[0] | feedback[1] << 8;
                received = 0;
            }
        }
    }
}
