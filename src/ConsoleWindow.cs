using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Media;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed class PadNavigation
    {
        private int last;
        private long repeat;
        private bool armed;
        internal Keys Step(XboxReport r,long now)
        {
            int bits=r.Buttons & 0xf30f;
            // Exige soltura ao entrar ou retornar do jogo.
            if(!armed) { armed=bits==0 && Math.Abs((int)r.LX)<16500 && Math.Abs((int)r.LY)<16500; return Keys.None; }
            if(r.LX>19000) bits|=8;
            if(r.LX< -19000) bits|=4;
            if(r.LY>19000) bits|=1;
            if(r.LY< -19000) bits|=2;
            int edge=bits & ~last;
            if(edge!=0) repeat=now+430;
            else if(now>=repeat){edge=bits&15; repeat=now+155;}
            last=bits;
            if((edge&0x2000)!=0)return Keys.Escape;
            if((edge&0x1000)!=0)return Keys.Enter;
            if((edge&0x4000)!=0)return Keys.X;
            if((edge&0x8000)!=0)return Keys.Y;
            if((edge&0x100)!=0)return Keys.PageUp;
            if((edge&0x200)!=0)return Keys.PageDown;
            if((edge&1)!=0)return Keys.Up;
            if((edge&2)!=0)return Keys.Down;
            if((edge&4)!=0)return Keys.Left;
            if((edge&8)!=0)return Keys.Right;
            return Keys.None;
        }
    }

    internal sealed class ConsoleWindow : Form
    {
        private readonly GamesPanel games;
        private readonly PlayData data;
        private readonly Timer animate=new Timer {Interval=16};
        private readonly Dictionary<Rectangle,Action> hit=new Dictionary<Rectangle,Action>();
        private readonly SoundPlayer[] tones=new SoundPlayer[4];
        private readonly string[] tabs={"Biblioteca","Favoritos","Recentes"};
        private readonly GameShelf shelf;
        private LibraryLook look;
        private GameEntry[] items;
        private bool Carousel { get { return look.ConsoleCarousel; } }
        private bool Catalog { get { return !Carousel && look.View==LibraryView.Catalog; } }
        private int TabCount { get { return Catalog ? 5 : 3; } }
        private string CurrentPath { get { return items==null || items.Length==0 ? null : items[selected].Path; } }
        private const int SettingsCount=8;
        private int tab,selected,setting;
        private double position;
        private bool settings;
        private string notice="";
        private int ticks;
        private Bitmap backdrop;
        private Image lastImage;
        private bool disposed;
        private void DrawBackground(Graphics g, Image image)
        {
            // Durante a rolagem só as miniaturas se movem. O fundo já está dimensionado.
            if (backdrop==null || backdrop.Size!=ClientSize || lastImage!=image)
            {
                if(backdrop!=null)backdrop.Dispose();
                backdrop=new Bitmap(ClientSize.Width,ClientSize.Height);
                lastImage=image;
                using(var paint=Graphics.FromImage(backdrop))
                {
                    paint.InterpolationMode=InterpolationMode.HighQualityBilinear;
                    if(image!=null) GameCover.Draw(paint,image,ClientRectangle);
                    else SkinArt.Gradient(paint,ClientRectangle,Color.FromArgb(28,26,68),Color.FromArgb(35,80,102),28);
                    SkinArt.Gradient(paint,ClientRectangle,Color.FromArgb(250,12,13,30),Color.FromArgb(72,17,15,38),0);
                    SkinArt.Gradient(paint,ClientRectangle,Color.FromArgb(60,12,13,30),Color.FromArgb(255,10,11,25),90);
                }
            }
            g.DrawImageUnscaled(backdrop,0,0);
        }
        internal ConsoleWindow(GamesPanel library,PlayData prefs)
        {
            games=library; data=prefs;
            Text="X3PLAYERBOX   /   Modo Console"; FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            DoubleBuffered=true; BackColor=Color.FromArgb(13,14,29); KeyPreview=true;
            tones[0]=Tone(490);tones[1]=Tone(735);tones[2]=Tone(265);tones[3]=Tone(396);
            shelf=new GameShelf(games.Poster,games.GameIcon,games.Extra) {Visible=false,TabStop=false};
            shelf.SelectionChanged=delegate {
                selected=shelf.SelectedIndex;
                notice="";
                Invalidate();
            };
            shelf.Launch=()=>Command(Keys.Enter);
            shelf.Toggle=Star;
            shelf.FilterChanged=ChangeTab;
            shelf.MouseClick+=delegate(object sender, MouseEventArgs e){if(e.Button==MouseButtons.Right)Command(Keys.Escape);};
            Controls.Add(shelf);
            ClientSizeChanged+=delegate { ArrangeShelf(); };
            games.ArtworkLoaded+=RefreshArt;
            var category=games.ActiveCategory;
            if(category==1) tab=1;
            if(category>=2 && games.ConsoleLook.View==LibraryView.Catalog)tab=category+1;
            LoadGames(games.Current==null ? null : games.Current.Path);
            FormClosed+=delegate { games.ReturnSelection(CurrentPath); };
            animate.Tick+=delegate {
                if(!Visible || WindowState==FormWindowState.Minimized) return;
                if(Carousel && position!=selected)
                {
                    position+=(selected-position)*.23;
                    if(Math.Abs(position-selected)<.008 || data.ReduceMotion) position=selected;
                    Invalidate();
                }
                if(++ticks%60==0) Invalidate(new Rectangle(Width*85/100,0,Width*15/100,Height/8));
            };
            Shown+=delegate {animate.Start();};
            Disposed+=delegate { if(disposed)return;disposed=true; games.ArtworkLoaded-=RefreshArt; if(backdrop!=null)backdrop.Dispose(); animate.Dispose(); foreach(var tone in tones){var stream=tone.Stream;tone.Dispose();stream.Dispose();} };
            MouseWheel+=delegate(object s,MouseEventArgs e){
                if(settings || !Carousel) Command(e.Delta<0?Keys.Down:Keys.Up);
                else Command(e.Delta<0?Keys.Right:Keys.Left);
            };
            MouseClick+=delegate(object s,MouseEventArgs e){
                if(e.Button==MouseButtons.Right){Command(Keys.Escape);return;}
                foreach(var pair in hit) if(pair.Key.Contains(e.Location)){pair.Value();return;}
            };
        }
        private static SoundPlayer Tone(int hz)
        {
            var stream=new MemoryStream();
            var w=new BinaryWriter(stream);
            w.Write(0x46464952);w.Write(36+3528);w.Write(0x45564157);w.Write(0x20746d66);w.Write(16);
            w.Write((short)1);w.Write((short)1);w.Write(22050);w.Write(44100);w.Write((short)2);w.Write((short)16);
            w.Write(0x61746164);w.Write(3528);
            for(int i=0;i<1764;i++) w.Write((short)(4100*Math.Sin(2*Math.PI*hz*i/22050)*Math.Sin(Math.PI*i/1764)*Math.Exp(-i/700.0)));
            w.Flush();stream.Position=0;
            return new SoundPlayer(stream);
        }
        private void RefreshArt()
        {
            if(Carousel) Invalidate();
            else if(shelf.Visible) shelf.Invalidate();
        }
        private int HeaderHeight { get { return Math.Max(44,ClientSize.Height/9); } }
        private int FooterHeight { get { return Math.Max(68,ClientSize.Height/8); } }

        private void ArrangeShelf()
        {
            shelf.SetBounds(0,HeaderHeight,ClientSize.Width,Math.Max(1,ClientSize.Height-HeaderHeight-FooterHeight));
            shelf.Visible=!Carousel && !settings;
            Invalidate();
        }

        private void LoadGames(string current)
        {
            look=games.ConsoleLook;
            if(tab>=TabCount)tab=0;
            var all=games.Entries;
            var recent=data.History.Where(s=>s.Profile==data.Profile).GroupBy(s=>s.Game)
                .ToDictionary(g=>g.Key,g=>g.Max(h=>h.Utc));
            var played=recent.Count==0 ? new GameEntry[0] : all.Select(game=>new{game,id=PlayData.Id(game.Path)})
                .Where(entry=>recent.ContainsKey(entry.id)).OrderByDescending(entry=>recent[entry.id])
                .Select(entry=>entry.game).ToArray();
            int withCover=all.Count(g=>g.CoverId!=null);
            var counts=new[]{all.Length,all.Count(g=>g.Favorite),played.Length,withCover,all.Length-withCover};
            IEnumerable<GameEntry> list=all;
            if(tab==1) list=all.Where(g=>g.Favorite);
            if(tab==3) list=all.Where(g=>g.CoverId!=null);
            if(tab==4) list=all.Where(g=>g.CoverId==null);
            items=tab==2 ? played : look.Sort(list).ToArray();
            selected=Math.Max(0,Array.FindIndex(items,g=>String.Equals(g.Path,current,StringComparison.OrdinalIgnoreCase)));
            position=selected;
            if(!Carousel)
            {
                string message=all.Length==0 ? "Saia com B ou Esc e escolha Jogos → Adicionar jogo." :
                    tab==1 ? "Na Biblioteca, use X para marcar um jogo." :
                    tab==2 ? "Ative o registro em Opções → Estatísticas e perfis." : "Nenhum jogo com esse filtro.";
                shelf.ShowGames(look,items,items.Length==0?-1:selected,tab,counts,message,all.Length==0);
            }
            ArrangeShelf();
        }
        private void Star(GameEntry game)
        {
            games.Star(game);
            LoadGames(game.Path);
        }
        private void ShowSettings(bool visible)
        {
            settings=visible;
            setting=0;
            ArrangeShelf();
        }
        internal void ResumeLibrary()
        {
            LoadGames(CurrentPath);
            WindowState=FormWindowState.Normal; Show(); Activate(); Invalidate();
        }
        internal void Command(Keys key)
        {
            if(IsDisposed || !Visible) return;
            if(key==Keys.F11||key==Keys.Escape&&!settings){Close();return;}
            notice="";
            if(key==Keys.Y || key==Keys.Escape) ShowSettings(!settings);
            else if(settings)
            {
                if(key==Keys.Up)setting=(setting+SettingsCount-1)%SettingsCount;
                if(key==Keys.Down)setting=(setting+1)%SettingsCount;
                if(key==Keys.Enter || key==Keys.Left || key==Keys.Right)
                {
                    if(setting==7){if(key==Keys.Enter) Close();return;}
                    if(setting==6){ShowSettings(false);return;}
                    if(setting==0)
                    {
                        try
                        {
                            games.SetConsoleCarousel(!Carousel);
                            LoadGames(CurrentPath);
                        }
                        catch(IOException ex){notice=ex.Message;}
                        catch(UnauthorizedAccessException ex){notice=ex.Message;}
                    }
                    if(setting==1)data.BootConsole=!data.BootConsole;
                    if(setting==2)data.Sound=(data.Sound+(key==Keys.Left?2:1))%3;
                    if(setting==3)data.ReduceMotion=!data.ReduceMotion;
                    if(setting==4)data.Overlay=!data.Overlay;
                    if(setting==5)
                    {
                        if(!data.KeyboardOnly && MessageBox.Show(this,"A navegação pelo controle ficará desligada. Use teclado ou mouse para voltar a ativá-la.","Somente teclado e mouse",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                        data.KeyboardOnly=!data.KeyboardOnly;
                    }
                    if(setting!=0) try {data.Save();} catch(Exception ex){notice=ex.Message;}
                }
            }
            else if(key==Keys.PageUp || key==Keys.PageDown || Carousel && (key==Keys.Up || key==Keys.Down))
                ChangeTab((tab+(key==Keys.PageUp||key==Keys.Up?TabCount-1:1))%TabCount);
            else if(items.Length>0)
            {
                if(!Carousel) shelf.Navigate(key);
                else if(key==Keys.Left) MoveTo(selected-1);
                else if(key==Keys.Right) MoveTo(selected+1);
                else if(key==Keys.Home) MoveTo(0);
                else if(key==Keys.End) MoveTo(items.Length-1);
                if(key==Keys.X) Star(items[selected]);
                if(key==Keys.Enter)
                {
                    var error=games.Launch(items[selected]);
                    if(error==null) {Hide();return;}
                    notice=error;
                }
            }
            if(data.Sound>0) try {tones[(data.Sound-1)*2+(key==Keys.Enter?1:0)].Play();} catch(Exception){notice="O som de navegação está indisponível.";}
            Invalidate();
        }
        private void ChangeTab(int index)
        {
            if(index<0 || index>=TabCount || settings)return;
            notice="";tab=index;LoadGames(null);
        }
        private void MoveTo(int n){selected=Math.Max(0,Math.Min(n,items.Length-1));if(data.ReduceMotion)position=selected;Invalidate();}
        protected override bool ProcessCmdKey(ref Message msg,Keys key)
        {
            if(key==(Keys.Alt|Keys.F4)) return base.ProcessCmdKey(ref msg,key);
            if(key==Keys.Space) key=Keys.Enter;
            Command(key);return true;
        }
        private static readonly Color mint=Color.FromArgb(132,244,210), white=Color.White, muted=Color.FromArgb(193,195,218);
        private static Rectangle R(int x,int y,int w,int h){return new Rectangle(x,y,w,h);}
        private void Print(Graphics g,string text,Rectangle rect,int px,Color c,Action click=null,bool center=false,bool bold=false)
        {
            using(var f=new Font(bold?"Segoe UI Semibold":"Segoe UI",Math.Max(11,px),FontStyle.Regular,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,text,f,rect,c,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
            if(click!=null)hit[rect]=click;
        }
        private void DrawFooter(Graphics g,GameEntry game,int font,Color accent)
        {
            int w=ClientSize.Width,h=ClientSize.Height,top=h-FooterHeight;
            int pad=w/36,button=Math.Min(w/6,font*8),gap=Math.Max(7,font/2);
            int row=FooterHeight*55/100;
            int right=w-pad;
            if(game!=null)
            {
                var play=R(right-button,top+gap,button,row-gap/2);
                LibraryArt.Fill(g,play,accent);
                Print(g,"▶   Jogar",play,font,BackColor,()=>Command(Keys.Enter),true,true);
                var like=R(play.Left-button-gap,play.Y,button,play.Height);
                LibraryArt.Fill(g,like,Color.FromArgb(47,51,66));
                Print(g,game.Favorite?"♥   Favorito":"♡   Favoritar",like,font*9/10,white,()=>Command(Keys.X),true);
                right=like.Left-gap;
            }
            string label=LibraryLook.Names[(int)look.View];
            if(game!=null)label+="    /    "+(selected+1)+" de "+items.Length;
            int labelWidth=Math.Min(w/3,font*13);
            Print(g,label,R(pad,top+gap/2,labelWidth,row),font*9/10,accent);
            Print(g,game==null?data.Profile:game.Name,R(pad+labelWidth,top+gap/2,right-pad-labelWidth,row),font,white,null,false,true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics; hit.Clear(); g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            int w=ClientSize.Width,h=ClientSize.Height;
            if(w<480||h<320) return;
            int margin=Carousel?w/18:w/36, font=Math.Max(13,Math.Min(w/62,h/34)), head=Carousel?h/8:HeaderHeight;
            GameEntry game=items.Length==0?null:items[selected];
            Color accent=Carousel?mint:LibraryArt.Accent(look.View);
            if(Carousel || settings)
            {
                var background=game==null?null:games.Extra(game.Path,"background")??games.Extra(game.Path,"wide")??games.Poster(game);
                DrawBackground(g,background);
            }
            else
            {
                g.Clear(Catalog?Color.FromArgb(22,24,25):BackColor);
                if(game!=null)
                    Print(g,data.Profile,R(w*84/100,0,w*8/100,head),font*4/5,muted,null,true);
            }
            Print(g,"X3    /    PLAYERBOX",R(margin,0,w/5,head),font,accent,null,false,true);
            for(int i=0;i<3;i++)
            {
                int n=i;var tabBox=R(w/4+i*w/8,0,w/8,head);
                bool active=i==(tab>=3?0:tab);
                Print(g,tabs[i],tabBox,font,active?white:muted,()=>ChangeTab(n),true,active);
                if(active) LibraryArt.Fill(g,R(tabBox.X+w/36,head-8,tabBox.Width-w/18,3),accent);
            }
            Print(g,"Opções",R(w*65/100,0,w/9,head),font,white,()=>Command(Keys.Y),true);
            Print(g,"Sair",R(w*77/100,0,w/12,head),font,white,Close,true);
            Print(g,DateTime.Now.ToString("HH:mm"),Carousel?R(w*86/100,0,w/9,head):R(w*92/100,0,w*7/100,head),font,muted,null,true);
            if(Carousel) Print(g,data.Profile+"     /     "+items.Length+(items.Length==1?" jogo":" jogos"),R(margin,h*16/100,w*3/5,h/18),font,muted);
            if(!Carousel)
            {
                if(!settings) DrawFooter(g,game,font,accent);
            }
            else if(game!=null)
            {
                var logo=games.Extra(game.Path,"logo");
                if(logo==null)Print(g,game.Name,R(margin,h*21/100,w*86/100,h*14/100),font*5/2,white,null,false,true);
                else
                {
                    float k=Math.Min(w*.44f/logo.Width,h*.13f/logo.Height);
                    g.DrawImage(logo,margin,h*.215f,logo.Width*k,logo.Height*k);
                }
                var play=R(margin,h*37/100,w/7,h/13);
                LibraryArt.Fill(g,play,mint); Print(g,"▶   Jogar",play,font,BackColor,()=>Command(Keys.Enter),true,true);
                Print(g,game.Favorite?"♥   Favorito":"♡   Favoritar",R(play.Right+15,play.Y,w/6,play.Height),font,white,()=>Command(Keys.X),true);
                string gameId=PlayData.Id(game.Path);
                var last=data.History.Where(t=>t.Profile==data.Profile && t.Game==gameId).ToArray();
                if(last.Length>0)Print(g,PlayData.Time(last.Sum(s=>(long)s.Seconds))+"    ·    "+last.Length+(last.Length==1?" partida":" partidas"),R(w/2,play.Y,w/2-margin,play.Height),font,muted);
                int height=h*32/100,width=Math.Min(height*3/4,w/5),gap=w/55;
                for(int i=Math.Max(0,(int)position-1);i<items.Length;i++)
                {
                    int x=margin+(int)((i-position)*(width+gap)); if(x>w)break;
                    int n=i;
                    var box=R(x,h*54/100,width,height);
                    if(i==selected) box.Inflate(gap/3,gap/3);
                    if(i==selected) LibraryArt.Fill(g,Rectangle.Inflate(box,4,4),mint);
                    var poster=games.Poster(items[i]);
                    if(poster!=null)GameCover.Draw(g,poster,box);
                    else
                    {
                        LibraryArt.Poster(g,box,items[i].Path.GetHashCode());
                        int sz=Math.Min(box.Width/2,96);
                        g.DrawImage(games.Symbol(items[i]),R(box.X+(box.Width-sz)/2,box.Y+(box.Height-sz)/2-gap,sz,sz));
                    }
                    if(poster==null||i==selected)
                    {
                        var label=R(box.X,box.Bottom-font*2,box.Width,font*2);
                        LibraryArt.Fill(g,label,Color.FromArgb(211,9,10,23));
                        Print(g,items[i].Name,label,font*4/5,white,null,true,true);
                    }
                    hit[box]=delegate{if(n==selected)Command(Keys.Enter);else MoveTo(n);};
                }
            }
            else
            {
                Print(g,tab==0?"Sua biblioteca começa aqui":tab==1?"Nenhum favorito":"Nenhuma partida registrada",R(margin,h/3,w-2*margin,h/8),font*2,white,null,false,true);
                Print(g,tab==0?"Saia com B ou Esc e escolha Jogos → Adicionar jogo.":tab==1?"Na Biblioteca, use X para marcar um jogo.":"Ative o registro em Opções → Estatísticas e perfis.",R(margin,h/2,w-2*margin,h/10),font,muted);
            }
            if(settings)
            {
                hit.Clear();
                LibraryArt.Fill(g,ClientRectangle,Color.FromArgb(188,4,6,18));
                int left=w/4, top=h/11, step=h/12;
                LibraryArt.Fill(g,R(left-20,top-16,w/2+40,step*(SettingsCount+1)+32),Color.FromArgb(28,30,53));
                Print(g,"Preferências do console",R(left,top,w/2,step),font*5/4,white,null,false,true);
                string[] options={"Visual do console","Iniciar em tela cheia","Sons de navegação","Animações","Painel de partida","Somente teclado e mouse","Voltar à biblioteca","Sair do Modo Console"};
                string[] value={"‹   "+(Carousel?"Carrossel":LibraryLook.Names[(int)look.View])+"   ›",Flag(data.BootConsole),new[]{"Desligados","Cristal","Grave"}[data.Sound],Flag(!data.ReduceMotion),Flag(data.Overlay),Flag(data.KeyboardOnly),"",""};
                for(int i=0;i<options.Length;i++)
                {
                    int n=i;var r=R(left,top+(i+1)*step,w/2,step-3);
                    if(i==setting) LibraryArt.Fill(g,r,mint);
                    Print(g,"  "+options[i],r,font,i==setting?BackColor:white,delegate{setting=n;Command(Keys.Enter);});
                    Print(g,value[i],R(r.Right-w/6,r.Y,w/6,r.Height),font,i==setting?BackColor:mint,null,true);
                }
            }
            string hint=data.KeyboardOnly?"← →   Navegar       Enter   Escolher       X   Favorito       Y   Opções       Esc   Voltar":"LB / RB   Coleções       ← →   Navegar       A   Escolher       X   Favorito       Y   Opções       B   Voltar";
            if(!Carousel)hint=data.KeyboardOnly?"Setas   Navegar       Page Up / Down   Coleções       Enter   Jogar       X   Favorito       Y   Opções       Esc   Sair":
                "Direcional   Navegar       LB / RB   Coleções       A   Jogar       X   Favorito       Y   Opções       B   Sair";
            if(settings)hint=data.KeyboardOnly?"↑ ↓   Navegar     ·     Enter   Alterar     ·     Esc   Voltar":"↑ ↓   Navegar     ·     A   Alterar     ·     B   Voltar";
            var hintArea=Carousel||settings ? R(margin,h*91/100,w-2*margin,h*8/100) : R(margin,h-FooterHeight*42/100,w-2*margin,FooterHeight*42/100);
            Print(g,notice!=""?notice:hint,hintArea,font*(Carousel||settings?9:8)/10,notice!=""?Color.LightSalmon:muted,null,true);
        }
        private static string Flag(bool on){return on?"Sim":"Não";}
    }
}
