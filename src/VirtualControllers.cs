using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.DualShock4;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using Nefarius.ViGEm.Client.Targets.Xbox360.Exceptions;

namespace PlayParaXbox
{
    internal sealed class VirtualControllers : IDisposable
    {
        public const int DualShock4Limit = 10;
        private const int DeviceRemovalDelay = 450;
        private const int ReconnectWindow = 3500;

        internal static void WriteXbox(IXbox360Controller xbox, XboxReport report)
        {
            xbox.SetButtonsFull(report.Buttons);
            xbox.SetAxisValue(Xbox360Axis.LeftThumbX, report.LX);
            xbox.SetAxisValue(Xbox360Axis.LeftThumbY, report.LY);
            xbox.SetAxisValue(Xbox360Axis.RightThumbX, report.RX);
            xbox.SetAxisValue(Xbox360Axis.RightThumbY, report.RY);
            xbox.SetSliderValue(Xbox360Slider.LeftTrigger, report.LT);
            xbox.SetSliderValue(Xbox360Slider.RightTrigger, report.RT);
        }

        private sealed class Output : IDisposable
        {
            private static readonly DualShock4DPadDirection[] Directions =
            {
                DualShock4DPadDirection.Northwest, DualShock4DPadDirection.North, DualShock4DPadDirection.Northeast,
                DualShock4DPadDirection.West, DualShock4DPadDirection.None, DualShock4DPadDirection.East,
                DualShock4DPadDirection.Southwest, DualShock4DPadDirection.South, DualShock4DPadDirection.Southeast
            };
            private static readonly DualShock4Button[] Buttons =
            {
                DualShock4Button.Options, DualShock4Button.Share, DualShock4Button.ThumbLeft, DualShock4Button.ThumbRight,
                DualShock4Button.ShoulderLeft, DualShock4Button.ShoulderRight, null, null,
                DualShock4Button.Cross, DualShock4Button.Circle, DualShock4Button.Square, DualShock4Button.Triangle
            };
            private readonly IVirtualGamepad target;
            private readonly IXbox360Controller xbox;
            private readonly GipDevice gip;
            private readonly IDualShock4Controller dualShock;
            public InputDevice Source { get; private set; }
            private XboxReport? last;
            private int motors;
            private int lastMotors;
            private long rumbleAt;
            private long nextReportAt;
            private StickCentering stickCentering;
            public long ReconnectUntil { get; private set; }
            public readonly long CreatedAt;
            public int Slot = -1;
            public bool Ready { get { return dualShock != null || (Slot >= 0 && Slot < XInput.PlayerLimit); } }
            public XboxReport? SubmittedReport { get { return last; } }
            public int BlockedAxes { get { return stickCentering.BlockedAxes; } }

            public Output(GipServer server, InputDevice source, long now)
            {
                Source = source;
                CreatedAt = now;
                gip = new GipDevice(server);
            }

            public Output(ViGEmClient client, InputDevice source, long now, bool useDualShock4)
            {
                Source = source;
                CreatedAt = now;
                if (useDualShock4)
                {
                    dualShock = client.CreateDualShock4Controller();
                    target = dualShock;
                }
                else
                {
                    xbox = client.CreateXbox360Controller();
                    target = xbox;
                }
                try
                {
                    target.AutoSubmitReport = false;
                    if (xbox != null)
                        xbox.FeedbackReceived += OnXboxRumble;
                    else
                        dualShock.FeedbackReceived += OnDualShockRumble;
                    target.Connect();
                }
                catch
                {
                    Unsubscribe();
                    ((IDisposable)target).Dispose();
                    throw;
                }
            }

            private void OnXboxRumble(object sender, Xbox360FeedbackReceivedEventArgs args)
            {
                Interlocked.Exchange(ref motors, args.LargeMotor | (args.SmallMotor << 8));
            }

            private void OnDualShockRumble(object sender, DualShock4FeedbackReceivedEventArgs args)
            {
                Interlocked.Exchange(ref motors, args.LargeMotor | (args.SmallMotor << 8));
            }

            public void CheckSlot(long now)
            {
                try
                {
                    int reportedSlot = gip == null ? xbox.UserIndex : gip.CheckSlot(now);
                    if (reportedSlot != Slot)
                        last = null;
                    Slot = reportedSlot;
                }
                catch (Xbox360UserIndexNotReportedException) { Slot = -1; }
            }

