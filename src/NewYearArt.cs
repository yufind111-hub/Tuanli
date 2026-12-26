using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli {
    internal partial class CatArt {
        const string Navy="192C53",Yellow="FFDA71",Amber="924722",Red="C71D35",Wine="731E27";
        void MidnightHat(float t){
            E(1,8,48,12,"57272E51");
            const string cone="M -41 0 L -5 -65 C -3 -70 3 -70 6 -65 L 40 0 Z";
            Shade(cone,"5170B9","192C58",-69,1);Shape(cone,null,Navy,4);
            var clip=g.Save();g.SetClip(PathOf(cone),CombineMode.Intersect);
            for(int k=0;k<3;k++)Arc(Yellow,7,-40,-6-21*k,-22,-7-21*k,5,-13-21*k,35,-42-21*k);
            End(clip);
            Box(-47,-10,94,19,9,Yellow,Navy,4);
            Arc("FFF8CF",3,-38,-4,-21,-4,3,-5,35,-4);
            for(int i=-1;i<=1;i+=2)E(33*i,1,4,4,"3C67A4");
            GoldStar(0,-61,.92f,t);Star(13,-23,.59f,"FFFEDD");
        }
        void LuckyCap(float t){
            E(1,9,56,12,"493C1E1D");
            const string dome="M -55 0 C -54 -61 54 -61 55 0 Z";
            Shade(dome,"FF5041","C20B21",-48,1);Shape(dome,null,Wine,4);
            for(int i=-1;i<=1;i+=2){
                Arc("FFB938",3,i*28,-5,i*26,-28,i*16,-41,0,-44);
                Arc("8E1525",3,i*7,-45,i*26,-43,i*39,-28,i*41,-6);
            }
            E(0,-46,12,5,Yellow,Amber,3);
            E(0,-55,10,10,"E3312C",Wine,3);E(-3,-59,3,3,"FFBC81");
            Box(-59,-13,118,23,9,"392438",Wine,3.5f);
            Line(Yellow,3,-54,-10,54,-10);Line("EEA335",3,-52,7,52,7);
            for(int i=-1;i<=1;i+=2)Line("FFC654",2.4f,18*i,3,26*i,3,26*i,-5,35*i,-5,35*i,3,43*i,3);
            E(0,-1,13,13,Yellow,Amber,2);
            E(0,-1,8.5f,9,"1E9E83",Pine,2.3f);E(-2,-4,3,3,Cream);
            Star(38,-29,.47f+.1f*Sin(t*3),Cream);
        }
        void MidnightClock(float x,float y,float z,float t){
            var dial=At(x,y,0,z,z);
            E(0,51,47,7,"49314368");
            for(int i=-1;i<=1;i+=2){
                Line(Navy,12,26*i,33,33*i,49);
                Line(Yellow,6,26*i,33,33*i,49);
                var bell=At(34*i,-39,37*i+3*Sin(t*24));
                Box(-6,-22,12,16,4,Yellow,Navy,3);
                Shape("M -22 7 C -20 -23 20 -23 22 7 Z",Yellow,Navy,4);
                Arc(Cream,3,-14,-2,-13,-5,-9,-7,-4,-7);End(bell);
            }
            E(0,0,48,48,"426799",Navy,4);E(0,0,40,40,"FFEDB1",Amber,3);
            E(0,0,36,36,"FFFCF2");
            for(int i=0;i<12;i++){
                var mark=At(0,0,i*30);
                Line(Navy,i%3==0?4:2,0,-34,0,i%3==0?-27:-30);
                End(mark);
            }
            Line(Navy,5,0,0,0,-22);Line("D23549",3,0,0,2,-28);
            var sweep=At(0,0,(t%60)*6);Line("EA9736",2,0,6,0,-29);End(sweep);
            E(0,0,5,5,Yellow,Amber,2);Star(27,19,.58f,Yellow);
            End(dial);
        }
        void StarBox(float x,float y,float z,float t,float age){
            float up=age<0?0:Curve(age/.32)*Curve((2.85-age)/.5);
            var box=At(x,y,Sin(t*5)*2,z,z);
            E(0,3,46,7,"44232945");
            Box(-39,-55,78,57,8,"30539B",Navy,4);
            Box(-34,-45,47,41,4,"4972BD");
            Box(-8,-53,16,54,2,Yellow,Navy,2);
            Line(Cream,2,-4,-49,-4,-4);Star(25,-22,.56f,Cream);Star(-24,-29,.62f,Cream);
            if(up>.01f){
                E(0,-51,34,6,Yellow);
                GoldStar(0,-50-34*up,up,t);
            }
            var lid=At(5*up,-53-up*62,up*16);
            for(int i=-1;i<=1;i+=2){
                var side=At(0,-7,0,i,1);
                Shape("M 3 2 C 11 -23 30 -23 29 -12 C 28 -4 12 0 3 2 Z",Yellow,Amber,3);
                Arc(Cream,2,11,-7,15,-13,20,-15,23,-15);End(side);
            }
            E(0,-13,9,8,"FEBB39",Amber,2);
            Box(-44,-9,88,19,5,"3C609B",Navy,4);Box(-10,-9,20,19,3,Yellow,Navy,2);
            Line("88D6FF",3,16,-3,36,-3);End(lid);End(box);
        }
        void Lantern(float x,float y,float z,float t){
            var lantern=At(x,y,5*Sin(3*t),z,z);
            Line(Wine,5,0,0,0,24);Line(Yellow,2,0,0,0,24);
            E(0,47,44,42,"37FFD658");
            E(0,47,35,29,"D01E21",Wine,3.5f);
            E(0,47,24,29,"F14326","FFA449",2.2f);
            E(0,47,11,29,"FF7233","FFD473",2);
            Box(-16,12,32,10,3,Yellow,Amber,3);Box(-16,72,32,10,3,Yellow,Amber,3);
            var fringe=At(0,82,6*Sin(t*3-.7));
            Line(Wine,5,0,0,0,13);
            E(0,9,6,6,Yellow,Amber,2);
            Shape("M -4 15 L 4 15 L 8 36 L -8 36 Z","D62B22",Wine,2);
            Line("FFBE54",2,0,16,0,33);
            End(fringe);End(lantern);
        }
        void Ingot(float x,float y,float z,float t){
            var a=At(x,y,0,z,z);
            E(0,35,48,7,"47392221");
            E(0,-7,32,24,"FFBD32",Amber,4);E(0,-12,26,16,"FFDF62");E(-10,-18,9,4,"FFF7BF");
            const string gold="M -53 -20 C -27 7 27 7 53 -20 C 61 -8 43 19 31 30 C 18 37 -20 37 -31 30 C -43 19 -61 -8 -53 -20 Z";
            Shade(gold,"FFF394","FF9C1E",-16,35);Shape(gold,null,Amber,4);
            Arc("FFFAC5",4,-42,-3,-28,10,17,15,43,-4);
            E(0,15,11,11,Yellow,Amber,2);Box(-4,11,8,8,1,"AD5A21");
            Star(28,-34,.9f+.19f*Sin(4*t),Cream);End(a);
        }
        void Envelope(float x,float y,float z,float t,float age){
            float rise=age<0?0:Curve(age/.37)*Curve((3-age)/.52);
            var a=At(x,y,-5+Sin(t*4)*2,z,z);
            E(0,2,42,7,"452E1822");
            Box(-36,-88,72,88,8,Red,Wine,4);
            if(rise>.01f){
                E(0,-66-39*rise,25,25,Yellow,Amber,3);
                E(0,-66-39*rise,19,19,"F9A521","FFF7AE",3);
                Box(-6,-72-39*rise,12,12,2,"C75F23",Amber,2);
            }
            Shape("M -35 -81 L 0 -64 L 35 -81 L 35 -8 C 35 -3 33 0 26 0 L -26 0 C -32 0 -35 -4 -35 -8 Z","ED3528",Wine,3);
            Line(Yellow,2.3f,-30,-75,0,-61,30,-75);
            Line(Yellow,2,-29,-20,-29,-8,-17,-8);Line(Yellow,2,29,-20,29,-8,17,-8);
            var paper=At(0,-37,45);Box(-19,-19,38,38,3,"FFE58A",Amber,2);End(paper);
            using(var font=new Font("Microsoft YaHei UI",24,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                g.DrawString("福",font,B("B61A24"),new PointF(0,-37),fmt);
            End(a);
        }
        static readonly string[] FireColors={"FFF0A4","FF8178","80E6FA","FBC48E","C7B1FF"};
        void Burst(float x,float y,float radius,float phase,int color){
            float p=phase-(float)Math.Floor(phase);
            if(p>.88f)return;
            float strength=Curve(p/.045)*Curve((.88-p)/.38);
            float r=radius*(float)(1-Math.Exp(-4*p));
            float gravity=44*p*p;
            if(strength<.01f)return;
            for(int i=0;i<18;i++){
                double angle=i*Math.PI/9+.3*color;
                float path=r*(i%2==0?1:.71f);
                float dx=path*(float)Math.Cos(angle),dy=path*(float)Math.Sin(angle);
                float tail=.77f+.18f*p;
                string col=FireColors[(color+i%2)%FireColors.Length];
                Line("7F233663",4*strength,x+dx*tail,y+dy*tail+gravity*.72f,x+dx,y+dy+gravity);
                Line(col,2.8f*strength,x+dx*tail,y+dy*tail+gravity*.72f,x+dx,y+dy+gravity);
                E(x+dx,y+dy+gravity,2.8f*strength,2.8f*strength,Cream);
            }
            if(p<.37f)Star(x,y+gravity,strength*1.5f,Yellow);
        }
        void Petals(float time){
            for(int i=0;i<18;i++){
                float p=(time*(.174f+.023f*(i%4))+.163f*i)%1;
                float x=24+(i*101)%390+12*Sin(i+4*p),y=12+331*p,z=Env(p);
                if(z<.03f)continue;
                var a=At(x,y,(float)(117*i+318*p),z,z);
                if(i%3==0)Box(-3,-6,6,12,1,"FFCF5E",Amber,1);
                else Shape("M 0 -8 C 10 1 3 9 0 6 C -3 10 -10 0 0 -8 Z",i%2==0?"FF8390":"FFBEAD","A84044",1.4f);
                End(a);
            }
        }
        void FestivalBack(Brain b){
            float t=b.PartyAge;
            if(midnight){
                Burst(72,85,61,t*.68f,0);Burst(368,99,58,t*.57f+.52f,2);
                Burst(52,187,43,t*.6f+.64f,3);Burst(390,190,42,t*.73f+.29f,1);
            }else if(spring){
                Petals(t);
                Arc(Wine,5,28,6,118,56,320,56,412,6);Arc(Yellow,2,28,6,118,56,320,56,412,6);
                for(int i=-1;i<=1;i+=2){
                    Lantern(220+i*165,17,1,t*i);
                    Lantern(220+i*117,29,.64f,t*i+1.4f);
                }
            }else Flurry(t,440,374,31);
        }
        void DeskHoliday(Brain b){
            float t=(float)b.Time;
            if(spring)Lantern(386,13,.7f,t);
            else if(midnight)MidnightClock(378,302,.62f,t);
            else PineTree(383,345,.62f,t);
            if(!b.DisplayGift)return;
            float y=346+2*Sin(t*3.1);
            if(midnight)StarBox(46,y,.69f,t,-1);
            else if(spring)Envelope(49,y,.7f,t,-1);
            else Parcel(46,y,.69f,t,-1);
        }
    }
}
