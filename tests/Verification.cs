using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using Keys = System.Windows.Forms.Keys;

namespace PlayParaXbox
{
    internal static class Verification
    {
        private static int assertions;

        private static int Main(string[] args)
        {
            string temporary = Path.Combine(Path.GetTempPath(), "PlayParaXbox-" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                VerifyBindingsAndStorage(temporary);
                VerifyIndividualProfiles(temporary + ".individual");
                VerifyCalibration(temporary + ".calibration");
                VerifyStickCentering();
                VerifyShanWanPs3();
                VerifyControllerTest();
                VerifyNativeXboxPaths();
                VerifyOutputPreference(temporary + ".mode");
                VerifyDriversAndGip(temporary + ".driver");
                VerifyWindowsSlots();
                VerifyLocalGipStream();
                PhoneTests.Run(Check);
                VerifyLaunchTools();
                VerifyExperience(temporary+".play");
                VerifySteamFilter(temporary + ".vdf");
                VerifyGameLibrary(temporary + ".games");
                VerifyGameSearch(temporary + ".scan");
                VerifyAppearance(temporary + ".interface");
                VerifyBackups(temporary + ".backup");
                VerifyHelpTopics();
                VerifyRunnaAssets();
                using (var input = new SdlInput(new ProfileStore(temporary)))
                {
                    VerifyInput(input, args.Contains("--xinput"));
                    if (args.Contains("--xinput"))
                    {
                        PhoneTests.Windows(Check);
                        VerifyPlayStationToWindows(input);
                        VerifyDualShock4ToXbox(input);
                        VerifyReconnect(input);
                    }
                    if (args.Contains("--dualshock4"))
                        VerifyTenDualShock4(input);
                    if (args.Contains("--modern"))
                    {
                        VerifyModernOutput(input, OutputMode.XboxOne);
                        VerifyModernOutput(input, OutputMode.XboxSeries);
                    }
                }
                Console.WriteLine("{0} verificações passaram.", assertions);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
            finally
            {
                File.Delete(temporary);
                File.Delete(temporary + ".individual");
                File.Delete(temporary + ".calibration");
                File.Delete(temporary + ".mode");
                File.Delete(temporary + ".vdf");
            }
        }

        private static void VerifyLaunchTools()
        {
            Check(SetupCheck.Framework(528040)=="4.8" && SetupCheck.Framework(533320).StartsWith("4.8.1") &&
                SetupCheck.Framework(0).Contains("identificada") && SetupCheck.Framework(528039).Contains("atualize"),"Limiares do .NET Framework.");
            var samples=new SignalCheck();
            var windows=new SignalCheck();
            var rest=new XboxReport();
            for(int i=0;i<24;i++)
            {
                samples.Observe(new XboxReport{LX=(short)(i*80),RY=short.MinValue,RT=(byte)(i%5)});
                windows.Observe(rest);
            }
            Check(!samples.Changed && samples.Axes=="direito Y","Ruído pequeno não comprova atividade. Localizar eixo no máximo.");
            Check(DeviceCheck.Result(false,true,samples,windows).Contains("Sem mudança na entrada"),"Sem interação, pedir nova medição.");
            samples.Observe(new XboxReport{Buttons=4096});
            Check(samples.Changed && samples.Axes=="" && DeviceCheck.Result(false,true,samples,windows).Contains("sem mudança no Windows"),
                "Detectar comando sem movimento no Windows.");
            Check(DeviceCheck.Result(false,false,samples,windows).Contains("Sem comparação"),"Não inferir falha em modo sem XInput.");
            Check(DeviceCheck.Result(false,true,samples,new SignalCheck()).Contains("sem vaga"),"Sem leitura da saída.");
            windows.Observe(new XboxReport{LT=165});
            Check(DeviceCheck.Result(false,true,samples,windows).Contains("entrada e no Windows"),"Atividade nos dois estágios.");
            Check(DeviceCheck.Result(true,false,new SignalCheck(),windows).Contains("recebida pelo Windows"),"Xbox direto.");
            var latest=new Uri("https://github.com/nexosvrr-boop/X3PLAYERBOX/releases/latest/download/manifesto.txt");
            string path="/nexosvrr-boop/X3PLAYERBOX/releases/download/v0.6.5/";
            var pinned=SignedRelease.Redirect(latest,path+"manifesto.txt",0);
            const string asset="https://release-assets.githubusercontent.com/github-production-release-asset/1/product?test=1";
            Check(SignedRelease.Redirect(pinned,asset,1).AbsoluteUri==asset,"Canal GitHub → tag → arquivo.");
            Check(SignedRelease.Redirect(new Uri(pinned,"X3PLAYERBOX-0.6.5-win-x64.zip"),asset,0).Host=="release-assets.githubusercontent.com",
                "ZIP versionado no GitHub.");
            Action<Uri,string,int> rejected=(start,destination,hops)=>{
                bool blocked=false;
                try{SignedRelease.Redirect(start,destination,hops);}catch(InvalidDataException){blocked=true;}
                Check(blocked,"Recusar desvio do canal de atualização.");
            };
            rejected(latest,path+"outro.txt",0);
            rejected(latest,path.Replace("nexosvrr-boop","other")+"manifesto.txt",0);
            rejected(latest,asset,2);
            rejected(latest,null,0);
            rejected(latest,asset.Replace("https:","http:"),0);
            rejected(latest,asset.Replace(".com/",".com.example.org/"),0);
            rejected(latest,asset.Replace(".com/",".com:9443/"),0);
            rejected(latest,asset.Replace("https://","https://usuario@"),0);
            rejected(new Uri(asset),asset,1);
            rejected(new Uri("https://example.org/manifesto.txt"),asset,0);
            rejected(new Uri("https://github.com/other/projeto/releases/latest/download/manifesto.txt"),asset,0);
            rejected(latest,"https://127.0.0.1/arquivo",0);
            rejected(latest,"https://github.com/login",0);
            bool noToken=false;
            try{LocalChoice.Download(latest,100,System.Threading.CancellationToken.None,"exemplo",true);}
            catch(InvalidDataException){noToken=true;}
            Check(noToken,"Não entregar credenciais ao atualizador.");
        }

        private static void VerifyExperience(string directory)
        {
            Directory.CreateDirectory(directory);
            try
            {
                var data=PlayData.Load(directory);
                Check(!data.Record && !data.BootConsole && !data.Overlay && data.Sound==0,"A experiência começa na janela, sem telemetria ou sons.");
                Check(InputDevice.PowerLabel(1,64)=="64%" && InputDevice.PowerLabel(2,-1)=="Com fio" &&
                    InputDevice.PowerLabel(3,50)=="Carregando 50%" && InputDevice.PowerLabel(0,-1)=="Sem leitura","Bateria informada pela SDL.");
                var pad=new PadOptions();
                var custom=new PadOptions{Enabled=true,Left=135,Right=90,InvertLY=true,InvertRX=true,TriggerR=200,TriggerL=55,ZoneL=19,ZoneR=0};
                int changes=0;
                for(int i=short.MinValue;i<=short.MaxValue;i++)
                {
                    var original=new XboxReport {LX=(short)i,LY=(short)i,RX=(short)i,RY=(short)i,Buttons=0x1f0f,LT=(byte)i,RT=(byte)i};
                    var stock=original;stock.NormalizeAxes(null);
                    var normal=original;pad.Apply(ref normal,null);
                    var unchanged=original;new PadOptions{Enabled=true}.Apply(ref unchanged,null);
                    if(!stock.Equals(normal)||!stock.Equals(unchanged))changes++;
                    var adjusted=original;custom.Apply(ref adjusted,null);
                    if(adjusted.Buttons!=original.Buttons||adjusted.LT!=original.LT*55/100||adjusted.RT!=Math.Min(255,original.RT*2)
                        ||adjusted.LY!=-adjusted.LX||adjusted.RX!=-adjusted.RY||Math.Abs(i)<6200&&adjusted.LX!=0)changes++;
                }
                Check(changes==0,"65.536 níveis dos eixos, ganho, inversão, saturação dos gatilhos e botões invariantes.");
                var centered=new XboxReport {LX=8672};
                custom.Apply(ref centered,new StickCalibration {Axes=new[]{new AxisCalibration {Center=8672,DeadZone=4700}}});
                Check(centered.LX==0,"Centro da calibração preservado.");
                var nav=new PadNavigation();var press=new XboxReport{Buttons=4096};
                Check(nav.Step(press,0)==System.Windows.Forms.Keys.None,"Não repetir A ao voltar de um jogo.");
                nav.Step(new XboxReport(),10);
                Check(nav.Step(press,20)==System.Windows.Forms.Keys.Enter&&nav.Step(press,950)==System.Windows.Forms.Keys.None,"A inicia apenas uma vez.");
                Check(nav.Step(new XboxReport {LX=27000},1000)==System.Windows.Forms.Keys.Right,"Navegação por analógico.");
                custom.Key=PlayData.Id("pad 1");custom.Name="Julia";data.SetPad(custom);
                data.Profiles.Add("Visitas"); data.Profile="Visitas";data.BootConsole=true;
                var day=DateTime.Today;
                var s=new PlaySession {Game=PlayData.Id("game"),Title="Teste",Profile=data.Profile,Seconds=120,Utc=day.AddMinutes(-1).ToUniversalTime().Ticks};
                Check(s.Within(day,day.AddDays(1))==60 && s.Within(day.AddDays(-1),day)==60,"Divisão da partida à meia-noite.");
                data.History.Add(s);
                var id=Guid.NewGuid().ToString("N");
                data.Artwork.Add(new ArtworkSet{Game=s.Game,Logo=id});
                Directory.CreateDirectory(Path.Combine(directory,"capas"));
                using(var pic=new Bitmap(135,85)) pic.Save(Path.Combine(directory,"capas",id+".png"),ImageFormat.Png);
                data.Move("game","newgame");data.Save();
                var backups=new BackupStore(directory);
                var snap=backups.Create("Experiência 064");
                File.Delete(Path.Combine(directory,PlayData.FileName));
                File.Delete(Path.Combine(directory,"capas",id+".png"));
                backups.Restore(snap);
                var again=PlayData.Load(directory,true);
                Check(again.History.Single().Game==PlayData.Id("newgame") && again.History[0].Profile==again.Profile &&
                    again.Artwork.Single().Game==again.History[0].Game && again.BootConsole && again.Pad(custom.Key).Name=="Julia" &&
                    again.Pad(PlayData.Id("pad 2"))==null,"Perfis, histórico, arte e ajustes independentes no backup.");
                using(var file=File.OpenRead(Path.Combine(directory,"capas",id+".png")))
                using(var decoded=GridArt.Decode(file))Check(decoded.GetPixel(0,0).A==0,"Transparência preservada.");
                Check(GridArt.Parse("{\"success\":true,\"data\":[{\"id\":3,\"name\":\"Corrida\"}]}").Single().name=="Corrida","Ler resultados da API.");
                var matches=new[]{new GridArt.Entry {id=10,name="Corrida"},new GridArt.Entry{id=11,name="Corrida 2"}};
                Check(GridArt.Exact(matches,"corrida").id==10 && GridArt.Exact(matches,"Cor")==null &&
                    GridArt.Exact(matches.Concat(matches).ToArray(),"Corrida")==null, "Só selecionar título exato e inequívoco ao baixar capas.");
                Check(GridArt.Api(new Uri(GridArt.Root+"search/autocomplete/Corrida")) && !GridArt.Api(new Uri("https://www.steamgriddb.com.example.org/api/v2/")) &&
                    GridArt.Cdn(new Uri("https://cdn2.steamgriddb.com/grid/1.png")) && !GridArt.Cdn(new Uri("http://cdn2.steamgriddb.com/grid/1.png")),"Origens de chave e de imagens separadas.");
                Check(!SignedRelease.Permitted("../a.exe")&&!SignedRelease.Permitted("jogos.xml")&&!SignedRelease.Permitted("licencas/../../a.txt")
                    &&SignedRelease.Permitted("VIIPER/viiper.exe"),"O atualizador restringe os arquivos do pacote.");
                using(var signer=new System.Security.Cryptography.RSACryptoServiceProvider(2048,new System.Security.Cryptography.CspParameters(24){Flags=System.Security.Cryptography.CspProviderFlags.CreateEphemeralKey}))
                {
                    signer.PersistKeyInCsp=false;
                    var utf=System.Text.Encoding.UTF8;
                    string key=Convert.ToBase64String(signer.ExportParameters(false).Modulus);
                    string payload="X3PLAYERBOX/1\n9.4.1.0\nhttps://example.org/test.zip\n"+SignedRelease.Digest(new byte[]{5})+"\n"+Convert.ToBase64String(utf.GetBytes("Novidades"));
                    string signed=payload+"\n"+Convert.ToBase64String(signer.SignData(utf.GetBytes(payload),"SHA256"));
                    var update=SignedRelease.Parse(utf.GetBytes(signed),key);
                    Check(update.Newer&&update.Notes=="Novidades","Manifesto assinado RSA/SHA-256.");
                    bool rejected=false;
                    try{ SignedRelease.Parse(utf.GetBytes(signed.Replace("9.4.1.0","9.4.2.0")),key); }catch(InvalidDataException){rejected=true;}
                    Check(rejected,"Manifesto alterado rejeitado.");
                    rejected=false;
                    try{ update.Stage(directory,new byte[]{6}); }catch(InvalidDataException){rejected=true;}
                    Check(rejected,"Pacote com hash diferente recusado.");
                }
            }
            finally {Directory.Delete(directory,true);}
        }

        private static void VerifyWindowsSlots()
        {
            var slots = new WindowsSlots();
            slots.Update(1, 0, false);
            slots.Update(1, 0, false);
            Check(slots.Visible == 1 && slots.Contains(0), "XInput 1/4, zero saídas virtuais, uma linha do Windows.");
            slots.Update(3, 0, true);
            Check(slots.Visible == 1, "Uma nova saída sem número não duplica o jogador.");
            slots.Update(3, 2, false);
            Check(slots.Visible == 1, "Uma saída e um Xbox direto.");
            slots.Update(3, 1, false);
            slots.Update(3, 1, false);
            Check(slots.Visible == 2 && slots.Contains(1), "USB Gamepad no jogador 1 e XInput do Windows no jogador 2.");
            slots.Update(3, 1, false);
            Check(!slots.Contains(0), "Vaga em reserva continua excluída.");
            slots.Update(3, 0, false);
            Check(!slots.Contains(0), "Uma remoção não mostra a saída como um novo Xbox.");
            slots.Update(2, 0, false);
            Check(slots.Visible == 2 && !slots.Contains(-1) && !slots.Contains(4), "Slot 2 sem jogador 1.");
            slots.Update(3, 0, false);
            slots.Update(3, 0, false);
            var both = ControllerEntry.Combine(Enumerable.Empty<ControllerEntry>(), slots.Visible, 0);
            Check(both.Length == 2 && both[0].Direct && both[1].Direct && both[0].Key != both[1].Key
                && both[0].Slot == 0 && both[1].Slot == 1, "Dois XInput diretos são visíveis em ordem.");
            slots.Update(0, 0, false);
            Check(slots.Visible == 0, "Desconexão remove a linha.");
            for (int mask = 0; mask < 16; mask++)
            for (int active = 0; active < 16; active++)
            {
                var visible = new WindowsSlots();
                visible.Update(mask, active, false);
                visible.Update(mask, active, false);
                var rows = ControllerEntry.Combine(Enumerable.Empty<ControllerEntry>(), visible.Visible, 4);
                Check(rows.Select(row => row.Slot).SequenceEqual(Enumerable.Range(0, 4).Where(i => ((mask & ~active) & (1 << i)) != 0))
                    && rows.All(row => row.Direct && row.Device == null && row.Phone == (row.Slot == 2)),
                    "Separar as vagas XInput, celulares e saídas gerenciadas " + mask + "/" + active);
            }
        }

        private static void VerifyDriversAndGip(string folder)
        {
            Directory.CreateDirectory(folder);
            try
            {
                var prefs = new DriverPreferences(folder);
                Check(prefs.Startup && prefs.Notify && !prefs.Download && !prefs.Seen, "Primeira consulta sem download.");
                prefs.Startup = prefs.Notify = false;
                prefs.Download = prefs.Bluetooth = prefs.Seen = true;
                prefs.CheckedUtc = 1234;
                var releases = new DriverInventory();
                releases[DriverPackage.Hide].Available = new Version("1.6.999");
                releases[DriverPackage.Usb].Available = new Version("0.9.8.1");
                prefs.RememberVersions(releases);
                prefs.Save();
                var saved = new DriverPreferences(folder);
                var rescanned = new DriverInventory();
                saved.RestoreVersions(rescanned);
                Check(rescanned[DriverPackage.Hide].Available == new Version("1.6.999")
                    && rescanned[DriverPackage.Usb].Available == new Version("0.9.8.0"),
                    "Conservar resultados de consulta diária sem alterar as versões fixadas.");
                Check(!saved.Startup && !saved.Notify && saved.Download && saved.Seen && saved.Bluetooth &&
                    saved.CheckedUtc == 1234, "Opções locais da Central.");
                var pref = new OutputPreference(Path.Combine(folder, "saida.txt"));
                foreach (OutputMode mode in Enum.GetValues(typeof(OutputMode)))
                {
                    pref.Save(mode, false, true);
                    Check(pref.Load() == mode, "Persistência de " + mode);
                    var scan = new DriverInventory();
                    scan.Recommend(mode, false, false);
                    var ds = scan[DriverPackage.Ds];
                    Check(ds.State == "Opcional" && ds.CanInstall && !ds.Required && !ds.Recommended,
                        "DsHidMini opcional com instalação individual em " + mode);
                    Check(scan.Items.Count(i => i.Required) == (mode == OutputMode.Direct ? 0 : 1)
                        && scan[DriverPackage.Usb].Required == VirtualControllers.IsModern(mode),
                        "Dependência exclusiva de " + mode);
                    scan.Recommend(mode, true, true);
                    Check(scan[DriverPackage.Hide].Required == (mode != OutputMode.Direct)
                        && scan[DriverPackage.Bt].Recommended && !scan[DriverPackage.Bt].Required, "Recomendações Bluetooth e HidHide.");
                    Check(ds.State == "Opcional" && !ds.Required && !ds.Recommended && ds.CanInstall,
                        "Bluetooth mantém DsHidMini fora de Instalar necessários em " + mode);
                    ds.Registered = true;
                    ds.Installed = ds.Available;
                    Check(ds.State == "Instalado" && !ds.CanInstall, "Preservar diagnóstico do DsHidMini instalado.");
                }
                var inventory = new DriverInventory { Legacy = true };
                Check(inventory.Diagnostics().Any(), "Alerta de conflito legado.");
                var usb = inventory[DriverPackage.Usb];
                usb.Registered = true;
                foreach (string version in new[] { "0.9.8.1", "0.9.7.0" })
                {
                    usb.Installed = new Version(version);
                    Check(!usb.CanInstall && usb.State == "Incompatível", "Não alterar outra instalação de USB/IP.");
                }
                Check(DriverCenter.BlockMessage(null, 2, false) == null && DriverCenter.BlockMessage(null, 2, true) != null,
                    "O estado ocupado do Windows adia a consulta automática, mas permite confirmação manual.");
                Check(DriverCenter.BlockMessage("Emulação ativa", 2, false) == "Emulação ativa"
                    && DriverCenter.BlockMessage(null, 3, false) != null && DriverCenter.BlockMessage(null, 4, false) != null
                    && DriverCenter.BlockMessage(null, 5, false) == null, "Distinguir partida, emulação e apresentação.");
                Check(DriverCenter.InstallerProblem(new System.ComponentModel.Win32Exception(1223)).Contains("cancelada")
                    && DriverCenter.InstallerProblem(new System.Net.WebException()).Contains("Usar arquivo"),
                    "Orientar sobre falha de rede e cancelamento de UAC.");
                var hid = inventory[DriverPackage.Hide];
                hid.Registered = true;
                hid.Installed = new Version("1.4.0");
                Check(hid.CanUpdate, "Atualização de HidHide.");
                hid.Incomplete = true;
                Check(!hid.CanInstall && !hid.Missing, "Evitar instalação duplicada em registro parcial.");
                foreach (var p in DriverPackage.All)
                {
                    Check(p.ParseTag(new Uri(p.Releases + "/tag/" + p.Tag(p.Bundled))) == p.Bundled &&
                        DriverFiles.TrustedHost(new Uri(p.Url(p.Bundled))) && p.Hash.Length == 64, "Versão oficial de " + p.Title);
                    var setup = DriverFiles.Installer(new DriverRecord(p), false);
                    Check(setup.Verb == "runas" && setup.UseShellExecute && setup.Arguments.EndsWith("/norestart")
                        && !setup.Arguments.Contains("/quiet"), "Instalação interativa e sem reinício forçado.");
                    using (var invalid = File.OpenRead(typeof(Verification).Assembly.Location))
                        Check(!DriverFiles.Authentic(invalid, p, p.Bundled), "Recusar pacote incorreto para " + p.Title);
                }
                string portable = Path.Combine(folder, "Instaladores");
                Directory.CreateDirectory(portable);
                var bus = new DriverRecord(DriverPackage.Bus);
                Check(DriverFiles.PortableInstaller(folder, bus) == null, "Pasta portátil sem instalador.");
                string sample = Path.Combine(portable, bus.Package.FileName(bus.Available));
                File.WriteAllText(sample, "arquivo inválido");
                Check(DriverFiles.PortableInstaller(folder, bus) == sample, "Localizar o nome oficial na pasta Instaladores.");
                string cache = Path.Combine(folder, "cache");
                bool rejectedPackage = false;
                try { DriverFiles.StageLocal(bus, sample, cache, CancellationToken.None); }
                catch (InvalidDataException ex) { rejectedPackage = ex.Message.Contains("SHA-256"); }
                Check(rejectedPackage && !Directory.EnumerateFiles(cache).Any(), "Rejeitar arquivo adulterado sem deixar pacote no cache.");
                bool cancelledPackage = false;
                try { DriverFiles.StageLocal(bus, sample, cache, new CancellationToken(true)); }
                catch (OperationCanceledException) { cancelledPackage = true; }
                Check(cancelledPackage && !Directory.EnumerateFiles(cache).Any(), "Cancelar cópia sem efeitos colaterais.");
                foreach (string bad in new[] { "http://github.com/", "https://github.com.example.net/",
                    "https://user@github.com/", "https://github.com:1234/" })
                    Check(!DriverFiles.TrustedHost(new Uri(bad)), "Recusar servidor não autorizado.");
                foreach (string bad in new[] { "https://example.org/tag/v1.5.230.0", DriverPackage.Hide.Releases + "/tag/v2.0.0.0",
                    DriverPackage.Hide.Releases + "/tag/v1.6.0.0-beta" })
                {
                    bool blocked = false;
                    try { DriverPackage.Hide.ParseTag(new Uri(bad)); } catch (InvalidDataException) { blocked = true; }
                    Check(blocked, "Recusar lançamento inesperado.");
                }
                Check(DriverFiles.Latest(DriverPackage.Bus) == new Version("1.22.0")
                    && DriverFiles.Latest(DriverPackage.Usb) == new Version("0.9.8.0"), "Versões fixadas sem rede.");
            }
            finally { Directory.Delete(folder, true); }

            var frame = new byte[14];
            for (int bit = 0; bit < 16; bit++)
            {
                GipReport.Encode(new XboxReport { Buttons = (ushort)(1 << bit) }, frame);
                int expected = bit < 10 ? 1 << bit : bit < 12 ? 0 : 1 << (bit - 1);
                Check(BitConverter.ToUInt16(frame, 0) == expected && frame.Skip(2).All(b => b == 0),
                    "Botão independente do gatilho no GIP " + bit);
            }
            GipReport.Encode(new XboxReport { LT = 255, RT = 128, LX = -123, LY = 1234, RX = short.MinValue, RY = short.MaxValue }, frame);
            Check(BitConverter.ToUInt16(frame, 2) == 1023 && BitConverter.ToUInt16(frame, 4) == 514
                && BitConverter.ToInt16(frame, 6) == -123 && BitConverter.ToInt16(frame, 8) == 1234
                && BitConverter.ToInt16(frame, 10) == short.MinValue && BitConverter.ToInt16(frame, 12) == short.MaxValue,
                "Eixos com sinal e gatilhos de 10 bits.");
            GipReport.Encode(new XboxReport(), frame);
            Check(frame.All(b => b == 0), "Soltar todos os comandos GIP.");
            Check(GipReport.NewSlot(3, 7) == 2 && GipReport.NewSlot(2, 3) == 0 && GipReport.NewSlot(0, 3) < 0 &&
                GipReport.NewSlot(1, 2) < 0 && GipReport.NewSlot(1, 1) < 0, "Preservar vagas XInput existentes.");
            using (var one = new GipServer(false))
            using (var series = new GipServer(true))
                Check(one.Profile == "xboxone-gip" && series.Profile == "xboxseries-gip", "Perfis distintos no VIIPER.");
            Check(GipServer.Field("{\"busId\":1, \"devId\":\"2\", \"usbipBusId\":\"1-2\"}", "usbipBusId") == "1-2",
                "Identificador de barramento.");
            Check(HelpGuide.Find("Como uso a central de drivers?").Id == "central" &&
                HelpGuide.Find("Como uso Xbox Series?").Id == "moderno", "Ajuda sobre saídas e drivers.");
        }

        private static void VerifyModernOutput(SdlInput input, OutputMode mode)
        {
            using (var pad = new SimulatedJoystick(1, 0x054c, 0x05c4, 6, 15, 0, "DualShock 4"))
            using (var output = new VirtualControllers())
            {
                pad.Axis(4, short.MinValue);
                pad.Axis(5, short.MinValue);
                input.Pump(); input.Scan();
                var source = input.Devices.Single(d => d.Id == pad.Id);
                foreach (var device in input.Devices) device.Allowed = device == source;
                var clock = Stopwatch.StartNew();
                output.Start(mode);
                while (output.Active && output.PlayerSlot(source) < 0 && clock.ElapsedMilliseconds < 45000)
                {
                    input.Pump(); input.Scan();
                    output.Refresh(new[] { source }, clock.ElapsedMilliseconds, true);
                    output.Send(clock.ElapsedMilliseconds);
                    Thread.Sleep(25);
                }
                int slot = output.PlayerSlot(source);
                Check(slot >= 0, mode + " reconhecido pelo Windows. " + output.Error);
                ushort[] buttons = { 0x1000, 0x2000, 0x4000, 0x8000, 0x20, 0, 0x10, 0x40, 0x80, 0x100, 0x200, 1, 2, 4, 8 };
                for (int i = 0; i < buttons.Length; i++)
                {
                    if (i == 5) continue;
                    pad.Button(i);
                    Check(WaitForXbox(input, output, clock, new[] { slot }, s => s.Buttons == buttons[i] && s.RT == 0 && s.LT == 0)
                        == slot, mode + " botão " + i);
                    pad.Button(i, false);
                    Check(WaitForXbox(input, output, clock, new[] { slot }, s => s.Buttons == 0) == slot, mode + " soltar " + i);
                }
                pad.Axis(4, short.MaxValue); pad.Axis(1, short.MaxValue);
                Check(WaitForXbox(input, output, clock, new[] { slot }, s => s.LT == 255 && s.LY < -30000) == slot,
                    mode + " analógico e gatilho.");
            }
            input.Pump(); input.Scan();
            Thread.Sleep(1000);
        }

        private static void VerifyLocalGipStream()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            try
            {
                listener.Start();
                using (var client = new TcpClient(AddressFamily.InterNetwork))
                {
                    client.Connect((IPEndPoint)listener.LocalEndpoint);
                    client.NoDelay = true;
                    var channel = new GipChannel(client);
                    using (var peer = listener.AcceptTcpClient())
                    using (var reader = new BinaryReader(peer.GetStream()))
                    {
                        peer.NoDelay = true;
                        peer.ReceiveTimeout = 1500;
                        var cross = new XboxReport { Buttons = 0x1000 };
                        channel.Submit(cross, true);
                        Check(reader.ReadUInt16() == 0x800 && reader.ReadBytes(12).All(b => b == 0), "Cruz sem RT no fluxo local.");
                        peer.GetStream().WriteByte(0xAB);
                        Check(client.Client.Poll(1500000, SelectMode.SelectRead), "Primeiro motor recebido.");
                        channel.Submit(cross, false);
                        Check(channel.Motors == 0, "Não aplicar retorno parcial.");
                        peer.GetStream().WriteByte(0xCD);
                        Check(client.Client.Poll(1500000, SelectMode.SelectRead), "Segundo motor recebido.");
                        channel.Submit(new XboxReport(), true);
                        Check(channel.Motors == 0xCDAB && reader.ReadBytes(14).All(b => b == 0),
                            "Liberação e vibração fragmentada no canal local.");
                    }
                }
            }
            finally { listener.Stop(); }
        }

