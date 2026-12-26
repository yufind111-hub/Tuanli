using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli {
    // The two photos share one character and one saved care history.
    internal sealed class BobPair : IDisposable, IBobPortrait {
        internal readonly Bitmap Happy;
        internal BobPair(Bitmap happy){Happy=happy;}
        public void Dispose(){Happy.Dispose();}
    }
    internal partial class CatArt {
        BobPair bobPair;
        bool cheering;
        // Source coordinates place the spine at x=322 and the pivot at y=320.
        void BobDesk(Brain b,float x,float y,float angle,float size,float squash,float gx,float gy,float tired,float v){
            float tilt=angle*.69f;
            float cy=154+(y-157)*.62f;
            float sy=.405f*(size-squash-.102f*tired),sx=.405f*(size+squash);
            float lean=Sin(tilt*Math.PI/180);
            float cx=211+(x-211)*.65f+100*lean;
            cy=Math.Max(cy,sy*321+Math.Abs(lean)*78+7);
            if(cheering){
                // Second pose is already leaning and has both hands in view.
                float t=b.HolidayJoy?b.OpenAge/2.3f:(float)b.Progress;
                if(b.HolidayJoy)v=Env(t);
                float bounce=Math.Abs(Sin(2*Math.PI*t))*v;
                float z=.271f+.014f*bounce;
                var cheer=At(cx,161-10*bounce,3+3*Sin(t*12),z,z);
                g.DrawImage(bobPair.Happy,new Rectangle(-589,-920,1188,1417));
                if(festiveHat)HatAt(48,-391,-10,3.3f,(float)b.Time);
                else if(theme!=0){
                    var pin=At(188,-410,11,2.4f,2.4f);Accessory(theme,3*Sin(t*12));End(pin);
                }
                End(cheer);
                for(int s=-1;s<=1;s+=2)Star(cx+s*(153+13*bounce),85+17*s*Sin(13*t),.9f*v+.02f,"FFE267");
                return;
            }
            joined=new JoinedRig(new Pose{X=cx,Y=cy,Angle=tilt,Width=sx,Height=sy},true);
            var body=At(cx,cy,tilt,sx,sy);
            g.TranslateTransform(-322,-320);
            BobSuit(b);
            BobEyes(b,gx,gy,tired,v);
            BobPin(b);
            if(b.Sleeping){var puff=At(380,378,0,2,2);SleepingBubble(0,0,(float)b.Time);End(puff);}
            End(body);
        }
        void BobSuit(Brain b){
            // Place a single continuous pair of straps over both the photograph and bib.
            const string suit="M 39 343 L 606 343 C 638 577 608 726 325 724 C 50 724 11 577 39 343 Z";
            const string bib="M 135 440 C 254 446 392 446 511 440 L 516 563 C 530 577 573 577 626 558 L 620 728 L 22 728 L 20 558 C 73 577 116 577 130 563 Z";
            var clip=g.Save();
            g.SetClip(PathOf(suit),CombineMode.Intersect);
            using(var light=new LinearGradientBrush(new Point(20,0),new Point(635,0),ColorOf("BF7631"),ColorOf("B27426"))){
                light.InterpolationColors=new ColorBlend(5){Positions=new float[]{0,.18f,.47f,.82f,1},Colors=new[]{ColorOf("CD872F"),ColorOf("F6C442"),ColorOf("FFE46A"),ColorOf("F2BD41"),ColorOf("BC7925")}};
                g.FillPath(light,PathOf(suit));
            }
            var inset=g.Save();g.SetClip(PathOf(bib),CombineMode.Intersect);
            g.DrawImage(b.Picture,new RectangleF(9,337,630,406),new RectangleF(152*b.Picture.Width/688f,596*b.Picture.Height/827f,345*b.Picture.Width/688f,94*b.Picture.Height/827f),GraphicsUnit.Pixel);
            End(inset);
            g.SetClip(new Rectangle(0,584,660,145),CombineMode.Intersect);
            g.DrawImage(b.Picture,new Rectangle(0,0,688,827));End(clip);
            // Keep the original smile and pocket, stopping above the two baked-in fists.
            const string crop="M -2 -2 L 690 -2 L 690 365 L 604 365 C 565 365 506 414 447 444 L 434 487 L 423 509 L 421 601 L 220 601 L 218 509 L 207 487 L 196 444 C 137 414 80 365 42 365 L -2 365 Z";
            clip=g.Save();g.SetClip(PathOf(crop),CombineMode.Intersect);
            g.DrawImage(b.Picture,new Rectangle(0,0,688,827));End(clip);
            Arc("203E62",6,152,442,262,447,384,447,494,442);
            Arc("B5CAD4",3,152,451,262,456,384,456,494,451);
            for(int s=-1;s<=1;s+=2){
                var side=At(323,0,0,s,1);
                Arc("2D4966",5,191,467,187,542,175,583,272,582);
                Arc("9DADC0",3,181,470,179,531,173,590,263,592);
                // Follow the shoulder curve to a rounded tab. The button sits on the strap itself.
                const string strap="M 284 346 C 251 345 188 393 132 438 C 125 443 124 449 130 456 L 154 484 C 158 489 166 489 173 483 C 217 443 270 400 293 400 C 291 383 288 363 284 346 Z";
                var shadow=At(0,7);Shape(strap,"623F251B");End(shadow);
                using(var denim=new LinearGradientBrush(new Point(189,372),new Point(242,445),ColorOf("658EB0"),ColorOf("2C5076"))){
                    denim.InterpolationColors=new ColorBlend(4){Positions=new float[]{0,.32f,.78f,1},Colors=new[]{ColorOf("3C628B"),ColorOf("618CB2"),ColorOf("446D94"),ColorOf("284767")}};
                    g.FillPath(denim,PathOf(strap));
                }
                Shape(strap,null,"2B4867",4);
                Arc("B0C8D9",3,280,354,246,359,195,397,140,442);
                Arc("A3B5C1",3,284,392,256,396,203,442,163,479);
                E(162,456,21,21,"172636","9CB0BD",3);
                E(162,454,15,15,"26394E");E(160,450,6,5,"648397");End(side);
            }
        }
        void BobPin(Brain b){
            if(festiveHat){HatAt(342,46,7,2.28f,(float)b.Time);return;}
            if(theme==0)return;
            var pin=At(517,67,13,1.83f,1.83f);
            Accessory(theme,3*Sin(b.Time*3));End(pin);
        }
        void BobEyes(Brain b,float gx,float gy,float tired,float v){
            float shut=Math.Max(fx.Lid,Math.Max(tired,(float)b.Blink));
            if(b.Sleeping||b.State==Mood.Pet||b.State==Mood.Yawn)shut=Math.Max(shut,v);
            for(int s=-1;s<=1;s+=2){
                float x=s<0?211:437;
                float lid=b.State==Mood.Five&&s==b.PawSide?Math.Max(shut,v):shut;
                var eye=At(x,162);
                using(var border=new GraphicsPath()){
                    border.AddEllipse(-95,-94,190,188);
                    g.SetClip(border,CombineMode.Intersect);
                }
                float ix=s<0?236:411;
                if(Math.Abs(gx)+Math.Abs(gy)>.01f){
                    E(ix-x,4,40,40,"F3F2F0");
                    float px=-s*18+gx*29,py=3+gy*26;
                    var iris=At(px,py);
                    using(var disk=new GraphicsPath()){
                        disk.AddEllipse(-35,-35,70,70);g.SetClip(disk,CombineMode.Intersect);
                        g.DrawImage(b.Picture,new RectangleF(-ix,-166,688,827));
                    }
                    End(iris);
                }
                Glints(ix-x+gx*25,4+gy*24,1.9f);
                if(lid>.01f){
                    float h=-108+113*lid,curve=(b.Sleeping?34:-39)*lid;
                    using(var cover=new GraphicsPath())
                    using(var shade=new LinearGradientBrush(new Point(0,-100),new Point(0,100),ColorOf("D18B20"),ColorOf("FFE86A"))){
                        cover.AddBezier(-106,h,-42,h+curve,42,h+curve,106,h);
                        cover.AddLine(106,h,106,-116);cover.AddLine(106,-116,-106,-116);cover.CloseFigure();
                        g.FillPath(shade,cover);
                        if(lid>.66f){
                            float low=128-123*Curve((lid-.66)/.34);
                            cover.Reset();cover.AddBezier(-106,low,-42,low+curve,42,low+curve,106,low);
                            cover.AddLine(106,low,106,123);cover.AddLine(106,123,-106,123);cover.CloseFigure();
                            g.FillPath(shade,cover);
                        }
                    }
                    Arc("683F22",9,-106,h,-42,h+curve,42,h+curve,106,h);
                }
                End(eye);
                Droplet(x+s*58,258+beat*4,fx.Tear*1.4f);
                if(fx.Blush>.05f)E(x,289,49*fx.Blush,21*fx.Blush,"72FF8269");
            }
            if(speaking){
                var inside=g.Save();
                g.SetClip(PathOf("M 246 371 C 287 381 426 374 448 369 C 427 423 278 442 246 371 Z"),CombineMode.Intersect);
                E(353,448-lips*34,77,25+lips*8,"DC6F69");
                End(inside);
            }
        }
        static readonly string[] armTones={"B37628","E5A127","F4B731","FFCB3F","FFD956","FFE375"};
        void BobArm(int side,float x,float y,float lift,float swell,float angle,bool open){
            var shoulder=joined.Shoulder(side);
            var elbow=Bend(shoulder,new PointF(x,y),side,58+lift*7);
            float ex=elbow.X,ey=elbow.Y;
            for(int i=0;i<6;i++){
                float d=i==0?0:-i;
                Arc(armTones[i],27-i*3.8f,
                    shoulder.X,shoulder.Y+d,ex,ey+d,x+side*40,y+12+d,x,y+d);
            }
            BobHand(side,x,y,swell,angle,open);
        }
        void BobHand(int side,float x,float y,float swell,float angle,bool open){
            var hand=At(x,y,angle,side*swell,swell);
            E(12,1,16,16,"14151B","111014",2);
            if(open){
                const string glove="M -17 14 C -23 7 -34 -6 -29 -11 C -25 -16 -17 -12 -12 -7 L -17 -27 C -20 -40 -4 -41 -2 -29 L 2 -13 L 7 -31 C 12 -43 25 -37 22 -24 L 20 1 C 19 19 -2 25 -17 14 Z";
                Shade(glove,"56535A","121216",-41,24);Shape(glove,null,"100F12",2.5f);
                Arc("817C7C",2,-10,-27,-8,-24,-8,-21,-7,-18);
                E(0,4,10,7,"201E23");
            }else{
                const string glove="M -25 0 C -26 -22 10 -28 22 -9 C 30 8 19 18 10 13 C 6 20 -5 19 -10 14 C -20 19 -29 12 -25 0 Z";
                Shade(glove,"504D4B","0C0C12",-21,17);Shape(glove,null,"110F13",2.4f);
                for(int s=-1;s<=1;s+=2)Arc("111115",3,s*10,13,s*9,9,s*9,6,s*10,4);
                Arc("787475",2,-17,-9,-13,-14,-9,-14,-5,-14);
            }
            End(hand);
        }
        // A trouser leg spans the moving hip and the boot. Only the shoe
        // and hem move rigidly, so no straight crop edge can clear the bib.
        void BobTrouser(float x,float y,float angle,float hip){
            float a=angle*.017453293f;
            float c=(float)Math.Cos(a),s=Sin(a);
            float ankle=x+s*61,hem=y-c*61;
            float dx=43*c,dy=43*s;
            using(var cloth=new GraphicsPath())
            using(var denim=new LinearGradientBrush(new PointF(hip,634),new PointF(ankle,hem+6),ColorOf("496583"),ColorOf("19233C"))){
                cloth.AddBezier(hip-54,655,hip-54,700,ankle-dx,hem-22,ankle-dx,hem-dy);
                cloth.AddBezier(ankle-dx,hem-dy,ankle-28,hem+6,ankle+28,hem+6,ankle+dx,hem+dy);
                cloth.AddBezier(ankle+dx,hem+dy,ankle+dx,hem-22,hip+54,700,hip+54,655);
                cloth.CloseFigure();
                g.FillPath(denim,cloth);
            }
        }
        void BobWalk(Brain b,float step,float gx,WalkingFrame frame){
            // Swing legs around the hip under the one-piece torso. Keep the baked floor shadow out.
            float turn=b.Climb==0?frame.Steps.BodyTurn:0;
            float foreshorten=1-.085f*Math.Abs(turn);
            joined=new JoinedRig(new Pose{X=6.464f*turn,Y=-211+.404f*320,Width=.404f*foreshorten,Height=.404f},true);
            var body=At(0,-211,0,.404f,.404f);
            g.TranslateTransform(-322,0);
            for(int s=-1;s<=1;s+=2){
                float phase=step*s;
                float hip=s<0?271:375;
                GraphicsState leg;
                if(b.Climb==0){
                    var foot=frame.Steps.Side(s);
                    var at=frame.Place(s,21+18*frame.Weight,0,18,7*b.Airborne);
                    float x=322+at.X/.404f,y=(211+at.Y)/.404f,angle=foot.Pitch*.62f-frame.Lean;
                    BobTrouser(x,y,angle,322+joined.Hip(s).X/.404f);
                    leg=At(x,y,angle);
                    g.TranslateTransform(-hip,-822);
                    g.SetClip(new Rectangle(148,754,355,75),CombineMode.Intersect);
                }else{
                    leg=At(hip,704-25*Math.Max(0,phase),phase*16);
                    g.TranslateTransform(-hip,-704);
                }
                const string left="M 209 673 L 323 673 L 323 763 L 313 769 L 316 805 C 308 816 257 827 219 820 C 213 804 222 786 244 776 L 243 766 C 223 766 225 738 214 720 C 207 706 207 688 209 673 Z";
                const string right="M 325 673 L 440 673 C 443 695 439 713 432 724 C 422 741 423 764 401 766 L 402 775 C 422 783 434 798 429 818 C 407 826 352 820 332 807 L 334 768 L 325 761 Z";
                g.SetClip(PathOf(s<0?left:right),CombineMode.Intersect);
                g.DrawImage(b.Picture,new Rectangle(0,0,688,827));
                End(leg);
            }
            g.TranslateTransform(322+turn*16,0);
            g.ScaleTransform(foreshorten,1);g.TranslateTransform(-322,0);
            BobSuit(b);
            BobEyes(b,gx*1.18f,b.Climb==0?0:-.75f,b.Rest*.35f,0);BobPin(b);
            End(body);
            for(int s=-1;s<=1;s+=2){
                float phase=step*s;
                bool grip=s==b.Climb;
                float raise=grip?1:b.Airborne;
                float x=s*(93+phase*18+26*raise-40*b.Rest);
                float y=27-phase*15-57*raise-29*b.Rest;
                if(b.Climb==0){
                    var hand=frame.Steps.Side(s);
                    x=s*(83+26*raise-40*b.Rest)+hand.ArmX*28-11*turn;
                    y=34-31*hand.ArmUp-57*raise-29*b.Rest;
                    phase=-hand.Wrist;
                }
                BobArm(s,x,y,raise,.91f,grip?18*s:phase*17,grip||b.Airborne>.52f);
            }
        }
        void Banana(float x,float y,float z){
            if(z<.01f)return;
            var a=At(x,y,-9+24*z,z,z);
            const string fruit="M -35 -10 C -21 7 12 7 25 -13 L 28 -25 L 35 -24 L 33 -13 C 31 22 -20 34 -36 -5 Z";
            Shade(fruit,"FFF78B","FFB923",-26,22);Shape(fruit,null,"78411B",3);
            Arc("FFF7AC",3,-21,6,-6,16,15,10,23,0);Line("5F3D22",6,28,-25,34,-24);
            End(a);
        }
    }
}
