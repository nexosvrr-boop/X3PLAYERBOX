using System;
using System.IO;
using System.Windows.Forms;

namespace PlayParaXbox
{
    // Estes atalhos reutilizam os mesmos comandos da janela principal.
    internal enum CenterAction { None, Start, Drivers, Controls, Test, Diagnose, Theme, Player,
        Preferences, Games, Art, Phone, Voice, Backup, Updates, Help, About }

    internal sealed class SettingsCenter : StudioWindow
    {
        internal CenterAction Choice { get; private set; }
        internal SettingsCenter() : base("Central de configurações", 718, 514)
        {
            LabelAt("Escolha uma área para abrir suas opções.",24,56,665,27);
            Group(97,"CONTROLES","Jogadores e ajustes",CenterAction.Player,"Drivers",CenterAction.Drivers,"Diagnóstico",CenterAction.Diagnose);
            Group(181,"JOGOS E APARÊNCIA","Interface",CenterAction.Theme,"Biblioteca",CenterAction.Games,"Modo Console e sons",CenterAction.Preferences);
            Group(265,"CONEXÕES E ASSISTÊNCIA","Celular",CenterAction.Phone,"Capas e SteamGridDB",CenterAction.Art,"Runna",CenterAction.Voice);
            Group(349,"SISTEMA","Backup e perfis",CenterAction.Backup,"Atualizações",CenterAction.Updates,"Sobre e privacidade",CenterAction.About);
            Link("Primeiros passos",24,451,181,CenterAction.Start);
            Link("Manual",216,451,126,CenterAction.Help);
            CancelButton=ActionAt("Fechar",560,451,134,Close,true);
        }

        private void Link(string label,int x,int y,int w,CenterAction action)
        {
            ActionAt(label,x,y,w,delegate { Choice=action; Close(); });
        }
        private void Group(int y,string name,string a,CenterAction first,string b,CenterAction second,string c,CenterAction third)
        {
            LabelAt(name,24,y,660,22,9,Theme.Accent);
            Link(a,24,y+26,216,first);
            Link(b,251,y+26,216,second);
            Link(c,478,y+26,216,third);
        }
    }

    internal sealed class SetupWindow : StudioWindow
    {
        internal CenterAction Choice { get; private set; }
        private readonly Label drivers, devices;
        private readonly Timer timer=new Timer {Interval=550};

        internal SetupWindow(Func<string> components,Func<string> sources) : base("Primeiros passos",712,493)
        {
            LabelAt("Configure só o que precisar. Para voltar, abra Opções → Primeiros passos.",24,56,664,34);
            LabelAt("01   Confira os componentes",24,106,475,30,13,Theme.Accent);
            drivers=LabelAt("",24,139,469,55);
            Go("Ver drivers",508,122,180,CenterAction.Drivers);
            LabelAt("02   Conecte o controle",24,205,475,30,13,Theme.Accent);
            devices=LabelAt("",24,236,470,60);
            Go("Ver controles",508,225,180,CenterAction.Controls);
            LabelAt("03   Teste antes de jogar",24,303,475,30,13,Theme.Accent);
            LabelAt("Em Controles, escolha Xbox 360 e ative a emulação. No teste ao vivo, pressione Cruz para conferir o A com o mapa padrão.",24,334,468,68);
            Go("Testar controle",508,327,180,CenterAction.Test);
            Go("Personalizar interface",24,432,201,CenterAction.Theme);
            CancelButton=ActionAt("Pular",407,432,115,Close);
            Go("Ir para controles",532,432,156,CenterAction.Controls,true);
            Action refresh=delegate { drivers.Text=components();devices.Text=sources(); };
            refresh();
            timer.Tick+=delegate { refresh(); };
            Shown+=delegate { timer.Start(); };
            Disposed+=delegate { timer.Dispose(); };
        }

        private void Go(string title,int x,int y,int width,CenterAction target,bool accent=false)
        {
            ActionAt(title,x,y,width,delegate {Choice=target;Close();},accent);
        }
    }

