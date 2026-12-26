using System;
using System.Drawing;
using System.IO;
using Tuanli;

class WhaleTests {
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static void CheckMask(){
        using(var s=typeof(CatArt).Assembly.GetManifestResourceStream("whale.png"))
        using(var b=new Bitmap(s)){
            Check(b.GetPixel(2,2).A<5 && b.GetPixel(236,362).A<10 &&
                b.GetPixel(360,719).A<10 && b.GetPixel(612,412).A<10,"paper and shadow");
            Check(b.GetPixel(345,524).A>240 && b.GetPixel(390,97).A>240 &&
                b.GetPixel(320,638).A>200 && b.GetPixel(453,698).A>200,"apron, headband, hem and socks");
        }
    }
    static void Main(){
        CheckMask();
        using(var b=new Brain(new Random(52))){
            b.Friend=Companion.Whale;b.Sound=false;
            Check(!b.WhaleTyping && b.WhaleHeadHit(200,85)&&!b.WhaleHeadHit(200,244),"standing head");
            b.Mouse(false);Check(!b.WhaleTyping,"cursor motion");
            b.Key();b.Tick(.07);Check(b.WhaleTyping,"working");
            b.Tick(2.5);Check(!b.WhaleTyping,"return to idle");
            Check(b.SeaSide,"new whale is the built-in resting pose");
            b.WhaleTouch(117,248);Check(b.State==Mood.Tail,"right-facing fluke on left");
            b.Tick(2);b.SeaHeading=-1;b.WhaleTouch(300,248);Check(b.State==Mood.Tail,"left-facing fluke on right");
            b.Tick(2);b.WhaleTouch(110,131);Check(b.State==Mood.Five && b.PawSide<0,"left fin");
        }
        using(var art=new CatArt())
        using(var sheet=new Bitmap(3*440,2*374))
        using(var page=Graphics.FromImage(sheet)){
            for(int i=0;i<6;i++)using(var b=new Brain(new Random(31)))
            using(var frame=new Bitmap(440,374))
            using(var g=Graphics.FromImage(frame)){
                b.Friend=Companion.Whale;b.Sound=false;b.Theme=0;
                switch(i){
                    case 1:b.Key();b.Tick(.055);Check(b.LeftTap>.9,"left key");break;
                    case 2:b.Theme=1;b.Stride=1;b.Tick(.64);break;
                    case 3:b.Feed();b.Tick(.61);break;
                    case 4:b.Nap();b.Tick(2.7);break;
                    case 5:art.Profile(g,Companion.Whale,0,220,180,276);break;
                }
                if(i!=5)art.Frame(g,440,374,b,0,0);
                if(i==0){
                    Check(frame.GetPixel(180,145).A>220 && frame.GetPixel(110,236).A>220,"face and whale tail");
                    Check(frame.GetPixel(70,220).A<5 && frame.GetPixel(311,236).A<5,"no old fins, keyboard or paper");
                }
                if(i==1)Check(frame.GetPixel(307,287).A>220 && frame.GetPixel(180,310).A>220 && frame.GetPixel(307,322).A<10 && frame.GetPixel(190,107).A>220,"desk");
                if(i==5)Check(frame.GetPixel(220,175).A>220 && frame.GetPixel(99,56).A<10,"avatar");
                int x=i%3*440,y=i/3*374;
                using(var brush=new SolidBrush(i%2==0?Color.FromArgb(240,245,255):Color.FromArgb(43,53,83)))page.FillRectangle(brush,x,y,440,374);
                page.DrawImageUnscaled(frame,x,y);
                if(i<=1)frame.Save("build/whale-"+i+".png");
            }
            sheet.Save("build/whale-preview.png");
        }
        Console.WriteLine("Whale standing, typing, travel, feeding, napping, avatar, transparency and touch checks passed");
    }
}
