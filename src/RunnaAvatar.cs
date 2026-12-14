using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed class RunnaAvatar : System.Windows.Forms.Control
    {
        private readonly Dictionary<string, Bitmap> sheets = new Dictionary<string, Bitmap>();
        private readonly Stopwatch motion = Stopwatch.StartNew();
        private string current = "atenta";
        private string previous = "atenta";
        private long changedAt;
        private bool animated;

        private static readonly Dictionary<string, Tuple<string, int, int>> Poses = new Dictionary<string, Tuple<string, int, int>>
        {
            { "boas-vindas", Tuple.Create("quadros.png", 2, 0) },
            { "neutra", Tuple.Create("quadros.png", 2, 1) },
            { "seria", Tuple.Create("quadros.png", 2, 2) },
            { "carinho", Tuple.Create("quadros.png", 2, 3) },
            { "aceno", Tuple.Create("gestos.png", 3, 0) },
            { "joinha", Tuple.Create("gestos.png", 3, 1) },
            { "indicando", Tuple.Create("gestos.png", 3, 2) },
            { "pensando", Tuple.Create("gestos.png", 3, 3) },
            { "celebra", Tuple.Create("gestos.png", 3, 4) },
            { "sorriso", Tuple.Create("gestos.png", 3, 5) },
            { "onda", Tuple.Create("novas.png", 2, 0) },
            { "explicando", Tuple.Create("novas.png", 2, 1) },
            { "rindo", Tuple.Create("novas.png", 2, 2) },
            { "atenta", Tuple.Create("novas.png", 2, 3) }
        };

        public RunnaAvatar()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Panel;
            AccessibleName = "Avatar animado da Runna";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        public void ShowPose(string pose, bool move)
        {
            if (current != pose)
            {
                previous = current;
                current = pose;
                changedAt = motion.ElapsedMilliseconds;
            }
            animated = move;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (ClientSize.Width < 14 || ClientSize.Height < 15)
                return;
            var graphics = e.Graphics;
            using (var backdrop = new LinearGradientBrush(ClientRectangle, Theme.Panel, Theme.Background, 70f))
                graphics.FillRectangle(backdrop, ClientRectangle);
            int floor = ClientSize.Height - 9;
            using (var edge = new Pen(Theme.Selection))
            {
                graphics.DrawLine(edge, 13, floor, ClientSize.Width - 13, floor);
                graphics.DrawRectangle(edge, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            double now = motion.ElapsedMilliseconds;
            float progress = animated ? Math.Min(1f, (float)(now - changedAt) / 195f) : 1f;
            double movement = animated ? Math.Sin(now / 370.0) * 2.4 : 0;
            if (progress < 1f && previous != current)
                DrawPose(graphics, previous, 1f - progress, movement);
            DrawPose(graphics, current, progress, movement);
        }

        private void DrawPose(Graphics graphics, string pose, float opacity, double movement)
        {
            var selection = Poses[pose];
            Bitmap source;
            if (!sheets.TryGetValue(selection.Item1, out source))
            {
                using (var stream = RunnaAssets.Open(selection.Item1))
                using (var image = Image.FromStream(stream))
                    source = new Bitmap(image);
                sheets.Add(selection.Item1, source);
            }
            int cellWidth = source.Width / 2;
            int cellHeight = source.Height / selection.Item2;
            int index = selection.Item3;
            var cell = new Rectangle(index % 2 * cellWidth, index / 2 * cellHeight, cellWidth, cellHeight);
            float scale = Math.Min((ClientSize.Width - 12f) / cell.Width, (ClientSize.Height - 14f) / cell.Height);
            int width = (int)(cell.Width * scale);
            int height = (int)(cell.Height * scale);
            var destination = new Rectangle((ClientSize.Width - width) / 2,
                ClientSize.Height - height - 8 + (int)movement, width, height);
            using (var fade = new ImageAttributes())
            {
                fade.SetColorMatrix(new ColorMatrix { Matrix33 = opacity });
                graphics.DrawImage(source, destination, cell.X, cell.Y, cell.Width, cell.Height, GraphicsUnit.Pixel, fade);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                foreach (var sheet in sheets.Values)
                    sheet.Dispose();
            base.Dispose(disposing);
        }
    }
}
