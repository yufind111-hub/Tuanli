using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace Tuanli {
    internal partial class CatArt {
        internal void PictureHead(Bitmap image,float time){
            float scale=235f/Math.Max(image.Width,image.Height);
            float w=image.Width*scale,h=image.Height*scale;
            g.DrawImage(image,-w/2,86-h,w,h);
            if(festiveHat)HatAt(0,101-h,4,.8f,time);
            else if(theme!=0){
                var pin=At(w*.35f,102-h*.85f,14,.92f,.92f);
                Accessory(theme,4*Sin(time*4));End(pin);
            }
        }
        void Climate(Brain b,float time){
            if(b.Weather==0)return;
            for(int i=0;i<13;i++){
                float p=(i*.327f+time*(b.Weather==1?.84f:.23f))%1;
                float x=34+(i*143%359)+8*Sin(time+i+p*5),y=27+p*295;
                float k=Env(p);
                if(b.Weather==1)Line("AB73BDDF",2.9f*k+.1f,x,y,x-4,y+12*k);
                else{E(x,y,4*k,4*k,"F8FFFF","95BADA",1);E(x-1,y-1,k,k,White);}
            }
        }
        // Standalone renderers do not own a desktop speech window.
        void Bubble(Brain b){
            if(b.ExternalSpeech||!b.ShowingWords)return;
            using(var font=new Font("Microsoft YaHei UI",19,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var fmt=SpeechPages.Format()){
                var layout=new SpeechPages(g,font,b.Message,369,3);
                int page=Math.Min(layout.Pages.Count-1,(int)((b.Time-b.MessageStart)*layout.Pages.Count/
                    Math.Max(.1,b.MessageUntil-b.MessageStart)));
                var lines=layout.Pages[Math.Max(0,page)];
                float w=Math.Min(412,layout.Widest+34);
                float h=lines.Length*27+16;
                Box(220-w/2,6,w,h,18,"FFF8E7",Ink,3);
                for(int j=0;j<lines.Length;j++)g.DrawString(lines[j],font,B(Ink),220-w/2+17,14+j*27,fmt);
            }
        }
        // Body bob and roll belong to the pelvis, never to the planted shoe.
        // Invert just that moving frame to place contacts on the ground line.
        struct WalkingFrame {
            internal WalkCycle Steps;
            internal float Lean,Weight;
            readonly float originY,c,s;
            internal WalkingFrame(Brain b,WalkCycle steps,float y,float lean){
                Steps=steps;Weight=steps.Weight;
                Lean=lean;originY=y;
                double rad=lean*(Math.PI/180);
                c=(float)Math.Cos(rad);s=(float)Math.Sin(rad);
            }
            internal PointF Place(int side,float baseX,float sole,float clearance,float air){
                Footfall step=Steps.Side(side);
                float dx=side*baseX+step.X/.92f;
                float dy=(346-originY)/.92f-sole-clearance*step.Lift-air;
                return new PointF(c*dx+s*dy,c*dy-s*dx);
            }
        }
        void Travel(Brain b,float time,float gx,float gy,float peak){
            float rest=b.Rest,flip=b.Roll,land=b.ImpactSquash,air=b.Airborne;
            float climbing=Math.Abs(b.Climb);
            var steps=b.Steps;
            float step=steps.Twist;
            if(b.DoubaoDesk)peak*=.54f;
            float bob=steps.Elevation(peak);
            if(climbing>0){
                step=Sin(time*11)*(1-rest)*(1-.67f*air);
                bob=(friend==Companion.Cat?Math.Abs(step)*9:friend==Companion.Whale?6+6*Sin(time*4):Math.Abs(step)*4)*(1-rest);
            }
            // The whale already stands in its idle pose. Keep the same heel
            // line through entry and release instead of lifting the entire pet.
            float floor=b.Perched?346:friend==Companion.Whale&&SeaArt.Ready?344:344+17*b.WalkFade;
            if(climbing==0&&air<.95f)E(215,floor,((friend==Companion.Cat&&b.Picture==null?147:97)+land*21-bob)*(1-air),8*(1-air),"33502D2B");
            if(air>.22f&&flip==0){
                for(int i=-1;i<=1;i+=2){
                    float top=82+Sin(time*20+2*i)*17,x=215+145*i;
                    Line("CCFFFFFF",4,x,top,x,top+46*air);
                    Line("8AE2EEF8",3,x+12*i,top+26,x+12*i,top+55*air);
                }
            }
            if(land>.04f)for(int i=-1;i<=1;i+=2){
                E(215+i*(124-land*15),floor-10,land*11,land*7,"DCF4ECDA");
                E(215+i*(147-land*9),floor-19,land*5,land*4,"CDF8F0E6");
            }
            // Compress from the feet on contact. Tuck limbs around the centre during a roll.
            float tucked=(float)Math.Min(1,2.2*Math.Abs(Math.Sin(flip*Math.PI/360)));
            float sx=1+.071f*land-.24f*tucked,sy=1-.132f*land-.125f*rest-.24f*tucked;
            float middle=floor-155*sy-tucked*(38+20*land);
            var pose=At(215,middle,flip,sx,sy);
            g.TranslateTransform(-215,-191);
            WalkPose(b,time,gx,gy,step,bob,steps);
            End(pose);
            if(rest>.8f){
                float p=time*1.25f-(float)Math.Floor(time*1.25f);
                E(346+6*Sin(time*4),163-p*53,7*Sin(p*Math.PI),7*Sin(p*Math.PI),"A4E7F7FF","CCA9C5D6",2);
                Star(355,90+6*Sin(time*3),.48f+.1f*Sin(time*3),"FFDC88");
            }
        }
        void WalkPose(Brain b,float time,float gx,float gy,float step,float bob,WalkCycle steps){
            float lean=b.Climb*9+step*2.2f-b.Rest*gx*3;
            if(friend==Companion.Whale&&SeaArt.Ready){SeaWalk(b,time,lean,b.Climb==0?bob:0);return;}
            if((friend==Companion.Bee&&b.Picture==null)||(b.Climb==0&&b.Roll==0&&b.Airborne==0&&(square||bobPair!=null))){
                WalkUpright(b,time,bob,steps);return;
            }
            if(friend==Companion.Cat&&b.Picture==null){
                if(b.Climb==0)CatStride(b,time,gy,bob,steps);
                else{
                    // Rotate gravity into the wall plane. The same diagonal
                    // contacts now push against the wall, not the desktop.
                    var wall=At(215+77*b.Climb,179,0,b.Climb<0?-1:1,1);
                    g.RotateTransform(-90);g.ScaleTransform(.79f,.92f);g.TranslateTransform(-215,-222);
                    var climbCycle=new WalkCycle(time/.68,1,76,1);
                    CatStride(b,time,-.5f,climbCycle.Bob*7,climbCycle);
                    End(wall);
                }
                return;
            }
            if(b.Rest>0)gx*=1-b.Rest*.8f;
            if(b.Climb!=0)gy=-.85f;
            float offset=bobPair!=null?10:square?0:-6;
            bool ground=b.Climb==0;
            if(ground)lean=steps.ParamBodyAngleZ;
            var frame=new WalkingFrame(b,steps,244-bob-offset,lean);
            var walker=At(215,244-bob-offset,lean,.92f,.92f);
            if(bobPair!=null){BobWalk(b,step,gx,frame);End(walker);return;}
            if(square){PortraitWalk(b,step,gx,frame);End(walker);return;}
            float turn=ground?steps.BodyTurn:0,depth=Math.Abs(turn);
            float span=1-2*Math.Max(0,-turn);
            if((friend==Companion.Cat||friend==Companion.Whale)&&Math.Abs(span)>.035f){
                var back=At(0,0,0,span,1);
                var tail=At(friend==Companion.Whale?-182:-159,-233);
                if(friend==Companion.Cat)Tail(time,0,step*7);else Flukes(time,0,step*9);
                End(tail);End(back);
            }
            bool sea=friend==Companion.Whale;
            string color=sea?Sea:Orange;
            E(0,16,76-5*depth,69,color,Ink,5);E(turn*15,36,48-5*depth,42,sea?Foam:White);
            for(int side=-1;side<=1;side+=2){
                var limb=steps.Side(side);
                float foot=side*step;
                if(!sea){
                    float x=side*(40+b.Rest*14)+foot*15+b.Climb*24,y=80-Math.Max(0,foot)*23-14*b.Airborne;
                    if(ground){
                        PointF sole=frame.Place(side,52+6*steps.Weight,20.2f,23,14*b.Airborne);
                        x=sole.X;y=sole.Y;
                    }else if(b.Climb==side)y-=20+12*foot;
                    Arc(Ink,36,side*31,64,side*35,65,x,65,x,y);
                    Arc(color,29,side*31,64,side*35,65,x,65,x,y);
                    E(side*31,57,18,13,color);
                    var boot=At(x,y,ground?limb.Pitch-lean:foot*14);
                    E(0,0,26,18,White,Ink,4.5f);
                    for(int k=-1;k<=1;k+=2)Arc(Ink,2.6f,k*8,16,k*8,13,k*7,10,k*7,9);
                    End(boot);
                }
                bool grasp=b.Climb==side;
                float reach=grasp?side*101:side*(64+b.Airborne*23),tip=grasp?-3+foot*28:24+foot*21-39*b.Airborne;
                if(ground){
                    reach+=20*limb.ArmX-6*turn;
                    tip=38-17*limb.ArmUp-39*b.Airborne;
                }
                if(ground||grasp||b.Airborne>0){
                    Line(Ink,31,side*49,23,reach,tip);Line(color,23,side*49,23,reach,tip);
                }
                var hand=At(reach,tip,grasp?side*26:-side*22+(ground?-limb.Wrist*20:foot*28));
                E(0,0,21,ground?28:32,sea?Sea:White,Ink,4.7f);
                if(sea)Arc("99E3FF",4,-12,-10,-11,-22,-3,-25,2,-23);
                End(hand);
            }
            Box(-54,-12,108,24,12,Accent,Ink,4);
            var bell=At(4*step+16*turn,13,12*step,.59f,.59f);Accessory(0,0);End(bell);
            var face=At(ground?14*gx:5*gx,-81,ground?.55f*gx-.7f*step:step*3,1-.082f*depth,1);
            if(b.Picture!=null)PictureHead(b.Picture,time);
            else Face(b.State,ground?gx*1.45f:gx,gy,Math.Max((float)b.Blink,b.Rest),(float)b.Progress,Env(b.Progress),time,0,0);
            End(face);End(walker);
        }
        void Fur(float time){
            for(int i=-1;i<=1;i+=2){
                var side=At(0,0,0,i,1);
                for(int j=0;j<5;j++){
                    float x=63+j*5,y=-43+j*5;
                    Arc("82FFE7A1",2,x,y,x+4,y+2,x+6,y+6,x+7,y+8);
                }
                Arc("86FFD2AC",3,92,48,83,60,70,67,52,70);
                End(side);
            }
            Arc("7FFFF5CF",4,-59,-63,-53,-67,-43,-71,-34,-72);
        }
    }
}
