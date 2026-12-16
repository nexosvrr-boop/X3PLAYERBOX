using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal static class LocalChoice
    {
        internal static string PathOf(string name)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"X3PLAYERBOX",name);
        }
        internal static string[] Read(string name)
        {
            try
            {
                byte[] data=File.ReadAllBytes(PathOf(name));
                return Encoding.UTF8.GetString(ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser)).Split('\n');
            }
            catch(IOException){} catch(CryptographicException){} catch(UnauthorizedAccessException){}
            return new string[0];
        }
        internal static void Save(string name,params string[] fields)
        {
            string file=PathOf(name);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            if(fields.Length==0){File.Delete(file);return;}
            byte[] data=ProtectedData.Protect(Encoding.UTF8.GetBytes(String.Join("\n",fields)),null,DataProtectionScope.CurrentUser);
            BackupStore.WriteFile(file,temp=>File.WriteAllBytes(temp,data));
        }
        internal static bool Secure(Uri uri)
        {
            return uri!=null && uri.IsAbsoluteUri && uri.Scheme==Uri.UriSchemeHttps && uri.IsDefaultPort &&
                uri.UserInfo.Length==0 && uri.Fragment.Length==0 && !uri.IsLoopback;
        }
        internal static byte[] Download(Uri uri,int limit,CancellationToken cancel,string token=null,bool release=false)
        {
            if(release && token!=null) throw new InvalidDataException("Atualizações não utilizam credenciais.");
            return Fetch(uri,limit,cancel,token,release,0);
        }

        private static byte[] Fetch(Uri uri,int limit,CancellationToken cancel,string token,bool release,int hops)
        {
            cancel.ThrowIfCancellationRequested();
            if(!Secure(uri) || token!=null && !GridArt.Api(uri)) throw new InvalidDataException("Endereço não autorizado.");
            var req=(HttpWebRequest)WebRequest.Create(uri);
            req.AllowAutoRedirect=false;req.Timeout=13000;req.ReadWriteTimeout=18000;
            req.UserAgent="X3PLAYERBOX/"+SignedRelease.Current.ToString(3);
            if(token!=null) req.Headers[HttpRequestHeader.Authorization]="Bearer "+token;
            using(cancel.Register(req.Abort))
            using(var response=(HttpWebResponse)req.GetResponse())
            {
                int status=(int)response.StatusCode;
                if(release && (status==301 || status==302 || status==303 || status==307 || status==308))
                {
                    var next=SignedRelease.Redirect(uri,response.Headers["Location"],hops);
                    response.Close();
                    return Fetch(next,limit,cancel,null,true,hops+1);
                }
                if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>limit) throw new InvalidDataException("Resposta recusada pelo limite de tamanho ou redirecionamento.");
                using(var input=response.GetResponseStream())
                using(var mem=new MemoryStream())
                {
                    byte[] buf=new byte[32768];
                    int n;
                    while((n=input.Read(buf,0,buf.Length))!=0)
                    {
                        cancel.ThrowIfCancellationRequested();
                        if(mem.Length+n>limit)throw new InvalidDataException("Arquivo acima do limite.");
                        mem.Write(buf,0,n);
                    }
                    return mem.ToArray();
                }
            }
        }
    }

    internal sealed class GridSettings
    {
        internal bool Automatic, ApplyExact;
        internal string Token="";
        internal static GridSettings Read()
        {
            var fields=LocalChoice.Read("arte.dat");
            return fields.Length>=2?new GridSettings {Token=fields[0],Automatic=fields[1]=="1",ApplyExact=fields.Length==3&&fields[2]=="1"}:new GridSettings();
        }
    }

    internal sealed class GridPreferences : StudioWindow
    {
        internal GridPreferences() : base("Artes do SteamGridDB",610,401)
        {
            var prefs=GridSettings.Read();
            LabelAt("Informe sua chave de API. Ela fica protegida na conta do Windows deste PC e fora do backup. A busca envia o nome pesquisado ao SteamGridDB.",24,60,560,64);
            var key=Field(prefs.Token,24,139,368,128);
            key.UseSystemPasswordChar=true;
            ActionAt("Obter chave",410,133,173,()=>Process.Start("https://www.steamgriddb.com/profile/preferences/api"));
            var automatic=Option("Pesquisar e baixar prévias ao adicionar jogos",prefs.Automatic,24,188,550);
            var apply=Option("Aplicar a primeira capa se houver um único título idêntico",prefs.ApplyExact,44,220,536);
            apply.Enabled=automatic.Checked;
            automatic.CheckedChanged+=delegate{apply.Enabled=automatic.Checked;};
            LabelAt("Capas existentes ficam preservadas. Em Jogos, use Artes para trocar ou restaurar a imagem.",24,256,560,48,9.5f);
            ActionAt("Apagar chave",24,332,140,delegate {LocalChoice.Save("arte.dat"); Close();});
            ActionAt("Cancelar",333,332,116,Close);
            ActionAt("Salvar",462,332,121,delegate {
                string value=key.Text.Trim();
                if(value.Length<8||value.Any(ch=>!Char.IsLetterOrDigit(ch)&&ch!='-'&&ch!='_')){Warn("Confira a chave da API.");return;}
                LocalChoice.Save("arte.dat",value,automatic.Checked?"1":"0",automatic.Checked&&apply.Checked?"1":"0");DialogResult=DialogResult.OK;
            },true);
        }
    }

    internal static class GridArt
    {
        internal const string Root="https://www.steamgriddb.com/api/v2/";
        internal static bool Api(Uri uri)
        {
            return LocalChoice.Secure(uri) && uri.Host=="www.steamgriddb.com" && uri.AbsolutePath.StartsWith("/api/v2/",StringComparison.Ordinal);
        }
        internal static bool Cdn(Uri uri)
        {
            return LocalChoice.Secure(uri) && new[]{"cdn.steamgriddb.com","cdn2.steamgriddb.com","cdn3.steamgriddb.com"}.Contains(uri.Host);
        }
        internal static Bitmap Decode(Stream input)
        {
            if(input.Length>12582912)throw new InvalidDataException("Imagem muito grande.");
            using(var img=Image.FromStream(input,false,true))
            {
                if((long)img.Width*img.Height>16000000)throw new InvalidDataException("Resolução acima do limite.");
                double ratio=Math.Min(1,Math.Min(1600.0/img.Width,1080.0/img.Height));
                var b=new Bitmap(Math.Max(1,(int)(ratio*img.Width)),Math.Max(1,(int)(ratio*img.Height)));
                try
                {
                    using(var g=Graphics.FromImage(b)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.DrawImage(img,0,0,b.Width,b.Height);}
                    return b;
                }
                catch{b.Dispose();throw;}
            }
        }
        internal static Bitmap Fetch(string value,CancellationToken token)
        {
            Uri uri;
            if(!Uri.TryCreate(value,UriKind.Absolute,out uri)||!Cdn(uri))throw new InvalidDataException("Origem de imagem inválida.");
            using(var input=new MemoryStream(LocalChoice.Download(uri,12582912,token)))return Decode(input);
        }
        internal sealed class Entry
        {
            public int id {get;set;}
            public string name {get;set;}
            public string url {get;set;}
            public string thumb {get;set;}
            public int width {get;set;}
            public int height {get;set;}
            public override string ToString(){return name??"";}
        }
        private sealed class Result { public bool success {get;set;} public Entry[] data {get;set;} }
        internal static Entry[] Parse(string json)
        {
            var result=new JavaScriptSerializer {MaxJsonLength=1048576,RecursionLimit=16}.Deserialize<Result>(json);
            if(result==null||!result.success||result.data==null)throw new InvalidDataException("Resposta inesperada do SteamGridDB.");
            return result.data.Where(a=>a!=null&&a.id>0).Take(30).ToArray();
        }
        internal static Entry[] Query(string path,string key,CancellationToken token)
        {
            var uri=new Uri(Root+path);
            return Parse(Encoding.UTF8.GetString(LocalChoice.Download(uri,1048576,token,key)));
        }
        internal static Entry Exact(Entry[] list,string name)
        {
            var hits=list.Where(item=>String.Equals(item.name,name,StringComparison.OrdinalIgnoreCase)).ToArray();
            return hits.Length==1?hits[0]:null;
        }
        internal static Bitmap FirstCover(string name,string key,CancellationToken cancel)
        {
            var found=Exact(Query("search/autocomplete/"+Uri.EscapeDataString(name),key,cancel),name);
            if(found==null)return null;
            var result=Query(Route(found.id,0),key,cancel).FirstOrDefault(a=>a.height>a.width);
            return result==null?null:Fetch(result.url,cancel);
        }
        internal static string Route(int id,int type)
        {
            string sizes=type==0?"&dimensions=600x900,660x930":type==1?"&dimensions=460x215,920x430":""; 
            return new[]{"grids","grids","heroes","logos","icons"}[type]+"/game/"+id+"?types=static&nsfw=false&humor=false&mimes=image%2Fpng,image%2Fjpeg"+sizes;
        }
    }

    internal sealed class ArtWindow : StudioWindow
    {
        private readonly ComboBox game,match,type;
        private readonly TextBox query;
        private readonly Label status;
        private readonly PictureBox[] thumbs=new PictureBox[6];
        private readonly GridArt.Entry[] results=new GridArt.Entry[6];
        private readonly Button apply;
        private readonly GameEntry[] entries;
        private readonly GamesPanel library;
        private readonly string token=GridSettings.Read().Token;
        private int chosen=-1;
        private bool busy,changing;
        private readonly CancellationTokenSource stop=new CancellationTokenSource();
        internal ArtWindow(GamesPanel library,GameEntry[] entries) : base("Escolher imagens",752,582)
        {
            this.entries=entries;this.library=library;
            game=Picker(24,67,228,0,entries.Select(e=>e.Name).ToArray());
            query=Field(entries[0].Name,261,67,313,120);
            ActionAt("Pesquisar",584,61,144,()=>Search(true),true);
            match=Picker(24,111,350,-1);
            type=Picker(384,111,344,0,"Capa vertical","Capa horizontal","Fundo do console","Logotipo","Ícone");
            for(int i=0;i<6;i++)
            {
                int index=i;
                var box=thumbs[i]=Place(new PictureBox {SizeMode=PictureBoxSizeMode.Zoom,Cursor=Cursors.Hand,BackColor=Theme.Panel},24+(i%3)*238,155+(i/3)*151,228,141);
                box.Click+=delegate {
                    if(busy||box.Image==null)return;
                    chosen=index;apply.Enabled=true;
                    foreach(var p in thumbs)p.BackColor=p==box?Theme.Selection:Theme.Panel;
                    status.Text="Selecionada   ·   "+results[index].width+" × "+results[index].height;
                };
            }
            status=LabelAt("",24,456,702,53);
            ActionAt("Restaurar esta arte",24,520,175,delegate{
                if(!busy && MessageBox.Show(this,"Remover a imagem desta categoria?","Restaurar",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
                {library.SetArt(Current(),type.SelectedIndex,null);status.Text="Arte removida.";}
            });
            ActionAt("Fechar",436,520,118,Close);
            apply=ActionAt("Aplicar",565,520,163,Apply,true);apply.Enabled=false;
            game.SelectedIndexChanged+=delegate {query.Text=entries[game.SelectedIndex].Name;Search(true);};
            match.SelectedIndexChanged+=delegate {if(!changing) Search(false);};
            type.SelectedIndexChanged+=delegate {Search(match.SelectedItem==null);};
            Shown+=delegate{Search(true);};
            FormClosed+=delegate{stop.Cancel();Clear();};
            Disposed+=delegate{stop.Dispose();};
        }
        private GameEntry Current(){return library.Entries.First(e=>e.Path==entries[game.SelectedIndex].Path);}
        private void Clear()
        {
            for(int i=0;i<6;i++)
            {
                var old=thumbs[i].Image;thumbs[i].Image=null;
                if(old!=null)old.Dispose();
                thumbs[i].BackColor=Theme.Panel;results[i]=null;
            }
            chosen=-1;apply.Enabled=false;
        }
        private void Busy(bool value)
        {
            busy=value;game.Enabled=query.Enabled=type.Enabled=match.Enabled=!value;
            apply.Enabled=!value&&chosen>=0;
        }
        private async void Search(bool names)
        {
            if(busy||String.IsNullOrWhiteSpace(query.Text))return;
            Busy(true);Clear();
            var cancel=stop.Token; int category=type.SelectedIndex;
            try
            {
                if(names)
                {
                    changing=true;match.Items.Clear();
                    status.Text="Buscando títulos no SteamGridDB…";
                    string path="search/autocomplete/"+Uri.EscapeDataString(query.Text.Trim());
                    var list=await Task.Run(()=>GridArt.Query(path,token,cancel));
                    if(IsDisposed)return;
                    if(list.Length==0){status.Text="Nenhum título encontrado. Edite o nome de busca.";return;}
                    match.Items.AddRange(list);match.SelectedIndex=0;changing=false;
                }
                var selected=match.SelectedItem as GridArt.Entry;
                if(selected==null)return;
                status.Text="Baixando prévias…";
                string route=GridArt.Route(selected.id,category);
                var urls=await Task.Run(()=>GridArt.Query(route,token,cancel));
                int count=0;
                foreach(var result in urls.Where(r=>category>=2 || (category==0?r.height>=r.width:r.width>r.height)))
                {
                    if(cancel.IsCancellationRequested || count>=6)break;
                    Bitmap thumb;
                    try{thumb=await Task.Run(()=>GridArt.Fetch(result.thumb??result.url,cancel));}
                    catch(Exception){continue;}
                    if(IsDisposed){thumb.Dispose();return;}
                    results[count]=result;thumbs[count++].Image=thumb;
                }
                if(!IsDisposed) status.Text=count==0?"Nenhuma arte compatível. Escolha outro título ou categoria.":"Escolha uma imagem e clique em Aplicar.";
            }
            catch(Exception ex){if(!IsDisposed)status.Text="Falha na busca. Confira a chave e a conexão. "+ex.GetBaseException().Message;}
            finally{changing=false;if(!IsDisposed)Busy(false);}
        }
        private async void Apply()
        {
            if(chosen<0||busy)return;
            Busy(true);status.Text="Verificando a imagem…";
            string url=results[chosen].url;var cancel=stop.Token;
            try
            {
                using(var image=await Task.Run(()=>GridArt.Fetch(url,cancel)))
                {
                    if(IsDisposed)return;
                    library.SetArt(Current(),type.SelectedIndex,image);
                    status.Text="Imagem salva para "+Current().Name+".";
                }
            }
            catch(Exception ex){if(!IsDisposed)status.Text=ex.GetBaseException().Message;}
            finally{if(!IsDisposed)Busy(false);}
        }
    }
}
