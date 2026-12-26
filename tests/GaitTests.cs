using System;
using System.Drawing;
using Tuanli;

class GaitTests {
    static void Check(bool value,string label){
        if(!value)throw new Exception(label);
    }
    static void Cycle(){
        foreach(Temper kind in Enum.GetValues(typeof(Temper))){
            var profile=Gait.For(kind);
            foreach(int dir in new[]{1,-1}){
                var last=new WalkCycle(0,dir,profile.Distance,1);
                double dot=0;
                for(int n=1;n<=1000;n++){
                    var step=new WalkCycle(n*.001,dir,profile.Distance,1);
                    var opposite=new WalkCycle(WalkCycle.Stance-n*.001,-dir,profile.Distance,1);
                    Check(step.Left.Planted||step.Right.Planted,"both shoes lifted");
                    Check(Math.Abs(step.Left.ArmX+step.Right.ArmX)<.0001,"arm opposition");
                    for(int s=-1;s<=1;s+=2){
                        var a=last.Side(s);var b=step.Side(s);
                        dot+=b.X*b.ArmX;
                        Check(Math.Abs(b.X-opposite.Side(s).X)<.001&&Math.Abs(b.Lift-opposite.Side(s).Lift)<.001,"turning contact");
                        Check(Math.Abs(b.X-a.X)<.00201*profile.Distance&&Math.Abs(b.Lift-a.Lift)<.008,"discontinuous foot");
                        if(b.Planted){
                            Check(Math.Abs(b.Lift)+Math.Abs(b.Pitch)<.0001,"heel above floor");
                            if(a.Planted){
                                double move=Gait.Progress(n*.001)-Gait.Progress((n-1)*.001);
                                Check(Math.Abs(b.X-a.X+dir*move*profile.Distance)<.0001,"ground velocity");
                            }
                        }
                        if(b.Lift>.85)Check(step.Side(-s).ArmUp>b.ArmUp,"hand and lifted shoe on same side");
                    }
                    last=step;
                }
                Check(dot< -100*profile.Distance,"arm and leg should oppose");
            }
        }
        Console.WriteLine("Gait OK continuous two-step cycles, diagonal swing and direction reversals");
    }

