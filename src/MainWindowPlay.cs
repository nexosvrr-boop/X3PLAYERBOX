using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed partial class MainWindow
    {
        private readonly PlayData experience;
        private readonly Button playerOptions=Theme.Button("Jogador",92);
        private readonly Dictionary<int,PlaySession> running=new Dictionary<int,PlaySession>();
        private readonly Dictionary<string,PadNavigation> navigators=new Dictionary<string,PadNavigation>();
        private ConsoleWindow console;
        private PlayOverlay overlay;
        private long nextPlayPoll,nextNav,nextWrite;
        private readonly Dictionary<string,long> combo=new Dictionary<string,long>();
        private bool hotkey, launchedFromConsole;
        private const int PlayKey=0x5864;
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr handle);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle,out uint processId);
        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window,int id);

        internal void NotifyRelease(Version version)
        {
            personalize.Text="Opções •";
            personalize.AccessibleDescription="Versão "+version.ToString(3)+" disponível";
            newerVersion=version.ToString(3);
        }
        private string newerVersion;
        private void ShowOptions()
        {
            var menu=new ContextMenuStrip {BackColor=Theme.Panel,ForeColor=Theme.Text,Font=Font,ShowImageMargin=false,
                Padding=new Padding(4), RenderMode=ToolStripRenderMode.System};
            Action<string,Action> add=(text,click)=>{
                var item=menu.Items.Add(text);
                item.Padding=new Padding(9,6,9,6);
                item.Click+=delegate {click();};
            };
            add("Central de configurações",()=>OpenCenter(CenterAction.None));
            add("Primeiros passos",()=>OpenCenter(CenterAction.Start));
            add("Diagnóstico dos controles",()=>OpenCenter(CenterAction.Diagnose));
            menu.Items.Add(new ToolStripSeparator());
            add("Modo Console                       F11",OpenConsole);
            add("Preferências de jogo",PlayPreferences);
            add("Estatísticas e perfis",delegate{using(var window=new HistoryWindow(experience,running.Count>0)) window.ShowDialog(this);});
            add("Ajustes do jogador",EditPlayer);
            menu.Items.Add(new ToolStripSeparator());
            add("Personalizar interface",ChooseAppearance);
            add("Capas e SteamGridDB",delegate {using(var window=new GridPreferences()) window.ShowDialog(this);});
            add(newerVersion==null?"Atualizar e voltar de versão":"Nova versão "+newerVersion+" disponível",Updates);
            menu.Closed+=delegate {if(IsHandleCreated && !Disposing)BeginInvoke(new Action(menu.Dispose));};
            menu.Show(personalize,new Point(0,personalize.Height+3));
        }
        private void Updates()
        {
            using(var dialog=new UpdateWindow(experience.Folder,()=>DriverBlockReason() ?? (driversPage.Installing?"Aguarde o instalador.":null)))
                dialog.ShowDialog(this);
        }
        private void EditPlayer()
        {
            if(SelectedTab!=controlsTab) ShowGamesPage(false);
            var row=SelectedEntry;
            if(row==null || calibrating!=null){MessageBox.Show(this,"Selecione um controle e termine a calibração antes de ajustar o jogador.");return;}
            using(var window=new PlayerWindow(row,experience,!DirectMode))
                if(window.ShowDialog(this)==DialogResult.OK) UpdateRows();
        }
        private void PlayPreferences()
        {
            using(var window=new PlayPreferencesWindow(experience))
            {
                if(window.ShowDialog(this)!=DialogResult.OK)return;
                CheckHotkey();
                if(window.EnterConsole)OpenConsole();
            }
        }
        private void BrowseArt(GameEntry[] games)
        {
            if(IsDisposed||games.Length==0)return;
            if(String.IsNullOrWhiteSpace(GridSettings.Read().Token))
                using(var dialog=new GridPreferences())
                    if(dialog.ShowDialog(this)!=DialogResult.OK||String.IsNullOrWhiteSpace(GridSettings.Read().Token))return;
            using(var browser=new ArtWindow(gamesPage,games)) browser.ShowDialog(this);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key)
        {
            if(key==Keys.F11){OpenConsole();return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x0312 && m.WParam.ToInt32()==PlayKey){TogglePanel();return;}
            base.WndProc(ref m);
        }
        private void StartExperience()
        {
            if(experience.Error!=null)MessageBox.Show(this,experience.Error);
            if(experience.BootConsole && (ModifierKeys&Keys.Shift)==0) BeginInvoke(new Action(OpenConsole));
            UpdateWindow.StartCheck(this);
        }
        private void StopExperience()
        {
            if(hotkey)UnregisterHotKey(Handle,PlayKey);
            if(overlay!=null)overlay.Close();
            if(console!=null)console.Close();
            if(running.Count>0)SaveHistory(true);
        }
        private void OpenConsole()
        {
            if(driversPage.Installing||mappingOpen||calibrating!=null)return;
            ShowGamesPage(true);
            navigators.Clear();
            if(console==null || console.IsDisposed)
            {
                var window=console=new ConsoleWindow(gamesPage,experience);
                window.Bounds=Screen.FromControl(this).Bounds;
                window.FormClosed+=delegate {console=null;launchedFromConsole=false;navigators.Clear();ShowDesktopLibrary(false);};
                window.Show(this);
                window.Activate();
            }
            else console.ResumeLibrary();
        }
        private void ShowDesktopLibrary(bool runna)
        {
            if(Disposing||IsDisposed)return;
            if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
            ShowGamesPage(true);
            Activate();BringToFront();
            if(runna)
            {
                EnsureRunna();
                if(!runnaOverlay.Visible)runnaOverlay.OpenOverlay();
                else runnaOverlay.ShowQuestions();
            }
        }
        private void GameStarted(GameEntry game,int pid)
        {
            var session=new PlaySession { Profile=experience.Profile, Game=PlayData.Id(game.Path),Title=game.Name,Utc=DateTime.UtcNow.Ticks };
            running[pid]=session;
            if(console!=null && console.Visible) launchedFromConsole=true;
            navigators.Clear();combo.Clear();
            if(experience.Record){experience.History.Add(session);SaveHistory(true);}
            CheckHotkey();
        }
        private void CheckHotkey()
        {
            bool want=experience.Overlay && running.Count>0;
            if(!want && overlay!=null)overlay.Close();
            if(!want && hotkey){ UnregisterHotKey(Handle,PlayKey);hotkey=false; }
            if(want && !hotkey)
            {
                hotkey=RegisterHotKey(Handle,PlayKey,0x4003,(uint)Keys.F10);
                if(!hotkey && gamesPage!=null)gamesPage.PanelWarning();
            }
            combo.Clear();
        }
        private void SaveHistory(bool report)
        {
            if(!experience.Record)return;
            try {experience.Save();}
            catch(Exception ex) {if(report) MessageBox.Show(this,"Não foi possível salvar as estatísticas. "+ex.Message);}
        }
        private void RefreshGamesRunning(long now)
        {
            bool ended=false;
            foreach(var pair in running.ToArray())
            {
                DateTime end=DateTime.UtcNow;
                bool done=true;
                try
                {
                    using(var process=Process.GetProcessById(pair.Key))
                    {
                        done=process.HasExited;
                        if(done)end=process.ExitTime.ToUniversalTime();
                    }
                }
                catch(ArgumentException){} catch(InvalidOperationException){}
                catch(System.ComponentModel.Win32Exception){done=false;}
                pair.Value.Seconds=(int)Math.Max(0,(end.Ticks-pair.Value.Utc)/TimeSpan.TicksPerSecond);
                if(done){running.Remove(pair.Key);ended=true;}
            }
            if(ended || now>=nextWrite){nextWrite=now+60000;SaveHistory(ended);}
            if(running.Count==0)
            {
                CheckHotkey(); navigators.Clear();
                if(launchedFromConsole && console!=null){launchedFromConsole=false;console.ResumeLibrary();}
            }
        }
        private ControllerEntry[] Players()
        {
            return ControllerEntry.Combine(input.Devices.Where(p=>!p.AlreadyVirtual && p.Connected)
                .Select(p=>new ControllerEntry(p,output.PlayerSlot(p))),windowsSlots.Visible,phonePage.PhoneSlots);
        }
        private void TogglePanel()
        {
            if(!experience.Overlay||running.Count==0||!Enabled||driversPage.Installing)return;
            if(overlay!=null){overlay.Close();return;}
            var previous=GetForegroundWindow();
            uint foregroundProcess;
            GetWindowThreadProcessId(previous,out foregroundProcess);
            bool returnToGame=running.ContainsKey((int)foregroundProcess);
            navigators.Clear();
            var panel=overlay=new PlayOverlay(running.Values.OrderBy(s=>s.Utc).Last(),()=>Players().Select((p,i)=>{
                var opt=experience.Pad(PadOptions.EntryKey(p));
                return "J"+(p.Slot>=0?p.Slot+1:i+1)+"    "+(opt!=null && opt.Name!=""?opt.Name:p.Phone?"Celular":p.Direct?"Xbox":p.Device.Name)+"    ·    "+PadHardware.Battery(p);
            }).ToArray(),runna=>{
                if(console!=null)console.Hide();
                ShowDesktopLibrary(runna);
            });
            panel.FormClosed+=delegate {
                overlay=null;navigators.Clear();
                uint id;
                if(!panel.Switching && returnToGame && running.ContainsKey((int)foregroundProcess) &&
                    GetWindowThreadProcessId(previous,out id)!=0 && id==foregroundProcess)
                    SetForegroundWindow(previous);
            };
            if(WindowState==FormWindowState.Minimized)panel.Show();
            else panel.Show(this);
            panel.Activate();
        }
        private void PollExperience(long now)
        {
            if(running.Count!=0 && now>=nextPlayPoll){nextPlayPoll=now+600;RefreshGamesRunning(now);}
            if(experience.KeyboardOnly || now<nextNav || !Enabled)return;
            bool inConsole=console!=null && console.Visible && Form.ActiveForm==console;
            bool inPanel=overlay!=null && Form.ActiveForm==overlay;
            bool chord=experience.Overlay && running.Count>0;
            if(!inConsole&&!inPanel&&!chord)return;
            nextNav=now+24;
            var players=Players();
            foreach(var stale in combo.Keys.Where(k=>!players.Any(p=>p.Key==k)).ToArray())combo.Remove(stale);
            foreach(var p in players)
            {
                XboxReport r;
                if(p.Direct){if(!XInput.TryReadSlot(p.Slot,out r))continue;}
                else {if(!p.Device.Mapped)continue;r=p.Device.ReadReport();}
                if(chord && (r.Buttons&0x30)==0x30)
                {
                    long start;
                    if(!combo.TryGetValue(p.Key,out start))combo[p.Key]=now;
                    else if(start>=0 && now-start>=850){combo[p.Key]=-1;TogglePanel();return;}
                    continue;
                }
                combo.Remove(p.Key);
                if(!inConsole&&!inPanel)continue;
                PadNavigation nav;
                if(!navigators.TryGetValue(p.Key,out nav))navigators[p.Key]=nav=new PadNavigation();
                var key=nav.Step(r,now);
                if(key==Keys.None) continue;
                if(inPanel)overlay.Command(key);
                else console.Command(key);
                return;
            }
        }
    }

    internal sealed class PlayPreferencesWindow : StudioWindow
    {
        internal bool EnterConsole;
        internal PlayPreferencesWindow(PlayData data) : base("Preferências de jogo",640,476)
        {
            var boot=Option("Iniciar o X3PLAYERBOX no Modo Console",data.BootConsole,25,68,570);
            LabelAt("F11 abre a biblioteca em tela cheia. B ou Esc volta à janela. Segure Shift ao iniciar para abrir diretamente na janela.",45,99,550,45,9.5f);
            var keyboard=Option("Usar somente teclado e mouse para navegar",data.KeyboardOnly,25,154,560);
            LabelAt("Os controles continuam funcionando nos jogos.",45,182,545);
            var motion=Option("Reduzir animações",data.ReduceMotion,25,217,270);
            LabelAt("Sons",319,217,53);
            var sound=Picker(372,220,231,data.Sound,"Desligados","Cristal","Grave");
            var hud=Option("Permitir o painel durante jogos abertos pela biblioteca",data.Overlay,25,266,570);
            LabelAt("Use Ctrl + Alt + F10 ou segure Back + Start por 1 segundo. O jogo também pode receber os botões. Prefira janela sem bordas. O painel fica em uma janela independente.",45,298,545,70,9.5f);
            Action<bool> commit=enter=>{
                data.BootConsole=boot.Checked;data.KeyboardOnly=keyboard.Checked;
                data.ReduceMotion=motion.Checked;data.Overlay=hud.Checked;data.Sound=sound.SelectedIndex;
                data.Save();EnterConsole=enter;DialogResult=DialogResult.OK;
            };
            ActionAt("Cancelar",24,408,115,Close);
            ActionAt("Salvar e abrir console",258,408,208,()=>commit(true));
            ActionAt("Salvar",477,408,130,()=>commit(false),true);
        }
    }

    internal sealed class PlayOverlay : StudioWindow
    {
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
        private readonly Button[] actions;
        internal bool Switching;
        private int active;
        internal PlayOverlay(PlaySession game,Func<string[]> devices,Action<bool> show) : base("Painel de partida",444,490)
        {
            TopMost=true; StartPosition=FormStartPosition.CenterScreen;
            var time=LabelAt("",24,56,394,32,12,Theme.Accent);
            var players=Place(new ListBox { BackColor=Theme.Panel, ForeColor=Theme.Text, BorderStyle=BorderStyle.None,
                IntegralHeight=false, AccessibleName="Controles e bateria" },24,95,394,122);
            var tip=LabelAt("Ações do sistema   ·   o jogo continua aberto",24,224,394);
            actions=new[]{
                ActionAt("Volume –",24,260,119,()=>Volume(9)),
                ActionAt("Volume +",153,260,119,()=>Volume(10)),
                ActionAt("Silenciar",282,260,136,()=>Volume(8)),
                ActionAt("Abrir Runna",24,310,187,delegate{Switching=true;Close();show(true);}),
                ActionAt("Biblioteca",222,310,196,delegate{Switching=true;Close();show(false);}),
                ActionAt("Voltar ao jogo",24,384,394,Close,true)
            };
            active=5;
            LabelAt("Setas para navegar    ·    A confirma    ·    B fecha",24,432,394);
            var timer=new Timer{Interval=950};
            Action refresh=delegate{
                time.Text=PlayData.Time(game.Seconds)+"    /    "+game.Title;
                var names=devices();
                int count=names.Length;
                if(names.Length==0) names=new[]{"Nenhum controle conectado"};
                if(!players.Items.Cast<string>().SequenceEqual(names))
                {
                    players.BeginUpdate();players.Items.Clear();players.Items.AddRange(names);players.EndUpdate();
                }
                tip.Text=count+(count==1?" controle":" controles")+"   ·   o jogo continua aberto";
            };
            timer.Tick+=delegate{refresh();};
            Shown+=delegate{refresh();timer.Start();actions[active].Focus();};
            Disposed+=delegate{timer.Dispose();};
        }
        private void Volume(int action) {SendMessage(Handle,0x0319,Handle,(IntPtr)(action<<16));}
        internal void Command(Keys key)
        {
            if(key==Keys.Escape){Close();return;}
            if(key==Keys.Enter){actions[active].PerformClick();return;}
            int delta=key==Keys.Left||key==Keys.Up?-1:key==Keys.Right||key==Keys.Down?1:0;
            active=(active+actions.Length+delta)%actions.Length;
            for(int i=0;i<actions.Length;i++){actions[i].BackColor=i==active?Theme.Accent:Theme.Panel;actions[i].ForeColor=i==active?Theme.Background:Theme.Text;}
            actions[active].Focus();
        }
    }
}
