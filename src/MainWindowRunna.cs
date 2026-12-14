using System;
using System.Linq;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed partial class MainWindow
    {
        private readonly RunnaPreferences runnaPreferences = new RunnaPreferences(AppDomain.CurrentDomain.BaseDirectory);
        private readonly RunnaCues runnaCues = new RunnaCues();
        private int lastPads;
        private int lastPhones;
        private bool wifiStarted;
        private long greetAt;

        private void BeginRunnaCues()
        {
            lastPads = PhysicalPads();
            greetAt = clock.ElapsedMilliseconds + 800;
            var timer = new Timer { Interval = 400 };
            timer.Tick += delegate { CheckRunna(Form.ActiveForm == this); };
            Deactivate += delegate { DismissAutomatic(); };
            Disposed += delegate { timer.Dispose(); };
            timer.Start();
        }

        private int PhysicalPads()
        {
            return input.Devices.Count(d => d.Connected && !d.AlreadyVirtual);
        }

        private void DismissAutomatic()
        {
            if (runnaOverlay != null && runnaOverlay.Automatic) runnaOverlay.HideOverlay();
        }

        private void CueRunna(string id)
        {
            if (runnaPreferences.Interactions && (runnaOverlay == null || !runnaOverlay.Visible))
                runnaCues.Queue(id, clock.ElapsedMilliseconds);
        }

        // Observa apenas mudanças já confirmadas pela interface, fora do envio de comandos.
        private void CheckRunna(bool isActive)
        {
            long now = clock.ElapsedMilliseconds;
            bool foreground = isActive && WindowState != FormWindowState.Minimized
                && !driversPage.Installing && !mappingOpen && calibrating == null
                && (gamesPage == null || !gamesPage.IsPlaying);
            if (!foreground) DismissAutomatic();

            int pads = PhysicalPads();
            if (pads > lastPads) CueRunna(pads == 1 ? "plug" : "party");
            lastPads = pads;
            if (phonePage.Inviting && !wifiStarted) CueRunna("rede");
            wifiStarted = phonePage.Active && (wifiStarted || phonePage.Inviting);
            if (phonePage.ConnectedPhones > lastPhones) CueRunna("pareou");
            lastPhones = phonePage.ConnectedPhones;

            bool available = foreground && (runnaOverlay == null || !runnaOverlay.Visible);
            if (greetAt != 0 && now >= greetAt)
            {
                if (available && runnaPreferences.Welcome && now - greetAt < 2500)
                    runnaCues.Queue(RunnaCues.Greeting(DateTime.Now.Hour, new Random().Next(2) == 1), now);
                greetAt = 0;
            }
            string id = runnaCues.Take(now, available);
            if (id == null) return;
            EnsureRunna();
            runnaOverlay.ShowAutomatic(id);
        }
    }
}
