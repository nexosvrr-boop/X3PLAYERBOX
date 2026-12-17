using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace PlayParaXbox
{
    internal sealed class GameEntry
    {
        public readonly string Path;
        public readonly string CustomName;
        public readonly string CoverId;
        public readonly bool Favorite;
        public string DefaultName { get { return System.IO.Path.GetFileNameWithoutExtension(Path); } }
        public string Name { get { return CustomName ?? DefaultName; } }

        public GameEntry(string path, string name = null, string coverId = null, bool favorite = false)
        {
            Path = path;
            Favorite = favorite;
            CustomName = String.IsNullOrWhiteSpace(name) ? null : name.Trim();
            Guid key;
            CoverId = Guid.TryParseExact(coverId, "N", out key) ? key.ToString("N") : null;
        }
    }

    internal sealed class GameLibrary
    {
        private static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
        private const int MaxCharacters = 2000000;
        private readonly string file;
        private readonly string coverFolder;
        private List<GameEntry> games = new List<GameEntry>();

        public GameLibrary(string file)
        {
            this.file = Path.GetFullPath(file);
            coverFolder = Path.Combine(Path.GetDirectoryName(this.file), "capas");
            try
            {
                using (var reader = XmlReader.Create(this.file, new XmlReaderSettings
                    { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = MaxCharacters }))
                {
                    var root = XDocument.Load(reader).Root;
                    if (root == null || root.Name != "Jogos")
                        throw new XmlException("Formato da biblioteca desconhecido.");
                    games = root.Elements("Jogo").Select(item => new GameEntry(ExecutablePath((string)item.Attribute("caminho")),
                        (string)item.Attribute("nome"), (string)item.Attribute("capa"), (string)item.Attribute("favorito") == "1"))
                        .GroupBy(entry => entry.Path, Paths).Select(group => group.First()).ToList();
                }
            }
            catch (FileNotFoundException) { }
        }

        public IEnumerable<string> Games { get { return games.Select(entry => entry.Path); } }
        public IEnumerable<GameEntry> Entries { get { return games.AsReadOnly(); } }

        public string[] Add(IEnumerable<string> paths)
        {
            return AddEntries(paths.Select(path => new GameEntry(ExecutablePath(path))));
        }

        internal string[] AddFound(IEnumerable<GameEntry> selected, string[] roots, out int skipped)
        {
            var existing = new HashSet<string>(Games.Select(GameSearch.Identity), Paths);
            var valid = new List<GameEntry>();
            skipped = 0;
            foreach (var entry in selected)
            {
                if (!GameSearch.CanRead(entry.Path, roots) || !existing.Add(GameSearch.Identity(entry.Path)))
                {
                    skipped++;
                    continue;
                }
                valid.Add(entry);
            }
            return AddEntries(valid);
        }

        private string[] AddEntries(IEnumerable<GameEntry> entries)
        {
            var seen = new HashSet<string>(Games, Paths);
            var added = entries.Where(entry => seen.Add(entry.Path)).ToArray();
            foreach (var entry in added)
                if (!File.Exists(entry.Path))
                    throw new FileNotFoundException("O executável selecionado não está disponível.", entry.Path);
            if (added.Length > 0)
                Save(games.Concat(added).ToList());
            return added.Select(entry => entry.Path).ToArray();
        }

        public void Remove(string path)
        {
            var entry = games.FirstOrDefault(game => Paths.Equals(game.Path, path));
            if (entry == null)
                return;
            Save(games.Where(game => game != entry).ToList());
            DeleteUnusedCover(entry);
        }

        public GameEntry Relocate(string previousPath, string selectedFile)
        {
            var previous = games.FirstOrDefault(game => Paths.Equals(game.Path, previousPath));
            if (previous == null)
                throw new ArgumentException("O jogo já não está na biblioteca.");
            string path = ExecutablePath(selectedFile);
            if (!File.Exists(path))
                throw new FileNotFoundException("O executável selecionado não está disponível.", path);
            if (Paths.Equals(previous.Path, path))
                return previous;
            if (games.Any(game => Paths.Equals(game.Path, path)))
                throw new ArgumentException("Esse executável já está na biblioteca.");
            string name = previous.CustomName;
            if (name == null && previous.DefaultName != Path.GetFileNameWithoutExtension(path))
                name = previous.Name;
            var updated = new GameEntry(path, name, previous.CoverId, previous.Favorite);
            Save(games.Select(game => game == previous ? updated : game).ToList());
            return updated;
        }

        public void ToggleFavorite(GameEntry entry)
        {
            if (!games.Contains(entry)) return;
            var changed = new GameEntry(entry.Path, entry.CustomName, entry.CoverId, !entry.Favorite);
            Save(games.Select(game => game == entry ? changed : game).ToList());
        }

        public string CoverPath(GameEntry entry)
        {
            return entry.CoverId == null ? null : Path.Combine(coverFolder, entry.CoverId + ".jpg");
        }

        public GameEntry Edit(string path, string name, Bitmap newCover, bool restoreIcon)
        {
            var previous = games.FirstOrDefault(game => Paths.Equals(game.Path, path));
            if (previous == null)
                throw new ArgumentException("O jogo já não está na biblioteca.");
            name = (name ?? "").Trim();
            if (name == previous.DefaultName)
                name = "";
            if (name.Length > 120)
                throw new ArgumentException("Use até 120 caracteres no nome do jogo.");

            string coverId = restoreIcon ? null : previous.CoverId;
            if (newCover != null)
                coverId = Guid.NewGuid().ToString("N");
            var updated = new GameEntry(previous.Path, name, coverId, previous.Favorite);
            if (updated.CustomName == previous.CustomName && updated.CoverId == previous.CoverId)
                return previous;

            try
            {
                if (newCover != null)
                {
                    Directory.CreateDirectory(coverFolder);
                    newCover.Save(CoverPath(updated), ImageFormat.Jpeg);
                }
                Save(games.Select(game => game == previous ? updated : game).ToList());
            }
            catch
            {
                if (newCover != null)
                    DeleteUnusedCover(updated);
                throw;
            }
            DeleteUnusedCover(previous);
            return updated;
        }

        private void DeleteUnusedCover(GameEntry entry)
        {
            string cover = CoverPath(entry);
            if (cover == null || games.Any(game => game.CoverId == entry.CoverId))
                return;
            try { File.Delete(cover); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static ProcessStartInfo StartInfo(string file)
        {
            string path = ExecutablePath(file);
            if (!File.Exists(path))
                throw new FileNotFoundException("O executável não está disponível. Use Localizar executável para corrigir o atalho.", path);
            return new ProcessStartInfo(path) { WorkingDirectory = Path.GetDirectoryName(path), UseShellExecute = true };
        }

        private static string ExecutablePath(string path)
        {
            if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)
                || !String.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Selecione o arquivo .exe do jogo.");
            string root = Path.GetPathRoot(path);
            if (root.Length < 3)
                throw new ArgumentException("Selecione o caminho completo do executável.");
            return Path.GetFullPath(path);
        }

        private void Save(List<GameEntry> next)
        {
            string temporary = file + ".tmp";
            try
            {
                new XDocument(new XElement("Jogos", next.Select(game => new XElement("Jogo", new XAttribute("caminho", game.Path),
                    game.Favorite ? new XAttribute("favorito", "1") : null,
                    game.CustomName == null ? null : new XAttribute("nome", game.CustomName),
                    game.CoverId == null ? null : new XAttribute("capa", game.CoverId)))))
                    .Save(temporary);
                // A bulk import must never replace the library with a file its reader would reject.
                if (new FileInfo(temporary).Length > MaxCharacters && File.ReadAllText(temporary).Length > MaxCharacters)
                    throw new IOException("A biblioteca atingiu o limite de tamanho. Selecione menos jogos.");
                if (File.Exists(file))
                    File.Replace(temporary, file, null);
                else
                    File.Move(temporary, file);
                games = next;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
