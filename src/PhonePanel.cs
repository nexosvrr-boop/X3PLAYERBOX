using System;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using System.Windows.Forms;
using QRCoder;
using Widget = System.Windows.Forms.Control;

namespace PlayParaXbox
{
    internal sealed class PhonePanel : UserControl
    {
        private readonly Action<bool> signal;
        private readonly ComboBox networks = new ComboBox { Width = 235, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Button toggle = Theme.Button("Ativar Wi-Fi", 133, true);
        private readonly Button renew = Theme.Button("Novo QR Code", 127);
        private readonly Button settings = Theme.Button("Configurações", 124);
        private readonly Button all = Theme.Button("Desconectar todos", 153);
        private readonly PictureBox qr = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.CenterImage,
            AccessibleName = "Convite individual por QR Code", Margin = new Padding(0,0,16,0) };
        private readonly Label heading = Theme.Label("Celular como controle", 17, Theme.Text);
        private readonly Label state = Theme.Label("", 11, Theme.Accent);
        private readonly Label hint = Theme.Label("", 10, Theme.Muted);
        private readonly Label counter = Theme.Label("", 11, Theme.Text);
        private readonly Label info = Theme.Label("", 9, Theme.Muted);
        private readonly DataGridView grid = new DataGridView();
        private readonly Timer ui = new Timer { Interval = 250 };
        private PhoneServer server;
        private X509Certificate2 custom;
        private bool starting;
        private string lastError;
        internal int ConnectedPhones { get; private set; }
        internal int PhoneSlots { get; private set; }
        internal bool Inviting { get { return server != null && qr.Image != null; } }
        public bool Active { get { return starting || server != null; } }

        private static FlowLayoutPanel Row(params Widget[] items)
        {
            var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            panel.Controls.AddRange(items);
            return panel;
        }

        public PhonePanel(Action<string> manual, Action<bool> signal)
        {
            this.signal = signal;
            Dock = DockStyle.Fill;
            Font = new Font("Segoe UI", 10);
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Margin = Padding.Empty };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach (int h in new[] { 41, 41, 202, 42, -1, 35 })
                root.RowStyles.Add(h < 0 ? new RowStyle(SizeType.Percent,100) : new RowStyle(SizeType.Absolute,h));
            Controls.Add(root);
            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.Controls.Add(heading,0,0);
            var help = Theme.Button("Como conectar", 135);
            header.Controls.Add(help,1,0);
            help.Click += delegate { manual("celular"); };
            root.Controls.Add(header,0,0);
            networks.Margin = new Padding(0,4,10,0);
            networks.AccessibleName = "Rede local do computador";
            root.Controls.Add(Row(networks,toggle,renew,settings),0,1);