    static void Timing(){
        foreach(Temper kind in Enum.GetValues(typeof(Temper))){
            var gait=Gait.For(kind);
            foreach(int w in new[]{176,304,440,616}){
                double phase=0,mid=.25,landing=.5;
                double edge=gait.Advance(w,ref phase,.02);
                double crest=gait.Advance(w,ref mid,.02);
                Check(edge<crest*.02&&Math.Abs(edge-gait.Advance(w,ref landing,.02))<.00001,"no pause at touchdown");
                double distance=edge+gait.Advance(w,ref phase,gait.Seconds*.5-.02);
                Check(Math.Abs(distance-w*gait.Distance/880.0)<.0001,"one step distance");
                float peak=WalkCycle.Peak(w);
                foreach(double start in new[]{0.0,.5}){
                    var down=new WalkCycle(start,1,gait.Distance,1);
                    var high=new WalkCycle(start+.25,1,gait.Distance,1);
                    float height=high.Elevation(peak)*w/440;
                    float dip=-down.Elevation(peak)*w/440;
                    Check(height>=7.99&&height<=12.01&&dip>=1&&dip<=2,"bounce or compression out of range");
                }
            }
        }
        Console.WriteLine("Gait OK pause on each foot, fixed step distance, double bounce and landing compression");
    }
    static void Finish(){
        var area=new Rectangle(0,0,1600,760);
        var size=new Size(304,258);
        foreach(int dir in new[]{-1,1})
        using(var b=new Brain{Friend=Companion.Whale,Sound=false,SleepAfter=0}){
            var route=new Trail();
            var p=new Point(dir>0?250:960,502);
            p=route.Step(area,size,p,b,0);
            Check(b.Steps.Weight==0&&b.Steps.HeadTurn==0,"entry starts in neutral");
            b.Tick(.0625);
            p=route.Step(area,size,p,b,.0625);
            Check(Math.Abs(b.Steps.Weight-.5)<.001,"smooth entry");
            b.Tick(.1575);
            p=route.Step(area,size,p,b,.1575);
            var peak=b.Steps;
            Check(p.X==(dir>0?265:945)&&Math.Abs(b.WalkPhase%WalkCycle.Stance-.25)<.0001,"ground spawn or peak position");
            Check(peak.ParamAngleX*dir>0&&peak.ParamBodyAngleX*dir>0&&peak.ParamBodyAngleZ*dir>0&&
                  Math.Abs(peak.ParamBodyAngleZ)<=3,"facing");
            route.Reset(b);
            Check(b.Settling&&Math.Abs(b.Steps.ParamAngleX-peak.ParamAngleX)<.001,"abrupt release");
            b.Tick(.125);route.Reset(b);
            var half=b.Steps;
            Check(Math.Abs(half.ParamBodyAngleX-peak.ParamBodyAngleX*.5)<.001&&
                  Math.Abs(half.ParamAngleX-peak.ParamAngleX*.5)<.001&&
                  Math.Abs(half.ParamBodyAngleZ-peak.ParamBodyAngleZ*.5)<.001,"half-time fade");
            b.Tick(.126);
            Check(!b.Settling&&b.Steps.ParamBodyAngleZ==0&&b.Steps.HeadTurn==0&&b.Steps.BodyTurn==0,"release after 250 ms");
        }
        Console.WriteLine("Gait OK both headings, mirrored lean and 250 ms smooth stop");
    }
    static void Ledge(){
        var area=new Rectangle(0,0,2400,1000);
        var world=new DesktopWorld(new[]{area},new WindowEdge(9,new Rectangle(220,590,1940,320)));
        var size=new Size(440,374);
        foreach(int dir in new[]{-1,1})
        using(var b=new Brain{Friend=Companion.Whale,Sound=false,SleepAfter=0}){
            var trail=new Trail();
            var start=new Point(dir>0?450:1540,244);
            var p=start;
            for(int i=0;i<455;i++)p=trail.Step(world,size,p,b,.01,null);
            Check(b.Perched&&b.WalkPhase==0&&p==start&&b.Steps.Weight==0,"seated phase");
            for(int i=0;i<50;i++)p=trail.Step(world,size,p,b,.01,null);
            Check(b.Perched&&Math.Abs(p.X-start.X-dir*44)<=1&&p.Y==start.Y,"window step distance");
            var next=trail.Step(world,size,p,b,.02,null);
            Check(Math.Abs(next.X-p.X)<=1,"window heel pause");
        }
        Console.WriteLine("Gait OK window rest freezes phase and first ledge step ends in a pause");
    }

