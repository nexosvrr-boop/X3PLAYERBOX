using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PlayParaXbox
{
    internal sealed class HidHideSession : IDisposable
    {
        private const string DeviceRule = "--dev-hide ";
        private const string AppRule = "--app-reg ";
        private const string CloakOn = "--cloak-on";
        private const string CloakOff = "--cloak-off";
        private static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;
        private readonly string executable;
        private readonly string journalPath;
        private readonly string application;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private HashSet<string> applied;
        private long retryAt;
        private bool recovered;

        private sealed class Settings
        {
            public HashSet<string> Devices = new HashSet<string>(Comparer);
            public HashSet<string> Apps = new HashSet<string>(Comparer);
            public bool Active;
            public bool Inverted;
        }

        private sealed class Journal
        {
            public HashSet<string> Devices = new HashSet<string>(Comparer);
            public string App;
            public bool Activated;
        }

        public string Error { get; private set; }
        public int HiddenCount { get { return applied == null ? 0 : applied.Count; } }
        public bool Available { get { return File.Exists(executable); } }

        public HidHideSession(string application)
        {
            this.application = application;
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Nefarius Software Solutions", "HidHide");
            executable = Path.Combine(root, "x64", "HidHideCLI.exe");
            if (!File.Exists(executable))
                executable = Path.Combine(root, "HidHideCLI.exe");
            journalPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PlayParaXbox", "hidhide-sessao.txt");
            Sync(Enumerable.Empty<string>());
        }

        public static bool IsPhysicalHid(string instance)
        {
            return !String.IsNullOrWhiteSpace(instance)
                && instance.StartsWith(@"HID\", StringComparison.OrdinalIgnoreCase)
                && instance.IndexOf("&IG_", StringComparison.OrdinalIgnoreCase) < 0
                && instance.IndexOfAny(new[] { '"', '\r', '\n' }) < 0;
        }

        public void Sync(IEnumerable<string> instances)
        {
            var desired = new HashSet<string>(instances.Where(IsPhysicalHid), Comparer);
            if ((applied != null && applied.SetEquals(desired)) || clock.ElapsedMilliseconds < retryAt)
                return;
            try
            {
                if (!recovered && desired.Count > 0)
                    Apply(new HashSet<string>(Comparer));
                Apply(desired);
                recovered = true;
                applied = desired;
                Error = null;
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is Win32Exception
                    || ex is InvalidOperationException || ex is TimeoutException))
                    throw;
                applied = null;
                retryAt = clock.ElapsedMilliseconds + 2000;
                Error = "HidHide · " + ex.Message;
            }
        }

        private void Apply(HashSet<string> desired)
        {
            bool hasJournal = File.Exists(journalPath);
            if (!hasJournal && desired.Count == 0)
                return;
            if (!Available)
                throw new InvalidOperationException("cliente ausente. Instale o HidHide para ocultar os controles físicos.");

            Journal owned = ReadJournal();
            Settings current = ReadSettings();
            var commands = new List<string>();
            if (desired.Count > 0)
            {
                if (current.Inverted)
                    throw new InvalidOperationException("lista invertida ativa. Use o modo normal para evitar entradas duplicadas.");
                if (!current.Active && current.Devices.Except(owned.Devices, Comparer).Except(desired, Comparer).Any())
                    throw new InvalidOperationException("existem regras desativadas de outros dispositivos.");
                if (!current.Apps.Contains(application))
                {
                    owned.App = application;
                    commands.Add(AppRule + Quote(application));
                }
                var added = desired.Except(current.Devices, Comparer).ToArray();
                owned.Devices.UnionWith(added);
                commands.AddRange(added.Select(device => DeviceRule + Quote(device)));
                if (!current.Active)
                {
                    owned.Activated = true;
                    commands.Add(CloakOn);
                }
            }

            string[] removed = owned.Devices.Except(desired, Comparer).ToArray();
            commands.AddRange(removed.Where(current.Devices.Contains).Select(device => "--dev-unhide " + Quote(device)));
            if (desired.Count == 0)
            {
                if (owned.Activated && current.Active && !current.Devices.Except(removed, Comparer).Any())
                    commands.Add(CloakOff);
                if (owned.App != null && current.Apps.Contains(owned.App))
                    commands.Add("--app-unreg " + Quote(owned.App));
            }

            if (commands.Count > 0)
            {
                if (desired.Count > 0)
                    WriteJournal(owned);
                Run(String.Join(" ", commands));
                Settings verified = ReadSettings();
                if (!desired.IsSubsetOf(verified.Devices) || (desired.Count > 0 && !verified.Active)
                    || removed.Any(verified.Devices.Contains))
                    throw new InvalidOperationException("o driver não confirmou a visibilidade dos controles.");
            }

            if (desired.Count == 0)
                File.Delete(journalPath);
            else if (removed.Length > 0)
            {
                owned.Devices.ExceptWith(removed);
                WriteJournal(owned);
            }
        }

        private Settings ReadSettings()
        {
            string[] lines = Run("--cloak-state --inv-state --app-list --dev-list").Split('\n')
                .Select(line => line.Trim()).ToArray();
            if ((!lines.Contains(CloakOn) && !lines.Contains(CloakOff))
                || (!lines.Contains("--inv-on") && !lines.Contains("--inv-off")))
                throw new InvalidOperationException("não foi possível ler o estado do driver.");
            var state = new Settings();
            foreach (string line in lines)
            {
                if (line.StartsWith(DeviceRule, StringComparison.Ordinal))
                    state.Devices.Add(line.Substring(DeviceRule.Length).Trim('"'));
                if (line.StartsWith(AppRule, StringComparison.Ordinal))
                    state.Apps.Add(line.Substring(AppRule.Length).Trim('"'));
                state.Active |= line == CloakOn;
                state.Inverted |= line == "--inv-on";
            }
            return state;
        }

        private Journal ReadJournal()
        {
            var journal = new Journal();
            if (!File.Exists(journalPath))
                return journal;
            string[] lines = File.ReadAllLines(journalPath);
            journal.Activated = lines.Contains(CloakOn);
            journal.App = lines.FirstOrDefault(line => line.StartsWith(AppRule, StringComparison.Ordinal));
            if (journal.App != null)
            {
                journal.App = journal.App.Substring(AppRule.Length);
                if (!IsSameApplication(journal.App, application)
                    || !Path.IsPathRooted(journal.App) || journal.App.Contains("\""))
                    throw new InvalidOperationException("registro de recuperação inválido.");
            }
            journal.Devices.UnionWith(lines.Where(IsPhysicalHid));
            return journal;
        }

        internal static bool IsSameApplication(string previous, string current)
        {
            previous = Path.GetFileName(previous);
            current = Path.GetFileName(current);
            return Comparer.Equals(previous, current) ||
                (Comparer.Equals(previous, "PlayParaXbox.exe") && Comparer.Equals(current, "X3PLAYERBOX.exe"));
        }

        private void WriteJournal(Journal journal)
        {
            var lines = new List<string>();
            if (journal.Activated)
                lines.Add(CloakOn);
            if (journal.App != null)
                lines.Add(AppRule + journal.App);
            lines.AddRange(journal.Devices);
            Directory.CreateDirectory(Path.GetDirectoryName(journalPath));
            string temporary = journalPath + ".tmp";
            try
            {
                File.WriteAllLines(temporary, lines);
                if (File.Exists(journalPath))
                    File.Replace(temporary, journalPath, null);
                else
                    File.Move(temporary, journalPath);
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        private string Run(string arguments)
        {
            var start = new ProcessStartInfo(executable, arguments)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (Process process = Process.Start(start))
            {
                Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                Task<string> stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(3000))
                {
                    process.Kill();
                    throw new TimeoutException("o cliente demorou demais para responder.");
                }
                string diagnostic = stderr.GetAwaiter().GetResult().Trim();
                if (process.ExitCode != 0 || diagnostic.Length > 0)
                    throw new InvalidOperationException(diagnostic.Length > 0 ? diagnostic : "falha ao consultar o driver.");
                return stdout.GetAwaiter().GetResult();
            }
        }

        private static string Quote(string value)
        {
            return "\"" + value + "\"";
        }

        public void Dispose()
        {
            retryAt = 0;
            Sync(Enumerable.Empty<string>());
        }
    }
}
