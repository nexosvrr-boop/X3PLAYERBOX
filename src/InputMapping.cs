using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;

namespace PlayParaXbox
{
    public enum Control
    {
        Cross, Circle, Square, Triangle, Up, Down, Left, Right,
        L1, R1, Select, Start, L3, R3, PS, L2, R2, LX, LY, RX, RY
    }

    internal struct XboxReport : IEquatable<XboxReport>
    {
        public const ushort GuideButton = 0x0400;
        private static readonly ushort[] ButtonMasks =
        {
            0x1000, 0x2000, 0x4000, 0x8000, 1, 2, 4, 8,
            0x0100, 0x0200, 0x0020, 0x0010, 0x0040, 0x0080, GuideButton
        };

        public ushort Buttons;
        public short LX, LY, RX, RY;
        public byte LT, RT;

        public void Set(Control control, int value)
        {
            if ((int)control < ButtonMasks.Length)
            {
                ushort mask = ButtonMasks[(int)control];
                Buttons = value >= 16384 ? (ushort)(Buttons | mask) : (ushort)(Buttons & ~mask);
                return;
            }

            switch (control)
            {
                case Control.L2: LT = (byte)(value * 255 / 32767); break;
                case Control.R2: RT = (byte)(value * 255 / 32767); break;
                case Control.LX: LX = ClampAxis(value); break;
                case Control.LY: LY = ClampAxis(value); break;
                case Control.RX: RX = ClampAxis(value); break;
                case Control.RY: RY = ClampAxis(value); break;
            }
        }

        public bool IsActive(Control control)
        {
            if (control < Control.L2)
                return (Buttons & ButtonMasks[(int)control]) != 0;
            switch (control)
            {
                case Control.L2: return LT > 16;
                case Control.R2: return RT > 16;
                case Control.LX: return Math.Abs((int)LX) > 4096;
                case Control.LY: return Math.Abs((int)LY) > 4096;
                case Control.RX: return Math.Abs((int)RX) > 4096;
                case Control.RY: return Math.Abs((int)RY) > 4096;
                default: return false;
            }
        }

        private static short ClampAxis(int value)
        {
            return (short)Math.Max(-32767, Math.Min(32767, value));
        }

        public void NormalizeAxes(StickCalibration calibration)
        {
            LX = StickCalibration.Apply(LX, calibration == null ? null : calibration.GetAxis(0));
            LY = StickCalibration.Apply(LY, calibration == null ? null : calibration.GetAxis(1));
            RX = StickCalibration.Apply(RX, calibration == null ? null : calibration.GetAxis(2));
            RY = StickCalibration.Apply(RY, calibration == null ? null : calibration.GetAxis(3));
        }

        public bool Equals(XboxReport other)
        {
            return Buttons == other.Buttons && LX == other.LX && LY == other.LY
                && RX == other.RX && RY == other.RY && LT == other.LT && RT == other.RT;
        }
    }

    public enum InputKind { Button, Hat, Axis }

    public sealed class Binding
    {
        public Control Control { get; set; }
        public InputKind Kind { get; set; }
        public int Index { get; set; }
        public int Direction { get; set; }
        public int Neutral { get; set; }

        internal bool Matches(Binding other)
        {
            return Kind == other.Kind && Index == other.Index
                && (Direction == other.Direction || Control >= Control.LX || other.Control >= Control.LX);
        }

        internal int Read(RawState state)
        {
            switch (Kind)
            {
                case InputKind.Button:
                    return state.Buttons[Index] ? 32767 : 0;
                case InputKind.Hat:
                    return (state.Hats[Index] & Direction) != 0 ? 32767 : 0;
                case InputKind.Axis:
                    int delta = (state.Axes[Index] - Neutral) * Direction;
                    int sign = delta < 0 ? -Direction : Direction;
                    int span = sign > 0 ? 32767 - Neutral : Neutral + 32768;
                    int amount = delta * 32767 / Math.Max(span, 1);
                    return Math.Max(Control >= Control.LX ? -32767 : 0, Math.Min(32767, amount));
                default:
                    return 0;
            }
        }

