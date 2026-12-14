using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace PlayParaXbox
{
    public sealed class PadOptions
    {
        public string Key = "", Name = "";
        public int ColorIndex = -1;
        public bool Enabled, InvertLX, InvertLY, InvertRX, InvertRY;
        public int Left = 100, Right = 100, TriggerL = 100, TriggerR = 100, Vibration = 100;
        // -1 preserva o centro e a zona morta originais de cada eixo.
        public int ZoneL = -1, ZoneR = -1;
        internal static readonly Color[] Palette = { Color.FromArgb(97,183,255), Color.FromArgb(255,113,133),
            Color.FromArgb(78,225,164), Color.FromArgb(255,206,90), Color.FromArgb(198,153,255), Color.FromArgb(255,159,94) };
        internal bool Valid
        {
            get
            {
                return Name != null && Name.Length <= 22 && !Name.Any(Char.IsControl) && Key != null &&
                    ColorIndex >= -1 && ColorIndex < Palette.Length && Vibration >= 0 && Vibration <= 100 &&
                    ZoneL >= -1 && ZoneL <= 45 && ZoneR >= -1 && ZoneR <= 45 &&
                    new[]{ Left, Right, TriggerL, TriggerR }.All(n => n >= 25 && n <= 200);
            }
        }
        internal PadOptions Copy() { return (PadOptions)MemberwiseClone(); }
        internal static string DeviceKey(InputDevice pad)
        {
            return PlayData.Id(pad.ProfileKey + "|" + (pad.ProfileInstance ?? pad.Key));
        }
        internal static string EntryKey(ControllerEntry row)
        {
            return row.Direct ? PlayData.Id((row.Phone ? "phone/" : "slot/") + row.Slot) : row.Device.TuningKey;
        }
        private static short Axis(short value, StickCalibration calibration, int i, int zone, int gain, bool invert)
        {
            var axis = calibration == null ? null : calibration.GetAxis(i);
            int n;
            if (zone < 0) n = StickCalibration.Apply(value, axis);
            else
            {
                int center = axis == null ? 0 : axis.Center;
                int delta = value - center, range = 32767 - Math.Sign(delta) * center;
                int dead = range * zone / 100;
                n = Math.Sign(delta) * Math.Max(0, Math.Min(range, Math.Abs(delta)) - dead) * 32767 / (range - dead);
            }
            return (short)Math.Max(-32767, Math.Min(32767, n * (invert ? -gain : gain) / 100));
        }
        internal void Apply(ref XboxReport r, StickCalibration calibration)
        {
            if (!Enabled) { r.NormalizeAxes(calibration); return; }
            r.LX = Axis(r.LX,calibration,0,ZoneL,Left,InvertLX);
            r.LY = Axis(r.LY,calibration,1,ZoneL,Left,InvertLY);
            r.RX = Axis(r.RX,calibration,2,ZoneR,Right,InvertRX);
            r.RY = Axis(r.RY,calibration,3,ZoneR,Right,InvertRY);
            r.LT = (byte)Math.Min(255,r.LT * TriggerL / 100);
            r.RT = (byte)Math.Min(255,r.RT * TriggerR / 100);
        }
    }

    public sealed class PlaySession
    {
        public string Profile, Game, Title;
        public long Utc;
        public int Seconds;
        [XmlIgnore] public DateTime Local { get { return new DateTime(Utc,DateTimeKind.Utc).ToLocalTime(); } }
        internal int Within(DateTime start, DateTime end)
        {
            long a = Math.Max(Utc,start.ToUniversalTime().Ticks);
            long b = Math.Min(Utc + Seconds * TimeSpan.TicksPerSecond,end.ToUniversalTime().Ticks);
            return (int)(Math.Max(0,b-a)/TimeSpan.TicksPerSecond);
        }
    }

    public sealed class ArtworkSet
    {
        public string Game;
        public string Wide, Logo, Background, Icon;
        internal IEnumerable<string> Files() { return new[]{Wide,Logo,Background,Icon}.Where(p=>p!=null); }
    }

    public sealed class PlayData
    {
        internal const string FileName = "experiencia.xml";
        public bool BootConsole, KeyboardOnly, ReduceMotion, Overlay, Record;
        public int Sound;
        public string Profile = "Principal";
        public List<string> Profiles = new List<string>();
        public List<PadOptions> Pads = new List<PadOptions>();
        public List<PlaySession> History = new List<PlaySession>();
        public List<ArtworkSet> Artwork = new List<ArtworkSet>();
        internal string Folder;
        internal string Error;
        internal static string Id(string value)
        {
            using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value.ToUpperInvariant()))).Replace("-","");
        }
        internal static PlayData Load(string folder, bool strict=false)
        {
            string file = Path.Combine(folder,FileName);
            PlayData data = new PlayData();
            if(File.Exists(file))
            {
                try
                {
                    using(var reader=XmlReader.Create(file,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,
                        XmlResolver=null, MaxCharactersInDocument=8000000 }))
                        data=(PlayData)new XmlSerializer(typeof(PlayData)).Deserialize(reader);
                    if(!data.Valid()) throw new InvalidDataException("Dados de experiência inválidos.");
                }
                catch(Exception ex)
                {
                    if(strict) throw new InvalidDataException("Confira o arquivo experiencia.xml.",ex);
                    data=new PlayData { Error="Não foi possível ler experiencia.xml. O original foi preservado. "+ex.GetBaseException().Message };
                }
            }
            if(data.Profiles.Count==0) data.Profiles.Add("Principal");
            data.Folder=folder;
            return data;
        }
        private bool Valid()
        {
            Guid key;
            return Sound>=0 && Sound<=2 && Profiles.Count>0 && Profiles.Contains(Profile) &&
                Profiles.All(n=>!String.IsNullOrWhiteSpace(n) && n.Length<=28 && !n.Any(Char.IsControl)) &&
                Profiles.Distinct(StringComparer.OrdinalIgnoreCase).Count()==Profiles.Count &&
                Pads.All(p=>p!=null && p.Valid) && History.All(s=>s!=null && s.Utc>=0 && s.Utc<DateTime.MaxValue.Ticks &&
                s.Seconds>=0 && s.Title!=null && s.Game!=null && Profiles.Contains(s.Profile)) &&
                Artwork.All(a=>a!=null && a.Game!=null && a.Files().All(f=>Guid.TryParseExact(f,"N",out key)));
        }
        internal void Save()
        {
            if(Error!=null) throw new IOException(Error);
            if(!Valid()) throw new InvalidDataException("Confira o perfil e os ajustes do jogador.");
            BackupStore.WriteFile(Path.Combine(Folder,FileName),temp=>{
                using(var stream=File.Create(temp)) new XmlSerializer(typeof(PlayData)).Serialize(stream,this);
                if(new FileInfo(temp).Length>7800000) throw new IOException("Exporte o backup e limpe parte do histórico.");
            });
        }
        internal PadOptions Pad(string key)
        {
            return Pads.FirstOrDefault(p=>p.Key==key);
        }
        internal void SetPad(PadOptions value)
        {
            var previous=Pad(value.Key);
            Pads.Remove(previous);
            Pads.Add(value);
            try { Save(); }
            catch { Pads.Remove(value); if(previous!=null) Pads.Add(previous); throw; }
        }
        internal void Move(string from,string to)
        {
            string id=Id(from),next=Id(to);
            foreach(var s in History.Where(s=>s.Game==id)) s.Game=next;
            foreach(var a in Artwork.Where(a=>a.Game==id)) a.Game=next;
        }
        internal static string Time(long seconds)
        {
            if(seconds<60) return seconds+" s";
            return seconds<3600 ? (seconds/60)+" min" : (seconds/3600)+" h "+(seconds/60%60).ToString("00")+" min";
        }
    }
}
