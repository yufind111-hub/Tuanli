using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Tuanli {
    internal static partial class CharacterMemory {
        internal static string Day(DateTime day){return day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
        internal static string DateMention(string s,DateTime now){
            DateTime today=now.Date;
            var date=Regex.Match(s,@"(?:(20\d\d)[年/-])?(\d{1,2})[月/-](\d{1,2})[日号]?");
            if(date.Success){
                int year=date.Groups[1].Success?int.Parse(date.Groups[1].Value):today.Year;
                int month=int.Parse(date.Groups[2].Value),d=int.Parse(date.Groups[3].Value);
                if(month<1||month>12||d<1||d>DateTime.DaysInMonth(year,month))return "";
                var target=new DateTime(year,month,d);
                if(!date.Groups[1].Success&&target<today)target=target.AddYears(1);
                return Day(target);
            }
            if(s.Contains("后天"))return Day(today.AddDays(2));
            if(s.Contains("明天"))return Day(today.AddDays(1));
            if(s.Contains("今天"))return Day(today);
            var week=Regex.Match(s,@"(下|本|这)?(?:星期|周|礼拜)([一二三四五六日天])");
            if(!week.Success)return "";
            int weekday=((int)today.DayOfWeek+6)%7;
            int offset=Math.Min(6,"一二三四五六日天".IndexOf(week.Groups[2].Value))-weekday;
            if(week.Groups[1].Value=="下"||offset<0&&week.Groups[1].Value=="")offset+=7;
            return Day(today.AddDays(offset));
        }
        static int Score(string text,string input){
            int score=0;
            for(int i=1;i<input.Length;i++)if(text.IndexOf(input.Substring(i-1,2),StringComparison.OrdinalIgnoreCase)>=0)score++;
            return score;
        }
        internal static IEnumerable<Memo> Match(List<Memo> notes,string input,DateTime now){
            string today=Day(now);
            return notes.Where(m=>m.Active(now)).Reverse().Select(m=>new{Note=m,
                Rank=Score(m.Text,input)+(m.Text.StartsWith("我叫")||m.Text.StartsWith("叫我")?2:0)+
                    (m.Day==today&&Regex.IsMatch(input,"今天|提醒|安排|计划|事情")?3:0)})
                .Where(x=>x.Rank>0).OrderByDescending(x=>x.Rank*15+x.Note.Weight*3+x.Note.Clarity(now)/10+(x.Note.Pin?12:0)).Select(x=>x.Note);
        }
        // One hop only. Build links from the caller's already permission-filtered
        // set. Never revive superseded, private or faded cards through a link.
        internal static IEnumerable<Memo> Neighbors(List<Memo> notes,Memo seed,DateTime now){
            if(seed.Private||seed.Clarity(now)<50)yield break;
            var terms=Terms(seed.Text);
            foreach(var other in notes.Where(m=>m!=seed&&!m.Private&&m.Clarity(now)>=50)
                .Select(m=>new{Item=m,Common=Terms(m.Text).Intersect(terms).Count()})
                .Where(pair=>pair.Common>0).OrderByDescending(x=>x.Common).ThenByDescending(x=>x.Item.Weight))
                yield return other.Item;
        }
        static HashSet<string> Terms(string text){
            var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var word in Regex.Split(text,@"我们|我和你|一起|喜欢|讨厌|偏爱|最爱|今天|明天|昨天|第一次|[我你他她的要去在和了喝吃做会是有很不、，。！\s\d]")){
                for(int i=1;i<word.Length;i++)result.Add(word.Substring(i-1,2));
            }
            return result;
        }
        internal static IEnumerable<Memo> Related(List<Memo> notes,string input,DateTime now){
            var direct=Match(notes,input,now).Take(3).ToList();
            foreach(var m in direct)yield return m;
            if(direct.Count==0||direct.Count>=3||direct[0].Kind==0||direct[0].Private)yield break;
            var next=Neighbors(notes,direct[0],now).FirstOrDefault(m=>!direct.Contains(m)&&m.Kind!=0);
            if(next!=null)yield return next;
        }
        static string Recall(CharacterData data,string topic,DateTime now){
            IEnumerable<Memo> found=data.Notes.Where(m=>m.Active(now));
            if(topic=="我叫")found=found.Where(m=>Regex.IsMatch(m.Text,@"^(?:我叫|我的名字|我的昵称|叫我|请叫我)"));
            else if(topic.Length!=0)found=found.Where(m=>m.Text.IndexOf(topic,StringComparison.OrdinalIgnoreCase)>=0);
            var lines=found.Reverse().Take(4).Select(m=>m.Description).ToArray();
            if(lines.Length==0)return "我的记忆里还没有这一条。你可以说「记住我喜欢乌龙茶」。";
            return "我记得这些。\n"+String.Join("\n",lines.Select(x=>"· "+x))+
                (found.Count()>4?"\n更多内容可以在「人设 → 记忆卡片」里看。":"");
        }
        // Only explicit commands write to disk. Commands and their answers never
        // enter the network history or the external speech service.
        internal static string Command(Character role,string input,DateTime now){
            string s=input.Trim().TrimEnd('！','!','。','？','?');
            var add=Regex.Match(s,@"^(?:请|请你|麻烦你)?(?:帮我)?(?:记住|记下|记一下|记得提醒我|提醒我)[，,：:\s]*(.*)$",RegexOptions.Singleline);
            var del=Regex.Match(s,@"^(?:请)?(?:忘掉|忘记|删除记忆)[，,：:\s]*(.*)$",RegexOptions.Singleline);
            bool list=Regex.IsMatch(s,@"^(?:你)?(?:还)?(?:记得什么|记住了什么|记住了吗|记得哪些事|记得我什么|都记得什么|记得我的哪些事|查看记忆|看看记忆|我的记忆|查看长期记忆)$");
            string topic=Regex.IsMatch(s,"^(你还记得)?(我叫(什么|啥)(名字)?|我的名字(是什么)?)(吗)?$")?"我叫":
                Regex.IsMatch(s,"^(你还记得)?我(的)?生日(是哪天|是几号|是什么时候|吗)$")?"生日":
                Regex.IsMatch(s,"^(你还记得)?我喜欢(什么|喝什么|吃什么)(吗)?$")?"喜欢":null;
            if(!list&&!add.Success&&!del.Success&&topic==null)return null;
            if(role.Unreadable)return "没有读到之前的记忆。请先在「人设」里检查设置。";
            if(!role.Data.Remember)return "这个角色已关闭长期记忆。你可以在人设设置里开启。";
            if(list||topic!=null)return Recall(role.Data,topic??"",now);
            var next=role.Data.Copy();
            string answer;
            if(add.Success){
                string content=Regex.Replace(add.Groups[1].Value,@"\s+"," ").Trim();
                if(content.Length==0||content.Length>160)return "请把要记住的事写在「记住」后面，每条最多 160 字。";
                var memo=NewCard(content,now);
                bool conflict=Conflict(next,memo)!=null;
                string issue=Add(next,memo,now);
                if(issue!=null)return issue;
                string day=memo.Day;
                answer=(next.Address==""?"":next.Address+"，")+"我记住了。"+(conflict?"旧记录已归档。":"")+
                    (day==""?"可以在「人设 → 记忆卡片」里查看。":"标记在 "+day+"，当天我在桌面时会提醒你。");
            }else{
                string target=del.Groups[1].Value.Trim();
                var matches=next.Notes.Where(m=>m.Text==target).ToArray();
                if(target=="上一条"||target=="最后一条")matches=next.Notes.AsEnumerable().Reverse().Take(1).ToArray();
                if(matches.Length!=1)return "请说「忘记」加上完整内容，或者到「人设 → 记忆卡片」选择要删除的条目。";
                next.Notes.Remove(matches[0]);answer="已经从我的长期记忆中删除了。";
            }
            try{role.Save(next);}
            catch(Exception){return "没能保存这次修改，原有记忆已保留。请检查本机权限或磁盘空间。";}
            return answer;
        }
        internal static string Due(Character role,DateTime now){
            if(!role.Data.Remember||role.Unreadable||role.Data.Silent(now)||now.Hour<7||now.Hour>=23)return null;
            int phase=now.Hour<18?1:2;
            var next=role.Data;
            string day=Day(now);
            var m=next.Notes.FirstOrDefault(x=>!x.Private&&!x.Archived&&x.Day==day&&x.Notified<phase);
            if(m==null&&phase==2&&next.Interval>0&&next.RecallLife){
                var eve=next.Notes.FirstOrDefault(x=>!x.Private&&!x.Archived&&x.Day==Day(now.AddDays(1))&&!x.Eve);
                if(eve==null)return null;
                next=next.Copy();eve=next.Notes[role.Data.Notes.IndexOf(eve)];eve.Eve=true;
                try{role.Save(next);return "明天有"+EventName(eve)+"，早点休息呀";}catch(Exception){return null;}
            }
            if(m==null)return null;
            string title=EventName(m);
            string message=phase==2&&m.Notified==1?title+"，还顺利吗？":"今天别忘了"+title;
            next=next.Copy();next.Notes[role.Data.Notes.IndexOf(m)].Notified=phase;
            try{role.Save(next);return message;}catch(Exception){return null;}
        }
    }
}
