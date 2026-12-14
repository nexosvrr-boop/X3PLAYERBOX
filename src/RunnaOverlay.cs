using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed class RunnaOverlay : UserControl
    {
        private const int AvatarWidth = 230;
        private static readonly Size CompactSize = new Size(232, 305);
        private static readonly Size ExpandedSize = new Size(575, 447);
        private readonly Func<string> readStatus;
        private readonly Action<string> openManual;
        private readonly RunnaLine[] lines = RunnaAssets.ReadLines();
        private readonly RunnaAvatar avatar = new RunnaAvatar();
        private readonly TableLayoutPanel stage;
        private readonly TableLayoutPanel options;
        private readonly TableLayoutPanel voiceOptions;
        private readonly Button settingsButton = Theme.Button("Voz e interações", 157);
        private readonly RunnaPreferences preferences;
        public bool Automatic { get; private set; }
        private readonly ListBox questions = new ListBox();
        private readonly TextBox search = new TextBox();
        private readonly Label caption = Theme.Label("", 9.5f, Theme.Text);
        private readonly Label feedback = Theme.Label("", 9, Theme.Muted);
        private readonly Button replay = Theme.Button("Ouvir de novo", 104, true);
        private readonly Button stop = Theme.Button("Parar voz", 81);
        private readonly Button manual = Theme.Button("Ler no manual", 108);
        private readonly Button ask = Theme.Button("Perguntar", 92);
        private readonly Button expand = Theme.Button("▾", 34);
        private readonly SoundPlayer voice = new SoundPlayer();
        private readonly Timer animate = new Timer { Interval = 65 };
        private readonly Stopwatch clipClock = new Stopwatch();
        private Stream wave;
        private RunnaLine speaking;
        private RunnaLine lastQuestion;
        private int duration;
        private bool selecting;
        private bool expanded;
        private Point dragOffset;
        private Point manualPosition;
        private System.Windows.Forms.Control dragSurface;

        public RunnaOverlay(Func<string> readStatus, Action<string> openManual, RunnaPreferences preferences)
        {
            this.preferences = preferences;
            this.readStatus = readStatus;
            this.openManual = openManual;
            Size = CompactSize;
            BorderStyle = BorderStyle.FixedSingle;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9);
            AccessibleName = "Assistente flutuante Runna";
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(layout);
            layout.Controls.Add(BuildHeader(), 0, 0);
            var body = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
            stage = BuildStage();
            options = BuildQuestions();
            options.Visible = false;
            voiceOptions = BuildVoiceOptions();
            body.Controls.Add(voiceOptions);
            body.Controls.Add(options);
            body.Controls.Add(stage);
            layout.Controls.Add(body, 0, 1);
            WatchDrag(avatar);

            ask.Click += delegate { AskText(); };
            search.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter)
                    return;
                e.SuppressKeyPress = true;
                AskText();
            };
            questions.SelectedIndexChanged += delegate
            {
                if (!selecting && questions.SelectedItem != null)
                    Answer((RunnaLine)questions.SelectedItem);
            };
            questions.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter || questions.SelectedItem == null)
                    return;
                e.SuppressKeyPress = true;
                Answer((RunnaLine)questions.SelectedItem);
            };
            replay.Click += delegate
            {
                if (lastQuestion == null)
                    Greet();
                else
                    Answer(lastQuestion);
            };
            stop.Click += delegate { StopVoice(); };
            manual.Click += delegate
            {
                StopVoice();
                openManual(lastQuestion == null ? "inicio" : lastQuestion.Id);
            };
            manual.Enabled = false;
            stop.Enabled = false;
            animate.Tick += delegate { Advance(); };
        }

        public void Explain(string id)
        {
            var line = lines.FirstOrDefault(item => item.Id == id);
            if (line == null) { OpenOverlay(); return; }
            Show();
            BringToFront();
            ShowQuestions();
            Reposition();
            Answer(line);
        }

        public void OpenOverlay()
        {
            selecting = true;
            questions.ClearSelected();
            selecting = false;
            lastQuestion = null;
            manual.Enabled = false;
            feedback.Text = "Escolha uma pergunta da lista ou digite a sua.";
            Show();
            BringToFront();
            Reposition();
            Greet();
        }

        public void HideOverlay()
        {
            StopVoice();
            Hide();
            RestoreManualSize();
            SetExpanded(false);
        }

        public void Reposition()
        {
            if (Parent != null && Parent.ClientSize.Width >= Width && Parent.ClientSize.Height >= Height)
                MoveInside(Location);
        }

        private void MoveInside(Point point)
        {
            var area = Parent.ClientSize;
            Location = new Point(Math.Max(0, Math.Min(point.X, area.Width - Width)),
                Math.Max(0, Math.Min(point.Y, area.Height - Height)));
        }

        private System.Windows.Forms.Control BuildHeader()
        {
            var header = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(0) };
            var title = Theme.Label("Runna  ·  Voz de IA", 10.5f, Theme.Text);
            title.Location = new Point(9, 6);
            header.Controls.Add(title);
            settingsButton.Visible = false;
            settingsButton.Location = new Point(164, 2);
            settingsButton.Click += delegate
            {
                StopVoice();
                ShowOptions(!voiceOptions.Visible);
            };
            header.Controls.Add(settingsButton);
            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right, Width = 79, WrapContents = false, Padding = new Padding(0, 2, 0, 0)
            };
            var close = Theme.Button("×", 34);
            close.AccessibleName = "Ocultar Runna";
            close.Click += delegate { HideOverlay(); };
            expand.AccessibleName = "Mostrar perguntas e opções";
            expand.Click += delegate { RestoreManualSize(); SetExpanded(!expanded); };
            expand.Margin = new Padding(0, 0, 5, 0);
            actions.Controls.AddRange(new[] { expand, close });
            header.Controls.Add(actions);
            WatchDrag(header);
            WatchDrag(title);
            return header;
        }

        private void SetExpanded(bool value)
        {
            if (expanded == value)
                return;
            int avatarX = Left + (stage.Dock == DockStyle.Right ? Width - CompactSize.Width : 0);
            expanded = value;
            SuspendLayout();
            Size = expanded ? ExpandedSize : CompactSize;
            bool openLeft = expanded && avatarX + Width > Parent.ClientSize.Width;
            stage.Dock = openLeft ? DockStyle.Right : DockStyle.Left;
            ShowOptions(false);
            expand.Text = expanded ? "▴" : "▾";
            expand.AccessibleName = expanded ? "Recolher perguntas e opções" : "Mostrar perguntas e opções";
            MoveInside(new Point(avatarX - (openLeft ? Width - CompactSize.Width : 0), Top));
            ResumeLayout(true);
        }

        private void WatchDrag(System.Windows.Forms.Control surface)
        {
            surface.Cursor = Cursors.SizeAll;
            surface.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left)
                    return;
                Point point = Parent.PointToClient(surface.PointToScreen(e.Location));
                if (Automatic)
                {
                    manualPosition = Location;
                    RestoreManualSize();
                }
                dragOffset = new Point(point.X - Left, point.Y - Top);
                dragSurface = surface;
                surface.Capture = true;
            };
            surface.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (dragSurface != surface || !surface.Capture)
                    return;
                Point point = Parent.PointToClient(surface.PointToScreen(e.Location));
                MoveInside(new Point(point.X - dragOffset.X, point.Y - dragOffset.Y));
            };
            surface.MouseUp += delegate
            {
                if (dragSurface != surface)
                    return;
                dragSurface = null;
                surface.Capture = false;
            };
            surface.MouseCaptureChanged += delegate
            {
                if (dragSurface == surface && !surface.Capture)
                    dragSurface = null;
            };
        }

        private TableLayoutPanel BuildStage()
        {
            var side = new TableLayoutPanel
            {
                Dock = DockStyle.Left, Width = AvatarWidth, ColumnCount = 1, RowCount = 2,
                Margin = new Padding(0), Padding = new Padding(5)
            };
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 105));
            avatar.Margin = new Padding(0, 0, 0, 4);
            side.Controls.Add(avatar, 0, 0);
            caption.AutoSize = false;
            caption.Dock = DockStyle.Fill;
            caption.Margin = new Padding(0);
            caption.Padding = new Padding(6, 4, 6, 4);
            caption.TextAlign = ContentAlignment.MiddleCenter;
            caption.BackColor = Theme.Panel;
            caption.AccessibleName = "Legenda da Runna";
            side.Controls.Add(caption, 0, 1);
            return side;
        }

        private TableLayoutPanel BuildQuestions()
        {
            var side = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Margin = new Padding(0), Padding = new Padding(7, 3, 6, 4)
            };
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            var title = Theme.Label("Perguntas para Runna", 12, Theme.Text);
            title.Margin = new Padding(0, 2, 0, 0);
            side.Controls.Add(title, 0, 0);
            questions.Margin = new Padding(0, 0, 0, 3);
            questions.Dock = DockStyle.Fill;
            questions.BackColor = Theme.Panel;
            questions.ForeColor = Theme.Text;
            questions.IntegralHeight = false;
            questions.DrawMode = DrawMode.OwnerDrawFixed;
            questions.ItemHeight = 22;
            questions.AccessibleName = "Perguntas para Runna";
            questions.Items.AddRange(lines.Where(line => line.Question.Length > 0).ToArray());
            questions.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0)
                    return;
                bool selected = (e.State & DrawItemState.Selected) != 0;
                using (var fill = new SolidBrush(selected ? Theme.Selection : Theme.Panel))
                    e.Graphics.FillRectangle(fill, e.Bounds);
                var row = Rectangle.Inflate(e.Bounds, -6, 0);
                TextRenderer.DrawText(e.Graphics, questions.Items[e.Index].ToString(), Font, row, Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                e.DrawFocusRectangle();
            };
            side.Controls.Add(questions, 0, 1);

            var searchRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 94));
            search.Dock = DockStyle.Top;
            search.Margin = new Padding(0, 5, 10, 0);
            search.BackColor = Theme.Panel;
            search.ForeColor = Theme.Text;
            search.AccessibleName = "Digite uma pergunta para Runna";
            searchRow.Controls.Add(search, 0, 0);
            searchRow.Controls.Add(ask, 1, 0);
            side.Controls.Add(searchRow, 0, 2);

            feedback.AutoSize = false;
            feedback.Dock = DockStyle.Fill;
            feedback.Margin = new Padding(0, 6, 0, 4);
            feedback.Text = "Escolha uma pergunta da lista ou digite a sua.";
            feedback.AccessibleName = "Informações da Runna";
            side.Controls.Add(feedback, 0, 3);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
            actions.Controls.AddRange(new[] { replay, stop, manual });
            side.Controls.Add(actions, 0, 4);
            return side;
        }

        private TableLayoutPanel BuildVoiceOptions()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 8, Margin = Padding.Empty,
                Padding = new Padding(10, 4, 8, 4), Visible = false
            };
            foreach (int height in new[] { 28, 27, 27, 27, 32, 0, 37, 35 })
                panel.RowStyles.Add(height == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
            panel.Controls.Add(Theme.Label("Marin  ·  Português do Brasil", 11, Theme.Text), 0, 0);
            var status = Theme.Label("As opções são salvas neste computador.", 9, Theme.Muted);
            status.AutoSize = false;
            status.Dock = DockStyle.Fill;
            var sound = Option("Ativar voz   ·   desligue para só ler", preferences.Sound);
            var welcome = Option("Saudação ao abrir o programa", preferences.Welcome);
            var interactions = Option("Interações automáticas durante o uso", preferences.Interactions);
            panel.Controls.Add(sound, 0, 1);
            panel.Controls.Add(welcome, 0, 2);
            panel.Controls.Add(interactions, 0, 3);
            panel.Controls.Add(Theme.Label("Prévia das 20 interações", 10, Theme.Text), 0, 4);
            var samples = new ListBox
            {
                Dock = DockStyle.Fill, BackColor = Theme.Panel, ForeColor = Theme.Text,
                IntegralHeight = false, AccessibleName = "Prévia das interações da Runna"
            };
            samples.Items.AddRange(lines.Where(l => l.Interaction.Length != 0).ToArray());
            samples.SelectedIndex = 0;
            panel.Controls.Add(samples, 0, 5);
            var play = Theme.Button("Reproduzir", 125, true);
            var cancel = Theme.Button("Parar", 90);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            buttons.Controls.AddRange(new[] { play, cancel });
            panel.Controls.Add(buttons, 0, 6);
            panel.Controls.Add(status, 0, 7);

            EventHandler save = delegate
            {
                if (preferences.Sound != sound.Checked) StopVoice();
                preferences.Sound = sound.Checked;
                preferences.Welcome = welcome.Checked;
                preferences.Interactions = interactions.Checked;
                play.Text = sound.Checked ? "Reproduzir" : "Ver legenda";
                status.Text = preferences.Save() ? "Preferências salvas." : "Pasta sem gravação. Alterações só nesta sessão.";
            };
            sound.CheckedChanged += save;
            welcome.CheckedChanged += save;
            interactions.CheckedChanged += save;
            play.Text = sound.Checked ? "Reproduzir" : "Ver legenda";
            play.Click += delegate { if (samples.SelectedItem != null) Speak((RunnaLine)samples.SelectedItem); };
            samples.DoubleClick += delegate { play.PerformClick(); };
            samples.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; play.PerformClick(); }
            };
            cancel.Click += delegate { StopVoice(); };
            return panel;
        }

        private static CheckBox Option(string label, bool enabled)
        {
            return new CheckBox
            {
                Text = label, Checked = enabled, ForeColor = Theme.Text, Dock = DockStyle.Fill,
                Margin = new Padding(3, 0, 0, 0)
            };
        }

        private void ShowOptions(bool settings)
        {
            options.Visible = expanded && !settings;
            voiceOptions.Visible = expanded && settings;
            settingsButton.Visible = expanded;
            settingsButton.Text = settings ? "Voltar às perguntas" : "Voz e interações";
        }

        public void ShowAutomatic(string id)
        {
            var line = lines.FirstOrDefault(item => item.Id == id && item.Interaction.Length > 0);
            if (line == null || Visible) return;
            manualPosition = Location;
            Automatic = true;
            Height = 216;
            MoveInside(new Point(Parent.ClientSize.Width - Width - 12, Parent.ClientSize.Height - Height - 12));
            lastQuestion = null;
            manual.Enabled = false;
            selecting = true;
            questions.ClearSelected();
            selecting = false;
            feedback.Text = "Para mudar as falas, clique em Voz e interações.";
            Show();
            BringToFront();
            Reposition();
            Speak(line);
        }

        private void RestoreManualSize()
        {
            if (!Automatic) return;
            Automatic = false;
            Size = CompactSize;
            stage.RowStyles[1].Height = 105;
            MoveInside(manualPosition);
        }

        public void ShowQuestions()
        {
            RestoreManualSize();
            SetExpanded(true);
            ShowOptions(false);
        }

        private void AskText()
        {
            var topic = HelpGuide.Find(search.Text);
            if (topic == null)
            {
                feedback.Text = "Escolha uma pergunta da lista ou tente outras palavras.";
                return;
            }
            var line = lines.FirstOrDefault(item => item.Id == topic.Id);
            if (line != null)
                Answer(line);
        }

        private void Greet()
        {
            Speak(lines.First(line => line.Id == "ola"));
        }

        private void Answer(RunnaLine line)
        {
            selecting = true;
            questions.SelectedItem = line;
            selecting = false;
            lastQuestion = line;
            manual.Enabled = true;
            feedback.Text = line.Id == "status" ? readStatus() : "";
            Speak(line);
        }

        private void Speak(RunnaLine line)
        {
            ReleaseWave();
            caption.Text = line.Caption;
            var textArea = new Size(AvatarWidth - stage.Padding.Horizontal - caption.Padding.Horizontal, 1000);
            int linesHeight = TextRenderer.MeasureText(line.Caption, caption.Font, textArea,
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height;
            stage.RowStyles[1].Height = Math.Max(Automatic ? 61 : 105, linesHeight + caption.Padding.Vertical + 2);
            speaking = line;
            try
            {
                wave = RunnaAssets.Open(line.Id + ".wav");
                duration = RunnaAssets.WaveDuration(wave);
                if (preferences.Sound)
                {
                    voice.Stream = wave;
                    voice.Play();
                    stop.Enabled = true;
                }
                else
                {
                    wave.Dispose();
                    wave = null;
                    stop.Enabled = false;
                }
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is InvalidDataException || ex is InvalidOperationException || ex is TimeoutException
                    || ex is System.ComponentModel.Win32Exception))
                    throw;
                ReleaseWave();
                duration = 1700;
                stop.Enabled = false;
                feedback.Text += (feedback.Text.Length == 0 ? "" : "\r\n") + "Áudio indisponível. Leia a legenda abaixo da Runna.";
            }
            clipClock.Restart();
            avatar.ShowPose(line.Pose, wave != null);
            animate.Start();
        }

        private void Advance()
        {
            if (speaking == null)
                return;
            long elapsed = clipClock.ElapsedMilliseconds;
            if (elapsed >= duration)
            {
                if (Automatic)
                {
                    if (elapsed >= duration + 900) HideOverlay();
                    return;
                }
                StopVoice();
                return;
            }
            if (wave == null) return;
            var form = FindForm();
            if (form != null && form.WindowState == FormWindowState.Minimized)
                return;
            string pose = speaking.Pose;
            if (speaking.Id == "ola")
                pose = elapsed % 1300 < 680 ? "aceno" : "onda";
            else if (elapsed > 1000)
            {
                long step = (elapsed - 1000) % 4500;
                pose = step < 1250 ? speaking.Pose : step < 2900 ? "boas-vindas" : "explicando";
            }
            avatar.ShowPose(pose, true);
        }

        private void StopVoice()
        {
            animate.Stop();
            speaking = null;
            ReleaseWave();
            stop.Enabled = false;
            avatar.ShowPose("atenta", false);
        }

        private void ReleaseWave()
        {
            if (wave == null)
                return;
            voice.Stop();
            voice.Stream = null;
            wave.Dispose();
            wave = null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                animate.Dispose();
                ReleaseWave();
                voice.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
