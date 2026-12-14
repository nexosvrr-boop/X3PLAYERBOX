using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal enum LibraryView { Default, Panorama, Portable, Mosaic, Shelf, Gallery, Catalog }

    internal sealed class LibraryLook
    {
        public static readonly string[] Names = { "Padrão", "Panorama", "Portátil", "Mosaico", "Estante", "Galeria", "Catálogo" };
        public LibraryView View;
        public bool Titles = true, Fit, ConsoleCarousel;
        public int Order, SizeIndex = 1;

        public LibraryLook Copy() { return (LibraryLook)MemberwiseClone(); }

        public IEnumerable<GameEntry> Sort(IEnumerable<GameEntry> games)
        {
            var comparer = StringComparer.CurrentCultureIgnoreCase;
            if (Order == 0)
                return games.OrderBy(game => game.Name, comparer).ThenBy(game => game.Path, StringComparer.OrdinalIgnoreCase);
            if (Order == 1)
                return games.OrderByDescending(game => game.Name, comparer).ThenBy(game => game.Path, StringComparer.OrdinalIgnoreCase);
            return games;
        }

        public static LibraryLook Load(string folder)
        {
            var look = new LibraryLook();
            try
            {
                string file = Path.Combine(folder, "biblioteca-preferencias.txt");
                if (!File.Exists(file) || new FileInfo(file).Length > 1024) return look;
                string[] lines = File.ReadAllLines(file);
                int n;
                if (lines.Length > 0 && int.TryParse(lines[0], out n) && n >= 0 && n <= 2) look.Order = n;
                if (lines.Length > 1 && int.TryParse(lines[1], out n) && n >= 0 && n <= 2) look.SizeIndex = n;
                LibraryView view;
                if (lines.Length > 2 && Enum.TryParse(lines[2], out view) && Enum.IsDefined(typeof(LibraryView), view))
                    look.View = view;
                if (lines.Length > 3) look.Titles = lines[3] != "0";
                if (lines.Length > 4) look.Fit = lines[4] == "1";
                if (lines.Length > 5) look.ConsoleCarousel = lines[5] == "1";
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return look;
        }

        public void Save(string folder)
        {
            // The first two lines are also read by older versions.
            BackupStore.WriteFile(Path.Combine(folder, "biblioteca-preferencias.txt"), tmp =>
                File.WriteAllLines(tmp, new[] { Order.ToString(), SizeIndex.ToString(), View.ToString(),
                    Titles ? "1" : "0", Fit ? "1" : "0", ConsoleCarousel ? "1" : "0" }));
        }

        public void DrawCover(Graphics g, Image image, Rectangle area)
        {
            if (area.Width < 1 || area.Height < 1) return;
            if (!Fit) { GameCover.Draw(g, image, area); return; }
            float scale = Math.Min((float)area.Width / image.Width, (float)area.Height / image.Height);
            int w = Math.Max(1, (int)Math.Round(image.Width * scale)), h = Math.Max(1, (int)Math.Round(image.Height * scale));
            g.DrawImage(image, new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h));
        }
    }

    internal sealed class LibraryDialog : Form
    {
        public readonly LibraryLook Selected;
        private static readonly string[] Descriptions = {
            "Lista lateral, destaque e capas verticais.", "Jogo em destaque com uma faixa de capas na horizontal.",
            "Capas largas, destaque azul e corações para marcar favoritos.", "Uma capa em destaque e blocos sobre um fundo de luzes.",
            "Capas emolduradas sobre prateleiras de madeira.", "Capas quadradas grandes sobre um fundo de ondas.",
            "Grade compacta com filtros e contadores na barra lateral." };

        public LibraryDialog(LibraryLook look, Action<LibraryLook> preview)
        {
            Selected = look.Copy();
            Text = "Personalizar jogos";
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 10);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            AutoScaleMode = AutoScaleMode.Dpi;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            ClientSize = new Size(688, 470);
            var title = Theme.Label("Visual da biblioteca", 17, Theme.Text);
            title.Location = new Point(16, 11);
            var hint = Theme.Label(Descriptions[(int)look.View], 10, Theme.Muted);
            hint.Location = new Point(18, 49);
            Controls.AddRange(new System.Windows.Forms.Control[] { title, hint });
            for (int i = 0; i < LibraryLook.Names.Length; i++)
            {
                var choice = new Thumbnail((LibraryView)i) {
                    Location = new Point(20 + i % 4 * 164, 81 + i / 4 * 119), Checked = (int)look.View == i };
                choice.CheckedChanged += delegate {
                    if (!choice.Checked) return;
                    Selected.View = choice.View;
                    hint.Text = Descriptions[(int)Selected.View];
                    preview(Selected);
                };
                Controls.Add(choice);
            }
            var titles = new CheckBox { Text = "Mostrar títulos nas capas", Checked = look.Titles, AutoSize = true, Location = new Point(20, 330) };
            var fit = new CheckBox { Text = "Exibir capa inteira, sem cortar", Checked = look.Fit, AutoSize = true, Location = new Point(260, 330) };
            titles.CheckedChanged += delegate { Selected.Titles = titles.Checked; preview(Selected); };
            fit.CheckedChanged += delegate { Selected.Fit = fit.Checked; preview(Selected); };
            var carousel = new CheckBox { Text = "Usar o carrossel original no Modo Console", AutoSize = true,
                Checked = look.ConsoleCarousel, Location = new Point(20, 364) };
            var note = Theme.Label("", 9, Theme.Muted);
            note.Location = new Point(18, 423);
            Action updateNote = delegate {
                note.Text = carousel.Checked ? "O visual escolhido vale só para a aba Jogos."
                    : "O Modo Console acompanha o visual escolhido.";
            };
            updateNote();
            carousel.CheckedChanged += delegate {
                Selected.ConsoleCarousel = carousel.Checked;
                updateNote();
                preview(Selected);
            };
            var apply = Theme.Button("Aplicar", 108, true);
            var cancel = Theme.Button("Cancelar", 108);
            cancel.Location = new Point(440, 416);
            apply.Location = new Point(560, 416);
            cancel.DialogResult = DialogResult.Cancel;
            apply.DialogResult = DialogResult.OK;
            AcceptButton = apply;
            CancelButton = cancel;
            Controls.AddRange(new System.Windows.Forms.Control[] { titles, fit, carousel, cancel, apply, note });
        }

        private sealed class Thumbnail : RadioButton
        {
            public readonly LibraryView View;
            private readonly Bitmap sample;
            public Thumbnail(LibraryView view)
            {
                View = view;
                Text = AccessibleName = LibraryLook.Names[(int)view];
                Size = new Size(155, 110);
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
                sample = LibraryArt.Sample(view);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Checked ? Theme.Selection : Theme.Panel);
                g.DrawImage(sample, new Rectangle(6, 6, Width-12, Height-37));
                TextRenderer.DrawText(g, Text, Font, new Rectangle(0, Height-31, Width, 31), Checked ? Theme.Accent : Theme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                using (var p = new Pen(Checked ? Theme.Accent : Theme.Border, Checked ? 2 : 1))
                    g.DrawRectangle(p, 1, 1, Width-3, Height-3);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle,-4,-4), Theme.Text, Theme.Panel);
            }
            protected override void Dispose(bool disposing)
            {
                if (disposing) sample.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
