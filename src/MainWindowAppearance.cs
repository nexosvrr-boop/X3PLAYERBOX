using System;
using System.Drawing;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using WinControl = System.Windows.Forms.Control;

namespace PlayParaXbox
{
    internal sealed partial class MainWindow
    {
        private readonly ButtonTransitions transitions = new ButtonTransitions();
        private readonly WindowSurface shell = new WindowSurface();
        private readonly TableLayoutPanel header = new TableLayoutPanel { ColumnCount = 3, RowCount = 1 };
        private readonly Panel gridFrame = new Panel { Margin = Padding.Empty, Dock = DockStyle.Fill };
        private readonly Button personalize = Theme.Button("Personalizar", 113);
        private readonly Font navigationFont = new Font("Segoe UI Semibold", 11.5f);
        private readonly Font compactFont = new Font("Segoe UI", 9);
        private readonly Font commandFont = new Font("Segoe UI", 11);
        private Button[] navigationButtons;
        private Button[] actionButtons;
        private Label outputLabel, otherLabel;

        private void SetupAppearance(Button[] navigation, Button[] actions, Label outputLabel, Label otherLabel)
        {
            this.outputLabel = outputLabel;
            this.otherLabel = otherLabel;
            navigationButtons = navigation;
            actionButtons = actions;
            workspace.BackColor = Color.Transparent;
            controlsPage.BackColor = Color.Transparent;
            foreach (WinControl group in controlsPage.Controls)
                if (group is FlowLayoutPanel || group is TableLayoutPanel || group is Label) group.BackColor=Color.Transparent;
            header.Paint += DrawHeader;
            Disposed += delegate { transitions.Dispose(); };
            gridFrame.Paint += DrawFrame;
            gridFrame.Resize += delegate { gridFrame.Invalidate(); };
            foreach (ButtonBase button in navigation.Concat(actions).Concat(new[] { configure, calibrate, playerOptions, steamVisibility })
                .Cast<ButtonBase>().Concat(modeButtons.Values))
            {
                transitions.Watch(button);
                button.Paint += DrawButton;
            }
            foreach (CheckBox check in new[] { use, activateOnOpen, hideDuplicates })
                check.Paint += DrawDisabledCheck;
            header.SizeChanged += delegate { ArrangeButtons(); };
            Disposed += delegate
            {
                navigationFont.Dispose();
                compactFont.Dispose();
                commandFont.Dispose();
            };
            ApplyAppearance(Theme.Current);
        }

        private void ChooseAppearance()
        {
            var previous = Theme.Current;
            using (var dialog = new AppearanceDialog(previous, ApplyAppearance))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        dialog.Selected.Save(AppDomain.CurrentDomain.BaseDirectory);
                        if (dialog.Selected != previous) CueRunna("tema");
                        return;
                    }
                    catch (Exception ex)
                    {
                        if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                        MessageBox.Show(this, "Não foi possível salvar o visual nesta pasta. " + ex.Message,
                            "Personalizar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
                if (Theme.Current != previous) ApplyAppearance(previous);
            }
        }

        // Only presentation changes here. In particular, never re-create a radio button or set Checked.
        private void ApplyAppearance(InterfaceStyle look)
        {
            var previous = Theme.Current;
            Theme.Current = look;
            transitions.Enabled = look.Motion;
            bool original = look.Basis == InterfaceStyle.Default;
            shell.SuspendLayout();
            controlsPage.SuspendLayout();
            header.SuspendLayout();
            var rows = new[] { controlsTab.Parent, personalize.Parent, toggle.Parent, outputLabel.Parent, configure.Parent };
            foreach (var row in rows) row.SuspendLayout();
            if (previous != look)
            {
                look.Recolor(this, previous);
                look.Recolor(helpWindow, previous);
            }
            BackColor = look.Background;
            shell.SetStyleImage(look);
            header.BackColor = look.Panel;
            shell.RowStyles[0].Height = original ? 67 : 77;
            controlsPage.RowStyles[0].Height = original ? 44 : 53;
            controlsPage.RowStyles[1].Height = original ? 77 : 86;
            controlsPage.RowStyles[2].Height = original ? 53 : 55;
            configure.Parent.Margin = new Padding(0, 0, 0, original ? 8 : 3);
            foreach (Button button in actionButtons.Concat(new[] { configure, calibrate, playerOptions, steamVisibility }))
            {
                button.Height = original ? 33 : 38;
                button.BackColor = button == toggle ? look.Primary : look.Panel;
                button.ForeColor = button == toggle ? look.ModeText : look.Text;
                button.FlatAppearance.BorderColor = look.Border;
            }
            StyleNavigation();
            foreach (RadioButton mode in modeButtons.Values)
            {
                mode.Height = original ? 32 : 35;
                mode.BackColor = look.Panel;
                mode.FlatAppearance.BorderColor = look.Border;
                mode.FlatAppearance.CheckedBackColor = look.Mode;
            }
            UpdateModeColors();
            gridFrame.Padding = new Padding(1);
            list.ApplyAppearance(look);
            ArrangeButtons();
            foreach (var row in rows) row.ResumeLayout(true);
            header.ResumeLayout(true);
            controlsPage.ResumeLayout(true);
            shell.ResumeLayout(true);
            driversPage.ApplyTheme();
            phonePage.ApplyTheme();
            Invalidate(true);
            if (helpWindow != null && !helpWindow.IsDisposed) helpWindow.Invalidate(true);
        }

