using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed class ControllerTestWindow : Form
    {
        private static readonly Control[] Steps =
        {
            Control.Cross, Control.Circle, Control.Square, Control.Triangle, Control.Start, Control.Select,
            Control.Up, Control.Down, Control.Left, Control.Right, Control.L1, Control.R1, Control.L2, Control.R2,
            Control.LX, Control.LY, Control.RX, Control.RY, Control.L3, Control.R3
        };
        private static readonly string[] PhysicalNames =
        {
            "Cruz (✕)", "Círculo (○)", "Quadrado (□)", "Triângulo (△)",
            "Direcional ↑", "Direcional ↓", "Direcional ←", "Direcional →",
            "L1", "R1", "Select", "Start", "L3", "R3", "PS", "L2", "R2",
            "Analógico esquerdo →", "Analógico esquerdo ↑", "Analógico direito →", "Analógico direito ↑"
        };
        internal static readonly string[] XboxNames =
        {
            "A", "B", "X", "Y", "↑", "↓", "←", "→", "LB", "RB", "Back", "Start",
            "LS", "RS", "Guia", "LT", "RT", "LS horizontal", "LS vertical", "RS horizontal", "RS vertical"
        };

        private readonly InputDevice source;
        private readonly VirtualControllers output;
        private readonly bool checkMapping;
        private readonly bool xboxMode;
        private readonly Timer timer = new Timer { Interval = 25 };
        private readonly XboxLiveDiagram diagram = new XboxLiveDiagram();
        private readonly Label liveStatus = Theme.Label("", 10, Theme.Muted);
        private readonly TabControl pages = new TabControl { Dock = DockStyle.Fill };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Label progress = Theme.Label("", 10, Theme.Accent);
        private readonly Label prompt = Theme.Label("", 17, Theme.Text);
        private readonly Label physical = Theme.Label("", 10, Theme.Text);
        private readonly Label mapped = Theme.Label("", 10, Theme.Text);
        private readonly Label windows = Theme.Label("", 10, Theme.Text);
        private readonly Label feedback = Theme.Label("", 10, Theme.Muted);
        private readonly ListBox history = new ListBox { IntegralHeight = false };
        private readonly Button advance = Theme.Button("Próximo", 112, true);
        private readonly Button retry = Theme.Button("Repetir", 94);
        private readonly Button skip = Theme.Button("Pular", 82);
        private int index;
        private int passed;
        private int partial;
        private int skipped;
        private ControllerTestStep step;
        private string result;

        public ControllerTestWindow(InputDevice source, VirtualControllers output, OutputMode mode)
        {
            this.source = source;
            this.output = output;
            checkMapping = source.Mapped;
            xboxMode = mode == OutputMode.Xbox360 || mode == OutputMode.ParsecXbox360 || mode == OutputMode.SteamXbox360
                || VirtualControllers.IsModern(mode);
            Text = "Teste rápido do controle";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            ClientSize = new Size(720, 500);
            MinimumSize = new Size(620, 495);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10);
            BackColor = Theme.Background;
            ForeColor = Theme.Text;

            Controls.Add(pages);
            var live = new TabPage("Ao vivo") { BackColor = Theme.Background, Padding = new Padding(12) };
            var guided = new TabPage("Teste guiado") { BackColor = Theme.Background };
            pages.TabPages.AddRange(new[] { live, guided });
            var liveLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            liveLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            liveLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            liveLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            liveLayout.Controls.Add(diagram, 0, 0);
            liveStatus.Dock = DockStyle.Fill;
            liveLayout.Controls.Add(liveStatus, 0, 1);
            var closeLive = Theme.Button("Fechar", 90);
            closeLive.DialogResult = DialogResult.Cancel;
            closeLive.Anchor = AnchorStyles.Right;
            liveLayout.Controls.Add(closeLive, 0, 2);
            live.Controls.Add(liveLayout);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(22, 18, 22, 16) };
            foreach (int height in new[] { 34, 25, 26, 40, 103, 52, -1, 42 })
                layout.RowStyles.Add(height < 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
            guided.Controls.Add(layout);
            layout.Controls.Add(Theme.Label("Teste rápido do controle", 21, Theme.Text), 0, 0);
            var name = Theme.Label(source.Name + "  ·  " + output.Status(source), 9, Theme.Muted);
            name.AutoSize = false;
            name.Dock = DockStyle.Fill;
            name.AutoEllipsis = true;
            layout.Controls.Add(name, 0, 1);
            layout.Controls.Add(progress, 0, 2);
            layout.Controls.Add(prompt, 0, 3);

            var readings = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Theme.Panel, Padding = new Padding(10, 3, 8, 3) };
            readings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 178));
            readings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            string[] captions = { "Controle físico", "Mapeamento", "Saída Xbox no Windows" };
            Label[] readingsLabels = { physical, mapped, windows };
            for (int i = 0; i < readingsLabels.Length; i++)
            {
                readings.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / readingsLabels.Length));
                var caption = Theme.Label(captions[i], 10, Theme.Muted);
                caption.Anchor = AnchorStyles.Left;
                readings.Controls.Add(caption, 0, i);
                var label = readingsLabels[i];
                label.AutoSize = false;
                label.Dock = DockStyle.Fill;
                label.TextAlign = ContentAlignment.MiddleLeft;
                label.AutoEllipsis = true;
                readings.Controls.Add(label, 1, i);
            }
            layout.Controls.Add(readings, 0, 4);
            feedback.AutoSize = false;
            feedback.Dock = DockStyle.Fill;
            feedback.TextAlign = ContentAlignment.MiddleLeft;
            layout.Controls.Add(feedback, 0, 5);
            history.Dock = DockStyle.Fill;
            history.BackColor = Theme.Panel;
            history.ForeColor = Theme.Text;
            history.BorderStyle = BorderStyle.None;
            history.AccessibleName = "Resultado por comando";
            layout.Controls.Add(history, 0, 6);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
            var close = Theme.Button("Fechar", 90);
            close.DialogResult = DialogResult.Cancel;
            CancelButton = close;
            actions.Controls.AddRange(new[] { close, advance, retry, skip });
            layout.Controls.Add(actions, 0, 7);
            advance.Click += delegate { Next(result); };
            retry.Click += delegate { Begin(); };
            skip.Click += delegate { Next("Pulado"); };
            timer.Tick += delegate { Poll(); };
            pages.SelectedIndexChanged += delegate
            {
                if (pages.SelectedTab == guided && index < Steps.Length)
                    Begin();
            };
            Shown += delegate { timer.Start(); };
        }

        private void Begin()
        {
            if (!source.Connected)
            {
                ShowDisconnected();
                return;
            }
            Control command = Steps[index];
            source.ReadRaw();
            step = new ControllerTestStep(command, source.Raw, source.ReadMappedReport(source.Profile), ReadWindows(), clock.ElapsedMilliseconds);
            result = null;
            progress.Text = String.Format("Etapa {0} de {1}  ·  Xbox {2}", index + 1, Steps.Length, XboxNames[(int)command]);
            prompt.Text = PhysicalNames[(int)command];
            feedback.Text = command >= Control.LX ? "Mova na direção indicada até o fim do curso e solte."
                : "Aperte e solte o comando indicado.";
            physical.Text = "Aguardando entrada";
            mapped.Text = checkMapping ? "Aguardando comando" : "Configure este controle para verificar o mapa";
            windows.Text = WindowStatus();
            advance.Text = index == Steps.Length - 1 ? "Resultado" : "Próximo";
            advance.Enabled = retry.Enabled = false;
            skip.Enabled = true;
            timer.Start();
        }

        private XboxReport? ReadWindows()
        {
            XInput.State state;
            if (!xboxMode || !output.TryReadXbox(source, out state))
                return null;
            return new XboxReport
            {
                Buttons = state.Buttons, LX = state.LX, LY = state.LY, RX = state.RX,
                RY = state.RY, LT = state.LT, RT = state.RT
            };
        }

        private string WindowStatus()
        {
            if (!xboxMode)
                return "Disponível nos modos Xbox";
            return step.WindowsAvailable ? "Aguardando comando"
                : !output.Active ? "Emulação desativada" : "Sem leitura XInput · " + output.Status(source);
        }

        private void Poll()
        {
            if (!source.Connected)
            {
                ShowDisconnected();
                return;
            }
            source.ReadRaw();
            var mapping = source.ReadMappedReport(source.Profile);
            var windowsReport = ReadWindows();
            if (pages.SelectedIndex == 0)
            {
                bool waitingForWindows = xboxMode && output.Active && !windowsReport.HasValue;
                diagram.ShowReport(windowsReport ?? mapping, !waitingForWindows);
                var message = windowsReport.HasValue ? "OK verde · Comando recebido pelo Windows"
                    : waitingForWindows ? "Comando mapeado · aguardando leitura do Windows"
                    : checkMapping ? "OK verde · Comando mapeado para Xbox"
                    : "Configure este controle para testar o mapeamento.";
                if (liveStatus.Text != message)
                    liveStatus.Text = message;
                return;
            }
            if (step == null || result != null || index >= Steps.Length)
                return;
            step.Observe(source.Raw, mapping, windowsReport, clock.ElapsedMilliseconds);
            if (step.Physical != null)
                physical.Text = DescribeBinding(step.Physical) + (step.Released ? " · solto" : " · ativo");
            if (checkMapping && step.MappedCommands != 0)
                mapped.Text = DescribeCommands(step.MappedCommands) + (step.MappedReleased ? " · solto" : "");
            if (step.WindowsCommands != 0)
                windows.Text = DescribeCommands(step.WindowsCommands) + (step.WindowsReleased ? " · solto" : "");
            else if (step.WindowsLost)
                windows.Text = "Saída Xbox desconectada";
            if (!step.Finished)
                return;

            result = step.Result(checkMapping);
            feedback.Text = result == "Confirmado" ? "O comando chegou ao Windows e voltou ao repouso." : result + ".";
            advance.Enabled = retry.Enabled = true;
            skip.Enabled = false;
        }

        private void ShowDisconnected()
        {
            timer.Stop();
            diagram.ShowReport(new XboxReport(), false);
            liveStatus.Text = "Controle desconectado. Feche o teste e selecione o controle após reconectar.";
            feedback.Text = "Controle desconectado. Feche o teste e selecione o controle após reconectar.";
            advance.Enabled = retry.Enabled = skip.Enabled = false;
        }

        private void Next(string outcome)
        {
            if (outcome == null)
                return;
            if (outcome == "Confirmado") passed++;
            if (outcome == "Entrada e mapa confirmados" || outcome == "Entrada física confirmada") partial++;
            if (outcome == "Pulado") skipped++;
            history.Items.Add(PhysicalNames[(int)Steps[index]] + "  ·  " + outcome);
            history.TopIndex = history.Items.Count - 1;
            if (++index < Steps.Length)
            {
                Begin();
                return;
            }
            progress.Text = "Resultado";
            prompt.Text = "Teste concluído";
            feedback.Text = String.Format("{0} confirmados no Windows  ·  {1} parciais  ·  {2} a revisar  ·  {3} pulados",
                passed, partial, Steps.Length - passed - partial - skipped, skipped);
            advance.Enabled = retry.Enabled = skip.Enabled = false;
        }

        private static string DescribeBinding(Binding binding)
        {
            string label = binding.Kind == InputKind.Button ? "Botão físico"
                : binding.Kind == InputKind.Hat ? "Direcional físico" : "Eixo físico";
            return label + " " + (binding.Index + 1);
        }

        private static string DescribeCommands(int mask)
        {
            return String.Join(", ", XboxNames.Where((name, i) => (mask & (1 << i)) != 0));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                timer.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class ControllerTestStep
    {
        private readonly Control command;
        private readonly long deadline;
        private readonly short[] neutral;
        private readonly bool[] heldButtons;
        private readonly byte[] heldHats;
        private readonly XboxReport initialMap;
        private readonly XboxReport initialWindows;
        private long releasedAt;
        private bool mappingArmed;
        private bool windowsArmed;
        private bool mappedExpected;
        private bool windowsExpected;
        public Binding Physical { get; private set; }
        public bool Released { get; private set; }
        public bool MappedReleased { get; private set; }
        public bool WindowsReleased { get; private set; }
        public bool WindowsAvailable { get; private set; }
        public bool WindowsLost { get; private set; }
        public int MappedCommands { get; private set; }
        public int WindowsCommands { get; private set; }
        public bool Finished { get; private set; }

        public ControllerTestStep(Control command, RawState raw, XboxReport mapping, XboxReport? windows, long now)
        {
            this.command = command;
            deadline = now + 10000;
            neutral = (short[])raw.Axes.Clone();
            heldButtons = (bool[])raw.Buttons.Clone();
            heldHats = (byte[])raw.Hats.Clone();
            initialMap = mapping;
            initialWindows = windows.GetValueOrDefault();
            WindowsAvailable = windows.HasValue;
            mappingArmed = !mapping.IsActive(command);
            windowsArmed = !initialWindows.IsActive(command);
        }

        public void Observe(RawState raw, XboxReport mapping, XboxReport? windows, long now)
        {
            if (Physical == null)
            {
                for (int i = 0; i < heldButtons.Length; i++)
                    heldButtons[i] &= raw.Buttons[i];
                for (int i = 0; i < heldHats.Length; i++)
                    if (raw.Hats[i] == 0)
                        heldHats[i] = 0;
                for (int i = 0; i < neutral.Length; i++)
                    if (command >= Control.LX && Math.Abs((int)neutral[i]) > 12000 && Math.Abs((int)raw.Axes[i]) < 7000)
                        neutral[i] = raw.Axes[i];
                Physical = raw.Capture(command, neutral, heldButtons, heldHats);
            }
            mappingArmed |= !mapping.IsActive(command);
            windowsArmed |= windows.HasValue && !windows.Value.IsActive(command);
            if (Physical != null)
            {
                if (!Released && Physical.Read(raw) < (Physical.Kind == InputKind.Axis ? 4000 : 1))
                {
                    Released = true;
                    releasedAt = now;
                }
                MappedCommands |= Changes(initialMap, mapping);
                mappedExpected |= mappingArmed && Activated(mapping);
                if (mappedExpected)
                    MappedCommands |= 1 << (int)command;
                MappedReleased = mappedExpected && !mapping.IsActive(command);
                if (WindowsAvailable && windows.HasValue)
                {
                    WindowsCommands |= Changes(initialWindows, windows.Value);
                    windowsExpected |= windowsArmed && Activated(windows.Value);
                    if (windowsExpected)
                        WindowsCommands |= 1 << (int)command;
                    WindowsReleased = windowsExpected && !windows.Value.IsActive(command);
                }
                WindowsLost |= WindowsAvailable && !windows.HasValue;
            }
            Finished = now >= deadline || (Released && (now - releasedAt >= 250
                || (MappedReleased && WindowsReleased)));
        }

        public string Result(bool checkMapping)
        {
            if (Physical == null) return "Sem mudança na entrada física";
            if (!Released) return "O comando físico ficou ativo";
            if (!checkMapping) return "Entrada física confirmada";
            if (!mappedExpected) return MappedCommands == 0 ? "Entrada detectada sem comando mapeado" : "Comando mapeado diferente do esperado";
            if (!MappedReleased) return "O comando mapeado ficou ativo";
            if (!WindowsAvailable || WindowsLost) return "Entrada e mapa confirmados";
            if (!windowsExpected) return WindowsCommands == 0 ? "Comando não recebido pelo Windows" : "O Windows recebeu outro comando";
            if (!WindowsReleased) return "O comando ficou ativo no Windows";
            return "Confirmado";
        }

        private bool Activated(XboxReport current)
        {
            switch (command)
            {
                case Control.LX: return current.LX > 4096;
                case Control.LY: return current.LY > 4096;
                case Control.RX: return current.RX > 4096;
                case Control.RY: return current.RY > 4096;
                default: return current.IsActive(command);
            }
        }

        private static int Changes(XboxReport before, XboxReport current)
        {
            int changes = 0;
            for (int i = 0; i <= (int)Control.RY; i++)
                if (current.IsActive((Control)i) && !before.IsActive((Control)i))
                    changes |= 1 << i;
            return changes;
        }
    }
}
