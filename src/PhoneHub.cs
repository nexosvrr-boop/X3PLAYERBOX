using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using Nefarius.ViGEm.Client.Targets.Xbox360.Exceptions;

namespace PlayParaXbox
{
    internal interface IPhonePad : IDisposable
    {
        int Slot { get; }
        int Vibration { get; }
        void Send(XboxReport report);
    }

    // A phone never enters SDL, calibration, physical-device profiles or the HidHide device list.
    internal sealed class PhoneXbox : IPhonePad
    {
        private readonly ViGEmClient client;
        private readonly IXbox360Controller pad;
        private bool connected;
        private bool centered;
        private int vibration;
        public int Vibration { get { return Volatile.Read(ref vibration); } }
        public int Slot
        {
            get
            {
                try
                {
                    int index = pad.UserIndex;
                    if (centered || index < 0 || index >= XInput.PlayerLimit) return index;
                    XInput.State state;
                    if (XInput.XInputGetState((uint)index, out state) != 0) return -1;
                    // ViGEm can suppress the initial all-zero report. One least-significant
                    // step inside the dead zone forces delivery, then immediately return to zero.
                    if (!Neutral(state))
                    {
                        Send(new XboxReport { LX = 1 });
                        Send(new XboxReport());
                        if (XInput.XInputGetState((uint)index, out state) != 0 || !Neutral(state)) return -1;
                    }
                    centered = true;
                    return index;
                }
                catch (Xbox360UserIndexNotReportedException) { return -1; }
            }
        }

        private static bool Neutral(XInput.State state)
        {
            return state.Buttons == 0 && state.LT == 0 && state.RT == 0 && state.LX == 0 && state.LY == 0 &&
                state.RX == 0 && state.RY == 0;
        }

        public PhoneXbox()
        {
            if (XInput.CountConnected() >= XInput.PlayerLimit)
                throw new InvalidOperationException("As quatro vagas XInput estão ocupadas.");
            client = new ViGEmClient();
            try
            {
                pad = client.CreateXbox360Controller();
                pad.AutoSubmitReport = false;
                pad.FeedbackReceived += Feedback;
                pad.Connect();
                connected = true;
                Send(new XboxReport());
            }
            catch { Dispose(); throw; }
        }

        private void Feedback(object sender, Xbox360FeedbackReceivedEventArgs args)
        {
            Interlocked.Exchange(ref vibration, Math.Max(args.LargeMotor, args.SmallMotor));
        }

        public void Send(XboxReport report)
        {
            VirtualControllers.WriteXbox(pad, report);
            pad.SubmitReport();
        }

        public void Dispose()
        {
            try
            {
                if (pad != null)
                {
                    pad.FeedbackReceived -= Feedback;
                    try { if (connected) pad.Disconnect(); }
                    finally { ((IDisposable)pad).Dispose(); }
                }
            }
            finally { client.Dispose(); }
        }
    }

    internal sealed class PhoneView
    {
        public int Id, Slot, Latency;
        public string Name, Code, State, Address;
        public bool Pending;
    }

    // Only a successful local approval can allocate a pad. Secrets stay in this instance.
    internal sealed class PhoneHub : IDisposable
    {
        internal const int TimeoutMs = 350, ReserveMs = 15000, TicketMs = 90000, ApprovalMs = 45000;
        private static readonly Regex PlayerName = new Regex(@"^[\p{L}\p{M}\p{Nd} ._-]{1,20}\z");
        private readonly object gate = new object();
        private readonly List<Phone> players = new List<Phone>();
        private readonly Func<IPhonePad> create;
        private readonly Func<long> clock;
        private bool stopped;
        private int nextId;
        private string ticket;
        private long expiry;
        private string error;

        internal sealed class Phone
        {
            internal int Id, Slot = -1, Latency = -1;
            internal string Name, Code, Key, Address;
            internal object Owner;
            internal bool Pending = true;
            internal long Deadline, LastFrame;
            internal XboxReport Last;
            internal IPhonePad Pad;
        }

        public PhoneHub(Func<IPhonePad> create, Func<long> clock)
        {
            this.create = create;
            this.clock = clock;
        }

