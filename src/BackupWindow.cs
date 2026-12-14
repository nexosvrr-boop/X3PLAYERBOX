using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;

namespace PlayParaXbox
{
    internal sealed class BackupWindow : Form
    {
        private readonly BackupStore store;
        private readonly TableLayoutPanel layout = new TableLayoutPanel
            { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(18) };
        private readonly ListBox profiles = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        private readonly Label feedback = Theme.Label("", 9, Theme.Muted);
        private readonly Button rename = Theme.Button("Renomear", 100);
        private readonly Button export = Theme.Button("Exportar ZIP", 114);
        private readonly Button restore = Theme.Button("Restaurar", 112, true);
        private readonly Button delete = Theme.Button("Excluir perfil", 112);
        private BackupProfile Selected { get { return profiles.SelectedItem as BackupProfile; } }
        private bool busy;
        public BackupProfile ToRestore { get; private set; }

        public BackupWindow(BackupStore store)
        {
            this.store = store;
            Text = "Backup e restauração";
            ClientSize = new Size(676, 404);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10);
            BackColor = Theme.Background;
            ForeColor = Theme.Text;

            foreach (int height in new[] { 40, 45, 42, -1, 42, 38 })
                layout.RowStyles.Add(height < 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, height));
            Controls.Add(layout);
            layout.Controls.Add(Theme.Label("Backup e restauração", 20, Theme.Text), 0, 0);
            var description = Theme.Label("Guarde a biblioteca, as capas, os mapeamentos, as calibrações e as preferências em um perfil.", 10, Theme.Muted);
            description.AutoSize = false;
            description.Dock = DockStyle.Fill;
            layout.Controls.Add(description, 0, 1);

            var create = Theme.Button("Criar perfil", 116, true);
            var import = Theme.Button("Importar ZIP…", 125);
            layout.Controls.Add(Actions(create, import), 0, 2);
            profiles.AccessibleName = "Perfis de backup";
            profiles.BackColor = Theme.Panel;
            profiles.ForeColor = Theme.Text;
            layout.Controls.Add(profiles, 0, 3);
            var close = Theme.Button("Fechar", 92);
            close.DialogResult = DialogResult.Cancel;
            CancelButton = close;
            layout.Controls.Add(Actions(restore, export, rename, delete, close), 0, 4);
            feedback.AutoSize = false;
            feedback.Dock = DockStyle.Fill;
            layout.Controls.Add(feedback, 0, 5);

            create.Click += delegate { NameProfile(null); };
            import.Click += delegate { Import(); };
            rename.Click += delegate { NameProfile(Selected); };
            export.Click += delegate { Export(); };
            restore.Click += delegate { Restore(); };
            delete.Click += delegate { Delete(); };
            profiles.SelectedIndexChanged += delegate { SetActions(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (busy && e.CloseReason == CloseReason.UserClosing)
                    e.Cancel = true;
            };
            Run(() => RefreshProfiles(null, "Crie um perfil a partir dos dados atuais ou importe um ZIP já salvo."));
            SetActions();
        }