            public bool WaitForReconnect(long now)
            {
                if (dualShock != null || Slot < 0 || Slot >= XInput.PlayerLimit || Source.ProfileInstance == null
                    || Source.Connected || !Source.Allowed)
                    return false;
                if (ReconnectUntil == 0)
                    ReconnectUntil = now + ReconnectWindow;
                return now < ReconnectUntil;
            }

            public void AttachSource(InputDevice device)
            {
                if (Source != device)
                {
                    stickCentering = new StickCentering();
                    Interlocked.Exchange(ref motors, 0);
                    lastMotors = 0;
                }
                Source = device;
                ReconnectUntil = 0;
            }

            public void Send(long now)
            {
                XboxReport report = Source.ReadReport();
                if (dualShock == null)
                    PrepareXboxReport(ref report, now);
                bool changed = !last.HasValue || !report.Equals(last.Value);
                if (gip != null)
                {
                    gip.Submit(report, changed);
                    Interlocked.Exchange(ref motors, gip.Motors);
                    last = report;
                }
                else if (changed)
                {
                    if (xbox != null)
                        WriteXbox(xbox, report);
                    else
                        SendDualShock(report);
                    last = report;
                }
                // Um leitor HID pode abrir o controle depois que o primeiro relatório foi enviado.
                if (gip == null && (changed || (dualShock != null && now >= nextReportAt)))
                {
                    target.SubmitReport();
                    nextReportAt = now + 16;
                }

                int currentMotors = Source.Configuring ? 0 : Volatile.Read(ref motors);
                if (currentMotors != lastMotors || (currentMotors != 0 && now >= rumbleAt))
                {
                    Source.Rumble(currentMotors, 600);
                    lastMotors = currentMotors;
                    rumbleAt = now + 400;
                }
            }

            private void PrepareXboxReport(ref XboxReport report, long now)
            {
                // O Guia aciona atalhos do Windows. Cada eixo precisa passar pela zona morta ao conectar.
                report.Buttons = (ushort)(report.Buttons & ~XboxReport.GuideButton);
                if (Source.Configuring || !Source.Connected)
                {
                    stickCentering = new StickCentering();
                    return;
                }
                stickCentering.Apply(ref report, now);
            }

            private void SendDualShock(XboxReport report)
            {
                for (int i = 0; i < Buttons.Length; i++)
                    if (Buttons[i] != null)
                        dualShock.SetButtonState(Buttons[i], (report.Buttons & (1 << (i + 4))) != 0);
                dualShock.SetButtonState(DualShock4Button.TriggerLeft, report.LT > 0);
                dualShock.SetButtonState(DualShock4Button.TriggerRight, report.RT > 0);
                dualShock.SetButtonState(DualShock4SpecialButton.Ps, (report.Buttons & XboxReport.GuideButton) != 0);

                int x = ((report.Buttons >> 3) & 1) - ((report.Buttons >> 2) & 1);
                int y = ((report.Buttons >> 1) & 1) - (report.Buttons & 1);
                dualShock.SetDPadDirection(Directions[(y + 1) * 3 + x + 1]);
                dualShock.SetAxisValue(DualShock4Axis.LeftThumbX, ToByteAxis(report.LX));
                dualShock.SetAxisValue(DualShock4Axis.LeftThumbY, ToByteAxis(-report.LY));
                dualShock.SetAxisValue(DualShock4Axis.RightThumbX, ToByteAxis(report.RX));
                dualShock.SetAxisValue(DualShock4Axis.RightThumbY, ToByteAxis(-report.RY));
                dualShock.SetSliderValue(DualShock4Slider.LeftTrigger, report.LT);
                dualShock.SetSliderValue(DualShock4Slider.RightTrigger, report.RT);
            }

            private static byte ToByteAxis(int value)
            {
                return (byte)((value + 32768) >> 8);
            }

            private void Unsubscribe()
            {
                if (xbox != null)
                    xbox.FeedbackReceived -= OnXboxRumble;
                else
                    dualShock.FeedbackReceived -= OnDualShockRumble;
            }