        private void StyleNavigation()
        {
            var look = Theme.Current;
            foreach (var tab in navigationButtons)
            {
                bool active = tab == SelectedTab;
                tab.BackColor = active ? look.Nav : look.Panel;
                tab.ForeColor = active ? look.NavText : look.Basis == InterfaceStyle.Xbox ? look.Heading : look.Text;
                tab.FlatAppearance.BorderColor = look.Border;
                tab.FlatAppearance.BorderSize = active ? 0 : 1;
                tab.Height = look.Basis == InterfaceStyle.Default ? 33 : 38;
            }
        }

        private void ArrangeButtons()
        {
            if (header.Width < 300) return;
            bool original = Theme.Current.Basis == InterfaceStyle.Default;
            bool narrow = header.Width < 936;
            int extra = original ? 0 : Math.Min(16, Math.Max(0, (header.Width - 978) / 9));
            int gap = narrow ? 3 : 7;
            int[] widths = narrow ? new[] { 78, 53, 72, 72, 90, 62, 62, 58 } : new[] { 94, 67, 82, 82, 109, 76, 76, 76 };
            header.SuspendLayout();
            header.ColumnStyles[0].Width = narrow ? Math.Min(185, Math.Max(134, header.Width - 598)) : extra > 10 ? 246 : 203;
            for (int i = 0; i < widths.Length; i++)
            {
                navigationButtons[i].Font = narrow ? compactFont : extra >= 6 ? navigationFont : Font;
                navigationButtons[i].Width = widths[i] + extra;
                navigationButtons[i].Margin = new Padding(0, 0, i == widths.Length - 1 ? 0 : gap, 0);
            }
            header.ResumeLayout(true);

            int[] actions = { 158, 150, 132, 124, 118 };
            int spread = original ? 0 : Math.Max(0, Math.Min(89, (header.Width - 726) / actions.Length));
            for (int i = 0; i < actions.Length; ++i)
            {
                actionButtons[i].Font = spread >= 22 ? commandFont : Font;
                actionButtons[i].Width = actions[i] + spread;
            }

            int plus = original ? 0 : Math.Max(0, Math.Min(40, (header.Width - 742) / 4));
            foreach (var mode in modeButtons.Values)
                mode.Font = plus >= 28 ? commandFont : Font;
            modeButtons[OutputMode.Xbox360].Width = 84 + plus;
            modeButtons[OutputMode.XboxOne].Width = 133 + plus;
            modeButtons[OutputMode.ParsecXbox360].Width = 139 + plus;
            modeButtons[OutputMode.SteamXbox360].Width = 181 + plus;
            modeButtons[OutputMode.DualShock4Ten].Width = 153 + plus;
            modeButtons[OutputMode.Direct].Width = 119 + plus;
            outputLabel.AutoSize = otherLabel.AutoSize = original;
            if (!original)
                outputLabel.Size = otherLabel.Size = new Size(52, 24);
            list.Columns[0].Width = original ? 268 : Math.Min(460, Math.Max(230, header.Width / 3));
        }

