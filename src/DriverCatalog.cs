using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PlayParaXbox
{
    internal sealed class DriverPackage
    {
        public readonly string Id, Repository, Title, Purpose, Service, Pattern, Hash;
        public readonly Version Bundled;
        public static readonly DriverPackage Bus = new DriverPackage("ViGEmBus", "ViGEmBus", "Xbox 360, Parsec, Steam Remote e DualShock 4",
            "ViGEmBus", "1.22.0", "ViGEmBus_{0}_x64_x86_arm64.exe", "89220a7865076b342892f98865f3499fb7c4cfd673159e89d352c360fd014c6a");
        public static readonly DriverPackage Hide = new DriverPackage("HidHide", "HidHide", "Oculta o controle físico para evitar duplicação",
            "HidHide", "1.5.230", "HidHide_{0}_x64.exe", "f4bbbcb82e6258641b887c74bc81c4c5f66e4aa811808dfc304347687b7605f6");
        public static readonly DriverPackage Ds = new DriverPackage("DsHidMini", "DsHidMini", "Driver opcional para DualShock 3 ou SIXAXIS original",
            "DsHidMini", "3.28.0", "Nefarius_DsHidMini_Drivers_x64_arm64_v{0}.msi", "3ec1dd2044ac87a1dde0f333569f292827f49c1382b6f620723b3c46153782ad");
        public static readonly DriverPackage Bt = new DriverPackage("BthPS3", "BthPS3", "Bluetooth para DualShock 3 compatível",
            "BthPS3", "3.2.1", "Nefarius_BthPS3_Drivers_x64_arm64_v{0}.msi", "704dbfc3e7fe961b255ed53aadc21c730cc5c250686eb29fbb6c82c34bfcc1be");
        public static readonly DriverPackage Usb = new DriverPackage("usbip-win2", "USB/IP", "Xbox One e Series via VIIPER · versão 0.9.8.0",
            "usbip2_ude", "0.9.8.0", "USBip-{0}-x64.exe", "81f426741f7ee2ed991febe24a22daca8400b6ae2f171054e3fb404897e15d39");
        public static readonly DriverPackage[] All = { Bus, Hide, Ds, Bt, Usb };
        private DriverPackage(string id, string title, string purpose, string service, string version, string pattern, string hash)
        {
            Id = id; Title = title; Purpose = purpose; Service = service; Pattern = pattern; Hash = hash;
            Repository = id == "usbip-win2" ? "vadimgrn/" + id : "nefarius/" + id;
            Bundled = new Version(version);
        }

        public string Releases { get { return "https://github.com/" + Repository + "/releases"; } }
        public string Tag(Version version)
        {
            if (this == Usb) return "v." + version;
            if (this == Hide) return "v" + version + ".0";
            return (this == Bus ? "v" : "setup-v") + version;
        }
        public string FileName(Version version) { return String.Format(Pattern, version); }
        public string Url(Version version) { return Releases + "/download/" + Tag(version) + "/" + FileName(version); }
        public string Publisher { get { return this == Usb ? "Cloudyne Systems (Scheibling Consulting AB)" : "Nefarius Software Solutions e.U."; } }
        public static string UsbTool { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "USBip", "usbip.exe"); } }

        public Version ParseTag(Uri location)
        {
            if (location == null || !location.IsAbsoluteUri || !location.AbsoluteUri.StartsWith(Releases + "/tag/", StringComparison.Ordinal))
                throw new InvalidDataException("Redirecionamento de versão inesperado.");
            string tag = location.Segments.Last();
            Version found = ParseVersion(tag);
            if (found == null || Tag(found) != tag || found.Major != Bundled.Major)
                throw new InvalidDataException("Versão sem compatibilidade confirmada. Consulte o lançamento oficial.");
            return found;
        }

        public Version ParseVersion(string value)
        {
            var match = Regex.Match(value ?? "", @"(\d+\.\d+\.\d+(?:\.\d+)?)");
            Version parsed;
            if (!match.Success || !Version.TryParse(match.Value, out parsed)) return null;
            if (this != Usb && parsed.Revision == 0) return new Version(parsed.ToString(3));
            return parsed;
        }

        internal bool Matches(string name)
        {
            if (this == Usb) return Regex.IsMatch(name, @"^USBip(?:-win2)?(?:\s+.*)?$", RegexOptions.IgnoreCase);
            string clean = Regex.Replace(name, @"^(Nefarius )?", "", RegexOptions.IgnoreCase);
            string prefix = this == Bus ? "ViGEm Bus Driver" : Id;
            return clean.Equals(prefix, StringComparison.OrdinalIgnoreCase)
                || clean.StartsWith(prefix + " ", StringComparison.OrdinalIgnoreCase);
        }
    }

    internal sealed class DriverRecord
    {
        public readonly DriverPackage Package;
        public Version Installed, Available;
        public bool Registered, Incomplete, Required, Recommended, Cached;
        public string RepairCode, QueryError;
        public bool CanUpdate { get { return Package != DriverPackage.Usb && Installed != null && Available > Installed && !Incomplete; } }
        public bool Missing { get { return !Registered && !Incomplete; } }
        public bool CanInstall { get { return Missing || CanUpdate; } }
        public DriverRecord(DriverPackage package) { Package = package; Available = package.Bundled; }

        public string State
        {
            get
            {
                if (Incomplete) return "Verificar instalação";
                if (Missing) return Required ? "Ausente" : Recommended ? "Recomendado" : "Opcional";
                if (Installed == null) return "Versão incerta";
                if (Package == DriverPackage.Usb && Installed != Available) return "Incompatível";
                if (CanUpdate) return Cached ? "Baixado" : "Atualização";
                return "Instalado";
            }
        }
    }

    internal sealed class DriverInventory
    {
        public readonly DriverRecord[] Items = DriverPackage.All.Select(p => new DriverRecord(p)).ToArray();
        public bool Legacy, Bluetooth;
        public DriverRecord this[DriverPackage package] { get { return Items.First(item => item.Package == package); } }

        internal static bool HasService(string service)
        {
            using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + service))
                return key != null && !Object.Equals(key.GetValue("Start"), 4);
        }

        public static DriverInventory Scan()
        {
            var scan = new DriverInventory();
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            using (var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
            using (var packages = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
            {
                if (packages == null) continue;
                foreach (string keyName in packages.GetSubKeyNames())
                using (var key = packages.OpenSubKey(keyName))
                {
                    if (key == null) continue;
                    string name = key.GetValue("DisplayName") as string;
                    if (String.IsNullOrEmpty(name)) continue;
                    foreach (var entry in scan.Items.Where(row => row.Package.Matches(name)))
                    {
                        var version = entry.Package.ParseVersion(key.GetValue("DisplayVersion") as string);
                        if (entry.Registered && (version == null || entry.Installed != null && version <= entry.Installed)) continue;
                        entry.Registered = true;
                        entry.Installed = version;
                        entry.RepairCode = null;
                        Guid code;
                        if (Object.Equals(key.GetValue("WindowsInstaller"), 1) && !Object.Equals(key.GetValue("NoRepair"), 1)
                            && Guid.TryParseExact(keyName, "B", out code) && String.Equals(key.GetValue("Publisher") as string,
                                entry.Package.Publisher, StringComparison.OrdinalIgnoreCase))
                            entry.RepairCode = code.ToString("B");
                    }
                }
            }
            foreach (var entry in scan.Items)
            {
                var p = entry.Package;
                bool driver = HasService(p.Service);
                bool payload = p == DriverPackage.Usb ? File.Exists(DriverPackage.UsbTool) :
                    p == DriverPackage.Hide ? File.Exists(HideCli("x64")) || File.Exists(HideCli("")) : driver;
                entry.Incomplete = entry.Registered ? !payload || !driver : driver || payload;
            }
            scan.Legacy = HasService("ScpVBus") || HasService("HidGuardian");
            scan.Bluetooth = HasService("BTHUSB");
            return scan;
        }

        private static string HideCli(string arch)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Nefarius Software Solutions", "HidHide", arch, "HidHideCLI.exe");
        }

        public void Recommend(OutputMode mode, bool hide, bool bluetooth)
        {
            bool modern = mode == OutputMode.XboxOne || mode == OutputMode.XboxSeries;
            bool converts = mode != OutputMode.Direct;
            this[DriverPackage.Bus].Required = converts && !modern;
            this[DriverPackage.Usb].Required = modern;
            this[DriverPackage.Hide].Required = converts && hide;
            this[DriverPackage.Bt].Recommended = bluetooth;
        }

        public IEnumerable<string> Diagnostics()
        {
            if (Legacy) yield return "ScpVBus ou HidGuardian detectado. Verifique possíveis conflitos de ocultação e emulação.";
            if (this[DriverPackage.Usb].State == "Incompatível")
                yield return "O VIIPER exige USB/IP 0.9.8.0. A Central preserva a versão instalada. Use Xbox 360 se precisar manter outro USB/IP.";
            if (this[DriverPackage.Bt].Recommended && !Bluetooth)
                yield return "Confira se há um adaptador Bluetooth compatível antes de instalar BthPS3.";
            foreach (var item in Items.Where(i => i.Incomplete))
                yield return item.Package.Title + " tem registro ou arquivos incompletos. Verifique o instalador oficial e o Gerenciador de Dispositivos.";
            foreach (var item in Items.Where(i => i.Required && i.Missing))
                yield return item.Package.Title + " é necessário para a configuração selecionada.";
        }
    }
}
