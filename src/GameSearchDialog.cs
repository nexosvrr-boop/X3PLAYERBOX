using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using WinControl = System.Windows.Forms.Control;

namespace PlayParaXbox
{
    internal sealed class GameSearchDialog : Form
    {
        private sealed class GameList : ListView
        {
            public GameList() { DoubleBuffered = true; }
        }

        private readonly GameLibrary library;
        private readonly string settings;
        private readonly ListBox folders = new ListBox { IntegralHeight = false, HorizontalScrollbar = true };
        private readonly CheckBox remember = new CheckBox { Text = "Lembrar pastas nesta instalação", AutoSize = true };
        private readonly Button addFolder = Theme.Button("+ Adicionar pasta", 154);
        private readonly Button remove = Theme.Button("Remover pasta", 154);
        private readonly Button scan = Theme.Button("Buscar agora", 154, true);
        private readonly Button mark = Theme.Button("Marcar todos", 120);
        private readonly Button clear = Theme.Button("Desmarcar", 105);
        private readonly Button accept = Theme.Button("Adicionar (0)", 154, true);
        private readonly Label status = Theme.Label("", 10, Theme.Muted);
        private readonly Label detail = Theme.Label("Executável", 10, Theme.Muted);
        private readonly ComboBox variants = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
        private readonly GameList games = new GameList();
        private readonly ImageList icons = new ImageList { ImageSize = new Size(24, 24), ColorDepth = ColorDepth.Depth32Bit };
        private CancellationTokenSource running;
        private bool closing, selecting, changingVariant, dirty;
        private int generation;

        internal string[] Added { get; private set; }
        internal int Skipped { get; private set; }
        private string[] Roots { get { return folders.Items.Cast<string>().ToArray(); } }

