using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PlayParaXbox
{
    internal static class LibraryArt
    {
        public static Color C(int hex) { return InterfaceStyle.Rgb(hex); }
        private static readonly int[] Hues = { 0x8552BE, 0x265B86, 0x19938B, 0xCA4E36, 0x4663C2, 0xAB722C, 0xA3376B, 0x396646 };
        public static Color Accent(LibraryView view)
        {
            return view == LibraryView.Portable ? C(0x39E2FA) : view == LibraryView.Mosaic || view == LibraryView.Catalog ?
                C(0x67DC72) : view == LibraryView.Shelf ? C(0xFFDE97) : view == LibraryView.Default ? Theme.Accent : Color.White;
        }

        // A stable palette for shortcuts that have an icon but no cover.
        public static void Poster(Graphics g, Rectangle r, int index)
        {
            Color hue = C(Hues[(index & Int32.MaxValue) % Hues.Length]);
            SkinArt.Gradient(g, r, SkinArt.Blend(hue, Color.White, 18), SkinArt.Blend(hue, C(0x07101D), 76), 61);
            var state = g.Save();
            g.SetClip(r, CombineMode.Intersect);
            using (var light = new SolidBrush(Color.FromArgb(21, Color.White)))
            using (var shade = new SolidBrush(Color.FromArgb(48, C(0x0C0B20))))
            {
                g.FillEllipse(light, r.Left-r.Width/3, r.Top-r.Height/3, r.Width, r.Height);
                g.FillPolygon(shade, new[] { new Point(r.Left, r.Bottom), new Point(r.Right, r.Top+r.Height/4), new Point(r.Right, r.Bottom) });
                g.FillPolygon(light, new[] { new Point(r.Left,r.Bottom), new Point(r.Right, r.Top+r.Height/2), new Point(r.Right,r.Top+r.Height*2/3) });
            }
            g.Restore(state);
        }

        public static void Fill(Graphics g, Rectangle r, Color c)
        {
            using (var b = new SolidBrush(c)) g.FillRectangle(b, r);
        }

        private static void Glow(Graphics g, int x, int y, int w, int h, Color color)
        {
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(x-w, y-h, 2*w, 2*h);
                using (var brush = new PathGradientBrush(path))
                {
                    brush.CenterColor = color;
                    brush.SurroundColors = new[] { Color.FromArgb(0, color) };
                    g.FillPath(brush, path);
                }
            }
        }

        // A small seamless strip of oak with irregular grain. No textures are read from disk.
        private static void Oak(Bitmap image)
        {
            int w = image.Width, h = image.Height;
            var pixels = new int[w*h];
            var rnd = new Random(17);
            var grain = new int[w];
            for (int x = 0; x < w; x++) grain[x] = rnd.Next(-13,14);
            for (int y = 0; y < h; y++)
            {
                double dy = 2*Math.PI*y/h;
                for (int x = 0; x < w; x++)
                {
                    int knot = x%193-93;
                    double u = x + (4*Math.Sin(dy)+3*Math.Cos(x*.023+dy))*Math.Sin(x*.011) +
                        knot*.21*Math.Exp(-knot*knot/1400.0)*(1+Math.Cos(dy*2+x/193));
                    int noise = (int)(Math.Sin(u*.053)*9 + Math.Sin(u*.29)*4 + Math.Sin(u*1.4)*3)
                        + grain[((int)u+w)%w] + rnd.Next(-6,7) + (x/131%3)*5;
                    pixels[y*w+x] = Color.FromArgb(157+noise, 100+noise, 56+noise/2).ToArgb();
                }
            }
            var data = image.LockBits(new Rectangle(0,0,w,h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { Marshal.Copy(pixels, 0, data.Scan0, pixels.Length); }
            finally { image.UnlockBits(data); }
        }

        public static Bitmap Backdrop(LibraryView view)
        {
            var art = new Bitmap(960, 480);
            if (view == LibraryView.Shelf) { Oak(art); return art; }
            using (var g = Graphics.FromImage(art))
            {
                var r = new Rectangle(0, 0, 960, 480);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(C(0x101112));
                if (view == LibraryView.Panorama)
                {
                    SkinArt.Gradient(g,r,C(0x202449),C(0xBC6790),62);
                    Glow(g,720,140,370,245,C(0xF9B18A));
                    g.FillEllipse(Brushes.MistyRose,654,72,116,116);
                    var rnd = new Random(3);
                    for (int i=0; i<100; i++) g.FillEllipse(Brushes.White, rnd.Next(960), rnd.Next(210), 1.7f,1.7f);
                    for (int row=0; row<4; row++)
                    {
                        var points = new Point[36];
                        for (int x=0; x<34; x++)
                            points[x]=new Point(x*30, 170+row*57+(int)(Math.Sin(x*.35+row*2.3)*46)+rnd.Next(-19,19));
                        points[34]=new Point(960,480); points[35]=new Point(0,480);
                        using (var layer = new SolidBrush(SkinArt.Blend(C(0x854F81), C(0x0C1021), row*27)))
                            g.FillPolygon(layer, points);
                    }
                }
                if (view == LibraryView.Portable)
                {
                    g.Clear(C(0x051321));
                    Glow(g,250,70,510,300,C(0x005379));
                    Glow(g,920,272,384,320,C(0x44233A));
                    Glow(g,430,510,610,220,C(0x094053));
                }
                if (view == LibraryView.Mosaic)
                {
                    g.Clear(C(0x050F0A));
                    Glow(g,520,90,690,268,C(0x123923));
                    Glow(g,144,472,500,381,C(0x0C3418));
                    var random = new Random(62);
                    for (int i=0; i<140; ++i)
                    {
                        int x=random.Next(960), y=random.Next(480), s=random.Next(2,13);
                        Glow(g,x,y,s*2,s*2,Color.FromArgb(random.Next(35,130),C(0x29D94D)));
                        Glow(g,x,y,s/2+1,s/2+1,Color.FromArgb(random.Next(48,244),C(0xC2FF97)));
                    }
                }
                if (view == LibraryView.Gallery)
                {
                    g.Clear(C(0x070911));
                    Glow(g,750,120,420,340,C(0x232636));
                    for (int i=0; i<95; i++)
                        using (var p=new Pen(Color.FromArgb(17+i%5,C(0xC4CDED)),1))
                            g.DrawBezier(p, 266,490, 815+i*2,406-i*7, 441+i*3,-396+i*5, 1000,412-i*2);
                }
            }
            return art;
        }

        public static void Board(Graphics g, int width, int bottom, int thickness)
        {
            int d = Math.Max(2,thickness);
            SkinArt.Gradient(g,new Rectangle(0,bottom-d,width,d),Color.FromArgb(0,Color.Black),Color.FromArgb(105,Color.Black),90);
            SkinArt.Gradient(g,new Rectangle(0,bottom,width,d),C(0xEAC084),C(0xAA632D),90);
            SkinArt.Gradient(g,new Rectangle(0,bottom+d,width,d*2),Color.FromArgb(160,Color.Black),Color.FromArgb(0,Color.Black),90);
        }

        public static Bitmap Sample(LibraryView view)
        {
            var image = new Bitmap(286,146);
            using (var g = Graphics.FromImage(image))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var paper = Backdrop(view)) g.DrawImage(paper, 0,0,286,146);
                bool sidebar = view==LibraryView.Default || view==LibraryView.Catalog;
                int left=sidebar?76:10, top=24, cols=5, height=43, gap=6;
                if (sidebar)
                {
                    Fill(g, new Rectangle(0,0,66,146),view==LibraryView.Default?Theme.Panel:C(0x232323));
                    for(int k=0;k<6;k++) Fill(g,new Rectangle(9,17+17*k,k==0?44:34,4), k==0?Accent(view):C(0x838995));
                }
                if(view==LibraryView.Default)
                {
                    SkinArt.Gradient(g,new Rectangle(76,8,200,45),Theme.Selection,Theme.Border,25);
                    height=66; top=67; cols=4;
                }
                if(view==LibraryView.Portable){ cols=4; height=36; }
                if(view==LibraryView.Panorama){ top=96; cols=6; height=39; }
                if(view==LibraryView.Mosaic){ top=53; cols=6; height=39; }
                if(view==LibraryView.Shelf){ cols=7; height=49; top=13; gap=9; }
                if(view==LibraryView.Catalog){ cols=5; height=35; }
                if(view!=LibraryView.Shelf)
                    Fill(g,new Rectangle(left,view==LibraryView.Panorama?49:12,63,view==LibraryView.Panorama?10:5),Color.White);
                for(int row=0;row<3;row++)
                {
                    if(view==LibraryView.Panorama && row>0) break;
                    int w=(286-2*gap-left)/cols;
                    int y=top+row*(height+(view==LibraryView.Shelf?19:gap));
                    if(view==LibraryView.Shelf) Board(g,286,y+height,6);
                    for(int col=0;col<cols;col++)
                    {
                        var box=new Rectangle(left+col*w,y,w-gap,height);
                        if(row==0 && view==LibraryView.Mosaic)
                        {
                            if(col==1) continue;
                            if(col==0) box=new Rectangle(left,y-w,w*2-gap,height+w);
                        }
                        if(view==LibraryView.Mosaic && row>0)
                        {
                            if(col%2!=0) continue;
                            box.Width+=w;
                        }
                        if(view==LibraryView.Panorama && col==0){box.Y-=18;box.Height+=18;}
                        Poster(g,box,col+row*3);
                        if(row==0 && col==0) using(var pen=new Pen(Accent(view),3)) g.DrawRectangle(pen,box);
                    }
                }
            }
            return image;
        }
    }
}
