using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;

namespace PlayParaXbox
{
    internal sealed partial class GamesPanel : UserControl
    {
        internal event Action<string> LibraryAction = delegate { };
        private readonly HashSet<int> launched = new HashSet<int>();
        internal bool IsPlaying
        {
            get
            {
                launched.RemoveWhere(id =>
                {
                    try { using (var process = Process.GetProcessById(id)) return process.HasExited; }
                    catch (ArgumentException) { return true; }
                    catch (InvalidOperationException) { return true; }
                    catch (Win32Exception) { return false; }
                });
                return launched.Count > 0;
            }
        }

        private static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
        private static readonly Color CoverLight = Color.FromArgb(78, 60, 110);
        private static readonly Color CoverDark = Color.FromArgb(38, 30, 56);
        private static readonly int[] CardWidths = { 90, 110, 148 };
        private const TextFormatFlags SingleLine = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
            | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        private readonly string folder;
        private readonly ListView list = new LibraryList();
        private readonly ListView navigation = new LibraryList();
        private readonly TextBox search = new TextBox { Width = 190, BorderStyle = BorderStyle.FixedSingle };
        private readonly ComboBox sort = Picker(130, "A a Z", "Z a A", "Adicionados");
        private readonly ComboBox size = Picker(96, "Pequeno", "Médio", "Grande");
        private readonly Dictionary<string, Bitmap> images = new Dictionary<string, Bitmap>(Paths);
        private readonly Dictionary<string, Bitmap> covers = new Dictionary<string, Bitmap>(Paths);
        private readonly HashSet<string> loadingIcons = new HashSet<string>(Paths);
        private readonly Bitmap fallback = SystemIcons.Application.ToBitmap();
        private readonly Button add = Theme.Button("Adicionar jogo", 127);
        private readonly Button discover = Theme.Button("Buscar em pastas", 144);
        private readonly Button launch = Theme.Button("Jogar", 95, true);
        private readonly Button edit = Theme.Button("Editar jogo", 106);
        private readonly Button locate = Theme.Button("Localizar executável", 152);
        private readonly Button remove = Theme.Button("Remover atalho", 132);
        private readonly Button customize = Theme.Button("Personalizar jogos", 151);
        private readonly Button favorite = Theme.Button("♡", 44);
        private readonly ComboBox category = Picker(126, "Todos os jogos", "Favoritos", "Com capa", "Sem capa");
        private readonly GameShelf gallery;
        private readonly TableLayoutPanel content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        private LibraryLook look;
        private readonly ToolTip hints = new ToolTip();
        private readonly Label count = Theme.Label("", 10, Theme.Muted);
        private readonly Label feedback = Theme.Label("", 9, Theme.Muted);
        private readonly Panel hero = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10), BackColor = CoverDark };
        private readonly Font heroFont = new Font("Segoe UI Semibold", 21);
        private readonly Label empty = Theme.Label("", 12, Theme.Muted);
        private GameLibrary library;
        private bool rebuilding;

        private sealed class LibraryList : ListView
        {
            public LibraryList() { DoubleBuffered = true; }
        }

        public GamesPanel(string folder = null)
        {
            this.folder = folder ?? AppDomain.CurrentDomain.BaseDirectory;
            Dock = DockStyle.Fill;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            look = LibraryLook.Load(this.folder);
            gallery = new GameShelf(Cover,GameIcon) { Dock = DockStyle.Fill, Visible = false };
            var shell = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, Margin = Padding.Empty };
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
            Controls.Add(shell);
            var host = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            shell.Controls.Add(host,0,1);
            host.Controls.Add(content);
            host.Controls.Add(gallery);
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 218));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var sidebar = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 14, 0),
                Padding = new Padding(12), BackColor = Theme.Panel };
            sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var heading = Theme.Label("Biblioteca", 17, Theme.Text);
            heading.Font = new Font("Segoe UI Semibold", 17);
            heading.Margin = new Padding(0);
            sidebar.Controls.Add(heading, 0, 0);
            sidebar.Controls.Add(count, 0, 1);
            search.BackColor = Theme.Background;
            search.ForeColor = Theme.Text;
            search.AccessibleName = "Buscar jogo";
            // EM_SETCUEBANNER mantém o texto fora do filtro.
            search.HandleCreated += delegate { SetSearchHint(search.Handle, 0x1501, IntPtr.Zero, "Buscar jogo"); };
            navigation.Dock = DockStyle.Fill;
            navigation.Margin = new Padding(0, 0, 0, 6);
            navigation.BackColor = Theme.Panel;
            navigation.ForeColor = Theme.Text;
            navigation.BorderStyle = BorderStyle.None;
            navigation.View = View.Details;
            navigation.HeaderStyle = ColumnHeaderStyle.None;
            navigation.FullRowSelect = true;
            navigation.MultiSelect = false;
            navigation.HideSelection = false;
            navigation.OwnerDraw = true;
            navigation.ShowItemToolTips = true;
            navigation.AccessibleName = "Lista lateral de jogos";
            navigation.Columns.Add("Jogo", 170);
            navigation.Resize += delegate { navigation.Columns[0].Width = Math.Max(1, navigation.ClientSize.Width - 18); };
            navigation.DrawSubItem += DrawNavigation;
            sidebar.Controls.Add(navigation, 0, 2);
            add.Enabled = discover.Enabled = false;
            hints.SetToolTip(add, "Selecionar arquivos .exe manualmente");
            hints.SetToolTip(discover, "Busca automática de jogos em uma ou mais pastas");
            content.Controls.Add(sidebar, 0, 0);

            var shelf = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(0) };
            shelf.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
            shelf.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            hero.Paint += DrawHero;
            shelf.Controls.Add(hero, 0, 0);
            var collection = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0), BackColor = Theme.Background };
            list.Dock = DockStyle.Fill;
            list.BackColor = Theme.Background;
            list.ForeColor = Theme.Text;
            list.BorderStyle = BorderStyle.None;
            list.View = View.Tile;
            list.HideSelection = false;
            list.MultiSelect = false;
            list.ShowItemToolTips = true;
            list.OwnerDraw = true;
            list.AccessibleName = "Jogos da biblioteca";
            list.DrawItem += DrawGame;
            empty.AutoSize = false;
            empty.Dock = DockStyle.Fill;
            empty.TextAlign = ContentAlignment.MiddleCenter;
            empty.Padding = new Padding(18);
            collection.Controls.Add(list);
            collection.Controls.Add(empty);
            shelf.Controls.Add(collection, 0, 1);
            content.Controls.Add(shelf, 1, 0);

            var tools = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            shell.Controls.Add(tools, 0, 0);
            tools.Controls.AddRange(new System.Windows.Forms.Control[] { search, category, sort, size, add, discover, customize });
            var orderLabel = Theme.Label("Ordem",9,Theme.Muted);
            var sizeLabel = Theme.Label("Capas",9,Theme.Muted);
            tools.Controls.AddRange(new [] { orderLabel, sizeLabel });
            // The parent resizes the toolbar row. Changing it from a child layout event
            // can leave the second row clipped until the next window resize.
            shell.SizeChanged += delegate
            {
                shell.RowStyles[0].Height = shell.ClientSize.Width < 942 ? 84 : 45;
            };
            tools.Resize += delegate
            {
                bool compact = tools.Width < 942;
                bool wide = tools.Width >= 1070 || compact;
                int gap = wide ? 10 : 6;
                int end = tools.Width;
                foreach (var component in new[] { customize, discover, add })
                {
                    end -= component.Width;
                    component.Location = new Point(end, compact ? 39 : 0);
                    end -= gap;
                }
                if (compact) end = tools.Width;
                foreach (var component in new System.Windows.Forms.Control[] { size, sizeLabel, sort, orderLabel, category })
                {
                    if (component is Label && !wide) { component.Visible=false; continue; }
                    component.Visible=true;
                    end-=component.Width;
                    component.Location=new Point(end,(34-component.Height)/2);
                    end-=gap;
                }
                search.SetBounds(0,(34-search.Height)/2,Math.Max(32,end),search.Height);
            };
            category.SelectedIndex=0;
            category.AccessibleName="Filtrar biblioteca";
            sort.AccessibleName="Ordem dos jogos";
            size.AccessibleName="Tamanho das capas";
            hints.SetToolTip(sort,sort.AccessibleName);
            hints.SetToolTip(size,size.AccessibleName);
            favorite.Font = new Font("Segoe UI Symbol",13);
            var commands = new TableLayoutPanel { Dock=DockStyle.Fill, Margin=new Padding(0,10,0,0), ColumnCount=7, RowCount=1 };
            commands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            feedback.Dock = DockStyle.Fill;
            feedback.Margin = Padding.Empty;
            feedback.AutoSize = false;
            feedback.AutoEllipsis = true;
            feedback.TextAlign = ContentAlignment.MiddleLeft;
            commands.Controls.Add(feedback,0,0);
            int col=1;
            foreach (var action in new[]{favorite,artButton,edit,locate,remove,launch})
            {
                commands.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,action.Width+7));
                action.Margin=new Padding(7,0,0,0);
                action.Dock=DockStyle.Fill;
                action.Paint += DrawInactiveAction;
                commands.Controls.Add(action,col++,0);
            }
            shell.Controls.Add(commands,0,2);
            sort.SelectedIndex=look.Order;
            size.SelectedIndex=look.SizeIndex;
            ShowView();
            search.TextChanged += delegate { RefreshGames(); };
            category.SelectedIndexChanged += delegate { RefreshGames(); };
            sort.SelectedIndexChanged += delegate { look.Order=sort.SelectedIndex; RefreshGames(); SavePreferences(); };
            size.SelectedIndexChanged += delegate { look.SizeIndex=size.SelectedIndex; ResizeCards(); RefreshGames(); SavePreferences(); };
            add.Click += delegate { AddGames(); };
            discover.Click += delegate { DiscoverGames(); };
            favorite.Click += delegate { ToggleFavorite(SelectedGame); };
            customize.Click += delegate { Customize(); };
            gallery.AddGame=AddGames;
            gallery.Launch=LaunchGame;
            gallery.FilterChanged=n=>category.SelectedIndex=n;
            gallery.Toggle=ToggleFavorite;
            gallery.SelectionChanged=UpdateSelection;
            remove.Click += delegate { RemoveGame(); };
            launch.Click += delegate { LaunchGame(); };
            edit.Click += delegate { EditGame(); };
            locate.Click += delegate { LocateGame(); };
            list.ItemActivate += delegate { LaunchGame(); };
            navigation.ItemActivate += delegate { LaunchGame(); };
            list.SelectedIndexChanged += delegate { SyncSelection(list, navigation); };
            navigation.SelectedIndexChanged += delegate { SyncSelection(navigation, list); };
            UpdateSelection();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SetSearchHint(IntPtr window, int message, IntPtr parameter, string text);

        private static ComboBox Picker(int width, params string[] options)
        {
            var picker = new ComboBox { Width = width, DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat, BackColor = Theme.Background, ForeColor = Theme.Text };
            picker.DrawMode = DrawMode.OwnerDrawFixed;
            picker.ItemHeight = 20;
            picker.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                bool selected = (e.State & DrawItemState.Selected) != 0;
                using (var fill = new SolidBrush(selected ? Theme.Selection : Theme.Background))
                    e.Graphics.FillRectangle(fill, e.Bounds);
                if (e.Index < 0)
                    return;
                var text = e.Bounds;
                text.Inflate(-4, 0);
                TextRenderer.DrawText(e.Graphics, picker.GetItemText(picker.Items[e.Index]), e.Font, text, Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                if ((e.State & DrawItemState.Focus) != 0)
                    e.DrawFocusRectangle();
            };
            picker.Items.AddRange(options);
            return picker;
        }

        private void DrawInactiveAction(object sender, PaintEventArgs e)
        {
            var action = (Button)sender;
            if (action.Enabled) return;
            var area = action.ClientRectangle;
            if (area.Width < 2 || area.Height < 2) return;
            LibraryArt.Fill(e.Graphics, area, Theme.Panel);
            TextRenderer.DrawText(e.Graphics, action.Text, action.Font, area, Theme.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine);
        }

        private void Customize()
        {
            LibraryLook original=look.Copy();
            using(var dialog=new LibraryDialog(original,ApplyView))
            {
                if(dialog.ShowDialog(this)==DialogResult.OK)
                {
                    if(SavePreferences())
                    {
                        if (original.View != look.View || original.Titles != look.Titles || original.Fit != look.Fit)
                            LibraryAction("biblioteca");
                        return;
                    }
                    ApplyView(original);
                    feedback.Text="Não foi possível salvar o visual nesta pasta.";
                }
                else ApplyView(original);
            }
        }

        // O console recebe uma cópia do visual aplicado, inclusive ao retornar de uma partida.
        internal LibraryLook ConsoleLook { get { return look.Copy(); } }
        internal int ActiveCategory { get { return category.SelectedIndex; } }
        internal event Action ArtworkLoaded = delegate { };

        internal void SetConsoleCarousel(bool enabled)
        {
            var next = look.Copy();
            next.ConsoleCarousel = enabled;
            next.Save(folder);
            look = next;
        }

        internal void ReturnSelection(string path)
        {
            if (!IsDisposed && !Disposing && path != null && (SelectedGame == null || !Paths.Equals(SelectedGame.Path,path)))
                RefreshGames(path);
        }

        private void ShowView()
        {
            hints.SetToolTip(customize,"Visual da biblioteca · " + LibraryLook.Names[(int)look.View]);
            content.Visible=look.View==LibraryView.Default;
            gallery.Visible=look.View!=LibraryView.Default;
            ResizeCards();
        }

        private void ApplyView(LibraryLook updated)
        {
            var selected=SelectedGame;
            look=updated.Copy();
            ShowView();
            RefreshGames(selected==null?null:selected.Path);
        }

        private void ToggleFavorite(GameEntry game)
        {
            if(game==null || library==null) return;
            try
            {
                library.ToggleFavorite(game);
                RefreshGames(game.Path);
                feedback.Text=game.Favorite?"Removido dos favoritos.":"Adicionado aos favoritos.";
                if (!game.Favorite) LibraryAction("favoritou");
            }
            catch(IOException ex) { feedback.Text=ex.Message; }
            catch(UnauthorizedAccessException ex) { feedback.Text=ex.Message; }
        }

        public void LoadLibrary()
        {
            if (library != null)
                return;
            try
            {
                library = new GameLibrary(Path.Combine(folder, "jogos.xml"));
                add.Enabled = discover.Enabled = true;
                RefreshGames();
                LoadArtwork(library.Entries.ToArray());
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is XmlException))
                    throw;
                empty.Text = "Não foi possível abrir a biblioteca.";
                gallery.Visible=false;
                content.Visible=true;
                list.Visible=customize.Enabled=false;
                feedback.Text = ex.Message;
            }
        }

        private GameEntry SelectedGame
        {
            get { return look.View!=LibraryView.Default ? gallery.Selected : list.SelectedItems.Count == 0 ? null : (GameEntry)list.SelectedItems[0].Tag; }
        }

        private void RefreshGames(string selectedPath = null)
        {
            if (library == null)
                return;
            var previous = SelectedGame;
            var selected = selectedPath ?? (previous == null ? null : previous.Path);
            string query = search.Text.Trim();
            var matches = library.Entries.Where(game =>
                game.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0
                || game.DefaultName.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0).ToArray();
            var counts=new[]{matches.Length,matches.Count(g=>g.Favorite),matches.Count(g=>g.CoverId!=null),matches.Count(g=>g.CoverId==null)};
            IEnumerable<GameEntry> matching = matches;
            if (category.SelectedIndex==1) matching=matches.Where(g=>g.Favorite);
            if (category.SelectedIndex==2) matching=matches.Where(g=>g.CoverId!=null);
            if (category.SelectedIndex==3) matching=matches.Where(g=>g.CoverId==null);
            matching = look.Sort(matching);

            int total=library.Entries.Count();
            empty.Text=total==0 ? "Use Buscar em pastas para encontrar jogos ou Adicionar jogo para escolher um .exe." :
                query!="" ? "Nenhum resultado. Ajuste a busca ou o filtro." :
                category.SelectedIndex==1 ? "Marque um jogo com o coração para vê-lo aqui." : "Nenhum jogo com esse filtro.";
            if(look.View!=LibraryView.Default)
            {
                var entries=matching.ToArray();
                int selectedIndex=Array.FindIndex(entries,g=>Paths.Equals(g.Path,selected));
                if(selectedIndex<0 && entries.Length>0) selectedIndex=0;
                // The sidebar counts follow the search. Only the full library can be truly empty.
                gallery.ShowGames(look,entries,selectedIndex,category.SelectedIndex,counts,empty.Text, total==0);
                UpdateSelection();
                return;
            }
            var items = matching.Select(game => new ListViewItem(game.Name)
                { Tag = game, ToolTipText = game.Path }).ToArray();
            rebuilding = true;
            list.BeginUpdate();
            navigation.BeginUpdate();
            try
            {
                list.Items.Clear();
                navigation.Items.Clear();
                list.Items.AddRange(items);
                navigation.Items.AddRange(items.Select(entry => new ListViewItem(entry.Text)
                    { Tag = entry.Tag, ToolTipText = entry.ToolTipText }).ToArray());
                var item = items.FirstOrDefault(entry => Paths.Equals(((GameEntry)entry.Tag).Path, selected))
                    ?? items.FirstOrDefault();
                if (item != null)
                {
                    item.Selected = true;
                    navigation.Items[item.Index].Selected = true;
                    item.EnsureVisible();
                    navigation.Items[item.Index].EnsureVisible();
                }
            }
            finally
            {
                list.EndUpdate();
                navigation.EndUpdate();
                rebuilding = false;
            }
            count.Text = items.Length == total ? total + (total == 1 ? " jogo" : " jogos") : items.Length + " de " + total;
            empty.Visible = items.Length == 0;
            list.Visible = items.Length != 0;
            UpdateSelection();
        }

        private void SyncSelection(ListView origin, ListView destination)
        {
            if (rebuilding || look.View!=LibraryView.Default)
                return;
            rebuilding = true;
            try
            {
                destination.SelectedIndices.Clear();
                if (origin.SelectedIndices.Count > 0)
                {
                    var item = destination.Items[origin.SelectedIndices[0]];
                    item.Selected = true;
                    item.EnsureVisible();
                }
            }
            finally { rebuilding = false; }
            UpdateSelection();
        }

        private void ResizeCards()
        {
            int width = CardWidths[Math.Max(0, size.SelectedIndex)];
            list.TileSize = new Size(width, (width - 8) * 3 / 2 + (look.Titles?33:6));
            list.Invalidate();
        }

        private async void LoadArtwork(GameEntry[] entries)
        {
            foreach (var entry in entries)
            {
                if (IsDisposed || Disposing)
                    return;
                string path = entry.Path;
                if (images.ContainsKey(path) || !loadingIcons.Add(path))
                    continue;
                string coverPath = library.CoverPath(entry);
                var artwork = await Task.Run(() => new { Icon = ReadIcon(path), Cover = ReadCover(coverPath) });
                if (IsDisposed || Disposing)
                {
                    if (artwork.Icon != null)
                        artwork.Icon.Dispose();
                    if (artwork.Cover != null)
                        artwork.Cover.Dispose();
                    return;
                }
                if (library.Games.Contains(path, Paths))
                    images[path] = artwork.Icon;
                else if (artwork.Icon != null)
                    artwork.Icon.Dispose();
                if (artwork.Cover != null)
                {
                    if (library.Entries.Any(game => game.CoverId == entry.CoverId) && !covers.ContainsKey(entry.CoverId))
                        covers.Add(entry.CoverId, artwork.Cover);
                    else
                        artwork.Cover.Dispose();
                }
                loadingIcons.Remove(path);
                ArtworkLoaded();
                if (look.View != LibraryView.Default)
                    gallery.Invalidate();
                else
                {
                    list.Invalidate();
                    navigation.Invalidate();
                    if (SelectedGame != null && Paths.Equals(SelectedGame.Path, path))
                        hero.Invalidate(true);
                }
            }
        }

        private static Bitmap ReadCover(string path)
        {
            if (path == null)
                return null;
            try { return GameCover.Read(path); }
            catch (Exception ex)
            {
                if (!GameCover.IsImageError(ex))
                    throw;
                return null;
            }
        }

        internal static Bitmap ReadIcon(string path)
        {
            try
            {
                using (var icon = File.Exists(path) ? Icon.ExtractAssociatedIcon(path) : null)
                    return icon == null ? null : icon.ToBitmap();
            }
            catch (Exception ex)
            {
                if (!(ex is ArgumentException || ex is IOException || ex is Win32Exception || ex is UnauthorizedAccessException
                    || ex is System.Runtime.InteropServices.ExternalException || ex is System.Security.SecurityException))
                    throw;
                return null;
            }
        }

        internal Bitmap GameIcon(string path)
        {
            Bitmap image;
            var icon=Extra(path,"icon");
            if(icon!=null) return icon;
            return images.TryGetValue(path, out image) && image != null ? image : fallback;
        }

        private Bitmap Cover(GameEntry game)
        {
            Bitmap image;
            return game.CoverId != null && covers.TryGetValue(game.CoverId, out image) ? image : null;
        }

        private void DrawHero(object sender, PaintEventArgs e)
        {
            var bounds = hero.ClientRectangle;
            if (bounds.Width == 0 || bounds.Height == 0)
                return;
            var game = SelectedGame;
            var image = game == null ? null : Cover(game);
            if (image == null)
                using (var fill = new LinearGradientBrush(bounds, CoverDark, CoverLight, LinearGradientMode.ForwardDiagonal))
                    e.Graphics.FillRectangle(fill, bounds);
            else
                using (var fill = new SolidBrush(CoverDark))
                    e.Graphics.FillRectangle(fill, bounds);
            int rightSection = bounds.Width * 53 / 100;
            if (game != null && rightSection > 0)
            {
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                var art = new Rectangle(bounds.Right - rightSection, 0, rightSection, bounds.Height);
                if (image != null)
                {
                    GameCover.Draw(e.Graphics, image, art);
                    using (var shade = new LinearGradientBrush(art, CoverDark, Color.FromArgb(28, CoverDark), LinearGradientMode.Horizontal))
                        e.Graphics.FillRectangle(shade, art);
                }
                else
                {
                    int edge = Math.Min(72, bounds.Height - 10);
                    if (edge > 0)
                        e.Graphics.DrawImage(GameIcon(game.Path), new Rectangle(bounds.Right - edge - 23, (bounds.Height - edge) / 2, edge, edge));
                }
            }
            var nameArea = new Rectangle(16, 11, Math.Max(1, bounds.Width * 3 / 4 - 22), 45);
            TextRenderer.DrawText(e.Graphics, game == null ? "Seus jogos" : game.Name, heroFont, nameArea, Theme.Text, SingleLine);
        }

        private void DrawNavigation(object sender, DrawListViewSubItemEventArgs e)
        {
            using (var fill = new SolidBrush(e.Item.Selected ? Theme.Selection : Theme.Panel))
                e.Graphics.FillRectangle(fill, e.Bounds);
            if (e.Item.Selected)
                using (var accent = new SolidBrush(Theme.Accent))
                    e.Graphics.FillRectangle(accent, e.Bounds.Left, e.Bounds.Top, 3, e.Bounds.Height);
            var game = (GameEntry)e.Item.Tag;
            int iconSize = Math.Max(1, Math.Min(16, e.Bounds.Height - 2));
            e.Graphics.DrawImage(GameIcon(game.Path), new Rectangle(e.Bounds.X + 8, e.Bounds.Y + (e.Bounds.Height - iconSize) / 2,
                iconSize, iconSize));
            var label = new Rectangle(e.Bounds.X + 26, e.Bounds.Y, Math.Max(1, e.Bounds.Width - 28), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Item.Text, Font, label, e.Item.Selected ? Theme.Text : Theme.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (e.Item.Focused && navigation.Focused)
                e.DrawFocusRectangle(e.Bounds);
        }

        private void DrawGame(object sender, DrawListViewItemEventArgs e)
        {
            var tile = e.Bounds;
            tile.Inflate(-4, -3);
            if (tile.Width < 12 || tile.Height < 36)
                return;
            var imageArea = new Rectangle(tile.X, tile.Y, tile.Width, tile.Height - (look.Titles ? 27 : 0));
            var game = (GameEntry)e.Item.Tag;
            var image = Cover(game);
            using (var fill = new SolidBrush(e.Item.Selected ? Theme.Selection : Theme.Panel))
                e.Graphics.FillRectangle(fill, tile);
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (image != null)
                look.DrawCover(e.Graphics, image, imageArea);
            else
            {
                using (var fill = new LinearGradientBrush(imageArea, CoverLight, CoverDark, LinearGradientMode.ForwardDiagonal))
                    e.Graphics.FillRectangle(fill, imageArea);
                int iconSize = Math.Max(1, Math.Min(imageArea.Width - 18, 42 + size.SelectedIndex * 14));
                var iconRect = new Rectangle(imageArea.Left + (imageArea.Width - iconSize) / 2,
                    imageArea.Top + (imageArea.Height - iconSize) / 2, iconSize, iconSize);
                e.Graphics.DrawImage(GameIcon(game.Path), iconRect);
            }
            var text = new Rectangle(tile.Left + 6, imageArea.Bottom, Math.Max(1, tile.Width - 12), tile.Bottom - imageArea.Bottom);
            if (look.Titles) TextRenderer.DrawText(e.Graphics, e.Item.Text, Font, text, Theme.Text, SingleLine);
            if (!look.Titles && image == null)
                TextRenderer.DrawText(e.Graphics,game.Name,Font,new Rectangle(tile.X+4,tile.Bottom-24,tile.Width-8,24),Theme.Text,SingleLine);
            if (game.Favorite)
            {
                var mark = new Rectangle(tile.Right - 27, tile.Top + 3, 24, 24);
                using (var fill = new SolidBrush(Color.FromArgb(185, CoverDark)))
                    e.Graphics.FillEllipse(fill, mark);
                TextRenderer.DrawText(e.Graphics, "♥", favorite.Font, mark, Color.LightPink, TextFormatFlags.VerticalCenter
                    | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
            if (e.Item.Selected)
                using (var border = new Pen(Theme.Accent))
                    e.Graphics.DrawRectangle(border, tile.X, tile.Y, tile.Width - 1, tile.Height - 1);
            if (e.Item.Focused && list.Focused)
                e.DrawFocusRectangle();
        }

        private void AddGames()
        {
            using (var picker = new OpenFileDialog
            {
                Title = "Escolher executáveis de jogos", Filter = "Executável do Windows (*.exe)|*.exe",
                Multiselect = true, CheckFileExists = true, RestoreDirectory = true
            })
            {
                if (picker.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    ShowAdded(library.Add(picker.FileNames));
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException))
                        throw;
                    feedback.Text = ex.Message;
                }
            }
        }

        private void DiscoverGames()
        {
            if (library == null) return;
            using (var dialog = new GameSearchDialog(folder, library))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                ShowAdded(dialog.Added);
                if (dialog.Skipped != 0)
                    feedback.Text += " Ignorados por duplicação ou indisponibilidade: " + dialog.Skipped + ".";
            }
        }

        private void ShowAdded(string[] added)
        {
            if (added.Length > 0)
            {
                category.SelectedIndex = 0;
                search.Clear();
                RefreshGames(added[0]);
                LibraryAction("adicionou");
                var paths = new HashSet<string>(added, Paths);
                var newGames = library.Entries.Where(game => paths.Contains(game.Path)).ToArray();
                LoadArtwork(newGames);
                if (SuggestArt != null && GridSettings.Read().Automatic)
                    BeginInvoke(new Action(() => AddedArt(newGames)));
            }
            feedback.Text = added.Length == 0 ? "Os executáveis selecionados já estão na biblioteca."
                : added.Length == 1 ? "Atalho adicionado." : added.Length + " atalhos adicionados.";
        }

        private void RemoveGame()
        {
            var game = SelectedGame;
            if (game == null)
                return;
            string path = game.Path;
            try
            {
                library.Remove(path);
                Bitmap image;
                images.TryGetValue(path, out image);
                images.Remove(path);
                ReleaseCover(game);
                RefreshGames();
                if (image != null)
                    image.Dispose();
                feedback.Text = "Atalho removido da biblioteca.";
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException))
                    throw;
                feedback.Text = ex.Message;
            }
        }

        private void LaunchGame()
        {
            Launch(SelectedGame);
        }

        internal string Launch(GameEntry game)
        {
            if(game==null) return "Selecione um jogo.";
            try
            {
                using (var process = Process.Start(GameLibrary.StartInfo(game.Path)))
                {
                    if(process==null) return feedback.Text="O Windows não informou o processo do jogo.";
                    feedback.Text = "Abrindo " + game.Name + "…";
                    launched.Add(process.Id);
                    if(Started!=null) Started(game,process.Id);
                }
                return null;
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is Win32Exception || ex is ArgumentException))
                    throw;
                return feedback.Text = ex.Message;
            }
        }

        private void EditGame()
        {
            var game = SelectedGame;
            if (game == null)
                return;
            using (var dialog = new GameAppearanceDialog(game, Cover(game), GameIcon(game.Path)))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                Bitmap thumbnail = null;
                try
                {
                    if (dialog.Replacement != null)
                        thumbnail = new Bitmap(dialog.Replacement);
                    var updated = library.Edit(game.Path, dialog.GameName, dialog.Replacement, dialog.RestoreIcon);
                    if (thumbnail != null)
                    {
                        covers.Add(updated.CoverId, thumbnail);
                        thumbnail = null;
                    }
                    // Preserve selection and show the renamed game if the old filter no longer finds it.
                    string query = search.Text.Trim();
                    if (updated.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) < 0
                        && updated.DefaultName.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) < 0)
                        search.Clear();
                    if (category.SelectedIndex>=2 && (updated.CoverId==null)!=(category.SelectedIndex==3)) category.SelectedIndex=0;
                    ReleaseCover(game);
                    RefreshGames(updated.Path);
                    feedback.Text = "Aparência do jogo salva.";
                }
                catch (Exception ex)
                {
                    if (!GameCover.IsImageError(ex) && !(ex is XmlException))
                        throw;
                    feedback.Text = "Não foi possível salvar a aparência. " + ex.Message;
                }
                finally { if (thumbnail != null) thumbnail.Dispose(); }
            }
        }

        private void LocateGame()
        {
            var game = SelectedGame;
            if (game == null)
                return;
            using (var picker = new OpenFileDialog
            {
                Title = "Localizar executável de " + game.Name,
                Filter = "Executável do Windows (*.exe)|*.exe",
                InitialDirectory = Path.GetDirectoryName(game.Path),
                CheckFileExists = true,
                RestoreDirectory = true
            })
            {
                if (picker.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    var updated = library.Relocate(game.Path, picker.FileName);
                    if (updated == game)
                        return;
                    Bitmap icon;
                    if (images.TryGetValue(game.Path, out icon))
                    {
                        images.Remove(game.Path);
                        if (icon != null)
                            icon.Dispose();
                    }
                    search.Clear();
                    RefreshGames(updated.Path);
                    if(data!=null)
                    {
                        data.Move(game.Path, updated.Path);
                        data.Save();
                    }
                    LoadArtwork(new[] { updated });
                    feedback.Text = "Caminho do jogo atualizado.";
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException))
                        throw;
                    feedback.Text = ex.Message;
                }
            }
        }

        private void ReleaseCover(GameEntry previous)
        {
            Bitmap image;
            if (previous.CoverId != null && covers.TryGetValue(previous.CoverId, out image)
                && !library.Entries.Any(game => game.CoverId == previous.CoverId))
            {
                covers.Remove(previous.CoverId);
                image.Dispose();
            }
        }

        private void UpdateSelection()
        {
            artButton.Enabled=SelectedGame!=null && SuggestArt!=null;
            var game = SelectedGame;
            launch.Enabled = edit.Enabled = remove.Enabled = game != null;
            locate.Enabled = favorite.Enabled = game != null;
            favorite.Text=game!=null && game.Favorite ? "♥" : "♡";
            favorite.AccessibleName=game!=null && game.Favorite ? "Remover dos favoritos" : "Adicionar aos favoritos";
            hints.SetToolTip(favorite,favorite.AccessibleName);
            feedback.Text=game==null ? "" : game.Name;
            hero.AccessibleName = game == null ? "Seus jogos" : game.Name;
            if (look.View==LibraryView.Default) hero.Invalidate(true);
        }

        private bool SavePreferences()
        {
            try { look.Save(folder); return true; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            feedback.Text = "A pasta não permitiu salvar a aparência da biblioteca.";
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                downloads.Cancel();
                downloads.Dispose();
                DisposeExtras();
                hints.Dispose();
                heroFont.Dispose();
                foreach (var image in images.Values)
                    if (image != null)
                        image.Dispose();
                foreach (var image in covers.Values)
                    image.Dispose();
                fallback.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
