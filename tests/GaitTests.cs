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
    static int Main(){
        try{Cycle();Timing();Travel();Finish();Ledge();Contact();return 0;}
        catch(Exception e){Console.WriteLine(e.Message);return 1;}
    }
}
