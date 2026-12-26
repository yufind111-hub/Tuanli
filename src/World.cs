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
        void Travel(Brain b,float time,float gx,float gy){
            float rest=b.Rest,flip=b.Roll,land=b.ImpactSquash,air=b.Airborne;
            float climbing=Math.Abs(b.Climb);
            float step=Sin(time*(climbing>0?11:friend==Companion.Bee?13:9))*(1-rest)*(1-.67f*air);
            float bob=(friend==Companion.Cat?Math.Abs(step)*9:friend==Companion.Bee||friend==Companion.Whale?6+6*Sin(time*4):Math.Abs(step)*4)*(1-rest);
            float floor=b.Perched?346:361;
            if(climbing==0&&air<.95f)E(215,floor,(97+land*21-bob)*(1-air),8*(1-air),"33502D2B");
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
            WalkPose(b,time,gx,gy,step,bob);
            End(pose);
            if(rest>.8f){
                float p=time*1.25f-(float)Math.Floor(time*1.25f);
                E(346+6*Sin(time*4),163-p*53,7*Sin(p*Math.PI),7*Sin(p*Math.PI),"A4E7F7FF","CCA9C5D6",2);
                Star(355,90+6*Sin(time*3),.48f+.1f*Sin(time*3),"FFDC88");
            }
        }
        void WalkPose(Brain b,float time,float gx,float gy,float step,float bob){
            float lean=b.Climb*9+step*2.2f-b.Rest*gx*3;
            if(friend==Companion.Whale&&SeaArt.Ready){SeaWalk(b,time,lean);return;}
            if(b.Rest>0)gx*=1-b.Rest*.8f;
            if(b.Climb!=0)gy=-.85f;
            float offset=bobPair!=null?10:square?0:-6;
            var walker=At(215,244-bob-offset,lean,.92f,.92f);
            if(bobPair!=null){BobWalk(b,step,gx);End(walker);return;}
            if(square){PortraitWalk(b,step,gx);End(walker);return;}
            if(friend==Companion.Cat||friend==Companion.Whale){
                var tail=At(friend==Companion.Whale?-182:-159,-233);
                if(friend==Companion.Cat)Tail(time,0,step*7);else Flukes(time,0,step*9);
                End(tail);
            }
            if(friend==Companion.Bee){var wings=At(-210,-235);Wings(time,0,step*9,.7f,0);End(wings);}
            bool bee=friend==Companion.Bee,sea=friend==Companion.Whale;
            string color=bee?Gold:sea?Sea:Orange;
            E(0,16,76,69,color,Ink,5);E(0,36,48,42,sea?Foam:White);
            for(int side=-1;side<=1;side+=2){
                float foot=side*step;
                if(!sea){
                    float x=side*(40+b.Rest*14)+foot*15+b.Climb*24,y=80-Math.Max(0,foot)*23-14*b.Airborne;
                    if(b.Climb==side)y-=20+12*foot;
                    Arc(Ink,36,side*31,64,side*35,65,x,65,x,y);
                    Arc(color,29,side*31,64,side*35,65,x,65,x,y);
                    E(side*31,57,18,13,color);
                    var boot=At(x,y,foot*14);
                    E(0,0,26,18,bee?Cocoa:White,Ink,4.5f);
                    if(!bee)for(int k=-1;k<=1;k+=2)Arc(Ink,2.6f,k*8,16,k*8,13,k*7,10,k*7,9);
                    else Arc("B77845",3,-14,-6,-9,-11,2,-12,5,-11);
                    End(boot);
                }
                bool grasp=b.Climb==side;
                float reach=grasp?side*101:side*(64+b.Airborne*23),tip=grasp?-3+foot*28:24+foot*21-39*b.Airborne;
                if(grasp||b.Airborne>0){
                    Line(Ink,31,side*49,23,reach,tip);Line(color,23,side*49,23,reach,tip);
                }
                var hand=At(reach,tip,grasp?side*26:-side*22+foot*28);
                E(0,0,21,32,bee?Cocoa:sea?Sea:White,Ink,4.7f);
                if(sea)Arc("99E3FF",4,-12,-10,-11,-22,-3,-25,2,-23);
                End(hand);
            }
            Box(-54,-12,108,24,12,Accent,Ink,4);
            var bell=At(4*step,13,12*step,.59f,.59f);Accessory(0,0);End(bell);
            var face=At(5*gx,-81,step*3);
            if(b.Picture!=null)PictureHead(b.Picture,time);
            else Face(b.State,gx,gy,Math.Max((float)b.Blink,b.Rest),(float)b.Progress,Env(b.Progress),time,0,0);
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
