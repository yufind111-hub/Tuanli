using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace Tuanli
{
    internal partial class CatArt
    {
        void Tail(float time,float tired,float twitch){
            var a=At(106,271);
            float swing=(8+6*Sin(time*.43f))*Sin(time*1.89f)*(1-tired);
            var b=At(-18,-6,Math.Max(-14,swing-9*tired+twitch));
            const string tail="M 11 28 C -44 27 -79 -5 -69 -54 C -63 -79 -26 -72 -30 -50 C -36 -21 -6 -10 21 -10 Z";
            Shade(tail,"FFB458","F48E35",-80,30);
            var clip=g.Save();g.SetClip(PathOf(tail),CombineMode.Intersect);
            Arc(Stripe,11,-73,-20,-61,-30,-48,-34,-29,-32);
            Arc(Stripe,11,-54,6,-50,-9,-31,-18,-25,-18);
            Shape("M -75 -44 C -63 -56 -43 -40 -20 -43 L -12 -89 L -96 -88 Z",White);
            End(clip);Shape(tail,null,Ink,5); End(b);End(a);
        }
        void Body(float breath,float bounce,float sway) {
            var a=At(210,272+bounce,0,1,1+breath*.025f);
            if(friend!=Companion.Cat){FriendBody(sway);End(a);return;}
            const string body="M -106 11 C -129 8 -125 -53 -82 -82 L 81 -92 C 117 -66 138 0 103 12 Z";
            Shade(body,"FFB555","F98A36",-95,20);Shape(body,null,Ink,5);
            E(0,-11,65,42,White);
            Shape("M -74 -51 L 70 -51 C 65 5 -44 4 -74 -51 Z",Accent,Ink,4);
            Arc(LightAccent,3,-39,-31,-17,-19,18,-15,42,-32);
            var bell=At(sway,-21,-sway*2,.71f,.71f);
            Accessory(0,0);End(bell);
            End(a);
        }
        void Keyboard(Brain b){
            const string board="M 82 261 L 299 261 C 306 261 309 263 311 270 L 326 326 C 329 335 326 346 316 346 L 62 346 C 52 346 48 338 51 328 L 69 271 C 71 264 75 261 82 261 Z";
            Shade(board,Accent,DarkAccent,260,347);
            Shape("M 52 331 L 70 270 L 304 265 L 323 330 C 322 335 317 336 310 336 L 65 336 C 58 336 56 335 52 331 Z",LightAccent);
            Shape(board,null,Ink,5.4f);
            int leftColumn=b.LeftKey;
            int rightColumn=5+b.RightKey;
            for(int j=0;j<4;j++){
                float u=22.55f+j*.79f;
                for(int i=0;i<10;i++) {
                    int len=(j==3&&i==2)?5:1;
                    float x=189+(i-5)*u;
                    float y=267+j*16;
                    bool down=(j==1&&((b.LeftTap>.35 && i==leftColumn)||(b.RightTap>.35&&i==rightColumn)));
                    string col=down?"FF9186":(j==0&&i==0||j==3&&i==9)?"FFA782":
                        (j>0&&(i==0||i==9||j==3&&(i==1||i==8)))?Accent:len>1?"FFDA77":White;
                    float w=u*len-2;
                    Box(x,y+1,w,14,4,"A07D65","70483B",1.65f);
                    Box(x,y+(down?3:0),w,11,3.8f,col,"674638",1.6f);
                    if(i%3==0&&len==1)Line("70FFFFFF",1.5f,x+4,y+3,x+8,y+3);
                    if(len>1){Line("E79E50",2,x+w/2-11,y+6,x+w/2+11,y+6);i+=len-1;}
                }
            }
            Line(LightAccent,2.5f,69,340,116,340);
            E(311,340,2.5f,2,"FFFBA9");
        }
        void MouseDevice(float x,float y,float press) {
            Arc(Ink,6,x,y-17,x-4,236,300,309,303,270);
            Arc("9E7060",2,x,y-17,x-4,236,300,309,303,270);
            var m=At(x,y+press*2,10,1,1-press*.07f);
            E(0,3,28,33,DarkAccent,Ink,4.7f);
            const string top="M -27 2 C -27 -21 -16 -33 0 -33 C 17 -33 27 -20 27 2 C 27 38 -27 38 -27 2 Z";
            Shade(top,"FFFDF6","FFE2C5",-35,39); Shape(top,null,Ink,4);
            Arc(Ink,2.8f,-25,-6,-13,-11,11,-11,25,-6);
            Line(Ink,2.7f,0,-30,0,-11);
            Box(-4,-26,8,14,4,press>.1?"F58C5C":Accent,Ink,2);
            E(0,11,6,4,"E39C6D");
            for(int j=-1;j<=1;j++)E(j*6,4+j*j*2,2,2.3f,"E39C6D");
            End(m);
        }
        void Paw(int side,float x,float y,float lift,float swell,float angle,bool pads){
            if(bobPair!=null){if(!cheering)BobArm(side,x,y,lift,swell,angle,pads);return;}
            if(square){Glove(side,x,y,lift,swell,angle,pads);return;}
            if(friend!=Companion.Cat){Flipper(side,x,y,lift,swell,angle,pads);return;}
            float shoulder=side<0?118:293;
            float a=shoulder-11*side,c=shoulder+8*side;
            float bend=261-lift*34;
            Arc(Ink,54,shoulder,233,c,248,a,bend,x,y-9);
            Arc(Orange,45,shoulder,233,c,248,a,bend,x,y-9);
            Arc("88FFDD89",5,shoulder+side*15,238,c+side*12,248,a+side*15,bend,x+side*13,y-9);
            var s=At(x,y,angle,swell,swell);
            if(pads) {
                Shape("M -25 10 C -35 2 -31 -12 -21 -12 C -24 -26 -10 -30 -4 -22 C 1 -39 18 -31 17 -18 C 31 -22 35 -5 27 3 C 30 30 -15 35 -25 10 Z",White,Ink,4.4f);
                E(2,6,14,11,"FC9A94"); E(-13,-12,5,6,"FC9A94");E(6,-18,5,6,"FC9A94");E(19,-6,4,5,"FC9A94");
                E(-3,1,4,2,"FFD2C0");E(-14,-14,2,1.6f,White);E(5,-20,2,1.6f,White);
            }else{
                Shape("M -24 -9 C -22 -25 20 -24 23 -9 C 34 8 22 19 12 16 C 6 22 -6 22 -11 16 C -24 19 -34 7 -24 -9 Z",White,Ink,4.4f);
                Shape("M -25 1 C -18 14 16 16 25 1 C 26 13 18 16 11 14 C 1 21 -6 17 -11 14 C -20 15 -24 10 -25 1 Z",Milk);
                Arc(Ink,3.2f,-10,15,-13,11,-12,6,-10,5);Arc(Ink,3.2f,11,15,9,11,9,7,12,5);
            }
            End(s);
        }
        void Fish(float x,float y,float rot,float scale){
            if(scale<.05f)return;
            var a=At(x,y,rot,scale,scale);
            if(friend==Companion.Bee){Honey();End(a);return;}
            Shape("M 12 -1 L 37 -17 L 34 0 L 37 16 Z","56B7AA",Ink,4);
            E(-4,0,26,16,"85DACA",Ink,4);
            Arc("D1F7DC",3,-21,6,-11,12,0,11,5,10);E(-17,-2,3,3,Ink);
            for(int i=0;i<3;i++)Line(Teal,2.9f,-5+i*7,-6,-2+i*7,3);
            End(a);
        }
    }
}
