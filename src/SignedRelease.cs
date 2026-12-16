using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed class SignedRelease
    {
        internal Version Version;
        internal string Notes, Hash;
        internal Uri Package;
        internal static Version Current { get { return typeof(Program).Assembly.GetName().Version; } }
        internal bool Newer { get { return Version>Current; } }
        internal static string Digest(byte[] content)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(content)).Replace("-","");
        }
        internal static RSAParameters PublicKey(string modulus)
        {
            var bytes=Convert.FromBase64String(modulus);
            if(bytes.Length<256||bytes.Length>512) throw new InvalidDataException("Chave pública RSA inválida.");
            return new RSAParameters{Modulus=bytes,Exponent=new byte[]{1,0,1}};
        }
        internal static SignedRelease Parse(byte[] bytes,string key)
        {
            var fields=new UTF8Encoding(false,true).GetString(bytes).Replace("\r\n","\n").TrimEnd('\n').Split('\n');
            if(fields.Length!=6||fields[0]!="X3PLAYERBOX/1")throw new InvalidDataException("Manifesto inválido.");
            using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey}))
            {
                rsa.PersistKeyInCsp=false;
                rsa.ImportParameters(PublicKey(key));
                if(!rsa.VerifyData(Encoding.UTF8.GetBytes(String.Join("\n",fields.Take(5))),"SHA256",Convert.FromBase64String(fields[5])))
                    throw new InvalidDataException("Assinatura inválida. Atualização bloqueada.");
            }
            Version v; Uri package;
            if(!Version.TryParse(fields[1],out v)||v.Revision<0||!Uri.TryCreate(fields[2],UriKind.Absolute,out package)
                ||!LocalChoice.Secure(package)||!Regex.IsMatch(fields[3],"^[A-F0-9]{64}$")) throw new InvalidDataException("Revise a versão e a origem do pacote.");
            return new SignedRelease{Version=v,Hash=fields[3],Package=package,Notes=Encoding.UTF8.GetString(Convert.FromBase64String(fields[4]))};
        }
        // O GitHub pode resolver latest para uma tag e depois entregar o ativo por uma URL temporária.
        private static readonly Regex AssetPath = new Regex(
            @"^/nexosvrr-boop/X3PLAYERBOX/releases/(?<ref>latest/download|download/[A-Za-z0-9._-]+)/(?<file>[A-Za-z0-9_-][A-Za-z0-9._-]*\.(?:txt|zip))$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static Uri Redirect(Uri from,string location,int hops)
        {
            Uri to;
            if(hops<0 || hops>=2 || !LocalChoice.Secure(from) || from.Host!="github.com" ||
               !AssetPath.IsMatch(from.AbsolutePath) || String.IsNullOrWhiteSpace(location) ||
               !Uri.TryCreate(from,location,out to) || !LocalChoice.Secure(to))
                throw new InvalidDataException("Redirecionamento recusado. Confira o canal de atualização.");
            if(to.Host=="release-assets.githubusercontent.com" || to.Host=="objects.githubusercontent.com" ||
               to.Host=="github-releases.githubusercontent.com") return to;
            var origin=AssetPath.Match(from.AbsolutePath);
            var target=AssetPath.Match(to.AbsolutePath);
            if(hops==0 && to.Host=="github.com" && target.Success &&
                origin.Groups["ref"].Value=="latest/download" && target.Groups["ref"].Value.StartsWith("download/",StringComparison.Ordinal) &&
                origin.Groups["file"].Value==target.Groups["file"].Value) return to;
            throw new InvalidDataException("O destino da atualização não pertence à distribuição esperada.");
        }

        internal static SignedRelease Check(string url,string key,CancellationToken token)
        {
            return Parse(LocalChoice.Download(new Uri(url),65536,token,release:true),key);
        }
        internal static bool Permitted(string name)
        {
            return new[]{"X3PLAYERBOX.exe","Nefarius.ViGEm.Client.dll","QRCoder.dll","SDL3.dll","LEIA-ME.txt","LICENSE.txt","VIIPER/viiper.exe"}.Contains(name)
                ||Regex.IsMatch(name,@"\A(?:licencas|VIIPER)/[A-Za-z0-9_+ -][A-Za-z0-9_.+ -]{0,120}\.(?:md|txt|json|zip)\z",RegexOptions.IgnoreCase);
        }
        internal static void Expand(byte[] bytes,string target)
        {
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using(var zip=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read))
            {
                long size=0;
                foreach(var item in zip.Entries)
                {
                    string path=item.FullName.Replace('\\','/');
                    if(!Permitted(path)||!names.Add(path)||item.Length>100000000||names.Count>300||(size+=item.Length)>260000000)
                        throw new InvalidDataException("Conteúdo inesperado no pacote.");
                    var file=Path.Combine(target,path);
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    using(var input=item.Open())
                    using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {
                        byte[] buffer=new byte[65536];int count;
                        while((count=input.Read(buffer,0,buffer.Length))>0)
                        {
                            if(output.Length+count>item.Length)throw new InvalidDataException("Arquivo expandido acima do limite.");
                            output.Write(buffer,0,count);
                        }
                        if(output.Length!=item.Length)throw new InvalidDataException("Arquivo incompleto.");
                    }
                }
            }
            foreach(var name in new[]{"X3PLAYERBOX.exe","Nefarius.ViGEm.Client.dll","QRCoder.dll","SDL3.dll","VIIPER/viiper.exe"})
                if(!names.Contains(name))throw new InvalidDataException("Pacote incompleto. Falta "+name);
        }
        internal string Stage(string folder,byte[] bytes)
        {
            if(!Newer||Digest(bytes)!=Hash)throw new InvalidDataException("Versão ou SHA-256 inválido. A cópia atual permanece intacta.");
            var current=new DirectoryInfo(folder);
            string root=(current.Parent??current).FullName;
            string path=Path.Combine(root,"X3PLAYERBOX-"+Version.ToString(3));
            if(Directory.Exists(path))throw new IOException("O destino já existe. Confira "+path);
            string temp=Path.Combine(root,".x3-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                Expand(bytes,temp);
                var exe=AssemblyName.GetAssemblyName(Path.Combine(temp,"X3PLAYERBOX.exe"));
                if(exe.Version!=Version||exe.Name!="X3PLAYERBOX") throw new InvalidDataException("A versão do executável difere do manifesto.");
                var backup=new BackupStore(folder).Create("Antes da "+Version.ToString(3)+" · "+DateTime.Now.ToString("dd-MM-yyyy HH-mm"));
                var next=new BackupStore(temp);
                next.Restore(next.Import(backup.File));
                File.WriteAllText(Path.Combine(temp,"versao-anterior.txt"),current.FullName);
                Directory.Move(temp,path);
                return path;
            }
            finally
            {
                if(Directory.Exists(temp))try{Directory.Delete(temp,true);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
    }

    internal sealed class UpdateWindow : StudioWindow
    {
        private const string Source="canal.dat";
        private readonly TextBox address,key,notes;
        private readonly CheckBox automatic;
        private readonly Button check,get,save;
        private readonly Func<string> block;
        private readonly string folder;
        private SignedRelease available;
        private readonly CancellationTokenSource stop=new CancellationTokenSource();
        private bool working;
        internal static async void StartCheck(MainWindow parent)
        {
            var conf=LocalChoice.Read(Source);
            if(conf.Length!=3||conf[2]!="1")return;
            try
            {
                var info=await Task.Run(()=>SignedRelease.Check(conf[0],conf[1],CancellationToken.None));
                if(info.Newer&&!parent.IsDisposed)parent.NotifyRelease(info.Version);
            }
            catch(Exception) { /* Falhas de rede ao iniciar ficam para a consulta manual. */ }
        }
        internal UpdateWindow(string folder,Func<string> blocked) : base("Atualizações do X3PLAYERBOX",687,550)
        {
            this.folder=folder;block=blocked;
            var config=LocalChoice.Read(Source);
            LabelAt("Versão "+SignedRelease.Current.ToString(3)+"   ·   Use o canal e a chave pública recebidos do autor por um meio confiável. O programa só baixa o ZIP depois da sua confirmação.",24,58,632,52);
            LabelAt("Manifesto HTTPS",24,123,148);address=Field(config.Length==3?config[0]:"",174,124,487,1400);
            LabelAt("Chave pública",24,164,144);key=Field(config.Length==3?config[1]:"",174,165,487,820);
            automatic=Option("Verificar ao iniciar",config.Length==3&&config[2]=="1",24,211,186);
            save=ActionAt("Salvar canal",350,206,140,SaveChannel);
            check=ActionAt("Verificar agora",500,206,162,Check);
            notes=Field("",24,259,638);notes.Multiline=true;notes.Height=170;notes.ReadOnly=true;notes.ScrollBars=ScrollBars.Vertical;
            notes.Text="Sem um canal configurado, nenhuma consulta é feita. O canal aceita links públicos de lançamentos do X3PLAYERBOX no GitHub. Para desvincular um canal, limpe os dois campos e salve.\r\n\r\nA atualização cria um backup e prepara outra pasta. A versão anterior continua disponível.";
            Action invalidate=delegate {available=null;get.Enabled=false;};
            address.TextChanged+=delegate{invalidate();};key.TextChanged+=delegate{invalidate();};
            var previous=ActionAt("Versão anterior",24,469,165,Previous);
            previous.Enabled=File.Exists(Path.Combine(folder,"versao-anterior.txt"));
            ActionAt("Fechar",198,469,110,Close);
            get=ActionAt("Baixar e preparar atualização",335,469,327,Install,true);get.Enabled=false;
            FormClosing+=delegate(object s,FormClosingEventArgs args){if(working)args.Cancel=true;};
            FormClosed+=delegate{stop.Cancel();};
            Disposed+=delegate{stop.Dispose();};
        }
        private void SaveChannel()
        {
            if(address.Text.Trim()==""&&key.Text.Trim()==""){LocalChoice.Save(Source);automatic.Checked=false;notes.Text="Canal removido.";return;}
            if(!LocalChoice.Secure(new Uri(address.Text.Trim())))throw new InvalidDataException("Use o endereço HTTPS do manifesto assinado.");
            SignedRelease.PublicKey(key.Text.Trim());
            LocalChoice.Save(Source,address.Text.Trim(),key.Text.Trim(),automatic.Checked?"1":"0");
            notes.Text="Canal salvo nesta conta do Windows.";
        }
        private void Busy(bool value)
        {
            check.Enabled=address.Enabled=key.Enabled=automatic.Enabled=save.Enabled=!value;
            get.Enabled=!value&&available!=null&&available.Newer;
        }
        private async void Check()
        {
            available=null; Busy(true);
            try
            {
                string url=address.Text.Trim(),pub=key.Text.Trim();var token=stop.Token;
                if(url==""||pub==""){notes.Text="Preencha o canal HTTPS e a chave fornecida pelo autor.";return;}
                notes.Text="Conferindo o manifesto assinado…";
                var release=await Task.Run(()=>SignedRelease.Check(url,pub,token));
                if(IsDisposed)return;
                available=release;
                notes.Text=(release.Newer?"Disponível "+release.Version.ToString(3):"Nenhuma versão mais recente.")+"\r\n\r\n"+release.Notes;
            }
            catch(Exception ex){if(!IsDisposed)notes.Text=ex.GetBaseException().Message;}
            finally{if(!IsDisposed)Busy(false);}
        }
        private async void Install()
        {
            if(available==null||!available.Newer)return;
            var reason=block(); if(reason!=null){Warn(reason);return;}
            if(MessageBox.Show(this,"Baixar "+available.Version.ToString(3)+" de "+available.Package.Host+" e preparar a nova pasta com backup?","Confirmar atualização",
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            working=true;Busy(true);
            try
            {
                notes.Text="Baixando o pacote assinado…";
                var token=stop.Token;
                byte[] bytes=await Task.Run(()=>LocalChoice.Download(available.Package,100000000,token,release:true));
                reason=block();if(reason!=null){notes.Text=reason;return;}
                notes.Text="Conferindo SHA-256, versão e backup…";
                string path=await Task.Run(()=>available.Stage(folder,bytes));
                available=null;
                notes.Text="Pronto. Feche o programa atual e execute X3PLAYERBOX.exe na nova pasta.\r\n"+path;
                OpenFolder(path);
            }
            catch(Exception ex){notes.Text=ex.GetBaseException().Message;}
            finally{working=false;Busy(false);}
        }
        private void Previous()
        {
            string path=File.ReadAllText(Path.Combine(folder,"versao-anterior.txt"));
            var parent=new DirectoryInfo(folder).Parent;
            if(parent==null||!Path.IsPathRooted(path)||path.StartsWith(@"\\")||path.IndexOf('"')>=0||
                !String.Equals(Path.GetDirectoryName(Path.GetFullPath(path)),parent.FullName,StringComparison.OrdinalIgnoreCase)||
                !File.Exists(Path.Combine(path,"X3PLAYERBOX.exe")))throw new IOException("Pasta anterior indisponível.");
            notes.Text="Feche esta versão e abra o X3PLAYERBOX.exe da pasta anterior. O histórico permanece separado em cada versão.";
            OpenFolder(path);
        }
        private static void OpenFolder(string path)
        {
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+path+"\""){UseShellExecute=false});
        }
    }
}
