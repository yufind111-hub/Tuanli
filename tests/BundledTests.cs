using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Tuanli;

internal class BundledTests {
    const BindingFlags Member=BindingFlags.NonPublic|BindingFlags.Instance;
    static T Get<T>(Pet p,string name){return (T)typeof(Pet).GetField(name,Member).GetValue(p);}
    static void Check(bool v,string s){if(!v)throw new Exception(s);Console.WriteLine("Pass: "+s);}
    static void Capture(Control c,string name){
        using(var bmp=new Bitmap(c.Width,c.Height)){
            c.DrawToBitmap(bmp,c.ClientRectangle);
            bmp.Save("build/v3-"+name+".png",ImageFormat.Png);
        }
    }
    static void Motion(Life book){
        using(var sheet=new Bitmap(1100,187*5))
        using(var page=Graphics.FromImage(sheet))
        using(var tile=new Bitmap(220,187))
        using(var canvas=Graphics.FromImage(tile))
        using(var art=new CatArt()){
            page.Clear(Color.FromArgb(249,246,237));
            int clipped=0;
            for(int id=0;id<5;id++)using(var actor=new Brain(new Random(id))){
                actor.Picture=book.Pictures[id];actor.Friend=(Companion)id;
                actor.Stride=1;actor.SleepAfter=0;
                for(int k=0;k<300;k++){
                    int i=k%100;
                    actor.Theme=i%10;actor.Tick(.035);
                    actor.Climb=i<20?i%2==0?1:-1:0;
                    actor.Roll=i>=20&&i<70?(i-20)*7.2f*(k>=100&&k<200?-1:1):0;
                    actor.Airborne=i>=70&&i<80?1:0;
                    actor.Perched=i>=80&&i<90;
                    actor.Rest=actor.Perched?1:0;
                    actor.ImpactSquash=k>=200&&actor.Roll!=0?.8f:i>=90?(i-90)*.1f:0;
                    canvas.Clear(Color.Transparent);
                    art.Frame(canvas,220,187,actor,.32f,-.1f);
                    for(int x=0;x<220;x++){
                        if(tile.GetPixel(x,0).A>1||tile.GetPixel(x,186).A>1||
                           x<187&&(tile.GetPixel(0,x).A>1||tile.GetPixel(219,x).A>1)){
                            if(clipped++<8)Console.WriteLine("clip: "+id+" "+i+" "+x);
                            break;
                        }
                    }
                    int col=i==8?0:i==89?1:i==72?2:i==96?3:i==37?4:-1;
                    if(k<100&&col>=0)page.DrawImageUnscaled(tile,220*col,187*id);
                }
            }
            sheet.Save("build/v3-travel.png",ImageFormat.Png);
            Check(clipped==0,"1500 travel poses inside the viewport ("+clipped+" clipped)");
        }
    }
    [STAThread] static int Main(){
        try{
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            string dir=Path.GetFullPath("build/bundled-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var cfg=new Settings(dir);
            using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset))
            using(var p=new Pet(ev,cfg)){
                p.Show(); Application.DoEvents();
                var a=Get<Brain>(p,"brain");
                var book=cfg.Book;
                Check(book.Count==5&&a.Nature==Temper.Bob,"default Bob personality");
                a.Message=null;a.MessageUntil=0;a.Hour=12;
                using(var panel=new PetPanel(new PanelState{Visible=true, Friend=a.Friend, Pictures=book.Pictures,
                    Scale=100,Theme=a.Theme,Sync=true,Top=true,Volume=60,SleepMinutes=2},p.Command)){
                    panel.Opacity=0;panel.Popup(p.Location);
                    Capture(panel,"quick");
                    panel.Close();
                }
                using(var studio=new Studio(cfg,a,p.Command,p.Location)){
                    Capture(studio,"home");
                    studio.Page(3);Capture(studio,"preferences");
                }
                p.Command("friend",2);
                p.Command("group",1);
                var guests=Get<List<Guest>>(p,"guests");
                Check(guests.Count==2&&guests[0].Actor.Nature==Temper.Sponge&&guests[1].Actor.Nature==Temper.Bob&&
                    guests[1].Actor.QuietGuest,"two portrait companions with silent notices");
                p.Command("group",0);
                p.Command("friend",3);p.Command("birthday",229);p.Command("surprises",0);p.Command("ledges",0);
                Check(a.Nature==Temper.Sponge&&book.Birthday==229&&!a.Extras&&!book.Ledges,"personality and toggles");
                var origin=p.Location;
                p.Command("roam",0);a.Tick(3.1);
                var tick=typeof(Pet).GetMethod("WorldTick",Member);
                tick.Invoke(p,new object[]{.08,false});
                Check(a.Stride!=0,"roaming after inactivity");
                p.Command("roam",0);
                Check(p.Location==origin&&a.Stride==0,"return to saved desk");
                p.Command("nap",1);p.Command("roam",0);
                Check(!a.Sleeping&&book.Roam,"start roaming while asleep");
                p.Command("roam",0);
                a.Tick(1);
                p.Command("play",1);p.Command("roam",0);
                Check(!a.Playing&&book.Roam,"put the ball away before a walk");
                p.Command("roam",0);
                cfg.Store(true);
                byte[] initial=File.ReadAllBytes(cfg.Backup);
                book.Import(4,"cheer.png");p.Command("friend",4);
                Check(a.Nature==Temper.Guest,"custom portrait has its own temperament");
                cfg.ArchivePortraits();book.RestoreOriginals();p.Command("friend",4);
                Check(a.Nature==Temper.Bob&&Directory.GetFiles(dir,"portraits-*.xml").Length==1&&
                    System.Linq.Enumerable.SequenceEqual(initial,File.ReadAllBytes(cfg.Backup)),"built-ins restored without replacing manual backup");
                p.Close();
            }
            var saved=new Settings(dir);saved.Read();saved.LoadLife();
            using(var book=saved.Book){
                Check(book.Count==5&&book.Selected==4&&book.Birthday==229&&!book.Surprises&&!book.Roam&&!book.Ledges,"five-pet settings survive restart");
                Motion(book);
            }
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
