using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using WinControl = System.Windows.Forms.Control;

namespace PlayParaXbox
{
    internal sealed class DriverCenter : UserControl
    {
        private readonly DriverPreferences prefs;
        private readonly Func<string> blockReason;
        private readonly string appFolder;
        private readonly Button local = Theme.Button("Usar arquivo…", 126);
        private readonly Action<bool> alert;
        private readonly Action<string> manual;
        private readonly string logFile;
        private readonly DataGridView grid = new DataGridView();
        private readonly Label notice = Theme.Label("Verificando componentes…", 10, Theme.Muted);
        private readonly TextBox detail = new TextBox();
        private readonly Button scan = Theme.Button("Verificar drivers", 128);
        private readonly Button check = Theme.Button("Verificar atualizações", 164);
        private readonly Button needed = Theme.Button("Instalar necessários", 158, true);
        private readonly Button history = Theme.Button("Histórico", 83);
        private readonly Button repair = Theme.Button("Reparar", 82);
        private readonly ToolTip hints = new ToolTip();
        private readonly Button official = Theme.Button("Site oficial", 94);
        private readonly CheckBox startup = Option("Verificar ao iniciar");
        private readonly CheckBox notify = Option("Avisar sobre atualizações");
        private readonly CheckBox download = Option("Baixar atualizações automaticamente");
        private readonly CheckBox bluetooth = Option("Uso PS3 por Bluetooth");
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly System.Windows.Forms.Timer periodic = new System.Windows.Forms.Timer { Interval = 60000 };
        private DriverInventory inventory;
        private bool busy;
        private OutputMode mode;
        private bool hide;
        private DateTime retry;
        public bool Installing { get; private set; }
        internal event Action InstallingChanged;
        internal event Action<string> AskRunna;
        internal DriverInventory CurrentInventory { get { return inventory; } }
        public bool FirstVisit { get { return !prefs.Seen; } }
        public bool NeedsHide { get { return inventory != null && inventory[DriverPackage.Hide].Missing && hide; } }
        public bool NeedsBus { get { return inventory != null && inventory[DriverPackage.Bus].Missing && inventory[DriverPackage.Bus].Required; } }

        private static CheckBox Option(string title)
        {
            return new CheckBox { Text = title, AutoSize = true, Margin = new Padding(0, 7, 13, 0) };
        }
        private static FlowLayoutPanel Line(params WinControl[] controls)
        {
            var line = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            line.Controls.AddRange(controls);
            return line;
        }

