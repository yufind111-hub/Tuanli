using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli
{
    internal partial class CatArt
    {
        int theme;
        static readonly string[] Palette={"69CBAE","69CBAE","EF8998","8886CC","E75A76","AD78CE","FFB14D","5DAFD4","8F80D9","F48599"};
        static readonly string[] Shadow={"408E82","408E82","BB5E74","525896","A74361","775193","C7803E","327AA9","524B9A","C35775"};
        static readonly string[] Tint={"C2EED8","C2EED8","FFCFD0","CBD6FF","FFD5E2","F5D6FF","FFE7A6","BCEFFF","E0DCFF","FFDAC8"};
        string Accent {get{return Palette[theme];}}
        string DarkAccent {get{return Shadow[theme];}}
        string LightAccent {get{return Tint[theme];}}

        // One illustration is used both on the cat and on the wardrobe buttons.
        public void Badge(Graphics target,int style,float x,float y,float size){
            g=target;
            var a=At(x,y,0,size/52,size/52);
            Accessory(style,0);
            End(a);
        }

        void Accessory(int style,float sway){
            var h=At(0,0,sway);
            if(style==0){
                E(0,2,18,17,"F1A138",Ink,3.6f);E(0,-1,16,12,"FFDC68");
                Box(-21,-3,42,6,3,"FFEB98",Ink,2.6f);
                E(-7,-9,5,2.5f,White);E(0,9,4,4,Ink);Line(Ink,3,0,10,0,18);
            }else if(style==1){
                Shape("M -7 -8 C -9 -23 -17 -23 -26 -22 C -24 -12 -20 -7 -7 -8 Z","76CB94",Ink,3);
                Shape("M -6 -8 C -2 -11 3 -23 15 -20 C 10 -8 2 -9 -6 -8 Z","A4D777",Ink,3);
                for(int i=0;i<5;i++){
                    E(0,-11,8.8f,11.3f,"FFE2B5",Ink,3.3f);
                    g.RotateTransform(72);
                }
                for(int i=0;i<5;i++){
                    E(0,-10,7.5f,9.9f,"FFFDEE");g.RotateTransform(72);
                }
                E(0,0,10,9.7f,"FFAC36",Ink,2.8f);E(0,-2,8,6.8f,"FFDD54");E(-3,-4,3,2,White);
            }else if(style==2){
                const string berry="M -16 -10 C -8 -18 9 -18 16 -10 C 25 0 9 23 0 23 C -11 23 -26 0 -16 -10 Z";
                Shade(berry,"FF8D90","E84E67",-19,25);Shape(berry,null,Ink,3.4f);
                Shape("M -2 -13 C -13 -27 -19 -20 -22 -17 L -10 -10 L -14 -4 L -2 -7 L 3 -3 L 9 -9 L 21 -11 C 22 -21 11 -20 5 -17 C 6 -29 -6 -28 -2 -13 Z","82CC87",Ink,2.7f);
                for(int i=-1;i<=1;i++)E(i*9,1,1.7f,2.8f,"FFE2A1");
                E(-4,10,1.7f,2.8f,"FFE2A1");E(4,10,1.7f,2.8f,"FFE2A1");
                E(-13,-4,2,3,"FFFCE2");
            }else if(style==4){
                for(int i=-1;i<=1;i+=2){
                    var f=At(0,0,0,i,1);
                    Shape("M 0 4 L 9 23 L 13 17 L 22 19 L 11 0 Z","CB415F",Ink,3);
                    Shape("M 0 -3 C 22 -25 25 -14 21 7 C 18 18 7 8 0 3 Z","FF7890",Ink,3.2f);
                    Arc("FFB2C3",3,8,-4,13,-9,17,-10,17,-9);End(f);
                }
                E(0,0,7,8,"FFD26B",Ink,3);
            }else if(style==5){
                Shape("M -22 -12 L -9 -4 L 0 -21 L 10 -4 L 22 -13 L 17 12 L -17 12 Z","FFD76A",Ink,3.2f);
                Box(-19,8,38,8,3,"FFA643",Ink,3);
                for(int j=-1;j<=1;j++)E(j*22,j==0?-19:-13,4,4,"FFE88C",Ink,2);
                E(0,1,4,5,"EA709D",Ink,2);
            }else if(style==6){
                for(int j=0;j<10;j++){E(0,-14,6,9,"FFBC37",Ink,2.6f);g.RotateTransform(36);}
                E(0,0,12,12,"995B39",Ink,3);
                for(int j=-1;j<=1;j++)E(j*6,1,1.7f,2,"FFD478");
            }else if(style==7){
                Shape("M -4 -19 C 0 -30 4 -24 9 -9 L 22 -7 C 31 -5 18 5 13 9 C 18 27 11 24 0 16 C -13 25 -20 24 -14 8 C -31 -5 -24 -8 -9 -9 Z","FF9367",Ink,3);
                Star(0,0,.75f,"FFE581");E(-13,-4,2,2,White);E(1,-15,2,2,White);
            }else if(style==8){
                Arc(Ink,5,-19,18,-7,3,6,-6,20,-18);
                Arc("FBD981",2.3f,-19,18,-7,3,6,-6,20,-18);
                Shape("M -5 -23 C -31 -18 -28 18 -4 18 C 8 19 16 13 18 3 C 0 14 -14 -2 -5 -23 Z","B5A6FA",Ink,3);
                Arc("FFF7CA",3,-14,-12,-21,0,-10,12,-4,11);
                Star(10,-10,1.1f,"FFD85A");Star(22,-21,.46f,"FFED99");
                Line(Ink,2,8,15,8,23);E(8,24,4,5,"81E4E3",Ink,2);
            }else if(style==9){
                for(int i=-1;i<=1;i+=2){
                    var wing=At(0,0,0,i,1);
                    Shape("M 3 3 L 20 22 L 11 21 L 7 26 L 0 7 Z","FF94A3",Ink,2.5f);
                    Shape("M 1 -5 C 25 -27 28 -14 24 11 C 22 21 10 13 0 6 Z","FD8496",Ink,3);
                    Arc("FFD36F",5,4,-2,14,-5,19,-10,22,-7);
                    Arc("85E7CE",5,4,1,11,1,21,-4,22,0);
                    Arc("B3A7FF",5,4,4,10,4,17,9,21,7);
                    End(wing);
                }
                E(0,0,8,9,"FFE7A1",Ink,3);Star(-1,-1,.5f,White);
            }else{
                Shape("M -6 -23 C -35 -10 -17 31 10 19 C 17 16 20 12 21 5 C 2 15 -12 -6 -6 -23 Z","FFCF5F",Ink,3.3f);
                Arc("FFF5B2",3,-15,-10,-23,8,-7,16,2,15);
                Star(10,-10,.96f,"D2E8FF");Star(23,-21,.38f,"FFEA93");
            }
            End(h);
        }
        void Yarn(Brain b){
            float x=(float)b.BallX,y=(float)b.BallY;
            float scale=Curve(b.PlayAge/.17);
            if(scale<.02f)return;
            float press=.18f*Clamp(1-b.Impact/.14);
            float near=Clamp(y/325);
            E(x,343,near*28,near*6,"3A46273F");
            var s=At(x,y,0,scale*(1+press),scale*(1-press));
            string dark=theme==2?"367F86":"B74763", light=theme==2?"A6F0CE":"FFADAE";
            float dir=x<215?1:-1;
            Arc(Ink,6,0,19,dir*32,36,dir*35,0,dir*50,18);
            Arc(light,3,0,19,dir*32,36,dir*35,0,dir*50,18);
            var r=At(0,0,(float)b.Rotation);
            E(0,0,26,26,theme==2?"58BDA5":"FA7589",Ink,4);
            var clip=g.Save();
            using(var path=new GraphicsPath()){
                path.AddEllipse(-25,-25,50,50);g.SetClip(path,CombineMode.Intersect);
            }
            for(int j=0;j<3;j++){
                for(int i=0;i<4;i++){
                    float n=-23+i*7;
                    Arc(dark,2.7f,n-5,-30,n+11,-16,n+11,7,n-3,19);
                    Arc(light,2,n-3,-30,n+13,-16,n+13,7,n-1,19);
                }
                g.RotateTransform(120);
            }
            End(clip);End(r);
            Arc("62FFF2DA",4,-20,-9,-17,-16,-11,-19,-5,-20);
            Arc("50502D2B",5,-4,21,10,25,23,13,22,1);
            End(s);
        }
        void SparkRing(float x,float y,float age,float distance){
            if(age<0||age>.46f)return;
            float k=age/.46f;
            if(k>.98f)return;
            for(int i=0;i<6;i++){
                double angle=i*Math.PI/3+.22;
                float r=distance*(.47f+.66f*k);
                float px=x+r*Sin(angle),py=y-r*Sin(angle+Math.PI/2)+13*k*k;
                if((i&1)==0)Star(px,py,(1-k)*.88f,"FFDF67");
                else E(px,py,4*(1-k),4*(1-k),Accent,Ink,1.8f*(1-k));
            }
        }
        void SleepingBubble(float x,float y,float time){
            float air=Curve(.5+.5*Sin(time*2.25));
            float z=.44f+.56f*air;
            var a=At(x+14+8*air,y-10-6*air,0,z,z);
            E(0,0,14,14,"7CB4E9E2","AB629EA6",2.6f);
            Arc("FFFFFF",2.8f,-9,-3,-9,-6,-7,-8,-4,-9);E(5,7,2,2,"FFFFFF");End(a);
        }
    }
}