            public void Dispose()
            {
                if (gip != null)
                {
                    gip.Dispose();
                    if (lastMotors != 0) Source.Rumble(0, 0);
                    return;
                }
                Unsubscribe();
                try
                {
                    if (lastMotors != 0)
                        Source.Rumble(0, 0);
                    target.Disconnect();
                }
                finally
                {
                    ((IDisposable)target).Dispose();
                }
            }
        }

        private ViGEmClient client;
        private GipServer modern;
        private readonly Dictionary<string, Output> outputs = new Dictionary<string, Output>();
        private readonly Dictionary<string, long> retryAfter = new Dictionary<string, long>();
        private readonly Dictionary<string, int> rememberedSlots = new Dictionary<string, int>();
        private long nextOutputAt;
        public bool Active { get { return client != null || modern != null; } }
        public bool UseDualShock4 { get; private set; }
        public int Occupied { get; private set; }
        internal int ConnectedMask { get; private set; }
        internal int ManagedMask
        {
            get
            {
                // Inclui a reserva de reconexão. Ela continua sendo uma saída nossa.
                int mask = 0;
                foreach (var target in outputs.Values)
                    if (target.Slot >= 0 && target.Slot < XInput.PlayerLimit)
                        mask |= 1 << target.Slot;
                return mask;
            }
        }
        internal bool WaitingForXboxSlot
        {
            get { return !UseDualShock4 && outputs.Values.Any(target => !target.Ready); }
        }
        public int Count { get { return outputs.Count; } }
        public int ReadyCount { get { return outputs.Values.Count(output => output.Ready && output.ReconnectUntil == 0); } }
        public int Reconnecting { get { return outputs.Values.Count(output => output.ReconnectUntil != 0); } }
        public string Error { get; private set; }

        public static bool IsModern(OutputMode mode)
        {
            return mode == OutputMode.XboxOne || mode == OutputMode.XboxSeries;
        }

        public void Start(OutputMode mode)
        {
            if (Active || mode == OutputMode.Direct) return;
            if (!IsModern(mode)) { Start(mode == OutputMode.DualShock4Ten); return; }
            UseDualShock4 = false;
            Error = GipServer.PrerequisiteError();
            if (Error == null) modern = new GipServer(mode == OutputMode.XboxSeries);
        }

        public void ChangeMode(OutputMode mode, long now)
        {
            if (!Active) { Error = null; return; }
            if (!IsModern(mode) && modern == null) { ChangeMode(mode == OutputMode.DualShock4Ten, now); return; }
            Stop();
            Start(mode);
            nextOutputAt = now + DeviceRemovalDelay;
        }

        public void Start(bool useDualShock4 = false)
        {
            if (Active)
                return;
            UseDualShock4 = useDualShock4;
            Error = null;
            try { client = new ViGEmClient(); }
            catch (VigemBusNotFoundException)
            {
                Error = "ViGEmBus ausente. Instale a versão 1.22.0 pelo botão Drivers e tente novamente.";
            }
            catch (VigemBusVersionMismatchException)
            {
                Error = "Versão incompatível do ViGEmBus. Instale a versão oficial 1.22.0.";
            }
            catch (Exception ex)
            {
                Error = "Erro ao abrir o ViGEmBus. " + ex.GetBaseException().Message;
            }
        }

        public void ChangeMode(bool useDualShock4, long now)
        {
            if (!Active || UseDualShock4 == useDualShock4)
                return;

            try
            {
                foreach (string key in outputs.Keys.ToArray())
                    Remove(key);
                UseDualShock4 = useDualShock4;
                nextOutputAt = now + DeviceRemovalDelay;
                retryAfter.Clear();
                Error = null;
            }
            catch (Exception ex) { Fail(ex); }
        }

