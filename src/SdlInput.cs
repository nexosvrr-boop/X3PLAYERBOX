using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace PlayParaXbox
{
    internal sealed class InputDevice : IDisposable
    {
        private IntPtr joystick;
        private IntPtr gamepad;
        private readonly MappingProfile automaticProfile;
        private readonly bool hasStandardMapping;
        private bool hasRawSample;
        private XboxReport? lastStandardReport;
        private static readonly Control[] StandardButtons =
        {
            Control.Cross, Control.Circle, Control.Square, Control.Triangle,
            Control.Select, Control.PS, Control.Start, Control.L3, Control.R3,
            Control.L1, Control.R1, Control.Up, Control.Down, Control.Left, Control.Right
        };
        private static readonly Control[] StandardAxes =
        {
            Control.LX, Control.LY, Control.RX, Control.RY, Control.L2, Control.R2
        };

        public readonly uint Id;
        public readonly string Key;
        public readonly string DevicePath;
        public readonly string DeviceInstanceId;
        public readonly string Name;
        public readonly string HardwareId;
        public readonly string ProfileKey;
        public readonly string ProfileInstance;
        public readonly RawState Raw;
        public readonly bool NativePlayStation;
        public readonly bool SteamVirtual;
        public readonly VirtualBus Bus;
        public MappingProfile Profile;
        internal PadOptions Tuning;
        internal readonly string TuningKey;
        public StickCalibration SessionCalibration;
        public bool Allowed = true;
        public bool Configuring;
        public bool HasInputActivity { get; private set; }

        public InputDevice(uint id, IntPtr joystick, IntPtr gamepad, ProfileStore profiles, bool nativePlayStation,
            bool steamVirtual)
        {
            Id = id;
            NativePlayStation = nativePlayStation;
            SteamVirtual = steamVirtual;
            DevicePath = Sdl.Text(Sdl.SDL_GetJoystickPath(joystick));
            DeviceInstanceId = WindowsDevice.GetInstanceId(DevicePath);
            Key = DevicePath.StartsWith(@"\\?\", StringComparison.Ordinal)
                ? DevicePath.ToUpperInvariant() : "SDL:" + id;
            Bus = steamVirtual ? VirtualBus.None : WindowsDevice.GetVirtualBus(DeviceInstanceId);
            this.joystick = joystick;
            this.gamepad = gamepad;
            Name = Sdl.Text(Sdl.SDL_GetJoystickName(joystick));
            if (String.IsNullOrWhiteSpace(Name))
                Name = "Controle USB";
            HardwareId = String.Format("{0:X4}:{1:X4}",
                Sdl.SDL_GetJoystickVendor(joystick), Sdl.SDL_GetJoystickProduct(joystick));
            Raw = new RawState(Math.Max(0, Sdl.SDL_GetNumJoystickAxes(joystick)),
                Math.Max(0, Sdl.SDL_GetNumJoystickButtons(joystick)),
                Math.Max(0, Sdl.SDL_GetNumJoystickHats(joystick)));
            var guid = new StringBuilder(33);
            Sdl.SDL_GUIDToString(Sdl.SDL_GetJoystickGUID(joystick), guid, guid.Capacity);
            ProfileKey = String.Format("{0}|{1}|{2}/{3}/{4}", guid, Name,
                Raw.Axes.Length, Raw.Buttons.Length, Raw.Hats.Length);
            ProfileInstance = DeviceInstanceId ?? (Key.StartsWith(@"\\?\", StringComparison.Ordinal) ? Key : null);
            TuningKey = PadOptions.DeviceKey(this);
            Profile = profiles.Find(ProfileKey, Raw, ProfileInstance);
            automaticProfile = AutomaticMappings.Find(HardwareId, Raw);
            hasStandardMapping = Standard && (AlreadyVirtual || Sdl.HasCompatibleBindings(gamepad, Raw));
        }

        public bool Standard { get { return gamepad != IntPtr.Zero; } }
        public bool HasAutomaticMapping { get { return automaticProfile != null || hasStandardMapping; } }
        public bool Customized { get { return Profile != null && Profile.Bindings.Count > 0; } }
        public bool Mapped { get { return Customized || HasAutomaticMapping; } }
        public bool AlreadyVirtual { get { return SteamVirtual || Bus != VirtualBus.None; } }
        public bool Connected { get { return joystick != IntPtr.Zero && Sdl.SDL_JoystickConnected(joystick); } }
        public StickCalibration Calibration { get { return SessionCalibration ?? (Profile == null ? null : Profile.Calibration); } }

        public void ReadRaw()
        {
            bool changed = false;
            for (int i = 0; i < Raw.Axes.Length; i++)
            {
                short value = Sdl.SDL_GetJoystickAxis(joystick, i);
                changed |= Raw.Axes[i] != value;
                Raw.Axes[i] = value;
            }
            for (int i = 0; i < Raw.Buttons.Length; i++)
            {
                bool value = Sdl.SDL_GetJoystickButton(joystick, i);
                changed |= Raw.Buttons[i] != value;
                Raw.Buttons[i] = value;
            }
            for (int i = 0; i < Raw.Hats.Length; i++)
            {
                byte value = Sdl.SDL_GetJoystickHat(joystick, i);
                changed |= Raw.Hats[i] != value;
                Raw.Hats[i] = value;
            }
            HasInputActivity |= hasRawSample && changed;
            hasRawSample = true;
        }

        public XboxReport ReadReport()
        {
            if (!Connected || Configuring)
                return new XboxReport();
            return ReadCurrentReport(false);
        }

        public bool HasMappedAxis(Control control)
        {
            if (Profile != null && Profile.Bindings.Any(binding => binding.Control == control))
                return true;
            if (Profile != null && !Profile.UseAutomatic)
                return false;
            return automaticProfile != null ? automaticProfile.Bindings.Any(binding => binding.Control == control)
                : hasStandardMapping && Sdl.SDL_GamepadHasAxis(gamepad, (int)control - (int)Control.LX);
        }

        public XboxReport ReadCurrentReport(bool rawAxes)
        {
            if (rawAxes || Customized || automaticProfile != null)
                ReadRaw();
            return ReadMappedReport(Profile, rawAxes);
        }

        // O editor já atualizou Raw e usa o perfil em edição sem enviar comandos ao jogo.
        internal XboxReport ReadMappedReport(MappingProfile profile, bool rawAxes = false)
        {
            var report = new XboxReport();
            if (profile == null || profile.UseAutomatic)
            {
                if (automaticProfile != null)
                    automaticProfile.Apply(ref report, Raw);
                else if (hasStandardMapping)
                    report = ReadStandardReport();
            }
            if (profile != null)
                profile.Apply(ref report, Raw);
            if (!rawAxes)
            {
                var calibration = SessionCalibration ?? (profile == null ? null : profile.Calibration);
                if (Tuning != null && Tuning.Enabled) Tuning.Apply(ref report,calibration);
                else report.NormalizeAxes(calibration);
            }
            return report;
        }

        private XboxReport ReadStandardReport()
        {
            var report = new XboxReport();
            for (int i = 0; i < StandardButtons.Length; i++)
                if (Sdl.SDL_GetGamepadButton(gamepad, i))
                    report.Set(StandardButtons[i], 32767);
            for (int i = 0; i < StandardAxes.Length; i++)
            {
                int value = Sdl.SDL_GetGamepadAxis(gamepad, i);
                if (i == 1 || i == 3)
                    value = -value;
                if (i >= 4)
                    value = Math.Max(0, value);
                report.Set(StandardAxes[i], value);
            }
            if (!HasInputActivity)
            {
                HasInputActivity = lastStandardReport.HasValue && !report.Equals(lastStandardReport.Value);
                lastStandardReport = report;
            }
            return report;
        }

        public void Rumble(int motors, uint milliseconds)
        {
            int gain = Tuning != null && Tuning.Enabled ? Tuning.Vibration : 100;
            if (Connected)
                Sdl.SDL_RumbleJoystick(joystick, (ushort)((motors & 255) * 257 * gain / 100),
                    (ushort)((motors >> 8) * 257 * gain / 100), milliseconds);
        }

        internal bool Identify(int gain)
        {
            return Connected && !AlreadyVirtual && gain > 0 && Sdl.SDL_RumbleJoystick(joystick,
                (ushort)(420 * gain), (ushort)(260 * gain), 360);
        }

        internal string Battery()
        {
            if (!Connected) return "Desconectado";
            int percent;
            int state = Sdl.SDL_GetJoystickPowerInfo(joystick, out percent);
            return PowerLabel(state, percent);
        }

        internal static string PowerLabel(int state, int percent)
        {
            if (state == 2) return "Com fio";
            if (state <= 0) return "Sem leitura";
            string battery = percent >= 0 && percent <= 100 ? percent + "%" : "";
            if (state == 3) return ("Carregando " + battery).TrimEnd();
            if (state == 4) return "Carregado";
            return battery.Length > 0 ? battery : "Bateria";
        }

        public void Dispose()
        {
            if (gamepad != IntPtr.Zero)
                Sdl.SDL_CloseGamepad(gamepad);
            else if (joystick != IntPtr.Zero)
                Sdl.SDL_CloseJoystick(joystick);
            gamepad = joystick = IntPtr.Zero;
        }
    }

    internal sealed class SdlInput : IDisposable
    {
        private readonly SortedDictionary<uint, InputDevice> devices = new SortedDictionary<uint, InputDevice>();
        private readonly Dictionary<string, bool> choices = new Dictionary<string, bool>();
        private readonly ProfileStore profiles;
        public IEnumerable<InputDevice> Devices { get { return devices.Values; } }
        public int PlayStationCount { get; private set; }
        public bool XboxOneDetected { get; private set; }

        public SdlInput(ProfileStore profiles)
        {
            this.profiles = profiles;
            Sdl.SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
            Sdl.SDL_SetHint("SDL_AUTO_UPDATE_JOYSTICKS", "0"); // Pump faz a atualização explícita dos controles.
            if (!Sdl.SDL_Init(0x00002000)) // SDL_INIT_GAMEPAD
                throw new InvalidOperationException(Sdl.Text(Sdl.SDL_GetError()));
            Sdl.SDL_SetJoystickEventsEnabled(false);
            Sdl.SDL_SetGamepadEventsEnabled(false);
        }

        public void Pump()
        {
            Sdl.SDL_PumpEvents();
            Sdl.SDL_UpdateJoysticks(); // mantém os estados atualizados em segundo plano
            Sdl.SDL_FlushEvents(0, 0xFFFF);
        }

        public void Scan()
        {
            int count;
            IntPtr ids = Sdl.SDL_GetJoysticks(out count);
            if (ids == IntPtr.Zero)
                return;

            try
            {
                XboxOneDetected = false;
                var connected = new HashSet<uint>();
                for (int index = 0; index < count; index++)
                    connected.Add(unchecked((uint)Marshal.ReadInt32(ids, index * sizeof(uint))));

                foreach (var old in devices.Values.Where(device => !device.Connected || !connected.Contains(device.Id)).ToArray())
                {
                    if (old.Key.StartsWith(@"\\?\", StringComparison.Ordinal))
                        choices[old.Key] = old.Allowed;
                    old.Dispose();
                    devices.Remove(old.Id);
                }

                var keys = new HashSet<string>(devices.Values.Select(device => device.Key));
                foreach (uint id in connected.OrderBy(value => value))
                {
                    if (devices.ContainsKey(id))
                        continue;
                    Sdl.GamepadType type = Sdl.SDL_GetRealGamepadTypeForID(id);
                    ushort vendor = Sdl.SDL_GetJoystickVendorForID(id);
                    ushort product = Sdl.SDL_GetJoystickProductForID(id);
                    if (type == Sdl.GamepadType.XboxOne || (vendor == 0x045e && product == 0x02ff))
                        XboxOneDetected = true;
                    bool steamVirtual = vendor == 0x28de && product == 0x11ff;
                    bool nativePlayStation = type == Sdl.GamepadType.PS4 || type == Sdl.GamepadType.PS5
                        || (vendor == 0x054c && IsSonyPS4OrPS5(product));
                    // O Windows também expõe uma interface HID de compatibilidade para controles XInput.
                    if (!steamVirtual && (type == Sdl.GamepadType.Xbox360 || type == Sdl.GamepadType.XboxOne || vendor == 0x045e
                        || WindowsDevice.IsXInputHidPath(Sdl.Text(Sdl.SDL_GetJoystickPathForID(id)))))
                        continue;
                    IntPtr gamepad = Sdl.SDL_OpenGamepad(id);
                    IntPtr joystick = gamepad == IntPtr.Zero
                        ? Sdl.SDL_OpenJoystick(id) : Sdl.SDL_GetGamepadJoystick(gamepad);
                    if (joystick != IntPtr.Zero)
                    {
                        var device = new InputDevice(id, joystick, gamepad, profiles, nativePlayStation, steamVirtual);
                        if (!keys.Add(device.Key))
                        {
                            device.Dispose();
                            continue;
                        }
                        bool allowed;
                        if (choices.TryGetValue(device.Key, out allowed))
                            device.Allowed = allowed;
                        devices.Add(id, device);
                    }
                    else if (gamepad != IntPtr.Zero)
                        Sdl.SDL_CloseGamepad(gamepad);
                }
                PlayStationCount = devices.Values.Count(device => device.NativePlayStation);
            }
            finally { Sdl.SDL_free(ids); }
        }

        private static bool IsSonyPS4OrPS5(ushort product)
        {
            return product == 0x05c4 || product == 0x09cc || product == 0x0ce6 || product == 0x0df2;
        }

        public void Dispose()
        {
            foreach (var device in devices.Values)
                device.Dispose();
            devices.Clear();
            Sdl.SDL_Quit();
        }
    }

    internal static class Sdl
    {
        private const string Library = "SDL3.dll";
        private const CallingConvention Cdecl = CallingConvention.Cdecl;

        public enum GamepadType { Xbox360 = 2, XboxOne = 3, PS4 = 5, PS5 = 6 }
        internal enum BindingType { None, Button, Axis, Hat }

        [StructLayout(LayoutKind.Sequential)]
        internal struct GamepadBinding
        {
            public BindingType InputType;
            public int InputIndex;
            public int InputMinimum, InputMaximum;
            public BindingType OutputType;
            public int OutputIndex;
            public int OutputMinimum, OutputMaximum;

            public bool UsesXboxOutput
            {
                get { return (OutputType == BindingType.Button && OutputIndex >= 0 && OutputIndex < 15)
                    || (OutputType == BindingType.Axis && OutputIndex >= 0 && OutputIndex < 6); }
            }

            public bool Fits(RawState raw)
            {
                if (InputIndex < 0) return false;
                switch (InputType)
                {
                    case BindingType.Button: return InputIndex < raw.Buttons.Length;
                    case BindingType.Axis: return InputIndex < raw.Axes.Length;
                    case BindingType.Hat: return InputIndex < raw.Hats.Length;
                    default: return false;
                }
            }
        }

        public static bool HasCompatibleBindings(IntPtr gamepad, RawState raw)
        {
            int count;
            IntPtr bindings = SDL_GetGamepadBindings(gamepad, out count);
            if (bindings == IntPtr.Zero)
                return false;
            try
            {
                bool usable = false;
                for (int i = 0; i < count; i++)
                {
                    var binding = Marshal.PtrToStructure<GamepadBinding>(Marshal.ReadIntPtr(bindings, i * IntPtr.Size));
                    if (!binding.UsesXboxOutput)
                        continue;
                    if (!binding.Fits(raw))
                        return false;
                    usable = true;
                }
                return usable;
            }
            finally { SDL_free(bindings); }
        }

        [StructLayout(LayoutKind.Sequential, Size = 16)]
        public struct GuidBytes { private ulong first, second; }

        public static string Text(IntPtr pointer)
        {
            if (pointer == IntPtr.Zero)
                return "";
            int length = 0;
            while (Marshal.ReadByte(pointer, length) != 0)
                length++;
            var bytes = new byte[length];
            Marshal.Copy(pointer, bytes, 0, length);
            return Encoding.UTF8.GetString(bytes);
        }

        [DllImport(Library, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        public static extern bool SDL_Init(uint flags);
        [DllImport(Library, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        public static extern bool SDL_SetHint(string name, string value);
        [DllImport(Library, CallingConvention = Cdecl)]
        public static extern void SDL_SetJoystickEventsEnabled([MarshalAs(UnmanagedType.I1)] bool enabled);
        [DllImport(Library, CallingConvention = Cdecl)]
        public static extern void SDL_SetGamepadEventsEnabled([MarshalAs(UnmanagedType.I1)] bool enabled);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern void SDL_Quit();
        [DllImport(Library, CallingConvention = Cdecl)] public static extern IntPtr SDL_GetError();
        [DllImport(Library, CallingConvention = Cdecl)] public static extern void SDL_PumpEvents();
        [DllImport(Library, CallingConvention = Cdecl)] public static extern void SDL_UpdateJoysticks();
        [DllImport(Library, CallingConvention = Cdecl)] public static extern void SDL_FlushEvents(uint minimum, uint maximum);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern IntPtr SDL_GetJoysticks(out int count);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern void SDL_free(IntPtr pointer);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern IntPtr SDL_OpenJoystick(uint id);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern void SDL_CloseJoystick(IntPtr joystick);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern IntPtr SDL_OpenGamepad(uint id);
        [DllImport(Library, CallingConvention = Cdecl)] private static extern IntPtr SDL_GetGamepadBindings(IntPtr gamepad, out int count);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern void SDL_CloseGamepad(IntPtr gamepad);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern GamepadType SDL_GetRealGamepadTypeForID(uint id);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern IntPtr SDL_GetGamepadJoystick(IntPtr gamepad);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern IntPtr SDL_GetJoystickName(IntPtr joystick);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern IntPtr SDL_GetJoystickPath(IntPtr joystick);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern IntPtr SDL_GetJoystickPathForID(uint id);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern ushort SDL_GetJoystickVendor(IntPtr joystick);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern ushort SDL_GetJoystickProduct(IntPtr joystick);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern ushort SDL_GetJoystickVendorForID(uint id);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern ushort SDL_GetJoystickProductForID(uint id);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern GuidBytes SDL_GetJoystickGUID(IntPtr joystick);
        [DllImport(Library, CallingConvention = Cdecl)]
        public static extern void SDL_GUIDToString(GuidBytes guid, StringBuilder text, int size);
        [DllImport(Library, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        public static extern bool SDL_JoystickConnected(IntPtr joystick);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern int SDL_GetJoystickPowerInfo(IntPtr joystick, out int percent);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern int SDL_GetNumJoystickAxes(IntPtr joystick);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern int SDL_GetNumJoystickButtons(IntPtr joystick);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern int SDL_GetNumJoystickHats(IntPtr joystick);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern short SDL_GetJoystickAxis(IntPtr joystick, int axis);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern byte SDL_GetJoystickHat(IntPtr joystick, int hat);
        [DllImport(Library, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        public static extern bool SDL_GetJoystickButton(IntPtr joystick, int button);
        [DllImport(Library, CallingConvention = Cdecl)] public static extern short SDL_GetGamepadAxis(IntPtr gamepad, int axis);
        [DllImport(Library, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        public static extern bool SDL_GamepadHasAxis(IntPtr gamepad, int axis);
        [DllImport(Library, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        public static extern bool SDL_GetGamepadButton(IntPtr gamepad, int button);
        [DllImport(Library, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        public static extern bool SDL_RumbleJoystick(IntPtr joystick, ushort low, ushort high, uint duration);
    }
}
