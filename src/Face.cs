using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace Tuanli
{
    internal partial class CatArt
    {
        const string FacePath="M -105 -20 C -95 -63 -54 -87 -4 -86 C 61 -89 100 -51 106 -11 C 113 -3 117 5 117 14 L 111 12 C 119 23 117 35 110 45 L 106 40 C 99 68 63 85 0 85 C -61 85 -98 72 -107 41 L -112 45 C -117 37 -118 24 -111 13 L -118 15 C -118 4 -113 -10 -105 -20 Z";
        // The ear bases pivot independently. Their lower seams disappear inside the face.
        void Ear(int side,float angle) {
            var s=At(side*74,-42,side*angle,side,1);
            const string ear="M -44 -23 C -33 -45 3 -80 19 -77 C 33 -76 41 -31 31 21 L 2 16 Z";
            Shade(ear,"FFBB5A","F58A3E",-80,23);
            Shape(ear,null,Ink,5.3f);
            Shape("M -29 -24 C -15 -44 7 -64 15 -61 C 21 -59 26 -27 20 3 Z","DA623F");
            Shape("M -17 -29 C -6 -42 9 -54 14 -53 C 18 -51 21 -27 19 0 Z","FFB2A2");
            Shape("M -16 -17 C -6 -28 -5 -29 3 -33 L 1 -23 L 13 -27 L 7 -15 L 16 -15 C 10 -5 3 0 1 0 Z",Milk);
            Arc("FFE09B",3,0,-60,5,-65,11,-69,16,-69);
            End(s);
        }
        void Eye(int side,Mood mood,float gx,float gy,float shut,float open,float v) {
            var o=At(side*50,14);
            bool glad=mood==Mood.Pet||mood==Mood.Happy||mood==Mood.Lick||mood==Mood.Feed||mood==Mood.Five;
            if(shut>.9f) {
                float y=glad||fx.Smile>.5f?-12:10;
                Arc(Ink,5,-15,2,-7,y,7,y,15,2);
            } else {
                var s=At(0,0,0,1,(1-shut)*open);
                E(0,-1,17,20.4f,"FFF4DA",Ink,3.6f);
                var eye=At(gx*2.5f,gy*2.6f-1);
                E(0,0,15.5f,18.8f,"432933");
                E(0,3,14,14.5f,friend==Companion.Whale?"365484":"9B532F");
                E(0,6,12,11,friend==Companion.Whale?"58CEDF":theme==3?"7DB5C8":"E89842");
                float pupil=mood==Mood.Play?1.14f:mood==Mood.Angry?.79f:1;
                E(0,-2,11.9f*pupil,14.2f,"392336");
                Arc("FFDC97",2.1f,-7,12,-4,15,2,16,6,13);
                E(-5+gx,-9+gy,5,5.4f,"FFFFFF");
                Arc("78FFF7CA",1.5f,8,-13,11,-11,13,-7,13,-3);
                E(4,-12,1.8f,1.7f,"FFFADC");
                E(6,4,2.5f,2.6f,"FFEACC");
                Glints(0,0,.72f);End(eye);End(s);
            }
            if(expressive){
                if(Math.Abs(fx.Slant)>.06f)Line(Ink,4.4f,-side*13,-27+fx.Slant*7,side*11,-27-fx.Slant*7);
                Droplet(side*9,22+beat,fx.Tear*.64f);
            }else if(mood==Mood.Sad || mood==Mood.Drag){
                E(side*8,14,7*v,4*v,"A4E0E7",Ink,1.6f);E(side*6,13,2*v,1.3f*v,"FFFFFF");
                Arc(Ink,4,-side*14,-33,-side*9,-26,side*1,-25,side*8,-26);
            } else if(mood==Mood.Angry) {
                Line(Ink,6,-side*15,-12,side*14,-30);
            } else if(mood==Mood.Wake||mood==Mood.Poke){
                Arc(Ink,3.8f,-10,-30,-4,-38,6,-38,10,-31);
            }
            End(o);
        }
        void Face(Mood mood,float gx,float gy,float blink,float t,float v,float time,float chew,float tired) {
            float fold=mood==Mood.Angry?29*v:mood==Mood.Sad?25*v:mood==Mood.Pet?15*v:mood==Mood.Tail?20*v:0;
            if(friend==Companion.Cat){CatHead(time,fold,tired);Fur(time);}
            else if(friend==Companion.Bee)BeeHead(time,fold,tired);
            else WhaleHead(time,fold,tired);
            if(festiveHat)HatAt(friend==Companion.Bee?4:22,friend==Companion.Whale?-63:-70,7,.91f,time);
            else if(theme!=0){
                var pin=At(83,-51,16,1.05f,1.05f);
                E(1,5,22,21,"36A84B24");
                Accessory(theme,3*Sin(time*3)+fold*.45f);
                End(pin);
            }
            Expression(mood,gx,gy,blink,t,v,time,chew,tired);
        }
        void CatHead(float time,float fold,float tired){
            float flick=8*(float)Math.Pow(Math.Max(0,Sin(time*1.3)),24)*Sin(time*21);
            Ear(1,fold+flick+3*tired);
            Ear(-1,fold+2*Sin(time*2.9)+tired*6);
            Shade(FacePath,"FFCA78","FE8B31",-90,90);
            var clip=g.Save();g.SetClip(PathOf(FacePath),CombineMode.Intersect);
            Shape("M -124 25 C -88 -2 -63 7 -40 -3 C -21 -11 -19 -56 -4 -56 C 12 -55 16 -9 42 0 C 64 7 98 -3 123 23 L 128 90 L -129 90 Z",White);
            Shape("M -122 7 C -115 98 93 104 123 8 L 121 94 L -130 94 Z",Milk);
            for(int i=-1;i<=1;i+=2){
                var a=At(0,0,0,i,1);
                Shape("M 7 -93 C 7 -80 10 -53 22 -51 C 32 -51 27 -76 25 -93 Z",Stripe);
                Shape("M 32 -91 C 35 -70 42 -54 52 -56 C 61 -60 51 -77 48 -90 Z",Stripe);
                Shape("M 119 -25 C 103 -23 83 -22 83 -16 C 84 -10 100 -9 117 -14 Z",Stripe);
                Shape("M 119 -9 C 101 -4 96 0 96 3 C 98 8 109 6 119 3 Z",Stripe);
                End(a);
            }
            Arc("61FFF1AD",4,-100,-28,-88,-60,-54,-76,-35,-77);
            Arc("48FFF6B7",3,30,-79,45,-76,69,-66,81,-51);
            End(clip);
            Shape(FacePath,null,Ink,5.5f);
            // A single swept tuft and two pale eyebrow markings.
            Shape("M -28 -80 C -25 -89 -17 -100 -3 -100 L -7 -92 C 1 -99 11 -99 18 -95 L 12 -89 C 17 -89 21 -86 24 -82", "FFB454",Ink,4.4f);
            Shape("M -27 -78 C -7 -85 8 -82 19 -80 C 6 -78 -9 -78 -27 -78 Z","FFB454");
            for(int i=-1;i<=1;i+=2){
                var a=At(i*50,-29,i*14);
                E(0,0,9,4.5f,"FFE0A6"); End(a);
                Line(Ink,3.4f,i*98,26,i*136,19);
                Line(Ink,3.4f,i*97,36,i*130,43);
            }
        }
        void Expression(Mood mood,float gx,float gy,float blink,float t,float v,float time,float chew,float tired){
            var features=At(8*gx,6*gy);
            float shut=Math.Max(blink,tired),open=1f;
            if(mood==Mood.Pet||mood==Mood.Sleep||mood==Mood.Happy||mood==Mood.Yawn||mood==Mood.Lick||mood==Mood.Stretch)
                shut=Math.Max(shut,v);
            if(mood==Mood.Feed)shut=Math.Max(shut,Clamp(chew*1.8));
            if(mood==Mood.Wake||mood==Mood.Drag||mood==Mood.Poke)open+=v*.18f;
            if(expressive&&mood!=Mood.Sleep&&mood!=Mood.Feed){
                shut=Math.Max(blink,fx.Lid);gx+=fx.Side*.65f;open+=fx.Wide*.15f;
            }
            for(int i=-1;i<=1;i+=2) {
                var a=At(i*74,32,-i*6);
                E(0,1,20+fx.Blush*7,11+fx.Blush*5,"32FF8666");
                E(0,0,15+v*2,7.7f,(mood==Mood.Pet||mood==Mood.Happy)?"FF9987":"FFBAA0");
                for(int j=-1;j<2;j++)Line("EB7B6D",1.8f,j*6-1,2,j*6+1,-2);
                End(a);
                float wink=(mood==Mood.Five&&i==-1)||(mood==Mood.Tail&&i==1)?v:0;
                Eye(i,mood,gx,gy,Math.Max(wink,shut),open,v);
            }
            float gape=mood==Mood.Yawn?16*v:mood==Mood.Happy||mood==Mood.Five?7*v:mood==Mood.Feed?10*(1-chew)*v:mood==Mood.Angry?8*v:0;
            var mouth=At(0,29-chew*2);
            if((expressive||speaking)&&mood!=Mood.Sleep&&mood!=Mood.Feed&&mood!=Mood.Lick){
                var lip=At(0,14,0,.53f,.5f);
                SmallMouth(fx.Width,speaking?lips*25:fx.Gap,fx.Curl,fx.Round);
                Droplet(25,20+beat*4,fx.Drool);End(lip);
            }else if(mood==Mood.Wake||mood==Mood.Poke||mood==Mood.Drag) E(0,11,5.5f,7,"AF5353",Ink,3.5f);
            else if(mood==Mood.Sad) Arc(Ink,3.9f,-9,12,-3,4,4,4,9,12);
            else {
                if(gape>1) {
                    E(0,8+gape,8+gape*.25f,gape+3,"924044",Ink,3.5f);
                    E(0,8+gape*1.5f,5+gape*.18f,gape*.54f,"FF968C");
                }
                if(mood==Mood.Lick && v>.2f){
                    float d=7+6*Sin(t*33);
                    E(-4,7+d,7,d+4,"FF908C",Ink,2.6f);
                }
                var smile=At(0,0,0,1+chew*.24f,1);
                if(friend==Companion.Cat)
                    Shape("M -16 4 C -13 13 -4 13 0 4 C 4 13 13 13 16 4",White,Ink,3.9f);
                else if(gape<=1){
                    float span=friend==Companion.Whale?24:12;
                    Arc(Ink,4,-span,4,-span*.6f,15,span*.6f,15,span,4);
                }
                End(smile);
            }
            if(friend==Companion.Cat){
                Shape("M -6 -5 C -6 -9 6 -9 6 -5 C 6 -2 2 2 0 2 C -3 2 -6 -3 -6 -5 Z","F58E78",Ink,2.9f);
                E(-2,-5,1.8f,1.1f,"FFE3CB");
            }
            End(mouth);End(features);
            if(mood==Mood.Sleep)SleepingBubble(1,25,time);
        }
        public void Portrait(Graphics canvas,int size) {
            FaceInputs(null,0,0);g=canvas;Prepare(g);
            var state=At(size*.5f,size*.55f,0,size/284f,size/284f);
            Face(Mood.Idle,0,0,0,0,0,0,0,0);
            End(state);
        }
    }
}