            var pair = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            pair.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,218));
            pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            pair.Controls.Add(qr,0,0);
            qr.Paint += delegate(object sender, PaintEventArgs e)
            {
                if (qr.Image != null) return;
                var g = e.Graphics;
                var box = new Rectangle(18,18,qr.Width-37,qr.Height-37);
                if (box.Width < 50 || box.Height < 50) return;
                using (var pen = new Pen(Theme.Border, 2))
                    foreach (var corner in new[] { new Point(box.Left,box.Top),new Point(box.Right,box.Top),
                        new Point(box.Left,box.Bottom),new Point(box.Right,box.Bottom) })
                    {
                        g.DrawLine(pen,corner,new Point(corner.X+(corner.X==box.Left ? 22 : -22),corner.Y));
                        g.DrawLine(pen,corner,new Point(corner.X,corner.Y+(corner.Y==box.Top ? 22 : -22)));
                    }
                TextRenderer.DrawText(g, Active ? "Sem convite" : "Wi-Fi desligado", Font, box, Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            var stack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(4,6,0,0) };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
            stack.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            stack.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
            foreach (var label in new[] {state,hint,info,counter})
            { label.AutoSize = false; label.Dock = DockStyle.Fill; label.TextAlign = ContentAlignment.MiddleLeft; }
            stack.Controls.Add(state,0,0);
            stack.Controls.Add(hint,0,1);
            var cert = Theme.Button("Ver certificado", 129);
            cert.Click += delegate
            {
                if (server == null) { Settings(); return; }
                MessageBox.Show(this, server.Origin + "\r\n\r\nSHA-256\r\n" + server.Fingerprint.Substring(0,47) +
                    "\r\n" + server.Fingerprint.Substring(48) +
                    "\r\n\r\nCompare no visualizador de certificados do navegador antes de confiar. Se não puder verificar ou se divergir, cancele. Em Configurações, você pode escolher um certificado já confiável.",
                    "Identidade do computador", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            stack.Controls.Add(Row(cert, all),0,2);
            pair.Controls.Add(stack,1,0);
            root.Controls.Add(pair,0,2);
            root.Controls.Add(counter,0,3);
            grid.Dock = DockStyle.Fill; grid.Margin = Padding.Empty;
            grid.BorderStyle = BorderStyle.None;
            grid.EnableHeadersVisualStyles = grid.AllowUserToResizeColumns = grid.AllowUserToResizeRows = false;
            grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.MultiSelect = grid.RowHeadersVisible = false;
            grid.ReadOnly = true;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = 29;
            grid.RowTemplate.Height = 32;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dispositivo", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Jogador", Width = 75 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Conexão", Width = 145 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Latência", Width = 126 });
            grid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "Parear", Width = 86, FlatStyle = FlatStyle.Flat });
            grid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "Ação", Width = 111, FlatStyle = FlatStyle.Flat });
            foreach (DataGridViewColumn col in grid.Columns) col.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.CellContentClick += Action;
            root.Controls.Add(grid,0,4);
            root.Controls.Add(info,0,5);
            toggle.Click += delegate { if (server == null) StartServer(); else StopServer(); };
            renew.Click += delegate { Invite(); };
            settings.Click += delegate { Settings(); };
            all.Click += delegate
            {
                if (server == null) return;
                server.Hub.Disconnect(0);
                ShowPlayers();
            };
            networks.DropDown += delegate { if (!Active) RefreshNetworks(); };
            ui.Tick += delegate { ShowPlayers(); };
            ApplyTheme();
            ShowPlayers();
        }

        public void Visit()
        {
            if (!Active) RefreshNetworks();
            ShowPlayers();
        }

        private void RefreshNetworks()
        {
            var old = networks.SelectedItem as PhoneNetwork;
            networks.Items.Clear();
            try
            {
                foreach (var n in PhoneNetwork.List())
                {
                    networks.Items.Add(n);
                    if (old != null && n.Address.Equals(old.Address)) networks.SelectedItem = n;
                }
            }
            catch (Exception ex) { info.Text = ex.Message; }
            if (networks.Items.Count > 0 && networks.SelectedIndex < 0) networks.SelectedIndex = 0;
            toggle.Enabled = networks.SelectedIndex >= 0;
        }

        public void ApplyTheme()
        {
            qr.BackColor = networks.BackColor = grid.BackgroundColor = Theme.Panel;
            networks.ForeColor = grid.DefaultCellStyle.ForeColor = grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            grid.DefaultCellStyle.BackColor = Theme.Panel;
            grid.DefaultCellStyle.SelectionBackColor = grid.GridColor = Theme.Selection;
            grid.ColumnHeadersDefaultCellStyle.BackColor = grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Background;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            qr.Invalidate();
        }

        private void Settings()
        {
            if (Active)
            {
                MessageBox.Show(this, "Para mudar o certificado ou a rede, desligue o Wi-Fi nesta aba. No celular, use Ajustes para editar o layout, a vibração e a direção por inclinação.",
                    "Configurações", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var choice = MessageBox.Show(this, "Usar um certificado HTTPS pessoal do Windows?\r\n\r\nSim • Selecione um certificado de servidor com nome DNS local e chave privada, já confiável no celular.\r\n\r\nNão • Gerar um certificado temporário a cada ativação. Compare a impressão SHA-256 no navegador. Nenhuma autoridade será instalada.\r\n\r\nA conexão usa somente a rede selecionada, na porta TCP 42836. Escolha uma rede doméstica confiável.",
                "Configurações de conexão", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (choice == DialogResult.Cancel) return;
            X509Certificate2 next = null;
            if (choice == DialogResult.Yes)
            {
                var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
                try
                {
                    store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                    var candidates = store.Certificates.Find(X509FindType.FindByApplicationPolicy, "1.3.6.1.5.5.7.3.1", true);
                    if (candidates.Count == 0) { MessageBox.Show(this,"Não há certificados de servidor disponíveis."); return; }
                    var selection = X509Certificate2UI.SelectFromCollection(candidates, "X3PLAYERBOX", "Escolha o certificado para HTTPS local.",
                        X509SelectionFlag.SingleSelection, Handle);
                    if (selection.Count == 0) return;
                    next = new X509Certificate2(selection[0]);
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message); return; }
                finally { store.Close(); }
            }
            if (custom != null) custom.Dispose();
            custom = next;
            ShowPlayers();
        }

        private async void StartServer()
        {
            var network = networks.SelectedItem as PhoneNetwork;
            if (Active || network == null) return;
            starting = true;
            toggle.Enabled = networks.Enabled = settings.Enabled = false;
            state.Text = "Preparando conexão segura…";
            try
            {
                var created = await Task.Run(() => new PhoneServer(network, custom, () => new PhoneXbox()));
                if (IsDisposed || !starting) { created.Dispose(); return; }
                server = created;
                signal(true);
                toggle.Text = "Desligar Wi-Fi";
                lastError = null;
                Invite();
                ui.Start();
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                {
                    StopServer();
                    info.Text = "Falha ao ativar. " + ex.GetBaseException().Message;
                }
            }
            finally { starting = false; if (!IsDisposed) { toggle.Enabled = settings.Enabled = true; networks.Enabled = server == null; } }
        }

        internal static Bitmap MakeQr(string url)
        {
            using (var generator = new QRCodeGenerator())
            using (var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M))
            using (var code = new QRCode(data))
                return code.GetGraphic(Math.Max(1, 200 / data.ModuleMatrix.Count));
        }

        private void SetImage(Image image)
        {
            var old = qr.Image;
            qr.Image = image;
            if (old != null) old.Dispose();
            qr.Invalidate();
        }

        private void Invite()
        {
            if (server == null) return;
            string ticket = server.Hub.NewTicket();
            if (ticket != null) SetImage(MakeQr(server.Origin + "/#" + ticket));
            ShowPlayers();
        }

        private void Action(object sender, DataGridViewCellEventArgs e)
        {
            if (server == null || e.RowIndex < 0 || e.ColumnIndex < 4) return;
            var player = grid.Rows[e.RowIndex].Tag as PhoneView;
            if (player == null) return;
            var hub = server.Hub;
            if (e.ColumnIndex == 5) hub.Disconnect(player.Id);
            else if (player.Pending && MessageBox.Show(this, "O celular de " + player.Name + " (" + player.Address +
                ") mostra o código " + player.Code + "?\r\n\r\nConfirme somente se os seis números forem iguais.",
                "Autorizar controle", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                hub.Approve(player.Id);
            ShowPlayers();
        }

        private void ShowPlayers()
        {
            if (server != null && server.Stopped)
            {
                StopServer();
                info.Text = "A rede mudou ou a conexão foi interrompida. Ative novamente.";
                return;
            }
            var rows = server == null ? new PhoneView[0] : server.Hub.Snapshot();
            int seconds = server == null ? 0 : server.Hub.Seconds;
            if (seconds == 0 && qr.Image != null) SetImage(null);
            PhoneSlots = 0;
            foreach (var row in rows)
                if (row.Slot >= 0 && row.Slot < XInput.PlayerLimit) PhoneSlots |= 1 << row.Slot;
            ConnectedPhones = rows.Count(p => !p.Pending && p.Slot >= 0 && p.State == "Conectado");
            bool pending = rows.Any(r => r.Pending);
            renew.Enabled = server != null && !pending && rows.Length < 4;
            all.Enabled = rows.Length != 0 || seconds > 0;
            state.Text = server == null ? "Conecte pela rede da sua casa" : pending ? "Compare o código e autorize abaixo" :
                seconds > 0 ? "Escaneie o QR Code   ·   " + seconds + " s" : rows.Length == 4 ? "Quatro celulares pareados" : "Convite encerrado";
            hint.Text = server == null ?
                "1. Escolha a rede do PC e ative o Wi-Fi nesta aba.\r\n2. No celular, use o Wi-Fi da mesma rede. O PC pode usar cabo.\r\n3. Leia o QR e confirme o código no computador.\r\n\r\nCada celular usa uma vaga Xbox 360 pelo ViGEmBus." :
                server.Origin + "\r\n" + (custom == null ? "Certificado temporário. Se houver aviso, compare o SHA-256 em Ver certificado. Sem conseguir verificar, cancele." :
                "Certificado pessoal. Interrompa se o navegador exibir um aviso de segurança.") +
                "\r\n\r\nUm QR por pessoa. Toque em Novo QR Code para convidar outro jogador.";
            int used = server == null ? 0 : XInput.CountConnected();
            counter.Text = "Celulares   " + rows.Length + "/4" + (server == null ? "" : "      ·      XInput no Windows   " + used + "/4 ocupadas");
            if (server != null && server.Hub.Error != null) lastError = server.Hub.Error;
            info.Text = lastError ?? (server == null ? (networks.Items.Count == 0 ? "Nenhuma rede IPv4 privada disponível. Confira o Wi-Fi ou Ethernet." :
                custom == null ? "Certificado temporário por sessão   ·   A conexão começa desligada." : "Certificado pessoal selecionado.") :
                "Wi-Fi independente dos controles físicos   ·   Sem sinal, os botões são soltos e a vaga fica reservada por 15 s.");
            if (grid.Rows.Count != rows.Length) grid.RowCount = rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                var p = rows[i];
                var row = grid.Rows[i];
                row.Tag = p;
                string quality = p.Latency <= 15 ? "Excelente" : p.Latency <= 30 ? "Boa" : p.Latency <= 60 ? "Regular" :
                    p.Latency <= 100 ? "Alta" : "Ruim";
                string[] values = { p.Name, p.Slot < 0 ? "—" : "J" + (p.Slot + 1), p.State,
                    p.Latency < 0 ? "—" : p.Latency + " ms · " + quality, p.Pending ? "Autorizar" : "✓", p.Pending ? "Recusar" : "Desconectar" };
                for (int j = 0; j < values.Length; j++) if (!Object.Equals(row.Cells[j].Value, values[j])) row.Cells[j].Value = values[j];
                row.Cells[3].Style.ForeColor = row.Cells[3].Style.SelectionForeColor = p.Latency < 0 ? Theme.Muted :
                    p.Latency <= 30 ? Color.LightGreen : p.Latency <= 60 ? Color.Khaki : p.Latency <= 100 ? Color.SandyBrown : Color.LightCoral;
            }
        }

        public void StopServer()
        {
            ConnectedPhones = PhoneSlots = 0;
            starting = false;
            ui.Stop();
            if (server != null) { server.Dispose(); server = null; }
            lastError = null;
            signal(false);
            toggle.Text = "Ativar Wi-Fi";
            networks.Enabled = true;
            ShowPlayers();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                starting = false;
                ui.Dispose();
                if (server != null) server.Dispose();
                if (custom != null) custom.Dispose();
                if (qr.Image != null) qr.Image.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
