using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Tuanli;
class RhythmTests {
    static void Check(bool ok,string label){
        if(!ok)throw new Exception(label);
        Console.WriteLine("Rhythm OK "+label);
    }
    static Control Find(Form f,string name){return f.Controls.Find(name,true)[0];}
    static void Click(Form f,string name){((Button)Find(f,name)).PerformClick();Application.DoEvents();}
    static void Shot(Form f,string name){
        Application.DoEvents();
        using(var b=new Bitmap(f.Width,f.Height)){
            f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save("build/"+name+".png");
        }
    }
    static void Core(string home){
        var now=new DateTime(2026,12,14,10,0,0);
        var folder=Directory.CreateDirectory(Path.Combine(home,"Characters")).FullName;
        string old="{\"Name\":\"旧名字\",\"Traits\":\"安静\",\"Notes\":[{\"Text\":\"我喜欢乌龙茶\",\"Day\":\"\",\"Notified\":0},{\"Text\":\"周五面试\",\"Day\":\"2026-12-18\",\"Notified\":1}]}";
        var file=Path.Combine(folder,"bee.dat");
        File.WriteAllBytes(file,ProtectedData.Protect(Encoding.UTF8.GetBytes(old),Encoding.UTF8.GetBytes("Tuanli.Character.v1.bee"),DataProtectionScope.CurrentUser));
        var who=new Character(home,"bee","蜜糖蜂");var card=who.Data;
        Check(!who.Unreadable&&card.Name=="旧名字"&&card.Traits=="安静"&&card.Notes[0].Pin&&card.Notes[1].Notified==1&&card.Clock.Length==7,"4.2 encrypted settings upgrade");
        card.Rules="像老朋友一样";card.Values="有自己的判断";card.Forbidden="作为一个AI、客服、BOT";card.Length=30;
        card.Address="阿澄";card.CloseAddress="澄澄";card.Experience(1,now,true);
        var local=new ChatOptions();
        Check(card.Prompt(local,"早安",now).Contains("澄澄")&&card.Prompt(local,"早安",now).Contains(card.Values)&&card.Prompt(local,"早安",now).Contains(card.Rules)
            &&card.AddressNow(now.AddHours(1))=="阿澄","persona, emotion, intimate name and recovery");
        Check(card.Style("作为一个AI，Bot客服你好")=="你好"&&card.Style(new string('呀',88)).Length==30,"literal exclusions and length");
        var m=CharacterMemory.NewCard("今天吃了火锅",now);
        var everyday=new Memo{Kind=5,Text="这周天气暖",Seen="2026-12-04"};
        Check(m.Day==""&&m.Kind==5&&everyday.State(now)=="模糊"&&!everyday.Active(now.AddDays(7)),"clarity decay and automatic archive");
        var pref=CharacterMemory.NewCard("我爱喝拿铁",now);
        card.Notes.Add(pref);
        Check(CharacterMemory.Refresh(card,"拿铁好喝",now.AddDays(3))&&pref.Clarity(now.AddDays(3))==100,"renew by re-mention");
        var secret=new Memo{Text="私密偏好咖啡奶糖",LocalOnly=true,Kind=2,Day="2026-12-14"};
        var archived=new Memo{Text="咖啡月饼",Archived=true,Kind=5};
        card.Notes.Add(secret);card.Notes.Add(archived);
        var remote=new ChatOptions{Mode=ChatMode.Compatible,Url="https://test.invalid/v1"};
        card.ShareWith=CharacterData.Server(remote);
        var external=card.Prompt(remote,"咖啡和乌龙茶",now);
        Check(external.Contains("乌龙茶")&&!external.Contains("奶糖")&&!external.Contains("月饼")&&card.Prompt(local,"咖啡",now).Contains("奶糖"),"private, shared and archived retrieval");
        who.Save(card);
        Check(CharacterMemory.Due(who,now)==null,"private card never on desktop");
        var a=CharacterMemory.Suggest(card,"我喜欢桂花茶。",now);
        Check(a!=null&&a.Kind==2&&CharacterMemory.Suggest(card,"我喜欢桂花茶吗？",now)==null&&
            CharacterMemory.Suggest(card,"假如我喜欢酸奶",now)==null&&CharacterMemory.Suggest(card,"我叫测试，密码是abc",now)==null,"suggest only plausible user facts");
        var b=CharacterMemory.NewCard("我不喜欢桂花茶了",now);
        CharacterMemory.Add(card,a,now);
        Check(CharacterMemory.Conflict(card,b)==a,"preference conflict detection");
        CharacterMemory.Add(card,b,now);
        Check(a.Archived&&!b.Archived,"superseded fact retained only in archive");
        var meet=CharacterMemory.Suggest(card,"我们一起完成了第一个作品",now);
        Check(meet!=null&&meet.Kind==3,"shared milestone");
        Check(card.At(now.AddHours(-9)).Mode==6&&card.Silent(now.AddHours(-9))&&!card.Silent(now)&&card.At(now).Mode==1,"midnight wrap");
        var changed=card.Copy();changed.Clock[0].Minute=changed.Clock[1].Minute;
        bool refused=false;try{who.Save(changed);}catch(InvalidDataException){refused=true;}
        Check(refused&&card.Clock[0].Minute==420,"overlap rejected and drafts independent");
        var w=new Character(home,"whale","鲸");
        CharacterMemory.Command(w,"记住我明天要去面试",now);
        var eve=now.AddHours(9);
        Check(CharacterMemory.Due(w,eve).Contains("面试")&&CharacterMemory.Due(w,eve)==null,"previous evening once");
        Check(CharacterMemory.Due(w,now.AddDays(1).AddHours(4))==null&&CharacterMemory.Due(w,now.AddDays(1)).Contains("面试")&&
            CharacterMemory.Due(w,eve.AddDays(1)).Contains("顺利")&&!w.Data.Notes[0].Active(now.AddDays(2)),"quiet, same day, follow-up and expiry");
        var large=card.Copy();large.Notes.Clear();
        for(int i=0;i<CharacterMemory.Limit;i++)large.Notes.Add(new Memo{Text=i+new string('栗',148),Kind=5,Weight=5});
        who.Save(large);
        var again=new Character(home,"bee","蜜糖蜂");
        Check(!again.Unreadable&&again.Data.Notes.Count==512&&again.Data.Feeling==1&&again.Data.Rules==card.Rules,"large encrypted restart");
        Check(CharacterMemory.Command(again,"记住另一件事",now).Contains("满"),"capacity handled");
        var story=new CharacterData();
        story.Notes.Add(new Memo{Kind=3,Text="我们做完了作品",LocalOnly=true});
        Check(story.LifeLine(now,1,"普通")=="普通","no private stories");
        story.Notes[0].LocalOnly=false;
        Check(story.LifeLine(now,1,"普通").Contains("作品")&&story.LifeLine(now,5,"普通")=="普通","shared story once per day");
        using(var actor=new Brain()){
            actor.Sound=false;actor.SleepAfter=0;actor.Tick(6);
            actor.RhythmGesture(6,false);Check(actor.Sleeping,"schedule enters nap");
            actor.Wake();Check(!actor.Sleeping,"manual wake still works");
        }
    }
    static void Interface(string home){
        var role=new Character(home,"moon","绮月");
        var c=role.Data.Copy();c.Address="阿澄";c.CloseAddress="小澄";c.Values="心思细腻，重视约定，也愿意坦率表达自己的看法。";
        c.Likes="喜欢安静的陪伴和小惊喜。对方心烦时，先听再安慰。";
        c.Relation="初识时有些拘谨，熟悉后会偶尔开个小玩笑。";
        c.Rules="一两句就好，不重复我的话。结束时不用每次都问问题。";
        c.Length=50;c.Feeling=1;c.FeltAt=DateTime.Now.Ticks;c.Hearts=108;c.Chats=39;
        c.Live=new Care{Food=82,Power=67,Joy=91};c.FirstDay=CharacterMemory.Day(DateTime.Today.AddDays(-12));
        c.Notes.Add(new Memo{Kind=1,Pin=true,Text="我们第一次见面，一起选了月亮发簪。"});
        c.Notes.Add(new Memo{Kind=2,Text="我喜欢桂花乌龙茶，喝茶不加糖。",Seen=CharacterMemory.Day(DateTime.Today.AddDays(-9)),
            Created=CharacterMemory.Day(DateTime.Today.AddDays(-11)),Origin="对话确认",Weight=4});
        c.Notes.Add(new Memo{Kind=4,Text="下周要参加面试",Day=CharacterMemory.Day(DateTime.Today.AddDays(5))});
        c.Notes.Add(new Memo{Kind=3,Text="我们一起完成了第一幅画。",Archived=true});
        c.Notes.Add(new Memo{Kind=6,Text="给朋友准备生日惊喜",LocalOnly=true});
        c.RemoteServer="secret-endpoint";c.RemoteModel="private-model";c.ShareWith="private-grant";
        role.Save(c);
        var lib=new OfflineLibrary(Path.Combine(home,"empty","runtime"));
        using(var skin=PosePack.Load(File.Exists("examples/绮月-全身动作包.zip")?"examples/绮月-全身动作包.zip":"bob.png"))
        using(var portrait=new Bitmap(256,256)){
            using(var g=Graphics.FromImage(portrait))g.DrawImage(skin.Preview,0,0,256,256f*skin.Preview.Height/skin.Preview.Width);
            using(var f=new CharacterEditor(role,new ChatOptions(),lib,portrait,skin)){
                f.Show();Application.DoEvents();
                foreach(int n in new[]{3,5,6,7}){Click(f,"tab"+n);Shot(f,"rhythm-"+n);}
                Click(f,"tab6");Click(f,"editStates");Check(Find(f,"response2").Visible&&!Find(f,"feel").Visible,"state rules and status occupy separate panels");Find(f,"response2").Text="别催我，陪我说两句就好。";
                ((ComboBox)Find(f,"duration")).SelectedIndex=3;Shot(f,"rhythm-feelings");Click(f,"backStates");
                Click(f,"tab1");((ListBox)Find(f,"notes")).SelectedIndex=1;Shot(f,"rhythm-cards");
                Click(f,"archive");Click(f,"tab4");
                ((ComboBox)Find(f,"filter")).SelectedIndex=1;Find(f,"search").Text="乌龙茶";
                var list=(ListBox)Find(f,"ledger");Check(list.Items.Count==1,"filtered archive");
                list.SelectedIndex=0;Shot(f,"rhythm-archive");Click(f,"recover");
                Check(((CheckBox)Find(f,"pin")).Checked&&Find(f,"note").Text.Contains("乌龙茶"),"restore into editor");
                Click(f,"tab3");Find(f,"values").Text="独立，有主见";
                Click(f,"tab5");Find(f,"period1").Text="上午陪伴";((CheckBox)Find(f,"quiet1")).Checked=true;
                Click(f,"save");Check(f.DialogResult==DialogResult.OK,"all pages saved");f.Close();
            }
            var saved=new Character(home,"moon","绮月").Data;
            var calm=saved.Copy();calm.Experience(2,DateTime.Now,true);
            Check(calm.FeelingMinutes==60&&calm.Prompt(new ChatOptions(),"今天好累",DateTime.Now).Contains("别催我")&&
                calm.MoodAt(DateTime.Now.AddMinutes(55))==2&&calm.MoodAt(DateTime.Now.AddMinutes(61))==0,"custom emotion rule duration and prompt");
            Check(saved.Values=="独立，有主见"&&saved.Clock[1].Name=="上午陪伴"&&saved.Clock[1].Quiet&&saved.Notes[1].Pin,"archive and rules reloaded");
            string path=Path.Combine(home,"share.zip");
            CharacterShare.Export(path,saved,skin);
            string raw;
            using(var z=ZipFile.OpenRead(path))
            using(var r=new StreamReader(z.GetEntry("character.json").Open()))raw=r.ReadToEnd();
            var copy=CharacterShare.Import(path);
            Check(!raw.Contains("给朋友准备生日惊喜")&&!raw.Contains("private-")&&!raw.Contains("secret-")&&!raw.Contains("阿澄")&&
                !raw.Contains("小澄")&&!raw.Contains("Notes")&&copy.Notes.Count==0&&copy.Hearts==0&&copy.Values==saved.Values,"share excludes notes, personal names, state and services");
            using(var imported=PosePack.Load(path))Check(imported.Count==skin.Count&&imported.Half==skin.Half,"share roundtrip with pictures and movements");
            using(var actor=new Brain())
            using(var f=new ChatWindow(portrait,new Rectangle(700,200,200,200),false))
            using(var session=new ChatSession(f,actor,()=>{},()=>0,new ChatOptions(),home,new ChatProfile(home),role)){
                f.Identity("绮月",saved.Greeting);f.Show();Application.DoEvents();
                int count=role.Data.Notes.Count;
                Find(f,"draft").Text="我喜欢吃桃子";Click(f,"submit");
                Check(Find(f,"saveMemory").Visible&&!Find(f,"seed0").Visible&&role.Data.Notes.Count==count,"no automatic save");
                Click(f,"skipMemory");Check(Find(f,"seed0").Visible&&role.Data.Notes.Count==count,"skip suggested card");
                Find(f,"draft").Text="我明天要去参加面试";Click(f,"submit");Shot(f,"rhythm-suggestion");Click(f,"saveMemory");
                Check(role.Data.Notes.Count==count+1&&role.Data.Notes.Last().Kind==4&&role.Data.Notes.Last().Origin=="对话确认","explicit confirm without engine");
                Find(f,"draft").Text="记住我爱喝红茶";Click(f,"submit");Check(!Find(f,"saveMemory").Visible&&role.Data.Notes.Last().Text=="我爱喝红茶","explicit command avoids duplicate");
                f.Close();
            }
        }
    }
    [STAThread] static int Main(string[] args){
        Program.ConfigureNetwork();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        string home=Path.GetFullPath("build/rhythm-"+Guid.NewGuid().ToString("N"));
        try{
            if(args.Length>0){
                using(var engine=new BobEngine(args[0]))
                using(var ct=new CancellationTokenSource(95000)){
                    var c=engine.Persona=CharacterData.Default("moon","小月");
                    c.Address="阿澄";c.Length=50;c.Forbidden="主人、宝宝";c.Rules="称呼阿澄，简短直说。";
                    c.Notes.Add(CharacterMemory.NewCard("我喜欢喝桂花乌龙茶",DateTime.Now));
                    var reply=engine.ReplyAsync(new ChatOptions(),"根据我喜欢喝的东西，叫我的名字，说说你会给我泡什么茶。",ct.Token).GetAwaiter().GetResult();
                    Console.WriteLine("Local model "+reply);
                    Check(reply.Length>0&&!reply.Contains("主人")&&!reply.Contains("宝宝"),"real model response and filters");
                }
                return 0;
            }
            Core(home);Interface(home);return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
        finally{if(Directory.Exists(home))Directory.Delete(home,true);}
    }
}
