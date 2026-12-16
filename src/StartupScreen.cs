using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PlayParaXbox
{
    // The splash has its own message loop so device discovery can stay on the main STA.
    internal sealed class LaunchProgress : IDisposable
    {
        private volatile int step;
        private readonly InterfaceStyle style;

        internal LaunchProgress(InterfaceStyle style, bool first)
        {
            this.style=style;
            if (!first || !style.Splash) return;
            var thread=new System.Threading.Thread(Display) { IsBackground=true, Name="X3 · Abertura" };
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
        }

        private void Display()
        {
            try
            {
                if (step>=4) return;
                using (var view=new StartupScreen(style,()=>step))
                    if (step<4) Application.Run(view);
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        internal void Devices() { step=1; }
        internal void Window() { step=2; }
        internal void Ready() { step=3; }
        public void Dispose() { step=4; }
    }

    internal sealed class StartupScreen : Form
    {
        private static readonly double[] targets = { .14, .42, .79, 1.0 };
        private static readonly string[] messages = { "Lendo preferências", "Preparando controles", "Carregando interface", "Tudo pronto" };
        private readonly Stopwatch clock = new Stopwatch();
        private readonly Timer frame = new Timer();
        private readonly Func<int> read;
        private readonly Bitmap canvas;
        private readonly InterfaceStyle style;
        private readonly bool motion;
        private readonly Font small=new Font("Segoe UI", 10f);
        private int index;
        private double fraction;

        internal StartupScreen(InterfaceStyle style, Func<int> read)
        {
            this.read=read;
            this.style=style;
            motion=style.Motion;
            AutoScaleMode=AutoScaleMode.None;
            DoubleBuffered=true;
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=read==null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
            ShowInTaskbar=false;
            Text=AccessibleName="Abrindo X3PLAYERBOX";
            ClientSize=new Size(660,336);
            BackColor=style.Background;
            canvas=new Bitmap(Width,Height);
            using (var g=Graphics.FromImage(canvas))
            {
                g.Clear(style.Background);
                BrandArt.Aurora(g,ClientRectangle,style.Accent,true);
                using(var shade=new LinearGradientBrush(ClientRectangle,Color.FromArgb(130,style.Background),Color.Transparent,0f))
                    g.FillRectangle(shade,ClientRectangle);
                using(var tag=new Font("Segoe UI Semibold",9f))
                using(var copy=new Font("Segoe UI",11f))
                using(var accent=new SolidBrush(style.Accent))
                using(var muted=new SolidBrush(style.Muted))
                {
                    g.FillEllipse(accent,42,42,7,7);
                    g.DrawString("WINDOWS    /    x64",tag,muted,56,36);
                    BrandArt.Wordmark(g,new Rectangle(40,111,349,68),style.Accent,style.Text);
                    g.DrawString("Controles de PlayStation no PC",copy,muted,40,188);
                }
                using(var pen=new Pen(Color.FromArgb(145,style.Border)))
                    g.DrawRectangle(pen,0,0,Width-1,Height-1);
            }
            frame.Interval=motion ? 22 : 65;
            frame.Tick+=delegate { RefreshProgress(); };
            MouseDown+=delegate { Close(); };
            KeyDown+=delegate(object sender,KeyEventArgs e) { if (e.KeyCode==Keys.Escape) Close(); };
            Shown+=delegate { clock.Start();frame.Start();RefreshProgress(); };
        }

        protected override bool ShowWithoutActivation { get { return read!=null; } }

        private void RefreshProgress()
        {
            long time=clock.ElapsedMilliseconds;
            int next=read==null ? (int)(time/620) : read();
            if (next>=4 || time>30000) { Close();return; }
            double target=targets[next];
            if (next==index && Math.Abs(fraction-target)<.001) return;
            index=next;
            fraction=motion ? fraction+(target-fraction)*.16 : target;
            Invalidate(new Rectangle(30,249,600,70));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.DrawImageUnscaled(canvas,0,0);
            var area=new Rectangle(40,256,580,25);
            TextRenderer.DrawText(g,messages[index],small,area,style.Text,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g,"v"+typeof(StartupScreen).Assembly.GetName().Version.ToString(3),small,area,style.Muted,
                TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
            var bar=new Rectangle(42,289,576,4);
            using(var fill=new SolidBrush(style.Border)) g.FillRectangle(fill,bar);
            using(var fill=new LinearGradientBrush(bar,style.Accent,BrandArt.Mint,0f))
                g.FillRectangle(fill,bar.X,bar.Y,(int)(bar.Width*fraction),bar.Height);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { frame.Dispose(); small.Dispose(); if (canvas!=null) canvas.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