        internal bool Fits(RawState state)
        {
            if (Index < 0 || (Control >= Control.LX && Kind != InputKind.Axis))
                return false;

            switch (Kind)
            {
                case InputKind.Button: return Index < state.Buttons.Length && Direction == 0;
                case InputKind.Hat: return Index < state.Hats.Length
                    && (Direction == 1 || Direction == 2 || Direction == 4 || Direction == 8);
                case InputKind.Axis: return Index < state.Axes.Length && Math.Abs((long)Direction) == 1
                    && Neutral >= short.MinValue && Neutral <= short.MaxValue
                    && (Control < Control.LX || Math.Abs(Neutral) <= 12000);
                default: return false;
            }
        }
    }

    internal sealed class RawState
    {
        public readonly short[] Axes;
        public readonly bool[] Buttons;
        public readonly byte[] Hats;

        public RawState(int axes, int buttons, int hats)
        {
            Axes = new short[axes];
            Buttons = new bool[buttons];
            Hats = new byte[hats];
        }

        public bool IsNeutral(short[] neutral)
        {
            return !Buttons.Any(value => value) && !Hats.Any(value => value != 0)
                && !Axes.Where((value, index) => Math.Abs(value - neutral[index]) > 8500).Any();
        }

        public Binding Capture(Control control, short[] neutral, bool[] heldButtons = null, byte[] heldHats = null)
        {
            if (control < Control.LX)
            {
                for (int i = 0; i < Buttons.Length; i++)
                    if (Buttons[i] && (heldButtons == null || !heldButtons[i]))
                        return new Binding { Control = control, Kind = InputKind.Button, Index = i };

                for (int i = 0; i < Hats.Length; i++)
                    if ((heldHats == null || Hats[i] != heldHats[i])
                        && (Hats[i] == 1 || Hats[i] == 2 || Hats[i] == 4 || Hats[i] == 8))
                        return new Binding { Control = control, Kind = InputKind.Hat, Index = i, Direction = Hats[i] };
            }

            int axis = -1;
            int largest = 19000;
            for (int i = 0; i < Axes.Length; i++)
            {
                int movement = Math.Abs(Axes[i] - neutral[i]);
                if (movement > largest && (control < Control.LX || Math.Abs(neutral[i]) <= 12000))
                {
                    largest = movement;
                    axis = i;
                }
            }
            return axis < 0 ? null : new Binding
            {
                Control = control, Kind = InputKind.Axis, Index = axis,
                Neutral = neutral[axis], Direction = Math.Sign(Axes[axis] - neutral[axis])
            };
        }
    }

    public sealed class MappingProfile
    {
        [XmlAttribute]
        public string Device { get; set; }
        [XmlAttribute]
        public string Instance { get; set; }
        [XmlAttribute, System.ComponentModel.DefaultValue(false)]
        public bool UseAutomatic { get; set; }
        public List<Binding> Bindings { get; set; }
        public StickCalibration Calibration { get; set; }

        internal bool Fits(RawState state)
        {
            return Bindings != null && (UseAutomatic || Bindings.Count > 0)
                && Bindings.All(binding => binding != null && binding.Fits(state))
                && Bindings.Select(binding => binding.Control).Distinct().Count() == Bindings.Count;
        }

        internal XboxReport Read(RawState state)
        {
            var report = new XboxReport();
            Apply(ref report, state);
            report.NormalizeAxes(Calibration);
            return report;
        }

        internal void Apply(ref XboxReport report, RawState state)
        {
            foreach (Binding binding in Bindings)
                report.Set(binding.Control, binding.Read(state));
        }
    }

    internal static class AutomaticMappings
    {
        private static readonly MappingProfile ShanWanPs3 = new MappingProfile
        {
            Bindings = new List<Binding>
            {
                Button(Control.Select, 0), Button(Control.L3, 1), Button(Control.R3, 2), Button(Control.Start, 3),
                Button(Control.Up, 4), Button(Control.Right, 5), Button(Control.Down, 6), Button(Control.Left, 7),
                Button(Control.L2, 8), Button(Control.R2, 9), Button(Control.L1, 10), Button(Control.R1, 11),
                Button(Control.Triangle, 12), Button(Control.Circle, 13), Button(Control.Cross, 14),
                Button(Control.Square, 15), Button(Control.PS, 16),
                Axis(Control.LX, 0, 1), Axis(Control.LY, 1, -1), Axis(Control.RX, 2, 1), Axis(Control.RY, 3, -1)
            }
        };

