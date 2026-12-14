using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed class GameShelf : System.Windows.Forms.Control
    {
        private const TextFormatFlags Line = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        private readonly VScrollBar scroll = new VScrollBar { Dock = DockStyle.Right, TabStop = false };
        private Font small = new Font("Segoe UI", 9);
        private Font caption = new Font("Segoe UI Semibold", 10);
        private Font title = new Font("Segoe UI Semilight", 18);
        private Font headline = new Font("Segoe UI Semibold", 25);
        private Font heart = new Font("Segoe UI Symbol", 13);
        private readonly ToolTip tips = new ToolTip();
        private readonly Func<GameEntry, Bitmap> cover;
        private readonly Func<string, Bitmap> icon;
        private readonly Func<string,string,Bitmap> consoleArt;
        private bool ConsoleMode { get { return consoleArt!=null; } }
        private float scale=1;
        private int Px(int n) { return (int)Math.Round(n*scale); }
        private readonly int[] totals;
        private readonly string[] filters = { "Todos os jogos", "Favoritos", "Com capa", "Sem capa" };
        private Bitmap background;
        private GameEntry[] games = new GameEntry[0];
        private LibraryLook look = new LibraryLook();
        private LibraryGrid grid;
        private int index = -1, hover = -1, filter;
        private string empty;
        private bool first;
        private bool scrolling, initializing = true;
        private Rectangle prev, next, play, add;
        private GameEntry lastPressed;
        public Action SelectionChanged, Launch, AddGame;
        public Action<GameEntry> Toggle;
        public Action<int> FilterChanged;
        public GameEntry Selected { get { return index<0 ? null : games[index]; } }

        internal int SelectedIndex { get { return index; } }
        internal void Navigate(Keys key)
        {
            if (index >= 0 && grid != null && Navigation(key)) Choose(grid.Move(index,key));
        }

        public GameShelf(Func<GameEntry, Bitmap> cover, Func<string, Bitmap> icon,
            Func<string,string,Bitmap> consoleArt = null)
        {
            this.consoleArt=consoleArt;
            if(ConsoleMode) scale=0;
            if(ConsoleMode) filters=new[]{ "Todos os jogos", "Favoritos", "Recentes", "Com capa", "Sem capa" };
            totals=new int[filters.Length];
            this.cover=cover;
            this.icon=icon;
            AccessibleRole=AccessibleRole.List;
            AccessibleName="Jogos da biblioteca";
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop=true;
            Margin=Padding.Empty;
            Controls.Add(scroll);
            scroll.ValueChanged += delegate { if(!scrolling){ ClearHover(); Invalidate(); } };
            initializing=false;
        }

        public void ShowGames(LibraryLook style, GameEntry[] entries, int selected, int category, int[] counts, string message, bool noGames)
        {
            if (background==null || look.View!=style.View)
            {
                if(background!=null) background.Dispose();
                background=LibraryArt.Backdrop(style.View);
            }
            look=style.Copy();
            games=entries;
            index=selected;
            filter=category;
            Array.Copy(counts,totals,totals.Length);
            empty=message;
            first=noGames;
            lastPressed=null;
            prev=next=play=add=Rectangle.Empty;
            ClearHover();
            LayoutGames();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if(!initializing && background!=null) LayoutGames();
        }

        private void ResizeConsoleFonts(float factor)
        {
            if (!ConsoleMode || scale==factor) return;
            scale=factor;
            small.Dispose(); caption.Dispose(); title.Dispose(); headline.Dispose(); heart.Dispose();
            small=new Font("Segoe UI", 14*scale, GraphicsUnit.Pixel);
            caption=new Font("Segoe UI Semibold", 16*scale, GraphicsUnit.Pixel);
            title=new Font("Segoe UI Semilight", 25*scale, GraphicsUnit.Pixel);
            headline=new Font("Segoe UI Semibold", 33*scale, GraphicsUnit.Pixel);
            heart=new Font("Segoe UI Symbol", 18*scale, GraphicsUnit.Pixel);
        }

        private void LayoutGames()
        {
            scrolling=true;
            try
            {
                var size = ClientSize;
                int start = grid != null && grid.View == LibraryView.Panorama ? grid.WindowStart : -1;
                grid=new LibraryGrid(look,size.Width,size.Height,games.Length,index,start,ConsoleMode);
                bool overflow=games.Length>0 && grid.TotalHeight>grid.Height;
                scroll.Visible=overflow;
                if (overflow) grid=new LibraryGrid(look,size.Width-scroll.Width,size.Height,games.Length,index,-1,ConsoleMode);
                ResizeConsoleFonts(LibraryGrid.ScreenScale(grid.Width,grid.Height));
                scroll.SmallChange=Math.Max(1,grid.RowHeight/3);
                scroll.LargeChange=grid.Height;
                scroll.Maximum=Math.Max(grid.Height, grid.TotalHeight)-1;
                int offset=overflow ? scroll.Value : 0;
                if(index>=0 && overflow)
                {
                    var tile=grid.Cell(index);
                    if(index<grid.FirstRow) offset=0;
                    else if(tile.Top-6<offset) offset=tile.Top-6;
                    else if(tile.Bottom+8>offset+grid.Height) offset=tile.Bottom+8-grid.Height;
                }
                Offset(offset);
                AccessibleDescription=Selected==null?empty:Selected.Name+" · "+(index+1)+" de "+games.Length;
            }
            finally { scrolling=false; }
            Invalidate();
        }

        private void Offset(int value)
        {
            scroll.Value=Math.Max(0,Math.Min(value,grid.TotalHeight-grid.Height));
        }

        private Rectangle Tile(int i)
        {
            var box=grid.Cell(i);
            box.Offset(0,-scroll.Value);
            return box;
        }

        private int Hit(Point p)
        {
            for(int i=grid.FirstVisible(scroll.Value); i<grid.EndVisible(scroll.Value); i++)
                if(Tile(i).Contains(p)) return i;
            return -1;
        }

        private void Choose(int n)
        {
            if(n<0 || n>=games.Length) return;
            if(n==index) { LayoutGames(); return; }
            index=n;
            ClearHover();
            LayoutGames();
            SelectionChanged();
            AccessibilityNotifyClients(AccessibleEvents.Selection,-1);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData==Keys.Enter || keyData==Keys.Space || Navigation(keyData & Keys.KeyCode) || base.IsInputKey(keyData);
        }
        private static bool Navigation(Keys k)
        {
            return k==Keys.Left || k==Keys.Right || k==Keys.Up || k==Keys.Down ||
                k==Keys.Home || k==Keys.End || k==Keys.PageDown || k==Keys.PageUp;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if(Selected==null || e.Modifiers!=Keys.None) return;
            if(Navigation(e.KeyCode)) Choose(grid.Move(index,e.KeyCode));
            else if(e.KeyCode==Keys.Enter) Launch();
            else if(e.KeyCode==Keys.Space) Toggle(Selected);
            else return;
            e.SuppressKeyPress=true;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if(grid==null || e.Delta==0) return;
            if(ConsoleMode)
            {
                var wheel=e as HandledMouseEventArgs;
                if(wheel!=null) wheel.Handled=true;
            }
            if(look.View==LibraryView.Panorama) Choose(index-Math.Sign(e.Delta));
            else Offset(scroll.Value-e.Delta*scroll.SmallChange/120);
        }

        private void ClearHover()
        {
            hover=-1;
            Cursor=Cursors.Default;
            tips.SetToolTip(this,null);
        }

        private Rectangle Category(int i)
        {
            if(!ConsoleMode) return new Rectangle(0,65+i*41,grid.Sidebar,38);
            int step=Math.Min(Px(41),(grid.Height-Px(58))/filters.Length);
            return new Rectangle(0,Math.Min(Px(65),grid.Height-step*filters.Length)+i*step,grid.Sidebar,step-3);
        }
        private int StartName
        {
            get
            {
                int rows=Math.Max(1,(grid.Height-Px(78))/Px(36));
                return Math.Max(0, Math.Min(games.Length-rows,index-rows/2));
            }
        }
        private Rectangle NameBox(int i)
        {
            return new Rectangle(0,Px(76)+(i-StartName)*Px(36),grid.Sidebar,Px(35));
        }
        private int SidebarHit(Point p)
        {
            if(grid.Sidebar>0 && p.X<grid.Sidebar)
            {
                if(look.View==LibraryView.Default)
                {
                    int i=StartName+(p.Y-Px(76))/Px(36);
                    if(i>=StartName && i<games.Length && NameBox(i).Contains(p)) return i;
                }
                else for(int i=0;i<filters.Length;i++) if(Category(i).Contains(p)) return i;
            }
            return -1;
        }
        private Rectangle Heart(Rectangle r) { return new Rectangle(r.Right-Px(32),r.Top+Px(4),Px(28),Px(28)); }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            ClearHover();
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if(grid==null) return;
            int i=Hit(e.Location);
            if(i!=hover)
            {
                hover=i;
                tips.SetToolTip(this,i<0?null:games[i].Name);
                Invalidate();
            }
            Cursor=i>=0 || SidebarHit(e.Location)>=0 || prev.Contains(e.Location) || next.Contains(e.Location) ||
                play.Contains(e.Location) || add.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left || grid==null) return;
            Focus();
            int i=Hit(e.Location);
            if(e.Clicks>1)
            {
                if(i>=0 && lastPressed!=null && lastPressed==games[i] && Selected==lastPressed) Launch();
                lastPressed=null;
                return;
            }
            lastPressed=null;
            int f=SidebarHit(e.Location);
            if(f>=0)
            {
                if(look.View==LibraryView.Default) Choose(f);
                else FilterChanged(f);
                return;
            }
            if(add.Contains(e.Location)) { AddGame(); return; }
            if(play.Contains(e.Location)) { if(Selected!=null) Launch(); return; }
            if(prev.Contains(e.Location)) { Choose(index-1); return; }
            if(next.Contains(e.Location)) { Choose(index+1); return; }
            if(i<0) return;
            if((games[i].Favorite || look.View==LibraryView.Portable || hover==i) && Heart(Tile(i)).Contains(e.Location))
            { Toggle(games[i]); return; }
            lastPressed=games[i];
            Choose(i);
        }

        private static void TextAt(Graphics g, string text, Font font, Rectangle box, Color color, bool center=false)
        {
            if(box.Width>0 && box.Height>0)
                TextRenderer.DrawText(g,text,font,box,color,Line | (center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
        }
        private static Color C(int hex) { return LibraryArt.C(hex); }
        private Color Accent { get { return LibraryArt.Accent(look.View); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(Theme.Background);
            if(grid==null || background==null) return;
            int w=grid.Width,h=grid.Height,y=-scroll.Value;
            prev=next=play=add=Rectangle.Empty;
            var area=new Rectangle(0,0,w,h);
            g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.DrawImage(background,area);
            if(look.View==LibraryView.Default)
            {
                g.Clear(Theme.Background);
                DrawDefault(g,y);
            }
            else if(grid.Sidebar>0) DrawSidebar(g);
            if(look.View==LibraryView.Shelf && games.Length==0)
                LibraryArt.Board(g,w,h/2-17,10);
            if(look.View==LibraryView.Shelf && games.Length>0)
            {
                for(int b=grid.Header + grid.Cell(0).Height + y%grid.RowHeight - grid.RowHeight; b<h; b+=grid.RowHeight)
                    if(b>=-Px(48)) LibraryArt.Board(g,w,b,Px(12));
            }
            if (games.Length==0)
            {
                DrawEmpty(g);
                return;
            }
            if(look.View==LibraryView.Panorama) DrawPanorama(g);
            else if(look.View!=LibraryView.Shelf && look.View!=LibraryView.Default && y+grid.Header>0) DrawHeader(g,y);
            for (int i=grid.FirstVisible(scroll.Value);i<grid.EndVisible(scroll.Value);i++)
            {
                var r=Tile(i);
                if(r.Bottom>=-6 && r.Y<h+6) DrawTile(g,r,i);
            }
        }

        // O padrão usa a lista de nomes e o destaque da aba Jogos, com o mesmo cursor da grade.
        private void DrawDefault(Graphics g,int y)
        {
            int w=grid.Sidebar;
            LibraryArt.Fill(g,new Rectangle(0,0,w,grid.Height),Theme.Panel);
            TextAt(g,"Biblioteca",title,new Rectangle(Px(12),0,w-Px(18),Px(43)),Theme.Text);
            TextAt(g,filters[filter]+"  ·  "+games.Length,small,new Rectangle(Px(12),Px(40),w-Px(18),Px(27)),Theme.Muted);
            for(int i=StartName;i<games.Length;i++)
            {
                var box=NameBox(i);
                if(box.Y>=grid.Height)break;
                if(i==index)
                {
                    LibraryArt.Fill(g,box,Theme.Selection);
                    LibraryArt.Fill(g,new Rectangle(0,box.Y,Px(3),box.Height),Accent);
                }
                g.DrawImage(icon(games[i].Path),new Rectangle(Px(11),box.Y+Px(8),Px(19),Px(19)));
                TextAt(g,games[i].Name,small,new Rectangle(Px(37),box.Y,w-Px(45),box.Height),i==index?Theme.Text:Theme.Muted);
            }
            if(Selected==null || y+grid.Header<=0)return;
            int x=grid.Cell(0).X;
            var hero=new Rectangle(x,y+Px(8),grid.Width-x-Px(22),grid.Header-Px(20));
            var image=HeroImage(Selected);
            var baseColor=C(0x261E38);
            SkinArt.Gradient(g,hero,baseColor,C(0x4E3C6E),20);
            if(image!=null)
            {
                var art=new Rectangle(hero.X+hero.Width/2,hero.Y,hero.Width/2,hero.Height);
                GameCover.Draw(g,image,art);
                SkinArt.Gradient(g,art,C(0x372B50),Color.FromArgb(35,baseColor),0);
            }
            TextAt(g,Selected.Name,title,new Rectangle(hero.X+Px(15),hero.Y,hero.Width*3/4,hero.Height),Color.White);
        }

        private void DrawSidebar(Graphics g)
        {
            int width=grid.Sidebar;
            LibraryArt.Fill(g,new Rectangle(0,0,width,grid.Height),C(0x171819));
            TextAt(g,"Biblioteca",title,new Rectangle(Px(14),3,width-Px(20),Px(52)),Color.White);
            for(int i=0;i<filters.Length;i++)
            {
                var r=Category(i);
                if(i==filter)
                {
                    LibraryArt.Fill(g,r,C(0x333536));
                    LibraryArt.Fill(g,new Rectangle(r.Right-4,r.Y,4,r.Height),Accent);
                }
                TextAt(g,filters[i],small,new Rectangle(Px(13),r.Y,width-Px(46),r.Height),Color.White);
                TextAt(g,totals[i].ToString(),small,new Rectangle(width-Px(42),r.Y,Px(36),r.Height),C(0xB7BDC2),true);
            }
            if(Selected!=null && grid.Height>=Category(filters.Length-1).Bottom+Px(84))
            {
                LibraryArt.Fill(g,new Rectangle(Px(14),grid.Height-Px(76),width-Px(28),1),C(0x37393C));
                TextAt(g,"SELECIONADO",small,new Rectangle(Px(14),grid.Height-Px(66),width-Px(20),Px(24)),Accent);
                TextAt(g,Selected.Name,caption,new Rectangle(Px(14),grid.Height-Px(44),width-Px(21),Px(27)),Color.White);
            }
        }

        private void DrawHeader(Graphics g,int y)
        {
            var v=look.View;
            int left=grid.Cell(0).X,w=grid.Width-left;
            string text=filters[filter]+"  ·  "+games.Length;
            if(v==LibraryView.Mosaic)
            {
                var a=grid.Cell(0);
                int x=a.Right+22;
                TextAt(g,"EM DESTAQUE",small,new Rectangle(left,y+Px(8),a.Width,Px(40)),Accent);
                TextAt(g,games[0].Name,title,new Rectangle(x,y+grid.Header,w-a.Width-54,a.Height/2-12),Color.White);
            }
            if(v==LibraryView.Gallery)
            {
                TextAt(g,"Biblioteca de jogos",title,new Rectangle(left,y+Px(6),w-30,Px(40)),Color.White);
                TextAt(g,text,small,new Rectangle(left,y+Px(43),w-30,Px(26)),C(0xBDC5D9));
            }
            else if(v!=LibraryView.Mosaic)
            {
                bool center=v==LibraryView.Portable;
                TextAt(g,text,center?caption:title,new Rectangle(left,y+1,w-left+grid.Sidebar,Px(44)),Color.White,center);
                LibraryArt.Fill(g,new Rectangle(center?grid.Width/2-Px(49):left,y+Px(43),Px(98),Px(3)),Accent);
            }
        }

        private Bitmap HeroImage(GameEntry game)
        {
            return ConsoleMode ? consoleArt(game.Path,"background") ?? consoleArt(game.Path,"wide") ?? cover(game) : cover(game);
        }

        private void DrawPanorama(Graphics g)
        {
            var active=Selected;
            int w=grid.Width,h=grid.Height;
            var image=HeroImage(active);
            var area=new Rectangle(0,0,w,h);
            if(image!=null) GameCover.Draw(g,image,area);
            SkinArt.Gradient(g,area,Color.FromArgb(221,8,10,25),Color.FromArgb(14,4,6,17),0);
            SkinArt.Gradient(g,area,Color.FromArgb(0,6,9,19),Color.FromArgb(225,6,9,19),90);
            int bottom=grid.Cell(index).Top;
            int top=Math.Max(0,(bottom-Px(116))/2);
            TextAt(g,filters[filter].ToUpperInvariant()+"    /    "+(index+1)+" de "+games.Length,small,new Rectangle(Px(40),top,w-Px(90),Px(22)),Color.White);
            var logo=ConsoleMode ? consoleArt(active.Path,"logo") : null;
            if (logo==null)
                TextAt(g,active.Name,headline,new Rectangle(Px(38),top+Px(19),w-Px(80),Px(51)),Color.White);
            else
            {
                float k=Math.Min(w*.5f/logo.Width,Px(48)/(float)logo.Height);
                g.DrawImage(logo,Px(40),top+Px(23),logo.Width*k,logo.Height*k);
            }
            if(top+Px(111)<bottom)
            {
                play=new Rectangle(Px(40),top+Px(76),Px(112),Px(33));
                LibraryArt.Fill(g,play,Color.White);
                TextAt(g,"▶   Jogar",caption,play,C(0x131825),true);
            }
            int cy=(grid.Cell(index).Bottom+bottom)/2;
            if(index>0) prev=new Rectangle(6,cy-26,36,52);
            if(index<games.Length-1) next=new Rectangle(w-46,cy-26,36,52);
            TextAt(g,"‹",headline,prev,Color.White,true);
            TextAt(g,"›",headline,next,Color.White,true);
        }

        private void DrawEmpty(Graphics g)
        {
            int x=grid.Sidebar, w=grid.Width-x, y=grid.Height/2;
            var area=new Rectangle(x,0,w,grid.Height);
            LibraryArt.Fill(g, area, Color.FromArgb(look.View==LibraryView.Shelf?154:90,6,9,17));
            for(int i=0;i<3;i++)
            {
                int left=x+w/2-Px(61)+i*Px(40);
                int boxHeight = i==1 ? 66 : 56;
                LibraryArt.Poster(g,new Rectangle(left,y-Px(17+boxHeight),Px(42),Px(boxHeight)),4-i);
            }
            TextAt(g,first?"Sua biblioteca":filters[filter],title,new Rectangle(x,y-Px(12),w,Px(40)),Color.White,true);
            TextAt(g,empty,small,new Rectangle(x+15,y+Px(26),w-30,Px(24)),C(0xE9E6F5),true);
            if(first && AddGame!=null)
            {
                add=new Rectangle(x+w/2-78,y+58,156,34);
                LibraryArt.Fill(g,add,Accent);
                TextAt(g,"+  Adicionar jogo", caption,add,C(0x141420),true);
            }
        }

        private void DrawTile(Graphics g,Rectangle r,int i)
        {
            var game=games[i];
            var v=look.View;
            bool wide=ConsoleMode && (v==LibraryView.Portable || v==LibraryView.Mosaic && i>=grid.FirstRow);
            var art=wide ? consoleArt(game.Path,"wide") ?? cover(game) : cover(game);
            bool chosen=i==index;
            bool wood=v==LibraryView.Shelf;
            if(wood)
            {
                LibraryArt.Fill(g,new Rectangle(r.Left+3,r.Top+1,r.Width+3,r.Height+2),Color.FromArgb(85,27,12,5));
                LibraryArt.Fill(g,Rectangle.Inflate(r,3,2),C(0x271F1E));
            }
            var imageBox=r;
            if(v==LibraryView.Default && look.Titles)
            {
                LibraryArt.Fill(g,r,chosen?Theme.Selection:Theme.Panel);
                imageBox.Height=Math.Max(1,r.Height-Px(28));
            }
            if(art!=null)
            {
                if(look.Fit) LibraryArt.Fill(g,imageBox,C(0x0E111B));
                look.DrawCover(g,art,imageBox);
            }
            else
            {
                LibraryArt.Poster(g,imageBox,game.Path.GetHashCode());
                int size=Math.Max(10,Math.Min(Px(55),Math.Min(r.Width,r.Height)*2/5));
                g.DrawImage(icon(game.Path),new Rectangle(r.X+(r.Width-size)/2,r.Y+(r.Height-size)/2-5,size,size));
            }
            if(wood)
            {
                SkinArt.Gradient(g,new Rectangle(r.X,r.Y,9,r.Height),Color.FromArgb(126,8,6,12),Color.FromArgb(0,8,6,12),0);
                LibraryArt.Fill(g,new Rectangle(r.X+4,r.Y,1,r.Height),Color.FromArgb(80,Color.White));
            }
            if(v==LibraryView.Default && look.Titles)
                TextAt(g,game.Name,small,new Rectangle(r.X+Px(6),imageBox.Bottom,r.Width-Px(12),Px(28)),Theme.Text);
            else if(look.Titles || art==null)
            {
                int bar=Math.Min(Px(49),r.Height*2/3);
                SkinArt.Gradient(g,new Rectangle(r.X,r.Bottom-bar,r.Width,bar),Color.FromArgb(0,3,5,12),Color.FromArgb(242,3,5,12),90);
                TextAt(g,game.Name,r.Width<Px(152)?small:caption,new Rectangle(r.X+Px(8),r.Bottom-Px(28),r.Width-Px(16),Px(25)),Color.White);
            }
            if(game.Favorite || v==LibraryView.Portable || i==hover)
            {
                var b=Heart(r);
                using (var shade=new SolidBrush(Color.FromArgb(168,6,8,15))) g.FillEllipse(shade,b);
                TextAt(g,game.Favorite?"♥":"♡",heart,b,game.Favorite?C(0xFF91B5):Color.White,true);
            }
            if(chosen || i==hover)
            {
                using (var pen=new Pen(chosen?Accent:Color.FromArgb(175,Color.White),chosen?Px(3):1))
                using (var frame=SkinArt.Shape(Rectangle.Inflate(r,3,3),v==LibraryView.Gallery?7:3))
                    g.DrawPath(pen,frame);
                if(chosen && Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(r,-3,-3),Color.White,Color.Black);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if(disposing)
            {
                if(background!=null) background.Dispose();
                small.Dispose(); caption.Dispose(); title.Dispose(); headline.Dispose(); heart.Dispose(); tips.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
