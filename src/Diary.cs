using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Tuanli {
    // Only fixed event codes are captured. Free text stays inside the journal
    // editor and is never re-used as evidence, a goal or a model prompt.
    internal enum Moment { Talk, Pat, Feed, Five, Play, Joke, Kind, Rest, Cloud, Ball, Sort, Snack,
        Curious, Plan, Happy, Quiet, Solved, Voice, Look, Work, Read, Music, Coffee, Game, Interview, Exam, Study, DayOff, Count }
    internal sealed class DiaryPage {
        public string Day="",Text="",Mood="",Origin="";
        public int Bits,Turns;
        internal DiaryPage Copy(){return (DiaryPage)MemberwiseClone();}
        internal bool Has(Moment m){return (Bits&(1<<(int)m))!=0;}
        internal void Mark(Moment m){Bits|=1<<(int)m;}
        internal static readonly string[] Facts={
            "我们聊过天","我被摸了摸头","我收到了投喂","我们击了掌","我们一起玩了球","我被逗了一下","听到了暖心的话",
            "我打了个盹","我看了一会儿云","我玩了一会儿毛线球","我整理了便签","我给自己找了点心",
            "聊到了好奇的事","聊到了以后的打算","聊到了开心的事","我想安静陪一会儿","有件事可以放下了",
            "聊到了声音","聊到了造型或动作","聊到了工作","聊到了阅读","聊到了音乐","聊到了咖啡","聊到了游戏",
            "说起了面试","说起了考试","聊到了学习","说起了休息的打算"
        };
        internal IEnumerable<string> Events(){
            for(int i=0;i<Facts.Length;i++)if(Has((Moment)i))yield return Facts[i];
        }
        internal string Summary {get{return String.Join("、",Events());}}
        internal string Lead(){
            var parts=Events().ToList();
            if(parts.Count>1)parts.Remove("我们聊过天");
            if(parts.Count>1)parts.Remove("聊到了好奇的事");
            if(parts.Count==0)return "";
            var first=parts.First();var last=parts.Last();
            var select=parts.Count>3?new[]{first,parts[1],last}:parts.ToArray();
            return String.Join("。",select)+"。";
        }
        internal bool Valid(){
            return Day!=""&&Memo.DateOk(Day)&&Text!=null&&Text.Length<=480&&Origin!=null&&Origin.Length<=20&&
                Mood!=null&&Mood.Length<=40&&Turns>=0&&Turns<=9999&&Bits>=0&&Bits<(1<<(int)Moment.Count);
        }
    }

    internal sealed class DiaryBook {
        public bool Enabled=true,Growth=true,Goals=true;
        public int Hour=22;
        public string WritingScope="",Attempt="",Skip="",Offered="",Dismissed="";
        public List<DiaryPage> Pages=new List<DiaryPage>();
        internal const int Limit=730;
        internal DiaryBook Copy(){
            var result=(DiaryBook)MemberwiseClone();
            result.Pages=Pages.Select(x=>x.Copy()).ToList();return result;
        }
        internal void Validate(){
            if(Pages==null||Pages.Count>Limit||Pages.Any(p=>p==null||!p.Valid())||
               Pages.Select(p=>p.Day).Distinct().Count()!=Pages.Count||Hour<18||Hour>23||
               WritingScope==null||WritingScope!=""&&!Regex.IsMatch(WritingScope,@"\A[0-9a-f]{64}\z")||
               !new[]{Attempt,Skip,Offered,Dismissed}.All(Memo.DateOk))
                throw new InvalidDataException("请检查日记日期、字数和写作时间。");
        }
        internal DiaryPage On(string day){return Pages.FirstOrDefault(p=>p.Day==day);}
        internal DiaryPage Page(string day){
            var p=On(day);
            if(p!=null)return p;
            if(Pages.Count>=Limit)return null;
            p=new DiaryPage{Day=day};Pages.Add(p);return p;
        }
        internal void Delete(string day,DateTime now){
            Pages.RemoveAll(p=>p.Day==day);
            if(day==CharacterMemory.Day(now))Skip=day;
        }
        internal DiaryPage Due(DateTime now){
            string day=CharacterMemory.Day(now);
            return !Enabled?null:Pages.Where(p=>p.Text==""&&p.Bits!=0&&p.Day!=Skip&&
                (String.CompareOrdinal(p.Day,day)<0||p.Day==day&&now.Hour>=Hour))
                .OrderByDescending(p=>p.Day).FirstOrDefault();
        }
        internal static string Local(CharacterData c,DiaryPage p){
            if(p.Bits==0)return "";
            int seed=DateTime.ParseExact(p.Day,"yyyy-MM-dd",CultureInfo.InvariantCulture).DayOfYear%3;
            string start=Persona.Style(c)==2?"好吧，今天有件事值得记一笔。":Persona.Style(c)==3?"今天的小收藏！":
                new[]{"今天想记住这个瞬间。","翻到新的一页，想留几句话。","今天这一页，想从一件小事写起。"}[seed];
            string focus=p.Has(Moment.Quiet)?"有时候，安静地陪着就很好。":
                p.Has(Moment.Solved)?"想到这里，就轻松了一点。":
                p.Has(Moment.Pat)?"头顶那一点暖意，我想多留一会儿。":
                p.Has(Moment.Five)?"啪的一声，心里也跟着亮了一下。":
                p.Has(Moment.Play)?"我还想再接一次球，下一回试试换只手。":
                p.Has(Moment.Cloud)?"云慢慢飘过去，感觉时间也慢下来了。":
                p.Has(Moment.Voice)?"不知道下一句晚安，轻一点说会不会更好听？":
                p.Has(Moment.Plan)?"不急着知道答案，给明天留一点期待吧。":
                p.Has(Moment.Sort)?"把小事一件一件排好，心也跟着静了下来。":
                p.Has(Moment.Music)?"不知道哪首歌最适合今天呢？":
                p.Has(Moment.Feed)||p.Has(Moment.Snack)?"一点点好吃的，就能让普通的一天变甜。":
                p.Has(Moment.Rest)?"醒来时，想慢慢伸一个懒腰。":
                p.Has(Moment.Curious)?"还有好多想弄明白的事，留一点给下次吧。":"把这个小片段放在这里，以后翻到它，也许会笑起来。";
            if(p.Has(Moment.Quiet)&&p.Has(Moment.Pat))focus="这一会儿有只手轻轻落在头顶，我也想陪对方安静坐一会儿。";
            else if(p.Has(Moment.Pat)&&p.Has(Moment.Voice))focus="要是能把被摸头时那点暖意放进声音里就好了。";
            else if(p.Has(Moment.Voice)&&p.Has(Moment.Look))focus="我在想，什么样的声音最配现在的我呢？";
            else if(!p.Has(Moment.Quiet)&&p.Has(Moment.Plan)&&!p.Has(Moment.Solved)&&(p.Has(Moment.Exam)||p.Has(Moment.Interview)))
                focus="结果还不知道。下次有机会，想听听后来的故事。";
            var style=c.Copy();style.Length=0;
            return style.Style(start+"\r\n\r\n"+p.Lead()+"\r\n"+focus);
        }
        internal string Export(string name){
            var b=new StringBuilder("# "+name+" · 心情日记\r\n");
            foreach(var p in Pages.OrderBy(p=>p.Day)){
                b.AppendLine().AppendLine("## "+p.Day+"  "+p.Mood).AppendLine();
                if(p.Text!="")b.AppendLine(p.Text);
                if(p.Bits!=0)b.AppendLine().AppendLine("当天片段　"+p.Summary);
            }
            return b.ToString();
        }
    }

    internal sealed partial class CharacterData {
        public DiaryBook Diary=new DiaryBook();
        internal bool Tracking {get{return Remember&&Diary.Enabled;}}
        internal void MarkMoment(Moment m,DateTime now){
            if(!Tracking||m==Moment.Count)return;
            string day=CharacterMemory.Day(now);
            if(day==Diary.Skip)return;
            var p=Diary.Page(day);if(p==null)return;
            p.Mark(m);
            if(m==Moment.Talk)p.Turns=Math.Min(9999,p.Turns+1);
            if(p.Text=="")p.Mood=Feel?HeartLabel(now):"";
        }
        internal void JournalChat(string text,DateTime now){
            if(!Tracking)return;
            if(Resolved(text)){Diary.Dismissed=CharacterMemory.Day(now);return;}
            if(Regex.IsMatch(text,@"不要记|别记|不要保存|别保存|不要提|别提|不写日记|秘密|隐私|私密|仅本机|密码|密钥|令牌|验证码|api.?key|https?://|\d{7,}",RegexOptions.IgnoreCase)||
               Notes.Any(x=>x.Private&&text.Contains(x.Text)))return;
            MarkMoment(Moment.Talk,now);
            var p=Diary.On(CharacterMemory.Day(now));if(p==null)return;
            var cue=Persona.Match(text,Name,true);
            if(cue==Cue.Praise||Reassuring(text))p.Mark(Moment.Kind);
            if(text.Length<=100){
                if(Regex.IsMatch(text,"[?？]|为什么|怎么做|好奇"))p.Mark(Moment.Curious);
                if(Regex.IsMatch(text,"语音|音色|声音|朗读"))p.Mark(Moment.Voice);
                if(Regex.IsMatch(text,"造型|裙子|发型|装扮|走路|步态"))p.Mark(Moment.Look);
                if(Regex.IsMatch(text,"工作|加班|开会|项目|代码|开发"))p.Mark(Moment.Work);
                if(Regex.IsMatch(text,"读书|看书|小说|阅读"))p.Mark(Moment.Read);
                if(Regex.IsMatch(text,"唱歌|听歌|音乐|歌曲"))p.Mark(Moment.Music);
                if(Regex.IsMatch(text,"咖啡|美式|拿铁"))p.Mark(Moment.Coffee);
                if(Regex.IsMatch(text,"游戏|打游戏"))p.Mark(Moment.Game);
                if(text.Contains("面试"))p.Mark(Moment.Interview);
                if(text.Contains("考试"))p.Mark(Moment.Exam);
                if(Regex.IsMatch(text,"学习|复习|上课|作业"))p.Mark(Moment.Study);
                if(Regex.IsMatch(text,"放假|想休息|准备休息"))p.Mark(Moment.DayOff);
                if(Regex.IsMatch(text,"^我.*(完成了|通过了|成功了)")&&!Regex.IsMatch(text,"[?？]|没|不|如果|假如"))p.Mark(Moment.Solved);
                if(Feel)switch(Sense(text)){
                    case 1:p.Mark(Moment.Happy);break;
                    case 2:p.Mark(Moment.Quiet);break;
                    case 4:p.Mark(Moment.Plan);break;
                }
            }
            if(Feel&&p.Text=="")p.Mood=HeartLabel(now);
        }
    }
}
