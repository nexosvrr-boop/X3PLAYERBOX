using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace PlayParaXbox
{
    // A observação dura apenas enquanto a janela mede. Só os resultados agregados são exportados.
    internal sealed class SignalCheck
    {
        private XboxReport? first;
        private int extreme;
        internal bool Changed { get; private set; }
        internal int Samples { get; private set; }

        private static int AtLimit(short value,int axis)
        {
            return Math.Abs((int)value)>=31500 ? 1<<axis : 0;
        }

        internal void Observe(XboxReport sample)
        {
            int mask=AtLimit(sample.LX,0)|AtLimit(sample.LY,1)|AtLimit(sample.RX,2)|AtLimit(sample.RY,3);
            Samples++;
            if(!first.HasValue){ first=sample; extreme=mask; return; }
            var original=first.Value;
            extreme &= mask;
            Changed |= original.Buttons!=sample.Buttons || Math.Abs(original.LT-sample.LT)>=24 ||
                Math.Abs(original.RT-sample.RT)>=24 || Math.Abs(original.LX-sample.LX)>=6000 ||
                Math.Abs(original.LY-sample.LY)>=6000 || Math.Abs(original.RX-sample.RX)>=6000 ||
                Math.Abs(original.RY-sample.RY)>=6000;
        }

        internal string Axes
        {
            get
            {
                if(Samples<20)return "";
                string[] labels={"esquerdo X","esquerdo Y","direito X","direito Y"};
                return String.Join(", ",labels.Where((s,i)=>(extreme & (1<<i))!=0));
            }
        }
    }

    internal sealed class DeviceCheck
    {
        private readonly SignalCheck input=new SignalCheck(), windows=new SignalCheck();
        private readonly ControllerEntry row;
        private readonly bool compare;
        private bool disconnected;
        private int waiting;
        private readonly string type;

        internal DeviceCheck(ControllerEntry entry,bool active,bool xbox)
        {
            row=entry;
            var pad=row.Device;
            type=row.Direct ? (row.Phone?"Celular":"XInput direto") :
                !pad.Mapped?"Mapeamento pendente":pad.Customized?"Mapa personalizado":"Mapa automático";
            compare=!row.Direct && active && xbox && pad.Mapped && pad.Allowed;
        }

        internal void Sample(VirtualControllers output,WindowsSlots slots)
        {
            if(disconnected)return;
            XboxReport value;
            if(row.Direct)
            {
                if(!slots.Contains(row.Slot)){disconnected=true;return;}
                if(XInput.TryReadSlot(row.Slot,out value))windows.Observe(value);
                return;
            }
            var pad=row.Device;
            if(!pad.Connected || output.PlayerSlot(pad)!=row.Slot){disconnected=true;return;}
            if(!pad.Mapped)return;
            input.Observe(pad.ReadReport());
            if(compare && row.Slot>=0)
            {
                int blocked;
                if(output.TryReadSubmittedXbox(pad,out value,out blocked))waiting=blocked;
                if(XInput.TryReadSlot(row.Slot,out value))windows.Observe(value);
            }
        }

        internal static string Result(bool direct,bool compare,SignalCheck input,SignalCheck windows)
        {
            if(direct)
                return windows.Changed ? "Atividade recebida pelo Windows." :
                    windows.Samples==0 ? "Vaga XInput indisponível. Confira a conexão." : "Sem mudança no Windows. Repita pressionando um botão.";
            if(!input.Changed)return "Sem mudança na entrada mapeada. Repita pressionando Cruz e movendo um analógico.";
            if(!compare)return "Entrada mapeada com atividade. Sem comparação XInput neste modo ou com a emulação desligada.";
            if(windows.Changed)return "Atividade na entrada e no Windows. Confira cada botão em Testar controle.";
            return windows.Samples==0 ? "Entrada com atividade, sem vaga XInput acessível. Confira a saída e os drivers." :
                "Entrada com atividade, sem mudança no Windows. Repita em Testar controle antes de abrir o jogo.";
        }

        internal string Summary(int index)
        {
            string line="Controle "+index+"  ·  "+type+(row.Slot>=0 ? "  ·  Jogador "+(row.Slot+1) : "")+"\r\n";
            if(disconnected)return line+"A conexão ou a vaga mudou. Inicie outra medição.";
            if(!row.Direct && !row.Device.Mapped)return line+"Escolha Configurar botões para preparar o mapeamento.";
            line+=Result(row.Direct,compare,input,windows);
            var axes=(row.Direct?windows:input).Axes;
            if(!String.IsNullOrEmpty(axes))line+="\r\nEixo no limite durante a medição ("+axes+"). Solte e repita antes de calibrar.";
            if(waiting!=0)line+="\r\nAguardando centro do analógico "+((waiting & 3)==0?"direito":(waiting & 12)==0?"esquerdo":"esquerdo e direito")+".";
            return line;
        }
    }

    internal sealed partial class MainWindow
    {
        private Func<bool,string> ObserveDevices()
        {
            var checks=Players().Select(p=>new DeviceCheck(p,output.Active,!DirectMode && !DualShockMode)).ToArray();
            if(checks.Length==0)return null;
            return delegate(bool complete) {
                foreach(var check in checks)check.Sample(output,windowsSlots);
                if(!complete)return null;
                return String.Join("\r\n\r\n",checks.Select((c,i)=>c.Summary(i+1)));
            };
        }

        private string ReportSummary()
        {
            // Não reutilize mensagens de exceções nem descrições de dispositivos. Elas podem conter caminhos e identificadores.
            var report=new StringBuilder();
            report.AppendLine("X3PLAYERBOX "+SignedRelease.Current.ToString(3)+"  ·  Windows x64  ·  .NET Framework "+SetupCheck.Framework());
            report.AppendLine(ModeName+"  ·  "+(DirectMode?"Entrada direta":output.Active?"Emulação ativa":"Emulação desligada"));
            var devices=Players();
            int mapped=devices.Count(p=>!p.Direct && p.Device.Mapped && p.Device.Allowed);
            report.AppendLine("Controles listados "+devices.Length+"  ·  Saídas prontas "+output.ReadyCount+
                "  ·  Vagas XInput "+output.Occupied+"/4  ·  Ocultos pelo HidHide "+visibility.HiddenCount);
            if(devices.Length==0)report.AppendLine("Conecte um controle e clique em Atualizar. Para PS3, teste um cabo de dados.");
            if(devices.Any(p=>!p.Direct && !p.Device.Mapped))report.AppendLine("Há um controle sem mapa. Abra Configurar botões.");
            if(devices.Any(p=>!p.Direct && !p.Device.Allowed))report.AppendLine("Conversão desmarcada para pelo menos um controle.");
            if(output.Active && !DualShockMode && output.Occupied>=XInput.PlayerLimit && mapped>output.ReadyCount)
                report.AppendLine("As quatro vagas XInput estão ocupadas. Libere uma vaga para outra saída.");
            if(output.Active && output.ReadyCount>0 && visibility.HiddenCount<output.ReadyCount)
                report.AppendLine("Possível entrada dupla. Se o jogo exibir dois controles, confira Evitar controles duplicados e HidHide.");
            if(output.Error!=null || visibility.Error!=null)report.AppendLine("Há um aviso de saída ou ocultação. Consulte a aba Controles.");
            if(output.Reconnecting>0)report.AppendLine("Reconexão em andamento. Aguarde antes de testar.");
            var inventory=driversPage.CurrentInventory;
            report.AppendLine();
            if(inventory==null)report.AppendLine("Sem leitura dos drivers. Abra Drivers e clique em Verificar drivers.");
            else
            {
                report.AppendLine("Última verificação de drivers");
                foreach(var driver in inventory.Items)
                    report.AppendLine(driver.Package.Title+"  ·  "+driver.State+(driver.Installed==null?"":"  ·  "+driver.Installed));
                foreach(var result in inventory.Diagnostics())report.AppendLine(result);
            }
            return report.ToString().TrimEnd();
        }
    }

    internal sealed class DiagnosticWindow : StudioWindow
    {
        private readonly Timer sample=new Timer{Interval=40};
        private readonly Stopwatch elapsed=new Stopwatch();
        private readonly TextBox summary;
        private readonly Label status;
        private readonly Button start,save,refresh;
        private readonly Func<Func<bool,string>> begin;
        private readonly Func<string> overview;
        private Func<bool,string> observe;
        private string result="";

        internal DiagnosticWindow(Func<Func<bool,string>> create,Func<string> snapshot) : base("Diagnóstico dos controles",735,545)
        {
            begin=create; overview=snapshot;
            LabelAt("Durante 10 segundos, aperte e solte Cruz e mova o analógico de cada controle. Para conferir se um eixo fica no limite, repita com os analógicos soltos.",24,58,683,54);
            status=LabelAt("Pronto para medir",24,116,680,30,11,Theme.Accent);
            summary=Place(new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Theme.Panel,
                ForeColor=Theme.Text,BorderStyle=BorderStyle.FixedSingle,AccessibleName="Relatório local"},24,153,687,269);
            LabelAt("O TXT contém somente o texto acima. Nenhum relatório é enviado pela internet.",24,430,682,35,9);
            start=ActionAt("Iniciar medição",24,482,187,Measure,true);
            refresh=ActionAt("Atualizar",223,482,127,delegate { result=""; ShowResult();status.Text="Resumo atualizado"; });
            save=ActionAt("Exportar TXT",362,482,165,Export);
            CancelButton=ActionAt("Fechar",588,482,123,Close);
            sample.Tick+=delegate { Sample(); };
            Disposed+=delegate { sample.Dispose(); };
            ShowResult();
        }

        private void ShowResult()
        {
            summary.Text=(result.Length==0?"":result+"\r\n\r\n")+overview();
            summary.Select(0,0);
            summary.ScrollToCaret();
        }

        private void Measure()
        {
            if(sample.Enabled){ Finish("Medição interrompida",true);return; }
            observe=begin();
            if(observe==null){result="";status.Text="Conecte um controle antes de medir.";ShowResult();return;}
            observe(false);
            result="";
            ShowResult();
            start.Text="Interromper";
            refresh.Enabled=save.Enabled=false;
            elapsed.Restart();
            status.Text="Medindo  ·  10 s";
            sample.Start();
        }

        private void Sample()
        {
            var seconds=10-(int)elapsed.Elapsed.TotalSeconds;
            result=observe(seconds<=0) ?? "";
            if(seconds<=0)Finish("Medição concluída",false);
            else status.Text="Medindo  ·  "+seconds+" s";
        }

        private void Finish(string text,bool cancelled)
        {
            sample.Stop(); elapsed.Stop(); observe=null;
            if(cancelled)result="";
            status.Text=text;
            start.Text="Iniciar medição";
            refresh.Enabled=save.Enabled=true;
            ShowResult();
        }

        private void Export()
        {
            using(var dialog=new SaveFileDialog{Title="Salvar diagnóstico local",Filter="Texto (*.txt)|*.txt",
                DefaultExt="txt",FileName="X3PLAYERBOX-diagnostico.txt",OverwritePrompt=true})
            {
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                File.WriteAllText(dialog.FileName,summary.Text,new UTF8Encoding(true));
                status.Text="Relatório salvo neste computador";
            }
        }
    }
}
