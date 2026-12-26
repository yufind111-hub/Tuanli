using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Tuanli;

// Run with "preview" to render build/sea-sequence/0000.png ... at 24 fps.
// The sequence uses the desktop renderer, input paths and clock throughout.
internal static class SeaMotionTests {
    const int W=440,H=374,Fps=24,Frames=504;
    static readonly int[] Picks={
        1,11,22, 29,39,50, 69,79,90,
        111,121,131, 155,161,168, 217,222,226,
        327,342,353, 383,411,421, 439,455,474
    };
    static readonly string[] Sheets={"fives","tail-walk-keys","jump-sleep-wake"};
    static readonly int[] Pixels=new int[W*H];
    static void Check(bool pass,string what,int frame){
        if(!pass)throw new Exception("Sea motion "+what+" at frame "+frame);
    }
    static void Step(Brain b,int i){
        if(i==24)b.WhaleTouch(110,131);
        if(i==64)b.WhaleTouch(270,131);
        if(i==104)b.WhaleTouch(300,248);
        if(i==152)b.Stride=1;
        if(i==206)b.Stride=0;
        if(i>=216&&i<=251&&(i-216)%5==0)b.Key();
        if(i==320)b.Respond("","","joy");
        if(i==376)b.Nap();
        if(i==468)b.Wake();
        b.Tick(1.0/Fps);
        switch(i){
            case 1: Check(!b.WhaleTyping&&b.State==Mood.Idle,"standing",i);break;
            case 39: case 79: Check(b.State==Mood.Five&&b.PawSide==(i==39?-1:1),"side",i);break;
            case 121:Check(b.State==Mood.Tail,"tail",i);break;
            case 161:Check(b.Stride!=0&&b.State==Mood.Idle,"stride",i);break;
            case 216:case 221:
                Check(b.WhaleTyping&&(i==216?b.LeftTap:b.RightTap)>.9,"key press",i);break;
            case 313:Check(!b.WhaleTyping,"typing release",i);break;
            case 342:Check(b.State==Mood.Happy,"joy",i);break;
            case 439:Check(b.State==Mood.Sleep,"sleep",i);break;
            case 474:Check(b.State==Mood.Wake,"wake",i);break;
        }
    }
    static void Validate(Bitmap frame,int i){
        var bits=frame.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,frame.PixelFormat);
        try{Marshal.Copy(bits.Scan0,Pixels,0,Pixels.Length);}finally{frame.UnlockBits(bits);}
        int visible=0,border=0;
        for(int n=0;n<Pixels.Length;n++){
            if((Pixels[n]>>24)>=0)continue; // alpha < 128
            visible++;
            if(n<W||n>=Pixels.Length-W||n%W==0||n%W==W-1)border++;
        }
        Check(visible>18000&&visible<96000,"visible area "+visible,i);
        Check(border==0,"clipped pixels "+border,i);
    }
    static Bitmap Background(){
        var bg=new Bitmap(W,H,PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(bg))
        using(var fill=new LinearGradientBrush(new Rectangle(0,0,W,H),
                       Color.FromArgb(217,237,248),Color.FromArgb(252,248,241),88f)){
            g.FillRectangle(fill,0,0,W,H);
        }
        return bg;
    }
    // Compare three simultaneous poses. Only the working sleeve, palm,
    // digits and matching keys should move when the other hand is at rest.
    static void CheckTypingIsolation(){
        using(var art=new CatArt())
        using(var frame=new Bitmap(W,H,PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(frame)){
            int[] rest=null;
            for(int side=0;side<3;side++){
                using(var pet=new Brain(new Random(31)){Friend=Companion.Whale,Theme=0,Sound=false,SleepAfter=0}){
                    pet.Key();pet.Tick(.3);
                    if(side==1)pet.Key();
                    pet.Tick(.35);
                    if(side!=0)pet.Key();
                    pet.Tick(.055);
                    g.Clear(Color.Transparent);
                    art.Frame(g,W,H,pet,0,0);
                    Validate(frame,side);
                    if(side==0){rest=(int[])Pixels.Clone();continue;}
                    int moving=0,other=0,face=0;
                    for(int y=80;y<291;y++)for(int x=88;x<338;x++){
                        if(Pixels[y*W+x]==rest[y*W+x])continue;
                        if(y<188)face++;
                        if(y<249||x>=181&&x<=191)continue;
                        if((x<181)==(side==1))moving++;else other++;
                    }
                    Check(moving>250&&other<10&&face<10,
                        "hands "+moving+"/"+other+" face "+face,side);
                }
            }
        }
        Console.WriteLine("Independent hands and stable face OK");
    }


    static void Main(string[] args){
        CheckTypingIsolation();
        bool preview=args.Length==1&&args[0]=="preview";
        string folder="build/sea-sequence";
        if(preview)Directory.CreateDirectory(folder);
        Directory.CreateDirectory("build");
        using(var b=new Brain(new Random(31)){Friend=Companion.Whale,Sound=false,Theme=0,SleepAfter=0})
        using(var art=new CatArt())
        using(var frame=new Bitmap(W,H,PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(frame))
        using(var light=Background())
        using(var flat=new Bitmap(W,H,PixelFormat.Format24bppRgb))
        using(var canvas=Graphics.FromImage(flat))
        using(var sheet=new Bitmap(3*W,3*H,PixelFormat.Format24bppRgb))
        using(var page=Graphics.FromImage(sheet)){
            int point=0;
            for(int i=0;i<Frames;i++){
                Step(b,i);
                bool take=point<Picks.Length&&i==Picks[point];
                if(!take&&!preview)continue;
                g.Clear(Color.Transparent);
                art.Frame(g,W,H,b,0,0);
                Validate(frame,i);
                if(preview){
                    canvas.DrawImageUnscaled(light,0,0);
                    canvas.DrawImageUnscaled(frame,0,0);
                    flat.Save(Path.Combine(folder,i.ToString("D4")+".png"),ImageFormat.Png);
                }
                if(take){
                    int cell=point%9,x=cell%3*W,y=cell/3*H;
                    if(cell%2==0)page.DrawImageUnscaled(light,x,y);
                    else using(var dark=new SolidBrush(Color.FromArgb(45,56,84)))page.FillRectangle(dark,x,y,W,H);
                    page.DrawImageUnscaled(frame,x,y);
                    if(cell==8)sheet.Save("build/sea-"+Sheets[point/9]+".png",ImageFormat.Png);
                    point++;
                }
            }
            Check(point==Picks.Length,"missing samples",Frames);
        }
        Console.WriteLine("Sea motion OK: {0} frames, alpha bounds, both sides, steps, typing, joy, sleep and wake",preview?Frames:Picks.Length);
    }
}

