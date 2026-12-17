using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Text.RegularExpressions;
using System.Threading;

namespace PlayParaXbox
{
    // A scan only proposes shortcuts. It never runs an executable or changes the library.
    internal sealed class GameSearch
    {
        internal sealed class Match
        {
            internal readonly string Name;
            internal readonly string[] Paths;
            internal Match(IEnumerable<string> paths)
            {
                Paths = paths.OrderBy(Rank).ThenBy(p => p.Length).ThenBy(p => p, Comparer).ToArray();
                Name = DisplayName(Paths[0]);
            }

            internal GameEntry Entry(int index)
            {
                return new GameEntry(Paths[index], Name == Path.GetFileNameWithoutExtension(Paths[index]) ? null : Name);
            }
        }

        internal sealed class Result
        {
            internal Match[] Games;
            internal int Folders, Skipped, Existing, Auxiliary;
        }

        private static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;
        private static readonly HashSet<string> Support = new HashSet<string>(new[] {
            "_CommonRedist", "CommonRedist", "_Redist", "Redist", "Redistributables", "Redistributable",
            "DirectX", "DirectXRedist", "DXRedist", "DotNet", "VCRedist", "Prerequisites", "Prereqs",
            "EasyAntiCheat", "EasyAntiCheat_EOS", "BattlEye", "AntiCheat", "CrashReportClient",
            "Installer", "Installers", "__Installer", "Uninstall", "Support", "_Support", "UnityCrashHandler",
            "Instaladores", "Instalador", "Pré-requisitos", "Utilitários", "Redistribuíveis",
            "Engine", "MonoBleedingEdge", "steamworks_shared", "NVIDIA", "PhysX", "WebView2",
            "System Volume Information", "$Recycle.Bin", ".git", "node_modules", "DotNetRedist",
            "VC_Redist", "redists", "Prereq", "EasyAntiCheatSetup", "CrashReporter"
        }, Comparer);
        private static readonly HashSet<string> BinaryFolders = new HashSet<string>(new[] {
            "bin", "bin32", "bin64", "Binaries", "x64", "x86", "Win32", "Win64", "Win_x64", "Win_x86",
            "Windows", "WindowsNoEditor", "Release", "amd64", "retail"
        }, Comparer);
        private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        // Match common support programs, not arbitrary substrings inside real titles.
        private static readonly Regex Helper = new Regex(
            @"^(?:unins\d*$|uninstall|unwise|uninst|install|setup|isdone|dxsetup|dxwebsetup|vc_?redist|" +
            @"dotnet|directx|ndp\d|ue[45]?prereq|easyanticheat|beservice|battleye|start_protected_game|" +
            @"unitycrashhandler|crashreport|crashpad|crashhandler|cefsubprocess|unrealcefsubprocess|" +
            @"unitymodmanager|steamerrorreporter|steamwebhelper|steamservice|shadercompileworker|" +
            @"crashsender|oalinst|physx|pythonw?\d*$|msiexec$|7za?$|dxdiag$|goggalaxy|galaxyclient|" +
            @"eadesktop|epicgameslauncher|ue4editor|unrealeditor|gamelauncher|crashuploader|unarc|" +
            @"steam$|steamcmd$|steamclient|steam_api|eac_launcher|(?:des)?instala(?:r|dor|ção)|atualizador|configurador)" +
            @"|(?:^|[\s._-])(?:patch|settings|options|editor|config(?:uration)?|server|dedicated|repair|support|" +
            @"benchmark|redistributable|prereq|redist|tools?|language|helper|reporter|service|launcher|update|" +
            @"updater|installer|setup|install|uninstall|unins\d*|crash|anticheat)(?:[\s._-]|$)" +
            @"|(?:uninstall(?:er)?|installer|setup|crashreport(?:er|client)?|crashhandler|crashpad_handler|" +
            @"anticheat|updater|patcher|config(?:tool|urator)?|launcher|dedicatedserver|webhelper|helper|" +
            @"benchmark|bugreport|errorreporter|configuração|configurador|atualizador|(?:des)?instala(?:r|dor))(?:[._ -]*(?:win|x)?\d+)?$", Options);
        private static readonly Regex Variant = new Regex(
            @"(?:[ ._-]+(?:win(?:32|64)|x(?:64|86)|(?:32|64)bit|shipping|dx(?:9|10|11|12)|d3d(?:9|10|11|12)|vulkan))+$", Options);
        private static readonly Regex Generic = new Regex(@"^(game|app|start|play|main|win32|win64|shipping)$", Options);

        private static string Stem(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            string stem = Variant.Replace(name, "");
            return String.IsNullOrWhiteSpace(stem) ? name : stem;
        }

        private static string InstallFolder(string path)
        {
            string folder = Path.GetDirectoryName(path);
            while (BinaryFolders.Contains(Path.GetFileName(folder)))
                folder = Path.GetDirectoryName(folder);
            return folder;
        }

        // Include the install directory so titles with the same file name on different disks survive.
        internal static string Identity(string path)
        {
            string folder = InstallFolder(path);
            string stem = Stem(path);
            // Unreal sometimes places the shipping build in a second, identically named folder.
            if (Comparer.Equals(Path.GetFileName(folder), stem) &&
                Comparer.Equals(Path.GetFileName(Path.GetDirectoryName(folder)), stem))
                folder = Path.GetDirectoryName(folder);
            return Path.Combine(folder, stem);
        }