        public void Refresh(IEnumerable<InputDevice> devices, long now, bool allowNewOutputs)
        {
            int connectedSlots = XInput.ConnectedSlots();
            ConnectedMask = connectedSlots;
            Occupied = XInput.CountSlots(connectedSlots);
            if (!Active)
                return;

            try
            {
                var wanted = devices.Where(d => d.Connected && d.Allowed && d.Mapped && !d.AlreadyVirtual
                    && (!UseDualShock4 || !d.NativePlayStation)).ToDictionary(d => d.Key);
                var removed = outputs.Where(pair => !wanted.ContainsKey(pair.Key) && !pair.Value.WaitForReconnect(now))
                    .Select(pair => pair.Key).ToArray();
                foreach (string key in removed)
                    Remove(key);
                foreach (var pair in outputs)
                {
                    InputDevice source;
                    if (wanted.TryGetValue(pair.Key, out source))
                        pair.Value.AttachSource(source);
                }
                if (UseDualShock4 && removed.Length != 0)
                    nextOutputAt = now + DeviceRemovalDelay; // espera a remoção HID antes de reutilizar a vaga
                foreach (string key in retryAfter.Keys.Where(key => !wanted.ContainsKey(key)).ToArray())
                    retryAfter.Remove(key);

                if (!UseDualShock4)
                    CheckXboxSlots(now);

                bool available = UseDualShock4 ? Count < DualShock4Limit
                    : Occupied < XInput.PlayerLimit && Count < XInput.PlayerLimit
                        && outputs.Values.All(output => output.Slot >= 0);
                if (!allowNewOutputs || !available || now < nextOutputAt)
                    return;
                var candidates = devices.Where(d => wanted.ContainsKey(d.Key) && !d.Configuring
                    && !outputs.ContainsKey(d.Key) && (!retryAfter.ContainsKey(d.Key) || retryAfter[d.Key] <= now));
                var next = UseDualShock4 ? candidates.FirstOrDefault()
                    : candidates.OrderBy(device => SlotPriority(device.Key, connectedSlots)).FirstOrDefault();
                if (next != null)
                {
                    try
                    {
                        outputs.Add(next.Key, modern == null ? new Output(client, next, now, UseDualShock4)
                            : new Output(modern, next, now));
                        retryAfter.Remove(next.Key);
                        Error = null;
                    }
                    catch (VigemNoFreeSlotException)
                    {
                        retryAfter[next.Key] = now + 1500;
                        Error = "O ViGEmBus está sem vagas. Aguardando uma vaga livre.";
                    }
                }
            }
            catch (Exception ex) { Fail(ex); }
        }

        private int SlotPriority(string key, int connected)
        {
            int preferred;
            if (!rememberedSlots.TryGetValue(key, out preferred) || (connected & (1 << preferred)) != 0)
                return 1;
            for (int slot = 0; slot < preferred; slot++)
                if ((connected & (1 << slot)) == 0)
                    return 2;
            return 0;
        }

        private void CheckXboxSlots(long now)
        {
            foreach (var pair in outputs.ToArray())
            {
                var output = pair.Value;
                output.CheckSlot(now);
                if (output.Slot >= 0 && output.Slot < XInput.PlayerLimit && output.Source.ProfileInstance != null)
                    rememberedSlots[pair.Key] = output.Slot;
                if (modern == null && (output.Slot < 0 || output.Slot >= XInput.PlayerLimit) && now - output.CreatedAt > 2200)
                {
                    Remove(pair.Key);
                    retryAfter[pair.Key] = now + 3000;
                    Error = Occupied == XInput.PlayerLimit ? null
                        : "O Windows ainda não atribuiu uma vaga XInput. Tentando novamente.";
                }
            }
        }

        public void Send(long now)
        {
            try
            {
                foreach (Output output in outputs.Values)
                    output.Send(now);
            }
            catch (Exception ex) { Fail(ex); }
        }

        public string Status(InputDevice device)
        {
            if (device.AlreadyVirtual)
                return device.SteamVirtual ? "Gerenciado pela Steam" : device.Bus == VirtualBus.Parsec
                    ? "Gerenciado pelo Parsec" : "Controle virtual existente";
            if (!device.Mapped)
                return "Configure os botões";
            if (!device.Allowed)
                return "Desativado para este controle";
            if (!Active)
                return "Pronto";
            Output output;
            if (outputs.TryGetValue(device.Key, out output))
            {
                if (UseDualShock4)
                    return "DualShock 4 virtual";
                return output.Slot >= 0 && output.Slot < XInput.PlayerLimit
                    ? (modern == null ? "Xbox 360" : modern.Model) + " • Jogador " + (output.Slot + 1) : "Conectando ao XInput…";
            }
            if (UseDualShock4)
                return Count >= DualShock4Limit ? "Limite de saídas atingido" : "Aguardando saída";
            return Occupied >= XInput.PlayerLimit ? "Sem vaga no XInput" : "Aguardando vaga";
        }

