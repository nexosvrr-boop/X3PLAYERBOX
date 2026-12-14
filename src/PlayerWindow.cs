using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Widget = System.Windows.Forms.Control;

namespace PlayParaXbox
{
    internal class StudioWindow : Form
    {
        internal StudioWindow(string title,int width,int height)
        {
            Text = "X3PLAYERBOX   /   "+title;
            Font = new Font("Segoe UI",10);
            BackColor=Theme.Background; ForeColor=Theme.Text;
            AutoScaleMode=AutoScaleMode.None;
            AutoScroll=true; StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=MinimizeBox=false; ShowInTaskbar=false;
            ClientSize=new Size(width,height);
            LabelAt(title,24,15,width-48,40,18,Theme.Text);
        }
        protected T Place<T>(T c,int x,int y,int w,int h) where T:Widget
        {
            c.SetBounds(x,y,w,h); Controls.Add(c); return c;
        }
        protected Label LabelAt(string value,int x,int y,int w,int h=28,float size=10,Color color=default(Color))
        {
            var label=Theme.Label(value,size,color.IsEmpty?Theme.Muted:color);
            label.AutoSize=false; label.TextAlign=ContentAlignment.MiddleLeft; label.UseMnemonic=false;
            return Place(label,x,y,w,h);
        }
        protected Button ActionAt(string name,int x,int y,int width,Action act,bool accent=false)
        {
            var button=Place(Theme.Button(name,width,accent),x,y,width,36);
            button.Paint+=delegate(object sender,PaintEventArgs e) {
                if(button.Enabled)return;
                var area=Rectangle.Inflate(button.ClientRectangle,-2,-2);
                using(var fill=new SolidBrush(Theme.Panel)) e.Graphics.FillRectangle(fill,area);
                TextRenderer.DrawText(e.Graphics,button.Text,button.Font,area,Theme.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
            };
            button.Click+=delegate { try { act(); } catch(Exception ex){ Warn(ex.GetBaseException().Message); } };
            return button;
        }
        protected void Warn(string msg) { MessageBox.Show(this,msg,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        protected CheckBox Option(string label,bool value,int x,int y,int width)
        {
            var check=Place(new CheckBox { Text=label,Checked=value,ForeColor=Theme.Text },x,y,width,28);
            check.Paint+=delegate(object sender,PaintEventArgs e){
                if(check.Enabled)return;
                var area=new Rectangle(18,0,check.Width-18,check.Height);
                using(var fill=new SolidBrush(BackColor)) e.Graphics.FillRectangle(fill,area);
                TextRenderer.DrawText(e.Graphics,check.Text,check.Font,area,Theme.Muted,
                    TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
            };
            return check;
        }
        protected TextBox Field(string value,int x,int y,int width,int limit=255)
        {
            return Place(new TextBox {Text=value,MaxLength=limit,ForeColor=Theme.Text,BackColor=Theme.Panel,BorderStyle=BorderStyle.FixedSingle},x,y,width,28);
        }
        protected ComboBox Picker(int x,int y,int width,int index,params string[] options)
        {
            var box=Place(new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=Theme.Panel,ForeColor=Theme.Text },x,y,width,28);
            box.Items.AddRange(options); box.SelectedIndex=index;
            return box;
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key)
        {
            if(key==Keys.Escape && Enabled && !Controls.OfType<ComboBox>().Any(c=>c.DroppedDown)) { Close(); return true; }
            return base.ProcessCmdKey(ref msg,key);
        }
    }

    internal static class PadHardware
    {
        [DllImport("xinput1_4.dll")] private static extern uint XInputSetState(uint slot, ref uint motors);
        [DllImport("xinput1_4.dll")] private static extern uint XInputGetBatteryInformation(uint slot,byte device,out ushort info);
        internal static bool Identify(ControllerEntry row,int gain)
        {
            if(!row.Direct) return row.Device.Identify(gain);
            uint motors=0x60406040;
            if(XInputSetState((uint)row.Slot,ref motors)!=0) return false;
            var stop=new Timer { Interval=350 };
            stop.Tick+=delegate { stop.Stop(); stop.Dispose(); uint zero=0; XInputSetState((uint)row.Slot,ref zero); };
            stop.Start();
            return true;
        }
        internal static string Battery(ControllerEntry row)
        {
            if(row.Phone) return "Wi-Fi";
            if(!row.Direct) return row.Device.Battery();
            ushort info;
            if(XInputGetBatteryInformation((uint)row.Slot,0,out info)!=0) return "Sem leitura";
            int type=info&255, level=info>>8;
            return type==1?"Com fio":type==0 || type==255 || level>3?"Sem leitura":
                new[]{"Vazia","Baixa","Média","Cheia"}[level];
        }
    }

    internal sealed class PlayerWindow : StudioWindow
    {
        private readonly PadOptions edit;
        private readonly CheckBox active;
        private readonly CheckBox[] invert=new CheckBox[4];
        private readonly TrackBar[] sliders=new TrackBar[7];
        private readonly Panel scope;
        private readonly ControllerEntry row;
        private readonly bool tune;
        private readonly TextBox nickname;
        private readonly ComboBox color;
        internal PlayerWindow(ControllerEntry entry, PlayData data, bool converted) : base("Jogador e resposta do controle",744,589)
        {
            row=entry;
            string key=PadOptions.EntryKey(row);
            edit=(data.Pad(key) ?? new PadOptions {Key=key}).Copy();
            tune=!row.Direct && !row.Device.AlreadyVirtual;
            LabelAt(row.Direct ? "Vaga "+(row.Slot+1)+" do Windows   ·   apelido salvo por vaga" : row.Device.Name,24,53,692);
            LabelAt("Apelido",24,90,66); nickname=Field(edit.Name,92,92,179,22);
            color=Picker(282,92,148,edit.ColorIndex+1,"Cor padrão","Azul","Vermelho","Verde","Amarelo","Roxo","Laranja");
            color.SelectedIndexChanged+=delegate { Tint(); }; Tint();
            var message=LabelAt(PadHardware.Battery(row),24,125,690);
            ActionAt("Identificar controle",460,86,257,delegate {
                int strength=tune && active.Checked ? sliders[6].Value : 100;
                message.Text=PadHardware.Identify(row,strength)?"Pulso solicitado. A vibração depende do controle e do driver.":"Vibração desativada ou indisponível.";
            });
            active=Option("Ativar ajustes individuais",edit.Enabled,24,159,238);
            active.Enabled=tune;
            LabelAt(!tune?"O ganho só se aplica aos controles convertidos pelo X3.":converted?"A prévia mostra o resultado antes de salvar.":"Ajustes aplicados na conversão pelo X3.",268,156,450,34,9.5f);
            int[] initial={edit.Left,edit.Right,edit.ZoneL,edit.ZoneR,edit.TriggerL,edit.TriggerR,edit.Vibration};
            string[] labels={"Analógico esquerdo","Analógico direito","Zona esquerda","Zona direita","Gatilho LT","Gatilho RT","Vibração"};
            for(int i=0;i<7;i++)
            {
                int n=i,y=200+i*36;
                bool zone=i==2||i==3;
                LabelAt(labels[i],24,y,153,30);
                var slider=sliders[i]=Place(new TrackBar {AutoSize=false, TickStyle=TickStyle.None, Minimum=zone?-1:i==6?0:25,
                    Maximum=zone?45:i==6?100:200, Value=initial[i],AccessibleName=labels[i]},175,y,205,30);
                var amount=LabelAt("",380,y,64,28,10,Theme.Accent);
                Action update=delegate{amount.Text=sliders[n].Value<0?"Auto":sliders[n].Value+"%";};
                slider.ValueChanged+=delegate { update(); }; update();
            }
            scope=Place(new Panel {BackColor=Theme.Panel},450,202,267,158);
            scope.Paint+=Plot;
            bool[] flips={edit.InvertLX,edit.InvertLY,edit.InvertRX,edit.InvertRY};
            for(int i=0;i<4;i++) invert[i]=Option("Inverter "+new[]{"LX","LY","RX","RY"}[i],flips[i],454+i%2*134,370+i/2*36,130);
            active.CheckedChanged+=delegate { EnableFields(); }; EnableFields();
            LabelAt("Auto usa a calibração salva. Restaurar redefine somente estes ajustes, o apelido e a cor.",24,460,698,48,9.5f);
            ActionAt("Restaurar padrão",24,527,173,delegate {
                nickname.Clear(); color.SelectedIndex=0; active.Checked=false;
                for(int i=0;i<7;i++) sliders[i].Value=i==2||i==3?-1:100;
                foreach(var c in invert) c.Checked=false;
            });
            ActionAt("Cancelar",448,527,117,Close);
            ActionAt("Salvar",577,527,140,delegate {
                ReadFields(); data.SetPad(edit);
                if(tune) row.Device.Tuning=edit;
                DialogResult=DialogResult.OK;
            },true);
            var timer=new Timer {Interval=45};
            timer.Tick+=delegate {scope.Invalidate();};
            Shown+=delegate { timer.Start(); };
            Disposed+=delegate { timer.Dispose(); };
        }
        private void Tint() { color.ForeColor=color.SelectedIndex>0?PadOptions.Palette[color.SelectedIndex-1]:Theme.Text; }
        private void EnableFields()
        {
            foreach(var s in sliders) s.Enabled=tune && active.Checked;
            foreach(var c in invert) c.Enabled=tune && active.Checked;
        }
        private void ReadFields()
        {
            edit.Enabled=active.Checked && tune; edit.Name=nickname.Text.Trim(); edit.ColorIndex=color.SelectedIndex-1;
            edit.Left=sliders[0].Value; edit.Right=sliders[1].Value; edit.ZoneL=sliders[2].Value; edit.ZoneR=sliders[3].Value;
            edit.TriggerL=sliders[4].Value; edit.TriggerR=sliders[5].Value; edit.Vibration=sliders[6].Value;
            edit.InvertLX=invert[0].Checked; edit.InvertLY=invert[1].Checked; edit.InvertRX=invert[2].Checked; edit.InvertRY=invert[3].Checked;
        }
        private void Plot(object sender,PaintEventArgs args)
        {
            ReadFields();
            var r=new XboxReport();
            if(row.Direct) XInput.TryReadSlot(row.Slot,out r);
            else if(row.Device.Connected && row.Device.Mapped)
            {
                r=row.Device.ReadCurrentReport(true);
                edit.Apply(ref r,row.Device.Calibration);
            }
            var g=args.Graphics;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            for(int i=0;i<2;i++)
            {
                int x=69+129*i, y=66;
                int zone=edit.Enabled?(i==0?edit.ZoneL:edit.ZoneR):-1;
                var cal=row.Direct||row.Device.Calibration==null?null:row.Device.Calibration.GetAxis(i*2);
                int radius=zone<0?(cal==null?AxisCalibration.DefaultDeadZone:cal.DeadZone)*50/32767:zone/2;
                using(var edge=new Pen(Theme.Border))
                using(var dot=new SolidBrush(Theme.Accent))
                using(var fill=new SolidBrush(Theme.Selection))
                {
                    g.DrawEllipse(edge,x-50,y-50,100,100);
                    g.DrawLine(edge,x-50,y,x+50,y); g.DrawLine(edge,x,y-50,x,y+50);
                    if(tune && radius>0) g.FillEllipse(fill,x-radius,y-radius,2*radius,2*radius);
                    g.FillEllipse(dot,x-5+(i==0?r.LX:r.RX)*50/32767,y-5-(i==0?r.LY:r.RY)*50/32767,10,10);
                    TextRenderer.DrawText(g,(i==0?"LT  ":"RT  ")+(i==0?r.LT:r.RT)*100/255+"%",Font,new Point(x-30,122),Theme.Text);
                }
            }
        }
    }
}
