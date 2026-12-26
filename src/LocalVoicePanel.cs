using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed class LocalTone {
        internal const int Count=174;
        // 档位：按实测基频（80ms 窗自相关与谐波积谱两法取均值）把这 174 个音色分成
        // 六段，只用于筛选和显示，不改变音色编号，也不会覆盖用户已选中的音色。
        // 分界 130 / 160 / 185 / 230 / 260 Hz，与 build\tone-pick\tone-f0.csv 一致。
        internal static readonly string[] BandNames={"男声·低沉","男声·标准","中性·偏低","女声·标准","女声·明亮","童声·高音"};
        internal static readonly byte[] BandOf={
            4,3,3,4,3,4,3,3,4,3,1,3,3,3,4,1,3,4,4,3,4,1,4,2,
            3,1,4,3,4,3,3,4,1,5,4,3,2,3,3,4,1,3,5,4,4,3,1,3,
            2,3,4,4,1,4,4,3,3,3,1,3,1,3,3,4,4,1,4,3,4,0,3,3,
            1,4,0,1,0,3,4,3,2,3,3,2,3,4,4,4,3,4,3,4,5,3,3,1,
            3,4,2,3,1,3,2,4,3,5,3,1,4,4,0,4,4,3,3,4,5,3,4,0,
            4,4,4,4,0,4,4,4,4,3,4,3,3,3,4,3,0,3,3,4,2,4,3,1,
            3,4,3,3,2,3,4,1,4,1,4,3,1,4,3,3,3,4,2,1,3,3,4,1,
            4,3,4,1,4,4};
        internal static int BandCount(int band){
            int n=0;
            foreach(byte b in BandOf)if(b==band)n++;
            return n;
        }
        internal static string Label(int id,bool marked){
            return BandNames[BandOf[id]]+" "+id.ToString("000")+(marked?"   ★":"");
        }
        // 角色默认声线：按人设挑的本地音色，未单独设置过的角色使用这里的值。
        // 依据见 build\tone-pick\音色分类.csv（基频 / 音域 / 语速）。
        internal static LocalTone DefaultFor(string role){
            switch(role){
                case "cat":    return new LocalTone{Id=123,Speed=95};   // 团栗 · 软萌可爱（明亮女声，最慢）
                case "bee":    return new LocalTone{Id=134,Speed=110};  // 豆包 · 甜美活泼（明亮偏高，偏快）
                case "whale":  return new LocalTone{Id=112,Speed=100};  // 大肥鱼 · 傲娇少女（标准女声，音域宽）
                case "square": return new LocalTone{Id=32,Speed=115};   // 海绵宝宝 · 热情欢快（男声偏高，全场最快）
                // 鲍勃 · 小黄人腔：音高 ×1.42、糊度 70。变调在 worker 内完成，
                // 输出仍是 8 kHz，播放与口型分析不需要额外配合。
                case "bob":    return new LocalTone{Id=134,Speed=100,Pitch=1.42f,Muffle=70};
                default:       return new LocalTone();
            }
        }
        public int Id=10,Speed=100;
        // Pitch 是音高倍率（1.00 为原声），Muffle 是「嘴里含东西」强度。
        // 两者为 0 值默认，旧配置缺这两个字段时保持原有听感。
        public float Pitch=1f;
        public int Muffle=0;
        internal LocalTone Copy(){return (LocalTone)MemberwiseClone();}
        internal void Check(){
            if(Id<0||Id>=Count||Speed<50||Speed>200||Pitch<0.90f||Pitch>2.00f||Muffle<0||Muffle>100)
                throw new ArgumentException("音色、语速、音高或糊度超出范围。");
        }
    }
    internal sealed class LocalLibrary {
        public Dictionary<string,LocalTone> Roles=new Dictionary<string,LocalTone>();
        public List<int> Favorites=new List<int>();
        internal LocalTone For(string role){
            LocalTone tone;
            if(!Roles.TryGetValue(role,out tone))return LocalTone.DefaultFor(role);
            // 音高/糊度是后加的维度。旧存档里没有这两项，读出来一律是「原声」，
            // 若该角色的默认声线带特效（例如鲍勃的小黄人腔），在这里补齐，
            // 免得升级后老用户听不到变化。返回副本，不改动已保存的设置。
            if(tone.Pitch==1f&&tone.Muffle==0){
                LocalTone d=LocalTone.DefaultFor(role);
                if(d.Pitch!=1f||d.Muffle!=0){
                    LocalTone fixedTone=tone.Copy();
                    fixedTone.Pitch=d.Pitch;
                    fixedTone.Muffle=d.Muffle;
                    return fixedTone;
                }
            }
            return tone;
        }
        internal LocalLibrary Copy(){
            return new LocalLibrary{Roles=Roles.ToDictionary(x=>x.Key,x=>x.Value.Copy()),Favorites=Favorites.ToList()};
        }
        internal void Check(){
            if(Roles==null||Favorites==null||Favorites.Any(i=>i<0||i>=LocalTone.Count)||
                Favorites.Distinct().Count()!=Favorites.Count)throw new ArgumentException("音色收藏无效。");
            foreach(var r in Roles){
                if(String.IsNullOrEmpty(r.Key)||r.Key.Length>128||r.Value==null)throw new ArgumentException("角色音色无效。");
                r.Value.Check();
            }
        }
    }
    internal sealed partial class VoiceSettings {
        readonly Panel offlinePanel=new Panel();
        readonly ComboBox voices=new ComboBox();
        readonly NumericUpDown localTempo=new NumericUpDown();
        readonly TextBox audition=new TextBox();
        readonly CheckBox onlyStars=new CheckBox();
        readonly ComboBox band=new ComboBox();
        readonly BobVoice offlineEngine;
        Button star;
        bool filling;
        readonly List<int> shownIds=new List<int>();
        void BuildOffline(){
            var p=offlinePanel;
            p.Name="offlinePanel";p.SetBounds(0,106,504,296);Controls.Add(p);
            LabelAt(p,"本地普通话   /   "+CharacterData.Short(roleName,10),24,8,295,30).ForeColor=Teal;
            onlyStars.Name="onlyStars";onlyStars.SetBounds(340,4,145,30);p.Controls.Add(onlyStars);
            LabelAt(p,"音色",24,54,72,26);
            voices.Name="localSpeaker";voices.AccessibleName="本地音色";voices.DropDownStyle=ComboBoxStyle.DropDownList;
            voices.SetBounds(116,51,232,30);voices.MaxDropDownItems=10;p.Controls.Add(voices);
            star=ButtonAt(p,"收藏","star",360,49,122,32,false);
            var prev=ButtonAt(p,"上一个","prevTone",116,88,110,30,false);
            var next=ButtonAt(p,"下一个","nextTone",238,88,110,30,false);
            var reset=ButtonAt(p,"恢复默认","resetTone",360,88,122,30,false);
            LabelAt(p,"档位",24,124,72,24);
            band.Name="bandFilter";band.AccessibleName="音色档位";band.DropDownStyle=ComboBoxStyle.DropDownList;
            band.Items.Add("全部档位 ("+LocalTone.Count+")");
            for(int b=0;b<LocalTone.BandNames.Length;b++)band.Items.Add(LocalTone.BandNames[b]+" ("+LocalTone.BandCount(b)+")");
            band.SetBounds(116,121,232,26);p.Controls.Add(band);
            filling=true;band.SelectedIndex=0;filling=false;
            LabelAt(p,"语速",24,152,75,26);
            localTempo.Name="localRate";localTempo.AccessibleName="本地语速倍数";localTempo.DecimalPlaces=2;localTempo.Increment=.05M;
            localTempo.Minimum=.50M;localTempo.Maximum=2M;localTempo.SetBounds(116,149,110,30);p.Controls.Add(localTempo);
            LabelAt(p,"倍    ·    0.50 至 2.00",238,152,239,26).ForeColor=Soft;
            LabelAt(p,"试听文本",24,206,88,26);
            audition.Name="localSample";audition.MaxLength=150;audition.Text="你好呀，我是"+roleName+"。今天也一起加油吧！";
            audition.SetBounds(116,203,366,30);p.Controls.Add(audition);
            LabelAt(p,"音色和语速按角色保存，收藏可在所有角色间使用。档位按基频分类，只用于筛选。",24,254,460,38).ForeColor=Soft;
            voices.SelectedIndexChanged+=delegate{
                if(filling||loading||voices.SelectedIndex<0)return;
                SelectTone(shownIds[voices.SelectedIndex],(int)(localTempo.Value*100));
            };
            localTempo.ValueChanged+=delegate{if(!loading&&!filling)SelectTone(draft.Offline.For(role).Id,(int)(localTempo.Value*100));};
            prev.Click+=delegate{voices.SelectedIndex=voices.SelectedIndex<0?shownIds.Count-1:(voices.SelectedIndex+shownIds.Count-1)%shownIds.Count;};
            next.Click+=delegate{voices.SelectedIndex=(voices.SelectedIndex+1)%shownIds.Count;};
            reset.Click+=delegate{SelectTone(LocalTone.DefaultFor(role));FillOffline(false);};
            onlyStars.CheckedChanged+=delegate{if(!filling&&!loading){CancelPreview();FillOffline(onlyStars.Checked);if(voices.SelectedIndex<0)ShowStatus("请选择收藏的音色。",false);}};
            band.SelectedIndexChanged+=delegate{
                if(filling||loading)return;
                CancelPreview();FillOffline(onlyStars.Checked);
                ShowStatus(voices.SelectedIndex>=0?"已按档位筛选，共 "+shownIds.Count+" 个音色。":"这一档里没有当前角色在用的音色，选一个就会替换。",false);
            };
            star.Click+=delegate{
                var fav=draft.Offline.Favorites;int id=draft.Offline.For(role).Id;
                if(!fav.Remove(id))fav.Add(id);
                FillOffline(false);Changed();
            };
            audition.TextChanged+=delegate{if(playing!=null){CancelPreview();ShowStatus("试听已停止。",false);}};
        }
        void SelectTone(int id,int speed){
            LocalTone before=draft.Offline.For(role);
            SelectTone(new LocalTone{Id=id,Speed=speed,Pitch=before.Pitch,Muffle=before.Muffle});
        }
        void SelectTone(LocalTone tone){
            draft.Offline.Roles[role]=tone;
            star.Enabled=preview.Enabled=true;
            star.Text=draft.Offline.Favorites.Contains(tone.Id)?"取消收藏":"☆ 收藏";
            Changed();
        }
        void FillOffline(bool filter){
            filling=true;
            try{
                var tone=draft.Offline.For(role);
                var fav=draft.Offline.Favorites;
                onlyStars.Enabled=fav.Count>0;onlyStars.Checked=filter&&fav.Count>0;
                onlyStars.Text="只看收藏 ("+fav.Count+")";
                int pick=band.SelectedIndex-1;
                shownIds.Clear();voices.Items.Clear();
                for(int i=0;i<LocalTone.Count;i++){
                    bool marked=fav.Contains(i);
                    if(onlyStars.Checked&&!marked)continue;
                    if(pick>=0&&LocalTone.BandOf[i]!=pick)continue;
                    shownIds.Add(i);voices.Items.Add(LocalTone.Label(i,marked));
                }
                voices.SelectedIndex=shownIds.IndexOf(tone.Id);
                localTempo.Value=tone.Speed/100M;
                star.Enabled=voices.SelectedIndex>=0;
                star.Text=fav.Contains(tone.Id)?"取消收藏":"☆ 收藏";
                preview.Enabled=star.Enabled;
            }finally{filling=false;}
        }
    }
}