        private static FlowLayoutPanel Actions(params Button[] buttons)
        {
            var row = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 3, 0, 0) };
            row.Controls.AddRange(buttons);
            return row;
        }

        private void SetActions()
        {
            rename.Enabled = export.Enabled = restore.Enabled = delete.Enabled = Selected != null;
        }

        private void RefreshProfiles(BackupProfile profile, string message)
        {
            BackupProfile[] items = store.List();
            profiles.Items.Clear();
            profiles.Items.AddRange(items);
            if (items.Length > 0)
                profiles.SelectedIndex = profile == null ? 0 : Math.Max(0, Array.FindIndex(items, item => item.File == profile.File));
            feedback.Text = message;
        }

        public string LastInteraction { get; private set; }

        private void NameProfile(BackupProfile previous)
        {
            using (var dialog = new Form
            {
                Text = previous == null ? "Criar perfil" : "Renomear perfil",
                StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(406, 125),
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                ShowInTaskbar = false, BackColor = Theme.Background, ForeColor = Theme.Text, Font = Font,
                AutoScaleMode = AutoScaleMode.Dpi
            })
            {
                var label = Theme.Label("Nome do perfil", 10, Theme.Muted);
                label.Location = new Point(16, 12);
                var name = new TextBox { AccessibleName = "Nome do perfil", MaxLength = 100,
                    Text = previous == null ? "" : previous.Name, Bounds = new Rectangle(16, 37, 374, 24),
                    BackColor = Theme.Panel, ForeColor = Theme.Text };
                var save = Theme.Button("Salvar", 92, true);
                save.Location = new Point(298, 76);
                save.DialogResult = DialogResult.OK;
                save.Enabled = !String.IsNullOrWhiteSpace(name.Text);
                name.TextChanged += delegate { save.Enabled = !String.IsNullOrWhiteSpace(name.Text); };
                var cancel = Theme.Button("Cancelar", 92);
                cancel.Location = new Point(198, 76);
                cancel.DialogResult = DialogResult.Cancel;
                dialog.Controls.AddRange(new System.Windows.Forms.Control[] { label, name, cancel, save });
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                dialog.Shown += delegate { name.Focus(); name.SelectAll(); };
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    string value = name.Text;
                    RunFileAction(() => previous == null ? store.Create(value) : store.Rename(previous, value),
                        profile =>
                        {
                            if (previous == null) LastInteraction = "criou";
                            RefreshProfiles(profile, "Perfil salvo.");
                        });
                }
            }
        }

        private void Import()
        {
            using (var picker = new OpenFileDialog { Title = "Importar backup", Filter = "Backup ZIP (*.zip)|*.zip",
                CheckFileExists = true, RestoreDirectory = true })
                if (picker.ShowDialog(this) == DialogResult.OK)
                {
                    string path = picker.FileName;
                    RunFileAction(() => store.Import(path),
                        profile => RefreshProfiles(profile, "ZIP importado. Clique em Restaurar para aplicar os dados."));
                }
        }

        private void Export()
        {
            var profile = Selected;
            if (profile == null)
                return;
            using (var picker = new SaveFileDialog { Title = "Exportar backup", Filter = "Backup ZIP (*.zip)|*.zip",
                FileName = "X3PLAYERBOX-backup.zip", RestoreDirectory = true, OverwritePrompt = true })
                if (picker.ShowDialog(this) == DialogResult.OK)
                {
                    string path = picker.FileName;
                    RunFileAction(() =>
                    {
                        store.Export(profile, path);
                        return path;
                    }, saved => { LastInteraction = "exportou"; feedback.Text = "ZIP exportado."; });
                }
        }

        private void Delete()
        {
            var profile = Selected;
            if (profile != null && MessageBox.Show(this, "Excluir o backup “" + profile.Name + "”?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                Run(() =>
                {
                    store.Delete(profile);
                    RefreshProfiles(null, "Perfil excluído.");
                });
        }

        private void Restore()
        {
            var profile = Selected;
            if (profile == null || MessageBox.Show(this,
                "Restaurar “" + profile.Name + "” substitui a biblioteca, os mapeamentos, as calibrações e as preferências atuais. "
                + "O X3PLAYERBOX reabrirá e a emulação poderá parar por instantes. Continuar?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            ToRestore = profile;
            DialogResult = DialogResult.OK;
        }

        private void Run(Action action)
        {
            try { action(); }
            catch (Exception ex)
            {
                if (!IsBackupError(ex))
                    throw;
                feedback.Text = ex.Message;
            }
        }

        private async void RunFileAction<T>(Func<T> work, Action<T> finish)
        {
            busy = true;
            layout.Enabled = false;
            UseWaitCursor = true;
            feedback.Text = "Processando backup…";
            try
            {
                T result = await Task.Run(work);
                if (!IsDisposed)
                    finish(result);
            }
            catch (Exception ex)
            {
                if (!IsBackupError(ex))
                    throw;
                if (!IsDisposed)
                    feedback.Text = ex.Message;
            }
            finally
            {
                busy = false;
                if (!IsDisposed)
                {
                    layout.Enabled = true;
                    UseWaitCursor = false;
                }
            }
        }

        private static bool IsBackupError(Exception ex)
        {
            return ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException
                || ex is ArgumentException || ex is XmlException;
        }
    }
}
