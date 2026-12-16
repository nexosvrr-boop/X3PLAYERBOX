using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace PlayParaXbox
{
    // The 112 x 64 view box is shared by the window, launch screen and application icon.
    internal static class BrandArt
    {
        internal static readonly Color Violet = Color.FromArgb(179, 147, 255);
        internal static readonly Color Mint = Color.FromArgb(91, 236, 217);

        internal static void Mark(Graphics g, RectangleF box, Color accent)
        {
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(box.Left, box.Top);
            g.ScaleTransform(box.Width / 112, box.Height / 64);
            using (var light = new LinearGradientBrush(new Rectangle(0, 0, 68, 64), Color.White, accent, 78))
            using (var ink = new LinearGradientBrush(new Rectangle(0, 0, 112, 64), accent, Mint, 17))
            using (var three = new GraphicsPath())
            {
                // Two diagonals separated by a sliver of negative space at the crossover.
                g.FillPolygon(light, new Point[] { new Point(4,3),new Point(23,3),new Point(34,19),new Point(24,31) });
                g.FillPolygon(light, new Point[] { new Point(32,44),new Point(42,32),new Point(62,61),new Point(43,61) });
                g.FillPolygon(ink, new Point[] { new Point(0,61),new Point(46,3),new Point(66,3),new Point(20,61) });
                three.AddLine(72,3,96,3);
                three.AddBezier(96,3,115,3,116,23,103,31);
                three.AddBezier(103,31,116,43,105,61,89,61);
                three.AddLine(89,61,68,61);
                three.AddLine(68,61,59,48);
                three.AddLine(59,48,88,48);
                three.AddBezier(88,48,95,48,97,38,89,38);
                three.AddLine(89,38,66,38);
                three.AddLine(66,38,76,25);
                three.AddLine(76,25,90,25);
                three.AddBezier(90,25,97,25,100,16,92,16);
                three.AddLine(92,16,62,16);
                three.CloseFigure();
                g.FillPath(ink, three);
            }
            g.Restore(state);
        }

        internal static void Wordmark(Graphics g, RectangleF box, Color accent, Color text)
        {
            float unit = Math.Min(box.Width / 340f, box.Height / 64f);
            if (unit <= 0) return;
            float y = box.Y + (box.Height - unit * 64) * .5f;
            Mark(g,new RectangleF(box.X,y,100*unit,64*unit), accent);
            using (var letters = new GraphicsPath())
            using (var family = new FontFamily("Segoe UI"))
            using (var brush = new SolidBrush(text))
            {
                letters.AddString("PLAYERBOX", family, (int)FontStyle.Bold, 40, Point.Empty, StringFormat.GenericTypographic);
                var b = letters.GetBounds();
                using (var transform = new Matrix())
                {
                    transform.Translate(box.X + 113 * unit, y + 15 * unit);
                    transform.Scale(226 * unit / b.Width, 34 * unit / b.Height);
                    transform.Translate(-b.X, -b.Y);
                    letters.Transform(transform);
                }
                var old = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(brush, letters);
                g.SmoothingMode = old;
            }
        }

        internal static void Glow(Graphics g, RectangleF bounds, Color color, int alpha)
        {
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(bounds);
                using (var brush = new PathGradientBrush(path))
                {
                    brush.CenterColor = Color.FromArgb(alpha, color);
                    brush.SurroundColors = new[] { Color.FromArgb(0, color) };
                    g.FillPath(brush, path);
                }
            }
        }

        internal static void Aurora(Graphics g, Rectangle bounds, Color accent, bool lines)
        {
            var state = g.Save();
            g.SetClip(bounds, CombineMode.Intersect);
            g.TranslateTransform(bounds.Left,bounds.Top);
            g.ScaleTransform(bounds.Width / 800f, bounds.Height / 440f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Glow(g,new RectangleF(255,-215,749,634),accent,137);
            Glow(g,new RectangleF(328,85,650,490),Mint,85);
            Glow(g,new RectangleF(-205,266,620,278),accent,43);
            if (lines)
            {
                using (var gradient = new LinearGradientBrush(new Rectangle(0,0,799,440),Color.FromArgb(14,accent),Color.FromArgb(204,Mint),16))
                {
                    gradient.InterpolationColors = new ColorBlend {
                        Colors = new[] {Color.FromArgb(0,accent),Color.FromArgb(13,accent),Color.FromArgb(190,accent),Color.FromArgb(218,Mint)},
                        Positions = new[] {0f,.35f,.68f,1f}
                    };
                    using (var pen = new Pen(gradient,1.2f))
                        for (int i=0;i<39;i++)
                        {
                            float k = i / 38f;
                            g.DrawBezier(pen,-65,320+i*3, 340,530-i*4, 610-k*175,-160+i*14, 860,48+i*5);
                        }
                }
            }
            g.Restore(state);
        }
    }
}
