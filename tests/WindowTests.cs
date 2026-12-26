using System;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
using Tuanli;

internal class WindowTests {
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr handle,int msg,IntPtr wParam,IntPtr lParam);
    static void Check(bool ok,string test){
        if(!ok)throw new InvalidOperationException(test);
        Console.WriteLine("OK: "+test);
    }
    static T Field<T>(object obj,string name){
        return (T)obj.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(obj);
    }
    [STAThread] static int Main(){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        // Pin the festival clock. During the party animation the pet ignores
        // clicks, so a suite must not depend on the day it happens to run.
        Func<DateTime> clock=FestivalDates.Clock;
        FestivalDates.Clock=()=>new DateTime(2026,6,15,10,0,0);
        try{
            string dir=Path.GetFullPath("build/window-profile/"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string settings=Path.Combine(dir,"settings.ini");
            File.WriteAllText(settings,"theme=2\nscale=75\n");
            var legacy=new Settings(dir);legacy.Read();
            Check(legacy.Friend==Companion.Cat&&legacy.Theme==2&&legacy.Scale==75,"v1.1 settings migration");
            File.AppendAllText(settings,"friend=199\n");
            legacy.Read();
            Check(legacy.Friend==Companion.Cat,"invalid companion ignored");
            var cfg=new Settings(dir);
            cfg.Save(new Point(28,60));
            using(var restore=new EventWaitHandle(false,EventResetMode.AutoReset))
            using(var pet=new Pet(restore,cfg)){
                pet.Show();
                Application.DoEvents();
                var brain=Field<Brain>(pet,"brain");
                Check(Field<int>(pet,"failures")==0 && pet.Visible,"transparent window");
                Check(Field<bool>(pet,"registered"),"keyboard activity registration");
                Action<int,int,int> mouse=(msg,x,y)=>{
                    int a=x*pet.ClientSize.Width/440,b=y*pet.ClientSize.Height/374;
                    SendMessage(pet.Handle,msg,new IntPtr(msg==513?1:0),new IntPtr(a+(b<<16)));
                };
                mouse(512,180,119);mouse(512,229,119);
                Check(brain.State!=Mood.Pet,"cursor movement does not pet");
                mouse(513,209,119);
                Check(brain.State!=Mood.Pet,"press alone does not pet");
                mouse(514,209,119);
                Check(brain.State==Mood.Pet,"head click pets");
                foreach(var m in new[]{Mood.Poke,Mood.Sad,Mood.Angry}){
                    mouse(513,209,264);mouse(514,209,264);
                    Check(brain.State==m,"poke: "+m);
                }
                var prev=pet.Location;
                mouse(513,211,151);mouse(512,281,216);
                Check(brain.State==Mood.Drag&&prev!=pet.Location,"drag and move");
                mouse(514,211,151);Check(brain.State==Mood.Idle,"drag release");
                foreach(int x in new[]{136,266}){
                    mouse(513,x,272);mouse(514,x,272);
                    Check(brain.State==Mood.Five && brain.PawSide==(x<200?-1:1),"high five");
                }
                mouse(513,50,220);mouse(514,50,220);
                Check(brain.State==Mood.Tail,"tail reaction");
                pet.Command("play",1);brain.Tick(.2);
                int ballX=(int)brain.BallX,ballY=(int)brain.BallY;
                var location=pet.Location;
                mouse(513,ballX,ballY);mouse(512,190,200);
                Check(brain.Holding && location==pet.Location,"move ball without moving desk");
                mouse(514,190,200);Check(!brain.Holding&&brain.Playing,"toss ball");
                pet.Command("play",0);Check(!brain.Playing,"put away");
                pet.Command("theme",3);pet.Command("volume",40);pet.Command("sound",0);
                mouse(516,185,120);mouse(517,185,120);
                var panel=Field<PetPanel>(pet,"panel");
                Check(panel!=null&&panel.Visible&&panel.TopMost&&panel.Owner==pet,"owned topmost context panel");
                ((Button)panel.Controls[26]).PerformClick();
                Check(brain.Friend==Companion.Bee&&brain.Theme==3,"Dounai with accessory");
                mouse(513,287,267);mouse(514,287,267);
                Check(brain.State==Mood.Five&&brain.PawSide==1,"Dounai hand response");
                ((Button)panel.Controls[27]).PerformClick();
                Check(brain.Friend==Companion.Whale,"whale selected");
                ((Button)panel.Controls[0]).PerformClick();
                Check(brain.State==Mood.Feed && panel.IsDisposed,"feed");
                pet.Command("nap",1);brain.Tick(2.3);
                Check(brain.State==Mood.Sleep,"sleep");
                pet.Command("nap",0);Check(brain.State==Mood.Wake,"wake");
                int w=pet.Width;
                pet.Command("scale",150);
                Check(pet.Width>w&&Field<int>(pet,"failures")==0,"resize");
                pet.Command("visible",0);
                Check(!pet.Visible&&!Field<bool>(pet,"registered"),"hide and release input");
                restore.Set();
                for(int i=0;i<30&&!pet.Visible;i++){Thread.Sleep(20);Application.DoEvents();}
                Check(pet.Visible&&Field<bool>(pet,"registered"),"restore through event");
                pet.Command("sync",0);pet.Command("top",0);pet.Command("minutes",10);
                var saved=new Settings(dir);saved.Read();
                Check(saved.Friend==Companion.Whale,"companion saved");
                Check(saved.Theme==3&&saved.Volume==40&&!saved.Sound,"wardrobe and volume");
                Check(!saved.Sync&&!saved.Top&&saved.Minutes==10&&saved.Scale==150&&saved.Position==pet.Location,"round trip settings");
                pet.Command("quit",1);
                Check(pet.IsDisposed,"clean shutdown");
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{FestivalDates.Clock=clock;}
    }
}
