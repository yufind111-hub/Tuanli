using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Tuanli {
    internal sealed partial class Memo {
        public int Kind=-1,Weight=3;
        public bool Pin=false,LocalOnly=false,Archived=false,Eve=false;
        public string Created="",Seen="",Origin="手动";
        internal static readonly string[] Types={"核心","情感","偏好","共同经历","计划","日常","私密"};
        internal bool Private {get{return LocalOnly||Kind==6;}}
        internal static bool DateOk(string s){
            DateTime d;
            return s==""||DateTime.TryParseExact(s,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d);
        }
        internal bool Valid(){
            return Kind>=-1&&Kind<Types.Length&&Weight>=1&&Weight<=5&&DateOk(Created)&&DateOk(Seen)&&
                Origin!=null&&Origin.Length<20;
        }
        internal void Upgrade(DateTime now){
            // Old notes did not carry a reliable creation date. Preserve undated entries.
            if(Kind<0){Kind=CharacterMemory.Category(Text,Day);Pin=Day=="";Origin="原有记忆";}
            if(Created=="")Created=CharacterMemory.Day(now);
            if(Seen=="")Seen=Created;
        }
        internal int Clarity(DateTime now){
            if(Archived)return 0;
            if(Pin||Kind==0||Kind==1)return 100;
            if(Day!=""&&String.CompareOrdinal(Day,CharacterMemory.Day(now))<0)return 0;
            if(Day!="")return 100;
            DateTime then;
            if(!DateTime.TryParseExact(Seen,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out then))return 100;
            double span=(Kind==2?120:Kind==3?60:Kind==6?90:14)*Weight/3.0;
            return Math.Max(0,100-(int)(100*Math.Max(0,(now.Date-then).Days)/span));
        }
        internal bool Active(DateTime now){return Clarity(now)>0;}
        internal string State(DateTime now){
            int c=Clarity(now);
            return c==0?"归档":c<25?"淡忘":c<50?"模糊":c<75?"熟悉":"清晰";
        }
        public override string ToString(){return Summary(DateTime.Today);}
        internal string Summary(DateTime now){
            return (Pin?"★ ":"")+(Private?"仅本机 · ":"")+Types[Kind]+"   "+State(now)+"   "+
                Description.Replace("\n"," ").Replace("\r","");
        }
    }

    internal static partial class CharacterMemory {
        internal const int Limit=512;
        internal static string EventName(Memo m){
            string t=Regex.Replace(m.Text,@"^(?:我)?(?:今天|明天|后天|(?:下|本|这)?(?:周|星期|礼拜).|(?:20\d\d[年/-])?\d{1,2}[月/-]\d{1,2}[日号]?)?(?:我)?(?:打算|准备|计划)?(?:要|会)?(?:去|参加)?","");
            return String.IsNullOrWhiteSpace(t)?"那件事":t.Trim();
        }
        internal static int Category(string text,string date){
            if(Regex.IsMatch(text,@"^(私密|秘密|仅本机|不要公开|不要告诉别人)"))return 6;
            if(Regex.IsMatch(text,@"^(我叫|我的名字|叫我|我(的)?生日|我住在|我的昵称)"))return 0;
            if(date!="")return 4;
            if(Regex.IsMatch(text,"初次见面|第一次见面|纪念日|第一次相遇"))return 1;
            if(Regex.IsMatch(text,"我们|咱们|一起完成|一起做|一起去|面试.*通过|考试.*通过|拿到录用"))return 3;
            if(Regex.IsMatch(text,"喜欢|不爱|不吃|爱喝|爱吃|偏爱|讨厌|过敏|不喝|不再喝|最爱"))return 2;
            return 5;
        }
        internal static Memo NewCard(string text,DateTime now,string origin="主动记录"){
            string day=DateMention(text,now);
            if(day==Day(now)&&!Regex.IsMatch(text,"要|记得|准备|提醒|计划|参加|开会|面试|考试|出差|到期|约|见面"))day="";
            int k=Category(text,day);
            if(k==0||k==6)day="";
            var m=new Memo{Text=text,Kind=k,Day=day,Weight=k<2?5:k==5?2:3,Origin=origin};
            m.Upgrade(now);return m;
        }
        static string Slot(string text){
            if(Regex.IsMatch(text,@"^我叫.{1,12}$|^我的名字是|^我的昵称是"))return "名字";
            if(Regex.IsMatch(text,@"^我(的)?生日"))return "生日";
            if(text.StartsWith("我住在"))return "住所";
            var x=Regex.Match(text,@"^我(?:最|更|不再|现在|已经|不)*喜欢(?:吃|喝)?(.+?)(?:了)?$");
            if(x.Success)return "喜好"+x.Groups[1].Value.TrimEnd('。','！','!');
            return "";
        }
        internal static Memo Conflict(CharacterData card,Memo m){
            string slot=Slot(m.Text);
            return slot==""?null:card.Notes.LastOrDefault(n=>!n.Archived&&n.Text!=m.Text&&Slot(n.Text)==slot);
        }
        internal static string Add(CharacterData card,Memo m,DateTime now){
            var dup=card.Notes.FirstOrDefault(n=>n.Text==m.Text&&!n.Archived&&n.Day==m.Day);
            if(dup!=null){dup.Seen=Day(now);return null;}
            if(card.Notes.Count>=Limit)return "卡片已满，请在记忆档案里整理后再添加。";
            var prior=Conflict(card,m);
            if(prior!=null){prior.Archived=true;if(prior.Private)m.LocalOnly=true;}
            if(m.Kind==3){
                foreach(string key in new[]{"面试","考试"})
                    if(m.Text.Contains(key)&&m.Text.Contains("通过"))
                        foreach(var plan in card.Notes.Where(x=>x.Kind==4&&x.Day==Day(now)&&x.Text.Contains(key)&&!x.Archived)){
                            plan.Archived=true;if(plan.Private)m.LocalOnly=true;
                        }
            }
            card.Notes.Add(m);return null;
        }
        // Only classify a single user-authored statement. Nothing is persisted by this method.
        internal static Memo Suggest(CharacterData card,string input,DateTime now){
            if(!card.Remember||!card.Suggest||input.Length>160||Regex.IsMatch(input,@"[?？\r\n]|吗|是否|开玩笑|假如|如果|假设|可能|比如|例如|密码|密钥|令牌|身份证|卡号|手机号|验证码|私密|秘密|api.?key|不要记|别记|不要保存|别保存|不要记录|https?://|\d{7,}",RegexOptions.IgnoreCase))return null;
            string s=input.Trim().TrimEnd('。','！','!');
            if(!Regex.IsMatch(s,@"^(我叫|我的名字是|我的生日|我生日|我住在|我(?:现在|更|最|不再|不)?喜欢|我(?:最爱|不吃|不喝|爱喝|讨厌|偏爱)|我?们?今天一起|我们一起|我们终于|我?(?:面试|考试).{0,4}通过|我拿到录用|今天我们|我和你|我(?:下|这|本)?(?:星期|周|礼拜)|(?:我)?(?:明天|后天)|我?\d{1,2}月)"))return null;
            if(s.Length<4||card.Notes.Any(m=>m.Text==s&&m.Active(now)&&m.Day==DateMention(s,now)))return null;
            var proposed=NewCard(s,now,"对话确认");
            if(proposed.Kind==5||proposed.Kind==6)return null;
            if(proposed.Kind==4&&!Regex.IsMatch(s,"要|准备|计划|参加|面试|考试|开会|出差|约|见面|比赛|出发|旅行"))return null;
            return proposed;
        }
        internal static bool Refresh(CharacterData c,string input,DateTime now){
            if(!c.Remember)return false;
            bool changed=false;
            foreach(var n in c.Notes){
                if(n.Archived||n.Pin||n.Kind<2||n.Day!=""||n.Seen==Day(now)||!n.Active(now))continue;
                string key=Regex.Replace(n.Text,@"^(?:我)?(?:现在|最|更)?(?:喜欢|爱|讨厌|偏爱)?(?:吃|喝)?","").TrimEnd('。','！','!');
                if(key.Length>=2&&input.Contains(key)&&!Regex.IsMatch(input,"不再|不喜欢|讨厌|忘掉|忘记")){
                    n.Seen=Day(now);changed=true;
                }
            }
            return changed;
        }
    }
}
