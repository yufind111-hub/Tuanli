using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli
{
    internal partial class CatArt
    {
        Companion friend;
        const string Sea="529FD9",Foam="DFF9FF",Gold="FFBE34",Cocoa="754231";

        // Panel thumbnails share the actual head art and the chosen accessory.
        public void Profile(Graphics target,Companion who,int style,float x,float y,float size){
            FaceInputs(null,0,0);g=target;Prepare(g);friend=who;theme=style;festival=Festival.None;
            if(friend==Companion.Whale&&SeaArt.Ready){SeaProfile(x,y,size);return;}
            var frame=At(x,y+size*.065f,0,size/278,size/278);
            Face(Mood.Idle,0,0,0,0,0,0,0,0);
            End(frame);
        }

        void BeeHead(float time,float fold,float tired){
            for(int i=-1;i<=1;i+=2){
                var stalk=At(i*32,-65,i*(fold+6*Sin(time*3+i)+16*tired),i,1);
                Arc(Ink,7,0,5,-3,-20,4,-37,22,-42);
                E(23,-42,11,10,Cocoa,Ink,4);
                E(20,-46,4,2.5f,"FFDD8D");End(stalk);
            }
            const string hood="M -112 0 C -112 -58 -63 -83 0 -83 C 63 -83 112 -57 112 0 C 116 67 70 85 0 85 C -73 85 -117 61 -112 0 Z";
            Shade(hood,"FFDE59","FFA329",-86,86);
            var clip=g.Save();g.SetClip(PathOf(hood),CombineMode.Intersect);
            for(int i=-1;i<=1;i+=2){
                var side=At(0,0,0,i,1);
                Shape("M 23 -88 C 25 -53 63 -35 82 -24 L 111 8 L 121 -23 C 92 -36 57 -63 57 -88 Z",Cocoa);
                Arc("A36437",4,34,-79,46,-56,62,-46,77,-37);
                End(side);
            }
            End(clip);
            Shape(hood,null,Ink,5.4f);
            const string face="M 0 -23 C -48 -66 -99 -23 -98 16 C -99 56 -60 74 0 74 C 60 74 99 56 98 16 C 99 -23 48 -66 0 -23 Z";
            Shade(face,"FFF9D6","FFE8AC",-50,76);
            Shape(face,null,"BB6933",3);
            Arc("FFEE97",4,-20,-72,-10,-75,2,-75,13,-73);
            for(int i=-1;i<=1;i+=2){
                E(i*50,-21,9,3.6f,"DC8D3F");
                E(i*82,15,3,3,"F59846");E(i*87,9,2.4f,2.4f,"F59846");
            }
        }

        void Wings(float time,float tired,float twitch,float hurry,float lift){
            float beat=Sin(time*10)*(1-tired);
            float fan=beat*(8+7*hurry)+twitch*.52f+16*tired;
            for(int i=-1;i<=1;i+=2){
                var root=At(211+i*82,231+lift,i*fan,i,1);
                const string upper="M 0 0 C -2 -49 35 -114 74 -95 C 116 -72 69 -8 0 0 Z";
                const string lower="M -1 2 C 22 -37 91 -35 87 2 C 83 38 33 38 -1 2 Z";
                Shade(lower,"FFFEEC","95DCD7",-28,36);Shape(lower,null,Ink,5);
                Arc("68BCB9",3,10,1,33,0,46,15,61,5);
                Shade(upper,"FCFFFF","A8EEEA",-101,5);Shape(upper,null,Ink,5);
                Arc("83C9C8",3,6,-7,34,-24,42,-47,57,-66);
                Arc("83C9C8",3,34,-34,49,-39,56,-41,68,-51);
                Arc("FFFFFF",6,34,-73,40,-84,53,-90,63,-87);
                Star(64,-68,.54f,"FFF7B1");
                End(root);
            }
        }

        void WhaleHead(float time,float fold,float tired){
            const string head="M -121 3 C -119 -61 -71 -83 0 -83 C 69 -83 120 -52 121 3 C 126 64 69 85 0 85 C -69 85 -127 64 -121 3 Z";
            Shade(head,"80E1F5","508DE2",-85,85);
            var clip=g.Save();g.SetClip(PathOf(head),CombineMode.Intersect);
            Shape("M -127 28 C -73 64 -43 13 0 15 C 41 13 76 66 128 27 L 131 93 L -130 93 Z",Foam);
            Shape("M -122 35 C -68 88 74 91 128 34 L 125 89 L -122 89 Z","ACDFEF");
            for(int i=-1;i<=1;i+=2){
                var side=At(0,0,0,i,1);
                E(93,-16,7,5,"B2F6FD");E(82,-26,4,3.4f,"B2F6FD");E(103,-7,3,3,"B2F6FD");
                Arc("91CDE0",2.4f,9,61,10,69,10,73,8,78);
                Arc("91CDE0",2.4f,26,60,27,68,28,72,26,77);
                End(side);
            }
            End(clip);Shape(head,null,Ink,5.4f);
            Arc("C4F9FF",6,-94,-36,-81,-54,-60,-62,-42,-65);
            E(-102,-24,4,4,"C4F9FF");
            E(0,-77,14,4,"3A80B7");
            float jet=(.77f+.17f*Sin(time*4)+.16f*fold/29)*(1-.74f*tired);
            var spray=At(0,-77,6*Sin(time*3),.93f,jet);
            Shape("M -6 1 C -6 -24 -22 -11 -30 -18 C -48 -37 -14 -48 0 -25 C 13 -54 45 -37 32 -21 C 26 -13 9 -25 6 1 Z","8FEAEC",Ink,3.6f);
            Arc(White,3,-30,-27,-29,-33,-23,-33,-19,-31);
            Arc(White,3,14,-29,20,-36,25,-33,26,-31);
            End(spray);
            if(tired<.5f)for(int i=-1;i<=1;i+=2){
                float q=(time*1.28f+(i+1)*.23f)%1;
                float r=5*Env(q);
                if(r>.4f){
                    float x=i*(31+18*q),y=-76-jet*24-12*Sin(3.14*q)+18*q;
                    E(x,y,r,r*1.17f,"93EDFF",Ink,2.2f);E(x-1,y-2,r*.35f,r*.35f,White);
                }
            }
        }

        void Flukes(float time,float tired,float twitch){
            var root=At(105,269,Math.Max(-9,7*Sin(time*2.5f)*(1-tired)+twitch*.68f));
            const string tail="M 30 -7 C -16 -10 -23 -30 -23 -51 C -8 -54 4 -75 -2 -98 C -24 -96 -43 -86 -47 -66 C -54 -80 -74 -82 -88 -76 C -85 -55 -77 -42 -56 -39 C -57 -5 -29 25 20 21 Z";
            Shade(tail,"75DBF1","558CDA",-101,27);
            Shape(tail,null,Ink,5);
            Arc("BDF4FC",4,-76,-69,-68,-68,-60,-64,-57,-59);
            Arc("BDF4FC",4,-32,-76,-28,-80,-20,-85,-12,-86);
            Arc("A7E3FF",4,-47,-29,-44,-10,-30,3,-13,5);
            End(root);
        }

        void FriendBody(float sway){
            bool bee=friend==Companion.Bee;
            E(0,-28,107,57,bee?Gold:Sea,Ink,5);
            if(bee)Arc(Cocoa,13,-98,-40,-77,-8,68,-7,100,-40);
            else E(0,-10,62,39,Foam);
            Shape("M -76 -53 L 77 -53 C 63 2 -53 3 -76 -53 Z",Accent,Ink,4);
            var pendant=At(sway,-21,-sway*2,.74f,.74f);
            if(bee){
                Shape("M -16 -9 L 0 -18 L 16 -9 L 16 9 L 0 18 L -16 9 Z","FFCF57",Ink,4);
                Heart(0,0,.62f,0);
            }else Star(0,0,1.25f,"FFF098");
            End(pendant);
        }

        void Flipper(int side,float x,float y,float lift,float swell,float angle,bool pads){
            bool bee=friend==Companion.Bee;
            float sx=side<0?120:295;
            float bend=256-lift*34;
            Arc(Ink,44,sx,232,sx+9*side,244,x,bend,x,y-6);
            Arc(bee?Cocoa:Sea,35,sx,232,sx+9*side,244,x,bend,x,y-6);
            var hand=At(x,y,angle+(pads?0:side*10),side*swell,swell);
            if(bee){
                E(0,0,24,21,Cocoa,Ink,4.4f);
                Arc("BA8050",3.5f,-15,-8,-12,-14,0,-16,5,-14);
                if(pads)Heart(0,1,.92f,0);
            }else{
                const string fin="M -21 -8 C -18 -24 12 -28 24 -3 C 37 24 18 25 -4 17 C -17 12 -24 4 -21 -8 Z";
                Shade(fin,"86DAFA","548FDB",-24,24);Shape(fin,null,Ink,4.5f);
                Arc("A3E8FB",3,-12,-9,-5,-17,7,-12,12,-7);
                if(pads)Star(0,0,.93f,"FFF593");
            }
            End(hand);
        }

        void Honey(){
            Box(-20,-13,40,31,9,"F69529",Ink,4);
            Box(-22,-18,44,10,4,"FFE394",Ink,3.2f);
            Shape("M -18 -7 L 19 -7 L 19 3 C 17 12 9 10 9 2 C 8 -5 0 -4 -2 1 C -5 8 -12 6 -12 0 L -18 0 Z","FFDC58");
            E(-9,7,4,2.6f,"FFE99F");
        }
    }
}
