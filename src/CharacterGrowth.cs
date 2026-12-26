using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;

namespace Tuanli {
    internal sealed class Wish {
        internal string Title,Line,Until;
        internal int Count,Target;
        internal Pastime Activity;
        internal bool Done {get{return Count>=Target;}}
        internal string Progress {get{return Title+"    "+Count+" / "+Target+" 天";}}
    }
    internal sealed partial class CharacterData {
        internal static readonly string[] Axes={"开心","安心","思念","委屈","好奇","疲倦","信任","期待"};
        static int Meter(int n){return Math.Max(0,Math.Min(100,n));}
        internal int[] Heart(DateTime now){
            if(!Feel)return new int[8];
            var p=Tracking?Diary.On(CharacterMemory.Day(now)):null;
            int mood=MoodAt(now),temper=TemperAt(now),warmth=WarmthAt(now),spark=Intensity(now);
            int trust=Meter(Bond/5+(Tracking&&Diary.Growth?Math.Min(20,Diary.Pages.Count(x=>x.Turns>0)):0));
            int minutes=(int)Math.Min(1440,MinutesSince(now,LastContact));
            int curious=p!=null&&p.Has(Moment.Curious)?33:0;
            int plan=p!=null&&p.Has(Moment.Plan)&&!p.Has(Moment.Solved)?35:0;
            return new[]{
                Meter((Live==null?40:Live.Joy/2)+(mood==1?spark/2:0)+warmth/3-temper/2),
                Meter(32+warmth/2+trust/5+ (mood==5?spark/3:0)-temper/3),
                LastContact<=0||Bond<25?0:Meter(minutes/(Bond>=200?4:8)),
                temper,Meter(20+curious+(mood==4?spark/4:0)+(Persona.Style(this)==3?14:0)),
                Sleepy(now),trust,Meter(12+plan+(mood==4?spark/2:0))};
        }
        internal string HeartLabel(DateTime now){
            if(!Feel)return "";
            var levels=Heart(now);
            string tone=ToneAt(now);
            int strongest=Enumerable.Range(0,8).Where(i=>i!=6).OrderByDescending(i=>levels[i]).First();
            if(levels[strongest]<50||tone.Contains(Axes[strongest]))return tone;
            return tone=="平静"?Axes[strongest]:tone+" · "+Axes[strongest];
        }
        internal Affect LivingFace(DateTime now){
            if(!Feel||!Tracking)return Affect.Neutral;
            var state=Heart(now);
            if(MoodAt(now)==2)return Affect.Plead;
            if(state[3]>=25)return Affect.Sulky;
            if(state[5]>=75)return Affect.Sleepy;
            if(state[7]>=60)return Affect.Surprise;
            if(state[0]>=70)return Affect.Joy;
            if(state[1]>=68)return Affect.Love;
            return Affect.Neutral;
        }
        internal IEnumerable<DiaryPage> Range(DateTime first,DateTime last){
            string from=CharacterMemory.Day(first),until=CharacterMemory.Day(last);
            return Diary.Pages.Where(p=>String.CompareOrdinal(p.Day,from)>=0&&String.CompareOrdinal(p.Day,until)<=0);
        }
        static readonly Moment[] Habits={Moment.Play,Moment.Five,Moment.Pat,Moment.Work,Moment.Music,Moment.Read,Moment.Voice,Moment.Look,Moment.Game,Moment.Coffee};
        static readonly string[] TraitsLearned={"和你玩球","和你击掌","安静地陪伴","陪你专注工作","聊音乐","聊书里的故事","讨论声音","讨论造型与动作","聊游戏","聊咖啡"};
        internal string[] HabitsAt(DateTime now){
            if(!Tracking||!Diary.Growth)return new string[0];
            var recent=Range(now.AddDays(-29),now).ToList();
            return Enumerable.Range(0,Habits.Length).Select(i=>new{Label=TraitsLearned[i],Count=recent.Count(p=>p.Has(Habits[i]))})
                .Where(x=>x.Count>=3).OrderByDescending(x=>x.Count).Take(3).Select(x=>x.Label).ToArray();
        }
        // A tendency is derived from retained days, never written over the user's
        // persona. Forgetting a day also removes its contribution immediately.
        internal int Disposition(DateTime now){
            if(!Tracking||!Diary.Growth||!Feel)return 0;
            string today=CharacterMemory.Day(now);
            int[] counts=new int[3];
            foreach(var p in Diary.Pages){
                if(String.CompareOrdinal(p.Day,today)>0)continue;
                if(p.Has(Moment.Five)||p.Has(Moment.Play)||p.Has(Moment.Happy))counts[0]++;
                if(p.Has(Moment.Pat)||p.Has(Moment.Feed)||p.Has(Moment.Kind))counts[1]++;
                if(p.Has(Moment.Curious)||p.Has(Moment.Read)||p.Has(Moment.Work))counts[2]++;
            }
            int highest=counts.Max();
            return highest<5||counts.Count(x=>x==highest)>1?0:Array.IndexOf(counts,highest)+1;
        }
        internal string DispositionText(DateTime now){
            return new[]{"","越来越爱玩","越来越温柔","越来越好奇"}[Disposition(now)];
        }
        internal string DispositionHint(DateTime now){
            return new[]{"","可以偶尔接个轻松的玩笑，难过时先倾听。","语气慢一点，多接住对方的感受。","偶尔对细节表示好奇，不连续追问。"}[Disposition(now)];
        }
        // Fixed week and preceding evidence keep the target stable as progress accumulates.
        internal Wish Aim(DateTime now){
            if(!Tracking||!Diary.Goals||!OwnLife)return null;
            var start=now.Date.AddDays(-(((int)now.DayOfWeek+6)%7));
            var last=Range(start.AddDays(-7),start.AddDays(-1)).ToList();
            var week=Range(start,now).ToList();
            if(last.Count==0&&week.Count==0)return null;
            int[] weights={last.Count(p=>p.Has(Moment.Play)||p.Has(Moment.Five)),
                last.Count(p=>p.Has(Moment.Pat)||p.Has(Moment.Quiet)||p.Has(Moment.Rest)),
                last.Count(p=>p.Has(Moment.Curious)||p.Has(Moment.Work)||p.Has(Moment.Read))};
            int seed=(start.DayOfYear/7+Persona.Style(this))%3;
            int kind=Enumerable.Range(0,3).Select(i=>(i+seed)%3).OrderByDescending(i=>weights[i]).First();
            var flags=new[]{Moment.Ball,Moment.Cloud,Moment.Sort};
            return new Wish{Title=new[]{"练习接毛线球","收集看云的时光","整理我的小便签"}[kind],
                Line=new[]{"这周我想练练接球。要一起玩球吗？","这周想多看看云，要一起歇一会儿吗？","这周想把便签理一理。今天有什么想记下的小事吗？"}[kind],
                Activity=new[]{Pastime.Ball,Pastime.Watch,Pastime.Tidy}[kind],
                Target=3,Count=Math.Min(3,week.Count(p=>p.Has(flags[kind])||kind==0&&p.Has(Moment.Play))),
                Until=CharacterMemory.Day(start.AddDays(6))};
        }
        internal Pastime Planned(DateTime now){
            var goal=Aim(now);
            if(goal==null||goal.Done||!LinkMotion||Silent(now))return Pastime.None;
            var p=Diary.On(CharacterMemory.Day(now));
            if(p!=null&&(p.Has(ActivityCode(goal.Activity))||goal.Activity==Pastime.Ball&&p.Has(Moment.Play)))return Pastime.None;
            if(goal.Activity==Pastime.Ball&&Live!=null&&Live.Power<43)return Pastime.None;
            return goal.Activity;
        }
        internal static Moment ActivityCode(Pastime item){
            switch(item){
                case Pastime.Ball:return Moment.Ball;
                case Pastime.Nap:return Moment.Rest;
                case Pastime.Watch:return Moment.Cloud;
                case Pastime.Snack:return Moment.Snack;
                case Pastime.Tidy:return Moment.Sort;
                default:return Moment.Count;
            }
        }
        internal string WishLine(DateTime now){
            string today=CharacterMemory.Day(now);
            if(!Feel||!RecallLife||!DesktopReplies||!Invitations||Interval==0||Silent(now)||now.Hour<8||now.Hour>=22||
               Diary.Offered==today||Diary.Dismissed==today||MoodAt(now)==2||TemperAt(now)>=25||Sleepy(now)>65)return null;
            var goal=Aim(now);
            if(goal==null)return null;
            string[] habits=HabitsAt(now);
            string line=goal.Done?null:goal.Line;
            if(habits.Length>0&&(goal.Done||now.DayOfYear%2==0)){
                string pick=habits[now.DayOfYear%habits.Length];
                line=pick=="安静地陪伴"?"我在这里，想安静一会儿也挺好。":pick=="陪你专注工作"?"我在一旁陪你慢慢忙，休息时叫我呀。":
                    pick.StartsWith("和你")?"今天想"+pick+"，要一起吗？":"我最近挺喜欢"+pick+"的。你呢？";
            }
            if(line==null)return null;
            Diary.Offered=today;return Style(line);
        }
        internal void AppendGrowth(StringBuilder sb,ChatOptions options,DateTime now){
            if(!Tracking||!Feel||!UseNotes(options))return;
            if(options.Mode!=ChatMode.Offline&&(Diary.WritingScope==""||Diary.WritingScope!=Opening.Scope(this,options)))return;
            sb.AppendLine("这时的心情　"+HeartLabel(now)+"。轻轻带过，不向对方索取关注。");
            string accent=DispositionHint(now);
            if(accent!="")sb.AppendLine("相处带来的细微变化，不覆盖原人设　"+accent);
            var learned=HabitsAt(now);
            if(learned.Length>0)sb.AppendLine("相处中逐渐喜欢的事情　"+String.Join("、",learned)+"。这是你的习惯，不代表对方有同样喜好。");
            var goal=Aim(now);
            if(goal!=null)sb.AppendLine("你本周自己的小目标　"+goal.Progress+"。只在相关时聊，不要求对方参与。");
            if(RecallLife){
                var last=Range(now.AddDays(-7),now.AddDays(-1)).OrderByDescending(p=>p.Day).FirstOrDefault(p=>p.Bits!=0);
                if(last!=null)sb.AppendLine("上次的片段（"+last.Day+"）　"+String.Join("、",last.Events().Reverse().Take(3))+"。不要补写细节，也不要主动追问。");
            }
        }
    }
}
