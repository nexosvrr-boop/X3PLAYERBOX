using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed class AppearanceDialog : Form
    {
        public InterfaceStyle Selected { get; private set; }

        public AppearanceDialog(InterfaceStyle current, Action<InterfaceStyle> preview)
        {
            Selected = current;
            Text = "Personalizar · X3PLAYERBOX";
            Font = new Font("Segoe UI", 10);
            BackColor = current.Background;
            ForeColor = current.Text;
            ClientSize = new Size(702, 248);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.Dpi;

            var title = Theme.Label("Personalizar a interface", 17, current.Text);
            title.Location = new Point(15, 10);
            var hint = Theme.Label("Escolha um estilo para ver a prévia. O mapeamento dos controles permanece igual.", 10, current.Muted);
            hint.Location = new Point(17, 46);
            Controls.AddRange(new System.Windows.Forms.Control[] { title, hint });

            int x = 20;
            foreach (var look in InterfaceStyle.All)
            {
                var choice = new StyleChoice(look, current) { Location = new Point(x, 79), Checked = look == current };
                choice.CheckedChanged += delegate
                {
                    if (!choice.Checked) return;
                    Selected = choice.Style;
                    preview(Selected);
                };
                Controls.Add(choice);
                x += 134;
            }
            var cancel = Theme.Button("Cancelar", 105);
            var apply = Theme.Button("Aplicar", 105, true);
            cancel.Location = new Point(461, 198);
            apply.Location = new Point(577, 198);
            cancel.DialogResult = DialogResult.Cancel;
            apply.DialogResult = DialogResult.OK;
            Controls.AddRange(new[] { cancel, apply });
            AcceptButton = apply;
            CancelButton = cancel;
        }

        private sealed class StyleChoice : RadioButton
        {
            public readonly InterfaceStyle Style;
            private readonly InterfaceStyle palette;
            private readonly Bitmap sample;

            public StyleChoice(InterfaceStyle style, InterfaceStyle palette)
            {
                Style = style;
                this.palette = palette;
                Text = AccessibleName = style.Name;
                Size = new Size(126, 103);
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.AllPaintingInWmPaint, true);
                sample = SkinArt.Backdrop(style);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(Checked ? palette.Selection : palette.Panel);
                var box = new Rectangle(6, 6, Width - 12, Height - 38);
                if (sample == null)
                {
                    using (var background = new SolidBrush(Style.Background)) g.FillRectangle(background, box);
                }
                else g.DrawImage(sample, box);
                var state = g.Save();
                g.TranslateTransform(box.X, box.Y);
                g.ScaleTransform(box.Width / 114f, box.Height / 65f);
                using (var mark = new SolidBrush(Style.Heading))
                using (var accent = new SolidBrush(Style.Nav))
                using (var mode = new SolidBrush(Style.Mode))
                using (var primary = new SolidBrush(Style.Primary))
                using (var muted = new SolidBrush(Style.Border))
                using (var panel = new SolidBrush(Style.Panel))
                {
                    if (Style == InterfaceStyle.Xbox) SkinArt.Sphere(g, new Rectangle(5, 4, 11, 11));
                    else g.FillRectangle(mark, 6, 5, 8, 8);
                    g.FillRectangle(mark, 18, 8, 20, 2);
                    g.FillRectangle(accent, 45, 5, 20, 8);
                    g.FillRectangle(muted, 70, 7, 11, 3);
                    g.FillRectangle(muted, 87, 7, 20, 3);
                    g.FillRectangle(primary, 6, 19, 25, 6);
                    for (int i = 0; i < 3; ++i) g.FillRectangle(muted, 35 + 25 * i, 19, 22, 6);
                    g.FillRectangle(mode, 6, 29, 16, 5);
                    g.FillRectangle(muted, 26, 30, 26, 3);
                    g.FillRectangle(muted, 56, 30, 30, 3);
                    g.FillRectangle(panel, 6, 39, 101, 20);
                    g.FillRectangle(Style == InterfaceStyle.Future ? mark : muted, 6, 39, 101, 1);
                    g.FillRectangle(muted, 10, 45, 34, 2);
                    g.FillRectangle(muted, 49, 45, 22, 2);
                    g.FillRectangle(muted, 76, 45, 26, 2);
                }
                g.Restore(state);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(0, box.Bottom, Width, 30),
                    Checked ? palette.Accent : palette.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                using (var pen = new Pen(Checked ? palette.Accent : palette.Border, Checked ? 2 : 1))
                    g.DrawRectangle(pen, 1, 1, Width - 3, Height - 3);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4), palette.Text, palette.Panel);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && sample != null) sample.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