        public bool HasOutput(InputDevice device)
        {
            Output output;
            return outputs.TryGetValue(device.Key, out output)
                && output.ReconnectUntil == 0 && output.Ready;
        }

        public IEnumerable<string> ConvertedDeviceIds()
        {
            // Mantém o físico oculto durante a espera para que o jogo não o abra na reconexão.
            return outputs.Values.Where(output => output.Ready).Select(output => output.Source.DeviceInstanceId);
        }

        public bool TryReadXbox(InputDevice device, out XInput.State state)
        {
            int slot = PlayerSlot(device);
            if (slot >= 0)
                return XInput.XInputGetState((uint)slot, out state) == 0;

            state = new XInput.State();
            return false;
        }

        public int PlayerSlot(InputDevice device)
        {
            Output output;
            return !UseDualShock4 && outputs.TryGetValue(device.Key, out output)
                && output.Source == device && output.ReconnectUntil == 0 && output.Ready ? output.Slot : -1;
        }

        public bool TryReadSubmittedXbox(InputDevice device, out XboxReport report, out int blockedAxes)
        {
            Output output;
            if (PlayerSlot(device) >= 0 && outputs.TryGetValue(device.Key, out output) && output.SubmittedReport.HasValue)
            {
                report = output.SubmittedReport.Value;
                blockedAxes = output.BlockedAxes;
                return true;
            }
            report = new XboxReport();
            blockedAxes = 0;
            return false;
        }

        private void Fail(Exception ex)
        {
            Stop();
            Error = "A emulação foi interrompida. " + ex.GetBaseException().Message;
        }

        private void Remove(string key)
        {
            Output output = outputs[key];
            outputs.Remove(key);
            try { output.Dispose(); }
            catch (VigemTargetNotPluggedInException) { }
        }

        public void Stop()
        {
            Error = null;
            foreach (string key in outputs.Keys.ToArray())
            {
                try { Remove(key); }
                catch (Exception ex) { Error = "Falha ao soltar um controle virtual. " + ex.Message; }
            }
            retryAfter.Clear();
            nextOutputAt = 0;
            if (modern != null)
            {
                try { modern.Dispose(); }
                catch (Exception ex) { Error = "Falha ao encerrar o VIIPER. " + ex.Message; }
                finally { modern = null; }
            }
            if (client != null)
            {
                try { client.Dispose(); }
                catch (Exception ex) { Error = "Falha ao fechar o ViGEmBus. " + ex.Message; }
                finally { client = null; }
            }
        }

        public void Dispose() { Stop(); }
    }

    internal static class XInput
    {
        public const int PlayerLimit = 4;

        [StructLayout(LayoutKind.Sequential)]
        internal struct State
        {
            public uint Packet;
            public ushort Buttons;
            public byte LT, RT;
            public short LX, LY, RX, RY;
        }

        [DllImport("xinput1_4.dll")]
        internal static extern uint XInputGetState(uint index, out State state);

        public static bool TryReadSlot(int slot, out XboxReport report)
        {
            report = new XboxReport();
            State state;
            if (slot < 0 || slot >= PlayerLimit || XInputGetState((uint)slot, out state) != 0) return false;
            report = new XboxReport
            {
                Buttons = state.Buttons, LT = state.LT, RT = state.RT,
                LX = state.LX, LY = state.LY, RX = state.RX, RY = state.RY
            };
            return true;
        }

        public static int ConnectedSlots()
        {
            int mask = 0;
            for (uint index = 0; index < PlayerLimit; index++)
            {
                State state;
                if (XInputGetState(index, out state) == 0)
                    mask |= 1 << (int)index;
            }
            return mask;
        }

        public static int CountSlots(int mask)
        {
            int count = 0;
            for (int index = 0; index < PlayerLimit; index++)
                count += (mask >> index) & 1;
            return count;
        }

        public static int CountConnected() { return CountSlots(ConnectedSlots()); }
    }
}
