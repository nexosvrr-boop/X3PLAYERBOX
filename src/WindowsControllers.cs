using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PlayParaXbox
{
    // Apenas apresentação. Uma vaga do Windows nunca vira InputDevice, perfil ou alvo de ocultação.
    internal sealed class ControllerEntry
    {
        internal readonly InputDevice Device;
        internal readonly int Slot;
        internal readonly bool Phone;
        internal readonly string Key;
        internal bool Direct { get { return Device == null; } }

        internal ControllerEntry(InputDevice device, int slot, bool phone = false)
        {
            Device = device;
            Slot = slot;
            Phone = phone;
            Key = Direct ? "XINPUT:" + slot : device.Key;
        }

        internal static ControllerEntry[] Combine(IEnumerable<ControllerEntry> sources, int directSlots, int phones)
        {
            var rows = sources.ToList();
            for (int i = 0; i < XInput.PlayerLimit; i++)
                if ((directSlots & (1 << i)) != 0)
                    rows.Add(new ControllerEntry(null, i, (phones & (1 << i)) != 0));
            return rows.OrderBy(row => row.Slot < 0 ? XInput.PlayerLimit : row.Slot)
                .ThenBy(row => row.Direct ? 0u : row.Device.Id).ToArray();
        }
    }

    internal sealed class WindowsSlots
    {
        private int previous;
        public int Visible { get; private set; }

        // Durante a criação o Windows pode contar a saída antes de informar seu número.
        // Na remoção, a última leitura pode ainda incluir a vaga recém-liberada.
        public void Update(int connected, int managed, bool connecting)
        {
            int free = connected & ~managed;
            Visible = free & previous & (connecting ? Visible : -1);
            previous = free;
        }

        public bool Contains(int index)
        {
            return index >= 0 && index < XInput.PlayerLimit && (Visible & (1 << index)) != 0;
        }
    }

    internal sealed class WindowsControllerWindow : Form
    {
        public WindowsControllerWindow(int slot, bool phone, Func<bool> present, Action configure)
        {
            Text = "Jogador " + (slot + 1) + (phone ? "  ·  Celular" : "  ·  XInput do Windows");
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 10);
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(718, 537);
            MinimumSize = new Size(570, 415);
            MinimizeBox = false;
            ShowInTaskbar = false;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(14) };
            foreach (int height in new[] { 32, 0, 76, 40 })
                layout.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
            Controls.Add(layout);
            var status = Theme.Label("Verificando a vaga XInput…", 11, Theme.Accent);
            var diagram = new XboxLiveDiagram();
            var note = Theme.Label(phone
                ? "Ajuste os botões e o layout no navegador do celular. Para gerenciar a conexão, abra a aba Celular."
                : "O Windows já recebe comandos Xbox. Para remapear, use o aplicativo do driver ou o modo DirectInput, se disponível. No PS3 com DsHidMini, escolha CGP no ControlApp e reconecte. Quando a origem física aparecer, clique em Mapear.", 9.5f, Theme.Muted);
            note.AutoSize = false;
            note.Dock = DockStyle.Fill;
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.RightToLeft };
            var close = Theme.Button("Fechar", 92);
            close.DialogResult = DialogResult.Cancel;
            CancelButton = close;
            var settings = Theme.Button(phone ? "Abrir aba Celular" : "Painel do Windows", 165, true);
            settings.Click += delegate { if (phone) Close(); configure(); };
            buttons.Controls.AddRange(new[] { close, settings });
            layout.Controls.Add(status, 0, 0);
            layout.Controls.Add(diagram, 0, 1);
            layout.Controls.Add(note, 0, 2);
            layout.Controls.Add(buttons, 0, 3);
            var timer = new Timer { Interval = 25 };
            timer.Tick += delegate
            {
                XboxReport report;
                if (!present() || !XInput.TryReadSlot(slot, out report))
                {
                    timer.Stop();
                    diagram.ShowReport(new XboxReport(), false);
                    status.Text = "Vaga desconectada. Volte à lista e selecione o controle.";
                    return;
                }
                status.Text = "Jogador " + (slot + 1) + "  ·  OK verde quando o Windows recebe o comando";
                diagram.ShowReport(report, true);
            };
            Shown += delegate { timer.Start(); };
            Disposed += delegate { timer.Dispose(); };
        }
    }
}
