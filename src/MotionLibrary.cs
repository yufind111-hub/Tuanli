using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Tuanli {
    internal sealed class MotionItem {
        public string Id {get;set;}
        public string Name {get;set;}
        public string Category {get;set;}
        public string Trigger {get;set;}
        public int Weight {get;set;}
        public int Scale {get;set;}
        public bool FullCanvas {get;set;}
        public MotionItem(){Scale=100;}
        internal RectangleF Stage {
            get{
                float s=Scale*.01f;
                if(FullCanvas)return new RectangleF(220-220*s,374-374*s,440*s,374*s);
                return new RectangleF(215-199*s,346-324*s,398*s,324*s);
            }
        }
        public bool Enabled {get;set;}
        internal static readonly string[] Keys={"manual","idle","thinking","speaking","pet","poke","feed","five","happy","sleep","wake","yawn","stretch","angry","sad","drag","look"};
        internal static readonly string[] Names={"仅手动","空闲待机","等待回复","说话","摸头","戳一戳","投喂","击掌","开心","睡觉","醒来","打哈欠","伸懒腰","生气","难过","被拖动","张望"};
        internal string Label {get{return Names[Array.IndexOf(Keys,Trigger)];}}
        internal void Validate(){
            if(Id==null||!Regex.IsMatch(Id,@"\A[a-f0-9]{32}\z")||String.IsNullOrWhiteSpace(Name)||Name.Length>40||
               String.IsNullOrWhiteSpace(Category)||Category.Length>16||Array.IndexOf(Keys,Trigger)<0||Weight<1||Weight>100||Scale<40||Scale>100)
                throw new InvalidDataException("动作名称、分类、触发条件或权重无效。");
        }
    }
    internal sealed class MotionLibrary {
        readonly string dir,index;
        internal List<MotionItem> Items {get;private set;}
        internal MotionLibrary(string home,string id){
            if(id==null||!Regex.IsMatch(id,@"\A[a-z0-9-]{1,80}\z"))throw new InvalidDataException("无效角色。");
            dir=Path.Combine(home,"MotionLibrary",id);
            index=Path.Combine(dir,"actions.json");
            Items=new List<MotionItem>();
            if(!File.Exists(index))return;
            if(new FileInfo(index).Length>256*1024)throw new InvalidDataException("动作清单过大。");
            Items=new JavaScriptSerializer().Deserialize<List<MotionItem>>(File.ReadAllText(index,Encoding.UTF8));
            if(Items==null||Items.Count>200)throw new InvalidDataException("动作清单损坏。");
            var ids=new HashSet<string>();
            foreach(var item in Items){
                if(item==null||!ids.Add(item.Id))throw new InvalidDataException("动作条目重复或缺失。");
                item.Validate();
            }
        }
        internal string FileFor(MotionItem item){
            item.Validate();
            return Path.Combine(dir,item.Id+".tmc");
        }
        internal string Prepare(MotionItem item){
            if(Items.Count>=200)throw new InvalidDataException("当前角色已达到 200 个动作，请先移除不需要的动作。");
            Directory.CreateDirectory(dir);return FileFor(item);
        }
        internal MotionClip Open(MotionItem item){return new MotionClip(FileFor(item));}
        void Save(List<MotionItem> next){
            string tmp=index+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(next),new UTF8Encoding(false));
                if(File.Exists(index))File.Replace(tmp,index,null);else File.Move(tmp,index);
                Items=next;
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        internal void Put(MotionItem item){
            if(!File.Exists(FileFor(item)))throw new InvalidDataException("动作文件丢失，请重新导入。");
            var next=new List<MotionItem>(Items);
            int n=next.FindIndex(x=>x.Id==item.Id);
            if(n<0){
                if(next.Count>=200)throw new InvalidDataException("动作库已满。");
                next.Add(item);
            }else next[n]=item;
            Save(next);
        }
        internal void Remove(MotionItem item){
            var path=FileFor(item);
            var next=Items.Where(x=>x.Id!=item.Id).ToList();
            if(next.Count==Items.Count)return;
            Save(next);
            File.Delete(path);
        }
        internal MotionItem Pick(string trigger,Random rng,HashSet<string> failed){
            int total=0;
            MotionItem selected=null;
            foreach(var item in Items){
                if(item.Trigger!=trigger||!item.Enabled||failed.Contains(item.Id))continue;
                total+=item.Weight;
                if(rng.Next(total)<item.Weight)selected=item;
            }
            return selected;
        }
    }

    internal sealed partial class Brain {
        internal MotionPlayer Actions;
        internal bool ChatThinking;
        internal int GestureSerial,DeskSerial;
        internal double LastDeskInput=-10;
        internal void SetActions(MotionLibrary library){
            if(Actions!=null)Actions.Dispose();
            Actions=library==null?null:new MotionPlayer(library);
        }
    }
    internal sealed class MotionPlayer:IDisposable {
        readonly MotionLibrary library;
        readonly Random random=new Random();
        readonly HashSet<string> broken=new HashSet<string>();
        MotionClip clip;
        MotionItem item;
        string track;
        double since;
        int gesture,desk;
        bool once;
        internal MotionPlayer(MotionLibrary library){this.library=library;}
        internal bool Active {get{return clip!=null;}}
        internal string Current {get{return item==null?null:item.Id;}}
        internal bool Holds(double time){return clip!=null&&time<since+clip.Duration;}
        void Clear(){
            if(clip!=null)clip.Dispose();
            clip=null;item=null;
        }
        public void Dispose(){Clear();track=null;once=false;}
        void Start(MotionItem next,Brain b){
            if(item!=next){
                Clear();clip=library.Open(next);item=next;
            }
            since=b.Time;desk=b.DeskSerial;gesture=b.GestureSerial;
        }
        internal void Play(MotionItem next,Brain b){
            Dispose();Start(next,b);track="manual";once=true;
        }
        static string Requested(Brain b){
            if(b.State==Mood.Drag)return "drag";
            if(b.State==Mood.Sleep)return "sleep";
            if(b.State!=Mood.Idle&&b.State!=Mood.Look){
                string mood=b.State.ToString().ToLowerInvariant();
                return Array.IndexOf(MotionItem.Keys,mood)>=0?mood:null;
            }
            if(b.Time-b.LastDeskInput<.28||b.MouseReach>.01)return null;
            if(b.Talking)return "speaking";
            if(b.WaitingForWords||b.ChatThinking)return "thinking";
            if(b.SeaDeskBusy||b.Time-b.LastDeskInput<.75)return null;
            if(b.State==Mood.Look)return "look";
            if(b.Skin!=null&&b.SkinPose!="auto"&&b.SkinPose!="idle")return null;
            return b.IdleSeconds>=2.4&&b.PastimeNow==Pastime.None?"idle":null;
        }
        internal bool Paint(Graphics g,Brain b){
            if(library.Items.Count==0&&!Active)return false;
            if(b.Party||b.Playing||b.Stride!=0||b.Settling||b.Climb!=0||b.Airborne!=0||b.Roll!=0){
                Dispose();return false;
            }
            string wanted=Requested(b);
            if(once&&Active&&desk==b.DeskSerial&&Holds(b.Time)&& (track=="manual"||wanted!="speaking"&&wanted!="thinking")&&
                (gesture==b.GestureSerial||b.State==Mood.Idle||track=="feed"&&b.State==Mood.Happy)){
                wanted=track;
            }
            bool loop=wanted=="idle"||wanted=="sleep"||wanted=="speaking"||wanted=="thinking"||wanted=="drag";
            if(track!=wanted||(!loop&&gesture!=b.GestureSerial&&wanted!="manual"&&b.State!=Mood.Idle&&!(track=="feed"&&b.State==Mood.Happy))){
                Dispose();
            }else if(Active&&!Holds(b.Time)){
                if(!loop){Clear();once=false;return false;}
                if(wanted=="idle")track=null;
                else since+=Math.Floor((b.Time-since)/clip.Duration)*clip.Duration;
            }
            if(wanted==null){Dispose();return false;}
            if(track==null){
                track=wanted;gesture=b.GestureSerial;
                while(true){
                    var choice=library.Pick(wanted,random,broken);
                    if(choice==null){Clear();return false;}
                    try{Start(choice,b);once=!loop;break;}
                    catch(Exception){broken.Add(choice.Id);Clear();}
                }
            }
            if(!Active)return false;
            try{
                clip.Draw(g,clip.Index(b.Time-since),item.Stage,item.FullCanvas);
                return true;
            }catch(Exception){broken.Add(item.Id);Dispose();return false;}
        }
    }
}
