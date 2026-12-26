using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli {
    internal partial class CatArt {
        // Sweep one continuous piece of material over the elbow. The nested
        // highlights run shoulder to wrist, never across the hinge.
        static readonly string[] KnitTones={"171719","1D1D20","202023","232326","262629","29292C","2B2B2E","2C2C2F"};
        static readonly string[] NearTones={"232326","29292C","2D2D30","303034","343438","37373B","39393C","3B3B3F"};
        static readonly string[] FarTones={"161619","1B1B1F","202023","232326","252528","28282B","29292C","2A2A2E"};
        static PointF MixBao(PointF a,PointF b,float t){return new PointF(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);}
        void BaoFabric(PointF a,PointF hinge,PointF end,float radius,string[] tones,bool leg=false){
            float dx=end.X-hinge.X,dy=end.Y-hinge.Y;
            float length=Math.Max(.1f,(float)Math.Sqrt(dx*dx+dy*dy));
            float trim=Math.Min(leg?0:radius*.51f,length*.38f)/length;
            PointF w=MixBao(end,hinge,trim);
            using(var seam=new GraphicsPath()){
                var p=MixBao(hinge,a,leg?.60f:.42f);
                var q=MixBao(hinge,w,leg?.60f:.47f);
                seam.AddLine(a,p);seam.AddBezier(p,hinge,hinge,q);seam.AddLine(q,w);
                for(int i=0;i<tones.Length;i++){
                    float k=i/(float)tones.Length;
                    var shade=At(-radius*.22f*k,-radius*.25f*k);
                    using(var pen=P(tones[i],2*radius*(1-.89f*k))){
                        if(leg)pen.EndCap=LineCap.Flat;
                        g.DrawPath(pen,seam);
                    }
                    End(shade);
                }
            }
        }
        void BaoSleeve(PointF a,PointF hinge,PointF wrist,float size){
            BaoFabric(a,hinge,wrist,size,KnitTones);
        }
        void BaoFive(int side,float amount,float t){
            var a=BaoSocket(side);
            float strike=Env(t,.24f,.30f)*Curve((t-.16)/.08)*(1-Curve((t-.30)/.16));
            var start=new PointF(side<0?141:246,255);
            var end=new PointF(201+side*(125+3*strike),167-8*strike+4*Sin(t*16));
            var wrist=MixBao(start,end,amount);
            wrist.X+=side*17*Sin(amount*Math.PI);
            var elbow=MixBao(BaoElbow(a,start,side),new PointF(201+side*103,231-6*strike),amount);
            BaoSleeve(a,elbow,wrist,16.8f);
            float size=.79f+.21f*amount+.11f*strike;
            var hand=At(wrist.X,wrist.Y,side*(-144*(1-amount)+7+6*Sin(t*14)),side*size,size*(.73f+.27f*amount));
            E(0,-3,10,8,"E6A084");
            // Palm towards the viewer, thumb towards the face.
            Shade("M -11 3 L -14 -17 C -22 -26 -28 -34 -23 -37 C -19 -40 -15 -32 -12 -31 L 14 -30 C 16 -16 12 -6 10 3 Z","FFE2D0","D68B72",-41,5);
            for(int i=0;i<4;i++){
                float x=-10.8f+i*7.3f;
                float len=(i==0?19:i==1?22:i==2?19:14)*(.50f+.50f*amount);
                var finger=At(x,-26,(i-1.4f)*(5+3*strike),1,len/20);
                Shade("M -3.5 3 L -3.6 -16 C -3.6 -22 3.4 -22 3.4 -16 L 3.6 3 Z","FFE7D9","F4B39A",-22,5);
                End(finger);
            }
            Shade("M -13 -27 C -9 -32 10 -31 14 -27 C 16 -14 10 -4 0 -5 C -10 -6 -15 -15 -13 -27 Z","FFD3BD","F6B89F",-32,-3);
            Arc("60C37462",1.1f,-14,-21,-9,-21,-7,-16,-6,-12);
            Arc("54CE866E",1,-6,-22,-2,-23,5,-23,9,-21);
            End(hand);
        }
        void BaoBite(float bx,float by,float angle,float t,float chew,float faceScale,bool sleeves){
            float up=Curve(t/.30)*(1-Curve((t-.76)/.22));
            float hold=Curve(t/.15)*(1-Curve((t-.82)/.16));
            float bites=Curve((t-.38)/.05)+Curve((t-.56)/.05)+Curve((t-.74)/.05);
            float size=hold*(1-.18f*bites);
            float mouth=47*faceScale;
            float x=bx-mouth*Sin(angle*Math.PI/180);
            float y=by+mouth+20*size-4*chew+(1-up)*49;
            for(int side=-1;side<=1;side+=2){
                var a=BaoSocket(side);
                var start=new PointF(side<0?141:246,255);
                var wrist=MixBao(start,new PointF(x+side*(17+20*size),y+10),hold);
                var elbow=MixBao(BaoElbow(a,start,side),new PointF(bx+side*78,246-5*up),hold);
                if(sleeves){BaoSleeve(a,elbow,wrist,16);continue;}
                var hand=At(wrist.X,wrist.Y,0,-side,1);
                E(1,0,10,11,"EBAB92");
                Shade("M -5 -10 C 12 -14 21 -9 23 1 C 26 11 9 14 -5 8 C -12 6 -12 -8 -5 -10 Z","FFE2D1","D8866B",-15,14);
                End(hand);
            }
            if(sleeves)return;
            if(size>.01f){
                var bun=At(x,y,4*Sin(t*14),size,size);
                Shade("M -34 8 C -40 -9 -22 -21 0 -21 C 19 -21 39 -8 34 8 C 31 25 -31 25 -34 8 Z","FFEDAB","CE6E32",-22,22);
                for(int n=-1;n<=1;n++){
                    float k=n*13;
                    Arc("EDB260",4,k-4,-12,k-6,-7,k+2,-5,k+2,0);
                    Arc("FFF2B5",1.7f,k-2,-13,k-4,-8,k+4,-6,k+4,-1);
                }
                End(bun);
            }
            if(hold<.01f)return;
            for(int side=-1;side<=1;side+=2){
                float handX=side<0?141:246;
                var finger=At(handX+(x+side*(19*size+7)-handX)*hold,257+(y+7-257)*hold,side*19,-side*hold,hold);
                for(int i=0;i<3;i++){
                    var f=At(-i*2,6*i,0,1-i*.07f,1);
                    Shade("M -11 -3 C -8 -8 10 -6 10 -1 C 9 4 -7 5 -11 2 Z","FFEADD","E19B80",-7,5);
                    End(f);
                }
                End(finger);
            }
        }
        void BaoNap(float x){
            for(int side=-1;side<=1;side+=2){
                var wrist=new PointF(x-side*20,257+side*5);
                var elbow=new PointF(x+side*75,259+side*6);
                BaoSleeve(BaoSocket(side),elbow,wrist,17);
                var hand=At(wrist.X,wrist.Y+1,side*4,-side,1);
                Shade("M -4 -9 C 14 -12 31 -6 33 3 C 34 10 14 9 -4 8 C -12 4 -12 -6 -4 -9 Z","FFDDC8","DD9379",-11,10);
                for(int j=0;j<2;j++)Arc("94BD765D",1,20,1+j*3,24,1+j*3,29,2+j*3,32-j,3+j*3);
                End(hand);
            }
        }
    }
}
