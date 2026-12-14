using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Diagnostics;
using System.Text;

namespace PlayParaXbox
{
    internal static class PhoneTests
    {
        private sealed class FakePad : IPhonePad
        {
            public int Slot { get; set; }
            public int Vibration { get { return 42; } }
            public XboxReport Last;
            public bool Disposed;
            public void Send(XboxReport input) { Last = input; }
            public void Dispose() { Disposed = true; }
        }

        private static bool Rejected(Action action)
        {
            try { action(); return false; }
            catch (InvalidDataException) { return true; }
        }

        private static bool Upgrade(string request)
        {
            using (var stream = new MemoryStream())
            {
                var bytes = Encoding.ASCII.GetBytes(request);
                stream.Write(bytes,0,bytes.Length);
                stream.Position = 0;
                return PhoneWire.Upgrade(stream,"192.168.1.4:42836");
            }
        }

        public static void Windows(Action<bool, string> check)
        {
            int before = XInput.ConnectedSlots();
            var clock = Stopwatch.StartNew();
            using (var pad = new PhoneXbox())
            {
                int slot;
                while ((slot = pad.Slot) < 0 && clock.ElapsedMilliseconds < 4500) Thread.Sleep(15);
                check(slot >= 0 && slot < XInput.PlayerLimit && (before & (1 << slot)) == 0, "O celular ocupa uma vaga livre.");
                XInput.State state;
                check(XInput.XInputGetState((uint)slot,out state) == 0 && Neutral(state),
                    "Xbox do celular inicia com todos os eixos zerados.");
                pad.Send(new XboxReport { Buttons=4096,RT=255,LX=25123,RY=-12233 });
                check(XInput.XInputGetState((uint)slot,out state) == 0 && state.Buttons == 4096 && state.LT == 0
                    && state.RT == 255 && state.LX == 25123 && state.RY == -12233, "Multitoque no XInput real.");
                pad.Send(new XboxReport());
                check(XInput.XInputGetState((uint)slot,out state) == 0 && Neutral(state), "Xbox do celular retorna ao repouso.");
            }
            clock.Restart();
            while (XInput.ConnectedSlots()!=before && clock.ElapsedMilliseconds<2000) Thread.Sleep(20);
            check(XInput.ConnectedSlots()==before, "A saída móvel libera sua vaga e preserva as demais.");
        }

        private static bool Neutral(XInput.State state)
        {
            return state.Buttons==0 && state.LT==0 && state.RT==0 &&
                state.LX==0 && state.LY==0 && state.RX==0 && state.RY==0;
        }

