using System;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Diagnostics;

namespace PlayParaXbox
{
    internal static class DriverFiles
    {
        static DriverFiles()
        {
            if (ServicePointManager.SecurityProtocol != 0)
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        }
        internal static readonly string Cache = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "X3PLAYERBOX", "Instaladores");

        private static HttpWebRequest Request(Uri uri)
        {
            var request = (HttpWebRequest)WebRequest.Create(uri);
            request.AllowAutoRedirect = false;
            request.Timeout = 12000;
            request.ReadWriteTimeout = 20000;
            request.UserAgent = "X3PLAYERBOX/" + SignedRelease.Current.ToString(3);
            return request;
        }

        public static Version Latest(DriverPackage package)
        {
            // The final ViGEmBus release and the exact USB/IP ABI are intentionally pinned.
            if (package == DriverPackage.Bus || package == DriverPackage.Usb) return package.Bundled;
            var uri = new Uri(package.Releases + "/latest");
            using (var response = (HttpWebResponse)Request(uri).GetResponse())
            {
                if ((int)response.StatusCode < 300 || (int)response.StatusCode > 399)
                    throw new InvalidDataException("O GitHub não informou uma versão.");
                var found = package.ParseTag(new Uri(uri, response.Headers["Location"]));
                return found > package.Bundled ? found : package.Bundled;
            }
        }

        public static string CachePath(DriverRecord item)
        {
            return Path.Combine(Cache, item.Package.FileName(item.Available));
        }

        internal static bool TrustedHost(Uri uri)
        {
            return uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo == ""
                && (uri.Host == "github.com" || uri.Host == "release-assets.githubusercontent.com"
                    || uri.Host == "objects.githubusercontent.com");
        }

        internal static string PortableInstaller(string folder, DriverRecord item)
        {
            string path = Path.Combine(folder, "Instaladores", item.Package.FileName(item.Available));
            return File.Exists(path) ? path : null;
        }

