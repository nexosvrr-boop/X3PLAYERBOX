using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using WinControl = System.Windows.Forms.Control;

namespace PlayParaXbox
{
    internal sealed class AppearanceDialog : Form
    {
        public InterfaceStyle Selected { get; private set; }
        private readonly Action<InterfaceStyle> preview;
        private readonly InterfaceStyle palette;
        private readonly Button[] themes=new Button[5];
        private readonly Button[] swatches=new Button[7];
        private readonly Button[] backgrounds=new Button[5];
        private readonly Button baseColor;
        private readonly TrackBar strength;
        private readonly CheckBox splash,animation;
        private readonly Label percentage,notice,accentCode;
        private readonly AppearancePreview example;
        private readonly Timer changes=new Timer { Interval=115 };
        private readonly Color[] colors = { Color.Empty, InterfaceStyle.Rgb(0xBA9AFF), InterfaceStyle.Rgb(0x79BEFF),
            InterfaceStyle.Rgb(0x5CE4CE), InterfaceStyle.Rgb(0xA3E679), InterfaceStyle.Rgb(0xFFBF73), InterfaceStyle.Rgb(0xFF93C5) };
        private readonly string[] names = { "Cor do tema", "Lavanda", "Azul", "Turquesa", "Lima", "Âmbar", "Rosa" };
        private InterfaceStyle basis;
        private Wall wall;
        private Color tint,ground;
        private byte[] photo;
        private bool updating;