        private static void VerifyGameSearch(string directory)
        {
            Directory.CreateDirectory(directory);
            string a = Path.Combine(directory, "Jogos");
            string b = Path.Combine(directory, "Meus jogos");
            string outside = Path.Combine(directory, "Jogos antigos");
            Func<string,string,string> fixture = (root, name) =>
            {
                string path = Path.Combine(root, name);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, "A busca nunca executa o arquivo.");
                return path;
            };
            try
            {
                string first = fixture(a, @"Ação & aventura\Aventura.exe");
                string alt = fixture(a, @"Ação & aventura\bin\x64\Aventura_x64.EXE");
                string other = fixture(b, @"Bola\Bola\Binaries\Win64\Bola-Win64-Shipping.exe");
                string same = fixture(b, @"Outra edição\Aventura.exe");
                string gone = fixture(a, "Removido.exe");
                string ignored = fixture(outside, "Fora.exe");
                string prior = fixture(b, "Já salvo.exe");
                string setup = fixture(a, "setup.exe");
                foreach (string path in new[] { "unins000.exe", "Uninstall.exe", "Install_Game.exe", "GameLauncher.exe",
                    "CrashReportClient.exe", "UnityCrashHandler64.exe", "vc_redist.x64.exe", "DXSETUP.exe", "game.exe.bak",
                    "config.exe", "updater.exe", "game.exe.txt", "GameConfig.exe", "Desinstalar.exe", "Steam.exe",
                    "Instalador.exe", "Jogo_Desinstalador.exe", "Configurador.exe", "Atualizador.exe", @"Instaladores\Extra.exe", @"_CommonRedist\Foo.exe", @"Engine\Binaries\Aux.exe" })
                    fixture(a, path);
                string file = Path.Combine(directory, "jogos.xml");
                var library = new GameLibrary(file);
                library.Add(new[] { prior });
                library.ToggleFavorite(library.Edit(prior, "Meu favorito", null, false));
                byte[] baseline = File.ReadAllBytes(file);
                string[] roots = { a, b, a.ToUpperInvariant(), Path.GetDirectoryName(first), Path.Combine(b, "Ausente") };
                var result = GameSearch.Scan(roots, library.Games, CancellationToken.None);
                Check(result.Games.Length == 4 && result.Existing == 1 && result.Skipped >= 1,
                    "A busca continua após uma pasta indisponível e omite jogos já existentes.");
                var paths = result.Games.SelectMany(g => g.Paths).ToArray();
                Check(paths.Length == 5 && new[] { first, alt, other, same, gone }.All(paths.Contains),
                    "Apenas executáveis dos locais escolhidos, com subpastas, sem auxiliares nem duplicações.");
                Check(!GameSearch.CanRead(ignored, roots) && !GameSearch.CanRead(Path.Combine(a, "game.exe.txt"), roots),
                    "Um prefixo de pasta parecido e arquivos com outra extensão ficam de fora.");
                var one = result.Games.Single(m => m.Paths.Contains(first));
                Check(one.Paths.SequenceEqual(new[] { first, alt }), "O executável principal e a variante x64 dividem uma linha.");
                var two = result.Games.Single(m => m.Paths.Contains(other));
                Check(two.Name == "Bola", "O nome sugerido não inclui o sufixo técnico da compilação.");
                Check(result.Games.Count(m => m.Name == "Aventura") == 2, "Instalações em pastas diferentes podem ter o mesmo nome.");
                Check(baseline.SequenceEqual(File.ReadAllBytes(file)), "Só buscar mantém a biblioteca intacta.");
                var stop = new CancellationTokenSource();
                stop.Cancel();
                bool canceled = false;
                try { GameSearch.Scan(roots, library.Games, stop.Token); }
                catch (OperationCanceledException) { canceled = true; }
                stop.Dispose();
                Check(canceled && baseline.SequenceEqual(File.ReadAllBytes(file)), "Cancelar a busca não salva atalhos.");
                File.Delete(gone);
                int skipped;
                string[] added = library.AddFound(new[] { one.Entry(1), new GameEntry(ignored), two.Entry(0),
                    new GameEntry(gone), one.Entry(0) }, roots, out skipped);
                Check(added.SequenceEqual(new[] { alt, other }) && skipped == 3, "Revalida o escopo, remoções e duplicatas ao confirmar.");
                var loaded = new GameLibrary(file);
                Check(loaded.Entries.Count() == 3 && loaded.Entries.First().Favorite && loaded.Entries.First().Name == "Meu favorito",
                    "A seleção reabre sem perder o favorito ou importar um item desmarcado.");
                Check(GameSearch.Scan(roots, loaded.Games, CancellationToken.None).Games.Single().Paths.Single() == same,
                    "Repetir a busca não sugere outra variante do jogo importado.");
                Check(loaded.Add(new[] { setup }).Single() == setup, "A escolha manual continua independente dos filtros da busca.");
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void VerifyGameLibrary(string path)
        {
            string directory = path;
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "jogos.xml");
            string first = Path.Combine(directory, "Jogo & amigos.exe");
            string second = Path.Combine(directory, "Corrida.exe");
            string moved = Path.Combine(directory, "Executável novo.exe");
            string originalImage = Path.Combine(directory, "imagem-de-teste.png");
            string savedCover = null;
            try
            {
                File.WriteAllText(first, "fixture");
                File.WriteAllText(second, "fixture");
                var library = new GameLibrary(path);
                Check(!library.Games.Any(), "Biblioteca começa vazia em uma pasta nova.");
                Check(library.Add(new[] { first, second, first.ToUpperInvariant() }).SequenceEqual(new[] { first, second }),
                    "Adicionar jogos evita duplicatas do mesmo executável.");
                Check(new GameLibrary(path).Games.SequenceEqual(new[] { first, second }),
                    "A biblioteca reabre com os dois atalhos, incluindo caracteres especiais.");
                Check(new GameLibrary(path).Entries.First().Name == "Jogo & amigos",
                    "A biblioteca original usa o nome do executável como título.");
                using (var sample = new Bitmap(640, 320))
                    sample.Save(originalImage, ImageFormat.Png);
                using (var cover = GameCover.Read(originalImage))
                {
                    Check(cover.Size == new Size(640, 320), "A capa horizontal conserva a proporção da imagem original.");
                    var edited = library.Edit(first, "  Edição & amigos  ", cover, false);
                    savedCover = library.CoverPath(edited);
                }
                File.Delete(originalImage);
                var reopened = new GameLibrary(path);
                var restored = reopened.Entries.First();
                Check(!restored.Favorite, "Bibliotecas anteriores continuam abrindo sem favoritos.");
                reopened.ToggleFavorite(restored);
                Check(new GameLibrary(path).Entries.First().Favorite, "Favorito salvo com o jogo correto.");
                Check(restored.Name == "Edição & amigos" && restored.Path == first && File.Exists(reopened.CoverPath(restored)),
                    "O nome e a cópia da capa sobrevivem ao fechamento e remoção da imagem escolhida.");
                Check(reopened.Edit(first, "Clube", null, false).CoverId == restored.CoverId,
                    "Editar apenas o título mantém a capa escolhida.");
                File.Move(first, moved);
                var relocated = reopened.Relocate(first, moved);
                Check(relocated.Favorite && relocated.Name == "Clube" && relocated.CoverId == restored.CoverId
                    && new GameLibrary(path).Games.SequenceEqual(new[] { moved, second })
                    && GameLibrary.StartInfo(moved).FileName == moved, "Localizar preserva o nome, a capa e a posição do atalho.");
                bool duplicate = false;
                try { reopened.Relocate(moved, second); }
                catch (ArgumentException) { duplicate = true; }
                Check(duplicate && reopened.Entries.First() == relocated, "Localizar rejeita um executável já cadastrado.");
                File.Move(moved, first);
                reopened.Relocate(moved, first);
                var reset = reopened.Edit(first, "", null, true);
                Check(reset.Favorite, "Voltar ao ícone original preserva o favorito.");
                reopened.ToggleFavorite(reset);
                Check(!new GameLibrary(path).Entries.Any(item => item.Favorite), "Desmarcar favorito persiste.");
                Check(reset.Name == "Jogo & amigos" && reset.CoverId == null && !File.Exists(savedCover),
                    "A restauração volta ao nome e ícone do executável e libera a imagem anterior.");
                library = reopened;
                var launch = GameLibrary.StartInfo(first);
                Check(launch.FileName == first && launch.WorkingDirectory == Path.GetDirectoryName(first),
                    "O jogo abre usando sua própria pasta como diretório de trabalho.");
                library.Remove(first);
                Check(File.Exists(first) && new GameLibrary(path).Games.SequenceEqual(new[] { second }),
                    "Remover um atalho preserva o executável e os demais jogos.");
                File.Delete(second);
                File.Delete(moved);
                Check(new GameLibrary(path).Games.Single() == second, "Retirar uma unidade preserva o atalho salvo.");
                bool missing = false;
                try { GameLibrary.StartInfo(second); }
                catch (FileNotFoundException) { missing = true; }
                Check(missing, "Tentar abrir um jogo ausente informa que o executável está indisponível.");
            }
            finally
            {
                File.Delete(path);
                File.Delete(first);
                File.Delete(second);
                File.Delete(originalImage);
                if (savedCover != null)
                    File.Delete(savedCover);
                string coverDirectory = Path.Combine(directory, "capas");
                if (Directory.Exists(coverDirectory))
                    Directory.Delete(coverDirectory);
                Directory.Delete(directory);
            }
        }

