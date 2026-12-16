using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using WinControl = System.Windows.Forms.Control;

namespace PlayParaXbox
{
    internal sealed partial class InterfaceStyle
    {
        public const string FileName = "interface.txt";
        public readonly string Id, Name;
        public readonly Color Background, Panel, Text, Muted, Accent, Selection, Border, Light;
        public static readonly InterfaceStyle Default = new InterfaceStyle("original", "Padrão",
            0x14121D, 0x211D2E, 0xF7F3FD, 0xBBB0CB, 0xD2BCFF, 0x41315A, 0x5B4C6F, 0x14121D);
        public static readonly InterfaceStyle Steam = new InterfaceStyle("steam", "Steam",
            0x121722, 0x252939, 0xFAFAFF, 0xC5CBE3, 0xB7B6FF, 0x434F86, 0x586483, 0x353B60);
        public static readonly InterfaceStyle Classic = new InterfaceStyle("classic", "Clássico",
            0x15131F, 0x252131, 0xFAF8FF, 0xD5CDE6, 0xC9B7EF, 0x504065, 0x706382, 0x242031);
        public static readonly InterfaceStyle Future = new InterfaceStyle("future", "Futurista",
            0x090E20, 0x161D35, 0xFAF9FF, 0xB7CAEA, 0xCABFFF, 0x354877, 0x49567B, 0x1D4166);
        public static readonly InterfaceStyle Xbox = new InterfaceStyle("xbox", "Xbox",
            0x101113, 0x26272C, 0xF9F9FD, 0xD1D1D8, 0xC599FF, 0x473660, 0x4D4E52, 0x263331);
        public static readonly InterfaceStyle[] All = { Default, Steam, Classic, Future, Xbox };

        private InterfaceStyle(string id, string name, int background, int panel, int text,
            int muted, int accent, int selection, int border, int light)
        {
            Id = id;
            Name = name;
            Background = Rgb(background);
            Panel = Rgb(panel);
            Text = Rgb(text);
            Muted = Rgb(muted);
            Accent = Rgb(accent);
            Selection = Rgb(selection);
            Border = Rgb(border);
            Light = Rgb(light);
        }

        public static Color Rgb(int value) { return Color.FromArgb(unchecked((int)0xff000000) | value); }
        public Color Mode { get { return !Tint.IsEmpty ? Accent : Basis == Xbox ? Rgb(0x107437) : Basis == Steam ? Rgb(0xC1D6FF) : Accent; } }
        public Color ModeText { get { return Basis == Xbox && Tint.IsEmpty ? Text : Background; } }
        public Color Primary { get { return Basis == Xbox && Tint.IsEmpty ? Rgb(0x315F91) : Accent; } }
        public Color Nav { get { return !Tint.IsEmpty ? Accent : Basis == Xbox ? Rgb(0x452B68) : Basis == Steam ? Rgb(0x495BA7) : Accent; } }
        public Color NavText { get { return Tint.IsEmpty && (Basis == Xbox || Basis == Steam) ? Text : Background; } }
        public Color Heading { get { return Basis == Xbox ? Accent : Text; } }

        // Reuse existing windows and their selections when previewing a different palette.
        public void Recolor(WinControl control, InterfaceStyle previous)
        {
            if (control == null || control.IsDisposed)
                return;
            Color back = control.BackColor, fore = control.ForeColor;
            if (back == previous.Panel) control.BackColor = Panel;
            else if (back == previous.Background) control.BackColor = Background;
            else if (back == previous.Accent) control.BackColor = Accent;
            else if (back == previous.Selection) control.BackColor = Selection;
            if (fore == previous.Text) control.ForeColor = Text;
            else if (fore == previous.Muted) control.ForeColor = Muted;
            else if (fore == previous.Accent) control.ForeColor = Accent;
            else if (fore == previous.Background) control.ForeColor = Background;
            var button = control as ButtonBase;
            if (button != null && button.FlatAppearance.BorderColor == previous.Border)
                button.FlatAppearance.BorderColor = Border;
            if (!(control is DataGridView))
                foreach (WinControl child in control.Controls)
                    Recolor(child, previous);
        }
    }

    internal static class SkinArt
    {
        public static Color Blend(Color a, Color b, int percent)
        {
            return Color.FromArgb(a.R + (b.R - a.R) * percent / 100, a.G + (b.G - a.G) * percent / 100,
                a.B + (b.B - a.B) * percent / 100);
        }

        public static GraphicsPath Shape(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            if (d < 2)
                path.AddRectangle(bounds);
            else
            {
                path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
                path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
                path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
                path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
            }
            return path;
        }

        public static void Gradient(Graphics g, Rectangle area, Color a, Color b, float angle)
        {
            if (area.Width <= 0 || area.Height <= 0) return;
            using (var fill = new LinearGradientBrush(area, a, b, angle))
                g.FillRectangle(fill, area);
        }

        // Render once per change. Repeated updates to the live readings reuse this image.
        public static Bitmap Backdrop(InterfaceStyle look)
        {
            if (look.Basis == InterfaceStyle.Default) return null;
            var image = new Bitmap(840, 560);
            using (var g = Graphics.FromImage(image))
            {
                g.Clear(look.Background);
                bool neon = look.Basis == InterfaceStyle.Future;
                var bounds = new Rectangle(neon ? -125 : -380, neon ? -98 : -435, 1200, 825);
                if (look.Basis == InterfaceStyle.Xbox) bounds = new Rectangle(-210, -195, 1300, 880);
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(bounds);
                    using (var glow = new PathGradientBrush(path))
                    {
                        glow.CenterColor = look.Light;
                        glow.SurroundColors = new[] { look.Background };
                        g.FillPath(glow, path);
                    }
                }
                if (neon)
                {
                    using (var edge = new LinearGradientBrush(new Rectangle(0, 0, 840, 560),
                        InterfaceStyle.Rgb(0x34579A), InterfaceStyle.Rgb(0x7139B1), 30f))
                    using (var pen = new Pen(edge, 1.2f))
                        g.DrawLines(pen, new[] { new Point(4, 108), new Point(4, 543), new Point(16, 555),
                            new Point(824, 555), new Point(836, 543), new Point(836, 108) });
                }
            }
            return image;
        }

        public static void Brand(Graphics g, Rectangle bounds, InterfaceStyle look)
        {
            float width = Math.Min(bounds.Width - 12f, bounds.Height * 3.5f);
            if (width > 10) BrandArt.Wordmark(g, new RectangleF(bounds.X, bounds.Y, width, bounds.Height), look.Accent, look.Heading);
        }
    }
}
