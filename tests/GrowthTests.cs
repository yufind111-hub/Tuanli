using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Tuanli;

class GrowthTests {
    static void Check(bool ok,string message){
        if(!ok)throw new Exception(message);
        Console.WriteLine("Pass: "+message);
    }
    static void Click(Studio hub,int x,int y){
        foreach(string action in new[]{"OnMouseDown","OnMouseUp"})
            typeof(Studio).GetMethod(action,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hub,
                new object[]{new MouseEventArgs(MouseButtons.Left,1,x*hub.Width/Studio.W,y*hub.Height/Studio.H,0)});
    }
    static void Draw(Studio hub,string name){
        using(var b=new Bitmap(hub.Width,hub.Height)){
            hub.DrawToBitmap(b,hub.ClientRectangle);
            b.Save("build/v3-"+name+".png",ImageFormat.Png);
        }
    }
    static void TestGrowth(){
        var start=new DateTime(2024,2,28);
        using(var b=new Life()){
            Check(b.CheckIn(start)&&b.CheckIn(start.AddDays(1))&&b.Coins==60,"normal 25 coin check-in through Feb 29");
            Check(b.CheckIn(start.AddDays(2))&&b.LastBonus==10&&b.Coins==95,"day three reward");
            Check(!b.CheckIn(start.AddDays(2))&&!b.CheckIn(start)&&b.Streak==3,"same day and backward check-in");
            for(int j=3;j<7;j++)b.CheckIn(start.AddDays(j));
            Check(b.Streak==7&&b.Has(8)&&b.Earned(6)&&b.Coins==220&&b.LastBonus==25,"day seven gift");
            Check(b.CheckIn(start.AddDays(7))&&b.Streak==8&&b.LastBonus==0,"streak carries into week two");
            Check(b.ActiveStreak(start.AddDays(9))==0&&b.CheckIn(start.AddDays(9))&&b.Streak==1&&b.Has(8),"missed day resets count, keeps gift");
            b.Coins=200;
            Check(!b.Buy(8)&&!b.Buy(9)&&b.Coins==200,"rare styles are earned only");
            b.Pets[1].Bond=197;b.Reward(1,Mood.Pet,1);
            Check(b.Has(9)&&b.Items==6&&b.Pets[1].Level==5&&b.Pets[1].Stage=="默契拍档","level 5 unlocks shared gift");
            b.Reward(1,Mood.Feed,2);b.Reward(1,Mood.Play,3);b.Reward(0,Mood.Five,4);
            Check(!b.Earned(7),"hidden goal tracks each companion independently");
            b.Pets[1].PlayedOn=Life.DateKey(DateTime.Today.AddDays(-1));b.Reward(1,Mood.Five,5);
            Check(!b.Earned(7),"hidden goal must be completed in one day");
            b.Reward(1,Mood.Feed,21);b.Reward(1,Mood.Play,22);b.Reward(1,Mood.Pet,23);
            Check(b.Earned(7),"four-way interaction");
        }
        using(var b=new Life()){
            b.Meet(start.AddDays(1));b.Meet(new DateTime(2025,2,28));b.Meet(new DateTime(2025,2,28));
            Check(b.Current.AnniversaryYear==2025&&b.Journal.Count==1&&b.Current.DaysTogether(new DateTime(2025,2,28))==366,"anniversary counted once for leap day");
            b.Selected=1;b.Meet(new DateTime(2025,2,28));
            Check(b.Current.DaysTogether(new DateTime(2025,2,28))==1,"independent companion dates");
        }
        Check(Life.ValidBirthday(229)&&Life.ValidBirthday(0)&&!Life.ValidBirthday(230)&&!Life.ValidBirthday(1301),"birthday boundaries");
    }
    static void TestStore(string folder){
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,"life.xml"),"<Life><Coins>62</Coins><Owned>31</Owned><Days>10</Days><LastDate>20241231</LastDate></Life>");
        var old=new Settings(folder);
        old.LoadLife();
        using(var b=old.Book){
            Check(b.Coins==62&&b.Has(4)&&b.Streak==1&&b.Ledges&&b.Surprises&&b.Birthday==0,"v2 default migration");
            b.CheckIn(new DateTime(2025,1,1));
            Check(b.Streak==2&&b.Coins==87,"migration across year boundary");
            b.Birthday=229;b.Ledges=b.Surprises=false;b.FourWays=true;
            b.Owned|=1<<9;b.Outfit=old.Theme=9;old.Save(new Point(12,13));old.Store(false);old.Store(true);
        }
        var saved=new Settings(folder);saved.Read();saved.LoadLife();
        using(var b=saved.Book){
            Check(saved.Theme==9&&b.Has(9)&&b.Birthday==229&&b.Earned(7)&&!b.Surprises&&!b.Ledges,"v3 theme, preferences and milestones roundtrip");
        }
        saved.RestoreBook();
        using(var b=saved.Book)Check(b.Coins==87&&b.Outfit==9&&b.Streak==2,"v3 restore");
    }
    static void TestUi(string folder){
        var cfg=new Settings(folder);
        using(var b=cfg.Book)
        using(var actor=new Brain())
        using(var hub=new Studio(cfg,actor,(command,value)=>{
            if(command=="birthday")cfg.Book.Birthday=value;
            if(command=="daily")cfg.Book.CheckIn(DateTime.Today);
        },new Point(0,0))){
            b.Pets[0].Bond=199;actor.Theme=1;
            for(int j=0;j<6;j++)b.CheckIn(DateTime.Today.AddDays(-6+j));
            b.Reward(0,Mood.Pet,0);b.Reward(0,Mood.Five,0);
            hub.Page(2);Draw(hub,"growth");
            Click(hub,753,175);
            Check(b.Streak==7&&b.Has(8),"weekly gift UI action");
            hub.Page(1);Draw(hub,"wardrobe");
            hub.Page(3);Draw(hub,"settings");
            Click(hub,743,222);Draw(hub,"calendar");
            Click(hub,334,150);Draw(hub,"calendar");
            Click(hub,260,448);Draw(hub,"calendar");
            Click(hub,567,517);
            Check(b.Birthday==229,"birthday picker month/day/save");
            b.Dark=true;hub.Page(2);Draw(hub,"growth-dark");
        }
    }
    [STAThread] static int Main(){
        try{
            Application.EnableVisualStyles();
            var folder=Path.GetFullPath("build/growth-"+Guid.NewGuid().ToString("N"));
            TestGrowth();TestStore(folder);TestUi(folder);return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