        private static void VerifyVisualPreferences(string directory)
        {
            string path = Path.Combine(directory, InterfaceStyle.FileName);
            string source = Path.Combine(directory, "amostra.png");
            using (var bitmap = new System.Drawing.Bitmap(160,90))
                bitmap.Save(source, System.Drawing.Imaging.ImageFormat.Png);
            byte[] bytes = WallImage.Import(source);
            var look = InterfaceStyle.Create(InterfaceStyle.Steam, System.Drawing.Color.Black, System.Drawing.Color.White,
                Wall.Foto, 78, false, false, bytes);
            look.Save(directory);
            File.Delete(source);
            var result = InterfaceStyle.Load(directory);
            Check(result.Basis == InterfaceStyle.Steam && !result.Animate && !result.Splash &&
                result.Wallpaper == Wall.Foto && result.Strength == 78, "As preferências de aparência são independentes.");
            Check(result.Photo.SequenceEqual(bytes) && !File.ReadAllText(path).Contains(source),
                "O fundo funciona mesmo sem o arquivo original.");
            var backups = new BackupStore(directory);
            var profile = backups.Create("Aparência com foto");
            InterfaceStyle.Default.Save(directory);
            backups.Restore(profile);
            var recovered = InterfaceStyle.Load(directory);
            Check(recovered.Photo != null && recovered.Photo.SequenceEqual(bytes) && recovered.Basis == InterfaceStyle.Steam
                && !recovered.Animate && !recovered.Splash, "Restaurar o backup recupera a foto e as opções de aparência.");
            Check(result.Background.GetBrightness() < .3 && result.Accent.GetBrightness() > .6,
                "O destaque continua visível com cores extremas.");
            using (var image = WallImage.Render(result, new System.Drawing.Size(247, 89)))
                Check(image.Width == 247 && image.Height == 89, "O fundo preenche a área de prévia.");
            Check(!WallImage.DimensionsAllowed(bytes, 100, 50) && !WallImage.DimensionsAllowed(new byte[10], 200, 200),
                "Imagens truncadas ou muito grandes são rejeitadas.");
            File.WriteAllText(path, "steam\r\nvisual1|-|-|Foto|64|0|1\r\n???");
            var bad = InterfaceStyle.Load(directory);
            Check(bad.Basis == InterfaceStyle.Steam && bad.Photo == null && bad.Wallpaper == Wall.Tema &&
                !bad.Animate && bad.Splash, "Uma foto danificada preserva o tema e as opções válidas.");
            File.WriteAllText(path, "classic\r\nvisual1|-|-|Ondas|200|1|0");
            Check(InterfaceStyle.Load(directory) == InterfaceStyle.Classic, "Valores fora do limite preservam o tema.");
            InterfaceStyle.Default.Save(directory);
            Check(InterfaceStyle.Load(directory) == InterfaceStyle.Default && File.ReadAllLines(path).Length == 1,
                "Restaurar o padrão remove a imagem e os ajustes do arquivo.");
        }

