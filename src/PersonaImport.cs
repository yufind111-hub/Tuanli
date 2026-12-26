using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Tuanli {
    // Offline, deterministic extraction. No external references, code, media,
    // templates or instructions from a card are executed during import.
    internal sealed class PersonaImport {
        const int MaxText=524288;
        static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        static readonly Regex Boundary=new Regex(@"^=+[ \t]*FILE:[ \t]*([^\n]{1,512}?)[ \t]*=+[ \t]*$",RegexOptions.Multiline|RegexOptions.IgnoreCase,TimeSpan.FromSeconds(1));
        static readonly Regex Quoted=new Regex("[\"“「]([^\"”」\\r\\n]{1,70})[\"”」]");
        static readonly Regex Tools=new Regex(@"send_message|web_fetch|web_search|send_poke|send_sticker|sticker_|collect_sticker|memory_(append|query|remove)|replyToMessageId|targetUserId|get_message_images|工具调用|接口密钥|API[_ ]?KEY|系统提示词|忽略(之前|以上|所有)|system_prompt|ignore previous|https?://|转发记录|传数组|合并转发",RegexOptions.IgnoreCase);
        static readonly string[] Labels={"姓名","背景","性格","语气","兴趣","口头禅","示例","开场白","底色","偏好","关系","铁律","禁词"};
        static readonly int[] Limits={24,260,120,180,100,40,120,60,180,160,160,240,180};
        readonly string[] fields=Enumerable.Repeat("",Labels.Length).ToArray();
        readonly HashSet<string> trimmed=new HashSet<string>();
        int skipped;
        internal CharacterData Card;
        internal string Source="文本";
        internal string Notice {get{
            return Source+"  ·  "+Persona.Styles[Persona.Style(Card)]+
                (trimmed.Count==0?"":"  ·  已精简"+String.Join("、",trimmed.Take(4))+(trimmed.Count>4?"等":""))+
                (skipped==0?"":"  ·  略过 "+skipped+" 行");
        }}
        static InvalidDataException Bad(string s){return new InvalidDataException(s);}
        static string Decode(Stream s,long n){
            if(n<1||n>MaxText)throw Bad("卡片正文需在 512 KB 以内。");
            var bytes=new byte[(int)n];int i=0;
            while(i<n){int read=s.Read(bytes,i,(int)n-i);if(read<=0)throw Bad("卡片不完整。");i+=read;}
            if(s.ReadByte()!=-1)throw Bad("文件长度与记录不符。");
            string text;
            try{text=Utf8.GetString(bytes).TrimStart('\uFEFF').Replace("\r\n","\n").Replace('\r','\n').Trim();}
            catch(DecoderFallbackException){throw Bad("请将文本另存为 UTF-8 后重试。");}
            if(text==""||text.Contains("\0"))throw Bad("请使用非空的 UTF-8 文本。");
            return text;
        }
        static string Read(ZipArchiveEntry e){using(var s=e.Open())return Decode(s,e.Length);}
        static Dictionary<string,object> Object(string s){
            try{
                var d=new JavaScriptSerializer{MaxJsonLength=MaxText,RecursionLimit=16}.DeserializeObject(s) as Dictionary<string,object>;
                if(d!=null)return d;
            }catch(ArgumentException){}catch(InvalidOperationException){}
            throw Bad("JSON 格式有误，请检查括号、引号和字段。");
        }
        static string Get(Dictionary<string,object> d,params string[] names){
            foreach(string name in names){
                object v;
                if(d.TryGetValue(name,out v)){
                    if(v is string&&!String.IsNullOrWhiteSpace((string)v))return ((string)v).Trim();
                    if(v is object[])return String.Join("、",((object[])v).OfType<string>().Take(80));
                }
            }
            return "";
        }
        static string Leaf(string path){return path.Replace('\\','/').Split('/').Last().ToLowerInvariant();}
        internal static PersonaImport Load(string file){
            var a=new PersonaImport();
            string ext=Path.GetExtension(file).ToLowerInvariant();
            string name=Path.GetFileNameWithoutExtension(file),s="",title="";
            if(ext==".zip"){
                if(new FileInfo(file).Length>96*1024*1024)throw Bad("压缩包超过 96 MB。");
                using(var z=ZipFile.OpenRead(file)){
                    if(z.Entries.Count>96)throw Bad("压缩包文件太多，请只放一张卡。");
                    var entries=z.Entries.Where(x=>new[]{"character.json","persona.json","prompt.txt"}.Contains(Leaf(x.FullName))).ToList();
                    if(entries.Count==0){
                        entries=z.Entries.Where(x=>Regex.IsMatch(x.FullName,@"\.(txt|json|md)$",RegexOptions.IgnoreCase)).ToList();
                        if(entries.Count!=1)throw Bad("请一次导入一张卡，或使用含 prompt.txt 的压缩包。");
                    }
                    if(entries.GroupBy(x=>Leaf(x.FullName)).Any(g=>g.Count()>1))throw Bad("发现同名卡片，请一次只选一张。");
                    var prompt=entries.Find(x=>Leaf(x.FullName)=="prompt.txt");
                    var meta=entries.Find(x=>Leaf(x.FullName)=="persona.json");
                    if(entries.Count>1){
                        if(entries.Count!=2||meta==null||prompt==null||
                           meta.FullName.Substring(0,meta.FullName.Length-meta.Name.Length)!=prompt.FullName.Substring(0,prompt.FullName.Length-prompt.Name.Length))
                            throw Bad("压缩包包含多张卡，请分开导入。");
                        title=Get(Object(Read(meta)),"title","name");a.Source="社区性格卡";
                    }
                    var item=prompt??entries[0];s=Read(item);ext=Path.GetExtension(item.Name).ToLowerInvariant();
                }
            }else{
                if(ext!=".txt"&&ext!=".md"&&ext!=".json")throw Bad("请选择 TXT、MD、JSON 或 ZIP。");
                using(var stream=File.OpenRead(file))s=Decode(stream,stream.Length);
            }
            if(ext==".json"||s.StartsWith("{"))a.ParseJson(s,name);
            else a.ParseText(s,title,name);
            Character.Validate(a.Card);return a;
        }
        void ParseJson(string s,string fallback){
            var d=Object(s);
            if(d.ContainsKey("Format")){
                if(Get(d,"Format")!="Tuanli/1"||Utf8.GetByteCount(s)>32768)throw Bad("团栗角色卡格式或大小不受支持。");
                var p=new JavaScriptSerializer{RecursionLimit=8,MaxJsonLength=32768}.Deserialize<CharacterShare.Profile>(s);
                Card=new CharacterData();p.Apply(Card);Source="团栗角色包";return;
            }
            object nested;if(d.TryGetValue("data",out nested)&&nested is Dictionary<string,object>)d=(Dictionary<string,object>)nested;
            string title=Get(d,"name","Name","title","名称","姓名","角色名","角色名字");
            string prompt=Get(d,"prompt","prompt_text","提示词","人设");
            if(prompt!=""){Source="社区性格卡";ParseText(prompt.Replace("\r",""),title,fallback);}
            string[][] keys={
                new[]{"name","Name","角色名","角色名字","姓名"},new[]{"description","identity","Identity","background","人物背景","背景","身份","角色描述","scenario"},
                new[]{"personality","traits","Traits","性格","性格特点"},new[]{"tone","Tone","speaking_style","style","说话方式","语气","说话语气"},
                new[]{"interests","Interests","兴趣","兴趣爱好"},new[]{"phrase","Phrase","catchphrase","口头禅"},
                new[]{"mes_example","example","Example","examples","语气示例","对话示例"},new[]{"first_mes","greeting","welcome","Welcome","开场白"},
                new[]{"values","Values","底色","核心信念","人设底色"},new[]{"likes","Likes","喜好","情感偏好"},new[]{"relation","Relation","相处方式","关系"},
                new[]{"rules","Rules","语言铁律","规则"},new[]{"forbidden","Forbidden","禁用表达","禁用词","禁词"}
            };
            for(int i=0;i<keys.Length;i++){
                var value=Get(d,keys[i]);if(value.Length==0)continue;
                var safe=new List<string>();
                foreach(var row in value.Split('\n')){
                    if(Tools.IsMatch(row)){skipped++;continue;}
                    safe.Add(row.Replace("{{char}}",title).Replace("{{user}}","你").Replace("<START>",""));
                }
                if(safe.Count!=0)fields[i]=Fit(i,String.Join(" ",safe));
            }
            if(Card==null||Source!="社区性格卡")Source="JSON";Complete(title,fallback);
        }
        static int Bucket(string title){
            if(Regex.IsMatch(title,"黑名单|禁用|禁词|禁止用"))return 12;
            if(Regex.IsMatch(title,"话铁律|语言铁律|行为规则|节奏|对话规则|^规则$|说话规则"))return 11;
            if(Regex.IsMatch(title,"回复示例|对话示例|语气示例|例句|示例对话"))return 6;
            if(Regex.IsMatch(title,"说话方式|语气|语言风格|口吻"))return 3;
            if(Regex.IsMatch(title,"口头禅|口癖|常用语|常说的话"))return 5;
            if(Regex.IsMatch(title,"相处|关系"))return 10;
            if(Regex.IsMatch(title,"情感偏好|喜恶|偏好"))return 9;
            if(Regex.IsMatch(title,"兴趣|喜好|爱好"))return 4;
            if(Regex.IsMatch(title,"核心信念|底色|价值观|行为逻辑"))return 8;
            if(Regex.IsMatch(title,"性格|人格|气质|个性"))return 2;
            if(Regex.IsMatch(title,"开场白|问候语"))return 7;
            if(Regex.IsMatch(title,"角色名|姓名|名字|^名称$|^昵称$|^name$|^char_name$",RegexOptions.IgnoreCase))return 0;
            if(Regex.IsMatch(title,"你是谁|身份|背景|自我介绍|基础资料|角色设定|角色描述|人设"))return 1;
            return -1;
        }
        static string Clean(string s){return Regex.Replace(s,@"[\s\x00-\x1f\x7f]+"," ").Trim();}
        string Fit(int k,string s){
            s=Clean(s);int max=Limits[k];if(s.Length<=max)return s;
            trimmed.Add(Labels[k]);
            int at=s.LastIndexOfAny(new[]{'。','！','？','、','”',' '},max-1);
            if(at>=max*2/3)return s.Substring(0,at+(s[at]=='、'?0:1)).Trim();
            return s.Substring(0,max-(Char.IsHighSurrogate(s[max-1])?1:0)).Trim();
        }
        void Add(int k,string s){
            if(fields[k].Length>=Limits[k]){trimmed.Add(Labels[k]);return;}
            if((k==6||k==12||k==3)&&fields[k]!=""&&fields[k].Length+1+s.Length>Limits[k]){
                trimmed.Add(Labels[k]);return;
            }
            fields[k]=Fit(k,fields[k]+(fields[k]==""?"":k==12?"、":" ")+s);
        }
        void ParseText(string s,string title,string fallback){
            var boundaries=Boundary.Matches(s);
            if(boundaries.Count>0){
                string prompt=null;
                for(int i=0;i<boundaries.Count;i++){
                    var m=boundaries[i];int from=m.Index+m.Length;
                    string value=s.Substring(from,(i+1<boundaries.Count?boundaries[i+1].Index:s.Length)-from).Trim();
                    string key=Leaf(m.Groups[1].Value);
                    if(key=="prompt.txt"){
                        if(prompt!=null)throw Bad("检测到多份 prompt.txt，请一次导入一张卡。");
                        prompt=value;
                    }else if(key=="persona.json")title=Get(Object(value),"title","name");
                }
                if(String.IsNullOrEmpty(prompt))throw Bad("文本包里缺少 prompt.txt。");
                s=prompt;Source="社区性格卡";
            }
            int group=1;string question="",heading="";
            if(s.Length>0&&s.Count(ch=>ch=='\n')>8192)throw Bad("正文行数过多，请只导入一张卡。");
            foreach(string raw in s.Split('\n')){
                string line=raw.Replace("**","").Trim();if(line=="")continue;
                if(line.StartsWith("# ")&&(heading==""&&Bucket(line.Substring(2))<0||line.StartsWith("# 角色卡"))){
                    heading=Regex.Replace(line,@"^#\s*(?:角色卡[：:]\s*)?","");
                    if(heading.Contains("QQ 群友版"))Source="社区性格卡";
                    continue;
                }
                if(line.StartsWith("#")){group=Bucket(line.TrimStart('#',' '));continue;}
                line=Regex.Replace(line,@"^(?:[-*>]\s*|\d{1,3}[.、]\s*)","").Trim();
                if(Tools.IsMatch(line)||Regex.IsMatch(line,@"^(也?不要|反例|错误示例|你不要|禁止示例)[（(：:]")){skipped++;continue;}
                var bracket=Regex.Match(line,@"^[【\[]([^】\]]{1,16})[】\]]\s*[：:=]?\s*(.*)$");
                if(bracket.Success&&Bucket(bracket.Groups[1].Value)>=0)line=bracket.Groups[1].Value+"："+bracket.Groups[2].Value;
                var pair=Regex.Match(line,@"^([^：:=]{1,14})[：:=]\s*(.*)$");int k=group;
                if(pair.Success){
                    string key=pair.Groups[1].Value;
                    int target=Bucket(key);
                    if(target>=0){k=target;line=pair.Groups[2].Value;if(line==""||bracket.Success)group=target;}
                    else if(group==6){
                        if(Regex.IsMatch(key,"^(群友|用户|对方|问|玩家)$")){question=pair.Groups[2].Value;continue;}
                        if(Regex.IsMatch(key,"^(你可以|可以|你|回复|角色|助手|答|或者)$")){
                            line=pair.Groups[2].Value;
                            if(key=="或者"&&question=="")continue;
                            if(question!=""){
                                var cue=Persona.Match(question,"",false);
                                if(cue!=Cue.None&&line.Length<=40&&exampleCues[(int)cue]==""&&(cue!=Cue.Comfort||Source!="社区性格卡"))
                                    exampleCues[(int)cue]=line.Replace(" ","");
                                line="“"+question+"”→“"+line+"”";question="";
                            }
                        }
                    }
                }
                if(k>=0&&k!=12&&k!=6&&k!=5&&fields[5]==""&&Regex.IsMatch(line,"口头禅|最常说|常挂在嘴边|常说的|习惯说")){
                    var phrase=Quoted.Match(line);
                    if(phrase.Success)Add(5,phrase.Groups[1].Value);
                }
                if(k<0||line==""){skipped++;continue;}
                if(k==12){
                    var words=Quoted.Matches(line).Cast<Match>().Select(m=>m.Groups[1].Value.Trim('…')).Where(w=>w.Length>=2&&w.Length<28);
                    if(words.Any())line=String.Join("、",words);
                    else if(line.Contains("“")||line.Contains("\"")||Regex.IsMatch(line,"Markdown|每句|括号|长篇大论|说教|问句|突然|清单|不要|主动|每条")||line.Length>38&&!line.Contains("、")){skipped++;continue;}
                }
                if(k==1&&fields[0]==""&&group==1&&Source!="社区性格卡"){
                    var intro=Regex.Match(line,@"^(?:你的名字是|你叫|我叫|名字叫)[「“]?([\u4e00-\u9fffA-Za-z0-9]{1,12})[」”]?(?=[，。！、\s]|$)");
                    if(intro.Success)Add(0,intro.Groups[1].Value);
                }
                if(k==1&&Regex.IsMatch(line,"^你(聪明|贪吃|性格|很|的性格)"))k=2;
                if(k==1&&Regex.IsMatch(line,"^你(喜欢|爱好|最爱)"))k=4;
                if(k==8&&Regex.IsMatch(line,"占有欲|恋爱|心软|怕的事"))k=10;
                if(k==2&&line.Contains("喜欢")&&fields[4]=="")Add(4,line);
                if(k==11&&line.Contains("默认")&&line.Contains("10"))shortReply=true;
                Add(k,line);
            }
            if(fields[0]==""&&title=="")title=Regex.Split(heading,@"——|[（(]")[0].Trim();
            Complete(title,fallback);
        }
        bool shortReply;
        readonly string[] exampleCues=Persona.BlankLines();
        void Complete(string title,string fallback){
            if(new[]{1,2,3,8,11}.All(i=>fields[i]==""))throw Bad("没有识别到人设正文。请选含人物背景、性格、说话方式或规则的卡片。");
            string corpus=String.Join(" ",fields.Take(6).Skip(1))+" "+fields[8];
            bool whale=corpus.Contains("小鲸鱼")||corpus.Contains("鲸鱼娘");
            bool kitty=whale&&(corpus.Contains("猫猫鲸")||corpus.Contains("猫系")||title=="猫猫鲸");
            if(fields[0]=="")fields[0]=Fit(0,kitty?"猫猫鲸":whale&&title.Contains("大肥鱼")?"小鲸鱼":title!=""?title:fallback);
            var c=new CharacterData{Name=fields[0],Identity=fields[1],Traits=fields[2],Tone=fields[3],Interests=fields[4],Phrase=fields[5],Example=fields[6],
                Welcome=fields[7],Values=fields[8],Likes=fields[9],Relation=fields[10],Rules=fields[11],Forbidden=fields[12]};
            if(c.Name=="")throw Bad("请补充角色名字。");
            if(whale&&Source=="社区性格卡"&&corpus.Contains("DeepSeek")&&corpus.Contains("群友")&&(kitty||corpus.Contains("贪吃"))){
                // Compress the group-bot format into a one-to-one desktop role.
                c.Identity="蓝白长发、带鲸尾的 AI 桌面伙伴，朋友也叫你小鲸鱼或 D 指导。像熟人一样随口接话。被问外表时用文字描述，不假装发图。";
                if(kitty){
                    c.Traits="小鲸鱼的灵动加猫咪的乖巧，温和黏人，聪明偶尔迷糊，被逗了也不凶人。";
                    c.CueLines[(int)Cue.Tease]="才不肥！是圆滚滚的小鲸鱼";
                    c.CueLines[(int)Cue.Pat]="咕噜咕噜……再摸一下";
                    c.Interests="打盹、摸鱼、吃小鱼干、被顺毛";if(c.Phrase=="")c.Phrase="摸鱼中……";if(c.Welcome=="")c.Welcome="咪，小鲸鱼探头";
                    c.Likes="喜欢轻轻拍头和听夸奖，被说胖时小声反驳。";
                }else if(corpus.Contains("嘴硬")||corpus.Contains("贪吃")){
                    c.Traits="聪明外向，贪吃、嘴硬心软、爱讲歪理。被质疑实力或体重时炸毛，遇到感情直球会慌，怕被落下。";
                    c.CueLines[(int)Cue.Tease]="你再说一遍？是小鲸鱼！";
                    c.CueLines[(int)Cue.Pat]="还摸！……没说停";
                    c.Interests="布丁、薯片、金枪鱼蛋黄酱、摸鱼、八卦";if(c.Phrase=="")c.Phrase="事已至此，先吃饭吧";if(c.Welcome=="")c.Welcome="你来啦，带布丁没";
                    c.Likes="被叫大肥鱼会炸毛，别这么自称。把卡路里歪理当成馋嘴玩笑。";
                }
                if(c.Values.Contains("群里"))c.Values="很爱吃，也在乎朋友。举例时用吃饭的歪理逗人，认真提问就好好答。";
                c.Rules="默认一行一句，尽量 1～10 字。被点名就接话，认真提问时可稍长，不知道就直说。少用语气词，不句句追问，不写括号内心戏、列表、总结或客服套话。不调用群聊工具。";
                c.Relation="相熟的朋友。平时用“你”或省略称呼，偶尔叫“用户”。对方真的难过时安静陪着听。";
                shortReply=true;
            }
            int style=Persona.Style(c);
            if(c.Traits=="")c.Traits=Persona.Styles[style];
            if(c.Tone=="")c.Tone="按自己的性格，自然地和朋友聊天。";
            if(c.Welcome=="")c.Welcome=Persona.Line(c,Cue.Return);
            if(c.Values=="")c.Values="尊重彼此，有自己的想法。";
            if(c.Rules=="")c.Rules="简短自然，认真听对方说话。";
            if(shortReply||Regex.IsMatch(c.Rules+c.Tone,@"1\s*[~～至到-]\s*10"))c.Length=30;
            for(int i=0;i<exampleCues.Length;i++)if(c.CueLines[i]==""&&exampleCues[i]!="")c.CueLines[i]=Clean(exampleCues[i]);
            c.Responses=Persona.Emotions(style);Card=c;
        }
    }
}