        private static readonly MappingProfile ShanWanTwinUsb = new MappingProfile
        {
            Bindings = new List<Binding>
            {
                Button(Control.Triangle, 0), Button(Control.Circle, 1), Button(Control.Cross, 2), Button(Control.Square, 3),
                Button(Control.L1, 4), Button(Control.R1, 5), Button(Control.L2, 6), Button(Control.R2, 7),
                Button(Control.Select, 8), Button(Control.Start, 9), Button(Control.L3, 10), Button(Control.R3, 11),
                Hat(Control.Up, 1), Hat(Control.Right, 2), Hat(Control.Down, 4), Hat(Control.Left, 8),
                Axis(Control.LX, 0, 1), Axis(Control.LY, 1, -1), Axis(Control.RX, 2, 1), Axis(Control.RY, 3, -1)
            }
        };

        public static MappingProfile Find(string hardwareId, RawState state)
        {
            if (state.Axes.Length != 4)
                return null;

            // O nome muda conforme o driver. O mapa manual de fábrica exige a topologia conhecida.
            if (hardwareId == "054C:0268" && state.Buttons.Length == 19 && state.Hats.Length == 0)
                return ShanWanPs3;
            if (hardwareId == "2563:0555" && state.Buttons.Length == 12 && state.Hats.Length == 1)
                return ShanWanTwinUsb;
            return null;
        }

        private static Binding Button(Control control, int index)
        {
            return new Binding { Control = control, Kind = InputKind.Button, Index = index };
        }

        private static Binding Axis(Control control, int index, int direction)
        {
            return new Binding { Control = control, Kind = InputKind.Axis, Index = index, Direction = direction };
        }

        private static Binding Hat(Control control, int direction)
        {
            return new Binding { Control = control, Kind = InputKind.Hat, Direction = direction };
        }
    }

    internal sealed class ProfileStore
    {
        private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(List<MappingProfile>));
        private readonly string file;
        private List<MappingProfile> profiles = new List<MappingProfile>();
        public string LoadError { get; private set; }

        public ProfileStore(string file)
        {
            this.file = file;
            if (!File.Exists(file))
                return;

            try
            {
                using (var reader = XmlReader.Create(file, new XmlReaderSettings
                    { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 1000000 }))
                    profiles = (List<MappingProfile>)Serializer.Deserialize(reader);
            }
                catch (Exception ex)
            {
                    if (!(ex is IOException || ex is InvalidOperationException || ex is UnauthorizedAccessException))
                        throw;
                LoadError = "O arquivo de perfis está inacessível ou danificado.";
            }
        }

        public MappingProfile Find(string device, RawState state, string instance = null)
        {
            var compatible = profiles.Where(profile => profile != null && profile.Device == device && profile.Fits(state));
            return (instance == null ? null : compatible.FirstOrDefault(profile =>
                String.Equals(profile.Instance, instance, StringComparison.OrdinalIgnoreCase)))
                ?? compatible.FirstOrDefault(profile => String.IsNullOrEmpty(profile.Instance));
        }

        public void Save(MappingProfile profile)
        {
            var next = profiles.Where(item => item != null && (item.Device != profile.Device
                || !String.Equals(item.Instance ?? "", profile.Instance ?? "", StringComparison.OrdinalIgnoreCase))).ToList();
            next.Add(profile);
            string temporary = file + ".tmp";
            try
            {
                using (var stream = File.Create(temporary))
                    Serializer.Serialize(stream, next);
                if (File.Exists(file))
                    File.Replace(temporary, file, null);
                else
                    File.Move(temporary, file);
                profiles = next;
                LoadError = null;
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }
}