        private void DrawBrand(object sender, PaintEventArgs e)
        {
            SkinArt.Brand(e.Graphics, ((WinControl)sender).ClientRectangle, Theme.Current);
        }

        private void DrawHeader(object sender, PaintEventArgs e)
        {
            var look = Theme.Current;
            e.Graphics.Clear(look.Panel);
            using (var edge = new Pen(Color.FromArgb(100, look.Border)))
                e.Graphics.DrawLine(edge, 0, header.Height - 1, header.Width, header.Height - 1);
        }

        private void DrawFrame(object sender, PaintEventArgs e)
        {
            var look = Theme.Current;
            if (gridFrame.Width < 2 || gridFrame.Height < 2) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, gridFrame.Width - 1, gridFrame.Height - 1);
            using (var shape = SkinArt.Shape(rect, list.CornerRadius + 1))
            using (var edge = new LinearGradientBrush(rect, look.Basis == InterfaceStyle.Future ? InterfaceStyle.Rgb(0x72DAFF) : look.Border,
                look.Basis == InterfaceStyle.Future ? InterfaceStyle.Rgb(0x4262A1) : look.Selection, 60))
            using (var pen = new Pen(edge, 2))
                e.Graphics.DrawPath(pen, shape);
        }

        private void DrawButton(object sender, PaintEventArgs e)
        {
            var look = Theme.Current;
            var button = (ButtonBase)sender;
            bool nav = button is Button && navigationButtons.Contains((Button)button);
            bool selected = button == SelectedTab
                || button == toggle || (button is RadioButton && ((RadioButton)button).Checked);
            double hover = button.Enabled ? transitions.Value(button) : 0;
            Color top = button is RadioButton && selected ? look.Mode : button.BackColor;
            if (!selected && look.Basis == InterfaceStyle.Steam && !nav) top = InterfaceStyle.Rgb(0x3B4260);
            if (look.Basis == InterfaceStyle.Xbox && nav && !selected) top = InterfaceStyle.Rgb(0x17161A);
            if (hover>0) top = SkinArt.Blend(top, selected ? Color.White : look.Accent, (int)(hover*(selected ? 9 : 22)));
            if (!button.Enabled) top = SkinArt.Blend(look.Panel, look.Background, 48);
            Color bottom = look.Basis == InterfaceStyle.Classic ? top : SkinArt.Blend(top, look.Background, selected ? 9 : 17);
            if (nav && !selected && look.Basis != InterfaceStyle.Classic) bottom = top = SkinArt.Blend(look.Panel,look.Accent,(int)(hover*17));
            Color line = nav && !selected && look.Basis != InterfaceStyle.Classic ? top : look.Border;
            if (selected && button.Enabled) line = look.Basis == InterfaceStyle.Future ? InterfaceStyle.Rgb(0x6995FF) :
                SkinArt.Blend(top, Color.White, 24);
            var g = e.Graphics;
            var rect = new Rectangle(0, 0, button.Width - 1, button.Height - 1);
            if (rect.Width < 2 || rect.Height < 2) return;
            bool lit = selected && button.Enabled && (look.Basis == InterfaceStyle.Steam || look.Basis == InterfaceStyle.Future);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (nav || !shell.PaintBehind(button, g, button.ClientRectangle))
                g.Clear(nav ? look.Panel : look.Background);
            using (var shape = SkinArt.Shape(rect, look.Basis == InterfaceStyle.Xbox ? 4 : look.Basis == InterfaceStyle.Classic ? 0 : 7))
            using (var fill = new LinearGradientBrush(rect, top, bottom, 85f))
            using (var pen = new Pen(line, lit ? 3 : 1))
            {
                g.FillPath(fill, shape);
                g.DrawPath(pen, shape);
            }
            if (lit)
            {
                using (var pen = new Pen(Color.FromArgb(160, Color.White)))
                    g.DrawRectangle(pen, Rectangle.Inflate(rect, -2, -2));
                using (var pen = new Pen(Color.FromArgb(35, Color.White), 3))
                    g.DrawRectangle(pen, Rectangle.Inflate(rect, -4, -4));
            }
            TextRenderer.DrawText(g, button.Text, button.Font, rect, button.Enabled ? button.ForeColor :
                SkinArt.Blend(look.Muted, look.Panel, 28), TextFormatFlags.VerticalCenter |
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            if (button.Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(rect, -4, -4), button.ForeColor, top);
        }

        private static void DrawDisabledCheck(object sender, PaintEventArgs e)
        {
            var check = (CheckBox)sender;
            if (check.Enabled || Theme.Current.Basis == InterfaceStyle.Default) return;
            var rect = new Rectangle(16, 0, check.Width - 16, check.Height);
            using (var fill = new SolidBrush(Theme.Background))
                e.Graphics.FillRectangle(fill, rect);
            TextRenderer.DrawText(e.Graphics, check.Text, check.Font, rect, Theme.Muted,
                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // The clock only runs while a button is transitioning. No work during idle or game input.
    internal sealed class ButtonTransitions : IDisposable
    {
        private sealed class Fade
        {
            public double From, Target;
            public long At;
            public double Level(long now)
            {
                double left = Math.Max(0,1-(now-At)/155.0);
                return Target+(From-Target)*left*left*left;
            }
        }

        private readonly Dictionary<ButtonBase,Fade> items = new Dictionary<ButtonBase,Fade>();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Timer frames = new Timer { Interval=16 };
        private bool enabled;
        internal bool Enabled
        {
            set { enabled=value; if (!enabled) { frames.Stop(); items.Clear(); } }
        }

        internal ButtonTransitions()
        {
            frames.Tick+=delegate
            {
                long now=clock.ElapsedMilliseconds;
                bool running=false;
                foreach(var item in items)
                {
                    if (item.Key.IsDisposed || item.Value.From==item.Value.Target) continue;
                    if (now-item.Value.At>=155) item.Value.From=item.Value.Target;
                    else running=true;
                    item.Key.Invalidate();
                }
                if (!running) frames.Stop();
            };
        }

        internal void Watch(ButtonBase button)
        {
            button.MouseEnter+=delegate { Move(button,1); };
            button.MouseLeave+=delegate { Move(button,0); };
            button.EnabledChanged+=delegate { if(!button.Enabled) items.Remove(button); };
        }

        private void Move(ButtonBase button, double target)
        {
            if (!enabled) { button.Invalidate();return; }
            Fade fade;
            if (!items.TryGetValue(button,out fade)) items[button]=fade=new Fade();
            fade.From=fade.Level(clock.ElapsedMilliseconds);
            fade.Target=target;
            fade.At=clock.ElapsedMilliseconds;
            frames.Start();
        }

        internal double Value(ButtonBase button)
        {
            Fade fade;
            if (enabled && items.TryGetValue(button,out fade)) return fade.Level(clock.ElapsedMilliseconds);
            return button.ClientRectangle.Contains(button.PointToClient(Cursor.Position)) ? 1 : 0;
        }

        public void Dispose() { frames.Dispose();items.Clear(); }
    }

    // Transparent child controls ask their parent to repaint. Scale the backdrop only once per size.
    internal sealed class WindowSurface : TableLayoutPanel
    {
        private Bitmap background;
        private Bitmap scaled;
        public WindowSurface() { DoubleBuffered=true; }

        public void SetStyleImage(InterfaceStyle look)
        {
            if (background != null) background.Dispose();
            if (scaled != null) scaled.Dispose();
            scaled = null;
            BackColor = look.Background;
            background = WallImage.Render(look, new Size(1160,740));
            Invalidate();
        }

        // Use the same crop under rounded button corners and the unoccupied part of the list.
        internal bool PaintBehind(WinControl control, Graphics g, Rectangle area)
        {
            if (scaled == null || scaled.Size != ClientSize || area.Width <= 0 || area.Height <= 0) return false;
            var source = area;
            while (control != this)
            {
                if (control == null) return false;
                source.Offset(control.Location);
                control = control.Parent;
            }
            if (!ClientRectangle.Contains(source)) return false;
            g.DrawImage(scaled, area, source, GraphicsUnit.Pixel);
            return true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (background == null || Width < 1 || Height < 1)
            {
                base.OnPaintBackground(e);
                return;
            }
            if (scaled == null || scaled.Size != ClientSize)
            {
                if (scaled != null) scaled.Dispose();
                scaled = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(scaled))
                    WallImage.Cover(g,background, ClientRectangle);
            }
            var clip = Rectangle.Intersect(e.ClipRectangle, ClientRectangle);
            if (!clip.IsEmpty)
                e.Graphics.DrawImage(scaled, clip, clip, GraphicsUnit.Pixel);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (scaled != null) scaled.Dispose();
                if (background != null) background.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class ControllerGrid : DataGridView
    {
        public int CornerRadius { get; private set; }

        public ControllerGrid() { DoubleBuffered = true; }

        public void ApplyAppearance(InterfaceStyle look)
        {
            bool original = look.Basis == InterfaceStyle.Default;
            CornerRadius = original ? 8 : look.Basis == InterfaceStyle.Xbox ? 14 : look.Basis == InterfaceStyle.Classic ? 2 : 6;
            BorderStyle = BorderStyle.None;
            BackgroundColor = look.Panel;
            GridColor = look.Selection;
            ColumnHeadersDefaultCellStyle.BackColor = ColumnHeadersDefaultCellStyle.SelectionBackColor = look.Background;
            ColumnHeadersDefaultCellStyle.ForeColor = ColumnHeadersDefaultCellStyle.SelectionForeColor = original ? look.Muted : look.Text;
            ColumnHeadersDefaultCellStyle.Padding = DefaultCellStyle.Padding = new Padding(7, 0, 3, 0);
            DefaultCellStyle.BackColor = look.Panel;
            DefaultCellStyle.ForeColor = DefaultCellStyle.SelectionForeColor = look.Text;
            DefaultCellStyle.SelectionBackColor = look.Selection;
            Columns[1].Width = original ? 115 : 132;
            Columns[3].Width = original ? 93 : 110;
            FitRows();
            RoundCorners();
        }

        private void FitRows()
        {
            bool original = Theme.Current.Basis == InterfaceStyle.Default;
            bool compact = Height < 116;
            int height = original ? 33 : compact ? 32 : 38;
            ColumnHeadersHeight = original || compact ? 30 : 38;
            if (RowTemplate.Height == height) return;
            RowTemplate.Height = height;
            foreach (DataGridViewRow row in Rows) row.Height = height;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Columns.Count > 0) FitRows();
            RoundCorners();
        }

        protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e)
        {
            base.OnCellFormatting(e);
            if (e.ColumnIndex == 0 && e.Value is string && Theme.Current.Basis != InterfaceStyle.Default)
                e.Value = ((string)e.Value).Replace("(Dispositivos padrão do sistema) ", "");
        }

        protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
        {
            base.OnCellPainting(e);
            if (e.RowIndex < 0 || e.ColumnIndex != 3) return;
            e.PaintBackground(e.ClipBounds, true);
            var box = Rectangle.Inflate(e.CellBounds, -9, -5);
            using (var path = SkinArt.Shape(box, 3))
            using (var fill = new SolidBrush(Theme.Background))
            using (var pen = new Pen(Theme.Border))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(pen, path);
            }
            TextRenderer.DrawText(e.Graphics, Convert.ToString(e.FormattedValue), Font, box, Theme.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            e.Paint(e.ClipBounds, DataGridViewPaintParts.Focus);
            e.Handled = true;
        }

        private void RoundCorners()
        {
            if (CornerRadius == 0 || Width < 2 || Height < 2) Region = null;
            else using (var shape = SkinArt.Shape(ClientRectangle, CornerRadius))
                Region = new Region(shape);
        }

        protected override void PaintBackground(Graphics graphics, Rectangle clipBounds, Rectangle gridBounds)
        {
            var look = Theme.Current;
            var area = Rectangle.Intersect(clipBounds, ClientRectangle);
            WinControl parent = Parent;
            while (parent != null && !(parent is WindowSurface)) parent = parent.Parent;
            var backdrop = parent as WindowSurface;
            if (look.Wallpaper != Wall.Tema && look.Wallpaper != Wall.Liso &&
                backdrop != null && backdrop.PaintBehind(this, graphics, area))
            {
                using (var veil = new SolidBrush(Color.FromArgb(155, look.Panel)))
                    graphics.FillRectangle(veil, area);
            }
            else if (look.Basis == InterfaceStyle.Default)
                base.PaintBackground(graphics, clipBounds, gridBounds);
            else
                SkinArt.Gradient(graphics, ClientRectangle, SkinArt.Blend(look.Panel, look.Light, 36),
                    SkinArt.Blend(look.Panel, look.Background, 22), 52);
        }
    }
}