        // Nunca eleva o caminho fornecido pelo usuário. Valida a cópia local e verifica novamente no lançamento.
        internal static string StageLocal(DriverRecord item, string source, string cache, CancellationToken token)
        {
            if (!item.CanInstall) throw new InvalidOperationException("O componente não requer instalação.");
            string name = item.Package.FileName(item.Available);
            string extension = Path.GetExtension(name);
            if (!String.Equals(extension, Path.GetExtension(source), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Tipo de arquivo incorreto. Selecione " + name + ".");
            Directory.CreateDirectory(cache);
            string destination = Path.Combine(cache, name);
            string temporary = Path.Combine(cache, Guid.NewGuid().ToString("N") + extension);
            try
            {
                token.ThrowIfCancellationRequested();
                using (var input = File.OpenRead(source))
                using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    if (input.Length == 0 || input.Length > Limit) throw new InvalidDataException("Tamanho do pacote inválido.");
                    input.CopyTo(output);
                }
                token.ThrowIfCancellationRequested();
                return CommitVerified(item, temporary, destination, token);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        private const int Limit = 128 * 1024 * 1024;

        private static string CommitVerified(DriverRecord item, string temporary, string destination, CancellationToken token)
        {
            using (var file = File.OpenRead(temporary))
            {
                string reason;
                if (!Authentic(file, item.Package, item.Available, out reason))
                    throw new InvalidDataException(reason + " Pacote esperado: " + item.Package.FileName(item.Available) + ".");
            }
            token.ThrowIfCancellationRequested();
            if (File.Exists(destination)) File.Replace(temporary, destination, null);
            else File.Move(temporary, destination);
            return destination;
        }

        public static string Fetch(DriverRecord item, CancellationToken token)
        {
            var package = item.Package;
            if (!item.CanInstall) throw new InvalidOperationException("O componente não requer instalação.");
            Directory.CreateDirectory(Cache);
            string path = CachePath(item);
            if (File.Exists(path))
            {
                using (var cached = File.OpenRead(path))
                    if (Authentic(cached, package, item.Available)) return path;
            }
            string temporary = Path.Combine(Cache, Guid.NewGuid().ToString("N") + Path.GetExtension(path));
            try
            {
                Uri uri = new Uri(package.Url(item.Available));
                const int limit = Limit;
                for (int redirect = 0; redirect <= 4; redirect++)
                {
                    token.ThrowIfCancellationRequested();
                    if (!TrustedHost(uri)) throw new InvalidDataException("Servidor de download não reconhecido.");
                    using (var response = (HttpWebResponse)Request(uri).GetResponse())
                    {
                        if ((int)response.StatusCode >= 300 && (int)response.StatusCode <= 399)
                        {
                            uri = new Uri(uri, response.Headers["Location"]);
                            continue;
                        }
                        if (response.StatusCode != HttpStatusCode.OK || response.ContentLength > limit)
                            throw new InvalidDataException("O download não é um pacote válido.");
                        using (var input = response.GetResponseStream())
                        using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            var buffer = new byte[65536];
                            int count;
                            while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                token.ThrowIfCancellationRequested();
                                if (output.Length + count > limit) throw new InvalidDataException("Pacote grande demais.");
                                output.Write(buffer, 0, count);
                            }
                        }
                        return CommitVerified(item, temporary, path, token);
                    }
                }
                throw new InvalidDataException("Redirecionamentos demais no download.");
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        public static string Digest(Stream stream)
        {
            using (var algorithm = SHA256.Create())
                return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct TrustFile
        {
            public uint Size;
            [MarshalAs(UnmanagedType.LPWStr)] public string Path;
            public IntPtr Handle, Subject;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct TrustData
        {
            public uint Size;
            public IntPtr Callback, Sip;
            public uint UI, Revocation, Choice;
            public IntPtr File;
            public uint Action;
            public IntPtr State, Url;
            public uint Flags, Context;
            public IntPtr Signature;
        }
        [DllImport("wintrust.dll", ExactSpelling = true)]
        private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid action, ref TrustData data);

        // Future releases can share a signer. Check the signed product and version as well.
        [DllImport("msi.dll", CharSet = CharSet.Unicode)]
        private static extern uint MsiOpenDatabase(string path, IntPtr readOnly, out uint database);
        [DllImport("msi.dll", CharSet = CharSet.Unicode)]
        private static extern uint MsiDatabaseOpenView(uint database, string query, out uint view);
        [DllImport("msi.dll")]
        private static extern uint MsiViewExecute(uint view, uint parameters);
        [DllImport("msi.dll")]
        private static extern uint MsiViewFetch(uint view, out uint record);
        [DllImport("msi.dll", CharSet = CharSet.Unicode)]
        private static extern uint MsiRecordGetString(uint record, uint column, StringBuilder value, ref uint size);
        [DllImport("msi.dll")]
        private static extern uint MsiCloseHandle(uint handle);

        private static string MsiProperty(uint database, string field)
        {
            uint view = 0, record = 0;
            try
            {
                string query = "SELECT `Value` FROM `Property` WHERE `Property`='" + field + "'";
                if (MsiDatabaseOpenView(database, query, out view) != 0 || MsiViewExecute(view, 0) != 0
                    || MsiViewFetch(view, out record) != 0) return null;
                var text = new StringBuilder(512);
                uint size = (uint)text.Capacity;
                return MsiRecordGetString(record, 1, text, ref size) == 0 ? text.ToString() : null;
            }
            finally
            {
                if (record != 0) MsiCloseHandle(record);
                if (view != 0) MsiCloseHandle(view);
            }
        }

        internal static bool MatchesPackage(string file, DriverPackage package, Version version)
        {
            if (package == DriverPackage.Bt || package == DriverPackage.Ds)
            {
                uint database;
                if (MsiOpenDatabase(file, IntPtr.Zero, out database) != 0) return false;
                try
                {
                    return package.Matches(MsiProperty(database, "ProductName") ?? "") &&
                        package.ParseVersion(MsiProperty(database, "ProductVersion")) == version;
                }
                finally { MsiCloseHandle(database); }
            }
            var info = FileVersionInfo.GetVersionInfo(file);
            return package.Matches((info.ProductName ?? "").Trim()) && package.ParseVersion(info.ProductVersion) == version;
        }

        internal static bool Authentic(FileStream locked, DriverPackage package, Version version)
        {
            string reason;
            return Authentic(locked, package, version, out reason);
        }

        private static bool Authentic(FileStream locked, DriverPackage package, Version version, out string reason)
        {
            reason = "Versão incompatível.";
            if (version == null || version.Major != package.Bundled.Major || version < package.Bundled
                || (package == DriverPackage.Usb || package == DriverPackage.Bus) && version != package.Bundled) return false;
            if (version == package.Bundled && Digest(locked) != package.Hash)
            {
                reason = "O SHA-256 é diferente do pacote oficial. Baixe novamente pelo Site oficial.";
                return false;
            }
            var action = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            var file = new TrustFile { Size = (uint)Marshal.SizeOf(typeof(TrustFile)), Path = locked.Name };
            IntPtr ptr = Marshal.AllocHGlobal((int)file.Size);
            Marshal.StructureToPtr(file, ptr, false);
            try
            {
                var data = new TrustData { Size = (uint)Marshal.SizeOf(typeof(TrustData)), UI = 2,
                    Choice = 1, File = ptr, Flags = 0x80 };
                int trust = WinVerifyTrust(new IntPtr(-1), ref action, ref data);
                if (trust != 0)
                {
                    reason = "O Windows não validou a assinatura (0x" + trust.ToString("X8")
                        + "). Confira data e hora, conexão e Windows Update. Instalação bloqueada.";
                    return false;
                }
                reason = "Fabricante, produto ou versão não correspondem ao componente selecionado.";
                using (var signed = X509Certificate.CreateFromSignedFile(locked.Name))
                using (var cert = new X509Certificate2(signed))
                    return String.Equals(cert.GetNameInfo(X509NameType.SimpleName, false), package.Publisher,
                        StringComparison.OrdinalIgnoreCase) && MatchesPackage(locked.Name, package, version);
            }
            finally
            {
                Marshal.DestroyStructure(ptr, typeof(TrustFile));
                Marshal.FreeHGlobal(ptr);
            }
        }

        internal static ProcessStartInfo Installer(DriverRecord item, bool repair)
        {
            string file = CachePath(item);
            bool msi = file.EndsWith(".msi", StringComparison.OrdinalIgnoreCase);
            if (repair && item.RepairCode == null) throw new InvalidOperationException("O instalador não oferece reparo.");
            return new ProcessStartInfo
            {
                FileName = repair || msi ? Path.Combine(Environment.SystemDirectory, "msiexec.exe") : file,
                Arguments = repair ? "/fomus " + item.RepairCode + " /norestart" :
                    msi ? "/i \"" + file + "\" /norestart" : "/norestart",
                WorkingDirectory = Environment.SystemDirectory,
                UseShellExecute = true, Verb = "runas"
            };
        }

        public static int RunInstaller(DriverRecord item, bool repair)
        {
            using (var locked = repair ? null : File.OpenRead(CachePath(item)))
            {
                if (!repair && !Authentic(locked, item.Package, item.Available))
                    throw new InvalidDataException("Falha ao confirmar o instalador. Operação cancelada.");
                using (var process = Process.Start(Installer(item, repair)))
                {
                    if (process == null) throw new IOException("O Windows não iniciou o instalador.");
                    process.WaitForExit();
                    return process.ExitCode;
                }
            }
        }
    }

    internal sealed class DriverPreferences
    {
        private readonly System.Collections.Generic.Dictionary<DriverPackage, Version> latest =
            new System.Collections.Generic.Dictionary<DriverPackage, Version>();
        public bool Startup = true, Notify = true, Download, Bluetooth, Seen;
        public long CheckedUtc;
        private readonly string path;
        public DriverPreferences(string folder)
        {
            path = Path.Combine(folder, "central-drivers.txt");
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length > 512) return;
                foreach (var line in File.ReadAllLines(path))
                    switch (line)
                    {
                        case "Visto": Seen = true; break;
                        case "SemInicio": Startup = false; break;
                        case "SemAvisos": Notify = false; break;
                        case "Baixar": Download = true; break;
                        case "Bluetooth": Bluetooth = true; break;
                        default:
                            if (line.StartsWith("Tag "))
                            {
                                foreach (var p in DriverPackage.All)
                                {
                                    if (p == DriverPackage.Usb || p == DriverPackage.Bus) continue;
                                    string prefix = "Tag " + p.Id + " ";
                                    if (!line.StartsWith(prefix, StringComparison.Ordinal)) continue;
                                    string tag = line.Substring(prefix.Length);
                                    var parsed = p.ParseVersion(tag);
                                    if (parsed != null && p.Tag(parsed) == tag && parsed.Major == p.Bundled.Major &&
                                        parsed >= p.Bundled) latest[p] = parsed;
                                }
                            }
                            else long.TryParse(line, out CheckedUtc);
                            break;
                    }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public void RestoreVersions(DriverInventory inventory)
        {
            foreach (var result in latest) inventory[result.Key].Available = result.Value;
        }

        public void RememberVersions(DriverInventory inventory)
        {
            foreach (var item in inventory.Items)
                if (item.QueryError == null && item.Package != DriverPackage.Usb && item.Package != DriverPackage.Bus)
                    latest[item.Package] = item.Available;
        }

        public void Save()
        {
            var values = new StringBuilder();
            if (Seen) values.AppendLine("Visto");
            if (!Startup) values.AppendLine("SemInicio");
            if (!Notify) values.AppendLine("SemAvisos");
            if (Download) values.AppendLine("Baixar");
            if (Bluetooth) values.AppendLine("Bluetooth");
            foreach (var entry in latest)
                values.AppendLine("Tag " + entry.Key.Id + " " + entry.Key.Tag(entry.Value));
            values.AppendLine(CheckedUtc.ToString());
            BackupStore.WriteFile(path, tmp => File.WriteAllText(tmp, values.ToString()));
        }
    }
}
