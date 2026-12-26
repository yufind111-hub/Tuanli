using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace Tuanli {
    internal partial class CatArt {
        Festival festival;
        bool festiveHat {get{return festival!=Festival.None;}}
        bool midnight {get{return festival==Festival.NewYear;}}
        bool spring {get{return festival==Festival.SpringFestival;}}
        const string Pine="184C47",Garnet="742436",Cream="FFF8DC";
        // Each hat is drawn inside the character's head or one-piece torso transform.
        void HatAt(float x,float y,float angle,float z,float t){
            if(midnight||spring){
                var special=At(x,y,angle,z,z);
                if(midnight)MidnightHat(t);else LuckyCap(t);
                End(special);return;
            }
            var hat=At(x,y,angle,z,z);
            float swing=Sin(t*4.3)*4;
            E(2,7,54,12,"58372328");
            const string cap="M -48 0 C -41 -41 -12 -69 26 -59 C 53 -54 67 -38 71 -10 L 54 -5 L 40 -25 L 48 -2 Z";
            Shade(cap,"FF6055","CA233B",-62,0);Shape(cap,null,Garnet,4);
            Arc("FF9780",5,-32,-22,-26,-35,-13,-46,-3,-47);
            Arc("AD1C35",4,36,-34,42,-26,42,-19,43,-12);
            const string cuff="M -54 -4 C -54 -14 -46 -16 -37 -15 C -11 -22 21 -20 41 -15 C 58 -16 60 -5 55 5 C 55 13 45 17 37 12 C 18 9 -12 9 -35 13 C -52 19 -60 7 -54 -4 Z";
            Shade(cuff,"FFFFFF","FFEDC6",-16,15);Shape(cuff,null,Ink,3.8f);
            Arc("FFFFFF",5,-43,-6,-12,-13,10,-13,31,-9);
            var pom=At(65+swing,-8+swing*.52f);
            E(0,0,15,15,"FFEBC7",Ink,3.5f);E(-3,-3,11,10,"FFFEF6");End(pom);
            var berry=At(-36,0,-16);
            Shape("M 0 0 C -4 -15 -12 -16 -21 -14 C -19 -8 -15 1 0 0 Z","218368",Pine,2);
            Shape("M 0 0 C -5 -10 1 -16 7 -21 C 11 -13 9 -6 0 0 Z","3AA473",Pine,2);
            E(-4,-1,5.5f,5.5f,"F43946",Garnet,1.8f);E(4,2,5,5,"DF1239",Garnet,2);E(-5,-3,2,2,Cream);
            End(berry);End(hat);
        }
        static readonly string[] Bulbs={"FF7362","FFDA68","68E8C1","FFF3BE"};
        void Lights(float x,float y,float w,float dip,int count,float time){
            var cord=At(x,y);
            Arc(Pine,3,0,0,w*.33f,4*dip/3,w*.67f,4*dip/3,w,0);
            for(int i=0;i<count;i++){
                float p=(i+.5f)/count,xx=w*p,yy=dip*4*p*(1-p);
                float twinkle=.5f+.5f*Sin(time*3.6+i*1.7);
                var bulb=At(xx,yy,14*Sin(time+i));
                Line(Pine,5,0,0,0,5);
                E(0,11,9+twinkle*4,10+twinkle*4,"3EFFDA7D");
                E(0,11,5.7f,7.3f,Bulbs[i%4],Ink,1.9f);
                E(-1,9,1.5f+twinkle,2.4f,White);
                End(bulb);
            }
            End(cord);
        }
        void GoldStar(float x,float y,float size,float time){
            var h=At(x,y,Sin(time*3)*6,size,size);
            E(0,0,23+2*Sin(time*5),23+2*Sin(time*5),"40FFD650");
            Shape("M 0 -17 L 6 -6 L 18 -5 L 9 4 L 11 16 L 0 10 L -11 16 L -9 4 L -18 -5 L -6 -6 Z","FFD354","935025",2.6f);
            Line("FFF2AB",2,-9,-3,-3,-4,0,-10);End(h);
        }
        void PineTree(float x,float y,float size,float t){
            var a=At(x,y,0,size,size);
            E(0,0,49,8,"38334852");
            Box(-13,-32,26,31,4,"99523D",Ink,3);
            for(int i=0;i<3;i++){
                var tier=At(0,-17-i*34,0,1-i*.155f,1-i*.094f);
                const string limb="M 0 -83 C 12 -53 27 -34 50 -11 C 63 5 20 5 0 7 C -24 6 -61 5 -50 -10 C -33 -35 -13 -50 0 -83 Z";
                Shade(limb,"52C394",i==0?"136052":"197765",-83,10);Shape(limb,null,Pine,3.7f);
                Shape("M -49 -11 C -39 -5 -29 -12 -18 -9 C -6 -4 -4 -9 8 -8 C 20 -7 32 -3 48 -12 C 62 -3 50 9 34 5 C 21 17 13 6 3 10 C -11 19 -19 7 -31 9 C -42 6 -62 6 -49 -11 Z","F4FBFF",Pine,2.6f);
                Arc("FAD676",3,-34,-29,-16,-17,7,-13,33,-30);
                for(int k=-1;k<=1;k++){
                    int n=i*3+k+1;float xx=k*26,yy=-20-Math.Abs(k)*7;
                    E(xx,yy,7,7,Bulbs[n%4],Ink,2);E(xx-2,yy-2,2,2,White);
                    if(Sin(t*4+n)>.38)Star(xx+2,yy-5,.46f,Cream);
                }
                End(tier);
            }
            GoldStar(0,-152,1.05f,t);End(a);
        }
        void Parcel(float x,float y,float z,float t,float age){
            float jump=age<0?0:Curve(age/.42)*Curve((3-age)/.5);
            float shake=age<0?Sin(t*7)*Math.Max(0,Sin(t*3))*5:0;
            var a=At(x,y,0,z,z);
            E(0,3,51,8,"48422436");
            var box=At(0,0,shake);
            Box(-39,-55,78,56,7,"CE233F",Garnet,4);
            Box(-35,-47,51,43,4,"EF3E4B");
            Box(-9,-51,18,52,2,"FFCE54",Garnet,2.2f);
            Line("FFEE9D",3,-4,-43,-4,-4);
            for(int i=-1;i<=1;i+=2)Star(i*24,-20,.42f,"FFD069");
            if(jump>0){
                E(0,-50,34,5,"FFF4A3");
                E(0,-49-35*jump,30*jump,46*jump,"6AFFEA81");
                GoldStar(0,-47-32*jump,.98f*jump,t);
            }
            var lid=At(-5*jump,-54-62*jump,-15*jump);
            for(int k=-1;k<=1;k+=2){
                var bow=At(0,-6,0,k,1);
                Shape("M 2 0 C 10 -36 47 -25 29 -5 C 20 3 11 1 2 0 Z","FFCA4A",Garnet,3.4f);
                Arc("FFFAAE",3,10,-8,13,-16,26,-22,28,-14);End(bow);
            }
            E(0,-12,10,8,"FFDB68",Garnet,3);
            Box(-44,-8,88,19,5,"F7474B",Garnet,4);Box(-10,-8,20,19,2,"FFDC62",Garnet,2);
            Line("FF8D7E",2.5f,-39,-3,-16,-3);End(lid);End(box);End(a);
        }
        void Flurry(float time,int w,int h,int count){
            for(int n=0;n<count;n++){
                float p=(float)((time*(.11+.015*(n%6))+n*.37121)%1);
                float px=16+(n*89)%(w-32)+7*Sin(time*1.8+n),py=9+p*(h-18);
                float r=Env(p,.075f,.86f)*(1.6f+n%4*.65f);
                if(n%6==0&&r>.35f){
                    var snow=At(px,py,time*39+n*35,r,r);
                    for(int i=0;i<3;i++){Line("C1A2DCEE",1.26f,-2,0,2,0);Line("FEFEFF",.75f,-2,0,2,0);g.RotateTransform(60);}End(snow);
                }else E(px,py,r,r,"E9F8FFFF","ACA4D4DF",.9f);
            }
        }
        void FestiveFront(Brain b){
            float t=b.PartyAge,age=b.OpenAge,enter=Curve(t/.52)*Curve((12-t)/.45);
            if(enter<=.01f)return;
            if(midnight){
                MidnightClock(374,292,enter,t);
                StarBox(62,346,enter,t,age);
            }else if(spring){
                Ingot(376,311,.96f*enter,t);
                Envelope(61,348,enter,t,age);
            }else{
                PineTree(377,344,.94f*enter,t);
                Parcel(63,347,enter,t,age);
            }
            if(age>0&&age<2.6){
                for(int i=0;i<25;i++){
                    float p=Clamp((age-.025*(i%7))/2.25);
                    if(p==0||p>=1)continue;
                    float x=55+(45+i*53%334)*p;
                    float y=282-(310+19*(i%9))*p+466*p*p;
                    if(y>354||x>423||x>132&&x<309&&y>98&&y<226)continue;
                    float z=Env(p,.08f,.75f);
                    if(z<.01f)continue;
                    if(i%4==0)Star(x,y,.8f*z,"FFF1AA");
                    else {var h=At(x,y,i*63+p*475,z,z);Box(-3,-6,6,12,2,Bulbs[i%4],Ink,1);End(h);}
                }
            }
            if(!spring&&!midnight){
                Flurry(t,440,360,13);
                Lights(12,10,416,24,14,t);
            }
            string words=b.Banner;
            using(var f=new Font("Microsoft YaHei UI",20,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
                var h=At(220,33,0,enter,enter);
                float w=Math.Max(143,g.MeasureString(words,f).Width+48);
                Box(-w/2,-21,w,42,19,midnight?"1C304F":"A42339",midnight?"122749":Garnet,3);
                Box(-w/2+4,-17,w-8,34,15,midnight?"26446D":"BB3140","F9C775",1.5f);
                E(14-w/2,0,3,3,"FFD273");E(w/2-14,0,3,3,"FFD273");
                g.DrawString(words,f,B(Cream),new PointF(0,-1),fmt);
                End(h);
            }
        }

    }
}
