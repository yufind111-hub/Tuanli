using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Xml;
using System.Xml.Serialization;

namespace Tuanli
{
    public sealed partial class Care {
        public int Food=78,Joy=85,Power=90,Bond,Meals,Games,Pat;
        public int Level {get{return 1+Bond/50;}}
        public string Wish {get{return Food<35?"想吃点东西":Power<28?"想打个盹":Joy<45?"来陪我玩吧":"今天也很开心";}}
        public void Advance(int minutes,bool asleep){
            if(minutes<1)return;
            Food=Math.Max(0,Food-minutes*2);
            Joy=Math.Max(0,Joy-minutes);
            Power=Math.Min(100,Math.Max(0,Power+(asleep?8:-1)*minutes));
        }
        internal void Apply(Mood m){
            if(m==Mood.Feed){Meals++;Food=Math.Min(100,Food+24);}
            if(m==Mood.Play){Games++;Power=Math.Max(0,Power-6);}
            if(m==Mood.Pet)Pat++;
            Joy=Math.Min(100,Joy+(m==Mood.Play?16:8));
            Bond=Math.Min(4950,Bond+(m==Mood.Play?6:m==Mood.Feed?5:3));
        }
    }

    public sealed partial class Life : IDisposable {
        internal static readonly string[] Names={"团栗","蜜糖蜂","海盐鲸","伙伴一","伙伴二"};
        internal static readonly string[] Traits={"黏人的打字员","爱跳舞的采蜜员","悠闲的潜水家","自定义伙伴","自定义伙伴"};
        internal static readonly string[] Styles={"原味","小雏菊","草莓糖","月光蓝","樱桃结","小王冠","向日葵","海星糖","星月簪","彩虹结"};
        internal static readonly int[] Prices={0,0,0,0,25,55,40,70,0,0};
        internal static readonly string[] Awards={"初次见面","美食鉴赏家","接球高手","亲密无间","收藏达人","七日相伴","一周之约","默契四重奏"};
        internal static readonly string[] Goals={"完成 1 次互动","投喂 5 次","玩球 5 次","任意伙伴达 3 级","收集 6 套装扮","累计签到 7 天","连续签到 7 天","同日完成四种互动"};
        public int PortraitSlot,BobSlot;
        public byte[] Cheer;
        void ClearBob(){
            if(BobSlot>=3&&BobSlot<=4&&Pictures[BobSlot]!=null){
                var pair=Pictures[BobSlot].Tag as BobPair;
                if(pair!=null){pair.Dispose();Pictures[BobSlot].Tag=null;}
            }
            BobSlot=0;Cheer=null;
        }
        internal void AddBob(string full,string happy){
            int id=Count;
            if(id>=5||BobSlot!=0)throw new InvalidOperationException("需要一个空闲的伙伴位置。");
            using(var stream=File.OpenRead(happy)){
                var extra=Decode(stream);
                try{
                    using(var data=new MemoryStream()){
                        extra.Save(data,ImageFormat.Png);
                        Import(id,full);
                        BobSlot=id;Cheer=data.ToArray();
                        Pictures[id].Tag=new BobPair(extra);
                        Journal[0]=Journal[0].Replace(Names[id],Name(id));
                    }
                }catch{extra.Dispose();throw;}
            }
        }
        internal string Name(int id){return id>=3&&id==BobSlot?"鲍勃":PortraitSlot==id&&id>=3?"海绵宝宝":Names[id];}
        public int Coins=10,Owned=15,Days,Visits,Weather,Reminder,Selected,Outfit=1;
        public bool Dark,Roam,Group,Updates;
        public string LastDate="";
        public long LastTick=DateTime.UtcNow.Ticks;
        public Care[] Pets={new Care(),new Care(),new Care(),new Care(),new Care()};
        public List<string> Journal=new List<string>();
        public byte[] First,Second;
        [XmlIgnore] public Bitmap[] Pictures=new Bitmap[5];
        [XmlIgnore] public bool Dirty;
        readonly double[,] limits=new double[5,5];
        internal int Count {get{return Pictures[4]!=null?5:Pictures[3]!=null?4:3;}}
        internal Care Current {get{return Pets[Selected];}}
        internal bool Has(int style){return style>=0&&style<Styles.Length&&(Owned&(1<<style))!=0;}
        internal int Items {get{int n=0;for(int i=0;i<Styles.Length;i++)if(Has(i))n++;return n;}}
        internal bool Earned(int i){
            int meals=0,games=0,level=0;
            foreach(Care p in Pets){meals+=p.Meals;games+=p.Games;level=Math.Max(level,p.Level);}
            switch(i){case 0:return Visits>0;case 1:return meals>=5;case 2:return games>=5;
                case 3:return level>=3;case 4:return Items>=6;case 5:return Days>=7;
                case 6:return Has(8);case 7:return FourWays;default:return false;}
        }
        void Log(string s){
            Journal.Insert(0,DateTime.Now.ToString("MM/dd  HH:mm")+"    "+s);
            if(Journal.Count>30)Journal.RemoveAt(30);
            Dirty=true;
        }
        internal bool CheckIn(DateTime now){
            string key=DateKey(now);
            if(String.CompareOrdinal(key,LastDate)<=0)return false;
            Streak=ActiveStreak(now)+1;
            LastBonus=Bonus(Streak);
            LastDate=key;Days++;
            Coins=Math.Min(100000000,Coins+25+LastBonus);
            Log("连续签到 "+Streak+" 天，获得 "+(25+LastBonus)+" 金币");
            CheckInMessage="连续签到 "+Streak+" 天，获得 "+(25+LastBonus)+" 金币";
            if(UnlockRare(8,Streak>=7))CheckInMessage+="，解锁「星月簪」";
            return true;
        }
        internal bool Buy(int id){
            if(id<4||id>=8||Has(id)||Coins<Prices[id])return false;
            Coins-=Prices[id];Owned|=1<<id;Log("解锁了「"+Styles[id]+"」");return true;
        }
        internal bool Reward(int id,Mood mood,double now){
            int slot=mood==Mood.Pet?0:mood==Mood.Five?1:mood==Mood.Tail?2:mood==Mood.Play?3:mood==Mood.Feed?4:-1;
            if(slot<0||now<limits[id,slot])return false;
            limits[id,slot]=now+(slot>=3?15:8);
            Care pet=Pets[id];int before=pet.Level;
            pet.Apply(mood);Visits++;Coins=Math.Min(100000000,Coins+2);
            string action=new[]{"摸摸头","击掌","玩闹","玩毛线球","投喂"}[slot];
            Log(Name(id)+"  ·  "+action+(pet.Level>before?"，升到了 "+pet.Level+" 级":"，获得 2 金币"));
            RecordGrowth(id,slot,before,DateTime.Today);
            return true;
        }
        internal void Elapse(DateTime utc,bool asleep,bool offline){
            Meet(utc.ToLocalTime().Date);
            long delta=utc.Ticks-LastTick;
            if(delta<0){LastTick=utc.Ticks;Dirty=true;return;}
            int units=(int)Math.Min(24,delta/TimeSpan.FromMinutes(5).Ticks);
            if(units==0)return;
            for(int i=0;i<Count;i++)Pets[i].Advance(units,offline||i!=Selected||asleep);
            LastTick=utc.Ticks-delta%TimeSpan.FromMinutes(5).Ticks;
            Dirty=true;
        }
        static Bitmap Decode(Stream input){
            using(var im=Image.FromStream(input,false,true)){
                if(im.Width>8192||im.Height>8192||(long)im.Width*im.Height>24000000)throw new IOException("图片过大，请换用小图。");
                float z=400f/Math.Max(im.Width,im.Height);
                var copy=new Bitmap(Math.Max(1,(int)(im.Width*z)),Math.Max(1,(int)(im.Height*z)),PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(copy)){
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(im,new Rectangle(0,0,copy.Width,copy.Height));
                }
                return copy;
            }
        }
        internal void Import(int id,string path){
            if(id<3||id>4||id>Count)throw new ArgumentException();
            using(var f=File.OpenRead(path)){
                if(f.Length>16000000)throw new IOException("图片需小于 16 MB。");
                string digest;
                using(var sha=System.Security.Cryptography.SHA256.Create())digest=BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
                f.Position=0;
                var fresh=Decode(f);
                using(var data=new MemoryStream()){
                    fresh.Save(data,ImageFormat.Png);
                    if(id==3)First=data.ToArray();else Second=data.ToArray();
                }
                if(BobSlot==id)ClearBob();
                if(Pictures[id]!=null)Pictures[id].Dispose();
                if(digest=="AB7097423E0373F14B5270A56A481CE58E08C6368384776270FA62DF25487E81"){
                    if(PortraitSlot>=3&&PortraitSlot!=id&&Pictures[PortraitSlot]!=null)Pictures[PortraitSlot].Tag=null;
                    PortraitSlot=id;fresh.Tag="square";
                }else if(PortraitSlot==id)PortraitSlot=0;
                Pictures[id]=fresh;Log("更新了"+Name(id)+"的形象");
            }
        }
        internal void Validate(){
            if(Pets==null||Pets.Length!=5||Journal==null||Journal.Count>30||Coins<0||Coins>100000000||
                Weather<0||Weather>2||Reminder<0||Reminder>3||Days<0||Visits<0||LastTick<0||LastTick>DateTime.MaxValue.Ticks||
                (Owned&15)!=15||Owned>=(1<<Styles.Length)||Owned<0||!Has(Outfit)||LastDate==null||LastDate.Length>8)
                throw new InvalidDataException("存档格式不正确。");
            foreach(var p in Pets)if(p==null||p.Food<0||p.Food>100||p.Joy<0||p.Joy>100||p.Power<0||p.Power>100||p.Bond<0||p.Bond>4950)
                throw new InvalidDataException("伙伴数据不完整。");
            for(int id=3;id<=4;id++){
                var bytes=id==3?First:Second;
                if(bytes!=null&&bytes.Length>0)using(var f=new MemoryStream(bytes))Pictures[id]=Decode(f);
            }
            if(PortraitSlot>=3&&PortraitSlot<=4&&Pictures[PortraitSlot]!=null)Pictures[PortraitSlot].Tag="square";
            else PortraitSlot=0;
            if(BobSlot>=3&&BobSlot<=4&&PortraitSlot!=BobSlot&&Pictures[BobSlot]!=null&&Cheer!=null&&Cheer.Length>0){
                using(var f=new MemoryStream(Cheer))Pictures[BobSlot].Tag=new BobPair(Decode(f));
            }else ClearBob();
            if((Pictures[4]!=null&&Pictures[3]==null)||Selected<0||Selected>=Count)throw new InvalidDataException("缺少伙伴图片。");
            ValidateGrowth();ValidateFestivals();
        }
        public void Dispose(){ClearBob();foreach(var p in Pictures)if(p!=null)p.Dispose();}
    }

