using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed class ManualWindow : Form
    {
        private readonly Func<string> readStatus;
        private readonly ListBox topics = new ListBox();
        private readonly TextBox article = new TextBox();
        private readonly Label heading = Theme.Label("", 16, Theme.Text);
        private readonly FlowLayoutPanel links = new FlowLayoutPanel();
        private readonly TableLayoutPanel layout = new TableLayoutPanel { ColumnCount = 2, RowCount = 3, Dock = DockStyle.Fill };

        public ManualWindow(Func<string> readStatus)
        {
            this.readStatus = readStatus;
            Text = "Manual · X3PLAYERBOX";
            ClientSize = new Size(795, 495);
            MinimumSize = new Size(700, 460);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 10);
            layout.Padding = new Padding(20, 16, 20, 14);
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 206));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            Controls.Add(layout);

            topics.Dock = DockStyle.Fill;
            topics.Margin = new Padding(0, 0, 14, 0);
            topics.BackColor = Theme.Panel;
            topics.ForeColor = Theme.Text;
            topics.IntegralHeight = false;
            topics.DrawMode = DrawMode.OwnerDrawFixed;
            topics.ItemHeight = 24;
            topics.DrawItem += DrawTopic;
            topics.AccessibleName = "Tópicos de ajuda";
            topics.Items.AddRange(HelpGuide.Topics);
            layout.Controls.Add(topics, 0, 0);
            layout.SetRowSpan(topics, 3);

            heading.Margin = new Padding(0, 5, 0, 0);
            layout.Controls.Add(heading, 1, 0);
            article.Dock = DockStyle.Fill;
            article.Margin = new Padding(0);
            article.Multiline = true;
            article.ReadOnly = true;
            article.ScrollBars = ScrollBars.Vertical;
            article.BackColor = Theme.Panel;
            article.ForeColor = Theme.Text;
            article.AccessibleName = "Instruções do tópico";
            layout.Controls.Add(article, 1, 1);
            links.Dock = DockStyle.Fill;
            links.WrapContents = true;
            links.Margin = new Padding(0, 6, 0, 0);
            layout.Controls.Add(links, 1, 2);
            topics.SelectedIndexChanged += delegate { RenderTopic(); };
        }

        public void ShowPage(string section)
        {
            var topic = HelpGuide.Topics.FirstOrDefault(item => item.Id == section) ?? HelpGuide.Topics[0];
            if (topics.SelectedItem == topic)
                RenderTopic();
            else
                topics.SelectedItem = topic;
            ActiveControl = topics;
        }

        private void DrawTopic(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0)
                return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var fill = new SolidBrush(selected ? Theme.Selection : Theme.Panel))
                e.Graphics.FillRectangle(fill, e.Bounds);
            var row = Rectangle.Inflate(e.Bounds, -7, 0);
            TextRenderer.DrawText(e.Graphics, topics.Items[e.Index].ToString(), Font, row, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            e.DrawFocusRectangle();
        }

        private void RenderTopic()
        {
            var topic = topics.SelectedItem as HelpTopic;
            if (topic == null)
                return;
            heading.Text = topic.Title;
            article.Text = topic.Body ?? readStatus();
            article.SelectionStart = 0;
            article.ScrollToCaret();
            while (links.Controls.Count > 0)
                links.Controls[0].Dispose();
            for (int index = 0; index < topic.Links.Length; index += 2)
            {
                string address = topic.Links[index + 1];
                var link = Theme.Button(topic.Links[index], topic.Links[index].Length > 16 ? 169 : 105);
                link.Margin = new Padding(0, 0, 6, 4);
                link.Click += delegate
                {
                    try { using (Process.Start(new ProcessStartInfo(address) { UseShellExecute = true })) { } }
                    catch (System.ComponentModel.Win32Exception ex) { MessageBox.Show(this, ex.Message, Text); }
                };
                links.Controls.Add(link);
            }
            layout.RowStyles[2].Height = topic.Links.Length == 0 ? 0 : topic.Links.Length >= 8 ? 78 : 43;
        }
    }
}
