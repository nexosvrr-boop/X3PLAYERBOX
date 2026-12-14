using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace PlayParaXbox
{
    internal sealed class BackupProfile
    {
        public readonly string File;
        public readonly string Name;

        public BackupProfile(string file, string name) { File = file; Name = name; }
        public override string ToString() { return Name; }
    }

    internal sealed class BackupStore
    {
        private static readonly string[] Settings =
            { "jogos.xml", "perfis-controles.xml", "saida-preferida.txt", "biblioteca-preferencias.txt", InterfaceStyle.FileName, RunnaPreferences.FileName, PlayData.FileName };
        private const string Header = "perfil.txt";
        private const string Format = "X3PLAYERBOX-BACKUP-1";
        private const long MaxEntry = 8L * 1024 * 1024;
        private const long MaxBackup = 512L * 1024 * 1024;
        private readonly string folder;
        private readonly string profiles;
        private readonly string pending;

        public BackupStore(string folder)
        {
            this.folder = Path.GetFullPath(folder);
            profiles = Path.Combine(this.folder, "backups");
            pending = Path.Combine(profiles, "restauracao-pendente.zip");
        }

        public BackupProfile[] List()
        {
            if (!Directory.Exists(profiles))
                return new BackupProfile[0];
            EnsurePlain(profiles);
            return Directory.EnumerateFiles(profiles, "*.zip").Where(path => IsKey(Path.GetFileNameWithoutExtension(path)))
                .Select(path =>
                {
                    try
                    {
                        using (var archive = Open(path))
                            return new BackupProfile(path, ReadName(archive));
                    }
                    catch (Exception ex)
                    {
                        if (!(ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is ArgumentException))
                            throw;
                        return new BackupProfile(path, "Perfil indisponível · " + Path.GetFileNameWithoutExtension(path).Substring(0, 8));
                    }
                }).OrderBy(profile => profile.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }

        public BackupProfile Create(string name)
        {
            name = ValidateName(name);
            string path = NextProfile();
            Snapshot(path, name);
            return new BackupProfile(path, name);
        }

        public BackupProfile Import(string file)
        {
            string path = NextProfile();
            string name = null;
            WriteFile(path, temporary =>
            {
                CopyFile(file, temporary);
                WithExtracted(temporary, (staged, profileName) =>
                {
                    ValidateSettings(staged);
                    name = profileName;
                });
            });
            return new BackupProfile(path, name);
        }

        public BackupProfile Rename(BackupProfile profile, string name)
        {
            name = ValidateName(name);
            if (profile.Name == name)
                return profile;
            WriteFile(profile.File, temporary =>
            {
                using (var backup = Open(profile.File))
                using (var archive = new ZipArchive(File.Create(temporary), ZipArchiveMode.Create))
                {
                    ReadName(backup);
                    WriteHeader(archive, name);
                    foreach (var entry in backup.Entries.Where(entry => entry.FullName != Header))
                        using (var input = entry.Open())
                        using (var output = archive.CreateEntry(entry.FullName, CompressionLevel.Optimal).Open())
                            CopyEntry(input, output, entry.Length);
                }
            });
            return new BackupProfile(profile.File, name);
        }

        public void Export(BackupProfile profile, string destination)
        {
            destination = Path.GetFullPath(destination);
            if (String.Equals(Path.GetDirectoryName(destination), profiles, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Escolha uma pasta fora da pasta interna de backups.");
            using (var archive = Open(profile.File))
                ReadName(archive);
            WriteFile(destination, temporary => CopyFile(profile.File, temporary));
        }

        public void Delete(BackupProfile profile)
        {
            File.Delete(profile.File);
        }

        public void Restore(BackupProfile profile)
        {
            Recover();
            WithExtracted(profile.File, (staged, name) =>
            {
                ValidateSettings(staged);
                Snapshot(pending, "Configuração anterior");
                try
                {
                    Apply(staged, true);
                    File.Delete(pending);
                }
                catch
                {
                    Recover();
                    throw;
                }
            });
        }

        public void Recover()
        {
            if (!File.Exists(pending))
                return;
            EnsurePlain(profiles);
            WithExtracted(pending, (staged, name) => Apply(staged));
            File.Delete(pending);
        }

        public bool RecoveryPending { get { return File.Exists(pending); } }

        private string NextProfile()
        {
            Directory.CreateDirectory(profiles);
            EnsurePlain(profiles);
            return Path.Combine(profiles, NewKey() + ".zip");
        }

        private void Snapshot(string path, string name)
        {
            WriteFile(path, temporary =>
            {
                using (var archive = new ZipArchive(File.Create(temporary), ZipArchiveMode.Create))
                {
                    WriteHeader(archive, name);
                    long total = 0;
                    foreach (string relative in StateFiles(folder))
                    {
                        string source = Path.Combine(folder, relative);
                        EnsurePlain(source);
                        using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        {
                            total += input.Length;
                            if (total > MaxBackup || input.Length > MaxEntry)
                                throw new InvalidDataException("As configurações ou capas excedem o limite de tamanho do backup.");
                            using (var output = archive.CreateEntry(relative, CompressionLevel.Optimal).Open())
                                CopyEntry(input, output, input.Length);
                        }
                    }
                }
            });
        }

        private void WithExtracted(string file, Action<string, string> use)
        {
            Directory.CreateDirectory(profiles);
            EnsurePlain(profiles);
            string staged = Path.Combine(profiles, "leitura-" + NewKey());
            Directory.CreateDirectory(staged);
            try
            {
                string name;
                using (var archive = Open(file))
                {
                    name = ReadName(archive);
                    long total = 0;
                    var names = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var entry in archive.Entries)
                    {
                        string relative = entry.FullName;
                        total += entry.Length;
                        if (!names.Add(relative) || total > MaxBackup || entry.Length > MaxEntry
                            || relative != Header && !Settings.Contains(relative) && !IsCover(relative))
                            throw new InvalidDataException("O ZIP contém arquivos inesperados, duplicados ou grandes demais.");
                        if (relative == Header)
                            continue;
                        string path = Path.Combine(staged, relative);
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        using (var input = entry.Open())
                        using (var output = File.Create(path))
                            CopyEntry(input, output, entry.Length);
                    }
                }
                use(staged, name);
            }
            finally
            {
                try { Directory.Delete(staged, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private void Apply(string staged, bool preserveLegacyVoice = false)
        {
            string[] incoming = StateFiles(staged).ToArray();
            string[] previous = StateFiles(folder).ToArray();
            foreach (string relative in incoming)
            {
                string destination = Path.Combine(folder, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                WriteFile(destination, temporary => CopyFile(Path.Combine(staged, relative), temporary));
            }
            foreach (string relative in previous.Except(incoming, StringComparer.OrdinalIgnoreCase))
                if (!preserveLegacyVoice || relative != RunnaPreferences.FileName)
                    File.Delete(Path.Combine(folder, relative));
        }

        private static IEnumerable<string> StateFiles(string root)
        {
            foreach (string setting in Settings)
                if (File.Exists(Path.Combine(root, setting)))
                    yield return setting;
            string covers = Path.Combine(root, "capas");
            if (!Directory.Exists(covers))
                yield break;
            EnsurePlain(covers);
            foreach (string path in Directory.EnumerateFiles(covers))
            {
                string relative = "capas/" + Path.GetFileName(path);
                if (IsCover(relative))
                    yield return relative;
            }
        }

        private static void ValidateSettings(string staged)
        {
            PlayData.Load(staged, true);
            new GameLibrary(Path.Combine(staged, "jogos.xml"));
            var store = new ProfileStore(Path.Combine(staged, "perfis-controles.xml"));
            if (store.LoadError != null)
                throw new InvalidDataException(store.LoadError);
        }

        private static ZipArchive Open(string path)
        {
            EnsurePlain(path);
            var stream = File.OpenRead(path);
            try
            {
                if (stream.Length > MaxBackup + MaxEntry)
                    throw new InvalidDataException("O ZIP excede o limite de tamanho do backup.");
                return new ZipArchive(stream, ZipArchiveMode.Read);
            }
            catch { stream.Dispose(); throw; }
        }

        private static string ReadName(ZipArchive archive)
        {
            var entry = archive.GetEntry(Header);
            if (entry == null || entry.Length > 512)
                throw new InvalidDataException("Selecione um ZIP de backup do X3PLAYERBOX.");
            using (var data = new MemoryStream())
            {
                using (var stream = entry.Open())
                    CopyEntry(stream, data, entry.Length);
                data.Position = 0;
                using (var reader = new StreamReader(data, Encoding.UTF8))
                {
                    if (reader.ReadLine() != Format)
                        throw new InvalidDataException("Formato de backup desconhecido.");
                    return ValidateName(reader.ReadLine());
                }
            }
        }

        private static void WriteHeader(ZipArchive archive, string name)
        {
            using (var writer = new StreamWriter(archive.CreateEntry(Header).Open(), new UTF8Encoding(false)))
            {
                writer.WriteLine(Format);
                writer.WriteLine(name);
            }
        }

        private static string ValidateName(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0 || name.Length > 100 || name.Any(Char.IsControl))
                throw new ArgumentException("Informe um nome de perfil de até 100 caracteres.");
            return name;
        }

        private static void EnsurePlain(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("O backup não pode acessar um link de sistema de arquivos.");
        }

        private static bool IsCover(string name)
        {
            return name.Length == 42 && name.StartsWith("capas/", StringComparison.Ordinal)
                && (name.EndsWith(".jpg", StringComparison.Ordinal) || name.EndsWith(".png", StringComparison.Ordinal)) && IsKey(name.Substring(6, 32));
        }

        private static bool IsKey(string name)
        {
            Guid key;
            return Guid.TryParseExact(name, "N", out key) && key.ToString("N") == name;
        }

        private static string NewKey() { return Guid.NewGuid().ToString("N"); }

        internal static void WriteFile(string path, Action<string> write)
        {
            string temporary = path + "." + NewKey() + ".tmp";
            try
            {
                write(temporary);
                if (File.Exists(path))
                {
                    EnsurePlain(path);
                    File.Replace(temporary, path, null);
                }
                else
                    File.Move(temporary, path);
            }
            finally { File.Delete(temporary); }
        }

        private static void CopyFile(string source, string destination)
        {
            using (var input = File.OpenRead(source))
            {
                if (input.Length > MaxBackup + MaxEntry)
                    throw new InvalidDataException("O arquivo excede o limite de tamanho do backup.");
                using (var output = File.Create(destination))
                    CopyEntry(input, output, input.Length);
            }
        }

        private static void CopyEntry(Stream input, Stream output, long length)
        {
            var buffer = new byte[32 * 1024];
            int count;
            while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
            {
                length -= count;
                if (length < 0)
                    throw new InvalidDataException("O tamanho de um arquivo no backup é inválido.");
                output.Write(buffer, 0, count);
            }
            if (length != 0)
                throw new InvalidDataException("O backup está incompleto.");
        }
    }
}
