using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PlayParaXbox
{
    internal sealed class SteamControllerFilter
    {
        private static readonly Regex Entry = new Regex(@"(?im)^[ \t]*""controller_blacklist""[ \t]+""([^""\r\n]*)""[ \t]*(?=\r?$)");
        private static readonly Regex HardwareIdPattern = new Regex(@"^(?<vendor>[0-9a-f]{4}):(?<product>[0-9a-f]{4})$", RegexOptions.IgnoreCase);
        private readonly string path;

        public SteamControllerFilter(string path)
        {
            this.path = path;
        }

        public static SteamControllerFilter Find()
        {
            try
            {
                using (var steam = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    string folder = steam == null ? null : steam.GetValue("SteamPath") as string;
                    if (!String.IsNullOrWhiteSpace(folder) && Path.IsPathRooted(folder))
                    {
                        string config = Path.Combine(folder, "config", "config.vdf");
                        if (File.Exists(config) && File.Exists(Path.Combine(folder, "steam.exe")))
                            return new SteamControllerFilter(config);
                    }
                }
            }
            catch (SecurityException) { }
            catch (ArgumentException) { }
            string standard = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
            string fallback = Path.Combine(standard, "config", "config.vdf");
            return File.Exists(fallback) && File.Exists(Path.Combine(standard, "steam.exe"))
                ? new SteamControllerFilter(fallback) : null;
        }

        public HashSet<string> ReadHiddenIds()
        {
            return ReadIds(FindEntry(File.ReadAllText(path)));
        }

        public void SetHidden(string hardwareId, bool hidden)
        {
            EnsureSteamClosed();
            byte[] original = File.ReadAllBytes(path);
            bool bom = original.Length >= 3 && original[0] == 0xef && original[1] == 0xbb && original[2] == 0xbf;
            var encoding = new UTF8Encoding(bom, true);
            int offset = bom ? 3 : 0;
            string text = encoding.GetString(original, offset, original.Length - offset);
            string updated = Change(text, hardwareId, hidden);
            if (updated == text)
                return;

            string temporary = path + ".playparaxbox-" + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, updated, encoding);
                EnsureSteamClosed();
                if (!File.ReadAllBytes(path).SequenceEqual(original))
                    throw new InvalidOperationException("O arquivo da Steam mudou durante a leitura. Tente novamente.");
                string backup = path + ".playparaxbox-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".bak";
                File.Replace(temporary, path, backup);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }

        internal static string NormalizeId(string hardwareId)
        {
            var match = HardwareIdPattern.Match(hardwareId ?? "");
            if (!match.Success)
                return null;
            return Convert.ToUInt16(match.Groups["vendor"].Value, 16).ToString("x") + "/"
                + Convert.ToUInt16(match.Groups["product"].Value, 16).ToString("x");
        }

        private static Match FindEntry(string text)
        {
            var entries = Entry.Matches(text);
            if (entries.Count > 1)
                throw new InvalidOperationException("A configuração da Steam contém mais de uma lista de controles ocultos.");
            if (entries.Count == 0 && Regex.IsMatch(text, @"(?im)^[ \t]*""controller_blacklist""(?=[ \t\r\n]|$)"))
                throw new InvalidOperationException("A lista de controles ocultos está em um formato diferente do esperado.");
            return entries.Count == 1 ? entries[0] : null;
        }

        private static IEnumerable<string> Entries(Match entry)
        {
            return entry != null ? entry.Groups[1].Value.Split(',') : Enumerable.Empty<string>();
        }

        private static HashSet<string> ReadIds(Match entry)
        {
            return new HashSet<string>(Entries(entry).Select(NormalizeEntry).Where(id => id != null));
        }

        private static string NormalizeEntry(string entry)
        {
            string[] parts = entry.Trim().Split('/');
            if (parts.Length != 2 || parts.Any(part => part.Length == 0 || part.Length > 4))
                return null;
            return NormalizeId(parts[0].PadLeft(4, '0') + ":" + parts[1].PadLeft(4, '0'));
        }

        internal static string Change(string text, string hardwareId, bool hidden)
        {
            string id = NormalizeId(hardwareId);
            if (id == null)
                throw new ArgumentException("O controle não tem um par de identificadores USB válido.", "hardwareId");
            var entry = FindEntry(text);
            if (ReadIds(entry).Contains(id) == hidden)
                return text;

            if (entry != null)
            {
                var entries = Entries(entry).Where(item => !String.IsNullOrWhiteSpace(item) && NormalizeEntry(item) != id).ToList();
                if (hidden)
                    entries.Add(id);
                var value = entry.Groups[1];
                return text.Substring(0, value.Index) + String.Join(",", entries) + text.Substring(value.Index + value.Length);
            }

            int end = text.TrimEnd().Length - 1;
            if (end <= 0 || text[end] != '}' || (text[end - 1] != '\n' && text[end - 1] != '\r'))
                throw new InvalidOperationException("O arquivo da Steam não tem o formato esperado.");
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            return text.Insert(end, "\t\"controller_blacklist\"\t\t\"" + id + "\"" + newline);
        }

        private static void EnsureSteamClosed()
        {
            var running = Process.GetProcessesByName("steam");
            foreach (var process in running)
                process.Dispose();
            if (running.Length != 0)
                throw new InvalidOperationException("Feche a Steam pelo menu Steam → Sair. Depois aplique a visibilidade aqui e abra a Steam novamente.");
        }
    }
}