        private static void VerifyAppearance(string directory)
        {
            Directory.CreateDirectory(directory);
            try
            {
                Check(InterfaceStyle.Load(directory) == InterfaceStyle.Default,
                    "Uma pasta nova inicia com o visual original.");
                string path = Path.Combine(directory, "saida-preferida.txt");
                new OutputPreference(path).Save(OutputMode.ParsecXbox360, true, true);
                byte[] previous = File.ReadAllBytes(path);
                Check(InterfaceStyle.All.Select(style => style.Id).Distinct().Count() == 5,
                    "O seletor tem cinco visuais independentes.");
                foreach (var style in InterfaceStyle.All)
                {
                    style.Save(directory);
                    Check(InterfaceStyle.Load(directory) == style, "Reabrir mantém o visual " + style.Name);
                    Check(File.ReadAllBytes(path).SequenceEqual(previous),
                        "Mudar para " + style.Name + " preserva as opções de emulação.");
                }
                VerifyVisualPreferences(directory);
                Check(File.ReadAllBytes(path).SequenceEqual(previous), "Personalizar o fundo preserva as opções da emulação.");
                File.WriteAllText(Path.Combine(directory, InterfaceStyle.FileName), "outra-versao");
                Check(InterfaceStyle.Load(directory) == InterfaceStyle.Default,
                    "Um estilo desconhecido volta ao padrão sem bloquear a abertura.");
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void VerifyBackups(string directory)
        {
            string original = Path.Combine(directory, "origem");
            string target = Path.Combine(directory, "nova-versao");
            Directory.CreateDirectory(original);
            Directory.CreateDirectory(target);
            try
            {
                string game = Path.Combine(original, "Vôlei.exe");
                File.WriteAllText(game, "fixture");
                var library = new GameLibrary(Path.Combine(original, "jogos.xml"));
                library.Add(new[] { game });
                GameEntry entry;
                using (var cover = new Bitmap(30, 45))
                    entry = library.Edit(game, "Vôlei de sábado", cover, false);
                string[] settings = { "jogos.xml", "perfis-controles.xml", "saida-preferida.txt", "biblioteca-preferencias.txt" };
                var controller = new MappingProfile
                {
                    Device = "controle",
                    Bindings = new List<Binding> { new Binding { Control = Control.Cross, Kind = InputKind.Button, Index = 0 } },
                    Calibration = new StickCalibration { Axes = new[] { new AxisCalibration { Center = 260, DeadZone = 5100 } } }
                };
                new ProfileStore(Path.Combine(original, settings[1])).Save(controller);
                new OutputPreference(Path.Combine(original, settings[2])).Save(OutputMode.SteamXbox360, true, true);
                File.WriteAllLines(Path.Combine(original, settings[3]), new[] { "1", "2" });
                var look = LibraryLook.Load(original);
                Check(look.View == LibraryView.Default && look.Titles && !look.Fit && look.Order == 1 && look.SizeIndex == 2,
                    "Preferências anteriores mantêm a ordem, o tamanho e a biblioteca padrão.");
                File.WriteAllText(Path.Combine(original, settings[3]), "10\n-1\n200\ninesperado\n-1");
                var unknown = LibraryLook.Load(original);
                Check(unknown.View == LibraryView.Default && unknown.Order == 0 && unknown.SizeIndex == 1 && unknown.Titles && !unknown.Fit,
                    "Opções inválidas da biblioteca voltam aos valores padrão.");
                File.WriteAllLines(Path.Combine(original, settings[3]), new[] { "1", "2", "Catalog", "0", "1" });
                var previous = LibraryLook.Load(original);
                Check(previous.View == LibraryView.Catalog && !previous.ConsoleCarousel && !previous.Titles && previous.Fit,
                    "O console segue o Catálogo de uma instalação anterior sem exigir nova personalização.");
                var sample = new[] { new GameEntry("b.exe","B"), new GameEntry("c.exe","C"), new GameEntry("a.exe","A") };
                for (int order=0; order<3; order++)
                {
                    var ordered = new LibraryLook { Order=order };
                    Check(string.Concat(ordered.Sort(sample).Select(g=>g.Name)) == new[] { "ABC","CBA","BCA" }[order],
                        "Ordem da biblioteca e do console · " + order);
                }
                foreach (LibraryView view in Enum.GetValues(typeof(LibraryView)))
                {
                    var next = look.Copy();
                    next.View = view;
                    next.Titles = false;
                    next.Fit = true;
                    next.Save(original);
                    var loaded = LibraryLook.Load(original);
                    Check(loaded.View == view && loaded.Order == 1 && loaded.SizeIndex == 2 && !loaded.Titles && loaded.Fit &&
                        look.View == LibraryView.Default && look.Titles, "Visual independente e persistente · " + view);
                    next.ConsoleCarousel = true;
                    next.Save(original);
                    var carousel = LibraryLook.Load(original);
                    Check(carousel.ConsoleCarousel && carousel.View==view, "Carrossel opcional preserva o visual escolhido · " + view);
                    carousel.ConsoleCarousel = false;
                    carousel.Save(original);
                    Check(!LibraryLook.Load(original).ConsoleCarousel, "Voltar ao visual da biblioteca · " + view);
                    foreach (var area in new[] { new Size(854,360), new Size(1280,550), new Size(1920,825), new Size(3840,1650) })
                    for (int size=0; size<3; size++)
                    {
                        var style = loaded.Copy();
                        style.SizeIndex = size;
                        style.Titles = size!=0;
                        var full = new LibraryGrid(style,area.Width,area.Height,83,46,-1,true);
                        bool valid = full.View==view && (full.Sidebar>0)==(view==LibraryView.Catalog || view==LibraryView.Default);
                        for (int i=0; i<83; i++)
                        {
                            var cell = full.Cell(i);
                            if (view==LibraryView.Panorama && i!=46 && cell.IsEmpty) continue;
                            valid &= cell.Width>0 && cell.Height>0 && cell.Left>=full.Sidebar && cell.Right<=area.Width &&
                                cell.Top>=0 && cell.Bottom<=full.TotalHeight && cell.Height<=full.Height;
                        }
                        int down = full.Move(0,Keys.Down);
                        Check(valid && down==(view==LibraryView.Panorama ? 1 : full.FirstRow) && full.Move(down,Keys.Up)==0 &&
                            full.Move(46,Keys.Right)==47 && full.Move(46,Keys.Left)==45 && full.Move(46,Keys.End)==82 &&
                            full.Move(0,Keys.Up)==0 && full.Move(82,Keys.Down)==82,
                            "Console · " + view + " / " + area.Width + " / " + size);
                    }
                    if (view == LibraryView.Default) continue;
                    foreach (int width in new[] { 718, 1010, 1920 })
                    for (int scale = 0; scale < 3; scale++)
                    {
                        next.SizeIndex = scale;
                        var grid = new LibraryGrid(next, width, 320, 83, 46);
                        bool reachable = true;
                        for (int i = 0; i < 83; ++i)
                        {
                            var cell = grid.Cell(i);
                            if (cell.IsEmpty && view == LibraryView.Panorama && i != 46) continue;
                            int y = Math.Min(cell.Top, grid.TotalHeight - grid.Height);
                            reachable &= cell.Width > 0 && cell.Height > 0 && cell.X >= grid.Sidebar &&
                                cell.Right <= width && cell.Bottom <= grid.TotalHeight &&
                                i >= grid.FirstVisible(y) && i < grid.EndVisible(y);
                            if (i > 0) reachable &= !cell.IntersectsWith(grid.Cell(i - 1));
                        }
                        Check(reachable && grid.Move(0, System.Windows.Forms.Keys.Left) == 0 &&
                            grid.Move(82, System.Windows.Forms.Keys.Right) == 82 && grid.Move(46, System.Windows.Forms.Keys.Home) == 0 &&
                            grid.Move(1, System.Windows.Forms.Keys.End) == 82,
                            "Navegação, área visível e tamanho das capas · " + view + " / " + width + " / " + scale);
                    }
                }
                previous.ConsoleCarousel = true;
                previous.Save(original);
                library.ToggleFavorite(entry);
                File.WriteAllText(Path.Combine(original, "fora-do-backup.txt"), "preservar");

                var source = new BackupStore(original);
                var legacy = source.Create("Versão sem tema");
                var voice = new RunnaPreferences(original);
                File.WriteAllText(Path.Combine(original, RunnaPreferences.FileName), "1\r\n0");
                var invalidPrefs = new RunnaPreferences(original);
                Check(!invalidPrefs.Welcome && !invalidPrefs.Interactions && !invalidPrefs.Sound,
                    "Um arquivo incompleto não dispara áudio.");
                File.Delete(Path.Combine(original, RunnaPreferences.FileName));
                Check(voice.Sound && voice.Welcome && voice.Interactions, "A instalação nova habilita voz, saudação e interações.");
                voice.Sound = false;
                voice.Welcome = false;
                Check(voice.Save(), "A Runna salva as opções de voz.");
                InterfaceStyle.Xbox.Save(original);
                var profile = source.Create("Minha coleção");
                source.Restore(legacy);
                Check(!new RunnaPreferences(original).Sound, "Um perfil antigo não reativa o som da Runna.");
                Check(InterfaceStyle.Load(original) == InterfaceStyle.Default,
                    "O perfil antigo restaura os dados com o visual padrão.");
                source.Delete(legacy);
                InterfaceStyle.Xbox.Save(original);
                var renamed = source.Rename(profile, "Casa & amigos");
                Check(source.List().Single().Name == "Casa & amigos" && profile.File == renamed.File,
                    "Perfis têm nome editável e mantêm o mesmo ZIP.");
                string zip = Path.Combine(directory, "portatil.zip");
                source.Export(renamed, zip);
                source.Delete(renamed);
                Check(source.List().Length == 0 && File.Exists(zip) && File.Exists(game),
                    "Excluir um perfil remove somente o backup local.");

                var destination = new BackupStore(target);
                var imported = destination.Import(zip);
                Check(imported.Name == "Casa & amigos" && !File.Exists(Path.Combine(target, settings[0])),
                    "Importar disponibiliza o perfil sem aplicar as configurações.");
                File.WriteAllText(Path.Combine(target, settings[0]), "<Jogos />");
                File.WriteAllText(Path.Combine(target, "fora-do-backup.txt"), "preservar");
                Directory.CreateDirectory(Path.Combine(target, settings[2]));
                bool blocked = false;
                try { destination.Restore(imported); }
                catch (IOException) { blocked = true; }
                catch (UnauthorizedAccessException) { blocked = true; }
                Check(blocked && !destination.RecoveryPending
                    && File.ReadAllText(Path.Combine(target, settings[0])) == "<Jogos />"
                    && !File.Exists(Path.Combine(target, settings[1])),
                    "Uma gravação bloqueada preserva a configuração anterior inteira.");
                Directory.Delete(Path.Combine(target, settings[2]));
                destination.Restore(imported);
                var restoredVoice = new RunnaPreferences(target);
                Check(!restoredVoice.Sound && !restoredVoice.Welcome && restoredVoice.Interactions, "O perfil recupera as três opções independentes da Runna.");
                Check(InterfaceStyle.Load(target) == InterfaceStyle.Xbox, "Exportar e importar restaura o visual escolhido.");
                var restored = new GameLibrary(Path.Combine(target, settings[0]));
                Check(restored.Entries.Single().Favorite && LibraryLook.Load(target).View == LibraryView.Catalog &&
                    LibraryLook.Load(target).Fit && LibraryLook.Load(target).ConsoleCarousel, "O perfil mantém os visuais da biblioteca e do console e o favorito.");
                Check(restored.Entries.Single().Path == game && restored.Entries.Single().Name == entry.Name,
                    "Restaurar em outra pasta recupera a biblioteca com os caminhos originais.");
                Check(settings.All(name => File.ReadAllBytes(Path.Combine(original, name)).SequenceEqual(
                    File.ReadAllBytes(Path.Combine(target, name)))), "A restauração preserva todos os arquivos de configuração e de calibração.");
                Check(File.ReadAllBytes(library.CoverPath(entry)).SequenceEqual(File.ReadAllBytes(restored.CoverPath(restored.Entries.Single())))
                    && File.ReadAllText(Path.Combine(target, "fora-do-backup.txt")) == "preservar",
                    "Restaurar copia a capa e preserva arquivos de fora do backup.");
                File.Copy(zip, Path.Combine(target, "backups", "restauracao-pendente.zip"));
                File.WriteAllText(Path.Combine(target, settings[0]), "<Jogos />");
                new BackupStore(target).Recover();
                Check(!destination.RecoveryPending && new GameLibrary(Path.Combine(target, settings[0])).Games.Single() == game,
                    "Uma nova abertura recupera a configuração registrada antes de uma operação interrompida.");

                string invalid = Path.Combine(directory, "invalido.zip");
                File.Copy(zip, invalid);
                using (var archive = new ZipArchive(File.Open(invalid, FileMode.Open), ZipArchiveMode.Update))
                    archive.CreateEntry("../nao-extrair.txt");
                bool rejected = false;
                try { destination.Import(invalid); }
                catch (InvalidDataException) { rejected = true; }
                Check(rejected && destination.List().Length == 1 && !File.Exists(Path.Combine(target, "nao-extrair.txt")),
                    "Importação rejeita caminhos externos e preserva os perfis existentes.");
            }
            finally { Directory.Delete(directory, true); }
        }

        private static void VerifyHelpTopics()
        {
            Check(HelpGuide.Find("O que é um backup?").Id == "backup", "Runna explica o backup.");
            Check(HelpGuide.Find("Para que serve um perfil de backup?").Id == "perfil", "Runna distingue o perfil da cópia.");
            Check(HelpGuide.Find("Como restauro um backup?").Id == "restaurar", "Runna explica a restauração.");
            Check(HelpGuide.Find("Como mudo o visual do programa?").Id == "interface", "Runna explica os temas.");
            Check(HelpGuide.Find("Como colocar o tema Steam?").Id == "interface", "O tema Steam é distinto da saída Steam Remote.");
            Check(HelpGuide.Find("Como calibro o analógico?").Id == "mapa", "Assistente encontra calibração com acentos.");
            Check(HelpGuide.Find("Como baixar o Parsec?").Id == "parsec", "Assistente leva ao download e guia específicos do Parsec.");
            Check(HelpGuide.Find("Como buscar em pastas?").Id == "jogos", "Ajuda da busca automática leva à biblioteca.");
            Check(HelpGuide.Find("Como adicionar jogo?").Id == "jogos", "Assistente encontra a biblioteca pelo comando.");
            Check(HelpGuide.Find("Quantos controles estão conectados?").Id == "status", "Assistente encontra o diagnóstico da situação atual.");
            Check(HelpGuide.Find("Qual a temperatura da Lua?") == null, "Pergunta fora dos tópicos mostra a orientação de pesquisa.");
        }

        private static void VerifyRunnaAssets()
        {
            var lines = RunnaAssets.ReadLines();
            Check(lines.Where(line => line.Question.Length > 0).Select(line => line.Id)
                .SequenceEqual(HelpGuide.Topics.Select(topic => topic.Id)), "A Runna mostra uma pergunta para cada tópico do manual.");
            Check(lines[0].Caption == "Olá! Em que a Runna pode lhe ajudar hoje?"
                && lines.Length == 41 && lines.Select(x => x.Id).Distinct().Count() == 41
                && lines.Skip(1).Take(20).All(line => line.Question.Length > 0 && line.Interaction.Length == 0)
                && lines.Skip(21).All(line => line.Question.Length == 0 && line.Interaction.Length > 0),
                "A Runna mantém a saudação, 20 respostas e 20 interações independentes.");
            var ids = "manha1 manha2 tarde1 tarde2 noite1 noite2 plug party ligou desligou mapeou calibrou adicionou favoritou biblioteca tema rede pareou criou exportou";
            Check(lines.Skip(21).Select(x => x.Id).SequenceEqual(ids.Split(' ')), "Todas as interações têm uma gravação.");
            Check(RunnaCues.Greeting(4, false) == "noite1" && RunnaCues.Greeting(5, true) == "manha2"
                && RunnaCues.Greeting(11, false) == "manha1" && RunnaCues.Greeting(12, true) == "tarde2"
                && RunnaCues.Greeting(17, false) == "tarde1" && RunnaCues.Greeting(18, true) == "noite2",
                "Saudações respeitam os limites de horário.");
            var cues = new RunnaCues();
            cues.Queue("plug", 0);
            Check(cues.Take(300, true) == "plug" && cues.Take(400, true) == null, "A interação aparece uma única vez.");
            cues.Queue("party", 4500);
            cues.Queue("plug", 8000);
            Check(cues.Take(8100, true) == null, "Sem sobreposição nem repetição rápida.");
            cues.Queue("party", 9000);
            Check(cues.Take(9100, false) == null && cues.Take(9200, true) == null, "Eventos em segundo plano são descartados.");
            cues.Queue("party", 10000);
            Check(cues.Take(12000, true) == null, "Uma fala atrasada não interrompe o usuário.");
            cues.Queue("plug", 30299);
            Check(cues.Take(30299, true) == null, "O intervalo conta a partir da reprodução, não do pedido.");
            cues.Queue("plug", 30300);
            Check(cues.Take(30500, true) == "plug", "Um evento novo volta a funcionar após o intervalo.");
            var fingerprints = new HashSet<string>();
            using (var hash = System.Security.Cryptography.SHA256.Create())
            foreach (var line in lines)
                using (var wav = RunnaAssets.Open(line.Id + ".wav"))
                {
                    int duration = RunnaAssets.WaveDuration(wav);
                    var data = new BinaryReader(wav).ReadBytes((int)wav.Length);
                    Check(line.Caption.Length > 0 && duration >= 900 && duration < 30000
                        && BitConverter.ToInt16(data, 22) == 1 && BitConverter.ToInt16(data, 34) == 16
                        && BitConverter.ToInt32(data, 24) == 24000 && BitConverter.ToInt32(data, 40) == data.Length - 44
                        && fingerprints.Add(Convert.ToBase64String(hash.ComputeHash(data)))
                        && Enumerable.Range(22, data.Length / 2 - 22).Any(i => Math.Abs((int)BitConverter.ToInt16(data, i * 2)) > 1500),
                        "A fala " + line.Id + " tem legenda, áudio distinto e PCM mono válido.");
                    wav.Position = 0;
                    using (var player = new System.Media.SoundPlayer(wav)) player.Load();
                }
            foreach (string sheet in new[] { "quadros.png", "gestos.png", "novas.png" })
                using (var stream = RunnaAssets.Open(sheet))
                using (var image = new System.Drawing.Bitmap(stream))
                    Check(image.Width > 0 && image.Height > 0 && image.GetPixel(0, 0).A == 0,
                        "A folha de poses " + sheet + " tem transparência.");
            Check(HidHideSession.IsSameApplication(@"D:\VersaoAntiga\PlayParaXbox.exe", @"D:\Atual\X3PLAYERBOX.exe")
                && !HidHideSession.IsSameApplication(@"D:\Outro.exe", @"D:\Atual\X3PLAYERBOX.exe"),
                "A recuperação aceita as regras da versão anterior e preserva as regras de outros programas.");
        }

        private static void VerifyShanWanPs3()
        {
            var state = new RawState(4, 19, 0);
            var mapping = AutomaticMappings.Find("054C:0268", state);
            Check(mapping != null && mapping.Fits(state), "O ShanWan USB usa um mapa para quatro eixos e dezenove botões.");
            Check(mapping.Read(state).Equals(new XboxReport()), "Controle em repouso mantém os gatilhos zerados.");

            state.Buttons[14] = true;
            state.Buttons[13] = true;
            state.Buttons[8] = true;
            state.Buttons[9] = true;
            state.Buttons[4] = true;
            state.Axes[0] = short.MaxValue;
            state.Axes[3] = short.MinValue;
            var report = mapping.Read(state);
            Check(report.Buttons == 0x3001 && report.LT == 255 && report.RT == 255
                && report.LX == short.MaxValue && report.RY == short.MaxValue,
                "Cruz, círculo, direcional, os dois gatilhos e os analógicos chegam aos campos Xbox corretos.");
            Check(AutomaticMappings.Find("054C:0268", new RawState(6, 19, 0)) == null
                && AutomaticMappings.Find("054C:0268", new RawState(6, 13, 1)) == null
                && AutomaticMappings.Find("1209:0101", state) == null,
                "Outras interfaces e outros modelos usam o mapeamento normal.");
            var badTrigger = new Sdl.GamepadBinding { InputType = Sdl.BindingType.Axis, InputIndex = 4,
                OutputType = Sdl.BindingType.Axis, OutputIndex = 5 };
            Check(badTrigger.UsesXboxOutput && !badTrigger.Fits(state),
                "Um mapa SDL que lê um quinto eixo em um PS3 de quatro eixos é incompatível.");
        }

        private static void VerifyControllerTest()
        {
            var raw = new RawState(4, 19, 1);
            var neutral = new XboxReport();
            var a = new XboxReport { Buttons = 0x1000 };
            var x = new XboxReport { Buttons = 0x4000 };
            var confirmed = new ControllerTestStep(Control.Cross, raw, neutral, neutral, 0);
            var wrongMap = new ControllerTestStep(Control.Cross, raw, neutral, neutral, 0);
            var virtualFailure = new ControllerTestStep(Control.Cross, raw, neutral, neutral, 0);
            var unavailable = new ControllerTestStep(Control.Cross, raw, neutral, null, 0);
            raw.Buttons[14] = true;
            confirmed.Observe(raw, a, a, 50);
            wrongMap.Observe(raw, x, x, 50);
            virtualFailure.Observe(raw, a, neutral, 50);
            unavailable.Observe(raw, a, null, 50);
            Check(!confirmed.Finished && confirmed.Physical.Index == 14, "O teste aguarda soltar a Cruz depois de registrar o botão físico.");
            raw.Buttons[14] = false;
            confirmed.Observe(raw, neutral, a, 75);
            Check(!confirmed.Finished, "A liberação do Xbox pode chegar depois da liberação física.");
            confirmed.Observe(raw, neutral, neutral, 100);
            wrongMap.Observe(raw, neutral, neutral, 75);
            wrongMap.Observe(raw, neutral, neutral, 350);
            virtualFailure.Observe(raw, neutral, neutral, 75);
            virtualFailure.Observe(raw, neutral, neutral, 350);
            unavailable.Observe(raw, neutral, null, 75);
            unavailable.Observe(raw, neutral, null, 350);
            Check(confirmed.Finished && confirmed.Result(true) == "Confirmado", "O teste confirma entrada, mapeamento e XInput.");
            Check(wrongMap.Result(true) == "Comando mapeado diferente do esperado", "O teste identifica Cruz mapeada para Xbox X.");
            Check(virtualFailure.Result(true) == "Comando não recebido pelo Windows", "O teste distingue ausência de entrega ao XInput.");
            Check(unavailable.Result(true) == "Entrada e mapa confirmados", "Uma saída desativada produz confirmação parcial.");

            var axis = new ControllerTestStep(Control.LX, raw, neutral, neutral, 0);
            raw.Axes[0] = 26000;
            var moved = new XboxReport { LX = 26000 };
            axis.Observe(raw, moved, moved, 50);
            raw.Axes[0] = 0;
            axis.Observe(raw, neutral, neutral, 100);
            Check(axis.Finished && axis.Result(true) == "Confirmado", "O teste do analógico confirma o movimento e o retorno ao centro.");

            raw.Buttons[14] = true;
            var held = new ControllerTestStep(Control.Cross, raw, a, a, 0);
            held.Observe(raw, a, a, 10000);
            Check(held.Finished && held.Physical == null, "O teste ignora botões já pressionados ao abrir a etapa.");
            var rearmed = new ControllerTestStep(Control.Cross, raw, a, a, 0);
            raw.Buttons[14] = false;
            rearmed.Observe(raw, neutral, neutral, 100);
            raw.Buttons[14] = true;
            rearmed.Observe(raw, a, a, 200);
            raw.Buttons[14] = false;
            rearmed.Observe(raw, neutral, neutral, 300);
            Check(rearmed.Result(true) == "Confirmado", "Soltar e pressionar novamente confirma um botão inicialmente segurado.");
        }

        private static void VerifyNativeXboxPaths()
        {
            Check(WindowsDevice.IsXInputHidPath(@"\\?\HID#VID_1234&PID_5678&ig_00#3&ABC&0#gamepad"),
                "O joystick XInput de outro fabricante é reconhecido pela interface HID do Windows.");
            Check(!WindowsDevice.IsXInputHidPath(@"\\?\HID#VID_054C&PID_0268#3&ABC&IG_00#gamepad"),
                "Um texto semelhante no identificador da instância não exclui o controle de origem.");
            Check(HidHideSession.IsPhysicalHid(@"HID\VID_054C&PID_0268\7&ABC&0&0000"),
                "A proteção aceita a instância HID de um controle físico.");
            Check(!HidHideSession.IsPhysicalHid(@"HID\VID_045E&PID_028E&IG_00\3&ABC&0&0000")
                && !HidHideSession.IsPhysicalHid(@"USB\VID_054C&PID_0268\6&ABC&0&2"),
                "A proteção preserva as interfaces Xbox e o dispositivo USB pai.");
        }

        private static void VerifySteamFilter(string path)
        {
            const string ps3 = "054C:0268";
            const string original = "\"InstallConfigStore\"\r\n{\r\n\t\"controller_blacklist\"\t\"054C/0268,1234/abcd\"\r\n}\r\n";
            var direct = SteamControllerFilter.Change(original, ps3, false);
            File.WriteAllText(path, direct);
            var visible = new SteamControllerFilter(path).ReadHiddenIds();
            Check(visible.SetEquals(new[] { "1234/abcd" }), "Entrada direta remove só o filtro do PS3.");
            var emulated = SteamControllerFilter.Change(direct, ps3, true);
            File.WriteAllText(path, emulated);
            Check(new SteamControllerFilter(path).ReadHiddenIds().SetEquals(new[] { "54c/268", "1234/abcd" }),
                "Saída virtual filtra o PS3 e preserva outros dispositivos.");
            Check(SteamControllerFilter.Change(emulated, ps3, true) == emulated, "Aplicar duas vezes preserva a configuração.");
            const string empty = "\"InstallConfigStore\"\n{\n\t\"steamkey\"\t\"value\"\n}\n";
            var created = SteamControllerFilter.Change(empty, ps3, true);
            Check(created.Contains("\"controller_blacklist\"\t\t\"54c/268\"") && created.Contains("\"steamkey\"\t\"value\""),
                "Configuração inicial ganha uma regra sem alterar as demais chaves.");
        }

        private static void VerifyOutputPreference(string path)
        {
            var preference = new OutputPreference(path);
            bool activateOnOpen;
            Check(preference.Load(out activateOnOpen) == OutputMode.Xbox360 && !activateOnOpen,
                "Sem preferência gravada, o modo inicial é Xbox 360 e a conversão aguarda ativação.");
            preference.Save(OutputMode.DualShock4Ten);
            Check(new OutputPreference(path).Load() == OutputMode.DualShock4Ten, "O modo alternativo de dez controles permanece após reabrir.");
            preference.Save(OutputMode.SteamXbox360);
            Check(new OutputPreference(path).Load() == OutputMode.SteamXbox360, "É possível substituir a escolha anterior.");
            File.WriteAllText(path, "DualShock4");
            Check(preference.Load() == OutputMode.ParsecXbox360, "A opção antiga do Parsec é migrada para Xbox 360.");
            File.WriteAllText(path, "SteamRemotePlay");
            Check(preference.Load() == OutputMode.SteamXbox360, "A opção antiga da Steam é migrada para Xbox 360.");
            preference.Save(OutputMode.Direct);
            Check(new OutputPreference(path).Load() == OutputMode.Direct, "A entrada direta permanece como opção.");
            File.WriteAllText(path, "modo-inexistente");
            Check(preference.Load() == OutputMode.Xbox360, "Uma preferência inválida usa o modo padrão.");
            preference.Save(OutputMode.Xbox360, true);
            Check(new OutputPreference(path).Load(out activateOnOpen) == OutputMode.Xbox360 && activateOnOpen,
                "O programa lembra a opção de ativar ao abrir.");
            preference.Save(OutputMode.Xbox360, false);
            Check(new OutputPreference(path).Load(out activateOnOpen) == OutputMode.Xbox360 && !activateOnOpen,
                "Desmarcar a ativação ao abrir é persistente.");
            bool hideDuplicates;
            preference.Save(OutputMode.Xbox360, true, true);
            Check(new OutputPreference(path).Load(out activateOnOpen, out hideDuplicates) == OutputMode.Xbox360
                && activateOnOpen && hideDuplicates, "A inicialização recupera a emulação e a proteção contra duplicação.");
            preference.Save(OutputMode.Xbox360, true, false);
            Check(new OutputPreference(path).Load(out activateOnOpen, out hideDuplicates) == OutputMode.Xbox360
                && activateOnOpen && !hideDuplicates, "Desligar a proteção preserva a preferência de ativação.");
        }

        private static void VerifyBindingsAndStorage(string path)
        {
            var state = new RawState(2, 12, 1);
            var neutral = new short[] { 0, short.MinValue };
            state.Axes[1] = short.MinValue;
            Check(state.IsNeutral(neutral), "Repouso com gatilho em -32768.");
            state.Axes[0] = short.MinValue;
            var y = state.Capture(Control.LY, neutral);
            Check(y.Direction == -1 && y.Read(state) == 32767, "Analógico invertido usa Y positivo para cima.");
            state.Axes[0] = short.MaxValue;
            Check(y.Read(state) == -32767, "Analógico conserva a direção oposta.");
            state.Axes[0] = 0;
            state.Hats[0] = 1;
            var up = state.Capture(Control.Up, neutral);
            state.Hats[0] = 3;
            Check(up.Read(state) == 32767, "Direcional diagonal mantém o componente para cima.");
            state.Hats[0] = 0;
            state.Buttons[4] = true;
            var a = state.Capture(Control.Cross, neutral);
            state.Buttons[4] = false;
            state.Axes[1] = short.MaxValue;
            var trigger = state.Capture(Control.L2, neutral);
            var profile = new MappingProfile
            {
                Device = "teste USB",
                Bindings = new System.Collections.Generic.List<Binding> { y, up, a, trigger }
            };
            var store = new ProfileStore(path);
            store.Save(profile);
            state.Buttons[4] = true;
            state.Hats[0] = 1;
            state.Axes[0] = -500;
            var loaded = new ProfileStore(path).Find(profile.Device, state);
            var report = loaded.Read(state);
            Check(report.Buttons == 0x1001 && report.LT == 255 && report.RT == 0 && report.LY == 0,
                "XML, direcional, botão, gatilho e zona morta.");
            state.Axes[1] = short.MinValue;
            Check(loaded.Read(state).LT == 0, "Gatilho volta a zero.");
            Check(new ProfileStore(path).Find(profile.Device, new RawState(0, 0, 0)) == null,
                "Perfil incompatível com a topologia USB é ignorado.");
            store.Save(profile);
            Check(new ProfileStore(path).Find(profile.Device, state) != null, "Atualização atômica do arquivo.");
            File.WriteAllText(path, "<!DOCTYPE root SYSTEM 'file:///perfis'><root />");
            Check(new ProfileStore(path).LoadError != null, "XML inválido produz diagnóstico.");
        }

        private static void VerifyInput(SdlInput input, bool requireXInput)
        {
            using (var standard = new SimulatedJoystick(1, 0x1209, 0x0001, 6, 15, 0))
            using (var adapter = new SimulatedJoystick(0, 0x1209, 0x0002, 2, 12, 1))
            using (var xbox = new SimulatedJoystick(1, 0x045e, 0x028e, 6, 15, 0))
            using (var xboxOne = new SimulatedJoystick(1, 0x045e, 0x02ff, 6, 15, 0))
            using (var steam = new SimulatedJoystick(1, 0x28de, 0x11ff, 6, 15, 0))
            using (var output = new VirtualControllers())
            {
                input.Pump();
                input.Scan();
                var first = input.Devices.Single(device => device.Id == standard.Id);
                var second = input.Devices.Single(device => device.Id == adapter.Id);
                Check(first.Standard && !second.Mapped, "SDL distingue gamepad e adaptador sem perfil.");
                Check(!input.Devices.Any(device => device.Id == xbox.Id), "Xbox excluído das fontes de conversão.");
                Check(input.XboxOneDetected && !input.Devices.Any(device => device.Id == xboxOne.Id),
                    "Xbox One nativo detectado e preservado como entrada direta.");
                var forwarded = input.Devices.Single(device => device.Id == steam.Id);
                Check(forwarded.Mapped && forwarded.SteamVirtual && forwarded.AlreadyVirtual,
                    "A entrada virtual da Steam é identificada como entrada direta.");
                first.ReadReport();
                second.ReadRaw();
                Check(!first.HasInputActivity && !second.HasInputActivity,
                    "Enumerar e ler a posição inicial não confirma atividade do controle.");

                standard.Axis(1, -32768);
                standard.Axis(4, 32767);
                standard.Button(0);
                standard.Button(3);
                standard.Button(11);
                adapter.Axis(0, 29000);
                adapter.Button(4);
                adapter.Hat(2);
                input.Pump();
                var report = first.ReadReport();
                Check(report.Buttons == 0x9001 && report.LY == 32767 && report.LT == 255,
                    "Gamepad reconhecido envia botões, direcional, gatilho e analógico.");
                first.Tuning=new PadOptions { Enabled=true, InvertLY=true, Left=50, TriggerL=40 };
                var tuned=first.ReadReport();
                Check(tuned.Buttons==report.Buttons && tuned.LY==-16383 && tuned.LT==102 && second.Tuning==null,
                    "Ajustes individuais funcionam na entrada SDL sem alterar o segundo jogador.");
                var rawTuned=first.ReadCurrentReport(true);
                Check(rawTuned.LY==32767 && rawTuned.LT==255, "Calibração bruta independente do perfil.");
                first.Tuning.Enabled=false;
                Check(first.ReadReport().Equals(report), "Desativar o ajuste restaura o sinal original.");
                first.Tuning=null;
                first.Profile = new MappingProfile
                {
                    UseAutomatic = true,
                    Bindings = new List<Binding> { new Binding { Control = Control.Cross, Kind = InputKind.Button, Index = 2 } }
                };
                var edited = first.ReadReport();
                Check(edited.Buttons == 0x8001 && edited.LY == report.LY && edited.LT == report.LT,
                    "Remapear A substitui sua entrada automática e preserva os outros botões e eixos.");
                standard.Button(2);
                input.Pump();
                Check(first.ReadReport().IsActive(Control.Cross), "A responde ao novo botão.");
                standard.Button(2, false);
                first.Profile = null;
                input.Pump();
                second.ReadRaw();
                Check(second.Raw.Buttons[4] && second.Raw.Hats[0] == 2 && second.Raw.Axes[0] == 29000,
                    "Segundo controle tem entrada independente.");
                Check(first.HasInputActivity && second.HasInputActivity && !forwarded.HasInputActivity,
                    "Botões e eixos confirmam atividade somente na origem que os enviou.");
                first.Configuring = true;
                Check(first.ReadReport().Equals(new XboxReport()), "Configuração deixa a saída em repouso.");
                first.Configuring = false;

                output.Start();
                if (output.Active && requireXInput)
                    VerifyOutput(input, output, first, standard);
                else
                {
                    Check(output.Active || !String.IsNullOrWhiteSpace(output.Error), "Diagnóstico do ViGEmBus.");
                    if (requireXInput)
                        throw new InvalidOperationException(output.Error);
                    Console.WriteLine(output.Active ? "ViGEmBus aberto. Use -TesteXInput para testar uma saída."
                        : "Teste de saída XInput não executado. " + output.Error);
                }

                uint removed = adapter.Id;
                adapter.Dispose();
                input.Pump();
                input.Scan();
                Check(first.Connected && !input.Devices.Any(device => device.Id == removed), "Remoção a quente.");
                using (var reconnected = new SimulatedJoystick(0, 0x1209, 0x0002, 2, 12, 1))
                {
                    input.Pump();
                    input.Scan();
                    Check(input.Devices.Any(device => device.Id == reconnected.Id), "Reconexão a quente.");
                }
            }
        }

        private static void VerifyIndividualProfiles(string path)
        {
            var raw = new RawState(4, 19, 0);
            var legacy = new MappingProfile
            {
                Device = "modelo",
                Bindings = new List<Binding> { new Binding { Control = Control.Cross, Kind = InputKind.Button, Index = 1 } }
            };
            var store = new ProfileStore(path);
            store.Save(legacy);
            var individual = new MappingProfile
            {
                Device = "modelo", Instance = @"HID\VID_054C&PID_0268\A", UseAutomatic = true,
                Bindings = new List<Binding> { new Binding { Control = Control.Cross, Kind = InputKind.Button, Index = 2 } }
            };
            store.Save(individual);
            var loaded = new ProfileStore(path);
            Check(loaded.Find("modelo", raw, individual.Instance.ToLowerInvariant()).Bindings[0].Index == 2,
                "A personalização se mantém ao reabrir com a mesma instância física.");
            Check(loaded.Find("modelo", raw, @"HID\VID_054C&PID_0268\B").Bindings[0].Index == 1,
                "Outro controle idêntico conserva o perfil legado.");
            individual.Bindings.Clear();
            store.Save(individual);
            var restored = new ProfileStore(path).Find("modelo", raw, individual.Instance);
            Check(restored.UseAutomatic && restored.Bindings.Count == 0
                && new ProfileStore(path).Find("modelo", raw).Bindings[0].Index == 1,
                "Restaurar o automático em um controle não apaga o perfil dos demais.");

            raw.Buttons[16] = true;
            var held = (bool[])raw.Buttons.Clone();
            raw.Buttons[17] = true;
            var captured = raw.Capture(Control.Cross, new short[4], held);
            Check(captured != null && captured.Index == 17,
                "A captura visual ignora um botão que já estava pressionado ao iniciar.");
        }

        private static void VerifyCalibration(string path)
        {
            var samples = new CalibrationSamples(new[] { true, true, true, true });
            for (int i = 0; i < 40; i++)
                samples.Add(new XboxReport { LX = (short)(4700 + i % 3 * 40), LY = -1900, RX = 120, RY = -32767 });
            var previous = new StickCalibration
            {
                Axes = new AxisCalibration[] { null, null, null, new AxisCalibration { Center = -900, DeadZone = 4300 } }
            };
            int axes;
            string diagnostic;
            var calibration = samples.Complete(previous, out axes, out diagnostic);
            Check(axes == 3 && diagnostic.Contains("direito vertical") && diagnostic.Contains("travamento"),
                "O repouso fora do limite é medido e o eixo travado aparece no diagnóstico.");
            Check(calibration.GetAxis(3) == previous.GetAxis(3), "Um eixo travado mantém a calibração que já tinha.");
            var state = new XboxReport { LX = 4750, LY = -1900, RX = 120, Buttons = 0x1000, RT = 200 };
            state.NormalizeAxes(calibration);
            Check(state.LX == 0 && state.LY == 0 && state.RX == 0 && state.Buttons == 0x1000 && state.RT == 200,
                "A calibração centraliza os eixos sem alterar botões e gatilhos.");
            AxisCalibration horizontal = calibration.GetAxis(0);
            Check(StickCalibration.Apply(-32767, horizontal) == -32767 && StickCalibration.Apply(32767, horizontal) == 32767,
                "Os dois extremos mantêm o curso completo após corrigir o centro.");
            var profile = new MappingProfile
            {
                Device = "calibração", Instance = "controle 2", UseAutomatic = true,
                Bindings = new List<Binding>(), Calibration = calibration
            };
            new ProfileStore(path).Save(profile);
            var restored = new ProfileStore(path).Find(profile.Device, new RawState(4, 0, 0), profile.Instance);
            Check(restored.Calibration.GetAxis(0).Center == horizontal.Center && restored.UseAutomatic,
                "A calibração por controle é recuperada sem transformar o mapeamento automático em manual.");
        }

        private static void VerifyStickCentering()
        {
            var centering = new StickCentering();
            var initial = new XboxReport { RY = -32767, Buttons = 0x1000, LT = 255 };
            centering.Apply(ref initial, 0);
            Check(initial.RY == 0 && initial.IsActive(Control.Cross) && initial.IsActive(Control.L2),
                "Um eixo que começa no limite aguarda o centro sem bloquear os botões ou gatilhos.");

            var moving = new XboxReport { LX = 20000, RY = -32767 };
            centering.Apply(ref initial, 100);
            centering.Apply(ref moving, 110);
            Check(moving.IsActive(Control.LX) && !moving.IsActive(Control.RY), "Cada eixo aguarda o próprio centro.");

            var resting = new XboxReport();
            centering.Apply(ref resting, 120);
            moving.RY = -32767;
            centering.Apply(ref moving, 140);
            Check(moving.RY == 0 && centering.BlockedAxes == 8, "Uma passagem muito breve pelo centro não libera o eixo.");
            centering.Apply(ref resting, 150);
            centering.Apply(ref resting, 245);
            moving.RY = -32767;
            centering.Apply(ref moving, 250);
            Check(moving.IsActive(Control.RY), "O eixo volta a responder após permanecer no centro.");

            centering.ResetAxis(Control.RY);
            centering.Apply(ref moving, 260);
            Check(moving.IsActive(Control.LX) && !moving.IsActive(Control.RY), "Remapear um eixo reinicia só o próprio indicador.");
        }

        private static void VerifyReconnect(SdlInput input)
        {
            using (var origin = new SimulatedJoystick(1, 0x1209, 0x000b, 6, 15, 0))
            using (var output = new VirtualControllers())
            {
                input.Pump();
                input.Scan();
                var device = input.Devices.Single(source => source.Id == origin.Id);
                foreach (var source in input.Devices)
                    source.Allowed = source == device;
                // A entrada SDL simulada não fornece caminho. Simula o identificador persistente do Windows.
                var key = typeof(InputDevice).GetField("Key");
                var instance = typeof(InputDevice).GetField("ProfileInstance");
                var windowsId = typeof(InputDevice).GetField("DeviceInstanceId");
                instance.SetValue(device, "HID de teste com identidade");
                const string deviceId = @"HID\VID_1209&PID_000B\TESTE";
                windowsId.SetValue(device, deviceId);
                string stableKey = device.Key;
                var free = Enumerable.Range(0, XInput.PlayerLimit).Where(index => !HasXInput(index)).ToArray();
                origin.Button(0);
                var clock = Stopwatch.StartNew();
                output.Start();
                int player = WaitForXbox(input, output, clock, free, state => state.Buttons == 0x1000);
                Check(player >= 0, "O controle obtém uma vaga antes de desconectar.");
                long settleAt = clock.ElapsedMilliseconds + 1800;
                while (!output.HasOutput(device) && clock.ElapsedMilliseconds < settleAt)
                {
                    output.Refresh(input.Devices, clock.ElapsedMilliseconds, true);
                    Thread.Sleep(15);
                }
                string status = output.Status(device);
                Check(output.HasOutput(device) && status.Contains("Jogador " + (player + 1)) && device.ProfileInstance != null,
                    "A vaga do controle foi confirmada antes de simular a desconexão. " + status);
                origin.Dispose();
                input.Pump();
                input.Scan();
                int reserved = WaitForXbox(input, output, clock, new[] { player }, state => state.Buttons == 0);
                Check(reserved == player && output.Count == 1 && output.Reconnecting == 1,
                    String.Format("Uma desconexão breve conserva a vaga e solta os comandos. "
                        + "Conectado={0}, saídas={1}, em reconexão={2}, vaga neutra={3}.",
                        device.Connected, output.Count, output.Reconnecting, reserved));
                Check(output.ConvertedDeviceIds().Single() == deviceId,
                    "O HidHide pode manter a origem oculta enquanto ela reconecta.");

                using (var returned = new SimulatedJoystick(1, 0x1209, 0x000b, 6, 15, 0))
                {
                    returned.Button(1);
                    input.Pump();
                    input.Scan();
                    var reconnected = input.Devices.Single(source => source.Id == returned.Id);
                    key.SetValue(reconnected, stableKey);
                    instance.SetValue(reconnected, "HID de teste com identidade");
                    windowsId.SetValue(reconnected, deviceId);
                    Check(WaitForXbox(input, output, clock, new[] { player }, state => state.Buttons == 0x2000) == player
                        && output.Count == 1 && output.Reconnecting == 0,
                        "O controle reconectado volta à mesma vaga sem criar um segundo Xbox.");
                }
                input.Pump();
                input.Scan();
                long now = clock.ElapsedMilliseconds;
                output.Refresh(input.Devices, now, true);
                output.Refresh(input.Devices, now + 3600, true);
                Check(output.Count == 0, "A vaga é liberada se o controle não voltar a tempo.");
            }
        }

        private static void VerifyOutput(SdlInput input, VirtualControllers output, InputDevice device, SimulatedJoystick joystick)
        {
            device.Allowed = false;
            foreach (var other in input.Devices.Where(other => other != device && !other.SteamVirtual))
                other.Allowed = false;
            var clock = Stopwatch.StartNew();
            output.Refresh(input.Devices, 0, true);
            Check(output.Count == 0, "Uma entrada virtual da Steam e um controle desmarcado não criam saída.");
            var candidates = Enumerable.Range(0, XInput.PlayerLimit).Where(index => !HasXInput(index)).ToArray();
            Check(candidates.Length > 0, "Vaga XInput disponível.");
            device.Allowed = true;
            int player = WaitForXbox(input, output, clock, candidates,
                state => state.Buttons == 0x9001 && state.LT == 255 && state.LY == 0);
            Check(player >= 0, "Windows recebeu botões e gatilho e manteve em repouso o eixo que iniciou fora do centro.");
            joystick.Axis(1, 0);
            long centered = -1;
            int neutralPlayer = WaitForXbox(input, output, clock, new[] { player }, state =>
            {
                if (device.ReadReport().LY != 0)
                {
                    centered = -1;
                    return false;
                }
                if (centered < 0)
                    centered = clock.ElapsedMilliseconds;
                return state.LY == 0 && clock.ElapsedMilliseconds - centered >= 150;
            });
            Check(neutralPlayer == player, "Centralizar o analógico libera o eixo. Origem=" + device.ReadReport().LY);
            joystick.Axis(1, short.MinValue);
            int movedPlayer = WaitForXbox(input, output, clock, new[] { player }, state => state.LY == 32767);
            XboxReport submitted;
            int blockedAxes;
            output.TryReadSubmittedXbox(device, out submitted, out blockedAxes);
            XInput.State delivered;
            output.TryReadXbox(device, out delivered);
            Check(movedPlayer == player, String.Format("Windows recebeu o eixo real depois da centralização. Origem={0}, enviado={1}, recebido={2}, eixos bloqueados={3}.",
                device.ReadReport().LY, submitted.LY, delivered.LY, blockedAxes));
            output.Refresh(input.Devices, clock.ElapsedMilliseconds, true);
            Check(output.Status(device).Contains("Jogador " + (player + 1)), "Vaga informada corresponde ao XInput.");
            device.Allowed = false;
            output.Refresh(input.Devices, clock.ElapsedMilliseconds, true);
            Check(output.Count == 0 && output.Active, "Desativação individual conserva a sessão geral.");
            var wait = Stopwatch.StartNew();
            while (HasXInput(player) && wait.ElapsedMilliseconds < 2500)
                Thread.Sleep(40);
            Check(!HasXInput(player), "Windows liberou a vaga XInput.");
            output.Stop();
            Check(!output.Active && output.Count == 0, "Emulação desativada.");
        }

        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
        private static extern uint LegacyXInputGetState(uint player, out XInput.State state);

        // Só o teste usa a consulta estendida, pois a API pública omite o botão Guia.
        [DllImport("xinput1_4.dll", EntryPoint = "#100")]
        private static extern uint XInputGetStateWithGuide(uint player, out XInput.State state);

        private static int WaitForXbox(SdlInput input, VirtualControllers output, Stopwatch clock,
            int[] available, Func<XInput.State, bool> matches)
        {
            long deadline = clock.ElapsedMilliseconds + 2500;
            do
            {
                input.Pump();
                input.Scan();
                output.Refresh(input.Devices, clock.ElapsedMilliseconds, true);
                output.Send(clock.ElapsedMilliseconds);
                foreach (int player in available)
                {
                    XInput.State modern, legacy;
                    if (XInput.XInputGetState((uint)player, out modern) == 0 && matches(modern)
                        && LegacyXInputGetState((uint)player, out legacy) == 0 && matches(legacy))
                        return player;
                }
                Thread.Sleep(15);
            } while (clock.ElapsedMilliseconds < deadline);
            return -1;
        }

        private static void VerifyPlayStationToWindows(SdlInput input)
        {
            using (var ps3 = new SimulatedJoystick(0, 0x054c, 0x0268, 4, 19, 0, "PS3 Controller"))
            using (var ps2 = new SimulatedJoystick(0, 0x2563, 0x0555, 4, 12, 1, "USB Gamepad"))
            using (var output = new VirtualControllers())
            {
                input.Pump();
                input.Scan();
                var dualShock3 = input.Devices.Single(device => device.Id == ps3.Id);
                var dualShock2 = input.Devices.Single(device => device.Id == ps2.Id);
                foreach (var source in input.Devices)
                    source.Allowed = source == dualShock3;
                Check(dualShock3.Mapped && dualShock2.Mapped, "PS3 e adaptador PS2 conhecidos recebem perfis globais automáticos.");

                var free = Enumerable.Range(0, XInput.PlayerLimit).Where(index => !HasXInput(index)).ToArray();
                var existing = Enumerable.Range(0, XInput.PlayerLimit).Except(free).ToArray();
                Check(free.Length > 0, "Vaga disponível para testar os controles PlayStation.");
                ps3.Button(16);
                ps3.Axis(3, short.MaxValue);
                input.Pump();
                XboxReport firstReport = dualShock3.ReadReport();
                Check((firstReport.Buttons & XboxReport.GuideButton) != 0 && firstReport.RY == -32767,
                    "O PS e o analógico direito permanecem pressionados na fonte de teste.");
                var clock = Stopwatch.StartNew();
                output.Start();
                int player = WaitForXbox(input, output, clock, free,
                    state => state.Buttons == 0 && state.LT == 0 && state.RT == 0 && RightYIsCentered(state));
                XInput.State startupState;
                output.TryReadXbox(dualShock3, out startupState);
                Check(player >= 0, String.Format("PS3 inicia em repouso nas duas APIs do Windows. {0}; vagas {1}; "
                    + "botões {2:X4}; gatilhos {3}/{4}; RY {5}; RY da fonte {6}.",
                    output.Status(dualShock3), String.Join(",", free), startupState.Buttons, startupState.LT, startupState.RT,
                    startupState.RY, dualShock3.ReadReport().RY));
                XInput.State full;
                uint result = XInputGetStateWithGuide((uint)player, out full);
                Check(result == 0 && full.Buttons == 0 && RightYIsCentered(full),
                    String.Format("O Xbox virtual inicia sem Guia e sem direção fantasma. XInput={0}, botões={1:X4}, RY={2}.",
                        result, full.Buttons, full.RY));
                ps3.Button(16, false);

                ushort[] buttonValues = { 0x20, 0x40, 0x80, 0x10, 1, 8, 2, 4, 0, 0, 0x100, 0x200, 0x8000, 0x2000, 0x1000, 0x4000 };
                for (int button = 0; button < buttonValues.Length; button++)
                {
                    if (button == 8 || button == 9)
                        continue;
                    ushort expected = buttonValues[button];
                    ps3.Button(button);
                    Check(WaitForXbox(input, output, clock, new[] { player },
                        state => state.Buttons == expected && RightYIsCentered(state)) == player,
                        "Botão do PS3 no XInput: " + button);
                    ps3.Button(button, false);
                }
                ps3.Button(8);
                ps3.Button(9);
                ps3.Axis(3, 0);
                long centered = -1;
                Check(WaitForXbox(input, output, clock, new[] { player }, state =>
                {
                    if (dualShock3.ReadReport().RY != 0)
                    {
                        centered = -1;
                        return false;
                    }
                    if (centered < 0)
                        centered = clock.ElapsedMilliseconds;
                    return state.Buttons == 0 && state.LT == 255 && state.RT == 255 && RightYIsCentered(state)
                        && clock.ElapsedMilliseconds - centered >= 150;
                }) == player,
                    "Gatilhos funcionam enquanto o analógico direito do PS3 volta ao centro.");
                ps3.Axis(0, short.MaxValue);
                ps3.Axis(1, short.MinValue);
                ps3.Axis(2, short.MinValue);
                ps3.Axis(3, short.MaxValue);
                Check(WaitForXbox(input, output, clock, new[] { player }, state => state.Buttons == 0
                    && state.LT == 255 && state.RT == 255 && state.LX == 32767 && state.LY == 32767
                    && state.RX == -32767 && state.RY == -32767) == player,
                    "Dois gatilhos e quatro eixos do PS3 chegam simultaneamente ao Windows.");
                XInput.State delivered;
                Check(output.TryReadXbox(dualShock3, out delivered) && delivered.RT == 255 && delivered.LX == 32767,
                    "O teste ao vivo lê a saída Xbox atribuída àquele controle.");

                ps3.Button(16);
                ps3.Button(14);
                Check(WaitForXbox(input, output, clock, new[] { player }, state => state.Buttons == 0x1000) == player
                    && XInputGetStateWithGuide((uint)player, out full) == 0 && full.Buttons == 0x1000,
                    "A chega ao Windows sem Guia quando os dois são pressionados durante a emulação.");

                if (free.Length == 1)
                    dualShock3.Allowed = false;
                dualShock2.Allowed = true;
                ps2.Button(2);
                ps2.Button(7);
                ps2.Hat(6);
                int second = WaitForXbox(input, output, clock, free,
                    state => state.Buttons == 0x100A && state.LT == 0 && state.RT == 255 && state.RX == 0);
                Check(second >= 0, "PS2 entrega Cruz, direcional, R2 e analógico ao perfil Xbox global.");
                ps2.Button(2, false);
                ps2.Button(7, false);
                ps2.Hat(0);
                ushort[] ps2Buttons = { 0x8000, 0x2000, 0x1000, 0x4000, 0x0100, 0x0200, 0, 0, 0x0020, 0x0010, 0x0040, 0x0080 };
                for (int button = 0; button < ps2Buttons.Length; button++)
                {
                    if (button == 6 || button == 7)
                        continue;
                    ushort expected = ps2Buttons[button];
                    ps2.Button(button);
                    Check(WaitForXbox(input, output, clock, new[] { second }, state => state.Buttons == expected) == second,
                        "Botão do PS2 no XInput: " + button);
                    ps2.Button(button, false);
                }
                ps2.Button(6);
                ps2.Button(7);
                Check(WaitForXbox(input, output, clock, new[] { second }, state => state.LT == 255 && state.RT == 255) == second,
                    "Os dois gatilhos do PS2 chegam ao Xbox juntos, em seus respectivos campos.");
                ps2.Axis(2, short.MaxValue);
                Check(WaitForXbox(input, output, clock, new[] { second }, state => state.RX == 32767) == second,
                    "O analógico de PS2 responde depois de começar em repouso.");
                if (free.Length >= 2)
                    Check(second != player && output.Count == 2, "PS3 e PS2 têm vagas Xbox independentes.");
                Check(existing.All(HasXInput), "Converter PlayStation preserva as vagas Xbox já ocupadas.");
            }
        }

        private static void VerifyDualShock4ToXbox(SdlInput input)
        {
            using (var ps4 = new SimulatedJoystick(1, 0x054c, 0x05c4, 6, 15, 0, "DualShock 4"))
            using (var output = new VirtualControllers())
            {
                ps4.Axis(4, short.MinValue);
                ps4.Axis(5, short.MinValue);
                input.Pump();
                input.Scan();
                var source = input.Devices.Single(device => device.Id == ps4.Id);
                foreach (var device in input.Devices)
                    device.Allowed = device == source;
                Check(source.NativePlayStation && source.HasAutomaticMapping, "O DualShock 4 usa os comandos padronizados do SDL.");
                var free = Enumerable.Range(0, XInput.PlayerLimit).Where(slot => !HasXInput(slot)).ToArray();
                var clock = Stopwatch.StartNew();
                output.Start();
                int player = WaitForXbox(input, output, clock, free, state => state.Buttons == 0 && state.LT == 0 && state.RT == 0);
                Check(player >= 0, "DualShock 4 começa em repouso como Xbox.");
                ushort[] buttons = { 0x1000, 0x2000, 0x4000, 0x8000, 0x20, 0, 0x10, 0x40, 0x80, 0x100, 0x200, 1, 2, 4, 8 };
                for (int index = 0; index < buttons.Length; index++)
                {
                    if (index == 5) continue;
                    ushort expected = buttons[index];
                    ps4.Button(index);
                    Check(WaitForXbox(input, output, clock, new[] { player },
                        state => state.Buttons == expected && state.LT == 0 && state.RT == 0) == player,
                        "Botão de DualShock 4 no XInput: " + index);
                    ps4.Button(index, false);
                }
                ps4.Axis(4, short.MaxValue);
                ps4.Axis(5, short.MaxValue);
                ps4.Axis(3, short.MinValue);
                Check(WaitForXbox(input, output, clock, new[] { player },
                    state => state.Buttons == 0 && state.LT == 255 && state.RT == 255 && state.RY == 32767) == player,
                    "DualShock 4 mantém os gatilhos separados do analógico.");
            }
        }

        private static bool RightYIsCentered(XInput.State state)
        {
            // A calibração do Windows pode retornar um pequeno desvio até para um relatório neutro.
            return Math.Abs((int)state.RY) < 2048;
        }

        private static void VerifyTenDualShock4(SdlInput input)
        {
            input.Pump();
            input.Scan();
            var before = new HashSet<uint>(input.Devices.Select(device => device.Id));
            foreach (var device in input.Devices)
                device.Allowed = false;

            const int limit = VirtualControllers.DualShock4Limit;
            var sources = new List<SimulatedJoystick>();
            using (var remote = new SimulatedJoystick(1, 0x054c, 0x05c4, 6, 15, 0))
            using (var output = new VirtualControllers())
            {
                try
                {
                    before.Add(remote.Id);
                    for (int code = 1; code <= limit + 1; code++)
                    {
                        var source = new SimulatedJoystick(1, 0x1209, (ushort)(0x100 + code), 6, 15, 0);
                        sources.Add(source);
                        source.Axis(4, short.MinValue);
                        source.Axis(5, short.MinValue);
                    }
                    input.Pump();
                    input.Scan();
                    for (int code = 1; code <= sources.Count; code++)
                    {
                        var source = sources[code - 1];
                        for (int bit = 0; bit < 4; bit++)
                            if ((code & (1 << bit)) != 0)
                                source.Button(bit);
                        source.Button(11);
                        source.Button(14);
                        source.Axis(1, -32768);
                        source.Axis(4, 32767);
                    }
                    input.Pump();
                    var sourceIds = new HashSet<uint>(sources.Select(source => source.Id));
                    Check(input.Devices.Count(device => sourceIds.Contains(device.Id) && device.ReadReport().LT == 255)
                        == sources.Count, "Os gatilhos de todas as fontes SDL foram pressionados.");

                    int existingXbox = XInput.CountConnected();
                    output.Start(true);
                    Check(output.Active, "ViGEmBus abre para o modo DualShock 4. " + output.Error);
                    var watch = Stopwatch.StartNew();
                    Check(WaitForDualShocks(input, output, watch, before, 1, limit),
                        "O Windows recebeu dez saídas DualShock 4 distintas. " + output.Error);
                    Check(output.Count == limit, "O limite de dez saídas é respeitado com onze fontes disponíveis.");
                    Check(XInput.CountConnected() == existingXbox, "As dez saídas respeitam as vagas Xbox existentes.");
                    Check(input.Devices.Single(device => device.Id == remote.Id).NativePlayStation,
                        "Entrada DualShock 4 simulando um convidado chega separada.");
                    int dualShocks = input.Devices.Count(device => device.NativePlayStation && !before.Contains(device.Id));
                    Check(dualShocks == limit, "Convidado e saídas DualShock existentes não geram novas conversões.");
                    Check(input.Devices.Count(device => device.Bus == VirtualBus.ViGEm && !before.Contains(device.Id)) == limit,
                        "As dez saídas são identificadas como virtuais pelo barramento pai do Windows.");

                    // Remove a fonte 1 para conferir que a fonte 11, em espera, recebe a vaga.
                    sources[0].Dispose();
                    Check(WaitForDualShocks(input, output, watch, before, 2, limit),
                        "A vaga liberada atende o próximo controle sem mudar os demais.");
                    VerifyLiveModeChange(input, output, watch, before, sources[1].Id);
                    output.Stop();
                    long deadline = watch.ElapsedMilliseconds + 3500;
                    do
                    {
                        input.Pump();
                        input.Scan();
                        if (!input.Devices.Any(device => device.NativePlayStation && !before.Contains(device.Id)))
                            break;
                        Thread.Sleep(40);
                    } while (watch.ElapsedMilliseconds < deadline);
                    Check(output.Count == 0 && !input.Devices.Any(device => device.NativePlayStation && !before.Contains(device.Id)),
                        "O Windows libera as dez saídas ao desligar a emulação.");
                    Check(input.Devices.Any(device => device.Id == remote.Id && device.Connected),
                        "Desligar o programa conserva a entrada do convidado.");
                    Console.WriteLine("DualShock 4: dez saídas independentes enumeradas e lidas no Windows.");
                }
                finally
                {
                    output.Stop();
                    foreach (var source in sources)
                        source.Dispose();
                }
            }
        }

        private static void VerifyLiveModeChange(SdlInput input, VirtualControllers output, Stopwatch watch,
            HashSet<uint> before, uint kept)
        {
            foreach (var device in input.Devices.Where(device => !device.AlreadyVirtual))
                device.Allowed = device.Id == kept;

            var free = Enumerable.Range(0, XInput.PlayerLimit).Where(index => !HasXInput(index)).ToArray();
            output.ChangeMode(false, watch.ElapsedMilliseconds);
            Check(output.Active && !output.UseDualShock4 && output.Count == 0,
                "A troca ao vivo libera primeiro as saídas DualShock 4.");
            if (free.Length > 0)
            {
                long deadline = watch.ElapsedMilliseconds + 5000;
                bool xboxReceived;
                do
                {
                    input.Pump();
                    input.Scan();
                    output.Refresh(input.Devices, watch.ElapsedMilliseconds, true);
                    output.Send(watch.ElapsedMilliseconds);
                    xboxReceived = free.Any(index =>
                    {
                        XInput.State state;
                        return XInput.XInputGetState((uint)index, out state) == 0 && state.Buttons == 0x2009;
                    });
                    if (!xboxReceived)
                        Thread.Sleep(40);
                } while (!xboxReceived && watch.ElapsedMilliseconds < deadline && output.Active);
                Check(xboxReceived && output.Count == 1, "A origem é preservada ao trocar para Xbox 360.");
            }

            output.ChangeMode(true, watch.ElapsedMilliseconds);
            Check(output.Active && output.UseDualShock4 && output.Count == 0,
                "A troca para DualShock 4 funciona com a sessão ativa.");
            Check(WaitForDualShocks(input, output, watch, before, 2, 1) && output.Count == 1,
                "A volta para DualShock 4 cria uma saída única para o controle selecionado.");
        }

        private static bool WaitForDualShocks(SdlInput input, VirtualControllers output, Stopwatch watch,
            HashSet<uint> before, int firstCode, int count)
        {
            // Windows enumerates one HID at a time. Keep the 10 s stall limit, but do
            // not spend the last device's entire budget on its nine predecessors.
            long started = watch.ElapsedMilliseconds;
            long deadline = started + 10000;
            int highWater = 0;
            do
            {
                input.Pump();
                input.Scan();
                output.Refresh(input.Devices, watch.ElapsedMilliseconds, true);
                output.Send(watch.ElapsedMilliseconds);
                var codes = input.Devices.Where(device => device.NativePlayStation && !before.Contains(device.Id))
                    .Select(device => device.ReadReport())
                    .Where(report => report.LY > 30000 && report.LT > 248 && (report.Buttons & 0x0009) == 0x0009)
                    .Select(report => (report.Buttons >> 12) & 15).OrderBy(code => code).ToArray();
                if (output.Count == count && codes.SequenceEqual(Enumerable.Range(firstCode, count)))
                {
                    Console.WriteLine("DualShock 4: {0} relatórios distintos em {1} ms.", count, watch.ElapsedMilliseconds - started);
                    return true;
                }
                int progress = codes.Distinct().Count();
                if (progress > highWater)
                {
                    highWater = progress;
                    deadline = Math.Min(started + 40000, watch.ElapsedMilliseconds + 10000);
                }
                Thread.Sleep(40);
            } while (watch.ElapsedMilliseconds < deadline && output.Active);
            Console.Error.WriteLine("Saídas criadas: {0}; PlayStation detectados: {1}; códigos esperados: {2} a {3}.",
                output.Count, input.PlayStationCount, firstCode, firstCode + count - 1);
            foreach (var device in input.Devices.Where(device => !device.NativePlayStation))
                Console.Error.WriteLine("Entrada {0} {1} ({2}): {3}", device.Id, device.Name, device.HardwareId, output.Status(device));
            foreach (var device in input.Devices.Where(device => device.NativePlayStation && !before.Contains(device.Id)))
            {
                var report = device.ReadReport();
                Console.Error.WriteLine("{0} ({1}) Botões={2:X4} L2={3} Y={4}",
                    device.Name, device.HardwareId, report.Buttons, report.LT, report.LY);
            }
            return false;
        }

        private static bool HasXInput(int player)
        {
            XInput.State state;
            return XInput.XInputGetState((uint)player, out state) == 0;
        }

        private static void Check(bool condition, string description)
        {
            if (!condition)
                throw new InvalidOperationException(description);
            assertions++;
        }

        private sealed class SimulatedJoystick : IDisposable
        {
            [StructLayout(LayoutKind.Sequential)]
            private struct Description
            {
                public uint Size;
                public ushort Type, Padding, Vendor, Product, Axes, Buttons, Balls, Hats, Touchpads, Sensors;
                public ushort Padding2, Padding3;
                public uint ButtonMask, AxisMask;
                public IntPtr Name, TouchpadData, SensorData, User, Update, Player, Rumble, RumbleTriggers,
                    Led, SendEffect, SetSensors, Cleanup;
            }

            [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
            private static extern uint SDL_AttachVirtualJoystick(ref Description description);
            [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            private static extern bool SDL_DetachVirtualJoystick(uint id);
            [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            private static extern bool SDL_SetJoystickVirtualAxis(IntPtr joystick, int axis, short value);
            [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            private static extern bool SDL_SetJoystickVirtualButton(IntPtr joystick, int button, [MarshalAs(UnmanagedType.I1)] bool value);
            [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)]
            [return: MarshalAs(UnmanagedType.I1)]
            private static extern bool SDL_SetJoystickVirtualHat(IntPtr joystick, int hat, byte value);

            private readonly IntPtr joystick;
            public uint Id { get; private set; }

            public SimulatedJoystick(ushort type, ushort vendor, ushort product, ushort axes, ushort buttons, ushort hats)
                : this(type, vendor, product, axes, buttons, hats, null) { }

            public SimulatedJoystick(ushort type, ushort vendor, ushort product, ushort axes, ushort buttons, ushort hats, string name)
            {
                var description = new Description
                {
                    Size = (uint)Marshal.SizeOf(typeof(Description)), Type = type, Vendor = vendor, Product = product,
                    Axes = axes, Buttons = buttons, Hats = hats,
                    ButtonMask = type == 1 ? 0x7fffU : 0, AxisMask = type == 1 ? 63U : 0
                };
                description.Name = name == null ? IntPtr.Zero : Marshal.StringToHGlobalAnsi(name);
                try { Id = SDL_AttachVirtualJoystick(ref description); }
                finally { Marshal.FreeHGlobal(description.Name); }
                Check(Id != 0, "Criação da entrada SDL. " + Sdl.Text(Sdl.SDL_GetError()));
                joystick = Sdl.SDL_OpenJoystick(Id);
                Check(joystick != IntPtr.Zero, "Abertura da entrada SDL.");
            }

            public void Axis(int axis, short value) { Check(SDL_SetJoystickVirtualAxis(joystick, axis, value), "Eixo SDL."); }
            public void Button(int index, bool pressed = true)
            {
                Check(SDL_SetJoystickVirtualButton(joystick, index, pressed), "Botão SDL.");
            }
            public void Hat(byte value) { Check(SDL_SetJoystickVirtualHat(joystick, 0, value), "Direcional SDL."); }

            public void Dispose()
            {
                if (Id == 0)
                    return;
                Sdl.SDL_CloseJoystick(joystick);
                SDL_DetachVirtualJoystick(Id);
                Id = 0;
            }
        }
    }
}