        internal static string Secret()
        {
            var bytes = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static bool Same(string a, string b)
        {
            if (a == null || b == null || a.Length != 43 || b.Length != 43) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        public string NewTicket()
        {
            lock (gate)
            {
                if (stopped || players.Count >= XInput.PlayerLimit || players.Any(p => p.Pending)) return null;
                expiry = clock() + TicketMs;
                return ticket = Secret();
            }
        }

        public int Seconds
        {
            get { lock (gate) return ticket == null ? 0 : (int)Math.Max(0, (expiry - clock() + 999) / 1000); }
        }

        public string Error { get { lock (gate) return error; } }

        public Phone Join(string token, string name, object owner, string address)
        {
            lock (gate)
            {
                long now = clock();
                if (stopped || !Same(ticket, token) || now >= expiry || players.Count >= XInput.PlayerLimit ||
                    String.IsNullOrWhiteSpace(name) || !PlayerName.IsMatch(name)) return null;
                ticket = null;
                var bytes = new byte[4];
                using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
                var phone = new Phone { Id = ++nextId, Name = name.Trim(), Address = address, Owner = owner,
                    Deadline = now + ApprovalMs, Code = (BitConverter.ToUInt32(bytes, 0) % 1000000).ToString("D6") };
                players.Add(phone);
                return phone;
            }
        }

        public bool Approve(int id)
        {
            lock (gate)
            {
                var p = players.FirstOrDefault(x => x.Id == id && x.Pending);
                if (stopped || p == null || clock() >= p.Deadline) return false;
                try
                {
                    p.Pad = create();
                    p.Pending = false;
                    p.Key = Secret();
                    p.Deadline = clock() + 4500;
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    error = "Não foi possível criar o Xbox 360. Confira o ViGEmBus e as vagas. " + ex.GetBaseException().Message;
                    Remove(p);
                    return false;
                }
            }
        }

        public Phone Resume(string key, object owner, string address)
        {
            lock (gate)
            {
                var p = players.FirstOrDefault(x => Same(x.Key, key));
                if (stopped || p == null || p.Owner != null || p.Slot < 0 || clock() >= p.Deadline) return null;
                p.Owner = owner;
                p.Address = address;
                p.Latency = -1;
                p.LastFrame = clock();
                return p;
            }
        }

        // null = no longer allowed, empty = awaiting approval or Windows slot.
        public string Ready(Phone p, object owner)
        {
            lock (gate)
            {
                if (p.Owner != owner) return null;
                if (p.Pending || p.Slot < 0) return "";
                return "ready " + p.Key + " " + (p.Slot + 1);
            }
        }

        public bool Input(Phone p, object owner, XboxReport report)
        {
            lock (gate)
            {
                long now = clock();
                if (p.Owner != owner || p.Slot < 0 || now - p.LastFrame >= TimeoutMs) return false;
                if (!report.Equals(p.Last))
                {
                    try { p.Pad.Send(report); }
                    catch (Exception) { Remove(p); error = "Falha no Xbox virtual do celular. Conecte novamente."; return false; }
                    p.Last = report;
                }
                p.LastFrame = now;
                return true;
            }
        }

        public int Feedback(Phone p, object owner, int latency)
        {
            lock (gate)
            {
                if (p.Owner != owner || p.Pad == null) return -1;
                p.Latency = latency;
                return p.Pad.Vibration;
            }
        }

        public void Leave(Phone p, object owner)
        {
            lock (gate) if (p.Owner == owner) Remove(p);
        }

        public bool Revoked(Phone p)
        {
            lock (gate) return p.Key == null;
        }

        public void Lost(Phone p, object owner)
        {
            lock (gate)
            {
                if (p == null || p.Owner != owner) return;
                if (p.Pending || p.Slot < 0) { Remove(p); return; }
                p.Owner = null;
                p.Last = new XboxReport();
                p.Deadline = clock() + ReserveMs;
                try { p.Pad.Send(p.Last); }
                catch (Exception) { Remove(p); }
            }
        }

        private void Remove(Phone p)
        {
            players.Remove(p);
            p.Owner = null;
            p.Key = null;
            if (p.Pad == null) return;
            try { p.Pad.Send(new XboxReport()); } catch (Exception) { }
            try { p.Pad.Dispose(); } catch (Exception) { error = "Confira o encerramento do controle virtual no Windows."; }
            p.Pad = null;
        }

        public void Disconnect(int id)
        {
            lock (gate)
            {
                if (id == 0) ticket = null;
                foreach (var p in players.Where(x => id == 0 || x.Id == id).ToArray()) Remove(p);
            }
        }

        // Independent of the UI message pump. Stale frames cannot revive a disconnected owner.
        public void Tick()
        {
            lock (gate)
            {
                long now = clock();
                if (now >= expiry) ticket = null;
                for (int i = players.Count - 1; i >= 0; i--)
                {
                    var p = players[i];
                    if (p.Pending || p.Owner == null)
                    {
                        if (now >= p.Deadline) Remove(p);
                    }
                    else if (p.Slot < 0)
                    {
                        int slot;
                        try { slot = p.Pad.Slot; } catch (Exception) { slot = -1; }
                        if (slot >= 0 && slot < XInput.PlayerLimit && !players.Any(x => x.Slot == slot))
                        {
                            p.Slot = slot;
                            p.LastFrame = now;
                        }
                        else if (now >= p.Deadline)
                        {
                            Remove(p);
                            error = "O Windows não liberou uma vaga XInput. Confira os outros controles.";
                        }
                    }
                    else if (now - p.LastFrame >= TimeoutMs) Lost(p, p.Owner);
                }
            }
        }

        public PhoneView[] Snapshot()
        {
            lock (gate) return players.Select(p => new PhoneView
            {
                Id = p.Id, Name = p.Name, Code = p.Code, Pending = p.Pending, Address = p.Address,
                Slot = p.Slot, Latency = p.Owner == null ? -1 : p.Latency,
                State = p.Pending ? "Confirmar " + p.Code : p.Owner == null ? "Reconectando" :
                    p.Slot < 0 ? "Conectando" : "Conectado"
            }).ToArray();
        }

        public void Dispose()
        {
            lock (gate) { stopped = true; Disconnect(0); }
        }
    }
}
