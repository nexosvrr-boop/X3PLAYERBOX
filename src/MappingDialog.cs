using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed class MappingDialog : Form
    {
        private static readonly string[] Names =
        {
            "A", "B", "X", "Y", "Direcional ↑", "Direcional ↓", "Direcional ←", "Direcional →",
            "LB · Bumper esquerdo", "RB · Bumper direito", "Back", "Start",
            "LS · Clique do analógico esquerdo", "RS · Clique do analógico direito", "Guia Xbox",
            "LT · Gatilho esquerdo", "RT · Gatilho direito", "LS · Eixo horizontal",
            "LS · Eixo vertical", "RS · Eixo horizontal", "RS · Eixo vertical"
        };

        private InputDevice device;
        private readonly Func<InputDevice> findSource;
        private readonly Dictionary<Control, Binding> bindings = new Dictionary<Control, Binding>();
        private readonly Dictionary<Control, Button> targets = new Dictionary<Control, Button>();
        private readonly Timer poll = new Timer { Interval = 33 };
        private readonly ToolTip labels = new ToolTip();
        private readonly Font targetFont = new Font("Segoe UI", 9);
        private readonly Label command = Theme.Label("Selecione um comando", 15, Theme.Text);
        private readonly Label assignment = Theme.Label("", 11, Theme.Accent);
        private readonly Label hint = Theme.Label("Clique em um botão ou eixo da imagem e use o controle físico.", 10, Theme.Muted);
        private readonly Label axisNotice = Theme.Label("", 9, Theme.Accent);
        private readonly Button capture = Theme.Button("Remapear", 100);
        private readonly Button remove = Theme.Button("Usar automático", 174);
        private readonly Button reset = Theme.Button("Restaurar automático", 175);
        private readonly Button save = Theme.Button("Salvar perfil", 121, true);
        private readonly Panel diagram = new Panel { BackColor = Theme.Panel };
        private readonly Rectangle photoBounds = new Rectangle(25, 24, 510, 386);
        private Bitmap photo;
        private Control? selected;
        private MappingProfile draft;
        private bool useAutomatic;
        private bool edited;
        private short[] neutral;
        private bool[] heldButtons;
        private byte[] heldHats;
        private StickCentering stickCentering;
        private readonly System.Diagnostics.Stopwatch previewClock = System.Diagnostics.Stopwatch.StartNew();
        private bool waitingForDevice;

        public MappingProfile Profile { get { return draft; } }
        public InputDevice Source { get { return device; } }

        public MappingDialog(InputDevice device, string deviceLabel, Func<InputDevice> findSource = null)
        {
            this.device = device;
            this.findSource = findSource;
            useAutomatic = device.Profile == null ? device.HasAutomaticMapping : device.Profile.UseAutomatic;
            if (device.Profile != null)
                foreach (Binding binding in device.Profile.Bindings)
                    bindings.Add(binding.Control, binding);

            Text = "Mapear controle";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(900, 568);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10);
            BackColor = Theme.Background;

            var title = Theme.Label("Mapear controle", 22, Theme.Text);
            title.Location = new Point(24, 15);
            var name = Theme.Label(deviceLabel + "  ·  " + device.HardwareId, 11, Theme.Muted);
            name.Location = new Point(25, 58);
            name.MaximumSize = new Size(846, 0);
            Controls.Add(title);
            Controls.Add(name);

            diagram.Bounds = new Rectangle(24, 91, 560, 414);
            Controls.Add(diagram);
            var model = Theme.Label("Xbox 360", 10, Theme.Muted);
            model.Location = new Point(15, 11);
            diagram.Controls.Add(model);
            using (var resource = typeof(MappingDialog).Assembly.GetManifestResourceStream("PlayParaXbox.Xbox360.png"))
            using (var image = Image.FromStream(resource))
                photo = new Bitmap(image);
            diagram.Paint += delegate(object sender, PaintEventArgs e)
            {
                float horizontal = diagram.ClientSize.Width / 560f;
                float vertical = diagram.ClientSize.Height / 414f;
                e.Graphics.DrawImage(photo, new RectangleF(photoBounds.X * horizontal, photoBounds.Y * vertical,
                    photoBounds.Width * horizontal, photoBounds.Height * vertical));
            };
            AddTarget(Control.L2, "LT", 90, 110, 42);
            AddTarget(Control.L1, "LB", 177, 110, 42);
            AddTarget(Control.R1, "RB", 763, 55, 42);
            AddTarget(Control.R2, "RT", 854, 55, 42);
            AddTarget(Control.L3, "LS", 304, 66, 34);
            AddTarget(Control.R3, "RS", 605, 239, 34);
            AddTarget(Control.Select, "Back", 448, 133, 47);
            AddTarget(Control.PS, "Guia", 534, 152, 44);
            AddTarget(Control.Start, "Start", 619, 166, 47);
            AddTarget(Control.Up, "↑", 373, 163);
            AddTarget(Control.Down, "↓", 373, 265);
            AddTarget(Control.Left, "←", 317, 213);
            AddTarget(Control.Right, "→", 430, 213);
            AddTarget(Control.Cross, "A", 750, 236, 30, Color.FromArgb(164, 223, 122));
            AddTarget(Control.Circle, "B", 832, 203, 30, Color.FromArgb(255, 138, 132));
            AddTarget(Control.Square, "X", 706, 175, 30, Color.FromArgb(131, 199, 255));
            AddTarget(Control.Triangle, "Y", 785, 139, 30, Color.FromArgb(255, 214, 111));
            AddTarget(Control.LX, "LS ↔", 287, 674, 58);
            AddTarget(Control.LY, "LS ↕", 406, 674, 58);
            AddTarget(Control.RX, "RS ↔", 535, 674, 58);
            AddTarget(Control.RY, "RS ↕", 654, 674, 58);

            var details = new Panel { Bounds = new Rectangle(600, 91, 276, 414), BackColor = Theme.Panel };
            Controls.Add(details);
            var caption = Theme.Label("COMANDO XBOX 360", 9, Theme.Muted);
            caption.Location = new Point(17, 17);
            details.Controls.Add(caption);
            command.Location = new Point(16, 48);
            command.MaximumSize = new Size(245, 0);
            details.Controls.Add(command);
            assignment.Location = new Point(17, 120);
            assignment.MaximumSize = new Size(240, 0);
            details.Controls.Add(assignment);
            hint.Location = new Point(17, 167);
            hint.MaximumSize = new Size(240, 0);
            details.Controls.Add(hint);
            axisNotice.Location = new Point(17, 225);
            axisNotice.MaximumSize = new Size(240, 0);
            details.Controls.Add(axisNotice);
            capture.Location = new Point(17, 266);
            remove.Location = new Point(17, 312);
            details.Controls.Add(capture);
            details.Controls.Add(remove);

            var cancel = Theme.Button("Cancelar", 100);
            cancel.DialogResult = DialogResult.Cancel;
            CancelButton = cancel;
            reset.Location = new Point(24, 522);
            cancel.Location = new Point(643, 522);
            save.Location = new Point(755, 522);
            Controls.Add(reset);
            Controls.Add(cancel);
            Controls.Add(save);

            capture.Click += delegate { if (selected.HasValue) BeginCapture(selected.Value); };
            remove.Click += delegate
            {
                if (!selected.HasValue || !bindings.Remove(selected.Value))
                    return;
                neutral = null;
                stickCentering.ResetAxis(selected.Value);
                edited = true;
                UpdateDraft();
                ShowSelection("Atribuição atualizada.");
            };
            reset.Click += delegate
            {
                bindings.Clear();
                useAutomatic = true;
                neutral = null;
                stickCentering = new StickCentering();
                edited = true;
                UpdateDraft();
                ShowSelection("Padrão restaurado. Salve para aplicar.");
            };
            save.Click += delegate { if (device.Connected) DialogResult = DialogResult.OK; };
            poll.Tick += delegate { PollInput(); };
            Shown += delegate { poll.Start(); };
            FormClosed += delegate { poll.Stop(); };
            UpdateDraft();
            ShowSelection(hint.Text);
            device.Configuring = true;
        }

        private void AddTarget(Control control, string text, int x, int y, int width = 26, Color? color = null)
        {
            var button = Theme.Button(text, width);
            int left = photoBounds.Left + x * photoBounds.Width / 960 - width / 2;
            int top = photoBounds.Top + y * photoBounds.Height / 726 - 13;
            button.SetBounds(left, top, width, 26);
            button.Font = targetFont;
            button.BackColor = Theme.Background;
            button.ForeColor = color ?? Theme.Text;
            button.AccessibleName = Names[(int)control];
            labels.SetToolTip(button, button.AccessibleName);
            button.Click += delegate { BeginCapture(control); };
            diagram.Controls.Add(button);
            targets.Add(control, button);
        }

        private void UpdateDraft()
        {
            draft = new MappingProfile
            {
                Device = device.ProfileKey,
                Instance = device.ProfileInstance,
                UseAutomatic = useAutomatic,
                Bindings = bindings.Values.OrderBy(binding => binding.Control).ToList(),
                Calibration = RetainedCalibration()
            };
            save.Enabled = edited && draft.Fits(device.Raw);
            reset.Enabled = bindings.Count > 0 || (!useAutomatic && device.Profile != null);
        }

        private StickCalibration RetainedCalibration()
        {
            var previous = device.Calibration;
            if (previous == null || device.ProfileInstance == null)
                return null;
            var axes = new AxisCalibration[CalibrationSamples.AxisCount];
            for (int i = 0; i < axes.Length; i++)
            {
                Control axis = (Control)((int)Control.LX + i);
                Binding next;
                bindings.TryGetValue(axis, out next);
                Binding original = device.Profile == null ? null
                    : device.Profile.Bindings.FirstOrDefault(binding => binding.Control == axis);
                if (Object.ReferenceEquals(next, original))
                    axes[i] = previous.GetAxis(i);
            }
            return axes.Any(axis => axis != null) ? new StickCalibration { Axes = axes } : null;
        }

        private void ShowSelection(string message)
        {
            Binding binding = null;
            if (selected.HasValue)
                bindings.TryGetValue(selected.Value, out binding);
            command.Text = selected.HasValue ? Names[(int)selected.Value] : "Selecione um comando";
            assignment.Text = binding != null ? Describe(binding)
                : selected.HasValue ? (useAutomatic && device.HasAutomaticMapping ? "Mapeamento automático" : "Sem atribuição") : "";
            capture.Enabled = selected.HasValue && neutral == null;
            remove.Enabled = binding != null;
            remove.Text = useAutomatic && device.HasAutomaticMapping ? "Usar automático" : "Remover atribuição";
            hint.Text = message;
        }

        private static string Describe(Binding binding)
        {
            switch (binding.Kind)
            {
                case InputKind.Button: return "Botão físico " + (binding.Index + 1);
                case InputKind.Hat: return "Direcional " + (binding.Index + 1) + " · " + Names[
                    (int)(binding.Direction == 1 ? Control.Up : binding.Direction == 2 ? Control.Right
                        : binding.Direction == 4 ? Control.Down : Control.Left)].Substring("Direcional ".Length);
                default: return "Eixo " + (binding.Index + 1) + (binding.Direction > 0 ? " (+)" : " (−)");
            }
        }

        private void BeginCapture(Control control)
        {
            if (!device.Connected)
                return;
            selected = control;
            device.ReadRaw();
            neutral = (short[])device.Raw.Axes.Clone();
            heldButtons = (bool[])device.Raw.Buttons.Clone();
            heldHats = (byte[])device.Raw.Hats.Clone();
            string message = control >= Control.LX
                ? (control == Control.LX || control == Control.RX ? "Mova o analógico físico para a direita."
                    : "Mova o analógico físico para cima.")
                : "Pressione o botão, gatilho ou direcional físico que deseja usar.";
            if (control == Control.PS)
                message += " O Guia está disponível na saída DualShock 4.";
            ShowSelection(message);
        }

        private void PollInput()
        {
            if (!device.Connected && !ReconnectSource())
                return;
            device.ReadRaw();
            if (neutral != null && selected.HasValue)
            {
                for (int i = 0; i < heldButtons.Length; i++)
                    heldButtons[i] &= device.Raw.Buttons[i];
                for (int i = 0; i < heldHats.Length; i++)
                    if (device.Raw.Hats[i] == 0)
                        heldHats[i] = 0;
                Binding binding = device.Raw.Capture(selected.Value, neutral, heldButtons, heldHats);
                if (binding != null)
                {
                    bindings[binding.Control] = binding;
                    neutral = null;
                    stickCentering.ResetAxis(binding.Control);
                    edited = true;
                    UpdateDraft();
                    ShowSelection("Comando capturado. Teste no controle ou selecione outro.");
                }
            }
            XboxReport mapped = device.ReadMappedReport(draft);
            XboxReport preview = mapped;
            stickCentering.Apply(ref preview, previewClock.ElapsedMilliseconds);
            string offCenter = null;
            foreach (var target in targets)
            {
                bool active = preview.IsActive(target.Key);
                if (!active && mapped.IsActive(target.Key))
                    offCenter = offCenter == null ? target.Value.Text : offCenter + ", " + target.Value.Text;
                Color background = active ? Color.FromArgb(40, 91, 74) : Theme.Background;
                Color border = selected == target.Key || active ? Theme.Accent : Color.FromArgb(89, 111, 145);
                if (target.Value.BackColor != background)
                    target.Value.BackColor = background;
                if (target.Value.FlatAppearance.BorderColor != border)
                    target.Value.FlatAppearance.BorderColor = border;
            }
            string notice = offCenter == null
                ? (device.HasInputActivity ? "" : "Aguardando um movimento ou botão físico.")
                : "Aguardando centro de " + offCenter + ".";
            if (axisNotice.Text != notice)
                axisNotice.Text = notice;
        }

        private bool ReconnectSource()
        {
            var next = findSource == null ? null : findSource();
            if (next != null && next.Connected && next.Key == device.Key && next.ProfileKey == device.ProfileKey)
            {
                device.Configuring = false;
                device = next;
                device.Configuring = true;
                waitingForDevice = false;
                neutral = null;
                stickCentering = new StickCentering();
                foreach (Button button in targets.Values)
                    button.Enabled = true;
                UpdateDraft();
                ShowSelection("Controle reconectado. Selecione o comando para retomar a captura.");
                return true;
            }

            if (!waitingForDevice)
            {
                waitingForDevice = true;
                neutral = null;
                axisNotice.Text = "";
                foreach (Button button in targets.Values)
                {
                    button.Enabled = false;
                    button.BackColor = Theme.Background;
                }
                capture.Enabled = remove.Enabled = reset.Enabled = save.Enabled = false;
            }
            string message = next == null ? "Controle desconectado. Aguardando a reconexão."
                : "O Windows abriu outra interface. Reabra o mapeador pelo controle na lista.";
            if (hint.Text != message)
                hint.Text = message;
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                device.Configuring = false;
                poll.Dispose();
                labels.Dispose();
                targetFont.Dispose();
                if (photo != null)
                    photo.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