    internal sealed partial class Settings {
        internal Life Book=new Life();
        static readonly XmlSerializer serializer=new XmlSerializer(typeof(Life));
        string Data {get{return Path.Combine(Folder,"life.xml");}}
        internal string Backup {get{return Path.Combine(Folder,"Tuanli-backup.xml");}}
        static Life LoadBook(string path){
            var opts=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4200000};
            using(var reader=XmlReader.Create(path,opts)){
                var fresh=(Life)serializer.Deserialize(reader);
                try{fresh.Validate();return fresh;}catch{fresh.Dispose();throw;}
            }
        }
        internal void LoadLife(){
            if(File.Exists(Data)){
                try{Book=LoadBook(Data);}
                catch{
                    if(File.Exists(Data+".previous"))Book=LoadBook(Data+".previous");
                    else throw;
                }
            }
            LoadBundledPets();
            if((int)Friend>=Book.Count)Friend=0;
            if(!Book.Has(Theme))Theme=1;
            Book.Selected=(int)Friend;Book.Outfit=Theme;
            Book.Elapse(DateTime.UtcNow,true,true);
        }
        internal void Store(bool backup){
            Directory.CreateDirectory(Folder);
            string target=backup?Backup:Data,tmp=target+".new";
            using(var w=File.Create(tmp))serializer.Serialize(w,Book);
            if(File.Exists(target))File.Replace(tmp,target,target+".previous");else File.Move(tmp,target);
            if(!backup)Book.Dirty=false;
        }
        internal void RestoreBook(){
            var fresh=LoadBook(Backup);
            var old=Book;Book=fresh;
            try{LoadBundledPets();Book.Meet(DateTime.Today);Store(false);}catch{Book=old;fresh.Dispose();throw;}
            Friend=(Companion)Book.Selected;Theme=Book.Outfit;old.Dispose();
        }
    }
}
