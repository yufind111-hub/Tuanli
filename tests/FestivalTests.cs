using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Tuanli;

class FestivalTests {
    static readonly DateTime eve=new DateTime(2026,12,24),year=new DateTime(2027,1,1),spring=new DateTime(2027,2,6);
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
    static void Check(bool ok,string text){
        if(!ok)throw new Exception(text);
        Console.WriteLine("Pass: "+text);
    }
    static void Calendar(){
        Check(FestivalDates.On(year.AddSeconds(-1))==Festival.None&&FestivalDates.On(year)==Festival.NewYear&&
              FestivalDates.On(year.AddDays(1))==Festival.None,"Gregorian January 1 only");
        Check(FestivalDates.On(spring.AddSeconds(-1))==Festival.None&&FestivalDates.On(spring)==Festival.SpringFestival&&
              FestivalDates.On(spring.AddDays(1))==Festival.None,"Spring Festival follows lunar day 1");
        Check(FestivalDates.On(new DateTime(2025,1,29))==Festival.SpringFestival&&
              FestivalDates.On(new DateTime(2026,2,17))==Festival.SpringFestival&&
              FestivalDates.On(new DateTime(2028,1,26))==Festival.SpringFestival,"lunar day varies by year");
        Check(FestivalDates.On(eve.AddDays(-8))==Festival.None&&FestivalDates.On(eve)==Festival.ChristmasEve&&
              FestivalDates.On(eve.AddDays(1))==Festival.Christmas&&FestivalDates.On(eve.AddDays(2))==Festival.None,"no early Christmas entry");
        Check(FestivalDates.On(new DateTime(2200,2,1))==Festival.None,"guard unsupported lunar dates");
        for(int y=2026;y<=2036;y++){
            int count=0;
            for(DateTime d=new DateTime(y,1,1);d.Year==y;d=d.AddDays(1))if(FestivalDates.On(d)!=Festival.None)count++;
            if(count!=4)throw new Exception("unexpected calendar "+y);
        }
        Check(true,"four dates per year for eleven full years");
        using(var book=new Life()){
            Check(book.TakeParcel(eve.AddDays(-1))<0&&book.TakeParcel(eve)==24&&book.TakeParcel(eve.AddDays(1))==25&&
                  book.TakeParcel(year)==20&&book.TakeParcel(year)==-1&&book.TakeParcel(spring)==88&&
                  book.TakeParcel(year)==-1&&book.Coins==167,"gifts restricted to date and shared per save");
            book.Surprises=false;
            Check(book.Today(year)==Festival.None&&!book.PartyDue(year)&&!book.Available(spring.AddYears(1)),"global surprises switch respected");
        }
        Check(Sounds.Synthesize(Mood.Midnight).Length>0&&Sounds.Synthesize(Mood.Spring).Length>0,"both new sound cues");
    }
    static void Draw(Life book){
        using(var art=new CatArt())
        using(var tile=new Bitmap(264,224))
        using(var g=Graphics.FromImage(tile))
        using(var sheet=new Bitmap(1320,224*4))
        using(var page=Graphics.FromImage(sheet)){
            int clips=0;
            var dates=new[]{year,spring,eve,eve.AddDays(1)};
            for(int row=0;row<4;row++){
                using(var brush=new SolidBrush(row==0?Color.FromArgb(19,38,74):row==1?Color.FromArgb(103,27,42):Color.FromArgb(23,67,72)))
                    page.FillRectangle(brush,0,row*224,1320,224);
                for(int i=0;i<5;i++)using(var b=new Brain(new Random(i+10))){
                    b.Friend=(Companion)i;b.Picture=book.Pictures[i];b.Theme=1;b.SleepAfter=0;
                    b.SetDay(FestivalDates.On(dates[row]),dates[row].Year,true);
                    b.Celebrate();
                    for(int j=0;j<132;j++){
                        b.Tick(.1);g.Clear(Color.Transparent);art.Frame(g,264,224,b,0,0);
                        if(j==30&&(!b.GiftHit(row>=2?377:62,325)||b.GiftHit(row>=2?62:377,325)))throw new Exception("Party gift side");
                        if(j==15)page.DrawImageUnscaled(tile,i*264,row*224);
                        for(int k=0;k<264;k++){
                            if(tile.GetPixel(k,0).A>4||tile.GetPixel(k,223).A>4||
                               k<224&&(tile.GetPixel(0,k).A>4||tile.GetPixel(263,k).A>4)){
                                if(clips++<8)Console.WriteLine("clip "+row+" pet "+i+" step "+j+" pixel "+k);
                                break;
                            }
                        }
                    }
                    if(!b.DisplayGift||b.Party||!b.ShowHat||!b.GiftHit(row>=2?383:45,325)||b.GiftHit(row>=2?45:383,325))throw new Exception("All day holiday layer");
                }
            }
            sheet.Save("build/holidays.png",ImageFormat.Png);
            Check(clips==0,"2640 frames including the quiet all-day mode, clips="+clips);
        }
    }
    static void Integration(){
        string dir=Path.GetFullPath("build/fest-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"life.xml"),"<Life><Coins>61</Coins><SantaHat>true</SantaHat><LastParty>20251225</LastParty><LastParcel>20251219</LastParcel></Life>");
        var cfg=new Settings(dir);
        using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var pet=new Pet(ev,cfg)){
            var actor=(Brain)typeof(Pet).GetField("brain",Flags).GetValue(pet);
            var book=cfg.Book;
            Action<DateTime,bool> tick=(d,blocked)=>typeof(Pet).GetMethod("RefreshFestival",Flags).Invoke(pet,new object[]{d,blocked});
            Action<DateTime> open=d=>typeof(Pet).GetMethod("OpenGift",Flags).Invoke(pet,new object[]{d});
            tick(year.AddSeconds(-1),false);
            Check(!actor.ShowHat&&!actor.Party&&!actor.DisplayGift&&book.Coins==61,"v3.1 records retained without off-season costume");
            tick(year,true);Check(actor.ShowHat&&!actor.Party,"mode is immediate, animation waits while busy");
            tick(year,false);Check(actor.Party&&actor.Season==Festival.NewYear,"midnight automatic opening");
            actor.Tick(12.2);tick(year,false);
            Check(!actor.Party&&actor.DisplayGift&&actor.ShowHat,"no replay, gift stays");
            open(year);open(year);Check(book.Coins==81&&!actor.DisplayGift,"late click gives exactly one reward");
            tick(year.AddDays(1),false);Check(!actor.Party&&!actor.ShowHat&&!actor.DisplayGift&&actor.SceneScale==1,"ordinary appearance restored after midnight");
            actor.Tick(5);actor.MessageUntil=0;actor.Wake();
            if(actor.State!=Mood.Idle)actor.Mouse(true);
            tick(spring,false);Check(actor.Party&&actor.Season==Festival.SpringFestival,"same running app switches automatically to lunar new year");
            tick(spring.AddDays(1),false);Check(!actor.Party&&!actor.ShowHat,"midnight interrupts leftover effects");
            cfg.Store(false);
        }
        var read=new Settings(dir);read.Read();read.LoadLife();
        using(var b=read.Book){
            Check(!b.PartyDue(spring)&&b.Available(spring)&&b.Coins==81&&!b.Available(year),"relaunch retains receipts");
            Draw(b);
        }
        var day=eve.AddYears(1);
        for(int run=0;run<2;run++){
            var saved=new Settings(dir);saved.Read();saved.LoadLife();
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
            using(var pet=new Pet(signal,saved)){
                var actor=(Brain)typeof(Pet).GetField("brain",Flags).GetValue(pet);
                Action<DateTime> refresh=d=>typeof(Pet).GetMethod("RefreshFestival",Flags).Invoke(pet,new object[]{d,true});
                int prompts=0,opened=0;
                bool yes=false;
                Action click=()=>pet.HandleGift(day,()=>{prompts++;return yes;},url=>{
                    Check(url=="https://yufind111-hub.github.io/yuandan/1.html","exact destination");opened++;
                });
                refresh(day);
                if(run==0){
                    click();Check(prompts==1&&opened==0&&saved.Book.Coins==105&&actor.GiftHit(383,325)&&!actor.GiftHit(45,325),"decline keeps coins and clickable Christmas Eve box");
                    day=day.AddDays(1);refresh(day);
                }
                else Check(!actor.Unclaimed&&actor.GiftHit(383,325)&&!actor.GiftHit(45,325),"Christmas gift survives relaunch");
                yes=true;click();click();
                Check(opened==2&&prompts==3-run&&saved.Book.Coins==130&&actor.DisplayGift,"repeat confirmation without duplicate coins");
                refresh(day.AddDays(1));click();
                Check(!actor.DisplayGift&&prompts==3-run,"no prompt outside Christmas");
                saved.Store(false);
            }
        }
    }
    [STAThread] static int Main(){
        try{Application.EnableVisualStyles();Calendar();Integration();return 0;}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
