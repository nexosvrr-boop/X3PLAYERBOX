using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed class XboxLiveDiagram : Panel
    {
        // Positions on the same photo and in the same command order used by the tester.
        private static readonly Point[] Positions =
        {
            new Point(750, 236), new Point(832, 203), new Point(706, 175), new Point(785, 139),
            new Point(373, 163), new Point(373, 265), new Point(317, 213), new Point(430, 213),
            new Point(177, 110), new Point(763, 55), new Point(448, 133), new Point(619, 166),
            new Point(304, 66), new Point(605, 239), new Point(534, 152), new Point(90, 110),
            new Point(854, 55), new Point(280, 674), new Point(415, 674), new Point(550, 674), new Point(685, 674)
        };
        private readonly Bitmap photo;
        private readonly Font text = new Font("Segoe UI Semibold", 9);
        private int active;
        private bool confirmed;

        public XboxLiveDiagram()
        {
            Dock = DockStyle.Fill;
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Theme.Panel;
            AccessibleName = "Comandos Xbox 360 ao vivo";
            using (var resource = typeof(XboxLiveDiagram).Assembly.GetManifestResourceStream("PlayParaXbox.Xbox360.png"))
            using (var image = Image.FromStream(resource))
                photo = new Bitmap(image);
        }

        public void ShowReport(XboxReport report, bool showOk)
        {
            int mask = 0;
            for (int i = 0; i < Positions.Length; i++)
                if (report.IsActive((Control)i))
                    mask |= 1 << i;
            if (mask == active && showOk == confirmed)
                return;
            active = mask;
            confirmed = showOk;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            float scale = Math.Min((Width - 24) / 960f, (Height - 24) / 726f);
            if (scale <= 0)
                return;
            var image = new RectangleF((Width - 960 * scale) / 2, (Height - 726 * scale) / 2, 960 * scale, 726 * scale);
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(photo, image);
            using (var idle = new SolidBrush(Theme.Background))
            using (var pressed = new SolidBrush(confirmed ? Color.FromArgb(132, 238, 163) : Theme.Accent))
            {
                for (int i = 0; i < Positions.Length; i++)
                {
                    bool down = (active & (1 << i)) != 0;
                    string label = ControllerTestWindow.XboxNames[i];
                    if (i >= (int)Control.LX)
                        label = i < (int)Control.RX ? "LS" : "RS";
                    if (i >= (int)Control.LX)
                        label += i % 2 == 1 ? " ↔" : " ↕";
                    if (down && confirmed)
                        label += " OK";
                    const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
                    Size size = TextRenderer.MeasureText(e.Graphics, label, text, Size.Empty, flags);
                    var box = new Rectangle((int)(image.X + scale * Positions[i].X) - (size.Width + 8) / 2,
                        (int)(image.Y + scale * Positions[i].Y) - (size.Height + 2) / 2, size.Width + 8, size.Height + 2);
                    e.Graphics.FillRectangle(down ? pressed : idle, box);
                    TextRenderer.DrawText(e.Graphics, label, text, new Point(box.Left + 4, box.Top + 1),
                        down ? Theme.Background : Theme.Text, flags);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                photo.Dispose();
                text.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