        public AppearanceDialog(InterfaceStyle current, Action<InterfaceStyle> preview)
        {
            this.preview=preview;
            palette=current;
            Text = "Personalizar interface · X3PLAYERBOX";
            Font = new Font("Segoe UI",10f);
            BackColor = current.Background;
            ForeColor = current.Text;
            ClientSize = new Size(838,537);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScroll=true;
            Paint+=delegate(object sender,PaintEventArgs e) {
                float sx=example.Left/26f;
                BrandArt.Mark(e.Graphics,new RectangleF(26*sx,22*sx,49*sx,28*sx),palette.Accent);
                using(var pen=new Pen(palette.Border)) e.Graphics.DrawLine(pen,26*sx,464*sx,812*sx,464*sx);
            };
            LabelAt("Aparência",90,13,335,42,19,true);
            var demo=ButtonAt("Ver abertura",659,19,153);
            demo.Click+=delegate{
                UpdateDraft();
                using(var screen=new StartupScreen(Selected,null)) screen.ShowDialog(this);
            };

            for(int i=0;i<themes.Length;i++)
            {
                var style=InterfaceStyle.All[i];
                var button=themes[i]=ButtonAt(style.Name,26+i*159,75,150,45);
                button.Paint+=delegate(object sender,PaintEventArgs e){ DrawChoice(e.Graphics,button,style==basis,style.Name,style.Accent); };
                button.Click+=delegate {
                    basis=style; tint=ground=Color.Empty;
                    UpdateDraft();
                };
            }

            example=new AppearancePreview { BackColor=current.Panel,AccessibleName="Prévia do fundo e das cores" };
            Place(example,26,146,410,219);
            splash=Toggle("Mostrar tela de abertura",26,382,385);
            animation=Toggle("Animar transições",26,415,385);

            LabelAt("Cor de destaque",463,138,200,26,10,true);
            accentCode=LabelAt("",670,138,142,26,10,false);
            accentCode.TextAlign=ContentAlignment.MiddleRight;
            for(int i=0;i<colors.Length;i++)
            {
                int n=i;
                Button swatch=swatches[i]=ButtonAt("",463+i*42,173,35,35);
                swatch.AccessibleName=names[n];
                swatch.Paint+=delegate(object sender,PaintEventArgs e) {
                    Graphics g=e.Graphics;
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.Clear(palette.Background);
                    int w=Math.Min(swatch.Width,swatch.Height);
                    Color ink=n==0 ? basis.Accent : colors[n];
                    using(var fill=new SolidBrush(ink)) g.FillEllipse(fill,5,5,w-10,w-10);
                    if (n==0)
                        using(var fill=new SolidBrush(basis.Selection)) g.FillPie(fill,5,5,w-10,w-10,90,180);
                    if(tint==colors[n] || swatch.Focused)
                        using(var pen=new Pen(tint==colors[n] ? palette.Text : palette.Muted,1.7f)) g.DrawEllipse(pen,1,1,w-3,w-3);
                };
                swatch.Click+=delegate {tint=colors[n];UpdateDraft();};
            }
            var pick=ButtonAt("+",768,173,44,35);
            pick.AccessibleName="Escolher outra cor de destaque";
            pick.Click+=delegate { ChooseColor(true); };

            LabelAt("Cor de fundo",463,222,160,29,10,true);
            baseColor=ButtonAt("",662,220,150,32);
            baseColor.AccessibleName="Escolher cor de fundo";
            baseColor.Click+=delegate {ChooseColor(false);};

            LabelAt("Fundo",463,268,245,25,10,true);
            string[] labels={"Tema","Aurora","Ondas","Liso","Foto"};
            for(int i=0;i<labels.Length;i++)
            {
                Wall option=(Wall)i;
                var button=backgrounds[i]=ButtonAt(labels[i],463+i*71,298,65);
                button.Paint+=delegate(object sender,PaintEventArgs e){DrawChoice(e.Graphics,button,wall==option,button.Text,Color.Empty);};
                button.Click+=delegate
                {
                    if(option==Wall.Foto) { ChoosePhoto();return; }
                    wall=option; UpdateDraft();
                };
            }

            LabelAt("Intensidade",463,347,170,25,10,true);
            percentage=LabelAt("",716,347,96,25,10,false);
            percentage.TextAlign=ContentAlignment.MiddleRight;
            strength=new TrackBar { Minimum=0,Maximum=100,TickStyle=TickStyle.None,SmallChange=1,LargeChange=10,
                AutoSize=false,BackColor=palette.Background,AccessibleName="Intensidade do fundo" };
            Place(strength,455,376,364,32);
            notice=LabelAt("",463,409,351,42,9,false);
            strength.ValueChanged+=delegate{UpdateDraft();};

            var defaults=ButtonAt("Restaurar padrão",26,483,166);
            defaults.Click+=delegate { ReadStyle(InterfaceStyle.Default); UpdateDraft(); };
            var cancel=ButtonAt("Cancelar",558,483,116);
            cancel.DialogResult=DialogResult.Cancel;
            var apply=ButtonAt("Aplicar",685,483,127);
            apply.BackColor=palette.Accent;
            apply.ForeColor=palette.Background;
            apply.Click+=delegate { SendPreview(); DialogResult=DialogResult.OK; };
            AcceptButton=apply;
            CancelButton=cancel;
            changes.Tick+=delegate {SendPreview();};
            ReadStyle(current);
            UpdateDraft();
            changes.Stop();
            RefreshExample();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var area=Screen.FromControl(this).WorkingArea;
            if (Height>area.Height || Width>area.Width)
            {
                AutoScrollMinSize=ClientSize;
                Size=new Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));
                CenterToScreen();
            }
        }

        private void Place(WinControl control,int x,int y,int w,int h)
        {
            control.Bounds=new Rectangle(x,y,w,h);
            Controls.Add(control);
        }

        private Button ButtonAt(string name, int x,int y,int width,int height=36)
        {
            var button=Theme.Button(name,width);
            button.Margin=Padding.Empty;
            Place(button,x,y,width,height);
            return button;
        }

        private Label LabelAt(string title,int x,int y,int w,int h,int size,bool bold)
        {
            var label=Theme.Label(title,size,bold?palette.Text:palette.Muted);
            label.AutoSize=false;
            if (bold) label.Font=new Font("Segoe UI Semibold",size);
            label.TextAlign=ContentAlignment.MiddleLeft;
            Place(label,x,y,w,h);
            return label;
        }

        private CheckBox Toggle(string text,int x,int y,int width)
        {
            var check=new CheckBox{Text=text,ForeColor=palette.Text,AutoSize=false};
            check.CheckedChanged+=delegate {UpdateDraft();};
            Place(check,x,y,width,28);
            return check;
        }

        private void ReadStyle(InterfaceStyle style)
        {
            updating=true;
            basis=style.Basis;
            tint=style.Tint;
            ground=style.Ground;
            wall=style.Wallpaper;
            photo=style.Photo;
            strength.Value=style.Strength;
            animation.Checked=style.Animate;
            splash.Checked=style.Splash;
            updating=false;
        }

        private void DrawChoice(Graphics g, Button button, bool selected, string title, Color dot)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var rect=Rectangle.Inflate(button.ClientRectangle,-1,-1);
            g.Clear(palette.Background);
            bool over=button.ClientRectangle.Contains(button.PointToClient(Cursor.Position));
            using(var shape=SkinArt.Shape(rect,7))
            using(var bg=new SolidBrush(selected ? palette.Selection : over ? SkinArt.Blend(palette.Panel,palette.Accent,10) : palette.Panel))
            using(var line=new Pen(selected ? palette.Accent : button.Focused ? palette.Text : palette.Border,selected?2:1))
            {
                g.FillPath(bg,shape);g.DrawPath(line,shape);
            }
            if (!dot.IsEmpty)
            {
                using(var brush=new SolidBrush(dot))g.FillEllipse(brush,16,rect.Top+rect.Height/2-5,10,10);
                rect.X+=14;rect.Width-=14;
            }
            TextRenderer.DrawText(g,title,Font,rect,selected ? palette.Accent : palette.Text,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        }

        private void ChooseColor(bool light)
        {
            using (var dialog=new ColorDialog {Color=light?Selected.Accent:Selected.Background,FullOpen=true})
            {
                if (dialog.ShowDialog(this)!=DialogResult.OK) return;
                if (light) tint=InterfaceStyle.Readable(dialog.Color,true);
                else ground=InterfaceStyle.Readable(dialog.Color,false);
                UpdateDraft();
                if ((light?tint:ground).ToArgb()!=dialog.Color.ToArgb())
                    notice.Text="Ajustei a luminosidade para manter o texto legível.";
            }
        }

        private void ChoosePhoto()
        {
            using(var file=new OpenFileDialog {Title="Escolher fundo",Filter="Imagens PNG ou JPEG|*.png;*.jpg;*.jpeg",RestoreDirectory=true})
            {
                if(file.ShowDialog(this)!=DialogResult.OK) return;
                try
                {
                    photo=WallImage.Import(file.FileName);
                    wall=Wall.Foto;
                    UpdateDraft();
                }
                catch(Exception ex)
                {
                    if (!(ex is ArgumentException || ex is IOException || ex is InvalidDataException || ex is OutOfMemoryException ||
                        ex is UnauthorizedAccessException || ex is System.Runtime.InteropServices.ExternalException)) throw;
                    MessageBox.Show(this,ex is InvalidDataException ? ex.Message : "Não foi possível ler a imagem. Escolha outro PNG ou JPEG.",
                        Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }
            }
        }

        private void UpdateDraft()
        {
            if (updating) return;
            Selected=InterfaceStyle.Create(basis,tint,ground,wall,strength.Value,animation.Checked,splash.Checked,photo);
            baseColor.BackColor=Selected.Background;
            baseColor.ForeColor=Selected.Text;
            baseColor.Text=InterfaceStyle.Hex(Selected.Background);
            accentCode.Text=InterfaceStyle.Hex(Selected.Accent);
            strength.Enabled=wall!=Wall.Liso;
            percentage.Text=strength.Enabled ? strength.Value+"%" : "—";
            notice.Text=wall==Wall.Foto ? "A foto é copiada para o perfil e incluída no backup. Clique em Foto para trocar." :
                "Foto aceita PNG e JPEG de até 24 MB.";
            foreach(var button in themes.Concat(swatches).Concat(backgrounds)) button.Invalidate();
            changes.Stop();
            changes.Start();
        }

        private void SendPreview()
        {
            changes.Stop();
            RefreshExample();
            preview(Selected);
        }

        private void RefreshExample()
        {
            var s=Selected;
            var image=WallImage.Render(s,example.Size) ?? new Bitmap(example.Width,example.Height);
            using(var g=Graphics.FromImage(image))
            {
                if (s.Wallpaper==Wall.Liso) g.Clear(s.Background);
                float w=image.Width,h=image.Height;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                BrandArt.Wordmark(g,new RectangleF(w*.085f,h*.24f,w*.61f,h*.26f),s.Accent,s.Heading);
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using (var fill=new SolidBrush(s.Accent))
                using (var labels=new SolidBrush(s.Text))
                using (var active=new SolidBrush(s.Background))
                using (var center=new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center })
                using (var bar=SkinArt.Shape(new Rectangle((int)(w*.09),(int)(h*.635),(int)(w*.29),(int)(h*.17)),6))
                {
                    g.FillPath(fill,bar);
                    g.DrawString("Controles",Font,active,bar.GetBounds(),center);
                    g.DrawString("Jogos",Font,labels,new RectangleF(w*.40f,h*.635f,w*.2f,h*.17f),center);
                }
                using(var pen=new Pen(s.Border))g.DrawRectangle(pen,0,0,w-1,h-1);
            }
            example.SetImage(image, s.Motion);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) changes.Dispose();
            base.Dispose(disposing);
        }
    }

    // Only the small preview fades. The full window and its live controller readings stay interactive.
    internal sealed class AppearancePreview : WinControl
    {
        private const int Duration = 185;
        private readonly Timer frames = new Timer { Interval=16 };
        private readonly System.Diagnostics.Stopwatch elapsed = new System.Diagnostics.Stopwatch();
        private Bitmap previous, current;

        internal AppearancePreview()
        {
            DoubleBuffered=true;
            TabStop=false;
            frames.Tick+=delegate
            {
                if (elapsed.ElapsedMilliseconds>=Duration) Finish();
                Invalidate();
            };
        }

        internal void SetImage(Bitmap image, bool animate)
        {
            Finish();
            previous=current;
            current=image;
            if (animate && previous!=null && Visible)
            {
                elapsed.Restart();
                frames.Start();
            }
            else Finish();
            Invalidate();
        }

        private void Finish()
        {
            frames.Stop();
            elapsed.Reset();
            if (previous!=null) previous.Dispose();
            previous=null;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (current==null) return;
            if (previous==null) e.Graphics.DrawImage(current,ClientRectangle);
            else
            {
                e.Graphics.DrawImage(previous,ClientRectangle);
                float t=Math.Min(1f, elapsed.ElapsedMilliseconds/(float)Duration);
                using (var opacity=new System.Drawing.Imaging.ImageAttributes())
                {
                    opacity.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33=t*t*(3-2*t) });
                    e.Graphics.DrawImage(current,ClientRectangle,0,0,current.Width,current.Height,GraphicsUnit.Pixel,opacity);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Finish();
                frames.Dispose();
                if (current!=null) current.Dispose();
                current=null;
            }
            base.Dispose(disposing);
        }
    }
}
