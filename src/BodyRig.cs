using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli {
    internal partial class CatArt {
        // Both one-piece costumes share a single rigid trunk. All sockets, including
        // the mouth, are evaluated in the same space before solving the limbs.
        struct JoinedRig {
            internal Pose Body;
            readonly float shoulderX,shoulderY,hipX,hipY;
            internal JoinedRig(Pose pose,bool round){
                Body=pose;
                shoulderX=round?258:109;shoulderY=round?121:69;
                hipX=round?74:47;hipY=round?350:121;
            }
            internal PointF Shoulder(int side){return Body.AtPoint(side*shoulderX,shoulderY);}
            internal PointF Hip(int side){return Body.AtPoint(side*hipX,hipY);}
            internal PointF Mouth(bool round){return Body.AtPoint(round?26:10,round?58:13);}
        }
        JoinedRig joined;
        // Two equal links with an outward elbow pole. Limit the bend at close
        // range so that a raised hand cannot pull the sleeve across the face.
        static PointF Bend(PointF a,PointF b,int side,float length){
            float x=b.X-a.X,y=b.Y-a.Y,d=(float)Math.Sqrt(x*x+y*y);
            float bow=(float)Math.Sqrt(Math.Max(0,length*length-.25f*d*d));
            float k=Math.Min(.80f*length,bow)/Math.Max(1,d);
            return new PointF((a.X+b.X)*.5f+side*Math.Abs(y)*k,(a.Y+b.Y)*.5f-side*x*k);
        }

        // Draw in the direction of travel. Fore and hind limbs keep separate
        // upper contours, but share a planted sole and a rolling toe.
        // Track the shoulder blade as the planted paw moves under the chest.
        // The bib and the near leg meet on the same curve, in stage coordinates.
        struct ForeShoulder {
            internal float Back,Front,Y,Elbow,Height;
            internal ForeShoulder(float chest,float paw,float lift,float sole){
                float reach=Math.Max(-1,Math.Min(1,(paw-62)/25));
                Back=24+reach*8-3*lift;
                Front=79+reach*7+2*lift;
                Y=chest+18-5*lift+2*reach;
                Elbow=reach*5-6*lift;
                Height=sole-Y;
            }
        }
        static PointF Between(PointF a,PointF b,float t){
            return new PointF(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);
        }
        // Split the wrist-to-shoulder cubic before the fur changes color. This
        // keeps a rounded line end at the elbow while the silhouette continues.
        static void ForeEdge(GraphicsPath ink,PointF p,PointF q,PointF r,PointF s){
            const float t=.82f;
            PointF a=Between(p,q,t),b=Between(q,r,t),c=Between(r,s,t);
            PointF d=Between(a,b,t),e=Between(b,c,t);
            ink.AddBezier(p,a,d,Between(d,e,t));
        }
        void WalkingLeg(bool front,bool near,float root,float x,float sole,float lift,float pitch,ForeShoulder shoulder){
            float side=front?1:-1;
            float a=front?(near?shoulder.Back:52):(near?-106:-72);
            float b=front?(near?shoulder.Front:101):(near?-34:-16);
            if(front&&near)root=shoulder.Y;
            float toe=x+21,heel=x-17;
            float roll=pitch*.27f;
            float ankle=x-5+pitch*.16f;
            float stride=x-(a+b)*.5f;
            float bend=front?-5-lift*7:5+lift*9;
            float h=sole-root;
            float shin=ankle+(front?1:-5)-stride*.16f;
            float left=a+stride*.34f+bend,right=b+stride*.39f+bend;
            float wrist=sole-29;
            if(front&&near){
                left=a-3+shoulder.Elbow;
                right=b+shoulder.Elbow;
            }
            using(var limb=new GraphicsPath()){
                float back=ankle-13;
                if(front){
                    limb.AddBezier(a,root,left,root+h*.36f,shin-16,wrist-14,back,wrist+3);
                }else{
                    // One rounded hock. The tangent at the sock follows the pastern.
                    limb.AddBezier(a,root,a,root+h*.42f,shin-24,wrist-19,back,wrist+3);
                }
                float tY=sole-3+roll;
                limb.AddBezier(back,wrist+3,back+2,sole-16,heel-5,sole-5-roll,heel+4,sole-2-roll);
                limb.AddBezier(heel+4,sole-2-roll,heel+10,sole+1-roll,toe-10,sole+1+roll,toe-4,tY);
                limb.AddBezier(toe-4,tY,toe+3,tY-4,toe,tY-13,toe-5,tY-17);
                limb.AddBezier(toe-5,tY-17,ankle+16,sole-24+roll,ankle+14,wrist+3,ankle+14,wrist);
                PointF from=new PointF(ankle+14,wrist),q=new PointF(shin+16,wrist-14);
                PointF r=new PointF(right+(front?0:8),root+h*.35f),endPoint=new PointF(b,root);
                using(var ink=front&&near?(GraphicsPath)limb.Clone():null){
                    if(ink!=null)ForeEdge(ink,from,q,r,endPoint);
                    limb.AddBezier(from,q,r,endPoint);
                    // Fill across the shoulder without stroking a seam there.
                    g.FillPath(B(near?Orange:"E58843"),limb);
                    var inside=g.Save();g.SetClip(limb,CombineMode.Intersect);
                    if(near){
                        var stripes=At((a+b)*.5f+stride*.19f,root+18,-stride*.43f,side,1);
                        Shape("M -42 -7 C -23 -6 -15 -5 -7 2 C -14 8 -31 3 -42 2 Z","E77C34");
                        Shape("M -46 5 C -26 6 -17 10 -13 15 C -17 19 -29 16 -44 13 Z","EB8037");
                        End(stripes);
                    }
                    var sock=At(ankle,sole,0,1,1);
                    Shape("M -63 8 L -63 -37 C -30 -37 -26 -29 -11 -31 C 2 -35 7 -29 20 -34 L 63 -45 L 63 8 Z",near?White:"F9DCC3");
                    End(sock);End(inside);
                    using(var line=P(Ink,4.1f))g.DrawPath(line,ink??limb);
                }
                for(int j=0;j<2;j++){
                    float t=x+5+j*8;
                    float end=sole-1+roll*(.24f+.42f*j);
                    Arc(Ink,2.2f,t-2,end,t-2,end-4,t-1,end-6,t+1,end-8);
                }
            }
        }
        void WalkingTail(float time,float rump,float sway,float tuck){
            float flick=Sin(time*3.1-.65f)*5+3*sway;
            var pivot=At(-85,rump+3,4+flick,.94f-.17f*tuck,.94f-.34f*tuck);
            const string tail="M -6 -15 C -51 -12 -77 -44 -72 -85 C -71 -98 -64 -108 -74 -115 C -86 -124 -101 -115 -105 -99 C -120 -36 -72 25 -8 19 Z";
            Shade(tail,"FFBD62","FA903B",-121,30);
            var clip=g.Save();g.SetClip(PathOf(tail),CombineMode.Intersect);
            Arc(Stripe,11,-113,-73,-98,-66,-81,-65,-63,-72);
            Arc(Stripe,11,-108,-42,-94,-36,-78,-39,-60,-50);
            Arc(Stripe,12,-93,-6,-78,-4,-61,-17,-53,-32);
            Arc(Stripe,11,-56,23,-48,9,-40,0,-39,-20);
            Shape("M -116 -89 C -103 -97 -91 -94 -80 -90 L -82 -95 L -65 -90 L -45 -144 L -130 -144 Z",White);
            End(clip);Shape(tail,null,Ink,4.6f);End(pivot);
        }
        void WalkingTrunk(float chest,float rump,ForeShoulder shoulder){
            // Match the start of the near thigh and let the back slope into the neck.
            float tilt=(chest-rump)*.3f;
            var body=At(0,(chest+rump)*.5f,tilt);
            const string outline="M -106 10 C -107 -38 -76 -71 -30 -67 C 5 -65 17 -55 46 -68 C 80 -81 113 -64 115 -28 C 119 15 93 46 54 54 C 0 66 -85 65 -102 29 C -105 24 -106 17 -106 10 Z";
            Shape(outline,Orange);
            var inside=g.Save();g.SetClip(PathOf(outline),CombineMode.Intersect);
            Shape("M -91 22 C -48 17 0 44 47 27 L 47 77 L -100 77 Z",White);
            var bib=g.Save();
            g.RotateTransform(-tilt);
            g.TranslateTransform(shoulder.Front,shoulder.Y-(chest+rump)*.5f);
            using(var fur=new GraphicsPath()){
                // End tangent matches the upward extension of the foreleg.
                float dx=10*shoulder.Elbow/(.35f*shoulder.Height);
                fur.AddBezier(22,-49,23,-22,-dx,-10,0,0);
                fur.AddLine(0,0,-28,8);fur.AddLine(-28,8,-28,62);
                fur.AddLine(-28,62,65,69);fur.AddLine(65,69,65,-49);fur.CloseFigure();
                g.FillPath(B(White),fur);
            }
            End(bib);
            for(int n=0;n<4;n++){
                var mark=At(-70+n*24,-63,4-n*6,1,n%2==0?.86f:1);
                Shape("M -10 -12 C -11 0 -8 38 1 38 C 8 36 7 9 5 -12 Z",Stripe);
                End(mark);
            }
            Arc("7DFFE3A3",4,-94,-27,-89,-39,-84,-43,-78,-47);
            End(inside);Shape(outline,null,Ink,4.7f);
            End(body);
        }
        void CatStride(Brain b,float time,float gy,float bob,WalkCycle cycle){
            float dir=cycle.BodyTurn==0?cycle.Heading:Math.Sign(cycle.BodyTurn);
            if(dir==0)dir=1;
            float sway=cycle.Sway,rest=b.Rest;
            float curl=Math.Min(1,3.4f*Math.Abs(Sin(b.Roll*Math.PI/360)));
            float tuck=Math.Max(curl,b.Airborne*.75f);
            float chest=231-bob*.50f+2.6f*sway+rest*16;
            float rump=236-bob*.46f-2.6f*sway+rest*14;
            // At a direction change turn through a compact front pose. Do not
            // invert the head and tail across the full width at the zero crossing.
            float yaw=cycle.Weight>.01f?Curve(Math.Abs(cycle.BodyTurn)/cycle.Weight):1;
            float width=.74f+.26f*yaw;
            var mirror=At(215,0,0,dir,1);
            var spine=At(0,0,0,width,1);
            if(yaw>.015f){
                var tailTurn=At(-85,rump+3,0,yaw,.28f+.72f*yaw);
                g.TranslateTransform(85,-rump-3);
                WalkingTail(time,rump,sway,tuck);
                End(tailTurn);
            }
            var leading=cycle.Paw(1);
            float foreX=62+leading.X*dir-15*tuck,foreY=344-21*leading.Lift-32*tuck;
            var shoulder=new ForeShoulder(chest,foreX,leading.Lift,foreY);
            for(int layer=0;layer<2;layer++){
                bool near=layer==1;
                if(near)WalkingTrunk(chest,rump,shoulder);
                for(int pair=0;pair<2;pair++){
                    bool front=pair==0;
                    var foot=cycle.Paw(pair*2+layer);
                    float root=front?chest+20:rump+9;
                    float x=front&&near?foreX:(front?82:near?-81:-42)+foot.X*dir+(front?-15:17)*tuck;
                    float sole=front&&near?foreY:(near?344:336)-21*foot.Lift-32*tuck;
                    WalkingLeg(front,near,root,x,sole,foot.Lift,foot.Pitch*dir,shoulder);
                }
            }
            End(spine);
            var collar=At(80*yaw,chest-23,-3*yaw+1.5f*sway);
            Shape("M -39 -13 C -13 -3 20 -4 40 -11 L 36 4 C 20 19 -16 22 -35 7 Z",Accent,Ink,4);
            Arc(LightAccent,2,-27,1,-12,7,17,8,33,-1);
            var bell=At(17*yaw,23,-7*sway,.68f,.68f);Accessory(0,0);End(bell);End(collar);
            float turn=Math.Abs(cycle.BodyTurn);
            var head=At((87+5*turn-16*tuck)*yaw,chest-88+8*rest+10*tuck,1.6f*sway-2*yaw+5*rest,.755f,.79f);
            Face(b.State,turn*1.35f,gy,Math.Max((float)b.Blink,rest),0,0,time,0,rest);
            End(head);End(mirror);
        }
    }
}
