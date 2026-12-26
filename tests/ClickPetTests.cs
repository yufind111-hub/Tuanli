using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Tuanli;

internal static class ClickPetTests {
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        Console.WriteLine("Click OK "+name);
    }
    static void Send(Pet pet,string msg,MouseButtons button,int x,int y){
        var args=new MouseEventArgs(button,msg=="Move"?0:1,x*pet.ClientSize.Width/440,y*pet.ClientSize.Height/374,0);
        typeof(Pet).GetMethod("OnMouse"+msg,Hidden).Invoke(pet,new object[]{args});
    }
    static void Click(Pet pet,int x,int y){
        Send(pet,"Down",MouseButtons.Left,x,y);Send(pet,"Up",MouseButtons.Left,x,y);
    }
    static void TestMouse(Brain b){
        b.WhalePointer(0,0,false,false);
        b.Tick(.02);b.WhalePointer(0,0,true,false);b.Mouse(true);
        b.Tick(.25);Check(b.SeaReach==0,"stationary button does not move hand "+b.Friend);
        for(int i=0;i<35;i++){
            b.Tick(.015);b.WhalePointer(.02f*i,.01f*i,i>20,false);b.Mouse(i==21);
        }
        var grip=CatArt.BaoPalm(b,false);
        Check(b.SeaReach>.99&&b.SeaPress(false)>.95&&b.SeaPress(true)==0&&grip.X>299&&grip.X<310&&
            grip.Y>276&&grip.Y<284,"right hand over mouse, left button "+b.Friend);
        b.Key();b.Tick(.06);
        Check(b.LeftTap>.1&&b.RightTap==0,"other hand types "+b.Friend);
        b.WhalePointer(.68f,.34f,false,true);b.Mouse(true);b.Tick(.18);
        Check(b.SeaPress(true)>.93&&b.SeaPress(false)<.01,"right button "+b.Friend);
        b.Tick(1);Check(b.SeaReach==0,"return to keys "+b.Friend);
    }
    [STAThread] static int Main(){
        try{
            var dir=Path.GetFullPath("build/click-test/"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var cfg=new Settings(dir);
            using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset))
            using(var p=new Pet(ev,cfg)){
                var b=(Brain)typeof(Pet).GetField("brain",Hidden).GetValue(p);
                b.Sound=false;b.SleepAfter=0;b.Extras=false;b.CancelParty();
                int pets=0;b.Interacted=m=>{if(m==Mood.Pet)pets++;};
                p.ClientSize=new Size(440,374);
                for(int n=0;n<5;n++){
                    b.Friend=(Companion)n;b.Picture=cfg.Book.Pictures[n];b.SeaDeskRest=true;
                    int total=pets;
                    for(int j=0;j<60;j++)Send(p,"Move",MouseButtons.None,158+j%10*10,105);
                    Check(pets==total&&b.State==Mood.Idle,"hover and sweep "+n);
                    Send(p,"Down",MouseButtons.Left,210,110);
                    Check(pets==total,"wait for release "+n);
                    Send(p,"Up",MouseButtons.Left,210,110);
                    Check(pets==total+1&&b.State==Mood.Pet,"single click "+n);
                    b.Tick(3.1);
                    if(n>=3)TestMouse(b);
                }
                b.Picture=null;b.Friend=Companion.Cat;
                int before=pets;
                Send(p,"Down",MouseButtons.Left,210,110);
                p.Capture=false;
                Send(p,"Up",MouseButtons.Left,210,110);
                Check(pets==before,"capture cancelled");
                Send(p,"Down",MouseButtons.Left,210,110);
                Send(p,"Move",MouseButtons.Left,275,110);
                Check(b.State==Mood.Drag,"drag begins");
                Send(p,"Up",MouseButtons.Left,275,110);
                Check(pets==before&&b.State!=Mood.Drag,"drag ends without petting");
                Click(p,136,270);Check(b.State==Mood.Five,"paw");b.Tick(2);
                Click(p,210,275);Check(b.State==Mood.Poke,"body");b.Tick(2);
                b.Nap();Click(p,210,105);Check(b.State==Mood.Wake&&pets==before,"sleep click wakes");b.Tick(1);
                using(var picture=new Bitmap(64,64)){
                    b.Picture=picture;b.Friend=Companion.CustomA;b.SkinBounds=new RectangleF(130,10,160,324);
                    Click(p,210,85);Check(pets==before+1,"imported portrait");b.Picture=null;
                }
                Send(p,"Up",MouseButtons.Right,210,105);
                var panel=(Form)typeof(Pet).GetField("panel",Hidden).GetValue(p);
                Check(panel!=null&&panel.Visible&&pets==before+1,"right click opens menu");
                panel.Close();
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
