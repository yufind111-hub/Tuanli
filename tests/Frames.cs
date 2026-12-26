using System;
using System.Drawing;
namespace Tuanli{
    class Frames{
        static void Main(){
            try{CheckWardrobe();CheckWalking();}catch(Exception ex){Console.Error.WriteLine(ex);Environment.ExitCode=1;return;}
            using(var b=new Brain(new Random(41)))
            using(var art=new CatArt())
            using(var frame=new Bitmap(440*3,374*3))
            using(var g=Graphics.FromImage(frame)){
                g.Clear(Color.FromArgb(247,239,217));
                for(int i=0;i<9;i++){
                    b.Friend=(Companion)(i%3);
                    switch(i){
                    case 0:b.Theme=1;break;
                    case 1:b.Theme=2;b.Stroke(58);b.Tick(.61);break;
                    case 2:b.Theme=3;b.HighFive(1);b.Tick(.34);break;
                    case 3:b.Theme=1;b.TugTail();b.Tick(.65);break;
                    case 4:b.Theme=2;b.Play(true);for(int n=0;n<124;n++)b.Tick(.01);break;
                    case 5:b.Theme=3;b.Feed();b.Tick(.52);break;
                    case 6:b.Nap();b.Tick(2.72);break;
                    case 7:b.Theme=2;b.Wake();b.Tick(1);b.Mouse(true);b.Tick(.16);b.Key();b.Tick(.06);break;
                    case 8:b.Theme=1;b.HighFive(-1);b.Tick(.48);break;
                    }
                    var s=g.Save();g.TranslateTransform(i%3*440,i/3*374);
                    art.Frame(g,440,374,b,i==7?.9f:0,i==7?.5f:0);
                    g.Restore(s);
                }
                frame.Save("build/poses.png");
            }
        }
        static void CheckWalking(){
            using(var art=new CatArt())
            using(var sheet=new Bitmap(990,280))
            using(var g=Graphics.FromImage(sheet)){
                g.Clear(Color.FromArgb(255,248,228));
                for(int i=0;i<3;i++)using(var b=new Brain()){
                    b.Friend=(Companion)i;b.Theme=i+4;b.Stride=1;b.Weather=i;
                    b.Tick(.14+i*.32);
                    var s=g.Save();g.TranslateTransform(i*330,0);art.Frame(g,330,280,b,0,0);g.Restore(s);
                    using(var tile=new Bitmap(220,187))
                    using(var canvas=Graphics.FromImage(tile)){
                        b.Weather=0;
                        for(int k=0;k<80;k++){
                            b.Tick(.04);b.Climb=(float)Math.Sin(k*.15);b.Stride=k>40?1:-1;
                            canvas.Clear(Color.Transparent);art.Frame(canvas,220,187,b,0,0);
                            for(int x=0;x<220;x++)
                                if(tile.GetPixel(x,0).A!=0||tile.GetPixel(x,186).A!=0||
                                    x<187&&(tile.GetPixel(0,x).A!=0||tile.GetPixel(219,x).A!=0))
                                    throw new Exception("walk cropped "+b.Friend+" "+k);
                        }
                    }
                }
                sheet.Save("build/walk.png");
            }
        }
        static void CheckWardrobe(){
            const int w=220,h=187;
            using(var art=new CatArt())
            using(var sheet=new Bitmap(w*5,h*6))
            using(var dest=Graphics.FromImage(sheet))
            using(var tile=new Bitmap(w,h))
            using(var g=Graphics.FromImage(tile)){
                dest.Clear(Color.FromArgb(255,248,234));
                for(int i=0;i<3;i++)for(int j=0;j<10;j++)
                using(var b=new Brain(new Random(90))){
                    b.Friend=(Companion)i;b.Theme=j;
                    for(int k=0;k<72;k++){
                        if(k==8)b.TugTail();
                        if(k==25)b.HighFive(-1);
                        if(k==40)b.Feed();
                        if(k==62)b.Nap();
                        b.Tick(.1);
                        g.Clear(Color.Transparent);
                        art.Frame(g,w,h,b,0,0);
                        if(k==0)dest.DrawImageUnscaled(tile,j%5*w,(i*2+j/5)*h);
                        if(tile.GetPixel(w/2,h/2).A==0)throw new Exception("Missing face");
                        for(int n=0;n<w;n++){
                            if(tile.GetPixel(n,0).A>0||tile.GetPixel(n,h-1).A>0||
                               (n<h&&(tile.GetPixel(0,n).A>0||tile.GetPixel(w-1,n).A>0)))
                                throw new Exception("Clipped "+b.Friend+" outfit "+j+" frame "+k);
                        }
                    }
                }
                sheet.Save("build/friends.png");
                Console.WriteLine("All 30 character and outfit combinations passed.");
            }
        }
    }
}
