using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Tuanli;

class CharacterTests {
    static void Test(bool ok,string label){
        if(!ok)throw new Exception(label);
        Console.WriteLine("Character OK "+label);
    }
    static T Field<T>(object o,string name){
        return (T)o.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(o);
    }
    static Control Find(Form f,string name){return f.Controls.Find(name,true)[0];}
    static void Click(Form f,string name){((Button)Find(f,name)).PerformClick();Application.DoEvents();}
    static void Capture(Form f,string name){
        Application.DoEvents();
        using(var b=new Bitmap(f.Width,f.Height)){
            f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save("build/"+name+".png");
        }
    }
    static void Send(Form f,string text){Find(f,"draft").Text=text;Click(f,"submit");}
    static void Record(string home){
        var now=new DateTime(2026,12,14,10,0,0);
        var a=new Character(home,"cat","团栗");
        Test(CharacterMemory.Command(a,"今天和我聊会儿",now)==null&&a.Data.Notes.Count==0,"no ambient recording");
        CharacterMemory.Command(a,"记住我叫橙子",now);
        CharacterMemory.Command(a,"请记住，我喜欢乌龙茶",now);
        CharacterMemory.Command(a,"记住我喜欢乌龙茶",now);
        CharacterMemory.Command(a,"记住我星期五要面试",now);
        Test(a.Data.Notes.Count==3&&a.Data.Notes[2].Day=="2026-12-18","explicit memory, duplicate and date");
        a=new Character(home,"cat","团栗");
        Test(!a.Unreadable&&CharacterMemory.Command(a,"我叫什么？",now).Contains("橙子"),"encrypted restart and targeted recall");
        var b=new Character(home,"whale","海盐鲸");
        Test(!CharacterMemory.Command(b,"你记得什么？",now).Contains("橙子"),"no cross-role disclosure");
        Test(!System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(home,"Characters","cat.dat"))).Contains("乌龙茶"),"encrypted record");
        var local=new ChatOptions();
        var remote=new ChatOptions{Mode=ChatMode.Compatible,Url="https://example.invalid/v1"};
        Test(a.Data.Prompt(local,"喜欢什么？",now).Contains("乌龙茶")&&!a.Data.Prompt(remote,"喜欢什么？",now).Contains("乌龙茶"),"remote memory off by default");
        var custom=a.Data.Copy();
        custom.ShareWith=CharacterData.Server(remote);
        custom.RemoteModel="unit-model-2";custom.RemoteServer=custom.ShareWith;custom.Local="qwen3-06";a.Save(custom);
        Test(a.Data.Prompt(remote,"喜欢什么？",now).Contains("乌龙茶")&&a.Data.Effective(remote).Model=="unit-model-2"&&
            a.Data.Effective(local).LocalId=="qwen3-06","authorized memory and per-role models");
        remote.Url="https://other.invalid/v1";
        Test(!a.Data.Prompt(remote,"喜欢什么？",now).Contains("乌龙茶")&&a.Data.Effective(remote).Model==remote.Model,"new provider requires separate opt-in");
        Test(CharacterMemory.Due(a,now)==null&&CharacterMemory.Due(a,now.AddDays(4)).Contains("面试")&&
             CharacterMemory.Due(a,now.AddDays(4))==null&&CharacterMemory.Due(a,now.AddDays(4).AddHours(9)).Contains("顺利"),"event and evening check-in");
        a=new Character(home,"cat","团栗");
        Test(CharacterMemory.Due(a,now.AddDays(4).AddHours(9))==null,"no reminder replay after restart");
        CharacterMemory.Command(a,"忘记我喜欢乌龙茶",now);
        Test(!a.Data.Prompt(local,"喜欢什么？",now).Contains("乌龙茶"),"forget memory");
        custom=a.Data.Copy();custom.Remember=false;a.Save(custom);
        Test(!a.Data.Prompt(local,"我叫",now).Contains("橙子")&&CharacterMemory.Command(a,"记住测试",now).Contains("关闭"),"disable memory");
        File.WriteAllText(Path.Combine(home,"Characters","cat.dat"),"invalid");
        a=new Character(home,"cat","团栗");
        Test(a.Unreadable&&a.Data.Notes.Count==0&&CharacterMemory.Command(a,"记住其他",now).Contains("没有读到"),"damaged file stays intact");
    }
    static void Edit(string home){
        var store=new Character(home,"custom","绮月");
        var opt=new ChatOptions();
        var lib=new OfflineLibrary(Path.Combine(home,"offline","runtime"));
        using(var pack=PosePack.Load(File.Exists("examples/绮月-全身动作包.zip")?"examples/绮月-全身动作包.zip":"bob.png"))
        using(var avatar=new Bitmap(256,256))
        using(var form=new CharacterEditor(store,opt,lib,avatar)){
            using(var g=Graphics.FromImage(avatar))g.DrawImage(pack.Preview,0,0,256,256f*pack.Preview.Height/pack.Preview.Width);
            form.Show();Application.DoEvents();
            Find(form,"name").Text="小月";Find(form,"address").Text="阿澄";
            Find(form,"identity").Text="住在月桂树下的兔耳小仙子，陪我写作、读书和整理灵感。";
            ((ComboBox)Find(form,"templates")).SelectedIndex=5;
            Test(Find(form,"identity").Text.Contains("月桂")&&Find(form,"tone").Text.Contains("古意"),"tone template preserves identity");
            Find(form,"interests").Text="古诗、赏月、桂花糕";
            Find(form,"phrase").Text="不急，慢慢来。";
            Find(form,"welcome").Text="今夜的月亮很亮，想听个故事吗？";
            Capture(form,"character-persona");
            Click(form,"tab1");
            Find(form,"note").Text="我喜欢桂花乌龙茶，喝茶不加糖。";Click(form,"addNote");
            Find(form,"note").Text="下周五要参加面试。";((CheckBox)Find(form,"dated")).Checked=true;
            ((DateTimePicker)Find(form,"date")).Value=new DateTime(2026,12,25);
            Click(form,"addNote");
            ((ListBox)Find(form,"notes")).SelectedIndex=0;
            Find(form,"note").Text="我喜欢乌龙茶，喝茶不加糖。";Click(form,"addNote");
            ((ListBox)Find(form,"notes")).SelectedIndex=1;
            Capture(form,"character-memory");
            Click(form,"tab2");((ComboBox)Find(form,"frequency")).SelectedIndex=1;Capture(form,"character-preferences");
            Click(form,"save");Test(form.DialogResult==DialogResult.OK,"save settings");form.Close();
        }
        var restored=new Character(home,"custom","绮月");
        Test(!restored.Unreadable&&restored.Data.Name=="小月"&&restored.Data.Interval==900&&restored.Data.Address=="阿澄"&&
            restored.Data.Notes.Count==2&&restored.Data.Notes[0].Text.StartsWith("我喜欢乌龙茶")&&restored.Data.Notes[1].Day=="2026-12-25","all edits persist");
        using(var form=new CharacterEditor(restored,opt,lib,null)){
            form.Show();Application.DoEvents();Click(form,"tab1");((ListBox)Find(form,"notes")).SelectedIndex=0;
            Click(form,"deleteNote");Click(form,"cancel");form.Close();
            Test(restored.Data.Notes.Count==2,"cancel preserves notes");
        }
        using(var form=new CharacterEditor(restored,opt,lib,null)){
            form.Show();Application.DoEvents();Click(form,"tab1");((ListBox)Find(form,"notes")).SelectedIndex=0;
            Click(form,"deleteNote");Click(form,"save");form.Close();
            Test(restored.Data.Notes.Count==1,"delete selected note");
        }
    }
    static void Desktop(string home){
        string path=File.Exists("examples/绮月-全身动作包.zip")?"examples/绮月-全身动作包.zip":"bob.png";
        string poseId;
        using(var gate=new EventWaitHandle(false,EventResetMode.AutoReset)){
            var settings=new Settings(home);
            using(var p=new Pet(gate,settings)){
                p.Show();Application.DoEvents();p.Command("chat",0);
                var ids=new HashSet<string>();
                for(int i=0;i<5;i++){
                    p.Command("friend",i);Application.DoEvents();
                    var win=Field<ChatWindow>(p,"chat");var role=Field<Character>(p,"role");
                    Test(win.Visible&&win.Text.Contains(settings.Book.Name(i))&&settings.Book.Selected==i&&ids.Add(role.Id),"identity "+i);
                    if(i==0)Capture(win,"character-cat");
                }
                using(var binding=Rig.Template(false))p.ApplySkin(path,"auto",false,binding.Encode());Application.DoEvents();
                var actor=Field<Brain>(p,"brain");var window=Field<ChatWindow>(p,"chat");
                var live=Field<Character>(p,"role");poseId=live.Id;
                Test(actor.Skin!=null&&ids.Add(poseId)&&window.Visible&&window.Text.Contains(live.Data.Name),"skin chat keeps pose");
                Capture(window,"character-chat");
                using(var timer=new System.Windows.Forms.Timer{Interval=100}){
                    timer.Tick+=delegate{
                        var f=Application.OpenForms["characterEditor"];if(f==null)return;
                        timer.Stop();Find(f,"name").Text="月儿";Find(f,"address").Text="小伙伴";Click(f,"save");
                    };
                    timer.Start();Click(window,"character");
                }
                Test(window.Text.Contains("月儿"),"in-chat edit refreshes title");
                Send(window,"记住我喜欢桃子");Send(window,"我喜欢什么？");Send(window,"月儿，击掌");
                Test(live.Data.Notes.Count==1&&actor.State==Mood.Five,"memory and action without a model");
                Send(window,"陪我工作");Test(actor.Time-actor.LastStrokeKey<.2,"typing animation");
                Send(window,"跳支舞");Test(actor.State==Mood.Happy,"dance");
                Capture(window,"character-example");
                p.Command("center",0);Capture(Field<Studio>(p,"hub"),"character-hub");
                p.Close();
            }
            using(var p=new Pet(gate,new Settings(home))){
                p.Show();Application.DoEvents();var role=Field<Character>(p,"role");
                Test(Field<Brain>(p,"brain").Skin.Skeleton!=null,"rig restored with character");
                Test(role.Id==poseId&&role.Data.Name=="月儿"&&role.Data.Notes.Count==1,"relaunch binds same custom image");
                p.Command("friend",4);
                Test(Field<Character>(p,"role").Data.Notes.Count==0,"built-in profile untouched");
                p.Close();
            }
        }
    }
    [STAThread] static int Main(string[] args){
        Program.ConfigureNetwork();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        string temp=Path.GetFullPath("build/role-"+Guid.NewGuid().ToString("N"));
        try{
            if(args.Length==1){
                using(var engine=new BobEngine(args[0]))
                using(var timeout=new CancellationTokenSource(95000)){
                    engine.Persona=CharacterData.Default("cat","小月");
                    engine.Persona.Address="阿澄";engine.Persona.Tone="温柔简短，回答时称呼用户为阿澄";
                    string answer=engine.ReplyAsync(new ChatOptions(),"请只告诉我你的名字和你对我的称呼。",timeout.Token).GetAwaiter().GetResult();
                    Test(answer.Length>0&&!answer.Contains("鲍勃"),"real offline role reply");Console.WriteLine(answer);
                }
                return 0;
            }
            Record(Path.Combine(temp,"memo"));Edit(Path.Combine(temp,"editor"));Desktop(Path.Combine(temp,"desktop"));
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
        finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
    }
}

