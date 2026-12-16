using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace Tuanli {
    internal partial class CatArt {
        internal void PictureHead(Bitmap image,float time){
            float scale=235f/Math.Max(image.Width,image.Height);
            float w=image.Width*scale,h=image.Height*scale;
            g.DrawImage(image,-w/2,86-h,w,h);
            if(theme!=0){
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
        void Bubble(Brain b){
            if(b.Message==null||b.Time>=b.MessageUntil)return;
            float z=Curve((b.MessageUntil-b.Time)/.25)*Curve((4.5-b.MessageUntil+b.Time)/.16);
            if(z<.04f)return;
            var a=At(220,33,0,z,z);
            using(var font=new Font("Microsoft YaHei UI",21,FontStyle.Bold,GraphicsUnit.Pixel)){
                float w=Math.Min(406,g.MeasureString(b.Message,font).Width+30);
                Box(-w/2,-24,w,47,21,"FFF8E7",Ink,3.6f);
                Shape("M -11 21 L -4 33 L 9 21","FFF8E7",Ink,3);
                using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                    g.DrawString(b.Message,font,B(Ink),new RectangleF(-w/2,-22,w,44),fmt);
            }
            End(a);
        }
        void Travel(Brain b,float time,float gx,float gy){
            float step=Sin(time*(friend==Companion.Bee?13:9));
            float bob=friend==Companion.Cat?Math.Abs(step)*10:6+6*Sin(time*4);
            E(218,346,96-bob,10,"30502D2B");
            var walker=At(215,244-bob,(float)(b.Climb*10+step*3),.92f,.92f);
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
                    float x=side*40+foot*15,y=80-Math.Max(0,foot)*23;
                    Arc(Ink,36,side*31,64,side*35,65,x,65,x,y);
                    Arc(color,29,side*31,64,side*35,65,x,65,x,y);
                    E(side*31,57,18,13,color);
                    var boot=At(x,y,foot*14);
                    E(0,0,26,18,bee?Cocoa:White,Ink,4.5f);
                    if(!bee)for(int k=-1;k<=1;k+=2)Arc(Ink,2.6f,k*8,16,k*8,13,k*7,10,k*7,9);
                    else Arc("B77845",3,-14,-6,-9,-11,2,-12,5,-11);
                    End(boot);
                }
                var hand=At(side*64,24+foot*21,-side*22+foot*28);
                E(0,0,21,32,bee?Cocoa:sea?Sea:White,Ink,4.7f);
                if(sea)Arc("99E3FF",4,-12,-10,-11,-22,-3,-25,2,-23);
                End(hand);
            }
            Box(-54,-12,108,24,12,Accent,Ink,4);
            var bell=At(4*step,13,12*step,.59f,.59f);Accessory(0,0);End(bell);
            var face=At(5*gx,-81,step*3);
            if(b.Picture!=null)PictureHead(b.Picture,time);
            else Face(b.State,gx,gy,(float)b.Blink,(float)b.Progress,Env(b.Progress),time,0,0);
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