    static void Travel(){
        var area=new Rectangle(0,0,3400,1000);
        foreach(int w in new[]{176,440,616})
        foreach(int direction in new[]{1,-1})
        foreach(double dt in new[]{1.0/120,.033,.09})
        using(var b=new Brain{Friend=Companion.Whale,Sound=false}){
            var trail=new Trail();
            var size=new Size(w,w*374/440);
            var p=new Point(direction>0?500:2250,area.Bottom-size.Height);
            p=trail.Step(area,size,p,b,dt);
            var gait=Gait.For(b.Nature);
            double turns=b.WalkPhase;
            for(double elapsed=dt;elapsed<2.2;elapsed+=dt){
                var old=p;
                p=trail.Step(area,size,p,b,dt);
                double expected=(Gait.Progress(turns+dt/gait.Seconds)-Gait.Progress(turns))*w*gait.Distance/440;
                Check(direction==b.Stride&&Math.Abs((p.X-old.X)*direction-expected)<1.001,"distance clock / DPI "+w+" "+direction+" "+dt+" "+b.Stride+" "+p+" "+old+" "+expected);
                turns=b.WalkPhase;
            }
            trail.Reset(b);
            Check(!b.TravelPhase.HasValue,"stale route clock");
        }
        Console.WriteLine("Gait OK screen motion follows ground distance at three sizes and three frame rates");
    }
    // Exercise actual sprite compositing. In the middle of single support,
    // only the shoe in contact reaches the bottom scan lines. Ignore shadow.
    static double Shoe(CatArt art,Brain b,double phase,Bitmap tile,Graphics g,out int bottom){
        b.TravelPhase=phase;b.TravelTurn=b.Stride;g.Clear(Color.Transparent);
        art.Frame(g,440,374,b,0,0);
        int min=440,max=0;bottom=0;
        int floor=b.Friend==Companion.Whale?344:361;
        for(int y=floor+6;y>=floor-8;y--){
            for(int x=45;x<380;x++){
                Color px=tile.GetPixel(x,y);
                if(px.A<170)continue;
                min=Math.Min(min,x);max=Math.Max(max,x);bottom=Math.Max(y,bottom);
            }
            if(bottom!=0&&bottom-y>=2)break;
        }
        Check(min<=max&&bottom>=floor-5&&bottom<=floor+3,"contact missing "+b.Nature+" "+phase+" "+bottom);
        return (min+max)*.5;
    }
    static void Contact(){
        double worst=0;
        using(var art=new CatArt())
        using(var square=new Bitmap("package/stage/portrait.png"))
        using(var bob=new Bitmap("package/stage/bob.png"))
        using(var pair=new BobPair(new Bitmap("package/stage/cheer.png")))
        using(var tile=new Bitmap(440,374))
        using(var g=Graphics.FromImage(tile)){
            bob.Tag=pair;square.Tag="square";
            for(int i=0;i<5;i++)
            using(var b=new Brain(new Random(31)){Friend=(Companion)i,Sound=false,Theme=0}){
                if(i==3)b.Picture=square;if(i==4)b.Picture=bob;
                foreach(int dir in new[]{-1,1})foreach(double offset in new[]{0.0,.5}){
                    b.Stride=dir;
                    int baseY;
                    double x=Shoe(art,b,offset+.21,tile,g,out baseY);
                    foreach(double t in new[]{.24,.28,.32,.35}){
                        int y;
                        double next=Shoe(art,b,offset+t,tile,g,out y);
                        double drift=Math.Abs(next-x+dir*(Gait.Progress(t)-Gait.Progress(.21))*Gait.For(b.Nature).Distance);
                        worst=Math.Max(worst,drift);
                        Check(Math.Abs(y-baseY)<=1&&drift<=2.1,"sliding foot "+b.Nature+" "+dir+" "+offset+" "+t+" "+drift);
                    }
                }
            }
        }
        Console.WriteLine("Gait OK five characters, both feet and directions. Max sampled contact drift at 440 px = "+worst.ToString("F2")+" px");
    }
    static void CatTurn(){
        using(var art=new CatArt())
        using(var cat=new Brain(new Random(7)){Friend=Companion.Cat,Sound=false,Stride=1,Theme=0})
        using(var tile=new Bitmap(440,374))
        using(var g=Graphics.FromImage(tile)){
            for(int n=0;n<121;n++){
                cat.TravelTurn=(n-60)/60f;
                cat.TravelPhase=WalkCycle.Wrap(n/48.0);
                cat.Stride=n<60?-1:1;
                g.Clear(Color.Transparent);
                art.Frame(g,440,374,cat,0,0);
                for(int y=0;y<374;y++)
                    Check(tile.GetPixel(0,y).A<2&&tile.GetPixel(439,y).A<2,"cat side cropped "+n);
                int min=440,max=0;
                for(int x=0;x<440;x++){
                    if(tile.GetPixel(x,128).A<225)continue;
                    min=Math.Min(min,x);max=Math.Max(max,x);
                }
                Check(max-min>150,"missing head on turn");
                int axis=(min+max)/2;
                for(int y=134;y<=248;y++)Check(tile.GetPixel(axis,y).A>210,"neck gap "+n+" at "+y);
                if(n==60)Check(Math.Abs(axis-215)<5,"head skipped turn center");
            }
        }
        Console.WriteLine("Gait OK cat head, neck and body connected through 121 turning frames");
    }
    static void CatShoulder(){
        using(var art=new CatArt())
        using(var cat=new Brain(new Random(4)){Friend=Companion.Cat,Sound=false,Theme=0})
        using(var tile=new Bitmap(440,374))
        using(var g=Graphics.FromImage(tile)){
            foreach(int dir in new[]{-1,1}){
                cat.Stride=dir;cat.TravelTurn=dir;
                int min=440,max=0;
                for(int n=0;n<48;n++){
                    cat.TravelPhase=n/48.0;
                    g.Clear(Color.Transparent);
                    art.Frame(g,440,374,cat,0,0);
                    int edge=0;
                    for(int x=6;x<=45;x++){
                        var p=tile.GetPixel(215+x*dir,273);
                        if(p.A>200&&p.R<140&&p.G<90){edge=x;break;}
                    }
                    Check(edge!=0,"missing inner foreleg contour");
                    min=Math.Min(min,edge);max=Math.Max(max,edge);
                    for(int y=240;y<283;y++){
                        var p=tile.GetPixel(215+dir*(edge+14),y);
                        Check(p.A>210,"gap between chest and foreleg");
                    }
                }
                Check(max-min>=10,"fixed shoulder while walking");
            }
        }
        Console.WriteLine("Gait OK shoulder travels with front paw, attached in 96 left/right samples");
    }
    // Read the lips, iris or glass position from actual frames. A mirrored stride with a
    // permanently frontal face must not pass the direction test.
    static void UprightTurn(){
        using(var art=new CatArt())
        using(var sponge=new Bitmap("package/stage/portrait.png"))
        using(var bob=new Bitmap("package/stage/bob.png"))
        using(var pair=new BobPair(new Bitmap("package/stage/cheer.png")))
        using(var tile=new Bitmap(440,374))
        using(var g=Graphics.FromImage(tile)){
            bob.Tag=pair;sponge.Tag="square";
            foreach(int i in new[]{1,3,4})
            using(var b=new Brain(new Random(12)){Friend=(Companion)i,Sound=false,Theme=0}){
                if(i>1)b.Picture=i==3?sponge:bob;
                for(int n=-20;n<=20;n++){
                    b.TravelPhase=.25;b.Stride=n<0?-1:1;b.TravelTurn=n/20f;
                    g.Clear(Color.Transparent);art.Frame(g,440,374,b,0,0);
                    // Doubao's trouser legs separate below the waist at y=244.
                    for(int y=86;y<(i==1?238:254);y++)
                        Check(tile.GetPixel(215,y).A>205,"upright torso gap "+i+" "+n+" "+y);
                    if(Math.Abs(n)!=20)continue;
                    int sum=0,count=0;
                    // Locate the mouth relative to the crown. The right-facing bob
                    // covers the ear, and the walk no longer uses a fixed head height.
                    int start=i==3?106:85;
                    if(i==1){
                        int crown=0;
                        while(crown<140&&CountPixels(tile,135,crown,160,1,c=>c.R<120)<6)crown++;
                        start=crown+68;
                    }
                    for(int y=start;y<start+(i==1?18:32);y++)
                    for(int x=103;x<=327;x++){
                        var px=tile.GetPixel(x,y);
                        if(px.A<210)continue;
                        bool eye=i==3?px.B>px.R+45:i==1?px.R>175&&px.R>px.G+72&&px.B>75&&px.G>85:px.R>210&&Math.Abs(px.R-px.B)<23&&px.G>200;
                        if(eye){sum+=x-215;count++;}
                    }
                    Check(count>15&&b.Stride*sum>count*(i==1?10:6),"face pointing wrong way "+i+" "+n+" "+sum+"/"+count);
                }
            }
        }
        Console.WriteLine("Gait OK three upright turns, connected torsos and directional faces in 123 samples");
    }
    // A sleeve, shoe or wrist separating from its parent during a swing
    // creates a disconnected opaque island. Ignore shadows and tiny edge dust.
    static void BaoAttachments(){
        using(var art=new CatArt())
        using(var b=new Brain(new Random(13)){Friend=Companion.Bee,Theme=0,Sound=false})
        using(var tile=new Bitmap(440,374))
        using(var g=Graphics.FromImage(tile)){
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
                for(int j=0;j<pixels.Length;j++)if(pixels[j]<0)disconnected++;
                Check(disconnected<25,"detached pixels "+disconnected+" at "+dir+" "+k);
            }
        }
        Console.WriteLine("Gait OK Doubao silhouette connected at 96 stride and 32 turn samples");
    }
    static int CountPixels(Bitmap frame,int x,int y,int w,int h,Predicate<Color> match){
        int hits=0;
        for(int row=y;row<y+h;row++)for(int col=x;col<x+w;col++){
            Color c=frame.GetPixel(col,row);
            if(c.A>200&&match(c))hits++;
        }
        return hits;
    }
    static void BaoPoses(){
        using(var art=new CatArt())
        using(var frame=new Bitmap(440,374))
        using(var g=Graphics.FromImage(frame)){
            Predicate<Color> skin=c=>c.R>222&&c.G>155&&c.B>125&&c.R-c.B>19;
            Predicate<Color> sleeve=c=>c.R<60&&Math.Abs(c.R-c.B)<9;
            foreach(int side in new[]{-1,1})
            using(var b=new Brain(new Random(10)){Friend=Companion.Bee,Sound=false,Theme=0}){
                b.HighFive(side);b.Tick(.35);
                g.Clear(Color.Transparent);art.Frame(g,440,374,b,0,0);
                int hand=201+side*125;
                Check(b.State==Mood.Five&&CountPixels(frame,hand-24,99,48,60,skin)>570,"open high five "+side);
                Check(CountPixels(frame,hand-24,170,48,48,sleeve)>430,"sleeve under palm "+side);
            }
            using(var b=new Brain(new Random(10)){Friend=Companion.Bee,Sound=false,Theme=0}){
                b.Feed();b.Tick(.72);
                g.Clear(Color.Transparent);art.Frame(g,440,374,b,0,0);
                Check(b.State==Mood.Feed&&CountPixels(frame,180,195,48,42,c=>c.R>190&&c.R-c.B>80&&c.G>120)>250,"bread at mouth");
                foreach(int x in new[]{155,227})
                    Check(CountPixels(frame,x,204,29,38,skin)>175,"finger contact with bread "+x);
            }
            using(var b=new Brain(new Random(10)){Friend=Companion.Bee,Sound=false,Theme=0}){
                b.Nap();b.Tick(2.55);
                g.Clear(Color.Transparent);art.Frame(g,440,374,b,0,0);
                Check(b.State==Mood.Sleep&&CountPixels(frame,183,252,52,17,sleeve)>650,"folded arms");
            }
            using(var b=new Brain(new Random(10)){Friend=Companion.Bee,Sound=false,Theme=0,Stride=1,TravelTurn=1}){
                int[] top=new int[4];
                for(int j=0;j<4;j++){
                    b.TravelPhase=j*.25;
                    g.Clear(Color.Transparent);art.Frame(g,440,374,b,0,0);
                    while(top[j]<140&&CountPixels(frame,135,top[j],160,1,c=>c.R<120)<6)top[j]++;
                }
                for(int j=0;j<4;j+=2){
                    int bounce=top[j]-top[j+1];
                    Check(bounce>=4&&bounce<=8,"rendered step rise "+bounce);
                }
            }
        }
        Console.WriteLine("Doubao poses OK both raised palms, sleeves, bread in hands, sleeping and two rendered bounces");
    }
    static int Main(){
        try{Cycle();Timing();Travel();Finish();Ledge();Contact();CatTurn();CatShoulder();UprightTurn();BaoAttachments();BaoPoses();return 0;}
        catch(Exception e){Console.WriteLine(e.Message);return 1;}
    }
}
