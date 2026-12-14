using System;
using System.Drawing;
using System.Windows.Forms;

namespace PlayParaXbox
{
    // Painting, hit testing, keyboard movement and scrolling share the same geometry.
    // Compute cells by index so large collections don't need a Control for every game.
    internal sealed class LibraryGrid
    {
        public readonly LibraryView View;
        public readonly int Width, Height, Sidebar, Columns, FirstRow, RowHeight, Header, TotalHeight, WindowStart;
        private readonly int left, step, gap, tileHeight, featured, count, selected, consolePad;

        public static float ScreenScale(int width, int height)
        {
            return Math.Max(1f, Math.Min(width/1100f, height/460f));
        }

        public LibraryGrid(LibraryLook look, int width, int height, int count, int selected, int firstShown = -1, bool console = false)
        {
            View = look.View;
            this.count=count;
            this.selected=selected;
            int size=look.SizeIndex;
            Width=Math.Max(260,width);
            Height=Math.Max(175,height);
            float scale=console ? ScreenScale(Width,Height) : 1f;
            bool standard=View==LibraryView.Default;
            Sidebar=View==LibraryView.Catalog || standard ? Math.Min((int)(215*scale), Math.Max(136,Width/5)) : 0;
            int pad=(int)((Width>=930 ? 24 : 16)*scale);
            left=Sidebar+pad;
            gap=(int)(12*scale);
            Header=(int)((standard ? 110 : View==LibraryView.Gallery ? 78 : 56)*scale);
            int target=(int)((View==LibraryView.Portable ? 184+size*52 : View==LibraryView.Catalog ?
                108+size*30 : View==LibraryView.Shelf ? 98+size*33 : standard ? 104+size*31 : 145+size*50)*scale);
            if (View==LibraryView.Panorama)
            {
                Header=0;
                left=(int)(52*scale);
                consolePad=(int)(22*scale);
                int room=Width-left*2;
                Columns=Math.Max(1,(room+gap)/(int)((82+size*23)*scale));
                step=Math.Min((room+gap)/Columns,Height/3);
                tileHeight=step-gap;
                featured=Math.Min((int)(22*scale), tileHeight/4);
                // Keep visible covers under the pointer between the two clicks of a double-click.
                int start = firstShown < 0 ? selected - Columns / 2 :
                    Math.Max(selected - Columns + 1, Math.Min(selected, firstShown));
                WindowStart = Math.Max(0, Math.Min(start, count - Columns));
                FirstRow=Columns;
                RowHeight=Height;
                TotalHeight=Height;
                return;
            }
            if (View==LibraryView.Shelf) { gap=(int)(24*scale); Header=gap; }
            int usable=Width-left-pad+gap;
            Columns=Math.Max(1,(usable+target/2)/target);
            if (View==LibraryView.Mosaic) Columns=Math.Max(2, usable/(int)((188+size*60)*scale));
            step=usable/Columns;
            tileHeight=step-gap;
            if(View==LibraryView.Portable) tileHeight=tileHeight*3/5;
            if(View==LibraryView.Shelf) tileHeight=Math.Min(tileHeight*3/2,(int)(256*scale));
            if(standard) tileHeight=tileHeight*3/2+(look.Titles ? (int)(28*scale) : 0);
            if(console) tileHeight=Math.Min(tileHeight,Height-Header-10);
            RowHeight=tileHeight+(View==LibraryView.Shelf ? (int)(41*scale) : gap);
            if (View==LibraryView.Mosaic)
            {
                tileHeight=Math.Min((step-gap)/2, Height/4);
                RowHeight=tileHeight+gap;
                featured=2*tileHeight+gap;
                FirstRow=1+2*(Columns-1);
            }
            else FirstRow=Columns;
            int rows=Math.Max(0,(count-FirstRow+Columns-1)/Columns);
            TotalHeight=Header+(featured>0?featured+gap:RowHeight)+rows*RowHeight+6;
        }

        public Rectangle Cell(int index)
        {
            if (View==LibraryView.Panorama)
            {
                if(index<WindowStart || index>=WindowStart+Columns) return Rectangle.Empty;
                var box = new Rectangle(left+(index-WindowStart)*step,Height-consolePad-tileHeight,step-gap,tileHeight);
                if(index==selected) { box.Y-=featured; box.Height+=featured; }
                return box;
            }
            if (View==LibraryView.Mosaic && index<FirstRow)
            {
                int x = left+(index==0?0:step+(index-1)*((step+1)/2));
                return new Rectangle(x,Header+(index==0?0:featured-tileHeight),
                    index==0?step-gap:step/2-gap,tileHeight*(index==0?2:1)+(index==0?gap:0));
            }
            int n=index<FirstRow?index:index-FirstRow;
            int y=Header+(index<FirstRow?0:featured>0?featured+gap:RowHeight)+(n/Columns)*RowHeight;
            return new Rectangle(left+n%Columns*step,y,step-gap,tileHeight);
        }

        public int FirstVisible(int offset)
        {
            if (View==LibraryView.Panorama) return WindowStart;
            return Math.Max(0,((offset-Header)/RowHeight-2)*Columns);
        }

        public int EndVisible(int offset)
        {
            if (View==LibraryView.Panorama) return Math.Min(count,WindowStart+Columns);
            return Math.Min(count,FirstRow + Columns*(2+(offset+Height)/RowHeight));
        }

        public int Move(int index, Keys key)
        {
            int next=index;
            if (key==Keys.Home) next=0;
            if (key==Keys.End) next=count-1;
            if (key==Keys.Left) next--;
            if (key==Keys.Right) next++;
            if (key==Keys.PageUp || key==Keys.PageDown)
                next+=(key==Keys.PageUp?-1:1)*Math.Max(1,Height/RowHeight)*Columns;
            if (key==Keys.Up || key==Keys.Down)
            {
                bool up=key==Keys.Up;
                if(View==LibraryView.Panorama) next+=up?-1:1;
                else if (index<FirstRow)
                {
                    if(!up && count>FirstRow) next=FirstRow+(View==LibraryView.Mosaic?(index+1)/2:index);
                }
                else if(up && index<FirstRow+Columns)
                    next=View==LibraryView.Mosaic ? Math.Max(0,(index-FirstRow)*2-1) : index-FirstRow;
                else if (up || (index-FirstRow)/Columns<(count-1-FirstRow)/Columns)
                    next+=up?-Columns:Columns;
            }
            return Math.Min(count-1,Math.Max(0,next));
        }
    }
}
