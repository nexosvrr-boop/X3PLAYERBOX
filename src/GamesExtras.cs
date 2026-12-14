using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed partial class GamesPanel
    {
        private readonly Button artButton=Theme.Button("Artes",71);
        private readonly Dictionary<string,Bitmap> extraImages=new Dictionary<string,Bitmap>();
        private PlayData data;
        private readonly System.Threading.CancellationTokenSource downloads=new System.Threading.CancellationTokenSource();
        private async void AddedArt(GameEntry[] added)
        {
            var prefs=GridSettings.Read();
            if(!prefs.Automatic||IsDisposed) return;
            if(!prefs.ApplyExact){SuggestArt(added);return;}
            var cancel=downloads.Token;
            int count=0;
            foreach(var game in added)
            {
                if(cancel.IsCancellationRequested||!GridSettings.Read().Automatic)break;
                try
                {
                    using(var image=await System.Threading.Tasks.Task.Run(()=>GridArt.FirstCover(game.Name,prefs.Token,cancel)))
                    {
                        if(cancel.IsCancellationRequested)return;
                        var current=Entries.FirstOrDefault(g=>Paths.Equals(game.Path,g.Path));
                        if(image==null||current==null||current.CoverId!=null||current.Name!=game.Name)continue;
                        SetArt(current,0,image);
                        count++;
                    }
                }
                catch(Exception ex)
                {
                    if(!IsDisposed)feedback.Text="Falha ao baixar arte. "+ex.GetBaseException().Message;
                    return;
                }
            }
            if(!IsDisposed)feedback.Text=count+" de "+added.Length+" com capa automática. Use Artes para escolher.";
        }
        private Action<GameEntry,int> Started;
        private Action<GameEntry[]> SuggestArt;
        internal void Connect(PlayData prefs,Action<GameEntry,int> start,Action<GameEntry[]> browse)
        {
            data=prefs; Started=start; SuggestArt=browse;
            artButton.Click+=delegate { var game=SelectedGame; if(game!=null) browse(new[]{game}); };
            hints.SetToolTip(artButton,"Pesquisar capas e imagens no SteamGridDB");
        }
        internal GameEntry[] Entries { get { return library==null?new GameEntry[0]:library.Entries.ToArray(); } }
        internal GameEntry Current { get { return SelectedGame; } }
        internal Bitmap Poster(GameEntry game) { return Cover(game); }
        internal Bitmap Symbol(GameEntry game) { return GameIcon(game.Path); }
        internal void PanelWarning() {feedback.Text="Ctrl + Alt + F10 já está em uso."; }
        internal void Star(GameEntry game) { ToggleFavorite(game); }
        internal Bitmap Extra(string path,string type)
        {
            if(data==null || data.Artwork.Count==0) return null;
            string id=PlayData.Id(path);
            var a=data.Artwork.FirstOrDefault(s=>s.Game==id);
            if(a==null) return null;
            string file=type=="wide"?a.Wide:type=="logo"?a.Logo:type=="icon"?a.Icon:a.Background;
            if(file==null) return null;
            Bitmap image;
            if(!extraImages.TryGetValue(file,out image))
            {
                string source=Path.Combine(folder,"capas",file+".png");
                try { using(var input=File.OpenRead(source)) image=GridArt.Decode(input); }
                catch(Exception ex) { if(!GameCover.IsImageError(ex) && !(ex is InvalidDataException)) throw; image=null; }
                extraImages[file]=image;
            }
            return image;
        }
        private void DisposeExtras()
        {
            foreach(var image in extraImages.Values) if(image!=null) image.Dispose();
            extraImages.Clear();
        }
        internal void SetArt(GameEntry game,int kind,Bitmap image)
        {
            if(kind==0)
            {
                var updated=library.Edit(game.Path,game.CustomName,image,image==null);
                if(image!=null) covers[updated.CoverId]=new Bitmap(image);
                ReleaseCover(game);
                if(category.SelectedIndex>=2) category.SelectedIndex=0;
            }
            else
            {
                string id=PlayData.Id(game.Path);
                var a=data.Artwork.FirstOrDefault(s=>s.Game==id);
                if(a==null){a=new ArtworkSet {Game=id};data.Artwork.Add(a);}
                string file=null;
                if(image!=null)
                {
                    file=Guid.NewGuid().ToString("N");
                    string dir=Path.Combine(folder,"capas");
                    Directory.CreateDirectory(dir);
                    BackupStore.WriteFile(Path.Combine(dir,file+".png"),temp=>image.Save(temp,System.Drawing.Imaging.ImageFormat.Png));
                }
                string old=kind==1?a.Wide:kind==2?a.Background:kind==3?a.Logo:a.Icon;
                Action<string> assign=value=>{
                    if(kind==1) a.Wide=value;
                    else if(kind==2) a.Background=value;
                    else if(kind==3) a.Logo=value;
                    else a.Icon=value;
                };
                assign(file);
                try { data.Save(); } catch { assign(old); throw; }
                DisposeExtras();
                if(old!=null && !data.Artwork.Any(item=>item.Files().Contains(old)))
                {
                    try {File.Delete(Path.Combine(folder,"capas",old+".png"));}
                    catch(IOException) {} catch(UnauthorizedAccessException) {}
                }
            }
            RefreshGames(game.Path);
            Invalidate(true);
        }
    }
}
