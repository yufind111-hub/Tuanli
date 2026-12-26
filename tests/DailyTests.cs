using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Reflection;
using System.Linq;
using Tuanli;
class DailyTests {
    static readonly DateTime now=new DateTime(2026,12,21,10,0,0);
    static string root;
    static void Check(bool pass,string text){if(!pass)throw new Exception(text);}
    static T Field<T>(object item,string name){return (T)item.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(item);}
    static void Set(object item,string name,object value){item.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(item,value);}
    static void State(){
        var old=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<CharacterData>("{\"Name\":\"团栗\",\"Frequency\":1}");
        old.CheckLife();
        Check(old.OwnLife&&old.NextDayCare&&old.OpeningScope==""&&old.OpeningLimit==3&&old.Frequency==1,"v4 defaults");
        var c=CharacterData.Default("whale","小鲸鱼");c.VoiceStyle=2;c.FeelingMinutes=60;
        c.Listen("你胖了",now);c.Listen("你胖了",now);
        Check(c.ToneAt(now)=="有点生气"&&c.ToneAt(now.AddMinutes(32))=="还在闹别扭"&&c.ToneAt(now.AddMinutes(54))=="慢慢消气"&&c.TemperAt(now.AddMinutes(61))==0,"decay");
        c.Listen("对不起",now.AddMinutes(5));Check(c.TemperAt(now.AddMinutes(5))<20,"soothe");
        c.Listen("抱抱",now.AddMinutes(6));Check(c.ToneAt(now.AddMinutes(6))=="安心又开心","comfort");
        c.Feel=false;Check(c.ToneAt(now)=="平静"&&!c.ConcernDue(now),"off");c.Feel=true;
        c.Hearts=0;int early=c.TalkDelay();c.Hearts=235;c.CloseAddress="老朋友";
        Check(c.TalkDelay()<early&&c.AddressNow(now)=="老朋友"&&c.Missing(now.AddHours(5)),"growing bond");
        c.Live=new Care();c.VoiceStyle=3;Check(c.ChooseActivity(now.AddDays(1),0)==Pastime.Ball,"playful");
        c.VoiceStyle=4;Check(c.ChooseActivity(now.AddDays(1),0)==Pastime.Watch,"calm");
        c.VoiceStyle=2;Check(c.ChooseActivity(now.AddDays(1),0)==Pastime.Tidy,"proud");
        c.Live.Food=22;Check(c.ChooseActivity(now,0)==Pastime.Snack,"hungry");
        c.Live.Power=12;Check(c.ChooseActivity(now,0)==Pastime.Nap,"tired");
        Console.WriteLine("Daily OK emotion decay and repair, temperament, needs, longing and relationship cadence");
    }
    static void Follow(){
        var role=new Character(root,"test","陪伴");var c=role.Data.Copy();c.UseClock=false;c.Frequency=2;role.Save(c);
        role.Observe("我今天心情不好",now);
        Check(role.Data.Concern==1&&!role.Data.ConcernDue(now)&&role.FollowUp(now.AddHours(21))==null,"not same day or night");
        var reopen=new Character(root,"test","陪伴");Check(!reopen.Unreadable,"decrypt");
        Check(reopen.FollowUp(now.AddDays(1)).Contains("心情"),"care on next day");
        role=new Character(root,"test","陪伴");Check(role.FollowUp(now.AddDays(1))==null,"once only");
        role.Observe("我好累",now.AddDays(2));role.Observe("好多了",now.AddDays(2).AddMinutes(20));
        Check(role.Data.MoodAt(now.AddDays(2).AddMinutes(20))!=2&&role.FollowUp(now.AddDays(3))==null,"resolved");
        c=role.Data.Copy();c.Listen("我今天很紧张",now);Check(c.Concern==2,"concern kind");
        c.Frequency=0;Check(!c.ConcernDue(now.AddDays(1)),"inactive");
        c.Frequency=2;c.UseClock=true;foreach(var r in c.Clock)r.Quiet=true;
        Check(!c.ConcernDue(now.AddDays(1)),"quiet");c.UseClock=false;
        c.Listen("别再问了",now.AddHours(1));Check(c.Concern==0,"cancel");
        c.Listen("私密，我今天心情不好",now);Check(c.Concern==0,"ignore private statements");
        c.Remember=false;c.Listen("我难过",now);Check(c.Concern==0,"memory off");
        Console.WriteLine("Daily OK encrypted restart, next-day care, quiet hours, resolved, private, forget and once-only");
    }
    static void Acts(){
        using(var sheet=new Bitmap(1230,694))
        using(var dc=Graphics.FromImage(sheet))
        using(var art=new CatArt())
        using(var font=new Font("Microsoft YaHei UI",14,FontStyle.Bold)){
            dc.Clear(Color.FromArgb(243,246,245));
            for(int n=1;n<=5;n++){
                var task=(Pastime)n;
                using(var brain=new Brain(new Random(18)){Friend=Companion.Whale,Sound=false,SleepAfter=0}){
                    int count=0,rewards=0;
                    brain.Interacted=m=>{if(m==Mood.Pet||m==Mood.Play||m==Mood.Feed||m==Mood.Five)rewards++;};
                    brain.FinishedActivity=a=>{Check(a==task,"wrong activity");count++;};
                    Check(brain.BeginActivity(task),"start "+task);
                    int x=(n-1)%3*410+(n>3?205:0),y=(n-1)/3*347;
                    double scene=new[]{0.0,.39,3.7,.98,.20,1.55}[n];
                    for(int t=0;t<scene*60;t++)brain.Tick(1.0/60);
                    var save=dc.Save();dc.TranslateTransform(x+15,y+1);
                    art.Frame(dc,380,305,brain,0,0);dc.Restore(save);
                    string label=Brain.PastimeNames[n];
                    dc.DrawString(label,font,Brushes.Teal,x+205-dc.MeasureString(label,font).Width/2,y+306);
                    for(int t=0;t<1200&&count==0;t++)brain.Tick(1.0/60);
                    Check(count==1&&rewards==0&&brain.PastimeNow==Pastime.None,"finish without reward "+task);
                }
            }
            sheet.Save("build/daily.png",System.Drawing.Imaging.ImageFormat.Png);
        }
        using(var brain=new Brain{Sound=false}){
            brain.QuietTime=true;Check(!brain.BeginActivity(Pastime.Snack),"quiet");brain.QuietTime=false;
            brain.BeginActivity(Pastime.Tidy);brain.Key();Check(brain.PastimeNow==Pastime.None,"typing interrupts");
            brain.BeginActivity(Pastime.Nap);brain.Tick(3);brain.Wake();Check(!brain.Sleeping&&brain.PastimeNow==Pastime.None,"wake");
        }
        var care=new Care{Power=35,Food=32,Joy=30};
        var book=new Life();int before=book.Coins;
        foreach(var task in new[]{Pastime.Nap,Pastime.Snack,Pastime.Ball})Pet.SelfCare(care,task);
        Check(care.Power>35&&care.Joy>30&&care.Food>32&&care.Bond==0&&care.Games==0&&care.Meals==0&&book.Coins==before,"no extra awards");
        book.Dispose();
        Console.WriteLine("Daily OK five activities, animation completion, user interruption and no growth farming");
    }
    static void Context(){
        var service=new ChatOptions{Mode=ChatMode.Compatible,Url="https://example.invalid/v1",Model="unit"};
        var role=new Character(root,"model","伙伴");var c=role.Data.Copy();c.UseClock=false;c.Frequency=2;
        var record=new ChatRecord();record.Bind(service,c);
        record.Recent=new[]{"discard1","discard2","模型话题","上一轮回答"};record.RecentAt=now.Ticks;
        Check(Opening.Context(c,service,record,now)==null,"default disabled");
        c.OpeningScope=Opening.Scope(c,service);c.OpeningLimit=1;
        Check(Opening.Context(c,service,record,now).Recent.Length==2,"one exchange");
        var stop=c.Copy();stop.Listen("别再问了",now.AddMinutes(1));
        Check(Opening.Context(stop,service,record,now.AddMinutes(2))==null,"do not reopen dismissed topic");
        stop.Feel=false;stop.Listen("别问了",now.AddMinutes(3));Check(stop.TopicClosedAt==now.AddMinutes(3).Ticks,"stop even if emotions off");
        record.Recent[2]="我今天好累";Check(Opening.Context(c,service,record,now)==null,"keep care local");
        record.Recent[2]="模型话题";
        service.Model="changed";Check(!Opening.Allowed(c,service,now),"model changed");service.Model="unit";
        Check(Opening.Context(c,service,record,now.AddDays(8))==null,"old history");
        role.Save(c);Check(Opening.Reserve(role,service,now),"reserve");
        Check(!Opening.Reserve(new Character(root,"model","伙伴"),service,now.AddHours(2)),"persistent limit");
        Check(Opening.Context(role.Data,service,record,now.AddDays(1))==null,"one attempt per exchange");
        record.RecentAt=now.AddHours(1).Ticks;
        Check(Opening.Context(role.Data,service,record,now.AddDays(1))!=null,"new exchange eligible");
        Check(Opening.Reserve(role,service,now.AddDays(1)),"new day");
        var share=new CharacterData();CharacterShare.Snapshot(c).Apply(share);
        Check(share.OpeningScope==""&&share.Concern==0&&share.ActivityIds.Length==0,"no consent transfer");
        Console.WriteLine("Daily OK consent boundaries, latest exchange, stale history, quota, rollover and export isolation");
    }
    static void Mock(){
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        try{
            var opt=new ChatOptions{Mode=ChatMode.Compatible,Url="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/v1",Model="mock"};
            var actor=CharacterData.Default("whale","模拟");actor.UseClock=false;actor.Frequency=2;
            actor.Notes.Add(new Memo{Text="do-not-include",Kind=6});
            actor.OpeningScope=Opening.Scope(actor,opt);
            var r=new ChatRecord{Recent=new[]{"old-input","old-response","test-topic","test-reply"},RecentAt=now.Ticks,
                Scope=actor.OpeningScope,LastUser="do-not-include",Draft="unsent"};
            var sample=Opening.Context(actor,opt,r,now);
            var serve=Task.Run(delegate{
                for(int call=0;call<2;call++)
                using(var socket=listener.AcceptTcpClient())
                using(var stream=socket.GetStream())
                using(var reader=new StreamReader(stream,Encoding.ASCII)){
                    string line;int length=0;stream.ReadTimeout=6000;
                    while(!String.IsNullOrEmpty(line=reader.ReadLine())){
                        if(line.StartsWith("Content-Length: "))length=int.Parse(line.Substring(16));
                        if(line.StartsWith("Expect: 100-continue",StringComparison.OrdinalIgnoreCase)){
                            byte[] ack=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");stream.Write(ack,0,ack.Length);
                        }
                    }
                    char[] body=new char[length];reader.ReadBlock(body,0,length);string request=new string(body);
                    Check(request.Contains("test-topic")&&request.Contains("test-reply")&&!request.Contains("old-input")&&!request.Contains("unsent")&&!request.Contains("do-not-include"),"request minimization");
                    if(call==1){
                        var json=new System.Web.Script.Serialization.JavaScriptSerializer();
                        var messages=(object[])((System.Collections.Generic.Dictionary<string,object>)json.DeserializeObject(request))["messages"];
                        var roles=messages.Select(m=>((System.Collections.Generic.Dictionary<string,object>)m)["role"].ToString());
                        Check(String.Join(",",roles)=="system,user,assistant,user"&&request.Contains("accepted-opening")&&request.Contains("user-response"),"alternating continuation");
                    }
                    var payload=Encoding.UTF8.GetBytes("{\"choices\":[{\"message\":{\"content\":\"今天想接着聊那本书吗？\"}}]}");
                    var head=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: "+payload.Length+"\r\nConnection: close\r\n\r\n");
                    stream.Write(head,0,head.Length);stream.Write(payload,0,payload.Length);
                }
            });
            using(var stop=new CancellationTokenSource(8000)){
                string result=Opening.Generate(actor,opt,sample,new OfflineLibrary(Path.Combine(root,"ai","runtime")),stop.Token).GetAwaiter().GetResult();
                Check(result.Contains("那本书")&&r.Recent.Length==4,"context isolation");
                using(var reply=new BobEngine(Path.Combine(root,"ai","runtime")){Persona=actor,Opener="accepted-opening"}){
                    reply.RestoreContext(sample);
                    reply.ReplyAsync(opt,"user-response",stop.Token).GetAwaiter().GetResult();
                    var after=new ChatRecord();reply.SaveContext(after);
                    Check(after.Recent.Length==4&&after.Recent[1]=="test-reply"&&after.Recent[2]=="user-response"&&reply.Opener==null,"one-turn opening");
                }
                serve.GetAwaiter().GetResult();
            }
        }finally{listener.Stop();}
        Console.WriteLine("Daily OK synthetic loopback model opening and follow-up, no network provider or real history");
    }
    static void Pump(int ticks){for(int i=0;i<ticks;i++){Thread.Sleep(35);Application.DoEvents();}}
    static void Studio(){
        var c=CharacterData.Default("whale","海盐鲸");c.VoiceStyle=2;c.Frequency=2;c.Hearts=135;
        for(int i=1;i<=5;i++)c.RecordActivity((Pastime)i,now.AddHours(i));
        using(var f=new CharacterEditor.CompanionStudio(c,new ChatOptions(),Companion.Whale,null,null,0)){
            f.Show();Pump(10);
            for(int i=0;i<3;i++){
                ((Button)f.Controls["lifeTab"+i]).PerformClick();
                ((Button)f.Controls.Find("demo"+new[]{5,3,1}[i],true).Single()).PerformClick();
                Pump(i==0?48:25);
                using(var shot=new Bitmap(f.Width,f.Height)){
                    f.DrawToBitmap(shot,new Rectangle(Point.Empty,f.Size));shot.Save("build/life-"+i+".png",System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            ((CheckBox)f.Controls.Find("aiOpening",true).Single()).Checked=true;Check(c.OpeningScope=="","draft only");
            f.Apply(c);Check(c.OpeningScope.Length==64,"opt in");f.Close();
        }
        Console.WriteLine("Daily OK settings UI, previews, isolated activity log");
    }
    static void Live(){
        var cfg=new Settings(root);cfg.Save(new Point(35,100));
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var pet=new Pet(signal,cfg)){
            pet.Show();Application.DoEvents();
            var role=Field<Character>(pet,"role");role.Data.UseClock=false;role.Data.Frequency=0;
            var b=Field<Brain>(pet,"brain");b.SleepAfter=0;b.Sound=false;b.ClearWords();
            cfg.Book.Current.Food=12;cfg.Book.Roam=false;int coins=cfg.Book.Coins;
            int meals=cfg.Book.Current.Meals;
            Set(pet,"lifeAt",0.0);
            var tick=typeof(Pet).GetMethod("WorldTick",BindingFlags.NonPublic|BindingFlags.Instance);
            for(int i=0;i<350&&role.Data.ActivityIds.Length==0;i++){
                b.Tick(.1);tick.Invoke(pet,new object[]{.1,false});
            }
            Check(role.Data.ActivityIds.Length>0&&role.Data.ActivityIds[0]==(int)Pastime.Snack&&cfg.Book.Current.Food>12,"live hungry decision");
            Check(cfg.Book.Coins==coins&&cfg.Book.Current.Meals==meals,"live rewards unchanged");
            pet.Close();
        }
        Console.WriteLine("Daily OK live desktop decision, food and reward isolation");
    }
    [STAThread] static int Main(string[] args){
        try{
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            root=Directory.CreateDirectory("build/daily-"+Guid.NewGuid().ToString("N")).FullName;
            State();Follow();Acts();Context();
            if(args.Length==0){Mock();Studio();Live();}
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
