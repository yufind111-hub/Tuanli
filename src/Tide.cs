using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;

namespace Tuanli {
 // Coordinates are in the 1024 x 1152 bind pose. The desktop physics clock
 // is the only source of phase. Root travel is already applied by Trail.
 internal struct Motion {
    public const double Tau=2*Math.PI;
    public double U,Swing,Arm,Arc,Turn,Drive,Look,Body,Rear,Rise,RestSwing;
    public int Support,Sign;
    public bool Turning,Walking;
    double step;
    public double Track(int side){return side*(66-22*Body-17*Drive);}
    public double Floor(int side){return 1108-(side<0?(30-20*Drive)*Body:0);}
    public double Lift(int side){return side==Support?0:Arc;}
    public double Ankle(int side){
        double half=.5*U;
        double moved=2*step*Gait.Progress(half);
        return side==Support?moved-.5*step:moved+.5*step-2*step*U*U*(3-2*U);
    }
    public static int View(double strength){return strength>.75?2:strength>.245?1:0;}
    public double FootRise(int side){
        if(!Turning)return 54*Lift(side);
        double contact=Turn<.5?(side<0?Turn:0):(side>0?Turn-1:0);
        double arc=(float)Math.Sin(Tau*contact);
        return 20*arc*arc;
    }
    public double FootPitch(int side){return Lift(side)*(3.7-14*Math.Cos(U*Math.PI));}
    public double Follow(int side){return side*Support*Math.Cos(Math.PI*U-.45)*Drive;}
    public double Lean {get{return -1.45*Drive+1.15*Swing;}}
    public double Nod {get{return -.55*Drive+.7*Swing;}}
    public double Settle {get{return Turning?9*Math.Pow((float)Math.Sin(Turn*2*Math.PI),2)-4*(float)Math.Sin(Turn*Math.PI):0;}}
    public Motion(Brain b,float scale,float elevation,bool walking,float? heading=null):this(){
        var cycle=b.Steps;
        double facing=walking&&b.TravelPhase.HasValue&&!b.Settling?b.TravelTurn:b.SeaHeading;
        if(walking&&!b.TravelPhase.HasValue&&b.Stride!=0)facing=b.Stride;
        if(heading.HasValue)facing=heading.Value;
        this=new Motion(b.WalkPhase,facing,cycle.Weight,Gait.For(b.Nature).Distance/scale,
            walking?elevation/scale:4*Math.Sin(b.Time*2.6),walking,b.Time);
    }
    internal Motion(double turns,double facing,double weight,double distance,double rise,bool walking=true,double time=0):this(){
        Walking=walking;
        Sign=facing<0?1:-1;
        Body=Math.Min(1,Math.Abs(facing));
        Look=Math.Min(1,Body*1.13);
        Rear=Body;
        Turning=Body<.999;
        Turn=.5*(1-facing);
        double phase=2*WalkCycle.Wrap(turns);
        U=phase%1;
        Support=phase<1?1:-1;
        Drive=walking?weight*Body:0;
        step=distance*.5*Drive;
        Arm=Support*Math.Cos(Math.PI*U-.14)*Drive;
        Swing=Support*Math.Sin(Math.PI*U-.16)*Drive;
        Arc=Math.Pow(Math.Sin(Math.PI*U),2)*Drive;
        Rise=walking?rise*Body:rise;
        RestSwing=walking?0:2*Math.Sin(time*2.6-.9);
    }
 }
 internal sealed class Tide:IDisposable {
    readonly Bitmap[] parts=new Bitmap[20];
    public static readonly int[][] atlas={
        new[]{0,1101,595,416,402},new[]{0,770,30,594,531},new[]{0,746,619,165,380},new[]{0,918,619,154,380},
        new[]{3,96,17,704,998},new[]{3,1175,88,276,865},new[]{3,854,88,270,865},new[]{0,187,4,526,545},
        new[]{1,1114,593,410,407},new[]{1,784,32,586,528},new[]{1,804,635,125,371},new[]{1,965,635,125,371},
        new[]{1,10,584,473,437},new[]{1,483,636,108,328},new[]{1,643,636,111,328},new[]{1,157,5,619,555},
        new[]{2,214,2,501,508},new[]{2,802,1,553,508},new[]{2,195,529,479,490},new[]{2,809,519,582,504}
    };

