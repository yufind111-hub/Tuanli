using System;
using System.Drawing;

namespace Tuanli {
    // A forward, rigid transform in unscaled, y-down illustration space.
    // The same matrices feed the cutout player and the inverse single-image mesh.
    internal struct BoneTransform {
        internal float C,S,X,Y,Angle;
        internal static BoneTransform Rotate(PointF p,float radians){
            float c=(float)Math.Cos(radians),s=(float)Math.Sin(radians);
            return new BoneTransform{C=c,S=s,X=p.X*(1-c)+p.Y*s,Y=p.Y*(1-c)-p.X*s,Angle=radians};
        }
        internal PointF Apply(PointF p){return new PointF(C*p.X-S*p.Y+X,S*p.X+C*p.Y+Y);}
        internal PointF Unapply(PointF p){
            float x=p.X-X,y=p.Y-Y;
            return new PointF(x*C+y*S,y*C-x*S);
        }
        internal BoneTransform Child(PointF pivot,float a){
            var local=Rotate(pivot,a);
            return new BoneTransform{C=C*local.C-S*local.S,S=C*local.S+S*local.C,
                X=C*local.X-S*local.Y+X,Y=S*local.X+C*local.Y+Y,Angle=Angle+a};
        }
    }

    internal sealed class RigMotion {
        internal readonly BoneTransform[] Bone=new BoneTransform[16];
        readonly PointF[] p=new PointF[13];
        readonly float[] angles=new float[14],last=new float[14],start=new float[14];
        WhaleWalk walker;
        internal WhaleWalk Turn {get;private set;}
        internal bool Desk {get;private set;}
        internal bool UseHandBacks {get;private set;}
        internal readonly DeskHandPose[] HandBacks=new DeskHandPose[2];
        readonly float[] fingerPress=new float[2];
        // Optional projected lengths for layered desk poses. Keep the bind rig untouched.
        internal Registration[] DeskBones {get;private set;}
        Registration[] projected;
        readonly float[] shorten=new float[2],lastShorten=new float[2],fromShorten=new float[2];
        float palm,lastPalm,fromPalm;
        static PointF Along(PointF a,PointF b,float t){
            return new PointF(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);
        }
        readonly Registration[] sleeves=new Registration[2];
        // Stretch only the fabric over the wrist. Joint locations still
        // describe the actual wrist for tap tracking and the editor overlay.
        internal Registration DeskTexture(int bone){
            return UseHandBacks&&(bone==3||bone==5)?sleeves[(bone-3)/2]:DeskBones[bone];
        }
        void ProjectArms(float reach,float deskWeight){
            if(projected==null)projected=new Registration[Bone.Length];
            for(int i=0;i<Bone.Length;i++){
                var m=Bone[i];
                projected[i]=new Registration{A=m.C,B=m.S,C=-m.S,D=m.C,X=m.X,Y=m.Y};
            }
            for(int j=0;j<2;j++){
                int i=1+3*j,n=2+2*j;
                var shoulder=Bone[n].Apply(p[i]);
                var elbow=Along(shoulder,Bone[n].Apply(p[i+1]),1-shorten[j]);
                var wrist=Along(shoulder,Bone[n+1].Apply(p[i+2]),1-shorten[j]);
                // Keep the elbow near the ribs as the forearm points toward the
                // camera. The solved wrist remains fixed to the key or mouse.
                if(deskWeight>0){
                    float side=j==0?-1:1,arm=Len(p[i],p[i+1]);
                    float r=j==0?0:reach;
                    var relaxed=new PointF(shoulder.X+side*arm*.32f,shoulder.Y+arm*.76f);
                    elbow=Along(elbow,relaxed,deskWeight*(1-Smooth(r)));
                }
                projected[n]=Registration.Segment(p[i],p[i+1],shoulder,elbow);
                projected[n+1]=Registration.Segment(p[i+1],p[i+2],elbow,wrist);
                if(UseHandBacks){
                    var cuff=Along(elbow,wrist,1+Math.Min(.1f,Len(p[i+1],p[i+2])*.028f/Math.Max(1,Len(elbow,wrist))));
                    sleeves[j]=Registration.Segment(p[i+1],p[i+2],elbow,cuff);
                }
                var hand=projected[10+j];
                hand.C*=1-palm;hand.D*=1-palm;
                var anchor=hand.At(p[i+2]);
                hand.X+=wrist.X-anchor.X;hand.Y+=wrist.Y-anchor.Y;
                projected[10+j]=hand;
            }
            DeskBones=projected;
        }
        int before=-1;
        double changed,previousTime;
        float oldX,oldY,fromX,fromY;
        static float Wave(double t){return (float)Math.Sin(t);}
        static float Unit(double v){return (float)Math.Max(0,Math.Min(1,v));}
        static float Smooth(double v){float x=Unit(v);return x*x*(3-2*x);}
        static float WrapAngle(double a){return (float)Math.Atan2(Math.Sin(a),Math.Cos(a));}
        static float Len(PointF a,PointF b){float x=a.X-b.X,y=a.Y-b.Y;return (float)Math.Sqrt(x*x+y*y);}
        // The elbow opens away from the torso. Project unreachable wrist goals
        // onto the reachable arc, never scale a bone or flip across the shoulder.
        internal static void Reach(PointF shoulder,PointF elbow,PointF hand,PointF target,int side,out float upper,out float fore){
            double a=Len(shoulder,elbow),b=Len(elbow,hand);
            upper=fore=0;
            if(a<.01||b<.01)return;
            double d=Math.Max(Math.Max(Math.Abs(a-b)+.001,(a+b)*.43),Math.Min(a+b-.001,Len(shoulder,target)));
            double startUpper=Math.Atan2(elbow.Y-shoulder.Y,elbow.X-shoulder.X);
            double startLower=Math.Atan2(hand.Y-elbow.Y,hand.X-elbow.X);
            double aim=Math.Atan2(target.Y-shoulder.Y,target.X-shoulder.X);
            double bend=Math.Acos(Math.Max(-1,Math.Min(1,(d*d+a*a-b*b)/(2*d*a))));
            double absUpper=aim-side*bend;
            double absLower=aim+side*Math.Acos(Math.Max(-1,Math.Min(1,(d*d+b*b-a*a)/(2*d*b))));
            upper=WrapAngle(absUpper-startUpper);
            fore=WrapAngle(absLower-startLower-upper);
        }
        static float DemoTap(double t,int side){
            double u=(t+(side<0?0:.19))%.38;
            return Smooth(u/.06)*Smooth((.19-u)/.11);
        }
        void DeskArm(int j,float w,float h,float k,double t,RigLayers layers,Brain input,float reach,float push){
            int side=j==0?-1:1,i=1+j*3;
            float r=j==0?0:reach;
            float tap=input==null?DemoTap(t,side):(float)(j==0?input.LeftTap:input.RightTap);
            tap*=1-r;
            if(UseHandBacks){
                int key=input==null?(int)((t+(j==0?0:.19))/.38):(j==0?input.LeftKey:input.RightKey);
                float click=input==null?push:input.SeaPress(false)-input.SeaPress(true);
                fingerPress[j]=((key&1)==0?tap:-tap)+r*click;
            }
            var wrist=p[i+2];
            float a,b;
            if(layers!=null){
                var keys=layers.Board;
                var device=layers.Mouse;
                float x=keys.IsEmpty?w*(.5f+.136f*side):keys.Left+keys.Width*(j==0?.30f:.75f);
                if(UseHandBacks&&!keys.IsEmpty){
                    // Pair the resting keys around the shoulder line, leaving
                    // fingertip clearance on the two outside columns.
                    float center=(p[1].X+p[4].X)*.5f;
                    float margin=keys.Width*.115f;
                    x=Math.Max(keys.Left+margin,Math.Min(keys.Right-margin,
                        center+side*Math.Min(keys.Width*.236f,Math.Abs(p[4].X-p[1].X)*.56f)));
                }
                float y=keys.IsEmpty?wrist.Y-h*.052f:keys.Top+keys.Height*.19f;
                float mx=device.IsEmpty?w*.86f:device.Left+device.Width*.5f;
                float my=device.IsEmpty?y:device.Top+device.Height*.23f;
                x+=(mx+Bone[15].X-x)*r;
                float lift=.061f-.001f*layers.DeskForeshortening;
                if(UseHandBacks)lift*=.72f;
                float tapTravel=UseHandBacks?.0055f:.014f;
                y+=(my+Bone[15].Y-y)*r+h*(tapTravel*tap+.005f*r*push-lift*Wave(Math.PI*r));
                var target=Bone[0].Unapply(new PointF(x,y));
                // Solve in the unprojected plane, then map both sleeves onto
                // their projected endpoints. Ease out the shortening at full reach.
                if(layers.DeskForeshortening>0&&!keys.IsEmpty){
                    float span=Len(p[i],p[i+1])+Len(p[i+1],wrist);
                    float amount=layers.DeskForeshortening*.01f;
                    float limit=span>.01f?Unit(1-Len(p[i],target)/span):0;
                    shorten[j]=Math.Min(amount,limit*.96f);
                    palm=amount*1.35f;
                    target=Along(p[i],target,1/(1-shorten[j]));
                }
                Reach(p[i],p[i+1],wrist,target,side,out a,out b);
                // Registration defines the contacts. Strength controls secondary
                // movement without shortening the reach on a rig with props.
                if(keys.IsEmpty){a*=k;b*=k;}
            }else{
                // A single bitmap cannot reveal hidden clothing or hands.
                // Keep its excursion small and transfer the timing of each hit.
                a=side*k*(.048f+.032f*tap-.12f*r);
                b=side*k*(.185f-.105f*tap-.19f*r-.12f*Wave(Math.PI*r));
            }
            angles[2+2*j]=a;angles[3+2*j]=b;
            angles[10+j]=-.68f*(a+b)+.12f*tap;
        }
        internal void Sample(Rig rig,float w,float h,double time,int action,RigLayers layers,Brain input,float crouch=0,float stageHeight=0){
            for(int i=0;i<p.Length;i++)p[i]=rig.At(i,w,h);
            UseHandBacks=false;Turn=null;DeskBones=null;palm=0;shorten[0]=shorten[1]=0;
            if(action==3&&layers!=null&&layers.Turnable&&rig.Structure!=2&&(input==null||input.Climb==0)){
                bool traveling=stageHeight>0&&input!=null;
                var gait=Gait.For(traveling?input.Nature:Temper.Guest);
                double turns=traveling?input.WalkPhase:time/gait.Seconds;
                var steps=traveling?input.Steps:new WalkCycle(turns,-1,gait.Distance,1);
                double scale=h/(traveling?stageHeight:300);
                double rise=traveling?-h*crouch:steps.Elevation(12)*scale;
                var clock=new Motion(turns,steps.BodyTurn,steps.Weight,gait.Distance*scale,rise);
                if(walker==null)walker=new WhaleWalk();
                walker.Sample(p,h,rig.Strength*.01f,rig.Structure==1,clock,layers.Directional?w:0);
                Turn=walker;Desk=false;before=-1;return;
            }
            Array.Clear(angles,0,angles.Length);
            var hip=new PointF((p[7].X+p[10].X)*.5f,(p[7].Y+p[10].Y)*.5f);
            bool split=layers!=null;
            float k=rig.Strength*.01f;
            float breath=Wave(time*2.65),beat=Wave(time*Math.PI*2);
            // The compositor mirrors the whole rig for leftward travel.
            bool liveWalk=input!=null&&(input.Stride!=0||input.Settling);
            var cycle=action==3?new WalkCycle(liveWalk?input.WalkPhase:time/Gait.For(Temper.Guest).Seconds,1,1,
                liveWalk?input.Steps.Weight:1):new WalkCycle();
            float dx=0,dy=0;
            float bow=action==8?Smooth((.5-.5*Math.Cos(3.14*time))/.84):0;
            double phase=time%3;
            float reach=action!=9?0:input==null?Smooth((phase-.52)/.45)*Smooth((2.68-phase)/.46):input.SeaReach;
            float press=input==null?Smooth((phase-1.34)/.07)*Smooth((1.69-phase)/.10):
                        Math.Max(input.SeaPress(false),input.SeaPress(true));
            Desk=action==4||action==9;
            const int armSlots=(1<<3)|(1<<5)|(1<<10)|(1<<11);
            UseHandBacks=Desk&&layers!=null&&layers.DeskHandBacks&&(layers.Masks[0]&armSlots)==armSlots;
            Bone[14]=Bone[15]=BoneTransform.Rotate(PointF.Empty,0);
            if(action==9){
                Bone[15].X=w*.014f*(input==null?reach*Wave(phase*4):input.DeskMouseX);
                Bone[15].Y=h*.006f*(input==null?reach*Wave(phase*6):input.DeskMouseY)+h*.004f*press;
            }
            angles[0]=k*(action==6?beat*.105f:action==3?cycle.Sway*.019f-cycle.Twist*.009f:action==8?.052f*bow:
                          action==7?.034f:Desk?.025f*reach:breath*.008f);
            angles[1]=k*(action==6?-.145f*Wave(time*6.28-.48):action==8?bow*.075f:
                         action==7?.075f:action==2?-.065f:breath*.025f);
            if(action==6)dx=w*.041f*beat*k;
            if(action==5)dy=-h*k*.046f*Math.Max(0,beat);
            if(action==8)dy=h*.009f*k*bow;
            if(action==3){
                dx=h*.006f*k*cycle.Sway;
                dy=h*k*(split?.007f-.005f*cycle.Bob:.003f-.003f*cycle.Bob);
                if(stageHeight>0){
                    // Whole-body mirror is applied later. Undo that mirror for
                    // the lean, then solve ankles in the unrotated stage.
                    angles[0]=input.Steps.ParamBodyAngleZ*input.Steps.Heading*.017453293f;
                    dy=h*Math.Min(.052f,crouch+.007f*cycle.Weight);
                }
                angles[1]+=.026f*cycle.HeadTurn-angles[0]*.64f;
            }
            Bone[0]=BoneTransform.Rotate(hip,angles[0]);Bone[0].X+=dx;Bone[0].Y+=dy;
            for(int j=0;j<2;j++){
                int side=j==0?-1:1;
                var foot=cycle.Side(side);
                float arm=-side*.024f*breath,fore=side*.017f*breath;
                if(action==2&&j==1){
                    arm=split?-1.13f+.10f*beat:-.145f;
                    fore=split?-1.34f+Wave(time*9)*.39f:-.19f+.145f*beat;
                    angles[11]=k*Wave(time*9-.6)*.28f;
                }else if(action==7&&j==1){
                    arm=split?-1.04f:-.20f;fore=split?-.56f-.045f*breath:-.15f;
                }else if(action==3){
                    arm=-foot.ArmX*(split?.25f:.083f);
                    fore=side*(split?.32f:.055f)*foot.ArmUp-foot.Wrist*(split?.10f:.025f);
                    angles[10+j]=k*(-fore*.4f+foot.Wrist*.08f);
                }else if(action==5||action==6){
                    arm=-side*(split?.69f+.37f*beat:.135f+.065f*beat);
                    fore=-side*(split?.63f+.30f*Wave(time*6.28-.5):.17f+.09f*breath);
                }else if(action==8){arm=-side*bow*.13f;fore=side*bow*.21f;}
                if(Desk)DeskArm(j,w,h,k,time,layers,input,reach,press);
                else{angles[2+2*j]=k*arm;angles[3+2*j]=k*fore;}
                float leg=0,knee=0;
                if(action==3){
                    int i=7+j*3;
                    if(split){
                        // Keep the planted ankle still as the hip rises. Clamp
                        // stride to the actual separation of this artist's feet.
                        var ankle=p[i+2];
                        float gap=Math.Abs(p[12].X-p[9].X);
                        float length=Math.Min(.11f*h,gap*.43f);
                        float spread=Math.Min(.032f*h,gap*.22f);
                        if(stageHeight>0){
                            float sole=layers.BootBottom(side>0);
                            if(sole>ankle.Y)ankle.Y+=(sole-ankle.Y)*.91f;
                            spread=Math.Min(.033f*h,gap*.22f);
                            length=Math.Min(gap*(sole>0?.84f:1.13f),Gait.For(input.Nature).Distance*h/stageHeight);
                        }
                        var goal=new PointF(ankle.X+length*foot.X+side*spread*cycle.Weight*k,ankle.Y-.044f*h*foot.Lift*k);
                        Reach(p[i],p[i+1],ankle,Bone[0].Unapply(goal),side,out leg,out knee);
                    }else{
                        leg=-foot.X*.34f-side*.095f*foot.Lift;
                        knee=side*.152f*foot.Lift;
                    }
                }
                if(action==6)leg=side*.11f*beat;
                if(action==5)knee=side*.18f*Math.Max(0,beat);
                angles[6+2*j]=leg*k-angles[0];angles[7+2*j]=knee*k;
                angles[12+j]=-k*(leg+knee);
                if(action==3&&split){
                    angles[6+2*j]=leg;
                    angles[7+2*j]=knee;
                    angles[12+j]=-(angles[0]+leg+knee)+foot.Pitch*.011f*k;
                }
            }
            if(rig.Structure==2&&action==3){
                // The four targets live in stage space. Forelegs flex back, hocks forward.
                float stride=stageHeight>0?Gait.For(input.Nature).Distance*h/stageHeight:h*.22f;
                if(stageHeight>0)stride/=1-.055f*Math.Abs(input.Steps.BodyTurn);
                else stride*=k;
                if(!split)stride*=.63f;
                for(int j=0;j<4;j++){
                    int i=1+j*3,n=2+j*2;
                    var step=cycle.Paw(j);
                    var target=new PointF(p[i+2].X+stride*step.X,p[i+2].Y-h*(split?.055f:.031f)*k*step.Lift);
                    Reach(p[i],p[i+1],p[i+2],Bone[0].Unapply(target),j<2?-1:1,out angles[n],out angles[n+1]);
                    angles[10+j]=-(angles[0]+angles[n]+angles[n+1])+step.Pitch*.008f*k;
                }
            }
            // Blend local angles on real event changes. Interpolating final
            // points would shorten bones; scrubbing the editor stays deterministic.
            if(input!=null&&before>=0&&time>=previousTime&&time-previousTime<.34){
                if(action!=before){fromPalm=lastPalm;Array.Copy(lastShorten,fromShorten,2);Array.Copy(last,start,last.Length);fromX=oldX;fromY=oldY;changed=time;}
                float f=Smooth((time-changed)/.17);
                if(f<1){
                    for(int i=0;i<angles.Length;i++)angles[i]=start[i]+WrapAngle(angles[i]-start[i])*f;
                    palm=fromPalm+(palm-fromPalm)*f;
                    for(int j=0;j<2;j++)shorten[j]=fromShorten[j]+(shorten[j]-fromShorten[j])*f;
                    dx=fromX+(dx-fromX)*f;dy=fromY+(dy-fromY)*f;
                }
            }else changed=time-1;
            lastPalm=palm;Array.Copy(shorten,lastShorten,2);
            previousTime=time;before=input==null?-1:action;oldX=dx;oldY=dy;Array.Copy(angles,last,last.Length);
            Bone[0]=BoneTransform.Rotate(hip,angles[0]);Bone[0].X+=dx;Bone[0].Y+=dy;
            Bone[1]=Bone[0].Child(p[0],angles[1]);
            if(stageHeight>0)Bone[1].X+=.035f*w*input.Steps.HeadTurn*input.Steps.Heading;
            if(action==8)Bone[1].Y+=h*k*bow*(split?.047f:.016f);
            if(rig.Structure==1)Bone[1]=Bone[0];
            for(int j=0;j<4;j++){
                int i=1+j*3,n=2+j*2;
                Bone[n]=Bone[0].Child(p[i],angles[n]);
                Bone[n+1]=Bone[n].Child(p[i+1],angles[n+1]);
                Bone[10+j]=Bone[n+1].Child(p[i+2],angles[10+j]);
            }
            if(palm>0&&layers!=null&&layers.DeskForeshortening>0)ProjectArms(reach,
                layers.DeskHandBacks?Unit(palm/(layers.DeskForeshortening*.0135f)):0);
            if(UseHandBacks)for(int j=0;j<2;j++){
                int i=3+3*j,fore=3+2*j,side=2*j-1;
                var wrist=DeskBones==null?Bone[fore].Apply(p[i]):DeskBones[fore].At(p[i]);
                var elbow=DeskBones==null?Bone[fore].Apply(p[i-1]):DeskBones[fore].At(p[i-1]);
                float r=j==0?0:reach;
                float yaw=(float)Math.Atan2(elbow.X-wrist.X,wrist.Y-elbow.Y);
                float angle=(.19f*yaw+side*.07f)*(1-r)+.06f*r;
                HandBacks[j]=DeskHandPose.Make(wrist,angle,h,side,r,fingerPress[j]);
            }
        }
    }
}
