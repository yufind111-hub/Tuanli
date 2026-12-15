using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace Tuanli
{
    internal partial class CatArt
    {
        void Floating(Mood state,float t,float v,float time){
            if(state==Mood.Pet||state==Mood.Happy){
                for(int i=0;i<3;i++){
                    float k=(time*.86f+i*.333f)%1;
                    Heart(343+26*Sin(4*k+i),145-89*k,v*Sin(k*3.14159f)*(i==0?1.24f:.86f),18*Sin(5*k));
                }
            }
            if((state==Mood.Poke||state==Mood.Wake)&&v>.03f){
                var bang=At(349,93,-11,v,v);
                Line(Ink,14,0,-20,-2,0); Line("FFCA4F",7,0,-20,-2,0);
                E(-3,14,6,6,"FFCA4F",Ink,3);End(bang);
            }
            if(state==Mood.Sad&&v>.03f) {
                var drop=At(127,190+35*t,8,v,v);
                Shape("M 0 -12 C 3 -4 9 1 9 6 C 9 18 -9 18 -9 6 C -9 1 -3 -5 0 -12 Z","84D6EF",Ink,2.6f);E(-3,5,2,3,White);End(drop);
            }
            if(state==Mood.Angry&&v>.03f){
                var h=At(330,96,-15+8*Sin(time*30),v,v);
                for(int i=0;i<4;i++){
                    Arc(Ink,9,5,-16,5,-8,8,-5,16,-5);Arc("FF634A",4.6f,5,-16,5,-8,8,-5,16,-5);g.RotateTransform(90);
                }
                End(h);
            }
            if(state==Mood.Sleep){
                for(int i=0;i<3;i++){
                    float q=(time*.38f+i/3f)%1;
                    float size=(.3f+.95f*q)*Env(q,.14f,.78f);
                    if(size<.02f)continue;
                    var f=At(337+33*q+9*Sin(7*q),181-110*q,9-20*q,size,size);
                    Line(Ink,10,-8,-10,8,-10,-8,10,8,10);
                    Line("A2E5D9",4,-8,-10,8,-10,-8,10,8,10); End(f);
                }
            }
        }
        public void Frame(Graphics canvas,int w,int h,Brain b,float cursorX,float cursorY) {
            g=canvas;Prepare(g);
            var scene=At(0,0,0,w/(float)Width,h/(float)Height);
            float time=(float)b.Time,t=(float)b.Progress;
            Mood m=b.State;
            float v=m==Mood.Drag||m==Mood.Sleep?1:Env(t);
            float tired=(float)b.Drowsiness;
            float breath=Sin(time*(tired>0?1.96:3.4));
            float gx=cursorX,gy=cursorY;
            if(m==Mood.Look){gx=(float)b.GazeX;gy=(float)b.GazeY;}
            if(m!=Mood.Idle && m!=Mood.Look) {gx*=1-v;gy*=1-v;}
            float slouch=tired*37,dx=-7*tired,dy=breath*2.2f+slouch,angle=gx*3-7*tired,scale=1,chew=0;
            float left=(float)b.LeftTap,right=(float)b.RightTap,reach=(float)b.MouseReach,press=(float)b.MousePress;
            float swipe=0,lick=0,drag=m==Mood.Drag?1:0;
            switch(m) {
                case Mood.Pet: angle+=v*8*Sin(time*6);dy-=v*7;dx=5*v*Sin(time*6);break;
                case Mood.Poke: angle+=v*7*Sin(t*8);scale+=.035f*v;dy-=10*v;break;
                case Mood.Sad:angle-=v*7;dy+=v*10;break;
                case Mood.Angry:dx=Sin(t*51)*4*v;swipe=Curve((t-.13)/.16)*Curve((.6-t)/.25);angle-=swipe*6;break;
                case Mood.Feed:
                    chew=Clamp(1-Math.Abs(t-.38f)*13)+Clamp(1-Math.Abs(t-.56f)*13)+Clamp(1-Math.Abs(t-.74f)*13);
                    gy=v*.47f;gx=v*.48f*(1-Curve(t/.4));dy+=v*(8+9*chew);angle-=4*v;break;
                case Mood.Happy:dy-=v*(6+6*Sin(t*15));angle+=v*6*Sin(t*10);break;
                case Mood.Yawn:dy-=v*12;angle+=v*5;break;
                case Mood.Wake:dy-=18*Env(t,.1f,.36f);angle+=v*5*Sin(t*23);break;
                case Mood.Drag:angle=5*Sin(time*7);dy-=5;break;
                case Mood.Lick:lick=v;angle-=v*10;dx-=v*8;dy+=v*(7+4*Sin(t*33));break;
            }
            float bx=211+dx+gx*7,by=157+dy+4*gy+2*(left+right);
            E(204,337,184,17,"22412827"); E(191,341,140,10,"22412827");
            Tail(time,tired);
            Body(breath,dy*.08f);
            float mx=366+gx*12,my=309+gy*10;
            MouseDevice(mx,my,press);
            Keyboard(b);
            if(left>.3f)Star(70+23*b.LeftKey,247-9*left,.72f*left,"FFCF55");
            if(right>.3f)Star(185+23*b.RightKey,247-9*right,.72f*right,"FFCF55");
            float ax=136+(84+23*b.LeftKey-136)*left+lick*50;
            float ay=272+left*16-lick*46+drag*9*Sin(time*16);
            float rx=266+(205+23*b.RightKey-266)*right;
            float ry=272+right*16-drag*9*Sin(time*16);
            rx+=(mx-rx)*reach;ry+=(my-ry-6)*reach+4*press-18*Sin(reach*3.14159);
            rx-=swipe*8;ry-=swipe*74;
            if(lick==0)Paw(-1,ax,ay,0,1,-6+tired*5,false);
            if(swipe==0)Paw(1,rx,ry,0,1,7+reach*10,false);
            var head=At(bx,by,angle,scale,scale-.09f*tired);
            Face(m,gx,gy,(float)b.Blink,t,v,time,chew,tired);
            End(head);
            if(lick>0)Paw(-1,ax,ay,0,1,22*lick,false);
            if(swipe>0)Paw(1,rx,ry,0,1+swipe*.47f,-18*swipe,swipe>.46f);
            if(m==Mood.Feed){
                float jump=Curve(t/.35);
                float sz=Curve(t/.12)*(1-.29f*Curve((t-.36)/.06)-.31f*Curve((t-.54)/.06)-.4f*Curve((t-.71)/.08));
                Fish(374-(374-bx-15)*jump,262+(by+42-262)*jump-46*Sin(3.14159*jump),42-39*jump,sz);
                for(int j=0;j<3;j++){
                    float q=(t-.38f-.18f*j)*6;
                    if(q>0&&q<1){
                        Star(bx+38+q*21,by+39-16*q,.8f*Sin(q*3.14159),"FFE270");
                        Star(bx-35-q*15,by+45+7*q,.6f*Sin(q*3.14159),"FFE270");
                    }
                }
            }
            Floating(m,t,v,time);End(scene);
        }
    }
}
