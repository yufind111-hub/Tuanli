using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Tuanli {
    internal sealed class Routine {
        public int Minute=0,Mode=0;
        public string Name="";
        public bool Quiet=false;
        internal static readonly string[] Modes={"伸懒腰","陪伴打字","趴着休息","专注静坐","玩耍","轻声陪伴","睡眠"};
        internal Routine Copy(){return (Routine)MemberwiseClone();}
        internal static Routine[] Standard(){
            int[] hours={7,9,12,14,18,20,23};
            string[] names={"晨起","上午工作","午休","下午专注","放松","夜间陪伴","就寝"};
            return Enumerable.Range(0,7).Select(i=>new Routine{Minute=hours[i]*60,Name=names[i],Mode=i,Quiet=i==2||i==3||i==6}).ToArray();
        }
    }
    internal sealed partial class CharacterData {
        public string Values="真诚、有自己的想法，尊重对方的选择。",Likes="",Relation="从初识到熟悉，慢慢变得亲近。";
        public string Rules="一句到三句，不复述问题，不连续追问。",Forbidden="作为一个AI、很高兴为您服务",CloseAddress="";
        public int Length=0;
        public bool Suggest=true,UseClock=true,Feel=true,LinkMotion=true,RecallLife=true;
        public Routine[] Clock=Routine.Standard();
        public int FeelingMinutes=45,NicknameBond=100;
        public string[] Responses=StandardResponses();
        internal static string[] StandardResponses(){
            return new[]{"简短、自然地聊，不刻意找话题。","语调轻快，和对方一起庆祝。","先听对方说，给一点安慰，别急着提建议。","含蓄一点，不反复撒娇。","记得鼓励对方，不给压力。","语速放缓，用轻松的短句。","轻声说晚安，不催促对方。"};
        }
        internal static readonly int[] Durations={15,30,45,60,120},Thresholds={25,100,200,450};
        public int Hearts=0,Feeling=0,Chats=0;
        public long FeltAt=0,LastHeart=0;
        public string FirstDay="",LastStory="";
        internal Care Live;
        internal static readonly string[] Feelings={"平静","欢喜","想陪陪你","有点害羞","期待","放松"};
        internal static readonly int[] Caps={0,30,50,80,120,200};
        internal void CheckRules(){
            if(Array.IndexOf(Durations,FeelingMinutes)<0||Array.IndexOf(Thresholds,NicknameBond)<0||Responses==null||
                Responses.Length!=7||Responses.Any(s=>s==null||s.Length>100||s.Any(Char.IsControl)))
                throw new InvalidDataException("请检查情绪规则和持续时间。");
            if(Array.IndexOf(Caps,Length)<0||Clock==null||Clock.Length!=7||Hearts<0||Hearts>9999||Chats<0||
                Feeling<0||Feeling>=Feelings.Length||!Memo.DateOk(FirstDay)||!Memo.DateOk(LastStory)||
                FeltAt<0||FeltAt>DateTime.MaxValue.Ticks||LastHeart<0||LastHeart>DateTime.MaxValue.Ticks)
                throw new InvalidDataException("请检查状态和作息。");
            string[] texts={Values,Likes,Relation,Rules,Forbidden,CloseAddress};
            int[] max={180,160,160,240,180,24};
            for(int i=0;i<texts.Length;i++)
                if(texts[i]==null||texts[i].Length>max[i]||Regex.IsMatch(texts[i],@"[\x00-\x08\x0b\x0c\x0e-\x1f]"))
                    throw new InvalidDataException("人设或语言规则含有无效字符。");
            foreach(var slot in Clock)
                if(slot==null||slot.Minute<0||slot.Minute>1439||slot.Mode<0||slot.Mode>=Routine.Modes.Length||
                    String.IsNullOrWhiteSpace(slot.Name)||slot.Name.Length>12||slot.Name.Any(Char.IsControl))
                    throw new InvalidDataException("每段作息都需要名称、时间和动作。");
            if(Clock.Select(x=>x.Minute).Distinct().Count()!=Clock.Length)throw new InvalidDataException("不同作息不能从同一分钟开始。");
        }
        internal Routine At(DateTime now){
            if(!UseClock)return null;
            int minute=now.Hour*60+now.Minute;
            Routine best=null;int gap=1441;
            foreach(var x in Clock){
                int elapsed=(minute-x.Minute+1440)%1440;
                if(elapsed<gap){best=x;gap=elapsed;}
            }
            return best;
        }
        internal bool Silent(DateTime now){
            var slot=At(now);return slot!=null&&slot.Quiet;
        }
        internal int MoodAt(DateTime now){
            return Feel&&now.Ticks>=FeltAt&&now.Ticks-FeltAt<=TimeSpan.FromMinutes(FeelingMinutes).Ticks?Feeling:0;
        }
        internal bool OwnBond;
        internal int Bond {get{return Hearts+(Live==null||OwnBond?0:Live.Bond);}}
        internal string Stage {get{return Bond>=450?"心有灵犀":Bond>=200?"默契拍档":Bond>=100?"好朋友":Bond>=25?"渐渐熟悉":"初相识";}}
        internal string AddressNow(DateTime now){
            return Feel&&CloseAddress!=""&&(MoodAt(now)==1||Bond>=NicknameBond)?CloseAddress:Address;
        }
        internal int Sleepy(DateTime now){
            var slot=At(now);
            return Math.Min(100,(Live==null?10:100-Live.Power)+(slot==null?0:slot.Mode==6?80:slot.Mode==2?35:0));
        }
        internal int Playful(DateTime now){
            int joy=Live==null?85:Live.Joy;
            return Math.Min(100,Math.Max(0,110-joy+(MoodAt(now)==1?20:0)-Sleepy(now)/2));
        }
        internal void Experience(int mood,DateTime now,bool chat){
            if(!Feel)return;
            if(FirstDay=="")FirstDay=CharacterMemory.Day(now);
            if(chat&&Chats<int.MaxValue)Chats++;
            if(mood>0){Feeling=mood;FeltAt=now.Ticks;}
            if(LastHeart==0||now.Ticks-LastHeart>=TimeSpan.FromMinutes(2).Ticks||LastHeart>now.Ticks){
                Hearts=Math.Min(9999,Hearts+(chat?1:2));LastHeart=now.Ticks;
            }
        }
        internal static int Sense(string s){
            if(Regex.IsMatch(s,"难过|好累|伤心|紧张|失落|委屈|焦虑|不开心|失败|没有通过|没通过|糟糕"))return 2;
            if(Regex.IsMatch(s,"好可爱|喜欢你|夸夸你|抱抱|摸摸"))return 3;
            if(Regex.IsMatch(s,"开心|成功|通过了|太棒|录取|做到了|哈哈|击掌|跳舞|完成了"))return 1;
            if(Regex.IsMatch(s,"晚安|休息|睡觉"))return 5;
            if(Regex.IsMatch(s,"明天|下周|期待|计划"))return 4;
            return 0;
        }
        internal void AppendRules(StringBuilder sb,DateTime now){
            sb.AppendLine("人格底色　"+Values+" "+Likes+" "+Relation);
            var period=At(now);
            if(period!=null)sb.AppendLine("此刻是"+period.Name+"，状态为"+Routine.Modes[period.Mode]+(period.Quiet?"。用户先开口时简短回应。":"。"));
            if(Feel){
                sb.AppendLine("相处阶段　"+Stage+"。你的心情是"+Feelings[MoodAt(now)]+"。结合情绪自然回应，无需播报状态。");
                AppendLife(sb,now);
                int reaction=MoodAt(now);
                if(reaction==0&&Sleepy(now)>65)reaction=6;
                if(Responses[reaction]!="")sb.AppendLine("此时的表达方式　"+Responses[reaction]);
                if(Live!=null)sb.AppendLine("身体感觉　"+(Sleepy(now)>65?"有些困":Playful(now)>60?"想玩":Live.Food<30?"有点饿":"很自在"));
            }
            sb.AppendLine("语言铁律　"+Rules);
            if(Length>0)sb.AppendLine("整条回复不超过"+Length+"字。");
            if(Forbidden.Length>0)sb.AppendLine("避免以下字词　"+Forbidden);
        }
        internal string Style(string s){
            if(String.IsNullOrEmpty(s))return s;
            var words=Regex.Split(Forbidden,@"[、，,；;\r\n|]+").Select(x=>x.Trim()).Where(x=>x.Length>0)
                .OrderByDescending(x=>x.Length).ToArray();
            if(words.Length>0){
                foreach(string word in words)s=Regex.Replace(s,Regex.Escape(word),"",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
                s=s.TrimStart('，',',','、',' ','！','!',':','：','。').Trim();
            }
            if(s.Length==0)s="…";
            if(Length>0)s=Short(s,Length);
            return s;
        }
        internal string LifeLine(DateTime now,int sequence,string fallback){
            var period=At(now);
            if(Interval==0||Silent(now))return null;
            if(Feel&&MoodAt(now)==2&&sequence%2==0)return "我在呢，慢慢来就好";
            if(Feel&&MoodAt(now)==1&&sequence%3==0)return "想跟你再击个掌！";
            if(Remember&&RecallLife&&sequence%4==1&&LastStory!=CharacterMemory.Day(now)){
                var list=Notes.Where(m=>m.Active(now)&&!m.Private&&m.Clarity(now)>=50&&m.Day==""&&
                    (m.Kind==2||m.Kind==3||m.Kind==1)).ToList();
                if(list.Count>0){
                    var m=list[(now.DayOfYear+sequence)%list.Count];
                    LastStory=CharacterMemory.Day(now);
                    string subject=Regex.Replace(m.Text,@"^我(?!们)","你");
                    return "还记得"+subject;
                }
            }
            if(Feel&&Sleepy(now)>75)return "眼睛要睁不开啦";
            if(Feel&&Playful(now)>65)return "要不要一起玩会儿？";
            if(Feel&&Bond>=100&&sequence%4==2)return AddressNow(now)==""?"老搭档，默契还在呢":AddressNow(now)+"，今天也很合拍";
            if(period!=null&&sequence%2==0)return new[]{"早呀，伸个懒腰","键盘分我一小块吧","一起歇一会儿","我在旁边安静陪你","来，接住我的好运","今晚想听个故事吗","晚安，好梦"}[period.Mode];
            return fallback;
        }
    }
    internal sealed partial class Character {
        internal bool TryUpdate(CharacterData next){
            if(Unreadable)return false;
            try{Save(next);return true;}catch(Exception){return false;}
        }
        internal void Observe(string input,DateTime now){
            if(Unreadable)return;
            var c=Data.Copy();
            bool seen=CharacterMemory.Refresh(c,input,now);
            c.Experience(Persona.Feeling(Persona.Match(input,c.Name,false),CharacterData.Sense(input)),now,true);
            c.Listen(input,now);
            if(seen||c.Feel||c.TopicClosedAt!=Data.TopicClosedAt||c.Concern!=Data.Concern)TryUpdate(c);
        }
    }
}