        public static void Run(Action<bool,string> check)
        {
            using (var qr = PhonePanel.MakeQr("https://192.168.1.4:42836/#" + PhoneHub.Secret()))
                check(qr.Width >= 140 && qr.Width <= 200 && qr.Width == qr.Height,"Convite local cabe na tela.");
            var net = new PhoneNetwork("Wi-Fi",IPAddress.Parse("192.168.1.4"),IPAddress.Parse("255.255.255.0"));
            check(net.Allows(IPAddress.Parse("192.168.1.25")), "Aceitar a mesma sub-rede privada.");
            foreach (string peer in new[] { "127.0.0.1","192.168.2.7","10.0.0.1","169.254.0.5","::1","203.0.113.7" })
                check(!net.Allows(IPAddress.Parse(peer)), "Restringir rede " + peer);
            check(PhoneNetwork.IsPrivate(IPAddress.Parse("172.31.0.1")) &&
                !PhoneNetwork.IsPrivate(IPAddress.Parse("172.32.0.1")), "Limites da faixa privada.");
            string ws = "GET /pad HTTP/1.1\r\nHost: 192.168.1.4:42836\r\nOrigin: https://192.168.1.4:42836\r\n" +
                "Connection: Upgrade\r\nUpgrade: websocket\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n";
            check(Upgrade(ws),"Handshake local.");
            foreach (var invalid in new[] {ws.Replace("https:","http:"),ws.Replace("Origin:", "Unknown:"),
                ws.Replace("GET ","PUT "),ws.Replace("/pad ","/other "),ws.Replace("Host: ","Host: wrong\r\nHost: "),
                ws.Replace("Origin: https://192.168.1.4", "Origin: https://example.org"), ws.Replace("Host: 192.168.1.4","Host: example.org"),
                ws.Replace("Connection:", "Content-Length: 20\r\nConnection:"), ws.Replace("Version: 13","Version: 12")})
                check(!Upgrade(invalid),"Recusar pedido fora do protocolo.");
            check(Rejected(()=>Upgrade(new string('X',8300))),"Limite de tamanho do cabeçalho.");
            foreach (byte[] header in new[] { new byte[]{2,128},new byte[]{130,12},new byte[]{130,254},new byte[]{194,128} })
                check(Rejected(delegate { byte[] data; PhoneWire.Read(new MemoryStream(header),out data); }), "Limitar quadros.");
            var wire = new byte[] {130,140,4,3,2,1,4,19,2,1,4,3,2,1,4,3,2,1};
            byte[] payload;
            check(PhoneWire.Read(new MemoryStream(wire),out payload)==2 &&
                PhoneWire.Decode(payload).Equals(new XboxReport{Buttons=4096}),"Cruz / A sem RT ou outros comandos.");
            foreach (int size in new[]{0,1,10,11,13,64,125})
                check(Rejected(()=>PhoneWire.Decode(new byte[size])),"Recusar relatório de tamanho diferente.");
            foreach (ushort mask in new ushort[]{0x400,0x800,3,12,0xffff})
            {
                var data = new byte[12];
                data[0]=(byte)mask; data[1]=(byte)(mask>>8);
                check(Rejected(()=>PhoneWire.Decode(data)),"Recusar guia, bits reservados e opostos.");
            }
            var full = new byte[]{0x19,0xF0,255,85,0,128,255,127,1,0,255,255};
            check(PhoneWire.Decode(full).Equals(new XboxReport {Buttons=0xF019, LT=255,RT=85,LX=short.MinValue,
                LY=short.MaxValue,RX=1,RY=-1}),"Multitoque, gatilhos e eixos independentes.");
            long now = 0;
            var pads = Enumerable.Range(0,4).Select(i=>new FakePad { Slot=i }).ToArray();
            int made = 0;
            object owner = new object(), other = new object();
            var held = new XboxReport { Buttons=0x1000, RT=255, LX=-12000, RY=1234 };
            using (var hub = new PhoneHub(()=>pads[made++],()=>now))
            {
                string expired = hub.NewTicket();
                now += PhoneHub.TicketMs;
                check(hub.Join(expired,"Test",owner,"lan")==null,"Prazo do QR.");
                string old = hub.NewTicket(), token = hub.NewTicket();
                check(old!=token && hub.Join(old,"Test",owner,"lan")==null,"Substituir convite.");
                foreach(string name in new[] {"","   ","Nome\n","<tag>","Nome:Teste",new string('a',21)})
                    check(hub.Join(token,name,owner,"lan")==null,"Validar nome.");
                var p = hub.Join(token,"João 1",owner,"lan");
                check(p!=null && p.Code.Length==6 && made==0 && hub.Seconds==0 && hub.NewTicket()==null,"Convite individual.");
                check(hub.Join(token,"Outro",other,"lan")==null && !hub.Input(p,owner,held),"Sem reutilização nem controle antecipado.");
                hub.Disconnect(p.Id);
                check(!hub.Approve(p.Id) && made==0,"Recusar antes de criar saída.");
                p=hub.Join(hub.NewTicket(),"Test",owner,"lan");
                now+=PhoneHub.ApprovalMs; hub.Tick();
                check(!hub.Approve(p.Id)&&made==0,"Autorização vencida.");
                p=hub.Join(hub.NewTicket(),"Test",owner,"lan");
                check(hub.Approve(p.Id)&&!hub.Approve(p.Id)&&made==1,"Aprovação única.");
                hub.Tick();
                check(hub.Ready(p,owner).StartsWith("ready ") && hub.Ready(p,other)==null,"Somente o canal certo obtém a sessão.");
                string key=p.Key;
                check(hub.Resume(key,other,"lan")==null && !hub.Input(p,other,held),"Bloquear segundo cliente.");
                check(hub.Input(p,owner,held)&&pads[0].Last.Equals(held)&&hub.Feedback(p,owner,18)==42,"Enviar ao controle autorizado.");
                now+=349;hub.Tick();check(pads[0].Last.Equals(held),"Preservar sinal recente.");
                now++;hub.Tick();
                check(pads[0].Last.Equals(new XboxReport()) && !pads[0].Disposed && !hub.Input(p,owner,held),
                    "Liberar a 350 ms e rejeitar dados antigos.");
                check(hub.Resume("invalido",other,"lan")==null && hub.Resume(key,other,"lan")==p && made==1,"Reconectar sem duplicar.");
                hub.Lost(p,owner);
                check(hub.Input(p,other,held),"Desconexão antiga não interfere com o novo canal.");
                for(int i=1;i<4;i++)
                {
                    var next=hub.Join(hub.NewTicket(),"Pessoa "+i,new object(),"lan");
                    check(hub.Approve(next.Id),"Aprovação individual.");
                    hub.Tick();
                    check(hub.Input(next,next.Owner,new XboxReport {Buttons=(ushort)(1<<i)}),"Comando isolado.");
                }
                check(hub.NewTicket()==null && hub.Snapshot().Select(x=>x.Slot).Distinct().Count()==4 && pads[0].Last.Equals(held),
                    "Quatro jogadores sem mistura.");
                hub.Lost(p,other);now+=PhoneHub.ReserveMs;hub.Tick();
                check(hub.Resume(key,owner,"lan")==null && pads[0].Disposed,"Reserva encerrada.");
                hub.Disconnect(0);
                check(pads.All(x=>x.Disposed&&x.Last.Equals(new XboxReport()))&&!hub.Snapshot().Any(),"Desconectar todos em repouso.");
            }
            using(var hub = new PhoneHub(()=>{throw new InvalidOperationException("sem vagas");},()=>now))
            {
                var p=hub.Join(hub.NewTicket(),"Rafa",owner,"lan");
                check(!hub.Approve(p.Id)&&hub.Error!=null&&!hub.Snapshot().Any(),"Falha isolada na criação da saída.");
            }
            check(HelpGuide.Find("Como uso o celular por Wi-Fi?").Id=="celular","Ajuda da Runna sobre celular.");
        }
    }
}
