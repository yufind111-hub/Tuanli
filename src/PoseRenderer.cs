using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli {
    // The same resolver is used by the studio and the desktop. Frames are always
    // entire silhouettes: clothing, hands, props and hair stay in their own image.
    internal static class PoseRenderer {
        internal static readonly string[] Modes={"auto","idle","sit","lie","prone","type","tap","wave","happy","feed"};
        static readonly string[] Tour={"idle","sit","type","lie","prone","wave","happy","feed","tap","walk1"};
        internal static bool Supported(PosePack p,string id){
            if(p==null||String.IsNullOrEmpty(id))return false;
            if(id=="auto"||p.Has(id))return true;
            if(id=="type")return p.Has("left")||p.Has("right");
            return Reclined(id)&&(p.Has(id+"-left")||p.Has(id+"-right"));
        }
        static bool Reclined(string id){return id=="sit"||id=="lie"||id=="prone";}
        static bool Wide(string id){return id.StartsWith("lie",StringComparison.Ordinal)||id.StartsWith("prone",StringComparison.Ordinal);}
        static string Typing(PosePack pack,string prefix,int hand,string fallback){
            string a=prefix+"left", b=prefix+"right";
            if(pack.Unstable(prefix))return pack.Has(fallback)?fallback:a;
            string pressed=hand<0?a:b;
            if(hand!=0&&pack.Has(pressed))return pressed;
            if(pack.Has(fallback))return fallback;
            if(pack.Has(a))return a;
            if(pack.Has(b))return b;
            return "idle";
        }
        // An unsupported fixed pose stays still. Never attach a keyboard or a
        // hand from a different perspective to a portrait or a reclining pose.
        static string Resolve(PosePack p,string pose,bool work,int hand,bool tap){
            if(p==null)return "idle";
            if(Reclined(pose)){
                if(work||!p.Has(pose)){
                    var key=Typing(p,pose+"-",hand,"");
                    if(key!="idle")return key;
                }
            }else if(pose=="type"||pose=="tap"||work&&pose=="auto"){
                if((tap||pose=="tap"&&hand!=0)&&p.Has("tap"))return "tap";
                var key=Typing(p,"",hand,"type");
                if(key!="idle")return key;
                if(p.Has("tap"))return "tap";
            }
            return p.Has(pose)?pose:"idle";
        }
        internal static string Select(Brain b){
            var p=b.Skin;
            if(p==null)return "idle";
            if(b.Sleeping)return p.Has("lie")?"lie":p.Has("prone")?"prone":p.Has("blink")?"blink":"idle";
            if(b.Party)return p.Has("happy")&&b.HolidayJoy?"happy":p.Has("wave")?"wave":"idle";
            if((b.Stride!=0||b.Settling)&&b.State==Mood.Idle){
                if(b.Rest>.65f&&p.Has("sit"))return "sit";
                if(p.Has("walk1")&&p.Has("walk2"))return b.WalkPhase<.5?"walk2":"walk1";
                return "idle";
            }
            switch(b.State){
                case Mood.Feed:if(p.Has("feed"))return "feed";break;
                case Mood.Happy:case Mood.Pet:case Mood.Dress:if(p.Has("happy"))return "happy";break;
                case Mood.Five:case Mood.Wake:if(p.Has("wave"))return "wave";break;
                case Mood.Play: return b.Contact<.32&&p.Has("wave")?"wave":"idle";
                case Mood.Drag: return p.Has("wave")?"wave":"idle";
            }
            string pose=b.SkinPose;
            double age=b.Time-b.LastStrokeKey;
            if(pose=="auto"){
                if(age>=2.3){
                    double phase=(b.Time-b.SkinSince)%47;
                    if(b.ScheduleMode==3&&p.Has("sit"))pose="sit";
                    else if(b.ScheduleMode==1&&p.Has("type"))pose="type";
                    else if(b.ScheduleMode==2&&p.Has("prone"))pose="prone";
                    else if(b.ScheduleMode==5&&p.Has("lie"))pose="lie";
                    else if(phase>34&&phase<42&&p.Has("prone"))pose="prone";
                    else if(phase>13&&phase<26&&p.Has("sit"))pose="sit";
                    b.WorkPosture=pose;
                }else if(b.WorkPosture!="auto"&&p.Has(b.WorkPosture+"-left")&&p.Has(b.WorkPosture+"-right")){
                    pose=b.WorkPosture;
                }
            }
            int hand=age<.155?b.HandSide:0;
            if(pose=="tap")hand=b.Time%.85<.29?1:0;
            var key=Resolve(p,pose,age<2.3,hand,b.DoubleTap);
            if(key=="idle"){
                if(p.Has("blink")&&b.Blink>.36)return "blink";
                if(b.Lip>.4f&&p.Has("talk")&&!p.Unstable("talk"))return "talk";
                if(b.CurrentFace!=Affect.Neutral){
                    string frame=PosePack.FaceKeys[(int)b.CurrentFace];
                    if(p.Has(frame)&&!p.Unstable(frame))return frame;
                }
            }
            return key;
        }
        internal static string Sample(PosePack p,string pose,double seconds){
            if(pose=="auto"){
                int start=(int)(seconds/2.2)%Tour.Length;
                for(int i=0;i<Tour.Length;i++){
                    string candidate=Tour[(start+i)%Tour.Length];
                    if(Supported(p,candidate)){pose=candidate;break;}
                }
            }
            if(pose=="walk1"&&p.Has("walk2")&&WalkCycle.Wrap(seconds/Gait.For(Temper.Guest).Seconds)>=.5)return "walk2";
            if(pose=="idle"&&p.Has("blink")&&seconds%3.7>3.55)return "blink";
            if(pose=="tap"&&p.Has("tap")&&seconds%.85<.29)return "tap";
            var t=seconds%2.2;
            int hand=(int)(t*4.6)%2==0?-1:1;
            if(t<.55||t>2.0)hand=0;
            return Resolve(p,pose,t>.55&&t<2,pose=="tap"?0:hand,false);
        }
        internal static void DrawPreview(Graphics g,Rectangle bounds,PosePack pack,string pose,double seconds,Rig skeleton=null){
            if(pack==null||bounds.Width<=0||bounds.Height<=0)return;
            string key=Sample(pack,pose,seconds);
            var area=new RectangleF(bounds.Left+bounds.Width*.045f,bounds.Top+bounds.Height*.04f,bounds.Width*.91f,bounds.Height*.90f);
            if(pose!="auto")skeleton=null;
            else if(skeleton!=null)key="idle";
            Draw(g,area,pack.Frame(key)??pack.Preview,key,pack.Half,0,false,skeleton,seconds,Rig.PreviewAction(seconds),pack.Layers);
        }
        static RectangleF Draw(Graphics g,RectangleF area,Bitmap image,string key,bool half,float lift,bool reverse,Rig rig=null,double time=0,int action=1,RigLayers layers=null,Brain input=null,float peak=0){
            float scaleY=Wide(key) ? .73f : (key=="sit"||key.StartsWith("sit-",StringComparison.Ordinal)) ? .91f : 1;
            if(half&&!Wide(key))scaleY=Math.Min(scaleY,.91f);
            int id=rig==null||rig.Motion==0?action:rig.Motion;
            bool seated=rig!=null&&key=="idle"&&layers!=null&&layers.Seated&&
                        !layers.Board.IsEmpty&&(id==4||id==9);
            float ground=seated?Math.Max(.65f,Math.Max(layers.Board.Bottom,layers.Mouse.Bottom)/(float)layers.Canvas.Height):layers!=null&&key=="idle"?layers.GroundY/(float)layers.Canvas.Height:1;
            float z=Math.Min(area.Width/image.Width,area.Height*scaleY/(image.Height*ground));
            if(rig!=null&&key=="idle")z*=layers==null?.87f:.96f;
            float w=image.Width*z,h=image.Height*z;
            // A layered rig bends its knees to lower the hips on contact.
            // Its shoes and ground shadow stay in the same coordinate frame.
            bool planted=rig!=null&&layers!=null&&key=="idle"&&id==3&&action==3&&input!=null&&input.Climb==0;
            bool turning=rig!=null&&rig.Structure!=2&&layers!=null&&layers.Turnable&&key=="idle"&&id==3&&(input==null||input.Climb==0);
            float x=area.Left+(area.Width-w)/2,y=area.Bottom-h*ground-(planted?0:lift);
            var state=g.Save();
            try{
                // A contact shadow belongs to the ground and never tracks the head.
                float sw=w*(Wide(key) ? .87f : half ? .75f : .57f);
                using(var pen=new SolidBrush(Color.FromArgb(31,73,45,68)))
                    g.FillEllipse(pen,area.Left+(area.Width-sw)/2,area.Bottom-area.Height*.018f,sw,area.Height*.036f);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                if(!turning&&input!=null&&action==3&&input.Climb==0){
                    var step=input.Steps;
                    float center=area.Left+area.Width*.5f;
                    g.TranslateTransform(center,area.Bottom);
                    if(!planted)g.RotateTransform(step.ParamBodyAngleZ);
                    g.ScaleTransform(1-.055f*Math.Abs(step.BodyTurn),1);
                    g.TranslateTransform(-center,-area.Bottom);
                }
                if(reverse&&!turning&&!(rig!=null&&key=="idle"&&(id==4||id==9))){g.TranslateTransform(area.Left*2+area.Width,0);g.ScaleTransform(-1,1);}
                if(rig!=null&&key=="idle")rig.Draw(g,image,new RectangleF(x,y,w,h),time,id,layers,rig.Motion==0||rig.Motion==9||rig.Motion==3?input:null,planted?((turning?0:peak*input.Steps.Weight)-lift)/h:0,planted?h:0);
                else g.DrawImage(image,new RectangleF(x,y,w,h),new RectangleF(0,0,image.Width,image.Height),GraphicsUnit.Pixel);
            }finally{g.Restore(state);}
            return new RectangleF(x,y,w,h*ground);
        }
        internal static void Paint(Graphics g,Brain b,float peak=12){
            string key=Select(b);
            var p=b.Skin;
            var image=p==null?b.Picture:p.Frame(key)??p.Preview;
            bool half=p!=null&&p.Half;
            float top=!b.ExternalSpeech&&b.ShowingWords?76:32;
            bool walk=(b.Stride!=0||b.Settling)&&b.State==Mood.Idle;
            float lift=0;
            if(walk&&b.Rest<.65&&b.Climb==0)lift=b.Steps.Elevation(peak);
            if(b.State==Mood.Happy||b.State==Mood.Wake||b.State==Mood.Poke||b.Party)
                lift=(float)(Math.Abs(Math.Sin((b.Party?b.PartyAge:b.Progress)*Math.PI*2))*10);
            if(b.State==Mood.Drag)lift=8;
            float w=b.ShowHat?294:390;
            Rig rig=p==null||half||b.Sleeping||b.SkinPose!="auto"?null:p.Skeleton;
            // A tap/type still in a hybrid pack must not replace the hand mid-reach.
            bool pointer=b.SkinUsesRig&&b.SeaUsingPointer&&!walk&&!b.Party&&b.State==Mood.Idle;
            if(rig!=null&&(rig.Motion!=0||pointer&&(key=="blink"||p.Layers!=null||Array.IndexOf(PosePack.FaceKeys,key)>=0))){
                key="idle";image=p.Preview;
            }
            int action=1;
            if(walk&&b.Rest<.65){
                action=3;
            }
            else if(b.Party)action=6;
            else if(b.PersonalPose==6||b.PersonalPose==2)action=8;
            else if(b.PersonalPose==3||b.PersonalPose==7)action=7;
            else if(b.State==Mood.Happy||b.State==Mood.Pet||b.State==Mood.Feed)action=5;
            else if(b.State==Mood.Five||b.State==Mood.Wake||b.State==Mood.Drag)action=2;
            else if(b.SkinUsesRig&&(b.SeaUsingPointer||b.SeaDeskRest&&p.Layers!=null&&!p.Layers.Board.IsEmpty))action=9;
            else if(b.Time-b.LastStrokeKey<1.2)action=4;
            b.SkinBounds=Draw(g,new RectangleF(220-w/2,top,w,345-top),image,key,half,lift,walk&&b.Steps.Heading<0,rig,b.Time,action,p==null?null:p.Layers,b,peak);
            b.SkinFrame=key;
        }
    }

    internal sealed partial class Brain {
        internal PosePack Skin {get;set;}
        internal string SkinPose="auto",SkinFrame="idle";
        internal string WorkPosture="auto";
        internal double SkinSince {get;set;}
        internal RectangleF SkinBounds;
        internal double LastStrokeKey {get{return Math.Max(Math.Max(leftHit,rightHit),mouseHit);}}
        internal bool DoubleTap {get{return Time-mouseHit>=0&&Time-mouseHit<.18&&mouseHit>=Math.Max(leftHit,rightHit);}}
        internal int HandSide {get{return leftHit>rightHit?-1:1;}}
        internal bool SkinUsesRig {get{return Skin!=null&&!Skin.Half&&Skin.Skeleton!=null&&(Skin.Skeleton.Motion==0||Skin.Skeleton.Motion==9)&&SkinPose=="auto";}}
        internal bool ImageBody {get{return Skin!=null||(Picture!=null&&!(Picture.Tag is IBobPortrait)&&!Object.Equals(Picture.Tag,"square"));}}
        internal bool TouchHead(float x,float y){
            var r=SkinBounds;
            bool wide=SkinFrame.StartsWith("lie",StringComparison.Ordinal)||SkinFrame.StartsWith("prone",StringComparison.Ordinal);
            float fx=(x-r.Left)/Math.Max(1,r.Width),fy=(y-r.Top)/Math.Max(1,r.Height);
            return wide?fx>.02&&fx<.44&&fy>.02&&fy<.88:fx>.21&&fx<.79&&fy>.02&&fy<(Skin!=null&&Skin.Half ? .67 : .47);
        }
    }
}
