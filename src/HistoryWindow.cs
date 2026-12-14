using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PlayParaXbox
{
    internal sealed class HistoryWindow : StudioWindow
    {
        private readonly PlayData data;
        private readonly ComboBox profiles, period;
        private readonly TextBox name;
        private readonly Label summary,subtitle;
        private readonly ListView table;
        private readonly CheckBox record;
        private int shift;
        internal HistoryWindow(PlayData data,bool playing) : base("Estatísticas de jogos",806,562)
        {
            this.data=data;
            record=Option("Registrar partidas",data.Record,592,20,186);
            record.Enabled=!playing;
            LabelAt(playing?"Perfil e registro ficam fixos até o fim da partida.":"O registro é local. Cada perfil guarda seu próprio histórico de jogos abertos pela biblioteca.",24,55,760);
            LabelAt("Perfil de jogo",24,96,103);
            profiles=Picker(128,97,182,data.Profiles.IndexOf(data.Profile),data.Profiles.ToArray());
            name=Field("",321,97,149,28);
            var create=ActionAt("Criar",480,91,78,()=>Change(0));
            var rename=ActionAt("Renomear",566,91,104,()=>Change(1));
            var remove=ActionAt("Excluir",678,91,100,()=>Change(2));
            name.Enabled=profiles.Enabled=create.Enabled=rename.Enabled=remove.Enabled=!playing;
            period=Picker(24,153,180,0,"Todo o período","Por semana","Por mês");
            ActionAt("‹ Anterior",214,147,100,delegate { if(period.SelectedIndex>0 && shift>-500) {shift--; RefreshStats();} });
            ActionAt("Próximo ›",321,147,97,delegate {if(shift<0) {shift++; RefreshStats();} });
            subtitle=LabelAt("",439,146,340,37,10,Theme.Accent);
            summary=LabelAt("",24,191,754,39,14,Theme.Text);
            table=Place(new ListView {View=View.Details,FullRowSelect=true,BorderStyle=BorderStyle.None,
                BackColor=Theme.Panel,ForeColor=Theme.Text,HeaderStyle=ColumnHeaderStyle.Nonclickable},24,238,754,241);
            table.Columns.Add("Mais jogados",295);table.Columns.Add("Tempo",121);table.Columns.Add("Aberturas",103);table.Columns.Add("Última partida",200);
            period.SelectedIndexChanged+=delegate{shift=0; RefreshStats();};
            profiles.SelectedIndexChanged+=delegate{
                if(profiles.SelectedIndex<0) return;
                data.Profile=(string)profiles.SelectedItem;
                TrySave(); RefreshStats();
            };
            record.CheckedChanged+=delegate {data.Record=record.Checked; TrySave();};
            ActionAt("Limpar histórico do perfil",24,502,227,delegate {
                if(Confirm("Apagar o histórico de "+data.Profile+"?")) {data.History.RemoveAll(s=>s.Profile==data.Profile);TrySave();RefreshStats();}
            }).Enabled=!playing;
            ActionAt("Concluir",642,502,136,Close,true);
            RefreshStats();
        }
        private bool Confirm(string text)
        {
            return MessageBox.Show(this,text,"Estatísticas",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
        }
        private void TrySave()
        {
            try {data.Save();} catch(Exception ex){Warn("Alteração apenas nesta sessão. "+ex.Message);}
        }
        private void Change(int mode)
        {
            string next=name.Text.Trim(),old=data.Profile;
            if(mode==2)
            {
                if(data.Profiles.Count==1){Warn("Mantenha pelo menos um perfil.");return;}
                if(!Confirm("Excluir "+old+" e seu histórico?")) return;
                data.Profiles.Remove(old);data.History.RemoveAll(h=>h.Profile==old);next=data.Profiles.First();
            }
            else
            {
                if(next.Length==0 || data.Profiles.Contains(next,StringComparer.OrdinalIgnoreCase)){Warn("Digite um novo nome no campo ao lado do perfil.");return;}
                if(mode==0)data.Profiles.Add(next);
                else
                {
                    data.Profiles[data.Profiles.IndexOf(old)]=next;
                    foreach(var h in data.History.Where(h=>h.Profile==old)) h.Profile=next;
                }
            }
            name.Clear();
            profiles.Items.Clear(); profiles.Items.AddRange(data.Profiles.ToArray()); profiles.SelectedItem=next;
        }
        private void RefreshStats()
        {
            int mode=period.SelectedIndex;
            DateTime now=DateTime.Today;
            DateTime start=mode==1?now.AddDays(-((int)now.DayOfWeek+6)%7+shift*7):new DateTime(now.Year,now.Month,1).AddMonths(shift);
            DateTime end=mode==1?start.AddDays(7):start.AddMonths(1);
            var games=data.History.Where(h=>h.Profile==data.Profile)
                .Select(s=>new{Session=s,Duration=mode==0?s.Seconds:s.Within(start,end),Starts=mode==0||s.Local>=start&&s.Local<end})
                .Where(s=>s.Duration>0||s.Starts).GroupBy(s=>s.Session.Game)
                .Select(group=>new{Last=group.OrderByDescending(i=>i.Session.Utc).First().Session,Seconds=group.Sum(i=>(long)i.Duration),Count=group.Count(i=>i.Starts)})
                .OrderByDescending(g=>g.Seconds).ThenByDescending(g=>g.Count).ToArray();
            subtitle.Text=mode==0?"Por tempo de jogo":start.ToString("dd/MM/yyyy")+"   –   "+end.AddDays(-1).ToString("dd/MM/yyyy");
            table.Items.Clear();
            int plays=games.Sum(g=>g.Count);
            summary.Text=games.Length==0?"Nenhuma partida registrada neste período.":PlayData.Time(games.Sum(g=>g.Seconds))+"    /    "+plays+
                (plays==1?" abertura":" aberturas")+"    /    "+games.Length+(games.Length==1?" jogo":" jogos");
            foreach(var g in games) table.Items.Add(new ListViewItem(new[]{g.Last.Title,PlayData.Time(g.Seconds),g.Count.ToString(),g.Last.Local.ToString("dd/MM/yyyy   HH:mm")}));
        }
    }
}
