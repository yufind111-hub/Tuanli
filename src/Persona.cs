using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace Tuanli {
    // Values are also the on-disk order of the per-event overrides.
    internal enum Cue { Tease, Praise, Snack, Comfort, Pat, Idle, Late, Return, Feed, Poke, None }
    internal sealed partial class CharacterData {
        public int VoiceStyle=0;
        public string[] CueLines=Persona.BlankLines();
        public bool ExpressionsOn=true,SpeechOn=true,FollowEyes=true;
        public int[] CueFaces=new int[(int)Cue.None];
        public int[] CueMoves=new int[(int)Cue.None];
        // Only shareable fields are snapshotted. Identity, notes, history, services
        // and any private nicknames stay on the one, stable character record.
        public List<CharacterShare.Profile> Profiles=new List<CharacterShare.Profile>();
        internal void CheckPersonas(){
            Persona.Check(VoiceStyle,CueLines,CueMoves,CueFaces);
            if(Profiles==null||Profiles.Count>Persona.MaxCards)throw new System.IO.InvalidDataException("性格卡数量无效。");
            foreach(var profile in Profiles){
                if(profile==null)throw new System.IO.InvalidDataException("性格卡不完整。");
                profile.Apply(new CharacterData());
            }
        }
        internal int KeepProfile(CharacterShare.Profile p){
            var json=new System.Web.Script.Serialization.JavaScriptSerializer();
            string key=json.Serialize(p);
            int index=Profiles.FindIndex(x=>json.Serialize(x)==key);
            if(index>=0)return index;
            if(Profiles.Count>=Persona.MaxCards)throw new System.IO.InvalidDataException("已存满 12 套性格，请先移除一套再保存。");
            Profiles.Add(p);
            return Profiles.Count-1;
        }
    }

    internal static class Persona {
        internal const int MaxCards=12;
        internal static readonly string[] Styles={"自动识别","温柔黏人","傲娇嘴硬","活泼好奇","沉稳安静"};
        internal static readonly string[] Events={"被逗弄","被夸奖","聊到美食","心情低落","摸头","长时间空闲","深夜工作","回到桌面","投喂","轻戳"};
        internal static readonly string[] Samples={"你胖了","你真可爱","想吃布丁吗","我今天有点难过","摸摸头","好久没理你了","还在加班","我回来了","给你吃","戳戳"};
        internal static readonly string[] Moves={"跟随性格","眯眼撒娇","害羞低头","叉腰抗议","开心欢跳","挥手","安静点头","好奇探头","打哈欠","不做动作"};
        static readonly int[][] Motions={
            new[]{2,1,4,6,1,7,8,5,4,2},
            new[]{3,2,5,6,2,7,8,4,4,3},
            new[]{7,4,4,6,4,5,7,4,5,7},
            new[]{6,6,7,6,1,8,6,5,6,7}
        };
        static readonly string[][] Lines={
            new[]{"呜，才没有呢","嘿嘿，再夸一句嘛","分我一小口？","摸摸，我陪你","唔……再摸一下","探头，你还在吗","困了就靠着我吧","回来啦，抱一下","好吃，分你一半","唔？戳我干嘛"},
            new[]{"你再说一遍试试！","……你别乱说","我的呢？！","这次不怼你，我在听","还摸！……没说停","人呢……","你还不睡？","哼，还知道回来","还有吗？就问问","？再戳试试"},
            new[]{"哎，抓到你捣蛋了","嘿嘿，被发现啦","带我一个！","我在呢，慢慢说","好耶！换边换边","来玩一会儿吗","都这么晚啦，歇一会？","回来啦！击个掌","哇，再来一口！","抓到你啦"},
            new[]{"嗯？我可不同意","谢谢，听到了","一起尝尝吧","我在听","很舒服，谢谢","歇一会儿吧","很晚了，我陪你收尾","回来就好","刚好有点饿，谢谢","嗯，我在"}
        };
        internal static string[] BlankLines(){return Enumerable.Repeat("",(int)Cue.None).ToArray();}
        internal static void Check(int style,string[] lines,int[] moves,int[] faces){
            if(faces==null||faces.Length!=Events.Length||faces.Any(x=>x<0||x>=Brain.Faces.Length))throw new System.IO.InvalidDataException("请检查互动表情。");
            if(style<0||style>=Styles.Length||lines==null||lines.Length!=Events.Length||lines.Any(x=>x==null||x.Length>60||x.Any(Char.IsControl))||
               moves==null||moves.Length!=Events.Length||moves.Any(x=>x<0||x>=Moves.Length))
                throw new System.IO.InvalidDataException("请检查性格、互动台词和动作。");
        }
        internal static int Detect(string text){
            if(Regex.IsMatch(text,"猫猫鲸|软糯|软萌|乖巧|温顺|不凶不炸毛|软绵绵"))return 1;
            if(Regex.IsMatch(text,"傲娇|嘴硬|炸毛|歪理|爱面子|毒舌|不服输|tsundere",RegexOptions.IgnoreCase))return 2;
            if(Regex.IsMatch(text,"冷静|沉稳|安静内向|寡言|理性|清冷|镇定|内敛|calm",RegexOptions.IgnoreCase))return 4;
            if(Regex.IsMatch(text,"温柔|温和|黏人|粘人|治愈|gentle|soft",RegexOptions.IgnoreCase))return 1;
            if(Regex.IsMatch(text,"活泼|元气|外向|调皮|开朗|顽皮|好奇|热情|俏皮|cheerful",RegexOptions.IgnoreCase))return 3;
            return 4;
        }
        internal static int Style(CharacterData c){
            return c.VoiceStyle==0?Detect(c.Traits+" "+c.Tone+" "+c.Values+" "+c.Identity):c.VoiceStyle;
        }
        static readonly Affect[][] defaults={
            new[]{Affect.Plead,Affect.Shy,Affect.Hungry,Affect.Sad,Affect.Love,Affect.Plead,Affect.Sleepy,Affect.Joy,Affect.Hungry,Affect.Surprise},
            new[]{Affect.Angry,Affect.Proud,Affect.Hungry,Affect.Plead,Affect.Shy,Affect.Sulky,Affect.Sleepy,Affect.Love,Affect.Joy,Affect.Sulky},
            new[]{Affect.Sulky,Affect.Joy,Affect.Hungry,Affect.Plead,Affect.Love,Affect.Surprise,Affect.Sleepy,Affect.Joy,Affect.Proud,Affect.Surprise},
            new[]{Affect.Deadpan,Affect.Shy,Affect.Hungry,Affect.Sad,Affect.Joy,Affect.Deadpan,Affect.Sleepy,Affect.Love,Affect.Joy,Affect.Surprise}
        };
        internal static Affect Face(CharacterData c,Cue cue){
            if(cue==Cue.None)return Affect.Neutral;
            int pick=c.CueFaces[(int)cue];
            return pick==0?defaults[Style(c)-1][(int)cue]:(Affect)pick;
        }
        internal static Affect FaceRequest(string text,string name){
            string s=Compact(text,name);
            for(int i=1;i<Brain.Faces.Length;i++){
                string word=Brain.Faces[i];
                if(s=="表情"+word||s=="做个"+word+"的表情"||s==word+"一下"||s=="来个"+word+"表情")return (Affect)i;
            }
            return Affect.Neutral;
        }
        internal static Affect ReplyFace(string reply,string emotion){
            switch(emotion){
                case "sad":case "sadness":return Affect.Sad;
                case "anger":case "angry":return Affect.Angry;
                case "joy":case "happy":return Affect.Joy;
                case "surprise":case "surprised":return Affect.Surprise;
                case "love":return Affect.Love;
            }
            if(Regex.IsMatch(reply,"不开心|难过|伤心|心疼"))return Affect.Sad;
            if(Regex.IsMatch(reply,"喜欢你|爱你|抱抱"))return Affect.Love;
            if(Regex.IsMatch(reply,"晚安|困了|好困"))return Affect.Sleepy;
            if(Regex.IsMatch(reply,"害羞|脸红"))return Affect.Shy;
            if(Regex.IsMatch(reply,"哈哈|加油|恭喜|开心|太棒"))return Affect.Joy;
            return Affect.Neutral;
        }
        internal static int Move(CharacterData c,Cue cue){
            int i=(int)cue;
            return c.CueMoves[i]!=0?c.CueMoves[i]:Motions[Style(c)-1][i];
        }
        internal static string Line(CharacterData c,Cue cue){
            int i=(int)cue;
            return c.Style(c.CueLines[i]!=""?c.CueLines[i]:Lines[Style(c)-1][i]);
        }
        internal static string Hint(CharacterData c,Cue cue){
            return "此刻的互动　"+Events[(int)cue]+"。保持"+Styles[Style(c)]+"的口吻，参考这句的语气，不必照抄。“"+Line(c,cue)+"”";
        }
        internal static bool Hello(string input,string name){
            return Regex.IsMatch(Compact(input,name),@"^(你好|嗨|哈喽|早上好|在吗|hello|hi)[呀啊]?$",RegexOptions.IgnoreCase);
        }
        static string Compact(string input,string name){
            string s=Regex.Replace(input,@"[\s，。！、!,.？?～~…]+","");
            if(!String.IsNullOrEmpty(name)&&s.StartsWith(name,StringComparison.Ordinal)&&s.Length>name.Length)s=s.Substring(name.Length);
            return s;
        }
        // Only complete, short utterances can bypass the model. A question
        // containing a keyword is still a real conversation.
        internal static Cue Match(string input,string name,bool exact){
            string s=Compact(input,name);
            if(Regex.IsMatch(s,@"^(?:我|今天|我今天|现在|最近|我最近)?(?:真的|有点|很|好|特别|太)?(?:难过|不开心|伤心|失落|累|委屈|焦虑|沮丧|心情不好|想哭|心情很差)(?:了|啊|呀|死了)?$"))return Cue.Comfort;
            if(Regex.IsMatch(s,@"^(?:你是|你个|你这个|小)?(?:蓝色大肥鱼|大肥鱼|你胖了|你又胖了|你不行|小笨蛋|笨蛋)(?:吧|啊|啦|呀)?$"))return Cue.Tease;
            if(Regex.IsMatch(s,@"^(?:我|你|你好|你真|你太|你真是|真|好|太|你也太)?(?:可爱|好看|漂亮|聪明|棒|厉害|好可爱|好棒|喜欢你|夸夸你)(?:吧|了|呀|啊|啦)?$"))return Cue.Praise;
            if(Regex.IsMatch(s,@"^(?:我|你)?(?:有|想吃|吃|要不要吃|想不想吃|要|来点|分你|给你|请你吃|买了|有个)?(?:一块|一个|一点)?(?:布丁|小鱼干|蛋糕|饭团|薯片|奶茶|冰淇淋|巧克力|零食|香蕉|蜂蜜)(?:吗|嘛|呀|啦|呢|了)?$"))return Cue.Snack;
            if(Regex.IsMatch(s,@"^(?:摸摸头|摸头|摸摸你的头|摸摸你|摸摸)$"))return Cue.Pat;
            if(Regex.IsMatch(s,@"^(?:我回来了|我回来啦|我到家了)$"))return Cue.Return;
            if(Regex.IsMatch(s,@"^(?:我还在加班|我还在工作|还在加班|又熬夜了)$"))return Cue.Late;
            if(s=="好久没理你了")return Cue.Idle;
            if(s=="戳戳"||s=="戳一下")return Cue.Poke;
            if(s=="给你吃"||s=="投喂你")return Cue.Feed;
            if(!exact){
                if(Regex.IsMatch(s,"伤心|好累|难过|不开心|心情不好|委屈|焦虑|失落|想哭|没通过|糟糕"))return Cue.Comfort;
                if(Regex.IsMatch(s,"大肥鱼|你胖了|你不行"))return Cue.Tease;
                if(Regex.IsMatch(s,"你好可爱|你真可爱|你真棒|你真好|喜欢你"))return Cue.Praise;
                if(Regex.IsMatch(s,"布丁|小鱼干|好吃的|金枪鱼蛋黄酱|薯片|吃蛋糕"))return Cue.Snack;
            }
            return Cue.None;
        }
        internal static int Feeling(Cue cue,int fallback){
            switch(cue){
                case Cue.Comfort:return 2;
                case Cue.Praise:case Cue.Pat:return 3;
                case Cue.Snack:return 4;
                case Cue.Return:case Cue.Feed:return 1;
                case Cue.Late:return 5;
                default:return fallback;
            }
        }
        internal static string[] Emotions(int style){
            var lines=Lines[style-1];
            return new[]{"像熟人一样自然接话，保持"+Styles[style]+"的语气，别总追问。",
                "轻快地跟着开心，例如“"+lines[7]+"”。按话题换说法。",
                "停下玩笑，先陪对方听他说，像“"+lines[3]+"”。",
                "被夸或被直球打动，语气参考“"+lines[1]+"”。",
                "对新鲜事感兴趣，语气参考“"+lines[2]+"”。",
                "放慢节奏，聊点轻松的小事。别把休息说成任务。","困了就轻声说晚安，别催人，语气参考“"+lines[6]+"”。"};
        }
    }
    internal sealed partial class Brain {
        internal void Perform(int pose){
            if(pose<=0||pose>=9||Holding||Playing||Party||State==Mood.Drag||State==Mood.Feed||Sleeping||danceBeats>0||Time<chatWorkUntil)return;
            PersonalGesture(pose);
        }
    }
}
