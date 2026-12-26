using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Security.Cryptography;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Tuanli;

internal static class DiaryTests {
    static readonly DateTime Monday=new DateTime(2026,12,14,10,0,0);
    static string root;
    static void Check(bool ok,string label){if(!ok)throw new Exception("Diary: "+label);}
    static void History(){
        var role=new Character(root,"whale","海盐鲸");
        var c=role.Data.Copy();var before=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(c);
        var legacy=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(before);
        legacy.Remove("Diary");legacy["Address"]="留住旧称呼";
        Directory.CreateDirectory(Path.Combine(root,"Characters"));
        string path=Path.Combine(root,"Characters","whale.dat");
        File.WriteAllBytes(path,ProtectedData.Protect(Encoding.UTF8.GetBytes(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(legacy)),
            Encoding.UTF8.GetBytes("Tuanli.Character.v1.whale"),DataProtectionScope.CurrentUser));
        role=new Character(root,"whale","旧角色");
        Check(!role.Unreadable&&role.Data.Address=="留住旧称呼"&&role.Data.Diary.Pages.Count==0,"5.x upgrade");
        var opts=new ChatOptions();
        role.Observe("秘密，不要记住咖啡",Monday);Check(role.Data.Diary.Pages.Count==0,"private");
        role.Observe("今天聊聊声音吧 confidential-raw",Monday);
        c=role.Data.Copy();c.MarkMoment(Moment.Pat,Monday);role.Save(c);
        Check(!role.Data.Diary.Export("").Contains("confidential")&&role.Data.Diary.Pages.Single().Has(Moment.Voice),"categories only");
        Check(c.Diary.Due(Monday.AddHours(11))==null&&c.Diary.Due(Monday.AddHours(12))!=null,"hour");
        var next=Monday.AddDays(1);
        DiaryWriter.Prepare(role,next,opts,true);
        var day=role.Data.Diary.Pages.Single();
        Check(day.Text.Contains("头")&&day.Origin=="本机整理"&&role.Data.Diary.Due(next)==null,"recovery");
        var read=new Character(root,"whale","test");
        Check(!read.Unreadable&&read.Data.Diary.Pages.Single().Text==day.Text&&!Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains("头顶"),"encrypted restart");
        Check(new Character(root,"cat","小猫").Data.Diary.Pages.Count==0,"per character");
        var export=new CharacterData();CharacterShare.Snapshot(read.Data).Apply(export);
        Check(export.Diary.Pages.Count==0&&export.Diary.WritingScope=="","share isolation");
        c=read.Data.Copy();c.Diary.Pages[0].Text="only a draft";c.Diary.Delete(day.Day,Monday);c.MarkMoment(Moment.Pat,Monday);
        Check(c.Diary.Pages.Count==0&&read.Data.Diary.Pages.Single().Text==day.Text,"delete and draft isolation");
        c.Remember=false;c.JournalChat("音乐",next);Check(c.Diary.Pages.Count==0,"memory off");
        Console.WriteLine("Diary OK migration, DPAPI, catch-up, deletion, private and per-role isolation");
    }
    static void Growth(){
        var c=CharacterData.Default("cat","团栗");c.UseClock=false;
        for(int i=0;i<8;i++)c.MarkMoment(Moment.Play,Monday.AddDays(-4));
        Check(c.HabitsAt(Monday).Length==0,"no click farming");
        c.MarkMoment(Moment.Play,Monday.AddDays(-3));c.MarkMoment(Moment.Play,Monday.AddDays(-2));
        Check(c.HabitsAt(Monday).Single().Contains("玩球")&&c.HabitsAt(Monday.AddDays(31)).Length==0,"interest decay");
        Check(c.Aim(Monday).Activity==Pastime.Ball&&c.Planned(Monday)==Pastime.Ball,"goal selection");
        c.RecordActivity(Pastime.Ball,Monday);c.RecordActivity(Pastime.Ball,Monday);
        Check(c.Aim(Monday).Count==1&&c.Planned(Monday)==Pastime.None,"one day");
        c.MarkMoment(Moment.Play,Monday.AddDays(1));c.RecordActivity(Pastime.Ball,Monday.AddDays(2));
        Check(c.Aim(Monday.AddDays(2)).Done&&c.Aim(Monday.AddDays(7)).Count==0,"weekly goal");
        c.Diary.Goals=false;Check(c.Planned(Monday)==Pastime.None,"goal toggle");c.Diary.Goals=true;
        Check(c.WishLine(Monday.AddHours(13))==null&&c.WishLine(Monday)!=null&&c.WishLine(Monday)==null,"daily invitation");
        c.JournalChat("别再问了",Monday.AddDays(1));Check(c.WishLine(Monday.AddDays(1))==null,"dismiss");
        c.ChangeEmotion(Monday,70,0);int upset=c.Heart(Monday)[3];
        c.ChangeEmotion(Monday.AddMinutes(1),0,65);
        Check(upset>c.Heart(Monday.AddMinutes(1))[3]&&c.Heart(Monday.AddMinutes(1))[1]>50,"reassurance");
        c.Feel=false;Check(c.Heart(Monday).All(x=>x==0)&&c.LivingFace(Monday)==Affect.Neutral,"emotion disabled");
        var older=CharacterData.Default("whale","鲸");
        for(int i=50;i<56;i++)older.MarkMoment(Moment.Pat,Monday.AddDays(-i));
        Check(older.HabitsAt(Monday).Length==0&&older.Disposition(Monday)==2&&older.Traits.Contains("沉稳"),"long-term change without overwriting persona");
        older.Diary.Growth=false;Check(older.Disposition(Monday)==0,"growth pause");
        var a=CharacterMemory.NewCard("我喜欢冰咖啡",Monday);var b=CharacterMemory.NewCard("出门会带咖啡杯",Monday);
        var secret=CharacterMemory.NewCard("私密咖啡代号",Monday);
        c.Notes.AddRange(new[]{a,b,secret});
        Check(CharacterMemory.Related(c.Notes,"冰咖",Monday).SequenceEqual(new[]{a,b}),"one hop");
        Check(!CharacterMemory.Neighbors(c.Notes,a,Monday.AddDays(20)).Any(),"old private or expired");
        Console.WriteLine("Diary OK goals, mood axes, recovery, daily limits, habit learning and related memories");
    }
    static void Model(){
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        try{
            var opt=new ChatOptions{Mode=ChatMode.Compatible,Url="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/v1",Model="test"};
            var role=new Character(root,"demo","海盐鲸");var c=role.Data.Copy();
            c.Notes.Add(CharacterMemory.NewCard("私密 OMIT-1",Monday));
            c.Diary.Page("2026-12-01").Text="OMIT-2";
            c.JournalChat("聊音乐 OMIT-3",Monday);
            var night=Monday.AddHours(13);
            Check(!DiaryWriter.Authorized(c,opt)&&!c.Prompt(opt,"聊天",night).Contains("本周自己的"),"opt in only");
            c.Diary.WritingScope=Opening.Scope(c,opt);role.Save(c);
            var changed=opt.Copy();changed.Model="changed";
            Check(!DiaryWriter.Authorized(c,changed),"model boundary");
            changed=opt.Copy();changed.Key="test-2";
            Check(!DiaryWriter.Authorized(c,changed),"credential boundary");
            var page=DiaryWriter.Prepare(role,night,opt,true);
            Check(page!=null&&role.Data.Diary.Attempt==page.Day,"reserve model");
            var task=Task.Run(delegate{
                using(var socket=listener.AcceptTcpClient())
                using(var stream=socket.GetStream())
                using(var reader=new StreamReader(stream,Encoding.ASCII)){
                    string line;int length=0;stream.ReadTimeout=6000;
                    while(!String.IsNullOrEmpty(line=reader.ReadLine())){
                        if(line.StartsWith("Content-Length: "))length=int.Parse(line.Substring(16));
                        if(line.StartsWith("Expect: 100-continue",StringComparison.OrdinalIgnoreCase)){
                            var ack=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");stream.Write(ack,0,ack.Length);
                        }
                    }
                    char[] body=new char[length];reader.ReadBlock(body,0,length);
                    Check(!new string(body).Contains("OMIT-")&&new string(body).Contains("2026-12-14"),"prompt minimization");
                    var payload=Encoding.UTF8.GetBytes("{\"choices\":[{\"message\":{\"content\":\"我觉得心里很宁静。我想留一首安静的歌。\"}}]}");
                    var head=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: "+payload.Length+"\r\nConnection: close\r\n\r\n");
                    stream.Write(head,0,head.Length);stream.Write(payload,0,payload.Length);
                }
            });
            using(var ct=new CancellationTokenSource(9000)){
                var message=DiaryWriter.Generate(role.Data,opt,page,new OfflineLibrary(root),ct.Token).GetAwaiter().GetResult();
                task.GetAwaiter().GetResult();
                Check(message.StartsWith(page.Lead())&&message.Contains("我想留")&&!DiaryWriter.Reflection("我摸了摸你的头。我想看书。")&&
                    !DiaryWriter.Reflection("我坐在窗边。我想看书。"),"grounded events and reflection");
                Check(!DiaryWriter.Finish(role,changed,page,message)&&DiaryWriter.Finish(role,opt,page,message)&&
                    role.Data.Diary.On(page.Day).Text.Contains("音乐"),"scope and response");
                Check(!DiaryWriter.Finish(role,opt,page,"不要覆盖"),"late result");
            }
            c=role.Data.Copy();c.MarkMoment(Moment.Talk,Monday.AddDays(-1));role.Save(c);
            Check(DiaryWriter.Prepare(role,night,opt,true)==null&&role.Data.Diary.Due(night)==null,"daily limit and fallback");
        }finally{listener.Stop();}
        Console.WriteLine("Diary OK simulated model, scoped consent, late result, once per day and minimal payload");
    }
    static T Get<T>(Control form,string id) where T:Control{return (T)form.Controls.Find(id,true).Single();}
    static void Click(Control f,string name){Get<Button>(f,name).PerformClick();Application.DoEvents();}
    static void Capture(Form form,string file){
        using(var image=new Bitmap(form.Width,form.Height)){
            form.DrawToBitmap(image,new Rectangle(Point.Empty,form.Size));image.Save("build/"+file+".png",System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static void UI(){
        var now=DateTime.Now;var c=CharacterData.Default("whale","海盐鲸");
        c.Hearts=163;c.ChangeEmotion(now,0,72);
        for(int i=1;i<=10;i+=2){
            c.JournalChat("聊聊音乐",now.AddDays(-i));c.MarkMoment(Moment.Pat,now.AddDays(-i));
            c.Diary.On(CharacterMemory.Day(now.AddDays(-i))).Text="今天聊起了音乐。";
        }
        c.JournalChat("声音好听吗？",now);c.MarkMoment(Moment.Pat,now);
        using(var f=new CharacterEditor.DiaryStudio(c,new ChatOptions(),new OfflineLibrary(root),false)){
            f.Opacity=0;f.Show();Application.DoEvents();
            Click(f,"compose");Check(Get<TextBox>(f,"entry").Text.Contains("声音"),"local writing");
            Capture(f,"diary-home");
            Get<TextBox>(f,"entry").Text="修改过的正文";Click(f,"prevMonth");Click(f,"today");
            Check(Get<TextBox>(f,"entry").Text=="修改过的正文","date changes preserve text");
            Click(f,"diaryTab1");Capture(f,"diary-heart");
            Click(f,"diaryTab2");Capture(f,"diary-settings");
            Get<ComboBox>(f,"hour").SelectedIndex=3;
            Get<CheckBox>(f,"automatic").Checked=true;Click(f,"done");
            Check(c.Diary.Hour==21&&c.Diary.WritingScope.Length==64&&c.Diary.Export("测试").Contains("修改过的正文"),"settings export");
        }
        Console.WriteLine("Diary OK calendar, editing, opt-in, local generation and export");
    }
    static void Live(){
        string dir=Directory.CreateDirectory(Path.Combine(root,"live")).FullName;
        var config=new Settings(dir);config.Save(new Point(40,80));
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var pet=new Pet(signal,config)){
            pet.Opacity=0;pet.Show();Application.DoEvents();
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            var role=(Character)typeof(Pet).GetField("role",flags).GetValue(pet);
            var brain=(Brain)typeof(Pet).GetField("brain",flags).GetValue(pet);
            brain.Sound=false;brain.HighFive(1);
            string day=CharacterMemory.Day(DateTime.Now);
            Check(role.Data.Diary.On(day).Has(Moment.Five),"desktop interaction");
            var next=role.Data.Copy();next.MarkMoment(Moment.Pat,DateTime.Today.AddDays(-1));role.Save(next);
            typeof(Pet).GetField("diaryCheck",flags).SetValue(pet,0.0);
            typeof(Pet).GetMethod("DiaryTick",flags).Invoke(pet,new object[]{DateTime.Now});
            if(role.Data.Diary.On(CharacterMemory.Day(DateTime.Today.AddDays(-1))).Text==""){
                typeof(Pet).GetField("diaryCheck",flags).SetValue(pet,0.0);
                typeof(Pet).GetMethod("DiaryTick",flags).Invoke(pet,new object[]{DateTime.Now});
            }
            Check(role.Data.Diary.On(CharacterMemory.Day(DateTime.Today.AddDays(-1))).Text!="","clock catch-up");
            pet.Command("center",0);
            pet.BeginInvoke((Action)delegate{
                var editor=Application.OpenForms["diaryStudio"];
                Get<TextBox>(editor,"entry").Text="直接保存";Click(editor,"done");
            });
            pet.Command("diary",0);
            Check(role.Data.Diary.On(day).Text=="直接保存","studio entry");
            pet.BeginInvoke((Action)delegate{
                var editor=Application.OpenForms["characterEditor"];
                editor.BeginInvoke((Action)delegate{
                    var journal=Application.OpenForms["diaryStudio"];
                    Get<TextBox>(journal,"entry").Text="未保存";Click(journal,"done");
                });
                Click(editor,"journal");Click(editor,"cancel");
            });
            pet.Command("character",0);
            Check(role.Data.Diary.On(day).Text=="直接保存","nested cancel");
            pet.Close();
        }
        Console.WriteLine("Diary OK desktop activity, timer and both editor routes");
    }
    [STAThread]static int Main(){
        try{
            Application.EnableVisualStyles();Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            root=Directory.CreateDirectory("build/journal-"+Guid.NewGuid().ToString("N")).FullName;
            History();Growth();Model();UI();Live();return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