        internal GameSearchDialog(string folder, GameLibrary library)
        {
            this.library = library;
            settings = Path.Combine(folder, "pastas-jogos.txt");
            Text = "Busca automática de jogos · X3PLAYERBOX";
            Font = new Font("Segoe UI", 10);
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(912, 594);
            MinimumSize = new Size(724, 534);
            var right = AnchorStyles.Right | AnchorStyles.Top;
            var stretch = AnchorStyles.Left | right;
            var bottom = AnchorStyles.Left | AnchorStyles.Bottom;
            var bottomRight = AnchorStyles.Right | AnchorStyles.Bottom;
            Place(Theme.Label("Busca automática", 18, Theme.Text), 22, 15, 692, 36, stretch);
            Place(Theme.Label("Escolha uma ou mais pastas. A busca inclui as subpastas e não abre os jogos.",
                10, Theme.Muted), 24, 55, 864, 24, stretch);
            Place(scan, 734, 17, 154, 36, right);
            folders.AccessibleName = "Pastas escolhidas";
            folders.BorderStyle = BorderStyle.FixedSingle;
            Place(folders, 24, 89, 696, 78, stretch);
            Place(addFolder, 734, 89, 154, 34, right);
            Place(remove, 734, 133, 154, 34, right);
            Place(remember, 24, 174, 410, 26, stretch);
            Place(status, 24, 210, 612, 40, stretch);
            status.AutoEllipsis = true;
            status.TextAlign = ContentAlignment.MiddleLeft;
            Place(mark, 651, 213, 120, 33, right);
            Place(clear, 783, 213, 105, 33, right);

            games.AccessibleName = "Jogos encontrados. Marque com a barra de espaço.";
            games.View = View.Details;
            games.FullRowSelect = games.CheckBoxes = games.ShowItemToolTips = true;
            games.MultiSelect = games.HideSelection = false;
            games.BorderStyle = BorderStyle.None;
            games.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            games.SmallImageList = icons;
            games.Columns.Add("Jogo", 254);
            games.Columns.Add("Caminho do executável", 575);
            games.SizeChanged += delegate { FitColumns(); };
            games.OwnerDraw = true;
            games.DrawColumnHeader += delegate(object sender, DrawListViewColumnHeaderEventArgs e)
            {
                using (var brush = new SolidBrush(Theme.Selection)) e.Graphics.FillRectangle(brush, e.Bounds);
                var cell = Rectangle.Inflate(e.Bounds, -8, 0);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, Font, cell, Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            };
            games.DrawSubItem += delegate(object sender, DrawListViewSubItemEventArgs e)
            {
                if (e.ColumnIndex == 0) { e.DrawDefault = true; return; }
                using (var brush = new SolidBrush(e.Item.Selected ? Theme.Selection : Theme.Panel))
                    e.Graphics.FillRectangle(brush, e.Bounds);
                DrawPath(e.Graphics, e.SubItem.Text, e.Bounds, e.Item.Selected ? Theme.Text : Theme.Muted);
            };
            Place(games, 24, 258, 864, 206, stretch | AnchorStyles.Bottom);
            Place(detail, 24, 480, 120, 26, bottom);
            variants.AccessibleName = "Executável do jogo selecionado";
            variants.DrawMode = DrawMode.OwnerDrawFixed;
            variants.ItemHeight = 23;
            variants.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                bool focus = (e.State & DrawItemState.Selected) != 0;
                using (var brush = new SolidBrush(focus ? Theme.Selection : Theme.Panel))
                    e.Graphics.FillRectangle(brush, e.Bounds);
                if (e.Index >= 0 && e.Index < variants.Items.Count)
                    DrawPath(e.Graphics, (string)variants.Items[e.Index], e.Bounds, Theme.Text);
            };
            Place(variants, 148, 477, 740, 28, bottom | AnchorStyles.Right);
            Place(Theme.Label("Só os jogos marcados serão adicionados.", 10, Theme.Muted), 24, 539, 532, 26, bottom | AnchorStyles.Right);
            var close = Theme.Button("Fechar", 110);
            Place(close, 612, 534, 110, 36, bottomRight);
            Place(accept, 734, 534, 154, 36, bottomRight);
            close.DialogResult = DialogResult.Cancel;
            CancelButton = close;
            addFolder.Click += delegate
            {
                using (var picker = new FolderBrowserDialog { Description = "Escolha uma pasta de jogos. Você poderá adicionar outras.", ShowNewFolderButton = false })
                    if (picker.ShowDialog(this) == DialogResult.OK) Include(picker.SelectedPath);
            };
            remove.Click += delegate
            {
                var index = folders.SelectedIndex;
                if (index < 0) return;
                folders.Items.RemoveAt(index);
                folders.SelectedIndex = Math.Min(index, folders.Items.Count - 1);
                dirty = true;
                ResetResults();
            };
            remember.CheckedChanged += delegate { dirty = true; };
            folders.SelectedIndexChanged += delegate { remove.Enabled = running == null && folders.SelectedIndex >= 0; };
            scan.Click += delegate { if (running == null) Search(); else running.Cancel(); };
            games.ItemChecked += delegate { if (!selecting) Actions(); };
            games.SelectedIndexChanged += delegate { if (!selecting) ShowVariants(); };
            variants.SelectedIndexChanged += delegate { if (!changingVariant) SelectVariant(); };
            mark.Click += delegate { MarkAll(true); };
            clear.Click += delegate { MarkAll(false); };
            accept.Click += delegate { Import(); };
            ResetResults();
            ReadFolders();
        }

        private void FitColumns()
        {
            // The native list may still include the scrollbar in ClientSize while resizing.
            int width = games.Width - SystemInformation.VerticalScrollBarWidth - 5;
            games.Columns[0].Width = Math.Max(180, width / 3);
            games.Columns[1].Width = Math.Max(100, width - games.Columns[0].Width);
        }

        private void DrawPath(Graphics graphics, string path, Rectangle area, Color color)
        {
            TextRenderer.DrawText(graphics, path, Font, Rectangle.Inflate(area, -5, 0), color,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.PathEllipsis);
        }

        private void Place(WinControl widget, int x, int y, int width, int height, AnchorStyles anchor)
        {
            if (widget is Label) widget.AutoSize = false;
            if (widget is ListControl || widget is ListView)
            {
                widget.BackColor = Theme.Panel;
                widget.ForeColor = Theme.Text;
            }
            widget.Bounds = new Rectangle(x, y, width, height);
            widget.Anchor = anchor;
            Controls.Add(widget);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var area = Screen.FromControl(this).WorkingArea;
            if (Width > area.Width || Height > area.Height)
            {
                Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
                CenterToScreen();
            }
        }