        private static int Rank(string path)
        {
            string file = Path.GetFileNameWithoutExtension(path);
            if (!Variant.IsMatch(file)) return 0;
            if (file.IndexOf("shipping", StringComparison.OrdinalIgnoreCase) >= 0) return 3;
            return file.IndexOf("64", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 2;
        }

        private static string DisplayName(string path)
        {
            string name = Stem(path);
            string dir = Path.GetFileName(InstallFolder(path));
            if (Generic.IsMatch(name) && !String.IsNullOrWhiteSpace(dir)) name = dir;
            name = name.Replace('_', ' ').Trim();
            if (name.Length == 0 || name.Length > 120) return Path.GetFileNameWithoutExtension(path);
            return name;
        }

        internal static bool Unavailable(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException ||
                ex is ArgumentException || ex is NotSupportedException;
        }

        internal static string Normalize(string path)
        {
            if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
                Path.GetPathRoot(path).Length < 3 || path.StartsWith(@"\\?\") || path.StartsWith(@"\\.\"))
                throw new ArgumentException("Escolha uma pasta com caminho completo.");
            string full = Path.GetFullPath(path);
            return full.Length == Path.GetPathRoot(full).Length ? full : full.TrimEnd(Path.DirectorySeparatorChar);
        }

        private static bool PlainDirectory(DirectoryInfo folder)
        {
            // Also reject a selected location reached through an ancestor junction.
            var parent = folder.Parent;
            if (parent != null && !PlainDirectory(parent)) return false;
            return (File.GetAttributes(folder.FullName) & (FileAttributes.ReparsePoint | FileAttributes.Directory))
                == FileAttributes.Directory;
        }

        internal static bool CanRead(string file, string[] roots)
        {
            try
            {
                string full = Path.GetFullPath(file);
                if (!Comparer.Equals(Path.GetExtension(full), ".exe") ||
                    !roots.Any(root => full.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)))
                    return false;
                return PlainDirectory(new DirectoryInfo(Path.GetDirectoryName(full))) &&
                    (File.GetAttributes(full) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0;
            }
            catch (Exception ex) { if (!Unavailable(ex)) throw; return false; }
        }

        internal static Result Scan(IEnumerable<string> folders, IEnumerable<string> known, CancellationToken cancel,
            Action<int,int> progress = null)
        {
            var report = new Result();
            var pending = new Stack<DirectoryInfo>();
            var visited = new HashSet<string>(Comparer);
            var existing = new HashSet<string>(known.Select(Identity), Comparer);
            var alreadyListed = new HashSet<string>(Comparer);
            var candidates = new Dictionary<string,List<string>>(Comparer);
            var watch = Stopwatch.StartNew();
            // Prefer the spelling of the first selected path even when roots overlap.
            foreach (string requested in folders.Distinct(Comparer).Reverse())
            {
                cancel.ThrowIfCancellationRequested();
                try
                {
                    var root = new DirectoryInfo(Normalize(requested));
                    if (PlainDirectory(root)) pending.Push(root);
                    else report.Skipped++;
                }
                catch (Exception ex) { if (!Unavailable(ex)) throw; report.Skipped++; }
            }

            while (pending.Count != 0)
            {
                cancel.ThrowIfCancellationRequested();
                var directory = pending.Pop();
                if (!visited.Add(directory.FullName)) continue;
                try
                {
                    if ((File.GetAttributes(directory.FullName) & FileAttributes.ReparsePoint) != 0)
                    { report.Skipped++; continue; }
                    report.Folders++;
                    foreach (var item in directory.EnumerateFileSystemInfos())
                    {
                        cancel.ThrowIfCancellationRequested();
                        if (progress != null && watch.ElapsedMilliseconds >= 120)
                        {
                            progress(report.Folders, candidates.Count);
                            watch.Restart();
                        }
                        if ((item.Attributes & FileAttributes.ReparsePoint) != 0) { report.Skipped++; continue; }
                        var child = item as DirectoryInfo;
                        if (child != null)
                        {
                            if (!Support.Contains(child.Name)) pending.Push(child);
                            continue;
                        }
                        if (!Comparer.Equals(item.Extension, ".exe")) continue;
                        string file = item.FullName;
                        if (Helper.IsMatch(Path.GetFileNameWithoutExtension(file)))
                        { report.Auxiliary++; continue; }
                        string key = Identity(file);
                        if (existing.Contains(key)) { alreadyListed.Add(key); continue; }
                        List<string> choices;
                        if (!candidates.TryGetValue(key, out choices))
                            candidates.Add(key, choices = new List<string>());
                        choices.Add(file);
                    }
                }
                catch (Exception ex) { if (!Unavailable(ex)) throw; report.Skipped++; }
            }
            cancel.ThrowIfCancellationRequested();
            report.Existing = alreadyListed.Count;
            report.Games = candidates.Values.Select(paths => new Match(paths))
                .OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(g => g.Paths[0], Comparer).ToArray();
            return report;
        }
    }
}
