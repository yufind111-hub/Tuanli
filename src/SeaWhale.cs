using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Tuanli {
    internal sealed partial class Brain {
        internal bool SeaDeskRest { get; set; }
        internal bool SeaDeskBusy {get{return Time-Math.Max(leftHit,rightHit)<2.3 || SeaUsingPointer;}}
        internal bool WhaleTyping {
            get {
                if(Friend!=Companion.Whale || ImageBody || Party || Stride!=0 || Sleeping ||
                   (State!=Mood.Idle && (State!=Mood.Look||PersonalPose!=0)))return false;
                return SeaDeskBusy || (SeaDeskRest&&!Playing);
            }
        }
        internal bool SeaSide {
            get{return Friend==Companion.Whale&&State==Mood.Idle&&!WhaleTyping&&!Party&&!Talking&&
                CurrentFace==Affect.Neutral&&Drowsiness<.03&&Tide.Available;}
        }
        internal bool WhaleHeadHit(float x,float y){
            if(SeaSide){
                float horizontal=(x-(215-SeaHeading*10))/79f, vertical=(y-98)/80f;
                return horizontal*horizontal+vertical*vertical<1;
            }
            float dx=(x-(WhaleTyping?201:192))/(WhaleTyping?95f:76f),dy=(y-112)/(WhaleTyping?85f:77f);
            return dx*dx+dy*dy<1;
        }
        internal void WhaleTouch(int x,int y){
            bool typing=WhaleTyping;
            if(!typing && (SeaSide?(x-215)*SeaHeading<=-56:x>=263) && y>=207 && y<330)TugTail();
            else if(y>=103 && y<=169 && (x<142 || x>248))HighFive(x<190?-1:1);
            else if(typing && y>=246 && y<=292 && x>108 && x<335)HighFive(x<186?-1:1);
            else if(!typing && y>=187 && y<=240 && x>129 && x<245 && Math.Abs(x-182)>15)HighFive(x<182?-1:1);
            else Poke();
        }
    }

    internal partial class CatArt {
        // Both poses are shared on the UI thread. Decode once, never during
        // individual animation frames, and detach the images from their streams.
        static class SeaArt {
            static Bitmap Load(string file){
                using(var input=typeof(CatArt).Assembly.GetManifestResourceStream(file)){
                    if(input==null)return null;
                    using(var source=new Bitmap(input))
                        return source.Clone(new Rectangle(Point.Empty,source.Size),PixelFormat.Format32bppPArgb);
                }
            }
            internal static readonly Bitmap Standing=Load("whale.png"),Desk=Load("plate.png"),Atlas=Load("desk-atlas.png");
            internal static bool Ready {get{return Standing!=null&&Desk!=null&&Atlas!=null;}}
        }
        void SeaPin(float x,float y,float size,float time){
            if(theme==0)return;
            var pin=At(x,y,-12,size,size);
            Accessory(theme,3*Sin(time*3));
            End(pin);
        }
        void SeaProfile(float x,float y,float size){
            var p=At(x,y,0,size/818,size/818);
            using(var circle=new GraphicsPath()){
                circle.AddEllipse(-404,-404,808,808);
                g.SetClip(circle,CombineMode.Intersect);
            }
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(SeaArt.Standing,-795,-470,1536,1536);
            SeaPin(-205,-171,2.95f,0);
            End(p);
        }
        const float SeaStandingScale=.225f;
        Tide tide;
        void SidePose(Brain b,float time,float floor,float elevation,bool moving){
            if(tide==null)tide=new Tide();
            // Reserve the full 20-unit rise, including the hair curl at
            // small desktop scales. Step length stays in screen coordinates.
            const float z=.298f;
            var motion=new Motion(b,z,elevation,moving);
            tide.Draw(g,motion,z,215-512*z,floor-1108*z);
            float pin=215+motion.Sign*64*(float)motion.Look;
            if(festiveHat)HatAt(215,52-elevation,0,.67f,time);
            else SeaPin(pin,92-elevation,.84f,time);
        }
        void SeaWalk(Brain b,float time,float lean,float lift){
            if(Tide.Available&&b.Climb==0&&b.Roll==0&&b.Airborne==0){
                SidePose(b,time,346,lift,true);return;
            }
            float z=b.Climb!=0||b.Roll!=0?.214f:SeaStandingScale-.011f*b.Airborne;
            var pose=At(215,345,0,z,z);
            g.TranslateTransform(-883,-1485);
            float turn=b.Climb==0?b.Steps.HeadTurn:b.Stride*.55f;
            lookX=turn*1.35f;lookY=b.Climb==0?0:-.72f;
            SeaPuppet(b,time,0,0,turn,lean,-lift/(2*z),true);
            End(pose);
        }
        void SeaFrame(Brain b,float time,float t,float v,float gx,float gy,
                      float dx,float dy,float angle,float scale,float squash){
            Mood m=b.State;
            if(b.WhaleTyping)LayeredDesk(b,time);
            else if(b.SeaSide)SidePose(b,time,344,0,false);
            else{
                float tired=(float)b.Drowsiness;
                float size=SeaStandingScale*scale*(1-.085f*tired);
                float jump=SeaJump(m,t);
                float air=jump*17+(float)b.Lift*.4f;
                float x=215+dx*.38f;
                float y=342-air;
                E(209,343,90-jump*17,8-jump*2,"30314276");
                var pose=At(x,y,0,size,size);
                g.TranslateTransform(-883,-1485);
                float offset=Math.Max(-14,Math.Min(13,dy*.64f))+squash*100;
                SeaPuppet(b,time,t,v,gx,angle*.53f,offset,false);
                if(m==Mood.Feed){
                    float p=Curve(t/.35);
                    float f=Curve(t/.12)*(1-.29f*Curve((t-.36)/.06)-.31f*Curve((t-.54)/.06)-.4f*Curve((t-.71)/.08));
                    Fish(1450-726*p,1015-374*p-102*Sin(Math.PI*p),24-28*p,3*f);
                    for(int j=0;j<3;j++){
                        float q=(t-.38f-.18f*j)*6;
                        if(q>0&&q<1)Star(802+q*87,660-80*q,2.9f*Sin(Math.PI*q),"FFE270");
                    }
                }
                End(pose);
                if(m==Mood.Tail&&v>.04f){
                    for(int j=0;j<3;j++){
                        float q=(t*1.9f+j/3f)%1;
                        float r=(5+2*j)*v;
                        E(338+j*8+6*Sin(q*8),225-q*81,r,r,"B4BDEBFF","6293C4",1.5f);
                    }
                }
            }
            if(b.Playing){SparkRing((float)b.ContactX,222,(float)b.Contact,40);Yarn(b);}
            SparkRing(149,71,(float)b.DressAge,40);
            SparkRing(177,323,(float)b.Landing-.07f,30);
            Floating(m,t,v,time);Flair(b);
        }
    }
}