        public DriverCenter(string folder, Func<string> blockReason, Action<bool> alert, Action<string> manual)
        {
            this.blockReason = blockReason; appFolder = folder; this.alert = alert; this.manual = manual;
            prefs = new DriverPreferences(folder);
            logFile = Path.Combine(folder, "historico-drivers.txt");
            Dock = DockStyle.Fill;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 10);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int height in new[] { 44, 41, 42, 208, 39, -1, 35 })
                layout.RowStyles.Add(height < 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
            Controls.Add(layout);
            var title = Theme.Label("Central de Drivers", 18, Theme.Text);
            var guide = Theme.Button("Ajuda", 72);
            var heading = new TableLayoutPanel { ColumnCount = 3, RowCount = 1, Dock = DockStyle.Fill, Margin = Padding.Empty };
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            heading.Controls.Add(title, 0, 0);
            heading.Controls.Add(bluetooth, 1, 0);
            heading.Controls.Add(guide, 2, 0);
            layout.Controls.Add(heading, 0, 0);
            layout.Controls.Add(Line(scan, check, needed, history), 0, 1);
            notice.AutoSize = false; notice.Dock = DockStyle.Fill;
            layout.Controls.Add(notice, 0, 2);
            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.MultiSelect = grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = grid.AllowUserToResizeColumns = grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.ColumnHeadersHeight = 30; grid.RowTemplate.Height = 34;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.BorderStyle = BorderStyle.None;
            grid.EnableHeadersVisualStyles = false;
            grid.Margin = Padding.Empty;
            grid.AccessibleName = "Componentes de controle";
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Componente", Width = 130 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Instalada", Width = 98 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Compatível", Width = 110 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Situação", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            grid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "Ação", Width = 116, FlatStyle = FlatStyle.Flat });
            foreach (DataGridViewColumn col in grid.Columns) col.SortMode = DataGridViewColumnSortMode.NotSortable;
            layout.Controls.Add(grid, 0, 3);
            var explain = Theme.Button("Diagnóstico", 111);
            hints.SetToolTip(needed, "Oferece somente os componentes ausentes marcados com um ponto.");
            hints.SetToolTip(repair, "Disponível para pacotes que oferecem reparo pelo Windows Installer.");
            var assistant = Theme.Button("Perguntar à Runna", 151);
            assistant.Click += delegate
            {
                if (AskRunna != null) AskRunna(NeedsBus ? "faltabus" : NeedsHide ? "faltahide"
                    : VirtualControllers.IsModern(mode) ? "moderno" : "central");
            };
            layout.Controls.Add(Line(explain, repair, official, local, assistant), 0, 4);
            detail.Dock = DockStyle.Fill;
            detail.BackColor = Theme.Panel; detail.ForeColor = Theme.Text;
            detail.Multiline = true; detail.ReadOnly = true;
            detail.BorderStyle = BorderStyle.None;
            detail.ScrollBars = ScrollBars.Vertical;
            detail.AccessibleName = "Diagnóstico e histórico de drivers";
            detail.Text = "Selecione um componente para consultar sua função. Toda instalação exige confirmação.";
            layout.Controls.Add(detail, 0, 5);
            startup.Checked = prefs.Startup; notify.Checked = prefs.Notify; download.Checked = prefs.Download;
            bluetooth.Checked = prefs.Bluetooth;
            layout.Controls.Add(Line(startup, notify, download), 0, 6);
            foreach (var option in new[] { startup, notify, download, bluetooth })
                option.CheckedChanged += delegate
                {
                    prefs.Startup = startup.Checked; prefs.Notify = notify.Checked;
                    prefs.Download = download.Checked; prefs.Bluetooth = bluetooth.Checked;
                    Save();
                    Render();
                };
            guide.Click += delegate { this.manual("central"); };
            // SelectionChanged pode ocorrer antes de CurrentRow passar para a linha clicada.
            grid.CurrentCellChanged += delegate { ShowDetails(); };
            grid.CellClick += delegate(object sender, DataGridViewCellEventArgs e)
            {
                if (busy || e.RowIndex < 0 || e.ColumnIndex != 4 || inventory == null) return;
                grid.CurrentCell = grid.Rows[e.RowIndex].Cells[4];
                var row = inventory.Items[e.RowIndex];
                if (row.CanInstall) Install(new[] { row }, false);
                else RefreshInventory(false, false);
            };
            local.Click += delegate
            {
                var item = Selected;
                if (busy || item == null || !item.CanInstall) return;
                string file = item.Package.FileName(item.Available);
                using (var picker = new OpenFileDialog
                {
                    Title = "Selecionar instalador oficial · " + file,
                    Filter = "Instalador de " + item.Package.Title + "|*" + Path.GetExtension(file),
                    RestoreDirectory = true, CheckFileExists = true, Multiselect = false
                })
                {
                    if (picker.ShowDialog(this) == DialogResult.OK) Install(new[] { item }, false, picker.FileName);
                }
            };
            scan.Click += delegate { RefreshInventory(false, false); };
            check.Click += delegate { RefreshInventory(true, false); };
            needed.Click += delegate
            {
                if (inventory == null) return;
                var missing = inventory.Items.Where(i => i.Required && i.Missing).ToArray();
                if (missing.Length != 0) Install(missing, false);
                else if (inventory.Items.Any(i => i.Required && i.State != "Instalado"))
                    Message("Nenhum componente ausente. Confira as versões e o diagnóstico dos itens marcados.");
                else Message("Não falta nenhum componente para as opções selecionadas.");
            };
            repair.Click += delegate { if (Selected != null) Install(new[] { Selected }, true); };
            official.Click += delegate { if (Selected != null) OpenOfficial(Selected); };
            explain.Click += delegate { ShowDetails(); };
            history.Click += delegate
            {
                try { detail.Text = File.Exists(logFile) ? File.ReadAllText(logFile) : "Ainda não há operações registradas."; }
                catch (Exception ex) { Message(ex.Message); }
            };
            periodic.Tick += delegate { CheckPeriodically(); };
            ApplyTheme();
            SetBusy(false);
        }

        public void ApplyTheme()
        {
            grid.BackgroundColor = Theme.Background; grid.GridColor = Theme.Selection;
            grid.ColumnHeadersDefaultCellStyle.BackColor = grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Background;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.Muted;
            grid.DefaultCellStyle.BackColor = Theme.Panel;
            grid.DefaultCellStyle.ForeColor = grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            grid.DefaultCellStyle.SelectionBackColor = Theme.Selection;
        }

        public void Begin()
        {
            prefs.Seen = true;
            Save();
            periodic.Start();
            if (prefs.Startup) RefreshInventory(false, true);
        }

        public void Visit()
        {
            if (inventory == null && !busy) RefreshInventory(false, false);
            else ShowDetails();
        }

        public void Context(OutputMode output, bool duplicates)
        {
            if (mode == output && hide == duplicates) return;
            mode = output; hide = duplicates;
            Render();
        }

        private void Save()
        {
            try { prefs.Save(); }
            catch (Exception ex) { Message("Não foi possível salvar as opções. " + ex.Message); }
        }

        private void Message(string text) { notice.Text = text; }
        private void Log(string text)
        {
            Message(text);
            try
            {
                string current = File.Exists(logFile) && new FileInfo(logFile).Length < 65536 ? File.ReadAllText(logFile) : "";
                BackupStore.WriteFile(logFile, path => File.WriteAllText(path,
                    DateTime.Now.ToString("dd/MM/yyyy HH:mm") + "   " + text + Environment.NewLine + current));
            }
            catch (Exception) { Message(text + "  •  Histórico indisponível."); }
        }

        private DriverRecord Selected
        {
            get { return inventory == null || grid.CurrentRow == null ? null : inventory.Items[grid.CurrentRow.Index]; }
        }

        private void ShowDetails()
        {
            var item = Selected;
            repair.Enabled = !busy && item != null && item.RepairCode != null;
            official.Enabled = !busy && item != null;
            local.Enabled = !busy && item != null && item.CanInstall;
            if (item == null) return;
            string hint = item.Package == DriverPackage.Bus ? "Última versão oficial. Projeto encerrado." :
                item.Package == DriverPackage.Ds ? "Se o PS3 já funciona, mantenha o driver atual. Considere o DsHidMini apenas se o Windows não reconhecer um modelo compatível. Réplicas não têm suporte oficial." :
                item.Package == DriverPackage.Usb ? "Exige o driver na pasta padrão. Não faça downgrade se outro aplicativo usar uma versão diferente." :
                "Use Site oficial para conferir os requisitos.";
            detail.Text = item.Package.Title + "   ·   " + item.Package.Purpose + Environment.NewLine
                + (item.CanInstall ? "Usar arquivo…  ·  " + item.Package.FileName(item.Available) + Environment.NewLine : "")
                + (item.QueryError ?? hint) + Environment.NewLine + String.Join(Environment.NewLine, inventory.Diagnostics());
        }

        private void Render()
        {
            if (inventory == null) return;
            inventory.Recommend(mode, hide, prefs.Bluetooth);
            int index = 0;
            foreach (var item in inventory.Items)
            {
                if (index >= grid.Rows.Count) grid.Rows.Add();
                var cells = grid.Rows[index++].Cells;
                cells[0].Value = item.Package.Title;
                cells[1].Value = item.Installed == null ? "—" : item.Installed.ToString();
                cells[2].Value = item.Available.ToString();
                cells[3].Value = (item.Required ? "●  " : "") + item.State;
                cells[3].Style.SelectionForeColor = cells[3].Style.ForeColor =
                    item.State == "Instalado" ? Color.FromArgb(118,225,171) :
                    item.State == "Opcional" ? Theme.Muted :
                    item.State == "Ausente" || item.Incomplete ? Color.FromArgb(255,154,154) : Color.FromArgb(255,206,117);
                cells[4].Value = item.CanUpdate ? "Atualizar" : item.Missing ? "Instalar" : "Verificar";
            }
            UpdateRequiredAction();
            alert(prefs.Notify && inventory.Items.Any(i => i.CanUpdate));
            ShowDetails();
        }

        private void UpdateRequiredAction()
        {
            bool missing = inventory != null && inventory.Items.Any(i => i.Required && i.Missing);
            needed.Enabled = !busy && inventory != null;
            needed.BackColor = missing ? Theme.Accent : Theme.Selection;
            needed.ForeColor = missing ? Theme.Background : Theme.Text;
        }

        private void SetBusy(bool value)
        {
            busy = value;
            scan.Enabled = check.Enabled = !value;
            grid.Enabled = !value;
            UpdateRequiredAction();
            download.Enabled = bluetooth.Enabled = !value;
            ShowDetails();
        }

        private void OpenOfficial(DriverRecord row)
        {
            string page = row.Package.Releases + "/tag/" + row.Package.Tag(row.Available);
            try { using (Process.Start(new ProcessStartInfo(page) { UseShellExecute = true })) { } }
            catch (Exception ex) { Message(ex.Message); }
        }

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int state);
        private static int NotificationState()
        {
            int state;
            return SHQueryUserNotificationState(out state) == 0 ? state : 0;
        }

        // QUNS_BUSY não identifica um jogo. Também ocorre com janelas em tela cheia.
        internal static string BlockMessage(string activity, int state, bool background)
        {
            if (activity != null) return activity;
            if (state == 3) return "O Windows detectou um aplicativo Direct3D em tela cheia. Feche o jogo antes de instalar.";
            if (state == 4) return "Desative o modo de apresentação do Windows antes de instalar.";
            if (background && state == 2) return "O Windows está ocupado.";
            return null;
        }

        private bool Blocked()
        {
            return BlockMessage(blockReason(), NotificationState(), true) != null;
        }

        private void ReportProblem(string text)
        {
            Log(text);
            MessageBox.Show(this, text, "Central de Drivers", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        internal static string InstallerProblem(Exception ex)
        {
            if (ex is System.ComponentModel.Win32Exception && ((System.ComponentModel.Win32Exception)ex).NativeErrorCode == 1223)
                return "A autorização de administrador foi cancelada no Windows.";
            if (ex is System.Net.WebException)
                return "Falha no download. Confira a conexão ou selecione o instalador oficial em Usar arquivo… " + ex.Message;
            if (ex is UnauthorizedAccessException)
                return "O Windows negou o acesso ao arquivo. Confira as permissões da pasta de instalação.";
            return ex.GetBaseException().Message;
        }

        private void CheckPeriodically()
        {
            if (Visible || busy || !prefs.Notify && !prefs.Download || DateTime.UtcNow < retry || Blocked()) return;
            long age = DateTime.UtcNow.Ticks - prefs.CheckedUtc;
            if (age < 0 || age > TimeSpan.FromDays(1).Ticks) RefreshInventory(true, true);
        }

        private async void RefreshInventory(bool online, bool background)
        {
            if (busy) return;
            SetBusy(true);
            Message(online ? "Consultando os lançamentos oficiais…" : "Consultando os componentes no Windows…");
            try
            {
                var result = await Task.Run(() => DriverInventory.Scan());
                if (IsDisposed) return;
                inventory = result;
                prefs.RestoreVersions(inventory);
                Render();
                if (online)
                {
                    foreach (var item in result.Items)
                    {
                        if (IsDisposed) return;
                        if (background && Blocked())
                        {
                            Message("Consulta adiada enquanto a emulação ou uma partida estiver ativa.");
                            return;
                        }
                        try { item.Available = await Task.Run(() => DriverFiles.Latest(item.Package)); }
                        catch (Exception ex) { item.QueryError = "Consulta indisponível. Última referência conhecida. " + ex.Message; }
                        if (IsDisposed) return;
                        if (item.CanUpdate && prefs.Download && !Blocked() && item.QueryError == null)
                        {
                            try
                            {
                                var token = lifetime.Token;
                                await Task.Run(() => DriverFiles.Fetch(item, token));
                                if (IsDisposed) return;
                                item.Cached = true;
                                Log(item.Package.Title + " " + item.Available + " baixado e verificado. Aguarda autorização.");
                            }
                            catch (Exception ex) { if (!IsDisposed) Log("Falha no download de " + item.Package.Title + ". " + ex.Message); }
                        }
                    }
                    if (IsDisposed) return;
                    bool failed = result.Items.Any(i => i.QueryError != null);
                    prefs.RememberVersions(result);
                    if (failed) retry = DateTime.UtcNow.AddHours(2);
                    else prefs.CheckedUtc = DateTime.UtcNow.Ticks;
                    Save();
                    int updates = result.Items.Count(i => i.CanUpdate);
                    Message((failed ? "Consulta parcial. Confira o diagnóstico. " : "Consulta concluída. ")
                        + (updates == 0 ? "Sem atualizações confirmadas." : "Atualizações disponíveis: " + updates + ". Selecione Atualizar para autorizar."));
                }
                else Message("●  Necessário para as opções atuais. A instalação só começa após sua confirmação.");
                Render();
            }
            catch (Exception ex) { if (!IsDisposed) { retry = DateTime.UtcNow.AddHours(2); Message(ex.Message); } }
            finally { if (!IsDisposed) SetBusy(false); }
            if (!IsDisposed && background && !online) CheckPeriodically();
        }

        private async void Install(DriverRecord[] items, bool fixing, string selectedFile = null)
        {
            if (busy || items.Length == 0 || items.Any(i => fixing ? i.RepairCode == null : !i.CanInstall)) return;
            foreach (var item in items)
            {
                int state = NotificationState();
                string reason = BlockMessage(blockReason(), state, false);
                if (reason != null) { ReportProblem(items.Length == 1 ? item.Package.Title + " · " + reason : reason); break; }
                string file = fixing ? null : selectedFile ?? DriverFiles.PortableInstaller(appFolder, item);
                string name = item.Package.Title + " " + (fixing ? item.Installed : item.Available);
                string action = fixing ? "Reparar" : item.CanUpdate ? "Atualizar" : "Instalar";
                string caution = item.Package == DriverPackage.Usb
                    ? "Esse driver cria um controlador USB virtual. Mantenha o componente cliente e a pasta padrão." + Environment.NewLine
                    : item.Package == DriverPackage.Ds || item.Package == DriverPackage.Bt
                    ? "Pode mudar a forma como o Windows reconhece o PS3. Se já funciona, mantenha a instalação atual." + Environment.NewLine : "";
                if (state == 2) caution += "O Windows está ocupado. Confirme somente depois de fechar os jogos." + Environment.NewLine;
                string question = action + " " + name + "?" + Environment.NewLine + item.Package.Purpose +
                    Environment.NewLine + item.Package.Publisher + Environment.NewLine + Environment.NewLine +
                    caution + (fixing ? "O Windows usará o pacote registrado." :
                        file == null ? "A Central usará o pacote oficial e verificará a assinatura."
                        : "A Central verificará a assinatura deste arquivo antes de instalar:" + Environment.NewLine + file + Environment.NewLine) +
                    " Feche seus jogos. O Windows pedirá permissão de administrador e poderá solicitar reinicialização.";
                Installing = true;
                SetBusy(true);
                try
                {
                    if (InstallingChanged != null) InstallingChanged();
                    if (MessageBox.Show(this, question, "Central de Drivers", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes) { Log(name + " cancelado."); break; }
                    var token = lifetime.Token;
                    if (!fixing)
                    {
                        Log((file == null ? "Baixando e verificando " : "Validando arquivo local de ") + name + "…");
                        await Task.Run(() => file == null ? DriverFiles.Fetch(item, token)
                            : DriverFiles.StageLocal(item, file, DriverFiles.Cache, token));
                    }
                    var current = await Task.Run(() => DriverInventory.Scan()[item.Package]);
                    reason = BlockMessage(blockReason(), NotificationState(), false);
                    if (reason != null) throw new InvalidOperationException(reason);
                    if (current.Registered != item.Registered || current.Installed != item.Installed
                        || current.Incomplete != item.Incomplete || fixing && current.RepairCode != item.RepairCode)
                        throw new InvalidOperationException("O estado mudou. Verifique os drivers e tente de novo.");
                    Log("Aguardando o instalador de " + name + "…");
                    int code = await Task.Run(() => DriverFiles.RunInstaller(item, fixing));
                    inventory = await Task.Run(() => DriverInventory.Scan());
                    prefs.RestoreVersions(inventory);
                    var updated = inventory[item.Package];
                    Render();
                    if (code == 3010 || code == 1641) { ReportProblem(name + " solicita reinicialização do Windows. Depois, clique em Verificar drivers."); break; }
                    if (code != 0) { ReportProblem(name + " não concluído. Código " + code + ". Consulte Histórico."); break; }
                    if (updated.Incomplete || !updated.Registered || updated.Installed == null ||
                        !fixing && updated.Installed < item.Available)
                    { ReportProblem(name + " não confirmado. Verifique a instalação e se há reinicialização pendente."); break; }
                    Log(action + " · " + name + " concluído e conferido no Windows.");
                }
                catch (Exception ex) { if (!IsDisposed) ReportProblem(name + " interrompido. " + InstallerProblem(ex)); break; }
                finally
                {
                    Installing = false;
                    if (!IsDisposed)
                    {
                        if (InstallingChanged != null) InstallingChanged();
                        SetBusy(false);
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                periodic.Dispose();
                hints.Dispose();
                lifetime.Cancel();
            }
            base.Dispose(disposing);
        }
    }
}
