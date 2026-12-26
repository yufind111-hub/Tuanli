using System;

namespace Tuanli {
    // Tags travel with imported portraits, independently of their A/B save slot.
    internal interface IBobPortrait {}
    internal enum Temper { Cat, Bee, Whale, Sponge, Bob, Guest }
    internal enum Surprise { None, Signature, Sprint, Break, Festival, Birthday, Night }

    internal sealed partial class Brain {
        static readonly string[] traits={"黏人的打字员","爱跳舞的采蜜员","悠闲的潜水家","泡泡魔术师","香蕉收藏家","好奇的小画家"};
        static readonly string[] burstLines={"我的爪子快打结啦！","这段节奏真带劲！","今天是快艇速度！","键盘上冒泡啦！","香蕉动力，全速！","跟上你的节奏啦！"};
        static readonly string[] requests={"挠挠我的耳朵吧","陪我跳支舞吗？","陪我吹个泡泡吧","想玩一会儿球","有香蕉就开心啦","想和你击个掌"};
        // Cumulative probabilities for looking, grooming and stretching. Remaining weight is yawning.
        static readonly int[,] habits={{32,73,91},{27,40,91},{53,62,76},{42,57,94},{29,60,90},{46,64,88}};
        static readonly double[] rhythms={1,.78,1.35,.88,.84,1.1};
        static Temper NatureFor(int id,bool square,bool bob){
            if(id>=0&&id<3)return (Temper)id;
            return square?Temper.Sponge:bob?Temper.Bob:Temper.Guest;
        }
        internal static string TraitFor(int id,bool square,bool bob){
            return traits[(int)NatureFor(id,square,bob)];
        }
        internal Temper Nature {
            get {
                object tag=Picture==null?null:Picture.Tag;
                return NatureFor((int)Friend,object.Equals(tag,"square"),tag is IBobPortrait);
            }
        }
        internal string Trait {get{return traits[(int)Nature];}}
        internal int BondLevel {get;private set;}
        internal int Joy {get;private set;}
        internal bool Nuzzle {get{return BondLevel>=3&&State==Mood.Pet;}}
        internal bool DoubleFive {get{return BondLevel>=5&&State==Mood.Five;}}
        internal bool StarParty {get{return BondLevel>=10&&State==Mood.Happy&&afterMeal;}}
        bool afterMeal;
        // Only the active companion speaks for the group. Guests keep their idle moves.
        internal bool QuietGuest {get;set;}
        bool extras=true;
        internal bool Extras {
            get{return extras;}
            set {
                if(extras==value)return;
                extras=value;
                if(!value){
                    surprise=Surprise.None;
                    nearX=nearStrength=0;
                    workSeconds=0;lastWork=-100;
                }
            }
        }
        internal double NearX {get{return nearX;}}
        internal double NearStrength {get{return nearStrength;}}
        double nearX,nearStrength,nearAt;
        internal void Nearby(float x,float y,bool enabled){
            double elapsed=Time-nearAt;
            nearAt=Time;
            if(!enabled||!Extras||Stride!=0||State!=Mood.Idle){
                nearX=nearStrength=0;
                return;
            }
            // Distance in normalized desk coordinates; no cursor positions retained or logged.
            double radius=Math.Sqrt(x*x+(y*1.3)*(y*1.3));
            double proximity=Ease((.68-radius)/.47);
            double k=1-Math.Exp(-12*Math.Min(elapsed,.25));
            nearX+=(Limit(x*3,-1,1)*proximity-nearX)*k;
            nearStrength+=(proximity-nearStrength)*k;
        }
        Surprise surprise;
        double began,length,nextSprint,nextSignature=17,nextRequest=75;
        double lastWork=-100,workSeconds;
        Temper lastNature;
        DateTime currentDate,festiveDay,birthdayDay,nightDay;
        bool isBirthday;
        internal Surprise Event {
            get {
                if(!Extras||Sleeping||Stride!=0||Time>=began+length)return Surprise.None;
                if(State==Mood.Idle||State==Mood.Look&&surprise==Surprise.Signature)return surprise;
                return Surprise.None;
            }
        }
        internal double EventProgress {get{return length>0?Limit((Time-began)/length,0,1):1;}}
        // Called on character/settings changes and once a second, with local time supplied by the UI.
        internal void Context(DateTime now,int level,int joy,bool birthday){
            Hour=now.Hour;
            currentDate=now.Date;
            isBirthday=birthday;
            BondLevel=Math.Max(1,level);Joy=Math.Max(0,Math.Min(100,joy));
            if(lastNature!=Nature){
                lastNature=Nature;
                surprise=Surprise.None;nearX=nearStrength=0;afterMeal=false;
                nextSignature=Time+15*rhythms[(int)lastNature];
                nextRequest=Time+45;
            }
        }
        void ShowEvent(Surprise kind,double durationSeconds,string text){
            surprise=kind;began=Time;length=durationSeconds;
            if(text!=null&&MessageUntil<=Time)Say(text);
        }
        void Working(bool key){
            if(QuietTime||!Extras||QuietGuest||Party)return;
            // Accumulate only close-together activity in memory. No key identity is needed.
            double gap=Time-lastWork;
            if(gap>45)workSeconds=0;
            else if(gap<=5)workSeconds+=gap;
            lastWork=Time;
            if(Stride!=0||Event!=Surprise.None||Time<MessageUntil)return;
            if(workSeconds>=1200){
                workSeconds=0;
                ShowEvent(Surprise.Break,3.7,"我眯一会儿，你也歇歇吧");
            }else if(key&&effort>=7&&Time>=nextSprint){
                nextSprint=Time+60;
                ShowEvent(Surprise.Sprint,2.2,burstLines[(int)Nature]);
            }
        }
        static string Holiday(int monthDay){
            switch(monthDay){
                case 214:return "情人节，送你一颗心";
                case 601:return "儿童节快乐，来玩球吧！";
                case 1001:return "国庆快乐，放松一下吧";
                case 1031:return "不给糖就捣蛋！";
                case 1231:return "明年也要一起玩呀！";
                default:return null;
            }
        }
        void QuietSurprise(){
            if(QuietTime||!Extras||QuietGuest||Event!=Surprise.None||Time<MessageUntil||Time<1||currentDate==DateTime.MinValue)return;
            if(isBirthday&&birthdayDay!=currentDate){
                birthdayDay=festiveDay=currentDate;
                ShowEvent(Surprise.Birthday,4.5,"生日快乐！许个愿吧");
                return;
            }else if(festiveDay!=currentDate){
                festiveDay=currentDate;
                string greeting=Holiday(currentDate.Month*100+currentDate.Day);
                if(greeting!=null){ShowEvent(Surprise.Festival,4.5,greeting);return;}
            }
            if((Hour>=22||Hour<6)&&nightDay!=currentDate&&Time>=45){
                nightDay=currentDate;
                ShowEvent(Surprise.Night,4.2,"夜深了，我陪你慢慢收尾");
            }else if(Joy<35&&Time>=nextRequest&&Time-lastActivity>4){
                nextRequest=Time+240;
                Say(requests[(int)Nature]);
            }
        }
        void Ambient(){
            if(Stride!=0)return;
            QuietSurprise();
            if(Time<nextTrick||Time-lastActivity<=4||Event!=Surprise.None)return;
            int id=(int)Nature;
            bool special=Extras&&Time>=nextSignature&&Joy>=35;
            int roll=random.Next(100);
            Mood trick=roll<habits[id,0]?Mood.Look:roll<habits[id,1]?Mood.Lick:
                       roll<habits[id,2]?Mood.Stretch:Mood.Yawn;
            if((Hour<6||Hour>=22||Weather==1||Joy<35)&&roll>=62)trick=Mood.Yawn;
            if(Weather==2&&roll<30)trick=Mood.Look;
            if(special){
                trick=Mood.Look;nextSignature=Time+(25+random.NextDouble()*17)*rhythms[id];
            }else if(trick==lastTrick)trick=trick==Mood.Look?Mood.Stretch:Mood.Look;
            lastTrick=trick;
            lookSide=random.Next(2)==0?-1:1;
            double durationSeconds=special?2.65:(trick==Mood.Look?2.25:trick==Mood.Lick?2.35:trick==Mood.Stretch?2.8:1.9)*Math.Sqrt(rhythms[id]);
            Enter(trick,durationSeconds);
            if(special)ShowEvent(Surprise.Signature,durationSeconds,null);
        }
    }
}
