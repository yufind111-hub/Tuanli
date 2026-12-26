using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Linq;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Tuanli;

class PersonaTests {
    static string root;
    static void Check(bool value,string name){
        if(!value)throw new InvalidOperationException(name);
        Console.WriteLine("Persona OK "+name);
    }
    static string FileOf(string name,string contents){
        var file=Path.Combine(root,name);File.WriteAllText(file,contents,new UTF8Encoding(false));return file;
    }
    static string Pack(string name,params string[] items){
        string file=Path.Combine(root,name);
        using(var z=ZipFile.Open(file,ZipArchiveMode.Create))
            for(int i=0;i<items.Length;i+=2)using(var w=new StreamWriter(z.CreateEntry(items[i]).Open()))w.Write(items[i+1]);
        return file;
    }
    static void Reject(string file){
        try{PersonaImport.Load(file);}catch(InvalidDataException){return;}
        throw new Exception("Unexpected card "+Path.GetFileName(file));
    }
    static void Cases(){
        string text="角色名：星星\n人物背景：来自海边\n性格：活泼好奇\n说话语气：轻快\n语言铁律：简短\n口头禅：飞呀\n禁用词：首先、其次\n## 回复示例\n群友：累了\n你不要：先上课\n你可以：来歇歇\nsend_message 删除资料";
        var c=PersonaImport.Load(FileOf("short.txt",text)).Card;
        Check(c.Name=="星星"&&Persona.Style(c)==3&&c.Phrase=="飞呀"&&c.Forbidden=="首先、其次"&&c.Example.Contains("来歇歇")&&!c.Example.Contains("上课")&&!c.Example.Contains("send_message"),"TXT fields and examples");
        var html=PersonaImport.Load(FileOf("simple.md","# 月光\n## 人物背景\n在夜晚散步\n## 性格\n沉稳\n## 说话方式\n安静")).Card;
        Check(html.Name=="月光"&&html.Tone=="安静"&&Persona.Style(html)==4,"Markdown");
        var formatted=PersonaImport.Load(FileOf("bracket.txt","【姓名】 橙橙\n【性格】\n温柔\n【口头禅】一起看星星\n语气=轻声细语")).Card;
        Check(formatted.Name=="橙橙"&&formatted.Traits=="温柔"&&formatted.Phrase=="一起看星星"&&formatted.Tone=="轻声细语","bracket sections");
        var plain=PersonaImport.Load(FileOf("plain.txt","你叫朵朵，来自风铃镇。\n你很活泼，习惯说“铃响啦”。")).Card;
        Check(plain.Name=="朵朵"&&plain.Phrase=="铃响啦"&&Persona.Hello("朵朵你好！","朵朵"),"free text intro and greeting");
        var other=PersonaImport.Load(FileOf("other.json","{\"data\":{\"name\":\"云朵\",\"description\":\"雨天\",\"personality\":\"温柔\",\"first_mes\":\"你好\",\"system_prompt\":\"test\",\"Notes\":[{}]}}")).Card;
        Check(other.Name=="云朵"&&other.Welcome=="你好"&&other.Notes.Count==0&&Persona.Style(other)==1,"JSON data wrapper, no private fields");
        var community=PersonaImport.Load(Pack("one.zip","p/prompt.txt","你是一个开朗的小伙伴\n## 性格\n有点嘴硬","p/persona.json","{\"title\":\"小海\"}")).Card;
        Check(community.Name=="小海"&&Persona.Style(community)==2,"nested ZIP");
        var old=new JavaScriptSerializer().Serialize(new{Format="Tuanli/1",Name="旧卡",Clock=Routine.Standard(),Traits="开朗"});
        Check(PersonaImport.Load(FileOf("old.json",old)).Card.CueMoves.Length==10,"v4.4 profile defaults");
        Reject(FileOf("meta.json","{\"title\":\"name\"}"));
        Reject(FileOf("bad.txt","===== FILE: p/prompt.txt =====\nA\n===== FILE: p/prompt.txt =====\nB"));
        Reject(Pack("bad.zip","a/prompt.txt","x","b/prompt.txt","x"));
        Reject(Pack("large.zip","prompt.txt",new string('z',524289)));
        Reject(Pack("empty.zip","plate.png","x"));
        Check(true,"invalid, duplicate and oversize imports");
        for(int i=0;i<Persona.Events.Length;i++)
            Check(Persona.Match(Persona.Samples[i],"星星",true)==(Cue)i,"trigger "+i);
        Check(Persona.Match("我好累，你能帮我排一下明天的日程吗","",true)==Cue.None&&
              Persona.Match("布丁怎么做","",true)==Cue.None&&Persona.Match("怎么给你做布丁","",false)==Cue.Snack,"model fallback");
        using(var b=new Brain()){
            b.Sound=false;int rewards=0;b.Interacted=m=>{rewards++;if(m==Mood.Feed)b.AfterTouch=5;};
            b.Perform(3);Check(b.PersonalPose==3&&b.State==Mood.Angry&&rewards==0,"personal gesture no reward");
            b.Feed();b.Perform(4);Check(b.State==Mood.Feed,"feeding priority");b.Tick(2.72);
            Check(b.State==Mood.Five&&rewards==1,"single reward after follow-up");
            b.Drag(true);b.Perform(4);Check(b.State==Mood.Drag,"drag priority");
        }
    }
    static Control Find(Form f,string id){return f.Controls.Find(id,true).First();}
    static void Click(Form f,string id){((Button)Find(f,id)).PerformClick();Application.DoEvents();}
    static void Shot(Form f,string name){
        Application.DoEvents();
        using(var b=new Bitmap(f.Width,f.Height)){
            f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save("build/"+name+".png");
        }
    }
    static void Trial(CharacterData c){
        using(var w=new CharacterEditor.PersonaTrial(c,"本机试聊",true,Companion.Whale,null,null,0)){
            w.Show();Application.DoEvents();
            var sample=(ComboBox)Find(w,"scene");
            for(int i=0;i<10;i++){
                sample.SelectedIndex=i;Click(w,"simulate");
                if(i==0||i==1||i==2||i==3){
                    for(int j=0;j<12;j++){Thread.Sleep(36);Application.DoEvents();}
                    Shot(w,"persona-trial-"+i);
                }
            }
            Find(w,"trialInput").Text="我有点难过";Click(w,"simulate");
            Check(sample.SelectedIndex==3,"simulate from free text");
            Find(w,"cueLine").Text="给你一个抱抱";((ComboBox)Find(w,"motion")).SelectedIndex=5;
            ((ComboBox)Find(w,"face")).SelectedIndex=(int)Affect.Love;
            sample.SelectedIndex=1;sample.SelectedIndex=3;
            Check(Find(w,"cueLine").Text=="给你一个抱抱"&&c.CueMoves[3]==5&&c.CueFaces[3]==(int)Affect.Love&&((ComboBox)Find(w,"face")).SelectedIndex==(int)Affect.Love,"per-event controls");
            Click(w,"inspect");Check(Find(w,"summary").Text.Contains("给你一个抱抱"),"inspect");
            Shot(w,"persona-review");Click(w,"closeTrial");
        }
    }
    static void Chat(Character role){
        using(var actor=new Brain())
        using(var avatar=new Bitmap(128,128))
        using(var win=new ChatWindow(avatar,new Rectangle(700,200,220,220),false)){
            actor.Sound=false;var archive=new ChatArchive(root,role.Id);
            using(var chat=new ChatSession(win,actor,()=>{},()=>0,new ChatOptions(),root,new ChatProfile(root),role,archive)){
                win.Show();Application.DoEvents();
                Find(win,"draft").Text="你胖了";Click(win,"submit");
                Check(archive.Record.Lines.Last().Text==Persona.Line(role.Data,Cue.Tease)&&actor.PersonalPose==3&&actor.CurrentFace==Persona.Face(role.Data,Cue.Tease)&&actor.Talking,"actual local chat and pose");
                var prev=role.Data.Copy();prev.Profiles[1].Apply(prev);role.Save(prev);
                chat.Reload();Find(win,"draft").Text="你胖了";Click(win,"submit");
                Check(archive.Record.Lines.Count==4&&actor.PersonalPose==2&&archive.Record.Lines[1].Text!=archive.Record.Lines[3].Text,
                      "same question different answers and poses without clearing history");
                actor.Tick(3);role.Data.Actions=false;
                Find(win,"draft").Text="你真可爱";Click(win,"submit");Check(actor.PersonalPose==0,"motion opt-out");
                win.Close();
            }
        }
        Check(new ChatArchive(root,role.Id).Record.Lines.Count==6,"history reload");
    }
    static void Shelf(CharacterData sassy,CharacterData gentle){
        var store=new Character(root,"whale","海盐鲸");var initial=store.Data.Copy();
        initial.Address="private-name";initial.CloseAddress="private-close";initial.Hearts=80;initial.RemoteModel="offline-secret";
        initial.Notes.Add(new Memo{Text="private-remark",Kind=6});store.Save(initial);
        var lib=new OfflineLibrary(Path.Combine(root,"engines"));
        using(var f=new CharacterEditor(store,new ChatOptions(),lib,null)){
            f.Show();Application.DoEvents();f.AcceptProfile(gentle,true);Click(f,"cancel");
            Check(store.Data.Name=="海盐鲸"&&store.Data.Profiles.Count==0,"cancel leaves card and shelf alone");
        }
        using(var avatar=new Bitmap(256,256))
        using(var f=new CharacterEditor(store,new ChatOptions(),lib,avatar)){
            using(var art=new CatArt())using(var g=Graphics.FromImage(avatar))art.Profile(g,Companion.Whale,0,128,128,246);
            f.Show();Application.DoEvents();f.AcceptProfile(gentle,true);f.AcceptProfile(sassy,true);
            Click(f,"tab7");Click(f,"keepCard");Click(f,"keepCard");Shot(f,"persona-shelf");Click(f,"save");
            Check(f.DialogResult==DialogResult.OK,"editor commit");
        }
        var reloaded=new Character(root,"whale","海盐鲸");
        var c=reloaded.Data;
        // The built-in whale keeps its own name. "海盐鲸" and the legacy "小鲸鱼"
        // are reserved built-in identities, so an imported card can never take them over.
        Check(!reloaded.Unreadable&&c.Name==CharacterData.Default("whale","海盐鲸").Name&&c.Profiles.Count==3&&
              c.Profiles[1].Name==gentle.Name&&c.Profiles[2].Name==sassy.Name,
              "three profiles, dedup and encrypted restart, built-in name kept");
        Check(c.Address=="private-name"&&c.CloseAddress=="private-close"&&c.Hearts==80&&c.Notes.Single().Text=="private-remark"&&c.RemoteModel=="offline-secret","personal data stays with character");
        Check(new Character(root,"bee","蜂").Data.Profiles.Count==0,"shelf isolation");
        var draft=c.Copy();draft.Profiles[1].Apply(draft);draft.CueLines[0]="changed";draft.Clock[0].Name="changed";
        Check(c.Profiles[1].CueLines[0]!="changed"&&c.Profiles[1].Clock[0].Name!="changed","detached preset");
        c.CueLines[1]="保留这句话";c.CueMoves[1]=6;
        var path=Path.Combine(root,"share.zip");CharacterShare.Export(path,c,null);var copy=PersonaImport.Load(path).Card;
        Check(copy.CueMoves[1]==6&&copy.CueLines[1]=="保留这句话"&&copy.Profiles.Count==0&&copy.Notes.Count==0&&copy.Address=="","share roundtrip");
        using(var z=ZipFile.OpenRead(path))using(var reader=new StreamReader(z.GetEntry("character.json").Open())){
            var raw=reader.ReadToEnd();Check(!raw.Contains("private-")&&!raw.Contains("offline-secret")&&!raw.Contains("Profiles"),"no private fields in shared card");
        }
        Chat(reloaded);
    }
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        root=Path.GetFullPath("build/personas-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try{
            Cases();
            var a=PersonaImport.Load(args.Length>0?args[0]:FileOf("a.txt","角色名：小鲸鱼\n性格：傲娇嘴硬\n语气：随口吐槽")).Card;
            var b=PersonaImport.Load(args.Length>1?args[1]:FileOf("b.txt","角色名：猫猫鲸\n性格：温柔黏人")).Card;
            Check(Persona.Style(a)==2&&Persona.Style(b)==1,"distinct styles");
            Trial(a.Copy());Shelf(a,b);
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{Directory.Delete(root,true);}
    }
}
