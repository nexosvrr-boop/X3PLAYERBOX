using System;
using System.Collections.Generic;

namespace PlayParaXbox
{
    public sealed class AxisCalibration
    {
        internal const int DefaultDeadZone = 3900;
        internal const int MaximumCenter = 12000;
        internal const int MaximumDeadZone = 8000;
        public int Center { get; set; }
        public int DeadZone { get; set; }

        internal bool IsValid
        {
            get { return Center >= -MaximumCenter && Center <= MaximumCenter
                && DeadZone >= DefaultDeadZone && DeadZone <= MaximumDeadZone; }
        }
    }

    public sealed class StickCalibration
    {
        public AxisCalibration[] Axes { get; set; }

        internal AxisCalibration GetAxis(int index)
        {
            if (Axes == null || index >= Axes.Length)
                return null;
            AxisCalibration axis = Axes[index];
            return axis != null && axis.IsValid ? axis : null;
        }

        internal static short Apply(short value, AxisCalibration axis)
        {
            int center = axis == null ? 0 : axis.Center;
            int deadZone = axis == null ? AxisCalibration.DefaultDeadZone : axis.DeadZone;
            int delta = value - center;
            int travel = delta < 0 ? 32767 + center : 32767 - center;
            int magnitude = Math.Max(0, Math.Min(travel, Math.Abs(delta)) - deadZone);
            return (short)(Math.Sign(delta) * magnitude * 32767 / (travel - deadZone));
        }
    }

    internal struct StickCentering
    {
        private const int CenterHoldMilliseconds = 90;
        private AxisGate lx, ly, rx, ry;
        public int BlockedAxes { get; private set; }

        public void Apply(ref XboxReport report, long now)
        {
            BlockedAxes = 0;
            if (lx.Blocks(report.LX, now)) { BlockedAxes |= 1; report.LX = 0; }
            if (ly.Blocks(report.LY, now)) { BlockedAxes |= 2; report.LY = 0; }
            if (rx.Blocks(report.RX, now)) { BlockedAxes |= 4; report.RX = 0; }
            if (ry.Blocks(report.RY, now)) { BlockedAxes |= 8; report.RY = 0; }
        }

        public void ResetAxis(Control control)
        {
            switch (control)
            {
                case Control.LX: lx = new AxisGate(); break;
                case Control.LY: ly = new AxisGate(); break;
                case Control.RX: rx = new AxisGate(); break;
                case Control.RY: ry = new AxisGate(); break;
            }
        }

        private struct AxisGate
        {
            private long readyAt;
            private bool ready;

            public bool Blocks(short value, long now)
            {
                if (ready)
                    return false;
                if (value != 0)
                {
                    readyAt = 0;
                    return true;
                }
                if (readyAt == 0)
                    readyAt = now + CenterHoldMilliseconds;
                ready = now >= readyAt;
                return false;
            }
        }
    }

    internal sealed class CalibrationSamples
    {
        public const int AxisCount = 4;
        public const int MinimumSamples = 12;
        private static readonly string[] AxisNames =
        {
            "esquerdo horizontal", "esquerdo vertical", "direito horizontal", "direito vertical"
        };
        private readonly bool[] available;
        private readonly int[] lowest = { 32767, 32767, 32767, 32767 };
        private readonly int[] highest = { -32767, -32767, -32767, -32767 };
        private readonly int[] total = new int[AxisCount];
        public int Count { get; private set; }

        public CalibrationSamples(bool[] available)
        {
            this.available = available;
        }

        public void Add(XboxReport report)
        {
            AddAxis(0, report.LX);
            AddAxis(1, report.LY);
            AddAxis(2, report.RX);
            AddAxis(3, report.RY);
            Count++;
        }

        private void AddAxis(int index, int value)
        {
            lowest[index] = Math.Min(lowest[index], value);
            highest[index] = Math.Max(highest[index], value);
            total[index] += value;
        }

        public StickCalibration Complete(StickCalibration previous, out int calibrated, out string diagnostic)
        {
            calibrated = 0;
            if (Count < MinimumSamples)
            {
                diagnostic = "Amostras insuficientes. Clique em Calibrar para tentar novamente.";
                return previous;
            }
            var axes = new AxisCalibration[AxisCount];
            var issues = new List<string>();
            for (int i = 0; i < axes.Length; i++)
            {
                axes[i] = previous == null ? null : previous.GetAxis(i);
                if (!available[i])
                    continue;
                int center = total[i] / Count;
                int spread = highest[i] - lowest[i];
                if (Math.Abs(center) >= 31000 && spread < 2400)
                    issues.Add(AxisNames[i] + " no limite · possível travamento");
                else if (Math.Abs(center) > AxisCalibration.MaximumCenter || spread > 6500)
                    issues.Add(AxisNames[i] + " fora do centro durante a leitura");
                else
                {
                    int noise = Math.Max(highest[i] - center, center - lowest[i]);
                    int deadZone = Math.Min(AxisCalibration.MaximumDeadZone,
                        Math.Max(AxisCalibration.DefaultDeadZone, noise + 1400));
                    axes[i] = new AxisCalibration { Center = center, DeadZone = deadZone };
                    calibrated++;
                }
            }
            diagnostic = String.Join("  |  ", issues);
            return new StickCalibration { Axes = axes };
        }
    }
}
