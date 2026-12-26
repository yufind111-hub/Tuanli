using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using Tuanli;
internal static class BobRoamTests {
 static void Check(bool pass,string reason){if(!pass)throw new InvalidDataException(reason);}
 static void CheckFrames(CatArt art,Brain b,Bitmap tile,Graphics g){
            var pixels=new int[440*374];var work=new int[pixels.Length];
            var offsets=new[]{-441,-440,-439,-1,1,439,440,441};
            foreach(int dir in new[]{-1,1})
            for(int k=0;k<64;k++){
                b.Stride=dir;b.TravelPhase=k<48?k/48.0:0;
                b.TravelTurn=k<48?dir:dir*(1-(k-48)/8f);
                g.Clear(Color.Transparent);art.Frame(g,440,374,b,0,0);
                var bits=tile.LockBits(new Rectangle(0,0,440,374),System.Drawing.Imaging.ImageLockMode.ReadOnly,tile.PixelFormat);
                try{System.Runtime.InteropServices.Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);}
                finally{tile.UnlockBits(bits);}
                if(k<48){
                    // A 45-degree angle must retain two distinct irises.
                    // Amber stays on screen left, copper on screen right.
                    int amber=0,copper=0,xAmber=0,xCopper=0;
                    int eye=dir<0?153:272;
                    for(int y=86;y<122;y++)for(int x=eye-32;x<eye+33;x++){
                        var c=Color.FromArgb(pixels[y*440+x]);
                        if(c.A<210||c.R<100||c.R>211||c.B>86)continue;
                        if(c.G>c.R*.66&&c.G<c.R*.80&&c.G>c.B+26){
                            amber++;xAmber+=x;
                        }else if(c.G<c.R*.52&&c.G>c.B+6){
                            copper++;xCopper+=x;
                        }
                    }
                    Check(amber>15&&copper>15,"missing iris "+dir+" "+k+" "+amber+" "+copper);
                    Check(xCopper/copper-xAmber/amber>15,"reversed eyes "+dir+" "+k+" "+xAmber/amber+" "+xCopper/copper);
                }
                int seed=215+160*440,tail=1;
                Check(pixels[seed]<0,"missing torso");work[0]=seed;pixels[seed]=0;
                for(int j=0;j<tail;j++){
                    int a=work[j];
                    Check(a>=441&&a<pixels.Length-441&&a%440!=0&&a%440!=439,"cropped figure");
                    foreach(int offset in offsets){
                        int t=a+offset;
                        if(pixels[t]>=0)continue;
                        pixels[t]=0;work[tail++]=t;
                    }
                }
                int disconnected=0;
                for(int j=100*440;j<pixels.Length;j++)if(pixels[j]<0)disconnected++;
                Check(disconnected<25,"detached pixels "+disconnected+" at "+dir+" "+k);
            }
        
     Console.WriteLine("Bob OK: two distinct irises and connected limbs, 96 stride + 32 turn frames.");
 }
 static int Main(string[] args){
    try{Run(args);return 0;}
    catch(Exception e){Console.WriteLine(e.Message);return 1;}
 }
 static void Run(string[] args){
   string dir="../Bob-Roam/";
   using(var art=new CatArt())
   using(var pic=new Bitmap("package/stage/bob.png"))
   using(var pair=new BobPair(new Bitmap("package/stage/cheer.png")))
   using(var b=new Brain(new Random(12)){Friend=Companion.CustomB,Sound=false,Theme=0})
   using(var frame=new Bitmap(440,374))
   using(var g=Graphics.FromImage(frame)){
     pic.Tag=pair;b.Picture=pic;
     CheckFrames(art,b,frame,g);
     if(args.Length==0)return;
     Directory.CreateDirectory(dir);
     using(var strip=new Bitmap(1300,704))
     using(var c=Graphics.FromImage(strip)){
       c.Clear(Color.FromArgb(240,243,246));
       for(int j=0;j<2;j++)for(int k=0;k<5;k++){
          b.TravelPhase=k/8.0;b.TravelTurn=b.Stride=j==0?-1:1;
          g.Clear(Color.Transparent);art.Frame(g,440,374,b,0,0);
          c.DrawImage(frame,260*k+130-215*.89f,352*j+13,440*.89f,374*.89f);
       }
       strip.Save(dir+"Preview.png",ImageFormat.Png);
     }

     Directory.CreateDirectory("build/BobRoam/frames");
     var gait=Gait.For(b.Nature);
     Console.WriteLine("Stride "+gait.Distance+" per "+gait.Seconds);
     using(var sheet=new Bitmap(628,406))
     using(var canvas=Graphics.FromImage(sheet)){
       for(int f=0;f<216;f++){
          int n=f%108,sign=f<108?1:-1;
          double phase=Math.Min(4,n/24.0);
          b.Stride=sign;b.TravelPhase=phase;
          b.TravelTurn=n<96?sign:sign*(float)Math.Cos((n-96)*Math.PI/12);
          float x=(float)((Gait.Progress(phase)-2)*gait.Distance*sign);
          canvas.Clear(Color.FromArgb(245,247,250));
          canvas.DrawLine(Pens.LightGray,24,373,604,373);
          for(int z=0;z<21;z++)canvas.DrawLine(Pens.LightGray,34+z*28,373,34+z*28,378+(z%2)*4);
          var state=canvas.Save();
          canvas.TranslateTransform(314-215+x,12);art.Frame(canvas,440,374,b,0,0);canvas.Restore(state);
          sheet.Save("build/BobRoam/frames/"+f.ToString("D3")+".png",ImageFormat.Png);
       }
     }
   }
 }
}