        private void ReadFolders()
        {
            try
            {
                if (!File.Exists(settings) || new FileInfo(settings).Length > 256 * 1024) return;
                var known = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string path in File.ReadLines(settings))
                {
                    if (String.IsNullOrWhiteSpace(path)) continue;
                    string normalized = GameSearch.Normalize(path);
                    if (known.Add(normalized)) folders.Items.Add(normalized);
                }
                remember.Checked = folders.Items.Count != 0;
                folders.SelectedIndex = folders.Items.Count - 1;
                dirty = false;
                ResetResults();
            }
            catch (Exception ex)
            {
                if (!GameSearch.Unavailable(ex)) throw;
                folders.Items.Clear();
                status.Text = "Não foi possível ler a lista salva. Selecione as pastas novamente.";
            }
        }

        private void Include(string path)
        {
            try
            {
                string normalized = GameSearch.Normalize(path);
                int index = Array.FindIndex(Roots, p => String.Equals(p, normalized, StringComparison.OrdinalIgnoreCase));
                if (index >= 0)
                {
                    folders.SelectedIndex = index;
                    status.Text = "Essa pasta já foi selecionada.";
                    return;
                }
                folders.SelectedIndex = folders.Items.Add(normalized);
                dirty = true;
                ResetResults();
            }
            catch (Exception ex)
            {
                if (!GameSearch.Unavailable(ex)) throw;
                status.Text = "Não foi possível adicionar a pasta. " + ex.Message;
            }
        }

        private void ResetResults()
        {
            generation++;
            selecting = true;
            games.Items.Clear();
            icons.Images.Clear();
            selecting = false;
            ShowVariants();
            status.Text = folders.Items.Count == 0 ? "Adicione a primeira pasta de jogos." :
                "Pastas selecionadas: " + folders.Items.Count + ". Clique em Buscar agora.";
            Actions();
        }

        private void Actions()
        {
            bool idle = running == null;
            addFolder.Enabled = idle;
            remove.Enabled = idle && folders.SelectedIndex >= 0;
            scan.Enabled = folders.Items.Count > 0;
            scan.Text = idle ? "Buscar agora" : "Cancelar busca";
            int count = games.CheckedItems.Count;
            mark.Enabled = idle && games.Items.Count > count;
            clear.Enabled = accept.Enabled = idle && count > 0;
            accept.Text = "Adicionar (" + count + ")";
        }

        private async void Search()
        {
            ResetResults();
            string[] roots = Roots;
            string[] known = library.Games.ToArray();
            var job = running = new CancellationTokenSource();
            int current = generation;
            Actions();
            status.Text = "Procurando executáveis…";
            var progress = new Progress<string>(message =>
            {
                if (!closing && running == job) status.Text = message;
            });
            try
            {
                var report = await Task.Run(() => GameSearch.Scan(roots, known, job.Token,
                    (visited, found) => ((IProgress<string>)progress).Report("Pastas lidas: " + visited + "   ·   Jogos possíveis: " + found)));
                if (closing) return;
                job.Token.ThrowIfCancellationRequested();
                ShowResults(report);
                LoadIcons(current, roots);
            }
            catch (OperationCanceledException) { if (!closing) status.Text = "Busca cancelada. A biblioteca foi preservada."; }
            catch (Exception ex)
            {
                if (!GameSearch.Unavailable(ex)) throw;
                if (!closing) status.Text = "Não foi possível concluir a busca. " + ex.Message;
            }
            finally
            {
                running = null;
                job.Dispose();
                if (!closing) Actions();
            }
        }

        private void ShowResults(GameSearch.Result report)
        {
            status.Text = report.Games.Length == 0 ? "Nenhum jogo novo." : "Jogos encontrados: " + report.Games.Length;
            if (report.Existing > 0) status.Text += "   ·   Já na biblioteca: " + report.Existing;
            if (report.Auxiliary > 0) status.Text += "   ·   Auxiliares: " + report.Auxiliary;
            if (report.Skipped > 0) status.Text += "   ·   Sem acesso ou links: " + report.Skipped;
            if (report.Games.Length == 0 && report.Skipped == 0) status.Text += "   Use Adicionar jogo para escolher um .exe.";
            selecting = true;
            games.BeginUpdate();
            try
            {
                icons.Images.Add(SystemIcons.Application);
                foreach (var game in report.Games)
                {
                    var item = new ListViewItem(game.Name, 0) { Tag = game, ToolTipText = game.Paths[0] };
                    item.SubItems.Add(game.Paths[0]);
                    games.Items.Add(item);
                }
            }
            finally { games.EndUpdate(); selecting = false; }
            FitColumns();
            if (games.Items.Count > 0) games.Items[0].Selected = true;
            ShowVariants();
        }

        private void ShowVariants()
        {
            changingVariant = true;
            variants.Items.Clear();
            detail.Text = "Executável";
            variants.Enabled = false;
            if (games.SelectedItems.Count != 0)
            {
                var item = games.SelectedItems[0];
                var paths = ((GameSearch.Match)item.Tag).Paths;
                variants.Items.AddRange(paths);
                variants.SelectedItem = item.SubItems[1].Text;
                variants.Enabled = paths.Length > 1;
                if (paths.Length > 1) detail.Text = "Versões (" + paths.Length + ")";
            }
            changingVariant = false;
        }

        private async void SelectVariant()
        {
            if (games.SelectedItems.Count == 0 || variants.SelectedIndex < 0) return;
            var row = games.SelectedItems[0];
            row.ToolTipText = row.SubItems[1].Text = (string)variants.SelectedItem;
            row.ImageIndex = 0;
            await ReadIcon(row, generation, Roots);
        }

        private async void LoadIcons(int current, string[] roots)
        {
            // Decode one icon at a time outside the message loop. Stale results are disposed.
            for (int i = 0; !closing && current == generation && i < games.Items.Count; i++)
                await ReadIcon(games.Items[i], current, roots);
        }

        private async Task ReadIcon(ListViewItem row, int current, string[] roots)
        {
            string path = row.SubItems[1].Text;
            using (Bitmap image = await Task.Run(() => GameSearch.CanRead(path, roots) ? GamesPanel.ReadIcon(path) : null))
            {
                if (image == null || closing || current != generation || row.SubItems[1].Text != path) return;
                icons.Images.Add(image);
                row.ImageIndex = icons.Images.Count - 1;
            }
        }

        private void MarkAll(bool value)
        {
            selecting = true;
            games.BeginUpdate();
            try { foreach (ListViewItem item in games.Items) item.Checked = value; }
            finally { games.EndUpdate(); selecting = false; }
            Actions();
        }

        private void Import()
        {
            var selected = games.CheckedItems.Cast<ListViewItem>().Select(row =>
            {
                var game = (GameSearch.Match)row.Tag;
                return game.Entry(Array.IndexOf(game.Paths, row.SubItems[1].Text));
            }).ToArray();
            if (selected.Length == 0) return;
            try
            {
                int skipped;
                Added = library.AddFound(selected, Roots, out skipped);
                Skipped = skipped;
                if (Added.Length == 0)
                {
                    status.Text = "Nenhum dos arquivos marcados está disponível ou é novo. Refazer a busca pode ajudar.";
                    return;
                }
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                if (!GameSearch.Unavailable(ex)) throw;
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel) return;
            closing = true;
            if (running != null) running.Cancel();
            if (!dirty || !remember.Checked && !File.Exists(settings)) return;
            try
            {
                BackupStore.WriteFile(settings, temp => File.WriteAllLines(temp, remember.Checked ? Roots : new string[0]));
            }
            catch (Exception ex)
            {
                if (!GameSearch.Unavailable(ex)) throw;
                MessageBox.Show(this, "Não foi possível salvar a lista de pastas. " + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                closing = true;
                if (running != null) running.Cancel();
                icons.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
