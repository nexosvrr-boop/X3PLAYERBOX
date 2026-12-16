using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal enum Wall { Tema, Aurora, Ondas, Liso, Foto }

    // Styles are values. A dialog keeps its draft separate from the user's saved profile.
    internal sealed partial class InterfaceStyle
    {
        private const int MaxProfile = 4 * 1024 * 1024;
        private readonly InterfaceStyle parent;
        internal InterfaceStyle Basis { get { return parent ?? this; } }
        internal readonly Color Tint, Ground;
        internal readonly Wall Wallpaper;
        internal readonly int Strength = 56;
        internal readonly bool Animate = true, Splash = true;
        internal readonly byte[] Photo;
        internal bool Motion { get { return Animate && SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast; } }

        private InterfaceStyle(InterfaceStyle basis, Color tint, Color ground, Wall wall, int strength,
            bool animate, bool splash, byte[] photo)
        {
            parent = basis;
            Name = basis.Name;
            Id = basis.Id;
            Text = basis.Text;
            Tint = tint;
            Ground = ground;
            Wallpaper = wall;
            Strength = strength;
            Animate = animate;
            Splash = splash;
            Photo = wall == Wall.Foto ? photo : null;
            Background = ground.IsEmpty ? basis.Background : ground;
            Accent = tint.IsEmpty ? basis.Accent : tint;
            Panel = ground.IsEmpty ? basis.Panel : SkinArt.Blend(Background,Text,8);
            Muted = ground.IsEmpty ? basis.Muted : SkinArt.Blend(Text,Background,25);
            Border = ground.IsEmpty && tint.IsEmpty ? basis.Border : SkinArt.Blend(Panel,Accent,34);
            Selection = ground.IsEmpty && tint.IsEmpty ? basis.Selection : SkinArt.Blend(Panel,Accent,25);
            Light = ground.IsEmpty && tint.IsEmpty ? basis.Light : SkinArt.Blend(Background,Accent,28);
        }

        internal static InterfaceStyle Create(InterfaceStyle basis, Color tint, Color ground, Wall wall,
            int strength, bool animate, bool splash, byte[] photo)
        {
            basis = basis.Basis;
            strength = Math.Max(0, Math.Min(100, strength));
            if (!Enum.IsDefined(typeof(Wall),wall) || wall == Wall.Foto && photo == null) wall = Wall.Tema;
            if (tint.IsEmpty && ground.IsEmpty && wall == Wall.Tema && strength == 56 && animate && splash)
                return basis;
            return new InterfaceStyle(basis, Readable(tint,true), Readable(ground,false), wall, strength, animate, splash, photo);
        }

        // Keep text and controls legible even when the user picks black for accents or white for the canvas.
        internal static Color Readable(Color color, bool light)
        {
            if (color.IsEmpty) return color;
            color = Rgb(color.ToArgb() & 0xffffff);
            for (int i=0; i<32; i++)
            {
                double y = .2126*Linear(color.R) + .7152*Linear(color.G) + .0722*Linear(color.B);
                if (light ? y >= .51 : y <= .035) return color;
                color = SkinArt.Blend(color,light ? Color.White : Color.Black,10);
            }
            return light ? Color.White : Color.Black;
        }

        private static double Linear(int channel)
        {
            double c=channel / 255.0;
            return c<=.04045 ? c/12.92 : Math.Pow((c+.055)/1.055,2.4);
        }

        internal static string Hex(Color color)
        {
            return color.IsEmpty ? "-" : "#" + (color.ToArgb() & 0xffffff).ToString("X6", CultureInfo.InvariantCulture);
        }

        internal static bool TryHex(string s, out Color color)
        {
            color = Color.Empty;
            if (s.StartsWith("#")) s = s.Substring(1);
            int n;
            if (s.Length != 6 || !Int32.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture,out n)) return false;
            color = Rgb(n);
            return true;
        }

        private static Color ReadColor(string s)
        {
            Color color;
            if (s == "-") return Color.Empty;
            if (!TryHex(s,out color)) throw new InvalidDataException();
            return color;
        }

        public static InterfaceStyle Load(string folder)
        {
            try
            {
                string path = Path.Combine(folder,FileName);
                if (!File.Exists(path) || new FileInfo(path).Length > MaxProfile) return Default;
                string[] lines = File.ReadAllLines(path);
                if (lines.Length == 0) return Default;
                var basis = All.FirstOrDefault(s => s.Id == lines[0].Trim());
                if (basis == null) return Default;
                if (lines.Length == 1) return basis;
                var fields = lines[1].Split('|');
                int level;
                Wall wall;
                if (fields.Length != 7 || fields[0] != "visual1" || !Enum.TryParse(fields[3],false,out wall) ||
                    !Enum.IsDefined(typeof(Wall),wall) || !Int32.TryParse(fields[4],out level) || level<0 || level>100 ||
                    (fields[5]!="1" && fields[5]!="0") || (fields[6]!="1" && fields[6]!="0")) return basis;
                byte[] photo = null;
                if (wall == Wall.Foto && lines.Length==3)
                {
                    try { photo = Convert.FromBase64String(lines[2]); }
                    catch (FormatException) { photo = null; }
                    if (!WallImage.DimensionsAllowed(photo,1920,1080)) photo = null;
                }
                return Create(basis,ReadColor(fields[1]),ReadColor(fields[2]),wall,level,fields[5]=="1",fields[6]=="1",photo);
            }
            catch (IOException) { }
            catch (InvalidDataException) { }
            catch (FormatException) { }
            catch (UnauthorizedAccessException) { }
            return Default;
        }

        public void Save(string folder)
        {
            var value = Id;
            if (parent != null)
            {
                value += "\r\nvisual1|" + Hex(Tint) + "|" + Hex(Ground) + "|" + Wallpaper + "|" +
                    Strength.ToString(CultureInfo.InvariantCulture) + "|" + (Animate?"1":"0") + "|" + (Splash?"1":"0");
                if (Photo != null) value += "\r\n" + Convert.ToBase64String(Photo);
            }
            if (value.Length > MaxProfile) throw new IOException("A imagem é grande demais. Escolha outra.");
            BackupStore.WriteFile(Path.Combine(folder,FileName), path => File.WriteAllText(path,value));
        }
    }

    internal static class WallImage
    {
        // Read dimensions before handing a local image or imported backup to GDI+.
        internal static bool DimensionsAllowed(byte[] data, int maxWidth, int maxHeight)
        {
            if (data == null || data.Length < 24) return false;
            int w=0, h=0;
            if (data[0]==137 && data[1]==80 && data[2]==78 && data[3]==71 &&
                data[4]==13 && data[5]==10 && data[6]==26 && data[7]==10 &&
                data[12]=='I' && data[13]=='H' && data[14]=='D' && data[15]=='R')
            {
                w = System.Net.IPAddress.NetworkToHostOrder(BitConverter.ToInt32(data,16));
                h = System.Net.IPAddress.NetworkToHostOrder(BitConverter.ToInt32(data,20));
            }
            else if (data[0]==255 && data[1]==216)
            {
                int i=2;
                while (i+8 < data.Length && data[i++]==255)
                {
                    int marker=data[i++];
                    if (marker==0xda || marker==0xd9) return false;
                    int length=data[i]*256+data[i+1];
                    if (length<2 || i+length>data.Length) return false;
                    if (length>=8 && marker>=0xc0 && marker<=0xc3)
                    {
                        h=data[i+3]*256+data[i+4];
                        w=data[i+5]*256+data[i+6];
                        break;
                    }
                    i+=length;
                }
            }
            return w>0 && h>0 && w<=maxWidth && h<=maxHeight && (long)w*h<=32000000;
        }

        internal static byte[] Import(string path)
        {
            byte[] bytes;
            using (var file=File.OpenRead(path))
            {
                if (file.Length>24*1024*1024) throw new InvalidDataException("Escolha uma imagem de até 24 MB.");
                using (var reader=new BinaryReader(file)) bytes=reader.ReadBytes((int)file.Length);
            }
            if (!DimensionsAllowed(bytes,8192,8192))
                throw new InvalidDataException("Use PNG ou JPEG com até 32 megapixels e 8192 pixels por lado.");
            using (var input=new MemoryStream(bytes,false))
            using (var image=Image.FromStream(input,false,true))
            {
                double scale=Math.Min(1,Math.Min(1920.0/image.Width,1080.0/image.Height));
                using (var bitmap=new Bitmap(Math.Max(1,(int)(image.Width*scale)),Math.Max(1,(int)(image.Height*scale))))
                using (var output=new MemoryStream())
                {
                    using (var g=Graphics.FromImage(bitmap))
                    {
                        g.Clear(Color.Black);
                        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        g.DrawImage(image,new Rectangle(Point.Empty,bitmap.Size));
                    }
                    bitmap.Save(output,ImageFormat.Jpeg);
                    return output.ToArray();
                }
            }
        }

        internal static void Cover(Graphics g, Image image, Rectangle area)
        {
            float scale=Math.Max(area.Width/(float)image.Width,area.Height/(float)image.Height);
            float w=area.Width/scale, h=area.Height/scale;
            g.DrawImage(image, area, (image.Width-w)/2, (image.Height-h)/2, w,h, GraphicsUnit.Pixel);
        }

        internal static Bitmap Render(InterfaceStyle look, Size size)
        {
            if (size.Width<=0 || size.Height<=0 || look.Wallpaper==Wall.Liso) return null;
            var result=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            var area=new Rectangle(Point.Empty,size);
            using (var g=Graphics.FromImage(result))
            {
                g.Clear(look.Background);
                if (look.Wallpaper==Wall.Foto && look.Photo!=null)
                {
                    try
                    {
                        using (var input=new MemoryStream(look.Photo,false))
                        using (var image=Image.FromStream(input,false,true)) Cover(g,image,area);
                    }
                    catch (Exception ex)
                    {
                        if (!(ex is ArgumentException || ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException)) throw;
                        g.Clear(look.Background);
                    }
                }
                else if (look.Wallpaper==Wall.Tema && look.Basis!=InterfaceStyle.Default)
                {
                    using (var theme=SkinArt.Backdrop(look))
                        if (theme!=null) g.DrawImage(theme,area);
                }
                else BrandArt.Aurora(g,area,look.Accent,look.Wallpaper!=Wall.Aurora);
                int amount=look.Wallpaper==Wall.Foto ? 40 : 74;
                if (look.Wallpaper==Wall.Tema)
                    amount=look.Basis==InterfaceStyle.Default ? 38 : 200-look.Strength;
                int opacity=255*look.Strength*amount/10000;
                using (var shade=new SolidBrush(Color.FromArgb(255-opacity,look.Background))) g.FillRectangle(shade,area);
                // The left side contains status and controller readings, including on very light photos.
                int veil=look.Wallpaper==Wall.Foto ? 176 : 110;
                SkinArt.Gradient(g,area,Color.FromArgb(veil,look.Background),Color.FromArgb(0,look.Background),0);
            }
            return result;
        }
    }
}
