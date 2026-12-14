using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal static class GameCover
    {
        public static Bitmap Read(string path)
        {
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length > 20L * 1024 * 1024)
                    throw new InvalidDataException("A imagem precisa ter até 20 MB.");
                using (var image = Image.FromStream(stream, false, true))
                {
                    if ((long)image.Width * image.Height > 26000000)
                        throw new InvalidDataException("A resolução da capa é muito grande.");
                    // Keep the source ratio. Legacy 360 x 540 covers already fit this budget.
                    double factor = Math.Min(1, Math.Min(960.0 / Math.Max(image.Width, image.Height),
                        Math.Sqrt(320000.0 / ((double)image.Width * image.Height))));
                    var bitmap = new Bitmap(Math.Max(1, (int)Math.Round(image.Width * factor)),
                        Math.Max(1, (int)Math.Round(image.Height * factor)), PixelFormat.Format24bppRgb);
                    try
                    {
                        using (var graphics = Graphics.FromImage(bitmap))
                        {
                            graphics.Clear(Theme.Panel);
                            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            graphics.DrawImage(image, new Rectangle(Point.Empty, bitmap.Size));
                        }
                        return bitmap;
                    }
                    catch
                    {
                        bitmap.Dispose();
                        throw;
                    }
                }
            }
        }

        public static void Draw(Graphics graphics, Image image, Rectangle box)
        {
            float scale = Math.Max((float)box.Width / image.Width, (float)box.Height / image.Height);
            float width = box.Width / scale, height = box.Height / scale;
            graphics.DrawImage(image, box, (image.Width - width) / 2, (image.Height - height) / 2, width, height, GraphicsUnit.Pixel);
        }

        public static bool IsImageError(Exception ex)
        {
            return ex is IOException || ex is InvalidDataException || ex is ArgumentException || ex is ExternalException
                || ex is UnauthorizedAccessException || ex is OutOfMemoryException;
        }
    }

    internal sealed class GameAppearanceDialog : Form
    {
        private readonly TextBox name = new TextBox();
        private readonly PictureBox preview = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom };
        private readonly Label notice = Theme.Label("", 9, Theme.Muted);
        private readonly Image fallback;
        public Bitmap Replacement { get; private set; }
        public bool RestoreIcon { get; private set; }
        public string GameName { get { return name.Text; } }

        public GameAppearanceDialog(GameEntry entry, Image cover, Image icon)
        {
            fallback = icon;
            Text = "Editar jogo";
            ClientSize = new Size(600, 336);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10);
            BackColor = Theme.Background;
            ForeColor = Theme.Text;

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22), ColumnCount = 2 };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            Controls.Add(body);
            preview.BackColor = Theme.Panel;
            preview.Dock = DockStyle.Fill;
            preview.Margin = new Padding(0, 0, 18, 8);
            preview.Image = cover ?? icon;
            preview.AccessibleName = "Prévia da capa";
            body.Controls.Add(preview, 0, 0);

            var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(0) };
            foreach (int height in new[] { 43, 26, 33, 44, 47, -1 })
                fields.RowStyles.Add(height < 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
            fields.Controls.Add(Theme.Label("Editar jogo", 20, Theme.Text), 0, 0);
            fields.Controls.Add(Theme.Label("Nome na biblioteca", 10, Theme.Muted), 0, 1);
            name.AccessibleName = "Nome na biblioteca";
            name.Text = entry.CustomName ?? "";
            name.MaxLength = 120;
            name.Dock = DockStyle.Fill;
            name.BackColor = Theme.Panel;
            name.ForeColor = Theme.Text;
            name.BorderStyle = BorderStyle.FixedSingle;
            fields.Controls.Add(name, 0, 2);
            var original = Theme.Label("Nome do executável · " + entry.DefaultName, 9, Theme.Muted);
            original.AutoSize = false;
            original.AutoEllipsis = true;
            original.Dock = DockStyle.Fill;
            fields.Controls.Add(original, 0, 3);
            var coverActions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
            var choose = Theme.Button("Escolher capa…", 135);
            var reset = Theme.Button("Usar ícone do jogo", 143);
            coverActions.Controls.AddRange(new[] { choose, reset });
            fields.Controls.Add(coverActions, 0, 4);
            notice.AutoSize = false;
            notice.Dock = DockStyle.Fill;
            notice.Text = "Deixe o nome vazio para usar o nome do executável.";
            fields.Controls.Add(notice, 0, 5);
            body.Controls.Add(fields, 1, 0);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            var save = Theme.Button("Salvar", 96, true);
            var cancel = Theme.Button("Cancelar", 96);
            save.DialogResult = DialogResult.OK;
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = save;
            CancelButton = cancel;
            actions.Controls.AddRange(new[] { save, cancel });
            body.Controls.Add(actions, 0, 1);
            body.SetColumnSpan(actions, 2);
            choose.Click += delegate { ChooseCover(); };
            reset.Click += delegate
            {
                UsePreview(fallback, null);
                RestoreIcon = true;
                notice.Text = "O ícone do jogo será usado como capa.";
            };
            Shown += delegate { name.Focus(); name.SelectAll(); };
        }

        private void ChooseCover()
        {
            using (var picker = new OpenFileDialog
            {
                Title = "Escolher capa", Filter = "Imagens (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp",
                RestoreDirectory = true, CheckFileExists = true
            })
            {
                if (picker.ShowDialog(this) != DialogResult.OK)
                    return;
                try
                {
                    var bitmap = GameCover.Read(picker.FileName);
                    UsePreview(bitmap, bitmap);
                    RestoreIcon = false;
                    notice.Text = "A capa será salva com a proporção original.";
                }
                catch (Exception ex)
                {
                    if (!GameCover.IsImageError(ex))
                        throw;
                    notice.Text = ex is InvalidDataException ? ex.Message : "Não foi possível abrir a imagem escolhida.";
                }
            }
        }

        private void UsePreview(Image image, Bitmap replacement)
        {
            preview.Image = image;
            if (Replacement != null)
                Replacement.Dispose();
            Replacement = replacement;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                UsePreview(null, null);
            base.Dispose(disposing);
        }
    }
}
