using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml;
using Mutex = System.Threading.Mutex;

namespace PlayParaXbox
{
    internal static class Program
    {
        public const string AppName = "X3PLAYERBOX";

        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool first;
            using (var instance = new Mutex(true, "PlayParaXbox.Portatil", out first))
            {
                if (!first)
                {
                    MessageBox.Show("O X3PLAYERBOX já está aberto.", AppName);
                    return;
                }
                try
                {
                    string folder = AppDomain.CurrentDomain.BaseDirectory;
                    var preference = new OutputPreference(Path.Combine(folder, "saida-preferida.txt"));
                    var backups = new BackupStore(folder);
                    backups.Recover();
                    BackupProfile restore = null;
                    do
                    {
                        if (restore != null)
                            RestoreBackup(backups, restore);
                        Theme.Current = InterfaceStyle.Load(folder);
                        using (var loading = new LaunchProgress(Theme.Current, restore == null))
                        {
                            var profiles = new ProfileStore(Path.Combine(folder, "perfis-controles.xml"));
                            loading.Devices();
                            using (var visibility = new HidHideSession(Application.ExecutablePath))
                            using (var input = new SdlInput(profiles))
                            using (var output = new VirtualControllers())
                            {
                                loading.Window();
                                using (var window = new MainWindow(input, output, profiles, preference, visibility))
                                {
                                    loading.Ready();
                                    window.Shown += delegate { loading.Dispose(); };
                                    Application.Run(window);
                                    restore = window.BackupToRestore;
                                }
                            }
                        }
                    } while (restore != null);
                }
                catch (DllNotFoundException ex)
                {
                    MessageBox.Show("Extraia todo o ZIP e execute o programa na pasta extraída. " + ex.Message,
                        AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.GetBaseException().Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
        private static void RestoreBackup(BackupStore backups, BackupProfile profile)
        {
            try { backups.Restore(profile); }
            catch (Exception ex)
            {
                if (backups.RecoveryPending || !(ex is IOException || ex is InvalidDataException
                    || ex is UnauthorizedAccessException || ex is ArgumentException || ex is XmlException))
                    throw;
                MessageBox.Show("Não foi possível restaurar o backup. " + ex.Message, AppName,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    internal static class Theme
    {
        public static InterfaceStyle Current = InterfaceStyle.Default;
        public static Color Background { get { return Current.Background; } }
        public static Color Panel { get { return Current.Panel; } }
        public static Color Text { get { return Current.Text; } }
        public static Color Muted { get { return Current.Muted; } }
        public static Color Accent { get { return Current.Accent; } }
        public static Color Selection { get { return Current.Selection; } }
        public static Color Border { get { return Current.Border; } }

        public static Label Label(string value, float size, Color color)
        {
            return new Label { Text = value, ForeColor = color, AutoSize = true, Font = new Font("Segoe UI", size) };
        }

        public static Button Button(string value, int width, bool accent = false)
        {
            var button = new Button
            {
                Text = value, Width = width, Height = 33, FlatStyle = FlatStyle.Flat,
                BackColor = accent ? Accent : Panel, ForeColor = accent ? Background : Text,
                Cursor = Cursors.Hand, Margin = new Padding(0, 0, 8, 0)
            };
            button.FlatAppearance.BorderSize = accent ? 0 : 1;
            button.FlatAppearance.BorderColor = Border;
            return button;
        }

        public static RadioButton ModeButton(string value, int width)
        {
            var button = new RadioButton
            {
                Text = value, Width = width, Height = 32, Appearance = Appearance.Button,
                TextAlign = ContentAlignment.MiddleCenter, FlatStyle = FlatStyle.Flat,
                BackColor = Panel, ForeColor = Text, Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 6, 0)
            };
            button.FlatAppearance.BorderColor = Border;
            button.FlatAppearance.CheckedBackColor = Accent;
            button.FlatAppearance.MouseOverBackColor = Selection;
            return button;
        }
    }

    internal sealed partial class MainWindow : Form
    {
        private readonly Timer poll = new Timer { Interval = 8 };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly SdlInput input;
        private readonly VirtualControllers output;
        private readonly ProfileStore profiles;
        private readonly OutputPreference preference;
        private readonly HidHideSession visibility;
        public BackupProfile BackupToRestore { get; private set; }
        private readonly Panel workspace = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
        private readonly TableLayoutPanel controlsPage = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
        private readonly Button backupButton;
        private readonly Button controlsTab = Theme.Button("Controles", 105, true);
        private readonly Button gamesTab = Theme.Button("Jogos", 90);
        private readonly Button driversTab = Theme.Button("Drivers", 82);
        private readonly Button phoneTab = Theme.Button("Celular", 80);
        private readonly PhonePanel phonePage;
        private bool showingPhone;
        private readonly DriverCenter driversPage;
        private bool showingDrivers;
        private Button SelectedTab { get { return showingPhone ? phoneTab : showingDrivers ? driversTab : showingGames ? gamesTab : controlsTab; } }
        private ManualWindow helpWindow;
        private RunnaOverlay runnaOverlay;
        private GamesPanel gamesPage;
        private bool showingGames;
        private readonly ControllerGrid list = new ControllerGrid();
        private readonly Button toggle = Theme.Button("Ativar emulação", 158, true);
        private readonly Button configure = Theme.Button("Configurar botões", 145);
        private readonly Button calibrate = Theme.Button("Calibrar", 98);
        private readonly Button quickTest = Theme.Button("Testar controle", 118);
        private readonly CheckBox use = new CheckBox { Text = "Converter este controle", AutoSize = true };
        private readonly CheckBox activateOnOpen = new CheckBox { Text = "Ativar ao abrir", AutoSize = true };
        private readonly CheckBox hideDuplicates = new CheckBox { Text = "Evitar controles duplicados", AutoSize = true };
        private readonly Button steamVisibility = Theme.Button("Mostrar na Steam", 164);
        private readonly SteamControllerFilter steamFilter = SteamControllerFilter.Find();
        private HashSet<string> steamHiddenIds;
        private readonly Dictionary<OutputMode, RadioButton> modeButtons = new Dictionary<OutputMode, RadioButton>
        {
            { OutputMode.Xbox360, Theme.ModeButton("Xbox 360", 89) },
            { OutputMode.XboxOne, Theme.ModeButton("One / Series ▾", 125) },
            { OutputMode.ParsecXbox360, Theme.ModeButton("Parsec · Xbox 360", 150) },
            { OutputMode.SteamXbox360, Theme.ModeButton("Steam Remote · Xbox 360", 181) },
            { OutputMode.DualShock4Ten, Theme.ModeButton("DualShock 4 · até 10", 153) },
            { OutputMode.Direct, Theme.ModeButton("Entrada direta", 119) }
        };
        private readonly Button modeHelp = Theme.Button("Ajuda da saída", 124);
        private readonly Label status = Theme.Label("", 11, Theme.Text);
        private readonly Label note = Theme.Label("", 9, Theme.Muted);
        private readonly Label preview = Theme.Label("", 10, Theme.Muted);
        private readonly Label slots = Theme.Label("", 10, Theme.Muted);
        private long scanAt;
        private long previewAt;
        private long steamCheckAt;
        private OutputMode selectedMode;
        private string preferenceError;
        private bool updating;
        private bool mappingOpen;
        private bool wasMinimized;
        private InputDevice calibrating;
        private CalibrationSamples calibrationSamples;
        private bool waitingForCalibrationInput;
        private long calibrationDeadline;
        private long calibrationSampleAt;
        private string calibrationStatusKey;
        private string calibrationStatus;
        private static readonly string[] ButtonNames =
        {
            "↑", "↓", "←", "→", "Start", "Back", "L3", "R3",
            "LB", "RB", "PS", "", "A", "B", "X", "Y"
        };
        private static readonly string[] PlayStationButtonNames =
        {
            "↑", "↓", "←", "→", "Options", "Share", "L3", "R3",
            "L1", "R1", "PS", "", "✕", "○", "□", "△"
        };

        public MainWindow(SdlInput input, VirtualControllers output, ProfileStore profiles, OutputPreference preference,
            HidHideSession visibility)
        {
            this.input = input;
            this.output = output;
            this.profiles = profiles;
            this.preference = preference;
            this.visibility = visibility;
            experience = PlayData.Load(AppDomain.CurrentDomain.BaseDirectory);
            bool startEnabled;
            bool hideEnabled;
            selectedMode = preference.Load(out startEnabled, out hideEnabled);
            activateOnOpen.Checked = startEnabled;
            activateOnOpen.Enabled = !DirectMode;
            hideDuplicates.Checked = hideEnabled;
            hideDuplicates.Enabled = !DirectMode;
            Text = Program.AppName + " " + typeof(MainWindow).Assembly.GetName().Version.ToString(3);
            var applicationIcon = System.Drawing.Icon.ExtractAssociatedIcon(typeof(MainWindow).Assembly.Location);
            Icon = applicationIcon;
            Disposed += delegate { if (applicationIcon != null) applicationIcon.Dispose(); };
            ClientSize = new Size(1050, 667);
            MinimumSize = new Size(795, 595);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10);
            BackColor = Theme.Background;
            ForeColor = Theme.Text;

            shell.Dock = DockStyle.Fill;
            shell.ColumnCount = 1;
            shell.Padding = new Padding(20, 14, 20, 14);
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 67));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(shell);

            header.Dock = DockStyle.Fill;
            header.Margin = new Padding(0, 0, 0, 13);
            header.Padding = new Padding(12, 0, 12, 0);
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 203));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var brand = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0), AccessibleName = Program.AppName };
            brand.Paint += DrawBrand;
            header.Controls.Add(brand, 0, 0);
            var navigation = new FlowLayoutPanel
            {
                AutoSize = true, Anchor = AnchorStyles.Left, WrapContents = false, Margin = new Padding(0)
            };
            navigation.Controls.AddRange(new[] { controlsTab, gamesTab, phoneTab, driversTab });
            header.Controls.Add(navigation, 1, 0);
            var helpActions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = new Padding(0) };
            var backup = backupButton = Theme.Button("Backup", 86);
            var manual = Theme.Button("Manual", 82);
            var assistant = Theme.Button("Runna", 91);
            assistant.AccessibleName = "Abrir assistente Runna";
            assistant.Margin = new Padding(0);
            helpActions.Controls.AddRange(new[] { personalize, backup, manual, assistant });
            header.Controls.Add(helpActions, 2, 0);
            shell.Controls.Add(header, 0, 0);
            shell.Controls.Add(workspace, 0, 1);
            workspace.Controls.Add(controlsPage);
            phonePage = new PhonePanel(ShowManual, active =>
            {
                phoneTab.Text = active ? "Celular •" : "Celular";
                toggle.AccessibleDescription = active ? "Controla os dispositivos físicos. Desligue o Wi-Fi na aba Celular." : "";
            }) { Visible = false };
            workspace.Controls.Add(phonePage);
            driversPage = new DriverCenter(AppDomain.CurrentDomain.BaseDirectory,
                DriverBlockReason,
                alert => driversTab.Text = alert ? "Drivers •" : "Drivers", ShowManual) { Visible = false };
            driversPage.InstallingChanged += delegate { header.Enabled = !driversPage.Installing; };
            driversPage.AskRunna += delegate(string topic) { EnsureRunna(); runnaOverlay.Explain(topic); };
            workspace.Controls.Add(driversPage);
            var layout = controlsPage;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int height in new[] { 44, 77, 53, -1, 134, 24 })
                layout.RowStyles.Add(height < 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 5, 0, 0) };
            actions.Controls.Add(toggle);
            var test = Theme.Button("Testar no Windows", 150);
            var drivers = Theme.Button("Drivers e ajuda", 132);
            actions.Controls.Add(test);
            actions.Controls.Add(drivers);
            actions.Controls.Add(modeHelp);
            quickTest.Margin = new Padding(0);
            actions.Controls.Add(quickTest);
            layout.Controls.Add(actions, 0, 0);

            var modes = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true };
            var modeLabel = Theme.Label("Saída", 10, Theme.Text);
            modeLabel.Margin = new Padding(0, 6, 9, 0);
            slots.Margin = new Padding(8, 6, 0, 0);
            modes.Controls.Add(modeLabel);
            modes.Controls.Add(modeButtons[OutputMode.Xbox360]);
            var modern = modeButtons[OutputMode.XboxOne];
            modern.AutoCheck = false;
            modern.AccessibleName = "Escolher Xbox One ou Xbox Series X|S";
            var choices = new ContextMenuStrip();
            choices.Items.Add("Xbox One", null, delegate { SelectMode(OutputMode.XboxOne); });
            choices.Items.Add("Xbox Series X|S", null, delegate { SelectMode(OutputMode.XboxSeries); });
            modern.Click += delegate { choices.Show(modern, 0, modern.Height); };
            modern.Disposed += delegate { choices.Dispose(); };
            modes.Controls.Add(modern);
            modes.Controls.Add(modeButtons[OutputMode.ParsecXbox360]);
            modes.Controls.Add(modeButtons[OutputMode.SteamXbox360]);
            modes.Controls.Add(slots);
            modes.SetFlowBreak(slots, true);
            var alternativeLabel = Theme.Label("Outros", 10, Theme.Text);
            alternativeLabel.Margin = new Padding(0, 10, 9, 0);
            modeButtons[OutputMode.DualShock4Ten].Margin = new Padding(0, 4, 6, 0);
            modeButtons[OutputMode.Direct].Margin = new Padding(0, 4, 6, 0);
            modes.Controls.Add(alternativeLabel);
            modes.Controls.Add(modeButtons[OutputMode.DualShock4Ten]);
            modes.Controls.Add(modeButtons[OutputMode.Direct]);
            activateOnOpen.Margin = new Padding(8, 10, 0, 0);
            modes.Controls.Add(activateOnOpen);
            hideDuplicates.Margin = new Padding(12, 10, 0, 0);
            modes.Controls.Add(hideDuplicates);
            modeButtons[ModernMode ? OutputMode.XboxOne : selectedMode].Checked = true;
            UpdateModeColors();
            layout.Controls.Add(modes, 0, 1);

            var messages = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 0, 0, 6) };
            messages.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            messages.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            status.Margin = note.Margin = new Padding(0);
            note.AutoSize = false;
            note.Dock = DockStyle.Fill;
            messages.Controls.Add(status, 0, 0);
            messages.Controls.Add(note, 0, 1);
            layout.Controls.Add(messages, 0, 2);

            list.Dock = DockStyle.Fill;
            list.Margin = new Padding(0);
            list.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            list.MultiSelect = false;
            list.ReadOnly = true;
            list.AllowUserToAddRows = false;
            list.AllowUserToDeleteRows = false;
            list.AllowUserToResizeRows = false;
            list.RowHeadersVisible = false;
            list.EnableHeadersVisualStyles = false;
            list.BorderStyle = BorderStyle.FixedSingle;
            list.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            list.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            list.BackgroundColor = Theme.Panel;
            list.GridColor = Theme.Selection;
            list.ColumnHeadersHeight = 30;
            list.ColumnHeadersDefaultCellStyle.BackColor = Theme.Background;
            list.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            list.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Background;
            list.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.Muted;
            list.DefaultCellStyle.BackColor = Theme.Panel;
            list.DefaultCellStyle.ForeColor = Theme.Text;
            list.DefaultCellStyle.SelectionBackColor = Theme.Selection;
            list.DefaultCellStyle.SelectionForeColor = Theme.Text;
            list.RowTemplate.Height = 33;
            list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Controle de origem", Width = 268, SortMode = DataGridViewColumnSortMode.NotSortable });
            list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Mapeamento", Width = 115, SortMode = DataGridViewColumnSortMode.NotSortable });
            list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Estado", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, SortMode = DataGridViewColumnSortMode.NotSortable });
            list.Columns.Add(new DataGridViewButtonColumn
            {
                Name = "Mapear", HeaderText = "Configurar", Width = 93, FlatStyle = FlatStyle.Flat,
                UseColumnTextForButtonValue = false, Visible = !DirectMode
            });
            gridFrame.Controls.Add(list);
            layout.Controls.Add(gridFrame, 0, 3);

            var controls = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, Padding = new Padding(0, 10, 0, 0)
            };
            var selection = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
            use.Margin = new Padding(10, 5, 0, 0);
            selection.Controls.Add(configure);
            selection.Controls.Add(calibrate);
            selection.Controls.Add(playerOptions);
            selection.Controls.Add(use);
            steamVisibility.Margin = new Padding(12, 0, 0, 0);
            selection.Controls.Add(steamVisibility);
            controls.Controls.Add(selection);
            controls.Controls.Add(preview);
            layout.Controls.Add(controls, 0, 4);
            var help = Theme.Label("PS3 via USB ou Bluetooth compatível  •  PS2 via adaptador USB", 9, Theme.Muted);
            help.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            layout.Controls.Add(help, 0, 5);

            SetupAppearance(new[] { controlsTab, gamesTab, phoneTab, driversTab, personalize, backup, manual, assistant },
                new[] { toggle, test, drivers, modeHelp, quickTest }, modeLabel, alternativeLabel);
            personalize.Text = "Opções ▾";
            personalize.Click += delegate { ShowOptions(); };
            playerOptions.Click += delegate { EditPlayer(); };
            manual.Click += delegate { ShowManual("inicio"); };
            backup.Click += delegate
            {
                using (var dialog = new BackupWindow(new BackupStore(AppDomain.CurrentDomain.BaseDirectory)))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                    {
                        CueRunna(dialog.LastInteraction);
                        return;
                    }
                    BackupToRestore = dialog.ToRestore;
                }
                Close();
            };
            assistant.Click += delegate { ShowRunna(); };
            ClientSizeChanged += delegate { if (runnaOverlay != null) runnaOverlay.Reposition(); };
            controlsTab.Click += delegate { ShowGamesPage(false); };
            gamesTab.Click += delegate { ShowGamesPage(true); };
            phoneTab.Click += delegate
            {
                showingGames = showingDrivers = false;
                showingPhone = true;
                controlsPage.Visible = driversPage.Visible = false;
                if (gamesPage != null) gamesPage.Visible = false;
                phonePage.Visible = true;
                phonePage.Visit();
                StyleNavigation();
            };
            driversTab.Click += delegate { ShowDrivers(); };

            foreach (var pair in modeButtons)
            {
                var setting = pair.Key;
                if (setting == OutputMode.XboxOne) continue;
                var button = pair.Value;
                button.CheckedChanged += delegate { if (button.Checked) SelectMode(setting); };
            }
            toggle.Click += delegate
            {
                if (DirectMode)
                    return;
                bool wasActive = output.Active;
                if (output.Active)
                    output.Stop();
                else
                    output.Start(selectedMode);
                scanAt = 0;
                Tick();
                if (output.Active != wasActive) CueRunna(output.Active ? "ligou" : "desligou");
            };
            test.Click += delegate { Open("control.exe", "joy.cpl"); };
            quickTest.Click += delegate { TestSelectedControl(); };
            modeHelp.Click += delegate { OpenModeHelp(); };
            drivers.Click += delegate { ShowDrivers(); };
            list.SelectionChanged += delegate { UpdateSelection(); };
            list.CellContentClick += delegate(object sender, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == list.Columns["Mapear"].Index)
                    Configure(list.Rows[e.RowIndex]);
            };
            configure.Click += delegate { if (list.SelectedRows.Count > 0) Configure(list.SelectedRows[0]); };
            calibrate.Click += delegate { BeginCalibration(); };
            steamVisibility.Click += delegate { ApplySteamVisibility(); };
            activateOnOpen.CheckedChanged += delegate { SavePreference(); };
            hideDuplicates.CheckedChanged += delegate
            {
                SavePreference();
                scanAt = 0;
                Tick();
            };
            use.CheckedChanged += delegate
            {
                var selected = SelectedDevice;
                if (updating || selected == null)
                    return;
                selected.Allowed = use.Checked;
                scanAt = 0;
                Tick();
            };
            poll.Tick += delegate { Tick(); };
            Shown += delegate
            {
                if (activateOnOpen.Checked && !DirectMode)
                    output.Start(selectedMode);
                Tick();
                poll.Start();
                bool first = driversPage.FirstVisit;
                driversPage.Begin();
                if (first && !output.Active && !experience.BootConsole)
                    BeginInvoke(new Action(delegate { OpenCenter(CenterAction.Start); }));
                BeginRunnaCues();
                StartExperience();
            };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (driversPage.Installing && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            };
            FormClosed += delegate { StopExperience(); poll.Stop(); poll.Dispose(); phonePage.StopServer(); };
            UpdateSelection();
        }

        private bool DualShockMode { get { return selectedMode == OutputMode.DualShock4Ten; } }
        private bool DirectMode { get { return selectedMode == OutputMode.Direct; } }
        private bool ModernMode { get { return VirtualControllers.IsModern(selectedMode); } }
        private string ModeName { get { return selectedMode == OutputMode.XboxSeries ? "Xbox Series X|S"
            : selectedMode == OutputMode.XboxOne ? "Xbox One" : modeButtons[selectedMode].Text; } }

        private void ShowDrivers()
        {
            showingPhone = phonePage.Visible = false;
            showingGames = false;
            showingDrivers = true;
            controlsPage.Visible = false;
            if (gamesPage != null) gamesPage.Visible = false;
            driversPage.Visible = true;
            StyleNavigation();
            UpdateDriverContext();
            driversPage.Visit();
        }

        private void UpdateDriverContext()
        {
            driversPage.Context(selectedMode, hideDuplicates.Checked);
        }

        private void ShowGamesPage(bool showGames)
        {
            if (!showingPhone && !showingDrivers && showingGames == showGames)
                return;
            showingPhone = phonePage.Visible = false;
            showingDrivers = false;
            driversPage.Visible = false;
            showingGames = showGames;
            StyleNavigation();
            if (showGames && gamesPage == null)
            {
                gamesPage = new GamesPanel();
                gamesPage.LibraryAction += CueRunna;
                gamesPage.Connect(experience, GameStarted, BrowseArt);
                workspace.Controls.Add(gamesPage);
            }
            controlsPage.Visible = !showGames;
            if (gamesPage != null) gamesPage.Visible = showGames;
            if (showGames)
                gamesPage.LoadLibrary();
            else
            {
                UpdateRows();
                UpdatePreview();
            }
        }

        private void ShowManual(string section)
        {
            if (helpWindow == null || helpWindow.IsDisposed)
                helpWindow = new ManualWindow(DescribeStatus);
            helpWindow.ShowPage(section);
            if (!helpWindow.Visible)
                helpWindow.Show(this);
            helpWindow.Activate();
        }

        private void EnsureRunna()
        {
            if (runnaOverlay == null)
            {
                runnaOverlay = new RunnaOverlay(DescribeStatus, ShowManual, runnaPreferences) { Visible = false };
                Controls.Add(runnaOverlay);
                runnaOverlay.Location = new Point(ClientSize.Width - runnaOverlay.Width - 18,
                    ClientSize.Height - runnaOverlay.Height - 16);
            }
        }

        private void ShowRunna()
        {
            EnsureRunna();
            if (runnaOverlay.Automatic)
                runnaOverlay.ShowQuestions();
            else if (runnaOverlay.Visible)
                runnaOverlay.HideOverlay();
            else
                runnaOverlay.OpenOverlay();
        }

        private string DescribeStatus()
        {
            string summary = "Saída selecionada: " + ModeName + ".\r\n\r\n";
            if (DirectMode)
                return summary + "O programa está usando a entrada direta do Windows.";
            summary += output.Active
                ? String.Format("Emulação ativa. Saídas virtuais prontas: {0}. Em reconexão: {1}.",
                    output.ReadyCount, output.Reconnecting)
                : "Emulação desativada. Use Ativar emulação na aba Controles.";
            if (!DualShockMode)
                summary += String.Format(" Vagas XInput ocupadas no Windows: {0} de {1}.", output.Occupied, XInput.PlayerLimit);
            if (visibility.HiddenCount > 0)
                summary += String.Format(" Controles físicos ocultos pelo HidHide: {0}.", visibility.HiddenCount);
            string error = output.Error ?? visibility.Error;
            return error == null ? summary : summary + "\r\n\r\n" + error;
        }

        private void SelectMode(OutputMode mode)
        {
            if (mode == selectedMode)
                return;
            if (VirtualControllers.IsModern(mode) && output.Active)
            {
                string reason = GipServer.PrerequisiteError();
                if (reason != null)
                {
                    MessageBox.Show(this, reason + "\r\nSua saída atual foi mantida. Desative a emulação antes de instalar.",
                        "Xbox One / Series", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            }
            selectedMode = mode;
            foreach (var pair in modeButtons)
                pair.Value.Checked = pair.Key == (ModernMode ? OutputMode.XboxOne : mode);
            activateOnOpen.Enabled = !DirectMode;
            hideDuplicates.Enabled = !DirectMode;
            UpdateModeColors();
            if (DirectMode)
            {
                if (calibrating != null)
                    FinishCalibration("Calibração interrompida ao mudar para Entrada direta.");
                output.Stop();
            }
            else
                output.ChangeMode(mode, clock.ElapsedMilliseconds);

            SavePreference();
            scanAt = 0;
            previewAt = 0;
            UpdateRows();
        }

        private void SavePreference()
        {
            preferenceError = null;
            try { preference.Save(selectedMode, activateOnOpen.Checked, hideDuplicates.Checked); }
            catch (IOException) { preferenceError = "A pasta bloqueou o salvamento das preferências."; }
            catch (UnauthorizedAccessException) { preferenceError = "A pasta bloqueou o salvamento das preferências."; }
        }

        private void UpdateModeColors()
        {
            modeButtons[OutputMode.XboxOne].Text = ModernMode ? ModeName + " ▾" : "One / Series ▾";
            foreach (RadioButton button in modeButtons.Values)
            {
                button.ForeColor = button.Checked ? Theme.Current.ModeText : Theme.Text;
                button.FlatAppearance.MouseOverBackColor = button.Checked ? Theme.Current.Mode : Theme.Selection;
                button.FlatAppearance.MouseDownBackColor = button.FlatAppearance.MouseOverBackColor;
            }
        }

        private string DriverBlockReason()
        {
            if (gamesPage != null && gamesPage.IsPlaying) return "Feche o jogo iniciado pela Biblioteca.";
            if (mappingOpen || calibrating != null) return "Conclua o mapeamento ou a calibração em Controles.";
            if (phonePage.Active) return "Abra Celular e clique em Desligar Wi-Fi.";
            if (output.Active) return "Abra Controles e clique em Desativar emulação, mesmo que haja zero saídas virtuais.";
            return null;
        }

        private readonly WindowsSlots windowsSlots = new WindowsSlots();

        private ControllerEntry SelectedEntry
        {
            get { return list.SelectedRows.Count == 0 ? null : list.SelectedRows[0].Tag as ControllerEntry; }
        }

        private InputDevice SelectedDevice
        {
            get { var entry = SelectedEntry; return entry == null ? null : entry.Device; }
        }

        private void Tick()
        {
            long now = clock.ElapsedMilliseconds;
            bool minimized = WindowState == FormWindowState.Minimized;
            bool restored = wasMinimized && !minimized;
            // A biblioteca e os diálogos cuidam da própria prévia. A leitura e a saída mantêm o ritmo.
            bool renderControls = !minimized && Enabled && SelectedTab == controlsTab
                && (console == null || !console.Visible);
            bool refreshRows = restored && renderControls;
            wasMinimized = minimized;
            input.Pump();
            if (now >= scanAt)
            {
                scanAt = now + 250;
                input.Scan();
                foreach (var pad in input.Devices)
                    if (pad.Tuning == null) pad.Tuning = experience.Pad(pad.TuningKey) ?? new PadOptions { Key = pad.TuningKey };
                output.Refresh(input.Devices, now, !DirectMode && !mappingOpen);
                windowsSlots.Update(output.ConnectedMask, output.ManagedMask, output.WaitingForXboxSlot);
                UpdatePhysicalVisibility();
                UpdateDriverContext();
                refreshRows = renderControls;
            }
            PollCalibration(now);
            output.Send(now);
            PollExperience(now);
            if (refreshRows)
            {
                if (now >= steamCheckAt)
                {
                    steamCheckAt = now + 1500;
                    ReadSteamVisibility();
                }
                UpdateRows();
            }
            if (renderControls && (restored || now >= previewAt))
            {
                previewAt = now + 55;
                UpdatePreview();
            }
        }

        private void UpdatePhysicalVisibility()
        {
            visibility.Sync(!DirectMode && output.Active && hideDuplicates.Checked
                ? output.ConvertedDeviceIds()
                : Enumerable.Empty<string>());
        }

        private void UpdateRows()
        {
            var sources = input.Devices.Where(device => DirectMode || (!device.AlreadyVirtual && (!DualShockMode || !device.NativePlayStation)))
                .Select(device => new ControllerEntry(device, output.PlayerSlot(device)));
            var ordered = ControllerEntry.Combine(sources, windowsSlots.Visible, phonePage.PhoneSlots);
            BindControllers(ordered);
            toggle.Text = DirectMode ? "Entrada direta" : output.Active ? "Desativar emulação" : "Ativar emulação";
            toggle.Enabled = !DirectMode;
            slots.Text = DualShockMode
                ? String.Format("{0} PS4/PS5 · {1} XInput", input.PlayStationCount, output.Occupied)
                : String.Format("XInput  {0}/{1}", output.Occupied, XInput.PlayerLimit);
            status.ForeColor = output.Active || DirectMode ? Theme.Accent : Theme.Text;
            string modeName = ModeName;
            if (DirectMode)
                status.Text = input.XboxOneDetected ? "Entrada direta · Xbox One detectado" : "Entrada direta · Controles do Windows";
            else if (output.Active)
            {
                int reconnecting = output.Reconnecting;
                int ready = output.ReadyCount;
                status.Text = String.Format("{0} ativo · {1} {2}", modeName, ready, ready == 1 ? "saída virtual" : "saídas virtuais");
                if (ModernMode && ready + reconnecting < output.Count) status.Text += " · Aguardando o Windows…";
                if (reconnecting > 0)
                    status.Text += String.Format(" · {0} em reconexão", reconnecting);
            }
            else
                status.Text = modeName + " selecionado · Emulação desativada";
            int direct = ordered.Count(item => item.Direct && !item.Phone);
            if (direct > 0) status.Text += " · " + direct + " via XInput do Windows";
            if (phonePage.Active) status.Text += " · Wi-Fi ativo na aba Celular";
            note.Text = output.Error ?? visibility.Error ?? preferenceError ?? profiles.LoadError ?? ModeInstructions();
            UpdateSelection();
        }

        private void BindControllers(ControllerEntry[] ordered)
        {
            var selected = SelectedEntry;
            var keys = new HashSet<string>(ordered.Select(item => item.Key));
            list.SuspendLayout();
            try
            {
                foreach (DataGridViewRow row in list.Rows.Cast<DataGridViewRow>().ToArray())
                    if (!keys.Contains(((ControllerEntry)row.Tag).Key)) list.Rows.Remove(row);
                var existing = list.Rows.Cast<DataGridViewRow>().ToDictionary(row => ((ControllerEntry)row.Tag).Key);
                DataGridViewRow keep = null;
                for (int index = 0; index < ordered.Length; index++)
                {
                    var item = ordered[index];
                    var device = item.Device;
                    DataGridViewRow row;
                    if (!existing.TryGetValue(item.Key, out row))
                    {
                        if (index == list.Rows.Count) list.Rows.Add();
                        else list.Rows.Insert(index, 1);
                        row = list.Rows[index];
                    }
                    else if (row.Index != index)
                    {
                        list.Rows.Remove(row);
                        if (index == list.Rows.Count) list.Rows.Add(row);
                        else list.Rows.Insert(index, row);
                    }
                    row.Tag = item;
                    if (selected != null && selected.Key == item.Key) keep = row;
                    string number = (index + 1) + ". ";
                    var identity = experience.Pad(PadOptions.EntryKey(item));
                    if (identity != null && identity.Name.Length > 0) number += identity.Name + "  ·  ";
                    var tint = identity != null && identity.ColorIndex >= 0 ? PadOptions.Palette[identity.ColorIndex] : Color.Empty;
                    if (row.Cells[0].Style.ForeColor != tint)
                        row.Cells[0].Style.ForeColor = row.Cells[0].Style.SelectionForeColor = tint;
                    if (item.Direct)
                    {
                        SetCell(row.Cells[0], number + (item.Phone ? "Celular · Xbox 360" : "Controle XInput do Windows"));
                        SetCell(row.Cells[1], item.Phone ? "Celular" : "Xbox direto");
                        SetCell(row.Cells[2], "Jogador " + (item.Slot + 1) + " • " + (item.Phone ? "Wi-Fi" : "Windows"));
                        SetCell(row.Cells[3], item.Phone ? "Celular" : "Ajustes");
                    }
                    else
                    {
                        SetCell(row.Cells[0], number + device.Name + " (" + device.HardwareId + ")");
                        SetCell(row.Cells[1], DirectMode ? "Direto" : device.Customized ? "Personalizado" : device.Mapped ? "Automático" : "Pendente");
                        SetCell(row.Cells[2], DirectMode && !device.AlreadyVirtual
                            ? (SteamHides(device) ? "Oculto na Steam" : "Entrada do Windows") : output.Status(device));
                        SetCell(row.Cells[3], DirectMode ? "" : "Mapear");
                    }
                }
                if (keep != null && !keep.Selected)
                {
                    list.CurrentCell = keep.Cells[0];
                    keep.Selected = true;
                }
                else if (list.SelectedRows.Count == 0 && list.Rows.Count > 0)
                    list.Rows[0].Selected = true;
                list.Columns["Mapear"].Visible = !DirectMode || ordered.Any(item => item.Direct);
            }
            finally { list.ResumeLayout(); }
        }

        private static void SetCell(DataGridViewCell cell, string value)
        {
            if (!String.Equals(cell.Value as string, value, StringComparison.Ordinal))
                cell.Value = value;
        }

        private string ModeInstructions()
        {
            var device = SelectedDevice;
            if (calibrating != null)
                return waitingForCalibrationInput ? "Pressione um botão e solte para verificar a entrada do controle."
                    : "Calibrando… mantenha os dois analógicos em repouso.";
            if (device != null && device.Key == calibrationStatusKey && !String.IsNullOrEmpty(calibrationStatus) && !DirectMode)
                return calibrationStatus;
            var entry = SelectedEntry;
            if (entry != null && entry.Direct)
                return entry.Phone ? "Use Testar controle ou configure o layout no celular."
                    : "O Windows já entrega esta entrada como Xbox. Use Testar controle para identificar o jogador.";
            if (DirectMode && SteamHides(device))
                return "Feche a Steam e clique em Mostrar na Steam para liberar o controle físico.";
            if (!DirectMode && device != null && device.Mapped && !device.Allowed)
                return "Marque Converter este controle para criar uma saída virtual para ele.";
            if (hideDuplicates.Checked && output.Active && visibility.HiddenCount > 0)
                return visibility.HiddenCount == 1 ? "HidHide ativo · 1 controle físico oculto para os jogos."
                    : String.Format("HidHide ativo · {0} controles físicos ocultos para os jogos.", visibility.HiddenCount);
            switch (selectedMode)
            {
                case OutputMode.XboxOne:
                case OutputMode.XboxSeries:
                    return output.Active ? "VIIPER local · Aguarde o número do jogador e confira em Testar controle."
                        : "Saída experimental via VIIPER. Confira o USB/IP 0.9.8.0 em Drivers antes de ativar.";
                case OutputMode.ParsecXbox360:
                    return "No Parsec do anfitrião, escolha Xbox 360 em Host → Virtual Gamepad Type e reinicie o Parsec.";
                case OutputMode.SteamXbox360:
                    return "A Steam recebe o Xbox 360 virtual. Se o controle físico também responder, consulte Drivers e ajuda.";
                case OutputMode.Direct:
                    return "Entrada direta usa o controle como o Windows já o reconhece. Veja Ajuda da saída.";
                case OutputMode.DualShock4Ten:
                    return "Para mais de quatro jogadores, confirme se o jogo aceita DualShock 4.";
                default:
                    if (device != null && device.Mapped)
                        return "Selecione uma linha e clique em Testar controle para conferir os botões e os analógicos.";
                    return "Conecte um controle de PlayStation ou um adaptador USB para converter em Xbox 360.";
            }
        }

        private void ReadSteamVisibility()
        {
            steamHiddenIds = null;
            if (steamFilter == null)
                return;
            try { steamHiddenIds = steamFilter.ReadHiddenIds(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (InvalidOperationException) { }
        }

        private bool SteamHides(InputDevice device)
        {
            return steamHiddenIds != null && device != null
                && steamHiddenIds.Contains(SteamControllerFilter.NormalizeId(device.HardwareId));
        }

        private void ApplySteamVisibility()
        {
            var device = SelectedDevice;
            if (device == null || !steamVisibility.Visible || steamFilter == null)
                return;

            try
            {
                steamFilter.SetHidden(device.HardwareId, !DirectMode);
                ReadSteamVisibility();
                UpdateRows();
                MessageBox.Show(this, DirectMode
                    ? "Abra a Steam para usar o controle físico."
                    : "Abra a Steam para usar a saída virtual.", Text);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void OpenModeHelp()
        {
            if (ModernMode) { ShowManual("moderno"); return; }
            switch (selectedMode)
            {
                case OutputMode.ParsecXbox360:
                    ShowManual("parsec");
                    break;
                case OutputMode.SteamXbox360:
                    ShowManual("steam");
                    break;
                default:
                    ShowManual("saidas");
                    break;
            }
        }

        private void UpdateSelection()
        {
            var device = SelectedDevice;
            updating = true;
            var entry = SelectedEntry;
            bool external = entry != null && entry.Direct;
            playerOptions.Enabled = entry != null && calibrating == null;
            quickTest.Enabled = (external || device != null && device.Connected && !device.AlreadyVirtual) && calibrating == null;
            configure.Text = external ? (entry.Phone ? "Abrir Celular" : "Ajustes do Xbox") : "Configurar botões";
            configure.Enabled = (external || device != null && !DirectMode) && calibrating == null;
            calibrate.Enabled = use.Enabled = !external && configure.Enabled && device.Mapped;
            use.Checked = use.Enabled && device.Allowed;
            steamVisibility.Text = DirectMode ? "Mostrar na Steam" : "Ocultar físico na Steam";
            steamVisibility.Visible = steamHiddenIds != null && device != null && !device.AlreadyVirtual
                && SteamControllerFilter.NormalizeId(device.HardwareId) != null
                && (DirectMode ? SteamHides(device) : !SteamHides(device) && output.HasOutput(device));
            updating = false;
        }

        private void TestWindowsSlot(ControllerEntry item)
        {
            if (calibrating != null || mappingOpen || !windowsSlots.Contains(item.Slot)) return;
            using (var test = new WindowsControllerWindow(item.Slot, item.Phone,
                () => windowsSlots.Contains(item.Slot) && item.Phone == ((phonePage.PhoneSlots & (1 << item.Slot)) != 0),
                delegate { if (item.Phone) phoneTab.PerformClick(); else Open(Path.Combine(Environment.SystemDirectory, "control.exe"), "joy.cpl"); }))
                test.ShowDialog(this);
        }

        private void TestSelectedControl()
        {
            var entry = SelectedEntry;
            if (entry != null && entry.Direct) { TestWindowsSlot(entry); return; }
            var device = SelectedDevice;
            if (device == null || !device.Connected || device.AlreadyVirtual || mappingOpen || calibrating != null)
                return;
            using (var test = new ControllerTestWindow(device, output, selectedMode))
                test.ShowDialog(this);
        }

        private void UpdatePreview()
        {
            var entry = SelectedEntry;
            if (entry != null && entry.Direct)
            {
                XboxReport report;
                string text = windowsSlots.Contains(entry.Slot) && XInput.TryReadSlot(entry.Slot, out report)
                    ? FormatPreview("XInput no Windows · Jogador " + (entry.Slot + 1), report, ButtonNames, false)
                    : "Controle desconectado";
                if (preview.Text != text) preview.Text = text;
                return;
            }
            var device = SelectedDevice;
            if (device == null || !device.Connected || mappingOpen)
            {
                preview.Text = "";
                return;
            }
            if (DirectMode || !device.Mapped)
            {
                device.ReadRaw();
                string pressed = String.Join(", ", device.Raw.Buttons.Select((on, i) => on ? (i + 1).ToString() : null)
                    .Where(number => number != null));
                preview.Text = "Entrada USB   Botões " + (pressed.Length == 0 ? "—" : pressed)
                    + "\nEixos  " + String.Join("  /  ", device.Raw.Axes.Take(6));
                return;
            }
            XboxReport mapped;
            int blockedAxes;
            bool submitted = output.TryReadSubmittedXbox(device, out mapped, out blockedAxes);
            if (!submitted)
                mapped = device.ReadCurrentReport(false);
            string[] names = DualShockMode ? PlayStationButtonNames : ButtonNames;
            string label = submitted ? "Enviado ao Xbox virtual" : "Entrada mapeada";
            if (blockedAxes != 0)
            {
                string waiting = (blockedAxes & 3) == 0 ? "direito" : (blockedAxes & 12) == 0 ? "esquerdo" : "E/D";
                label += " · Analógico " + waiting + " aguardando centro";
            }
            string reading = FormatPreview(label, mapped, names, DualShockMode);
            XInput.State state;
            if (output.TryReadXbox(device, out state))
            {
                var xbox = new XboxReport
                {
                    Buttons = state.Buttons, LT = state.LT, RT = state.RT,
                    LX = DisplayAxis(state.LX, submitted && mapped.LX == 0),
                    LY = DisplayAxis(state.LY, submitted && mapped.LY == 0),
                    RX = DisplayAxis(state.RX, submitted && mapped.RX == 0),
                    RY = DisplayAxis(state.RY, submitted && mapped.RY == 0)
                };
                reading += "\n" + FormatPreview("Saída Xbox no Windows", xbox, ButtonNames, false);
            }
            if (preview.Text != reading)
                preview.Text = reading;
        }

        private static short DisplayAxis(short value, bool submittedNeutral)
        {
            return submittedNeutral && Math.Abs((int)value) <= AxisCalibration.DefaultDeadZone ? (short)0 : value;
        }

        private static string FormatPreview(string label, XboxReport report, string[] names, bool dualShock)
        {
            string buttons = String.Join("  ", names.Where((name, bit) => name.Length > 0 && (report.Buttons & (1 << bit)) != 0));
            string triggers = dualShock ? "    L2 {1:0}%    R2 {2:0}%" : "    LT {1:0}%    RT {2:0}%";
            return label + String.Format("   {0}" + triggers + "\nAnalógicos   E ({3}, {4})    D ({5}, {6})",
                buttons.Length == 0 ? "—" : buttons, report.LT * 100 / 255.0, report.RT * 100 / 255.0,
                report.LX, report.LY, report.RX, report.RY);
        }

        private void Configure(DataGridViewRow row)
        {
            var entry = row.Tag as ControllerEntry;
            if (entry == null) return;
            if (entry.Direct)
            {
                if (entry.Phone) phoneTab.PerformClick();
                else TestWindowsSlot(entry);
                return;
            }
            var device = entry.Device;
            if (device == null || !device.Connected || DirectMode || mappingOpen || calibrating != null)
                return;
            mappingOpen = true;
            try
            {
                using (var dialog = new MappingDialog(device, "Controle " + (row.Index + 1) + "  ·  " + device.Name,
                    () => input.Devices.FirstOrDefault(source => source.Key == device.Key && source.Connected)))
                {
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        var source = dialog.Source;
                        var profile = dialog.Profile;
                        try { profiles.Save(profile); CueRunna("mapeou"); }
                        catch (Exception ex)
                        {
                            MessageBox.Show(this, "O perfil pode ser usado nesta sessão. Falha ao gravar na pasta. "
                                + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                        source.Profile = profile;
                        source.SessionCalibration = null;
                        if (profile.Instance == null)
                            foreach (InputDevice matching in input.Devices.Where(d => d.ProfileKey == source.ProfileKey
                                && (d.Profile == null || d.Profile.Instance == null)))
                                matching.Profile = profile;
                        source.Allowed = true;
                    }
                }
            }
            finally
            {
                mappingOpen = false;
                scanAt = 0;
                Tick();
            }
        }

        private void BeginCalibration()
        {
            var device = SelectedDevice;
            if (device == null || !device.Connected || !device.Mapped || DirectMode || calibrating != null || mappingOpen)
                return;
            bool[] axes = Enumerable.Range(0, CalibrationSamples.AxisCount)
                .Select(index => device.HasMappedAxis((Control)((int)Control.LX + index))).ToArray();
            calibrationStatusKey = device.Key;
            if (!axes.Any(available => available))
            {
                calibrationStatus = "Mapeie pelo menos um analógico antes de calibrar.";
                scanAt = 0;
                return;
            }
            calibrating = device;
            device.Configuring = true;
            calibrationSamples = new CalibrationSamples(axes);
            waitingForCalibrationInput = !device.HasInputActivity;
            calibrationDeadline = clock.ElapsedMilliseconds + (waitingForCalibrationInput ? 6000 : 1200);
            calibrationSampleAt = 0;
            scanAt = 0;
            Tick();
        }

        private void PollCalibration(long now)
        {
            if (calibrating == null || now < calibrationSampleAt)
                return;
            if (!calibrating.Connected)
            {
                FinishCalibration("Controle desconectado durante a calibração.");
                return;
            }
            calibrationSampleAt = now + 25;
            XboxReport sample = calibrating.ReadCurrentReport(true);
            if (waitingForCalibrationInput)
            {
                if (calibrating.HasInputActivity)
                {
                    waitingForCalibrationInput = false;
                    calibrationSampleAt = now + 350;
                    calibrationDeadline = now + 1550;
                    scanAt = 0;
                }
                else if (now >= calibrationDeadline)
                    FinishCalibration("O controle não enviou mudanças durante o teste. Confira a conexão e tente novamente.");
                return;
            }
            calibrationSamples.Add(sample);
            if (now < calibrationDeadline)
                return;
            int count;
            string issues;
            StickCalibration calibration = calibrationSamples.Complete(calibrating.Calibration, out count, out issues);
            if (count == 0)
            {
                FinishCalibration(issues);
                return;
            }
            string result = count == 1 ? "1 eixo calibrado" : count + " eixos calibrados";
            if (calibrating.ProfileInstance == null)
            {
                calibrating.SessionCalibration = calibration;
                result += " nesta sessão";
            }
            else
            {
                var previous = calibrating.Profile;
                var saved = new MappingProfile
                {
                    Device = calibrating.ProfileKey, Instance = calibrating.ProfileInstance,
                    UseAutomatic = previous == null || previous.UseAutomatic,
                    Bindings = previous == null ? new List<Binding>() : previous.Bindings,
                    Calibration = calibration
                };
                try
                {
                    profiles.Save(saved);
                    calibrating.Profile = saved;
                    calibrating.SessionCalibration = null;
                    if (String.IsNullOrEmpty(issues)) CueRunna("calibrou");
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is UnauthorizedAccessException))
                        throw;
                    calibrating.SessionCalibration = calibration;
                    result += " nesta sessão · arquivo de perfis indisponível";
                }
            }
            FinishCalibration(result + (String.IsNullOrEmpty(issues) ? "." : " · " + issues + "."));
        }

        private void FinishCalibration(string status)
        {
            calibrationStatus = status;
            calibrating.Configuring = false;
            calibrating = null;
            calibrationSamples = null;
            scanAt = 0;
        }

        private void Open(string path, string arguments = "")
        {
            try { System.Diagnostics.Process.Start(new ProcessStartInfo(path, arguments) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
        }
    }
}