    internal sealed partial class MainWindow
    {
        private string SetupComponents()
        {
            var inventory=driversPage.CurrentInventory;
            var driver=ModernMode ? DriverPackage.Usb : DriverPackage.Bus;
            string state=DirectMode ? "Entrada direta selecionada." : inventory==null ?
                "Consulte os componentes em Drivers." : driver.Title+" · "+inventory[driver].State+".";
            return "Windows x64  ·  .NET Framework "+SetupCheck.Framework()+"\r\n"+state;
        }

        private string SetupDevices()
        {
            int n=Players().Length;
            return (n==0 ? "Aguardando controle." : n==1 ? "1 controle listado." : n+" controles listados.")+
                "\r\nUse cabo de dados no PS3 ou adaptador USB no PS2.";
        }

        private void OpenCenter(CenterAction action)
        {
            if(IsDisposed || Disposing || driversPage.Installing)return;
            if(action==CenterAction.None)
            {
                using(var center=new SettingsCenter())
                {
                    center.ShowDialog(this);
                    action=center.Choice;
                }
            }
            if(action==CenterAction.Start)
            {
                using(var setup=new SetupWindow(SetupComponents,SetupDevices))
                {
                    setup.ShowDialog(this);
                    action=setup.Choice;
                }
            }
            if(IsDisposed || Disposing)return;
            switch(action)
            {
                case CenterAction.Drivers: ShowDrivers();break;
                case CenterAction.Controls: ShowGamesPage(false);break;
                case CenterAction.Test:
                    ShowGamesPage(false);
                    UpdateRows();
                    if(quickTest.Enabled) TestSelectedControl();
                    else MessageBox.Show(this,"Conecte e selecione um controle e conclua a calibração antes do teste.","Testar controle");
                    break;
                case CenterAction.Player: EditPlayer();break;
                case CenterAction.Diagnose:
                    if(mappingOpen || calibrating!=null)
                    {
                        MessageBox.Show(this,"Termine a calibração ou o mapeamento para iniciar o diagnóstico.",Text);
                        return;
                    }
                    driversPage.Visit();
                    using(var diagnostic=new DiagnosticWindow(ObserveDevices,ReportSummary)) diagnostic.ShowDialog(this);
                    break;
                case CenterAction.Theme: ChooseAppearance();break;
                case CenterAction.Games: ShowGamesPage(true);break;
                case CenterAction.Preferences: PlayPreferences();break;
                case CenterAction.Phone: phoneTab.PerformClick();break;
                case CenterAction.Art: using(var grid=new GridPreferences())grid.ShowDialog(this);break;
                case CenterAction.Backup: backupButton.PerformClick();break;
                case CenterAction.Voice:
                    EnsureRunna();
                    if(!runnaOverlay.Visible)runnaOverlay.OpenOverlay();
                    else runnaOverlay.ShowQuestions();
                    break;
                case CenterAction.Help: ShowManual("inicio");break;
                case CenterAction.Updates: Updates();break;
                case CenterAction.About:
                    // O painel é informativo e nunca altera o consentimento das opções.
                    MessageBox.Show(this,"X3PLAYERBOX "+SignedRelease.Current.ToString(3)+"   ·   Windows x64\r\nCódigo próprio sob licença MIT.\r\n\r\n"+
                        "O diagnóstico fica no PC. Você escolhe se quer salvar o texto e com quem compartilhá-lo.\r\n\r\n"+
                        "A busca de capas envia o nome pesquisado ao SteamGridDB. A Central de Drivers e o atualizador podem fazer consultas conforme suas preferências. Ative o celular somente em uma rede de confiança.",
                        "Sobre e privacidade",MessageBoxButtons.OK,MessageBoxIcon.Information);
                    break;
            }
        }
    }

    internal static class SetupCheck
    {
        internal static string Framework()
        {
            try
            {
                object release=Microsoft.Win32.Registry.GetValue(
                    @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full","Release",null);
                return Framework(release is int ? (int)release : 0);
            }
            catch(UnauthorizedAccessException){return "indisponível";}
            catch(System.Security.SecurityException){return "indisponível";}
            catch(IOException){return "indisponível";}
        }

        internal static string Framework(int release)
        {
            if(release>=533320)return "4.8.1 ou superior";
            if(release>=528040)return "4.8";
            return release==0 ? "versão não identificada" : "atualize para 4.8";
        }
    }
}
