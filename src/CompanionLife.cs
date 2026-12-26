using System;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;

namespace Tuanli {
    // Only the encrypted character record contains these fields. Profile exports
    // and AI prompts never serialize this object.
    internal sealed partial class CharacterData {
        public bool OwnLife=true,NextDayCare=true;
        public int LifeRate=1,OpeningLimit=3,OpeningsUsed=0;
        public string OpeningScope="",OpeningDay="";
        public long LastOpening,TopicClosedAt,LastContact,EmotionAt,ConcernAt,CheckedAt;
        public int Irritation,Comfort,Concern;
        public long[] ActivityTimes=new long[0];
        public int[] ActivityIds=new int[0];
        internal void CheckLife(){
            if(LifeRate<0||LifeRate>2||(OpeningLimit!=1&&OpeningLimit!=3&&OpeningLimit!=6)||
               OpeningsUsed<0||OpeningsUsed>6||OpeningScope==null||(OpeningScope.Length!=0&&OpeningScope.Length!=64)||
               !Memo.DateOk(OpeningDay)||Concern<0||Concern>3||Irritation<0||Irritation>100||Comfort<0||Comfort>100||
               ActivityTimes==null||ActivityIds==null||ActivityTimes.Length!=ActivityIds.Length||ActivityIds.Length>6||
               ActivityIds.Any(x=>x<1||x>5)||new[]{LastOpening,TopicClosedAt,LastContact,EmotionAt,ConcernAt,CheckedAt}.Concat(ActivityTimes).Any(t=>t<0||t>DateTime.MaxValue.Ticks))
                throw new InvalidDataException("请检查伙伴的陪伴设置和活动记录。");
        }
        internal static double MinutesSince(DateTime now,long ticks){
            return ticks<=0||ticks>now.Ticks?Double.PositiveInfinity:(now.Ticks-ticks)/(double)TimeSpan.TicksPerMinute;
        }
        internal int Intensity(DateTime now){
            if(!Feel||MoodAt(now)==0)return 0;
            return (int)Math.Round(100*Math.Max(0,1-MinutesSince(now,FeltAt)/FeelingMinutes));
        }
        internal int TemperAt(DateTime now){
            if(!Feel)return 0;
            return (int)Math.Round(Irritation*Math.Max(0,1-MinutesSince(now,EmotionAt)/FeelingMinutes));
        }
        internal int WarmthAt(DateTime now){
            if(!Feel)return 0;
            return (int)Math.Round(Comfort*Math.Max(0,1-MinutesSince(now,EmotionAt)/(FeelingMinutes*1.6)));
        }
        internal bool Missing(DateTime now){
            if(!Feel||LastContact==0||Bond<25||LastContact>now.Ticks)return false;
            return MinutesSince(now,LastContact)>=(Bond>=200?180:360);
        }
        internal string ToneAt(DateTime now){
            if(!Feel)return "平静";
            if(MoodAt(now)==2)return "想陪陪你";
            int pressure=TemperAt(now);
            if(pressure>=65)return "有点生气";
            if(pressure>=25)return "还在闹别扭";
            if(pressure>=7)return "慢慢消气";
            if(Missing(now))return "有点想你";
            if(WarmthAt(now)>52)return "安心又开心";
            return Feelings[MoodAt(now)];
        }
        internal void ChangeEmotion(DateTime now,int friction,int reassurance){
            if(!Feel)return;
            int temper=TemperAt(now),warmth=WarmthAt(now);
            Irritation=Math.Min(100,Math.Max(0,temper+friction-reassurance));
            Comfort=Math.Min(100,Math.Max(0,warmth+reassurance-friction));
            EmotionAt=LastContact=now.Ticks;
            if(reassurance>=35&&temper>0){Feeling=1;FeltAt=now.Ticks;}
        }
        internal static bool Reassuring(string input){
            return Regex.IsMatch(input.Trim(),@"^(?:好啦|好啦好啦|别生气了?|对不起|我错了|不逗你了|哄哄你|抱抱你|摸摸头|抱抱|给你抱抱)[嘛呀啦哦吧啊了！!，。~～ ]*$");
        }
        internal void Listen(string input,DateTime now){
            string s=input.Trim();
            if(Resolved(s)){
                ForgetConcern();
                if(OpeningScope!="")TopicClosedAt=now.Ticks;
                if(Feel){
                    LastContact=now.Ticks;
                    if(MoodAt(now)==2){Feeling=0;FeltAt=0;}
                }
                return;
            }
            if(!Feel)return;
            var cue=Persona.Match(s,Name,true);
            bool sorry=Reassuring(s);
            int friction=cue==Cue.Tease?(Persona.Style(this)==2?48:34):cue==Cue.Poke?24:0;
            int warmth=sorry?72:cue==Cue.Praise||cue==Cue.Pat?34:cue==Cue.Feed?22:0;
            if(friction!=0||warmth!=0)ChangeEmotion(now,friction,warmth);
            else LastContact=now.Ticks;
            if(!Remember||!RecallLife||!NextDayCare){ForgetConcern();return;}
            // Track a category only for a direct, short statement. Avoid quoted
            // conversations, private notes, questions and inferred personal details.
            if(s.Length>36||Regex.IsMatch(s,"隐私|私密|秘密|别记|不要记|不想说|不想聊|别问|[？?「」“”]"))return;
            if(cue==Cue.Comfort||Regex.IsMatch(s,@"^我(?:今天|最近|这几天)?(?:有点|感觉|觉得|真的|特别|好|很|太)?(?:累|难过|伤心|紧张|焦虑|沮丧|失落|不开心|压力大|心情不好)[了啊呀！!。… ]*$")){
                Concern=Regex.IsMatch(s,"紧张|焦虑|压力")?2:Regex.IsMatch(s,"累")?3:1;
                ConcernAt=now.Ticks;
            }
        }
        internal static bool Resolved(string input){
            return Regex.IsMatch(input.Trim(),@"^(?:我|我已经|现在|我现在|今天|我今天)?(?:好多了|没事了|已经好了|心情好多了|不难过了|不紧张了|不累了|别再问了|别问了|不用再问了|不要再问了|不想聊这个|不想聊了|不用关心了)[，。！!~～ ]*$");
        }
        internal void ForgetConcern(){ConcernAt=0;Concern=0;}
        internal bool ConcernDue(DateTime now){
            return NextDayCare&&Remember&&RecallLife&&Feel&&Interval>0&&Concern>0&&ConcernAt>0&&
                now.Hour>=8&&now.Hour<22&&!Silent(now)&&
                (now.Date-new DateTime(ConcernAt).Date).Days==1&&
                (CheckedAt==0||new DateTime(CheckedAt).Date<now.Date);
        }
        internal string CheckInLine(DateTime now){
            if(!ConcernDue(now))return null;
            string line=new[]{"","今天心情好一点了吗？想说的话，我在听。","今天有没有放松一点？我们也可以一起安静待着。","今天休息得怎么样？忙的时候也给自己留一点时间吧。"}[Concern];
            if(Persona.Style(this)==2)line="我就来看看你。"+line;
            string address=AddressNow(now);
            return Style((address==""?"":address+"，")+line);
        }
        internal void AppendLife(System.Text.StringBuilder sb,DateTime now){
            if(!Feel)return;
            sb.AppendLine("当前感受　"+ToneAt(now)+"。"+(Intensity(now)<25&&TemperAt(now)<25?"情绪已平稳，自然延续话题。":"前面的互动仍有影响。"));
            if(TemperAt(now)>=25)sb.AppendLine("可短暂表现一点小别扭，接受安慰后缓和。不要指责或惩罚用户。");
            sb.AppendLine(Bond<25?"初次相处，给对方留空间。":Bond<100?"熟悉起来了，偶尔邀请对方一起玩。":
                Bond<200?"像朋友一样随意说话。":"有默契，可以自然地接续熟悉的话题，不催促回应。");
        }
        internal int TalkDelay(){
            if(Interval==0)return 0;
            if(!Feel)return Interval;
            // The user's selected frequency is the shortest normal interval.
            double distance=Bond<25?1.28:Bond<100?1.16:Bond<200?1.08:1;
            return (int)Math.Round(Interval*distance*(Persona.Style(this)==4?1.15:1));
        }
        internal void RecordActivity(Pastime id,DateTime now){
            MarkMoment(ActivityCode(id),now);
            ActivityTimes=new[]{now.Ticks}.Concat(ActivityTimes).Take(6).ToArray();
            ActivityIds=new[]{(int)id}.Concat(ActivityIds).Take(6).ToArray();
        }
        internal int LifeDelay {get{return new[]{300,165,90}[LifeRate];}}
        internal Pastime ChooseActivity(DateTime now,int turn){
            var live=Live??new Care();
            if(live.Power<25)return Pastime.Nap;
            if(live.Food<35)return Pastime.Snack;
            if(live.Joy<42&&live.Power>=43)return Pastime.Ball;
            if(TemperAt(now)>=45||MoodAt(now)==2)return Pastime.Watch;
            var planned=Planned(now);
            if(planned!=Pastime.None)return planned;
            int tendency=Disposition(now);
            if(tendency>0&&turn%3==1){
                var preference=new[]{Pastime.None,Pastime.Ball,Pastime.Watch,Pastime.Tidy}[tendency];
                if((preference!=Pastime.Ball||live.Power>=43)&&(ActivityIds.Length==0||ActivityIds[0]!=(int)preference))
                    return preference;
            }
            int style=Persona.Style(this);
            var choices=style==1?new[]{Pastime.Watch,Pastime.Tidy,Pastime.Ball,Pastime.Watch}:
                style==2?new[]{Pastime.Tidy,Pastime.Ball,Pastime.Watch,Pastime.Tidy}:
                style==3?new[]{Pastime.Ball,Pastime.Watch,Pastime.Ball,Pastime.Tidy}:
                new[]{Pastime.Watch,Pastime.Tidy,Pastime.Watch,Pastime.Ball};
            for(int i=0;i<choices.Length;i++){
                var id=choices[(turn+i)%choices.Length];
                if(id==Pastime.Ball&&live.Power<43)continue;
                if(ActivityIds.Length==0||(int)id!=ActivityIds[0])return id;
            }
            return Pastime.Watch;
        }
    }
    internal sealed partial class Character {
        internal string FollowUp(DateTime now){
            if(Unreadable)return null;
            string text=Data.CheckInLine(now);
            if(text==null)return null;
            var next=Data.Copy();next.CheckedAt=now.Ticks;next.ForgetConcern();
            return TryUpdate(next)?text:null;
        }
        internal void ClearCare(){
            if(Unreadable||Data.Concern==0&&Data.CheckedAt==0)return;
            var next=Data.Copy();next.ForgetConcern();next.CheckedAt=0;TryUpdate(next);
        }
    }
}
