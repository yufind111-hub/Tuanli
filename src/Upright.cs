using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli {
    internal partial class CatArt {
        // The same support foot, lift arc, arm lead and head timing as Tide.
        // Screen-space coordinates keep the feet fixed while the trunk moves.
        struct Upright {
            internal Motion Clock;
            internal float Yaw,Look,Depth,DX,DY,Lean,Rest,Climb,Reach,Air;
            internal int Near;
            internal Upright(Brain b,float bob,WalkCycle cycle){
                Climb=b.Climb;Air=b.Airborne;Reach=Sin(b.Time*9);
                Clock=new Motion(b,1,bob,true,Climb==0?cycle.BodyTurn:Climb);
                Near=Clock.Sign;
                Depth=(float)Clock.Body;
                Yaw=-Near*Depth;Look=-Near*(float)Clock.Look;Rest=b.Rest;
                DX=-Near*2.6f*(float)Clock.Swing;
                if(b.DoubaoDesk)DX=Near*3.3f*(float)Clock.Swing;
                DY=-(float)Clock.Rise+Rest*6+2*Sin(Math.PI*Depth);
                Lean=-Near*(float)(1.45*Clock.Drive-1.15*Clock.Swing)+Climb*6;
            }
            internal PointF Ankle(int side,float stance,float rise,float track){
                int leg=side*Near;
                float lane=stance+(track-stance)*Depth;
                float height=rise*(float)Clock.Lift(leg);
                if(Clock.Turning)height+=6*Math.Abs(Sin(Math.PI*Depth))*(leg==1?1:0);
                return new PointF(side*lane+Near*(float)Clock.Ankle(leg),346-height-(leg<0?3*Depth:0));
            }
            internal float Pitch(int side){
                return -Near*(float)(Clock.Lift(side*Near)*(3.7-14*Math.Cos(Math.PI*Clock.U)));
            }
        }
        internal bool BaoMarch {get;set;}
        PosePack baoWalk;
        RigMotion baoStride;
        bool EnsureBaoRig(){
            if(baoStride==null){
                baoStride=new RigMotion();
                baoWalk=PosePack.BuiltInWalk();
            }
            return baoWalk!=null;
        }
        bool PaintedStride(Brain b,float time,float bob){
            if(!EnsureBaoRig())return false;
            var layers=baoWalk.Layers;
            float scale=318f/layers.GroundY,h=layers.Canvas.Height*scale,w=layers.Canvas.Width*scale;
            var area=new RectangleF(215-w/2,346-318,w,h);
            baoStride.Sample(baoWalk.Skeleton,layers.Canvas.Width,layers.Canvas.Height,b.Time,3,layers,b,-bob/h,h);
            layers.Paint(g,area,baoStride);
            if(festiveHat||theme!=0){
                var anchor=baoStride.Turn.Bones[1].At(new PointF(festiveHat?320:384,festiveHat?39:76));
                var pin=At(area.X+anchor.X*scale,area.Y+anchor.Y*scale);
                if(festiveHat)HatAt(0,0,6,.48f,time);
                else{
                    var node=At(0,0,12,.5f,.5f);
                    Accessory(theme,3*Sin(time*3));End(node);
                }
                End(pin);
            }
            return true;
        }
        void WalkUpright(Brain b,float time,float bob,WalkCycle cycle){
            if(b.DoubaoDesk&&!BaoMarch&&b.Climb==0&&b.Airborne==0&&b.Rest==0&&PaintedStride(b,time,bob))return;
            var p=new Upright(b,bobPair!=null?bob*.72f:bob,cycle);
            float lid=fx.Lid;
            if(cycle.Weight>.9f&&p.Depth<.25f)
                fx.Lid=Math.Max(lid,Math.Min(1,(.25f-p.Depth)*6));
            var stage=At(215,0);
            float top=(square?41:bobPair!=null?36:31)+p.DY;
            var root=new Pose{X=p.DX,Y=top,Angle=p.Lean,Width=1,Height=1};
            var pivot=At(root.X,root.Y,root.Angle);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            WalkingArm(b,p,-p.Near);
            if(!square&&bobPair==null)E(0,181,27-5*p.Depth,15,"343235");
            End(pivot);
            StandingLeg(b,p,root,-p.Near);
            StandingLeg(b,p,root,p.Near);
            pivot=At(root.X,root.Y,root.Angle);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            if(square)SpongeTurn(b,p);
            else if(bobPair!=null)BobTurn(b,p);
            else BaoCoat(p);
            WalkingArm(b,p,p.Near);
            bool bao=!square&&bobPair==null;
            if(bao)BaoWalkHead(b,p);
            if(festiveHat)HatAt(13*p.Look,19,6,bao?.48f:.79f,time);
            else if(theme!=0){
                var pin=At((bobPair!=null?66:square?70:27)-20*p.Look,23,12,bao?.5f:.80f,bao?.5f:.80f);
                Accessory(theme,3*Sin(time*3));End(pin);
            }
            End(pivot);End(stage);fx.Lid=lid;
        }
        void StandingLeg(Brain b,Upright p,Pose root,int side){
            bool denim=bobPair!=null;
            float stance=square?42:denim?25:16;
            var at=p.Ankle(side,stance,denim?12:square?18:17,square?35:denim?24:16);
            if(b.DoubaoDesk&&BaoMarch){
                float raise=(float)p.Clock.Lift(side*p.Near);
                at.X=side*16+p.Yaw*5*raise;
                at.Y=346-24*raise;
            }
            if(p.Climb!=0){at.X=side*(18+p.Reach*9);at.Y-=15*Math.Max(0,side*p.Reach);}
            at.Y-=15*p.Air;
            float x=at.X,y=at.Y,pitch=p.Pitch(side);
            var hip=root.AtPoint(side*stance*(1-(denim||square?.50f:.64f)*p.Depth),square?217:denim?231:228);
            float lift=(float)p.Clock.Lift(side*p.Near);
            if(square){
                float kx=hip.X*.58f+x*.42f+p.Yaw*(6+lift*15),ky=(hip.Y+y-10)*.5f;
                float ankleX=x-4*p.Yaw;
                Line(Rim,15,hip.X,hip.Y,kx,ky,ankleX,y-12);Line(Lemon,9,hip.X,hip.Y,kx,ky,ankleX,y-12);
                var calf=At(ankleX,y-12,(float)Math.Atan2(kx-ankleX,y-12-ky)*57.296f);
                Line("FFFCEF",10,0,-17,0,0);Line("DD523B",2.5f,-4,-14,4,-14);End(calf);
                float toe=side*(1-p.Depth)+p.Yaw;
                var shoe=At(x,y-12,pitch);
                E(toe*2,0,19,10,"302B36",Rim,3);
                E(toe*10,-5,11,8,"302B36");E(toe*12,-8,4,1.8f,"A8B2C0");
                End(shoe);
            }else if(denim)BobLeg(p,root,side,at,pitch);
            else BaoLeg(p,root,side,at,pitch);
        }
        void WalkingArm(Brain b,Upright p,int side){
            bool near=side==p.Near,soy=!square&&bobPair==null;
            float depth=p.Depth;
            if(bobPair!=null){BobRoamArm(p,near);return;}
            float width=soy?26:97;
            float shoulder=side*width*(1-(near?.41f:.09f)*depth);
            if(soy)shoulder=side*(width-(near?width-22:width-21)*depth);
            float high=soy?108:168;
            float length=soy?91:70;
            float lead=side*(float)p.Clock.Arm;
            if(soy){shoulder+=lead;high+=side*1.6f*(float)p.Clock.Swing;}
            float trail=side*(float)(p.Clock.Support*Math.Cos(Math.PI*p.Clock.U-.45)*p.Clock.Drive);
            float hx=shoulder+side*(soy?5-4*depth:8)+lead*(soy?(BaoMarch?12:17):27)+trail*(soy?2:6);
            if(!near)hx-=side*depth*(soy?2:14);
            float hy=high+length-10*lead*lead-(near?0:depth*4);
            if(p.Climb!=0){hx=45*p.Climb+side*7;hy=89+side*p.Reach*33;}
            hy-=37*p.Air;
            float ex=(shoulder+hx)*.5f-5*p.Yaw+side*(soy?2:6),ey=high+length*.53f-4*lead*lead;
            if(soy){
                if(p.Climb!=0){ex=hx-13*p.Climb;ey=high+11;}
                BaoArm(side,new PointF(shoulder,high),new PointF(ex,ey),new PointF(hx,hy),.36f,true,depth>.245f?p.Near:0);
            }else{
                Arc(Rim,15,shoulder,high,ex,ey-10,ex,ey+8,hx,hy);
                Arc(Lemon,9,shoulder,high,ex,ey-10,ex,ey+8,hx,hy);
                var sleeve=At(shoulder,high,lead*-15);
                Shape("M -15 7 C -17 -19 13 -23 16 6 L 13 10 C 6 6 -7 7 -15 12 Z",White,Rim,3);End(sleeve);
                SpongeHand(side,hx,hy,.72f,side*14-17*trail,false);
            }
        }
        void SpongeTurn(Brain b,Upright p){
            // A single box: shirt, face, tie and pants turn by the same yaw.
            float sn=Sin(p.Yaw*Math.PI/4),cs=(float)Math.Cos(p.Yaw*Math.PI/4);
            float panel=cs*.878f,depth=78*sn,center=depth*.5f;
            if(Math.Abs(depth)>1){
                float edge=-Math.Sign(sn)*101*panel;
                var flank=At(edge,114,0,depth/100,.875f);
                Box(-50,-130,102,258,10,"EFCA42",Rim,4);
                Box(-50,65,102,42,1,"E2DAC8",Rim,3);
                Box(-50,99,102,29,3,"905232",Rim,3);
                Box(-36,107,46,8,1,"38221B");
                E(-22,-85,12,10,"CF9C2D");E(13,-48,8,7,"D7A235");
                E(-28,16,7,10,"D7A235");E(16,35,11,9,"D7A235");
                End(flank);
            }
            var pose=new Pose{X=center,Y=114,Width=panel,Height=.875f};
            PortraitBody(b,pose,p.Look*1.2f,0,p.Rest,0,true);
        }
    }
}
