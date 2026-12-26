using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace Tuanli {
    internal partial class CatArt {
        bool square;
        const string Lemon="FFF470",Rim="623C24";
        void PortraitFeatures(Brain b,float gx,float gy,float tired,float v){
            // Keep the supplied face in its original aspect ratio. Artwork landmarks use 1500px coordinates.
            float time=(float)b.Time;
            var f=At(-125,-155,0,1f/6,1f/6);
            g.DrawImage(b.Picture,new Rectangle(0,0,1500,1500));
            float shut=Math.Max(fx.Lid,Math.Max(tired,(float)b.Blink));
            if(b.State==Mood.Pet||b.State==Mood.Happy||b.State==Mood.Yawn||b.State==Mood.Sleep)shut=Math.Max(shut,v);
            for(int i=-1;i<=1;i+=2){
                float lid=b.State==Mood.Five&&i==b.PawSide?Math.Max(v,shut):shut;
                float x=i<0?552:966,y=652;
                var clip=g.Save();
                using(var mask=new GraphicsPath()){
                    mask.AddEllipse(x-199,y-195,398,390);
                    g.SetClip(mask,CombineMode.Intersect);
                }
                using(var outside=new GraphicsPath()){
                    outside.AddEllipse(676,716,151,201);
                    outside.AddEllipse(170,689,284,250);
                    outside.AddEllipse(1046,700,272,278);
                    g.SetClip(outside,CombineMode.Exclude);
                }
                if(Math.Abs(gx)+Math.Abs(gy)>.03f){
                    E(x,y,204,198,"FFFDFB");
                    float ix=i<0?558:958,iy=620;
                    var iris=At(29*gx,24*gy+14);
                    using(var disk=new GraphicsPath()){
                        disk.AddEllipse(ix-175,iy-174,350,348);
                        g.SetClip(disk,CombineMode.Intersect);
                    }
                    g.DrawImage(b.Picture,new Rectangle(0,0,1500,1500));
                    End(iris);
                }
                Glints(x+gx*29,y-30+gy*24,8);
                if(lid>.015f){
                    float h=y-221+210*lid;
                    float curve=(b.Sleeping?92:-80)*lid;
                    using(var top=new GraphicsPath()){
                        top.AddBezier(x-209,h,x-103,h+curve,x+104,h+curve,x+209,h);
                        top.AddLine(x+209,h,x+209,400);top.AddLine(x+209,400,x-209,400);
                        top.CloseFigure();g.FillPath(B("FFEE63"),top);
                    }
                    if(lid>.72f){
                        float baseY=871-240*(lid-.72f)/.28f;
                        using(var low=new GraphicsPath()){
                            low.AddBezier(x-210,baseY,x-103,baseY+curve,x+104,baseY+curve,x+210,baseY);
                            low.AddLine(x+210,baseY,x+210,870);low.AddLine(x+210,870,x-210,870);
                            low.CloseFigure();g.FillPath(B("FFF491"),low);
                        }
                    }
                    Arc("33201A",24,x-207,h,x-103,h+curve,x+104,h+curve,x+207,h);
                }
                End(clip);
                Droplet(x+i*87,828+beat*9,fx.Tear*4);
            }
            if(speaking&&lips>.04f){
                var inside=g.Save();
                g.SetClip(PathOf("M 481 947 C 635 1005 881 1005 1020 944 C 979 1228 551 1228 481 947 Z"),CombineMode.Intersect);
                E(751,972,259,27+lips*170,"532126","2F1E20",10);
                E(751,1073+lips*54,136,lips*31,"FA8D84");
                Shape("M 615 990 L 613 1100 L 730 1103 L 730 997 L 765 997 L 765 1103 L 882 1100 L 882 990 Z","FFFFFF","241C1C",10);
                End(inside);
            }
            End(f);
        }

        // The one-piece silhouette runs from the top of the sponge down to the trouser hem.
        const string Outline="M -101 -119 C -101 -127 -97 -131 -89 -131 L 89 -131 C 97 -131 101 -127 101 -119 L 101 115 C 101 124 97 128 88 128 L -88 128 C -97 128 -101 124 -101 115 Z";
        struct Pose {
            internal float X,Y,Angle,Width,Height;
            internal PointF AtPoint(float x,float y){
                double a=Angle*Math.PI/180;
                float cos=(float)Math.Cos(a),sin=(float)Math.Sin(a);
                return new PointF(X+x*Width*cos-y*Height*sin,Y+x*Width*sin+y*Height*cos);
            }
        }
        const float ShoulderX=109, ShoulderY=60;
        void PortraitBody(Brain b,Pose pose,float gx,float gy,float tired,float v,bool walking=false){
            joined=new JoinedRig(pose,false);
            var body=At(pose.X,pose.Y,pose.Angle,pose.Width,pose.Height);
            if(!walking)for(int i=-1;i<=1;i+=2){
                var side=At(0,0,0,i,1);
                Shape("M 93 42 C 112 36 124 45 126 66 L 101 72 L 93 67 Z",White,Rim,4);
                End(side);
            }
            var clip=g.Save();
            g.SetClip(PathOf(Outline),CombineMode.Intersect);
            Shape(Outline,Lemon);
            PortraitFeatures(b,gx,gy,tired,v);
            // Clothing bands share the same left and right edges as the sponge.
            Box(-105,65,210,67,1,White);
            Box(-105,99,210,33,1,"AE6B42");
            Box(-105,120,210,11,1,"915331");
            Line(Rim,3.7f,-102,65,102,65);Line(Rim,3.7f,-102,99,102,99);
            for(int i=-1;i<=1;i+=2){
                var side=At(0,0,0,i,1);
                Shape("M 4 66 L 29 91 L 50 66 Z","FFFDF3",Rim,3.2f);
                Box(23,107,28,7,1,"38221B");Box(66,107,26,7,1,"38221B");
                End(side);
            }
            Shape("M -13 66 L 13 66 L 6 79 L 12 104 L 0 115 L -12 104 L -6 79 Z","F74A3D",Rim,3.5f);
            Line(Rim,3,-6,79,6,79);
            End(clip);
            Shape(Outline,null,Rim,4);
            if(walking){End(body);return;}
            if(festiveHat)HatAt(33,-112,8,.92f,(float)b.Time);
            else if(theme!=0){
                var pin=At(85,-111,13,.84f,.84f);Accessory(theme,3*Sin(b.Time*3));End(pin);
            }
            if(b.Sleeping)SleepingBubble(17,9,(float)b.Time);
            End(body);
        }
        void Glove(int side,float x,float y,float lift,float swell,float angle,bool raised){
            PointF elbow=joined.Shoulder(side);
            PointF bend=Bend(elbow,new PointF(x,y),side,(lift>0?43+lift*6:56));
            Arc(Rim,18,elbow.X,elbow.Y,bend.X,bend.Y,x+side*25,y+6,x,y);
            Arc(Lemon,11,elbow.X,elbow.Y,bend.X,bend.Y,x+side*25,y+6,x,y);
            SpongeHand(side,x,y,swell,angle,raised);
        }
        void SpongeHand(int side,float x,float y,float swell,float angle,bool raised){
            var hand=At(x,y,angle,side*swell,swell);
            if(raised){
                Shape("M -14 12 C -19 7 -31 -8 -26 -12 C -22 -17 -15 -11 -12 -6 L -16 -25 C -17 -34 -7 -35 -5 -26 L -2 -12 L 0 -30 C 1 -38 12 -36 11 -29 L 10 -10 L 16 -24 C 20 -32 29 -27 26 -18 L 21 4 C 18 26 -7 26 -14 12 Z",Lemon,Rim,3.6f);
                Arc("DDA549",2,-8,6,-6,0,1,-2,7,1);
            }else{
                Shape("M -22 -3 C -19 -25 17 -23 22 -6 C 32 12 20 18 12 13 C 7 20 -5 20 -11 13 C -24 20 -32 8 -22 -3 Z",Lemon,Rim,4);
                for(int i=-1;i<=1;i+=2)Line(Rim,3,i*11,13,i*10,5);
                Arc("FFFFBF",3,-13,-7,-8,-13,-4,-13,0,-13);
            }
            End(hand);
        }
        void PortraitWalk(Brain b,float step,float gx,WalkingFrame frame){
            float turn=b.Climb==0?frame.Steps.BodyTurn:0;
            var pose=new Pose{X=10*turn,Y=-85,Width=.96f-.105f*Math.Abs(turn),Height=.96f,Angle=0};
            for(int i=-1;i<=1;i+=2){
                var hip=new JoinedRig(pose,false).Hip(i);
                float x=hip.X+step*i*14,y=100-Math.Max(0,i*step)*22;
                float kneeX=hip.X+step*i*7+gx*Math.Max(0,i*step)*10;
                var limb=frame.Steps.Side(i);
                if(b.Climb==0){
                    PointF sole=frame.Place(i,48,12.5f,24,12*b.Airborne);
                    x=sole.X;y=sole.Y;
                    kneeX=(hip.X+x)*.5f+gx*(3+limb.Lift*17);
                }
                float kneeY=(hip.Y+y)*.5f;
                Line(Rim,16,hip.X,hip.Y,kneeX,kneeY,x,y);Line(Lemon,10,hip.X,hip.Y,kneeX,kneeY,x,y);
                float shin=(float)Math.Atan2(x-kneeX,y-kneeY);
                var sock=At(x,y,-57.29578f*shin);
                Line("FFFCEF",11,0,-19,0,0);Line("DD523B",3,-5,-16,5,-16);
                End(sock);
                var shoe=At(x,y,b.Climb==0?limb.Pitch-frame.Lean:0);
                E(i*5,0,22,11,"302B36",Rim,3);
                E(i*13,-5,13,10,"302B36");E(i*16,-10,5,2,"A8B2C0");
                End(shoe);
            }
            if(Math.Abs(turn)>.05f){
                // Reveal a narrow side plane behind the single head/body outline.
                var flank=At(-11*turn,pose.Y,0,pose.Width,pose.Height);
                Box(-101,-129,202,255,10,"EDBC38",Rim,4);
                Box(-101,66,202,60,6,"95522C",Rim,3);
                E(-88*turn,-89,6,9,"CC972F");
                E(-87*turn,3,7,9,"D59931");
                End(flank);
            }
            PortraitBody(b,pose,gx*1.33f,0,0,0);
            for(int i=-1;i<=1;i+=2){
                PointF target=pose.AtPoint(i*(119+7*step),125+step*i*21);
                bool grip=b.Climb==i;
                var hand=frame.Steps.Side(i);
                if(b.Climb==0)target=pose.AtPoint(i*118+hand.ArmX*33-turn*22,136-36*hand.ArmUp);
                if(grip)target=pose.AtPoint(i*113,62+step*i*30);
                target.Y-=62*b.Airborne;
                Glove(i,target.X,target.Y,grip?1:b.Airborne,.83f,grip?i*22:i*52-(b.Climb==0?hand.Wrist*19:0),grip||b.Airborne>.55f);
            }
        }
    }
}
