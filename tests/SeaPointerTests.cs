using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using Tuanli;

namespace Tuanli {
    internal partial class CatArt {
        internal PointF TestBaoContact(int side){
            if(baoStride==null||!baoStride.UseHandBacks||!baoStride.Desk)
                throw new Exception("Built-in Doubao did not select the live hand rig");
            var palm=baoStride.HandBacks[side].Map.At(new PointF(0,15));
            return new PointF(18+.60f*palm.X,29.4f+.60f*palm.Y);
        }
        // Render just this layer so the similarly coloured peach mouse cannot
        // shift the measured palm centre. Uses the shipping artwork and path.
        internal void TestPointerLayer(Graphics canvas,Brain b){
            var saved=g;
            try{
                g=canvas;
                DeskReachHand(b,b.SeaReach,12*b.DeskMouseX,9*b.DeskMouseY);
            }finally{g=saved;}
        }
    }
}

// Replay the same event order as the desktop. The pointer is synthetic and
// never touches the OS cursor. Pass "preview" for 14 seconds of PNG frames.
internal static class SeaPointerTests {
    const int Fps=24, Count=14*Fps, W=880, H=748;
    static Brain Create(Companion kind=Companion.Whale){
        return new Brain(new Random(31)){Friend=kind,Sound=false,Theme=0,SleepAfter=0};
    }
    static void Check(bool pass,string what,int frame){
        if(!pass)throw new Exception("Sea pointer "+what+" at frame "+frame);
    }
    static void CheckReset(){
        using(var b=Create()){
            b.WhalePointer(0,0,false,false);
            b.Tick(.04);
            b.WhalePointer(.002f,0,false,false);b.Mouse(false);b.Tick(.12);
            Check(!b.WhaleTyping&&!b.SeaUsingPointer&&b.SeaReach==0,"isolated micro motion",-1);
            // An unmoved click and a stationary hold must neither extend the
            // arm nor force keys onto one side, even at the keyboard.
            b.WhalePointer(.002f,0,true,false);b.Mouse(true);b.Tick(.28);
            Check(!b.WhaleTyping&&!b.SeaUsingPointer&&b.SeaReach==0&&b.SeaPress(false)==0,"click only",-1);
            b.Key();b.Tick(.055);Check(b.LeftTap>.95,"left key at rest",-1);
            b.Tick(.20);b.WhalePointer(.002f,0,false,true);b.Mouse(true);
            b.Key();b.Tick(.055);
            Check(b.RightTap>.95&&!b.SeaUsingPointer&&b.SeaReach==0,"right key during stationary hold",-1);
        }
        using(var b=Create()){
            b.WhalePointer(0,0,false,false);b.Tick(.04);
            b.WhalePointer(.7f,-.8f,false,true);b.Mouse(true);
            for(int i=0;i<8;i++){b.Tick(1.0/Fps);b.WhalePointer(.7f,-.8f,false,true);}
            Check(b.SeaPress(true)>.99&&b.SeaPress(false)==0&&b.SeaReach>.99,"drag reaches device",-1);
            b.Tick(.21);
            float before=b.SeaReach;
            b.WhalePointer(.5f,-.7f,false,true);b.Mouse(false);
            Check(before>0&&before<1&&Math.Abs(b.SeaReach-before)<.0001,"reversing return is continuous",-1);
            for(int i=0;i<24;i++){b.Tick(1.0/Fps);b.WhalePointer(.5f,-.7f,false,true);}
            Check(b.SeaReach==0&&b.SeaPress(true)==0,"held button does not pin hand",-1);
            b.WhalePointer(.2f,-.6f,false,true);b.Mouse(false);b.Tick(.29);
            Check(b.SeaReach>.99&&b.SeaPress(true)>.99,"resumed drag",-1);
            b.StopSeaPointer();
            Check(!b.SeaUsingPointer&&b.SeaReach==0&&!b.WhaleTyping&&
                b.SeaPress(false)==0&&b.SeaPress(true)==0&&b.PointerX==0&&b.PointerY==0,"reset",-1);
        }
    }
    static void CheckReversal(Companion kind=Companion.Whale){
        using(var b=Create(kind)){
            b.WhalePointer(0,0,false,false);b.Tick(.03);
            b.WhalePointer(.45f,.2f,true,false);b.Mouse(true);
            b.Tick(.44);
            float before=b.SeaReach,age=b.SeaClickAge(false);
            b.WhalePointer(.25f,.2f,true,false);b.Mouse(false);
            Check(before>.9&&before<1&&b.SeaReach==before,"resume at current grip",-1);
            Check(b.SeaClickAge(false)==age&&b.SeaPress(false)>.9,"no duplicate click on reversal",-1);
            b.Tick(.08);
            Check(b.SeaReach==1,"short return to contact",-1);
            for(int i=0;i<8;i++){
                b.Tick(.40+.059+i*.026);
                before=b.SeaReach;
                b.WhalePointer(i%2==0?-.5f:.5f,.35f,true,false);b.Mouse(false);
                Check(before>0&&before<1&&b.SeaReach==before,"reverse during return",i);
                b.Tick(.03);
                Check(b.SeaReach>before,"reversal travels toward device",i);
            }
        }
    }
    static void CheckPalmMotion(){
        using(var b=Create())
        using(var art=new CatArt())
        using(var frame=new Bitmap(200,160,PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(frame)){
            g.TranslateTransform(-310,-310);g.ScaleTransform(.5f,.5f);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            b.WhalePointer(0,0,false,false);b.Tick(.04);
            b.WhalePointer(.004f,0,false,false);b.Mouse(false);
            var pixels=new int[frame.Width*frame.Height];
            int[] idle=null;
            double lastX=0,lastY=0,maxStep=0;
            for(int i=0;i<60;i++){
                if(i>0)b.Tick(1.0/60);
                if(i>=16&&i<=30){
                    float x=i<23?-.95f:.95f;
                    b.WhalePointer(x,x,true,false);b.Mouse(i==16);
                }
                g.Clear(Color.Transparent);
                art.TestPointerLayer(g,b);
                var bits=frame.LockBits(new Rectangle(Point.Empty,frame.Size),ImageLockMode.ReadOnly,frame.PixelFormat);
                try{System.Runtime.InteropServices.Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);}
                finally{frame.UnlockBits(bits);}
                if(idle==null)idle=(int[])pixels.Clone();
                if(i>=16&&i<=30)for(int y=15;y<40;y++)for(int x=71;x<107;x++){
                    int p=y*frame.Width+x;
                    Check(pixels[p]==idle[p],"shoulder moves with drag",i);
                }
                int count=0,sumX=0,sumY=0;
                for(int p=0;p<pixels.Length;p++){
                    int c=pixels[p],red=(c>>16)&255;
                    if(red<=230||red-(c&255)<=18||((c>>8)&255)<=154)continue;
                    sumX+=p%frame.Width;sumY+=p/frame.Width;count++;
                }
                Check(count>550,"missing or clipped fingers",i);
                double cx=2.0*sumX/count,cy=2.0*sumY/count;
                double dx=cx-lastX,dy=cy-lastY;
                if(i>0)maxStep=Math.Max(maxStep,Math.Sqrt(dx*dx+dy*dy));
                lastX=cx;lastY=cy;
            }
            Check(maxStep<40,"palm jump "+maxStep,-1);
            Console.WriteLine("Stable drag shoulder; peak palm step at 60 fps: {0:F1} source pixels",maxStep);
        }
    }
    static void CheckLayers(int fps){
        using(var b=Create())
        using(var art=new CatArt())
        using(var image=new Bitmap(440,374,PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(image)){
            b.SeaDeskRest=true;
            b.WhalePointer(0,0,false,false);b.Tick(.03);
            b.WhalePointer(.72f,.28f,false,false);b.Mouse(false);
            string order="";
            var previous=CatArt.DeskFrame.Mouse;
            var pixels=new int[image.Width*image.Height];
            int[] first=null;
            for(int i=0;i<=fps;i++){
                if(i>0){b.Tick(1.0/fps);b.WhalePointer(.72f,.28f,false,false);}
                var pose=CatArt.DeskPose(b.SeaReach,0);
                if(previous==pose)continue;
                order+=(order.Length==0?"":",")+pose;previous=pose;
                g.Clear(Color.Transparent);
                art.Frame(g,image.Width,image.Height,b,0,0);
                var data=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.ReadOnly,image.PixelFormat);
                try{System.Runtime.InteropServices.Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}
                finally{image.UnlockBits(data);}
                if(first==null)first=(int[])pixels.Clone();
                int changed=0;
                // Hair ornament, mouth, left hand, bow, space bar centre and
                // front keyboard rim must survive the entire round trip.
                foreach(var box in new[]{new Rectangle(120,18,192,115),new Rectangle(188,168,34,17),
                    new Rectangle(110,214,61,76),new Rectangle(188,197,37,42),
                    new Rectangle(173,263,28,8),new Rectangle(87,300,191,27)}){
                    for(int y=box.Top;y<box.Bottom;y++)for(int x=box.Left;x<box.Right;x++){
                        int p=y*image.Width+x;
                        if(first[p]!=pixels[p])changed++;
                    }
                }
                Check(changed==0,"fixed artwork drift "+changed+" at "+fps+" fps "+pose,i);
                Check(image.GetPixel(100,47).A==0&&image.GetPixel(351,298).A==0&&
                      image.GetPixel(200,100).A>240&&image.GetPixel(156,306).A>240,"transparent silhouette",i);
            }
            Check(order=="Rest,Lift,Roll,Hover,Grip,Hover,Roll,Lift,Rest","pose order "+order,fps);
            Check(CatArt.DeskPose(0,1)==CatArt.DeskFrame.Tap,"independent key pose",fps);
        }
        Console.WriteLine("Stable transparent layers and reversible reach at "+fps+" fps");
    }
    static float Smooth(int frame,int first,int last){
        float f=Math.Min(1,Math.Max(0,(frame-first)/(float)(last-first)));
        return f*f*(3-2*f);
    }
    struct Pointer {
        internal float x,y;
        bool left,right;
        internal void Sample(Brain b,int i){
            float seek=Smooth(i,40,58),push=Smooth(i,65,89),pull=Smooth(i,97,111);
            float slide=Smooth(i,118,146);
            float nx=-.87f*seek+1.73f*push-.32f*pull-1.31f*slide;
            float ny=.65f*seek-1.40f*push+1.14f*pull-.94f*slide;
            bool l=i>=60&&i<96,r=i>=112&&i<152;
            bool click=l&&!left||r&&!right;
            b.WhalePointer(nx,ny,l,r); // one position and both switches per frame
            if(click||nx!=x||ny!=y)b.Mouse(click);
            left=l;right=r;x=nx;y=ny;
        }
    }
    static void SampleDesk(Brain b,ref Pointer mouse,int i){
        // Start with both hands already resting on the keys, no active tap.
        if(i==0){b.SeaDeskRest=true;b.Key();b.Tick(.36);}
        b.Tick(1.0/Fps);
        mouse.Sample(b,i);
        if(i>=13&&i<=37&&(i-13)%4==0)b.Key();
        if(i==71||i==77||i==83||i==122||i==128||i==136)b.Key();
        if(i>=179&&i<=239&&(i-179)%5==0)b.Key();
    }
    static void Step(Brain b,ref Pointer mouse,int i){
        SampleDesk(b,ref mouse,i);
        if(i>=62&&i<96||i>=114&&i<152){
            bool right=i>=114;
            Check(b.WhaleTyping&&b.SeaUsingPointer&&b.SeaReach>.99,"desk reach",i);
            Check(b.SeaPress(right)>.99&&b.SeaPress(!right)<.01,"individual button",i);
        }
        if(i==72||i==78||i==84||i==123||i==129||i==137)
            Check(b.LeftTap>.9&&b.RightTap<.01,"free hand typing",i);
        switch(i){
            case 8:Check(b.WhaleTyping&&!b.SeaUsingPointer&&b.LeftTap==0&&b.RightTap==0,"keyboard rest",i);break;
            case 14:Check(b.RightTap>.9&&b.SeaReach==0,"keyboard right",i);break;
            case 18:Check(b.LeftTap>.9&&b.SeaReach==0,"keyboard left",i);break;
            case 44:Check(b.SeaReach>0&&b.SeaReach<1,"moving hand",i);break;
            case 57:Check(b.SeaUsingPointer&&b.SeaReach>.99&&b.PointerX<-.65,"tracked left",i);break;
            case 91:Check(b.PointerX>.75&&b.PointerY<-.6,"left drag",i);break;
            case 101:Check(b.SeaPress(false)==0,"left release",i);break;
            case 148:Check(b.PointerX<-.65&&b.PointerY<-.45,"right drag",i);break;
            case 157:Check(b.SeaPress(true)==0,"right release",i);break;
            case 160:Check(b.SeaReach>0&&b.SeaReach<1,"returning wrist",i);break;
            case 172:Check(b.SeaReach==0&&b.WhaleTyping,"two hands back at keys",i);break;
            case 180:Check(b.RightTap>.9&&b.SeaReach==0,"resume right key",i);break;
            case 185:Check(b.LeftTap>.9&&b.SeaReach==0,"resume left key",i);break;
            case 312:
                Check(!b.SeaUsingPointer&&!b.SeaDeskBusy&&b.WhaleTyping&&b.SeaReach==0,"synchronized keyboard standby",i);
                b.SeaDeskRest=false;
                Check(!b.WhaleTyping&&b.State==Mood.Idle,"standing without sync",i);
                b.SeaDeskRest=true;break;
        }
    }
    static int HandPixels(Bitmap image,int center){
        int count=0;
        for(int y=528;y<571;y++)for(int x=2*center-30;x<2*center+30;x++){
            var c=image.GetPixel(x,y);
            if(c.R>230&&c.G>175&&c.B>152&&c.B<232&&c.R-c.B>18&&c.G-c.B<26)count++;
        }
        return count;
    }
    static void CheckDoubao(){
        using(var whale=Create())
        using(var bao=Create(Companion.Bee))
        using(var art=new CatArt())
        using(var plate=new Bitmap(440,374))
        using(var image=new Bitmap(440,374))
        using(var bg=Graphics.FromImage(plate))
        using(var g=Graphics.FromImage(image)){
            Check(bao.DoubaoDesk&&bao.UsesDeskPointer,"human desk enabled",0);
            var first=new Pointer();var second=new Pointer();
            for(int i=0;i<=188;i++){
                Step(whale,ref first,i);
                SampleDesk(bao,ref second,i);
                Check(bao.SeaReach==whale.SeaReach&&bao.SeaPress(true)==whale.SeaPress(true)&&
                    bao.SeaPress(false)==whale.SeaPress(false)&&bao.DeskMouseX==whale.DeskMouseX&&
                    bao.DeskMouseY==whale.DeskMouseY&&bao.LeftTap==whale.LeftTap&&bao.RightTap==whale.RightTap,
                    "human keyboard and pointer timing",i);
                if(i!=8&&i!=44&&i!=73&&i!=127&&i!=160&&i!=172)continue;
                bg.Clear(Color.Transparent);g.Clear(Color.Transparent);
                art.Frame(bg,440,374,whale,0,0);art.Frame(g,440,374,bao,0,0);
                foreach(Rectangle area in new[]{new Rectangle(174,261,24,9),new Rectangle(109,298,150,21),
                    new Rectangle(291,296,21,8)}){
                    // The hand rig uses its own keycaps. Compare the same
                    // physical landmarks and silhouette, independent of finish.
                    int overlap=0,reference=0;
                    for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++){
                        if(plate.GetPixel(x,y).A>180){
                            reference++;
                            if(image.GetPixel(x,y).A>180)overlap++;
                        }
                    }
                    Check(reference>0&&overlap>=reference*.96,"shared desk geometry "+area,i);
                    if(area.Top==261){
                        Color space=image.GetPixel(185,266);
                        Check(space.R>225&&space.R-space.B>33,"space bar faces user",i);
                    }
                    if(area.Top==298){
                        Check(image.GetPixel(87,305).A<100&&image.GetPixel(280,305).A<100&&
                            image.GetPixel(99,305).A>200&&image.GetPixel(268,305).A>200,"board edge registration",i);
                    }
                }
                var palm=art.TestBaoContact(1);
                var other=art.TestBaoContact(0);
                Check(Math.Abs(other.X-166)<4&&Math.Abs(other.Y-278)<5,"free hand on keyboard",i);
                if(bao.SeaReach==1){
                    Check(Math.Abs(palm.X-(308+5.38*bao.DeskMouseX))<2&&
                        Math.Abs(palm.Y-(279+2.88*bao.DeskMouseY))<5,"human contact above mouse wheel",i);
                }else if(bao.SeaReach==0)
                    Check(Math.Abs(palm.X-254)<4&&Math.Abs(palm.Y-278)<5,"return to keyboard",i);
                var mint=image.GetPixel(106,302);
                Check(mint.G-mint.R>45&&mint.G>170,"new teal keycaps",i);
                Color hand=image.GetPixel((int)palm.X,(int)palm.Y);
                Check(hand.R>220&&hand.R-hand.B>10&&hand.A>230,"missing human hand",i);
            }
            // Walk and sit on the same CatArt, without reloading a skin.
            foreach(int dir in new[]{-1,1}){
                bao.Stride=dir;bao.TravelTurn=dir;bao.TravelPhase=.25;
                g.Clear(Color.Transparent);art.Frame(g,440,374,bao,0,0);
                Check(image.GetPixel(106,302).A<50,"desk hidden during built-in walk",189);
                bao.Stride=0;bao.TravelTurn=0;bao.Tick(.35);
                g.Clear(Color.Transparent);art.Frame(g,440,374,bao,0,0);
                Color key=image.GetPixel(106,302);
                Check(key.G-key.R>45&&key.G>170&&art.TestBaoContact(1).X<260,"new desk after built-in walk",190);
            }
            bao.StopSeaPointer();
            Check(bao.SeaReach==0&&!bao.SeaUsingPointer,"human input disabled",190);
            bao.Friend=Companion.Cat;
            Check(!bao.UsesDeskPointer,"cat unaffected",191);
        }
        Console.WriteLine("Doubao OK standard human desk, grip, switch orientation, fixed keyboard, independent typing and return");
    }
    static int Main(string[] args){
        try{Replay(args);return 0;}
        catch(Exception problem){Console.Error.WriteLine(problem.Message);return 1;}
    }
    static void Replay(string[] args){
        CheckReset();CheckReversal();CheckReversal(Companion.Bee);CheckDoubao();CheckPalmMotion();
        CheckLayers(24);CheckLayers(30);CheckLayers(60);
        bool preview=args.Length==1&&args[0]=="preview";
        const string folder="build/mouse-video";
        if(preview)Directory.CreateDirectory(folder);
        using(var b=Create())
        using(var art=new CatArt())
        using(var image=new Bitmap(W,H,PixelFormat.Format24bppRgb))
        using(var g=Graphics.FromImage(image))
        using(var fill=new LinearGradientBrush(new Rectangle(0,0,W,H),
            Color.FromArgb(210,234,252),Color.FromArgb(246,250,255),84f)){
            var mouse=new Pointer();
            for(int i=0;i<Count;i++){
                Step(b,ref mouse,i);
                if(i==44)Check(b.DeskMouseX==0&&b.DeskMouseY==0,"stationary before contact",i);
                if(i==180)Check(b.DeskMouseX<-.65,"mouse stays when released",i);
                if(!preview&&i%18!=0&&i!=73&&i!=132&&i!=172&&i!=312&&(i<40||i>48)&&i!=14&&i!=18)continue;
                g.FillRectangle(fill,0,0,W,H);
                art.Frame(g,W,H,b,mouse.x,mouse.y);
                if(i==0||i==14||i==18||i==73||i==132||i==172||i==312||i>=40&&i<=48)image.Save("build/desk-"+i+".png",ImageFormat.Png);
                if(i==0||i==172||i==312){
                    int left=HandPixels(image,152),right=HandPixels(image,219);
                    Check(left>300&&right>300,"both hands over keys "+left+"/"+right,i);
                    Color space=image.GetPixel(370,534);
                    Check(space.R>225&&space.G>145&&space.B<160,"space bar facing character "+space,i);
                }
                if(i==73||i==132){
                    Check(HandPixels(image,152)>300&&HandPixels(image,219)<80,"free hand on keyboard",i);
                    // The device is on the right of the picture. Both switches
                    // must be on the near edge of the mouse under her fingers.
                    // Centre on the wheel of the illustrated mouse. The new
                    // curved button faces end above its lower brown rim.
                    int x=(int)Math.Round(2*(CatArt.DeskX+CatArt.DeskScale*(935+12*b.DeskMouseX)));
                    int y=(int)Math.Round(2*(CatArt.DeskY+CatArt.DeskScale*(902+9*b.DeskMouseY)));
                    int count=0,opposite=0;
                    for(int dx=5;dx<=25;dx++)for(int dy=2;dy<=18;dy++){
                        for(int sign=-1;sign<=1;sign+=2){
                            Color c=image.GetPixel(x+sign*dx,y+dy);
                            if(i==73?c.R==255&&c.G==153&&c.B==123:c.R==127&&c.G==220&&c.B==217){
                                if((sign>0)==(i==73))count++;else opposite++;
                            }
                        }
                    }
                    Check(count>50&&opposite==0,"front-facing button "+count+"/"+opposite,i);
                }
                if(preview&&i<240)image.Save(Path.Combine(folder,i.ToString("D4")+".png"),ImageFormat.Png);
            }
            // End the demo with a second reach in half time, still sampling
            // the actual simulation between frames. No synthesized images.
            if(preview)for(int i=240;i<Count;i++){
                b.Tick(.5/Fps);
                float move=Smooth(i,250,288);
                bool held=i>=269&&i<286;
                b.WhalePointer(mouse.x+.99f*move,mouse.y+.62f*move,held,false);
                if(i>250&&i<=288)b.Mouse(i==269);
                g.FillRectangle(fill,0,0,W,H);
                art.Frame(g,W,H,b,b.PointerX,b.PointerY);
                image.Save(Path.Combine(folder,i.ToString("D4")+".png"),ImageFormat.Png);
                if(i==Count-1)Check(b.SeaReach==0&&b.WhaleTyping,"slow playback return",i);
            }
        }
        Console.WriteLine("Sea pointer OK: both holds, drags, typing, release, standing, reset and noise; "+Count+" ticks");
    }
}
