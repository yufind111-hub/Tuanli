using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Tuanli;
class ProductTests {
    static void Check(bool ok,string title){
        if(!ok)throw new Exception(title);
        Console.WriteLine("Pass: "+title);
    }
    static T Read<T>(object o,string name){
        return (T)o.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);
    }
    static void Screenshot(Studio hub,string name){
        using(var b=new Bitmap(hub.Width,hub.Height)){
            hub.DrawToBitmap(b,hub.ClientRectangle);
            b.Save("build/"+name+".png",ImageFormat.Png);
        }
    }
    static void Click(Studio hub,int x,int y){
        var pt=new Point(x*hub.Width/Studio.W,y*hub.Height/Studio.H);
        foreach(var msg in new[]{"OnMouseDown","OnMouseUp"})
            typeof(Studio).GetMethod(msg,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hub,new object[]{
                new MouseEventArgs(MouseButtons.Left,1,pt.X,pt.Y,0)});
        Application.DoEvents();
    }
    [STAThread] static int Main(){
        try{
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            string dir=Path.GetFullPath("build/product-test/"+Guid.NewGuid().ToString("N"));
            var cfg=new Settings(dir);
            var exe=File.ReadAllBytes("dist/Tuanli-Setup.exe");
            string hash;
            using(var sha=System.Security.Cryptography.SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(exe)).Replace("-","");
            Check(Updates.Matches(exe,hash+"  Tuanli-Setup.exe")&&!Updates.Matches(exe,hash+"  Tuanli.exe")&&
                !Updates.Allowed(new Uri("https://github.com.example.org/")),"release hash and redirect checks");
            exe[1024]^=1;
            Check(!Updates.Matches(exe,hash+"  Tuanli-Setup.exe"),"reject modified update");
            cfg.Save(new Point(48,56));
            var today=DateTime.Today;
            using(var book=new Life()){
                Check(book.CheckIn(today)&&!book.CheckIn(today)&&!book.CheckIn(today.AddDays(-1))&&book.CheckIn(today.AddDays(1))&&book.Coins==60,"date gating");
                Check(book.Buy(5)&&!book.Buy(5)&&!book.Buy(6)&&book.Coins==5,"purchase exactly once");
                Check(book.Reward(0,Mood.Pet,0)&&!book.Reward(0,Mood.Pet,1)&&book.Reward(1,Mood.Pet,1),"individual interaction limits");
                for(int i=1;i<11;i++)book.Reward(0,Mood.Feed,20*i);
                Check(book.Pets[0].Level==2&&book.Pets[1].Meals==0&&book.Earned(1),"progress and badges");
                book.Elapse(DateTime.UtcNow.AddDays(31),false,true);
                Check(book.Pets[0].Power==100&&book.Pets[0].Food==52,"bounded decay");
            }
            Check(Pet.ParseRelease("https://github.com/yufind111-hub/Tuanli/releases/tag/v2.5.0").Minor==5&&Pet.ParseRelease("https://example.org/v3.2.0")==null,"release URL validation");
            using(var b=new Brain()){
                var trail=new Trail();
                var area=new Rectangle(-1920,0,1920,990);var size=new Size(232,194);
                Point pos=new Point(-1800,45);
                bool climbed=false,jumped=false;
                for(int i=0;i<4000;i++){
                    pos=trail.Step(area,size,pos,b,.02);
                    if(!area.Contains(new Rectangle(pos,size)))throw new Exception("out of workspace");
                    if(b.Climb!=0)climbed=true;
                    if(i>1200&&b.Climb==0&&pos.Y<760)jumped=true;
                }
                Check(climbed&&jumped,"travel, climb and jump on negative monitor coordinates");
            }
            using(var restore=new EventWaitHandle(false,EventResetMode.AutoReset))
            using(var pet=new Pet(restore,cfg)){
                pet.Show();Application.DoEvents();
                var b=Read<Brain>(pet,"brain");
                b.Play(true);
                var watch=System.Diagnostics.Stopwatch.StartNew();
                double prior=0;int frames=0;
                while(watch.ElapsedMilliseconds<3000){
                    Application.DoEvents();
                    double current=Read<double>(pet,"renderAt");
                    if(current>prior){frames++;prior=current;}
                    Thread.Sleep(1);
                }
                Console.WriteLine("Active FPS sample "+(frames/watch.Elapsed.TotalSeconds).ToString("F1"));
                b.Play(false);cfg.Book=new Life();
                // This scenario checks an enabled daytime reminder, independent of the host clock.
                Read<Character>(pet,"role").Data.UseClock=false;
                b.Message=null;b.Hour=12;
                pet.Command("center",0);Application.DoEvents();
                var hub=Read<Studio>(pet,"hub");
                Check(hub.Visible&&Screen.FromControl(hub).WorkingArea.Contains(hub.Bounds),"studio visible");
                Screenshot(hub,"studio");
                Click(hub,761,126);
                Check(cfg.Book.Days==1&&cfg.Book.Coins==35,"studio check-in");
                Click(hub,345,32);
                Click(hub,123,508);
                Check(b.Theme==4&&cfg.Book.Has(4)&&cfg.Book.Coins==10,"shop purchase and equip");
                Click(hub,785,112);
                Click(hub,127,308);
                Check(b.Theme==0,"inventory equip");
                Click(hub,441,32);
                Click(hub,537,32);
                Click(hub,367,185);
                Click(hub,362,272);
                Check(cfg.Book.Dark&&cfg.Book.Group&&Read<List<Guest>>(pet,"guests").Count==2,"dark mode and multi-pet");
                Click(hub,279,409);Check(b.Weather==1,"weather change");
                Click(hub,357,461);Check(cfg.Book.Reminder==1,"reminder selection");
                typeof(Pet).GetField("remindElapsed",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(pet,1799.9);
                b.Tick(1.5);
                typeof(Pet).GetMethod("WorldTick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(pet,new object[]{.02,false});
                Check(b.Message!=null&&b.Message.Contains("喝口水"),"reminder due");
                Click(hub,358,229);Check(cfg.Book.Roam,"roaming switch");
                Click(hub,358,229);Click(hub,362,272);
                Click(hub,358,185);
                Click(hub,233,32);Click(hub,258,529);
                Check(b.Friend==Companion.Bee,"switch in studio");
                Click(hub,553,380);
                Check(b.State==Mood.Feed&&cfg.Book.Pets[1].Meals==1,"feeding recorded");
                b.Message=null;cfg.Book.Dark=false;
                foreach(int p in new[]{1,2,3,0}){
                    hub.Page(p);typeof(Studio).GetField("note",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(hub,null);
                    typeof(Studio).GetField("bag",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(hub,false);
                    if(p==0){cfg.Book.Dark=true;b.Hour=23;}
                    Screenshot(hub,new[]{"night","shop","growth","options"}[p]);
                }
                hub.Close();
                using(var sample=new Bitmap(120,160)){
                    using(var g=Graphics.FromImage(sample))using(var art=new CatArt())art.Profile(g,Companion.Bee,1,60,80,116);
                    sample.Save(Path.Combine(dir,"sample.png"),ImageFormat.Png);
                }
                cfg.Book.Import(3,Path.Combine(dir,"sample.png"));pet.Command("friend",3);
                cfg.Book.Import(4,Path.Combine(dir,"sample.png"));pet.Command("friend",4);
                Application.DoEvents();
                Check(b.Picture!=null&&cfg.Book.Count==5,"two imported portraits");
                pet.Command("backup",0);pet.Command("friend",0);
                cfg.RestoreBook();
                Check(cfg.Book.Count==5&&cfg.Book.Selected==4&&cfg.Book.Has(4),"backup restore with images");
                pet.Command("quit",0);
            }
            var read=new Settings(dir);read.Read();read.LoadLife();
            Check(read.Book.Pictures[4]!=null&&read.Book.Days==1&&read.Book.Pets[1].Meals==1,"profile roundtrip");
            read.Book.Dispose();
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