    Graphics g;
    internal static readonly bool Available=typeof(Tide).Assembly.GetManifestResourceInfo("sea-turn.dat")!=null;
    internal Tide(){
        using(var input=typeof(Tide).Assembly.GetManifestResourceStream("sea-turn.dat"))
        using(var reader=new BinaryReader(input)){
            for(int i=0;i<parts.Length;i++){
                int length=reader.ReadInt32();
                if(length==0)continue;
                using(var bytes=new MemoryStream(reader.ReadBytes(length)))
                using(var p=new Bitmap(bytes))
                    parts[i]=p.Clone(new Rectangle(Point.Empty,p.Size),PixelFormat.Format32bppPArgb);
            }
        }
    }
    public void Dispose(){foreach(var p in parts)if(p!=null)p.Dispose();}
    static float S(double x){return (float)Math.Sin(x);}
    GraphicsState At(double x,double y,double degrees=0,double sx=1,double sy=1){
        var save=g.Save();g.TranslateTransform((float)x,(float)y);
        if(degrees!=0)g.RotateTransform((float)degrees);
        if(sx!=1||sy!=1)g.ScaleTransform((float)sx,(float)sy);
        return save;
    }
    void End(GraphicsState s){g.Restore(s);}
    void Paint(int id,float x,float y,float w,float h,float top=0,float end=1){
        var p=parts[id];
        g.DrawImage(p,new RectangleF(x,y+h*top,w,h*(end-top)),
          new RectangleF(0,p.Height*top,p.Width,p.Height*(end-top)),GraphicsUnit.Pixel);
    }
    void Leg(Motion m,int s){
        bool front=Motion.View(m.Body)==0;
        double lift=m.Lift(s);
        double lane=m.Track(s);
        double tip=m.Ankle(s),rise=m.FootRise(s);
        double x=512+lane+tip;
        double y=m.Floor(s)-rise;
        double pitch=m.FootPitch(s);
        double ankle=y-83;
        // Fold the trailing knee forward from the hip. Only the ankle
        // follows the planted contact, so the cuff can rotate in place.
        double knee=512+s*(66-34*m.Body)+.39*tip-24*lift+6*m.Swing;
        knee-=m.Body*(s<0?36:6)*(1-.65*m.Drive);
        knee+=m.Body*(s<0?-8:7)*m.Drive;
        double shin=Math.Atan2(knee-x,Math.Max(87,ankle-874))*180/Math.PI;
        int id=(front?10:2)+(s>0?1:0);
        float px=front?-45:s<0?-72:-71;
        float pw=front?90:s<0?122:114;
        var calf=At(x,ankle,shin);
        Paint(id,px,-201,pw,293,0,.72f);End(calf);
        var shoe=At(x,ankle,pitch);
        Paint(id,px,-201,pw,293,.665f,1);End(shoe);
    }
    void Arm(Motion m,int s){
        // Left-facing local coordinates: the near shoulder is behind
        // the waist centreline. View-right is the mirrored pose.
        bool front=Motion.View(m.Body)==0;
        int id=front||s>0?6:5;
        double lead=s*m.Arm;
        double follow=m.Follow(s);
        double side=m.Body;
        double anchor=512+s*112+(s>0?-16:23)*side;
        double angle=(s>0?-8:-1.5)*side-14*lead-4*s*(1-side);
        double size=s>0||front?1:1-.078*side;
        var upper=At(anchor,573+4*s*side,angle,(front&&s<0?1:-1)*size,size);
        float center=id==6?137:130;
        const float scale=.415f;
        float px=-center*scale;
        float w=atlas[id][3]*scale;
        float elbowX=id==6?-5:-4;
        // The elbow is above the cuff, leaving the wrist and fingers free.
        var elbow=At(elbowX,82,2.75+4.6*follow);
        g.TranslateTransform(-elbowX,-82);
        Paint(id,px,-52,w,330,.368f,1);End(elbow);
        Paint(id,px,-52,w,330,0,.465f);End(upper);
    }
    void SideHead(){
        // Project just the distant fin behind the fringe, leaving all
        // face, eyelash and near-fin pixels on their original head bone.
        var fin=new PointF[]{new PointF(-278,-126),new PointF(-226,-126),
            new PointF(-217,-121),new PointF(-213,-102),
            new PointF(-205,-87),new PointF(-196,-77),new PointF(-278,-77)};
        using(var clip=new GraphicsPath()){
            clip.AddPolygon(fin);
            var far=g.Save();
            g.TranslateTransform(-205,-92);g.ScaleTransform(.54f,1);g.TranslateTransform(205,92);
            g.SetClip(clip,CombineMode.Intersect);
            Paint(7,-272,-494,546,564);
            End(far);
            var face=g.Save();g.SetClip(clip,CombineMode.Exclude);
            Paint(7,-272,-494,546,564);End(face);
        }
    }
    public void Draw(Graphics dest,Motion m,float scale,double left,double top){
        g=dest;
        var root=At(left+512*scale,top,0,m.Sign*scale,scale);
        g.TranslateTransform(-512,0);
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        // Low-opacity contact only, so the desktop is still visible beneath the shoes.
        if(!m.Walking)using(var shade=new SolidBrush(Color.FromArgb(18,36,36,79)))
        using(var dark=new SolidBrush(Color.FromArgb(27,34,36,74))){
            float depth=(float)(30*m.Body);
            g.FillEllipse(shade,343,1083-depth,332,40+depth);
            
            for(int s=-1;s<=1;s+=2){
                float strength=(float)(1-m.Lift(s)*.86);
                float x=(float)(512+m.Track(s)+m.Ankle(s)-10*m.Body);
                float y=(float)(m.Floor(s)+1);
                g.FillEllipse(shade,x-69*strength,y-12*strength,138*strength,24*strength);
                g.FillEllipse(dark,x-54*strength,y-7*strength,108*strength,14*strength);
            }
        }
        double time=(m.Support==1?0:Math.PI)+m.U*Math.PI;
        double bob=-m.Rise;
        double settle=m.Settle;
        double dy=bob+settle, hip=9*m.Swing;
        double lean=m.Lean;
        // Locate the skull, headband, fins and back hair from one neck
        // pivot. Re-centre it continuously as the face turns to camera.
        double hx=hip*.66+34*m.Look-2*m.Drive;
        double hy=dy*.94+6*m.Look+1.2*S(2*time-.6)*m.Drive;
        double nod=m.Nod;
        int gaze=Motion.View(m.Look),torso=Motion.View(m.Body);
        // Tail is occluded by the dress as the pelvis turns past the camera.
        if(m.Rear>.035){
            var tail=At(553+hip,870+dy*.69,-3.3+4.1*S(time-.92)*m.Drive+1.8*S(2*time+.1)*m.Drive
                +(m.Turning?10*S(Math.PI*m.Turn):m.RestSwing),m.Rear,1);
            Paint(0,-77,-158,457,308);End(tail);
        }
        var hair=At(512+hx,370+hy,nod*.42+2.8*S(time-.61)*m.Drive);
        if(gaze==2)Paint(1,-230,-218,611,592);
        else if(gaze==1)Paint(19,-271,-218,619,578);
        else{var pass=At(0,0,0,m.Sign,1);Paint(9,-315,-216,630,574);End(pass);}
        End(hair);
        Leg(m,-1);Leg(m,1);
        var body=At(512+hip,740+dy,lean);
        g.TranslateTransform(-512,-740);
        if(torso!=0)Arm(m,-1);
        if(torso==2){
            var suit=At(1024,0,0,-1,1);
            Paint(4,284,487,396,462);End(suit);
        }
        else if(torso==1)Paint(18,298,499,427,451);
        else{
            var facing=At(512,0,0,m.Sign,1);
            Paint(12,-222,502,444,448);End(facing);
        }
        if(torso==0)Arm(m,-1);
        Arm(m,1);
        End(body);
        var head=At(512+hx,521+hy,nod+(m.Turning?-.85*S(m.Turn*Math.PI):0));
        if(gaze==2)SideHead();
        else if(gaze==1)Paint(16,-276,-494,551,562);
        else{
            var front=At(0,0,0,m.Sign,1);
            Paint(17,-315,-494,630,562);
            End(front);
        }
        End(head);End(root);
        g=null;
    }
 }
}
