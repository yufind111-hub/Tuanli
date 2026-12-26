using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli {
    internal partial class CatArt {
        const float BaoDeskScale=.60f;
        void PaintedDesk(Brain b,bool seated,float tilt,float rise,float strength=0){
            var layers=baoWalk.Layers;
            var size=layers.Canvas;
            // Register the keyboard with the whale's desk, including its far space bar.
            const float scale=BaoDeskScale;
            var area=new RectangleF(210-size.Width*scale/2,255-layers.Board.Top*scale,size.Width*scale,size.Height*scale);
            // The live pointer track includes both tapping hands at zero reach.
            // Stay on it through release so the mouse keeps its last position.
            baoStride.Sample(baoWalk.Skeleton,size.Width,size.Height,b.Time,9,layers,b);
            // Actions such as a high five or a nap have their own arms and face.
            const int head=1<<1,figure=(1<<14)-1;
            layers.Paint(g,area,baoStride,seated?head:figure);
            if(!seated)return;
            // Use the expressive face at the pack's neck pivot for gaze, blink and speech.
            var neck=baoStride.Bone[1].Apply(baoWalk.Skeleton.At(0,size.Width,size.Height));
            var anchor=At(area.X+neck.X*scale,area.Y+neck.Y*scale+rise,tilt+baoStride.Bone[1].Angle*57.29578f,scale,scale);
            var face=At(0,-65);
            SoyHead(b.State,(float)b.Blink,(float)b.Time,strength,0,(float)b.Drowsiness);
            End(face);End(anchor);
        }
        // Keep the shared plate layout and button axes. The cap material is
        // baked once at plate resolution, before any moving hands or lights.
        Bitmap baoKeys;
        void SharedDevices(Brain b){
            if(baoKeys==null){
                var canvas=g;
                baoKeys=new Bitmap(600,230,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                try{
                    using(var board=Graphics.FromImage(baoKeys)){
                        g=board;Prepare(g);g.TranslateTransform(-272,-785);BaoKeyboard();
                    }
                }finally{g=canvas;}
            }
            var desk=At(DeskX,DeskY,0,DeskScale,DeskScale);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            E(574,996,299,17,"293C3231");
            g.DrawImage(baoKeys,272,785,600,230);
            WhaleMouseDevice(b,12*b.DeskMouseX,9*b.DeskMouseY,true);
            DeskKeyLight(true,DeskFinger(b,true),Curve(b.LeftTap));
            DeskKeyLight(false,DeskFinger(b,false),Curve(b.RightTap)*(1-Curve(b.SeaReach/.123f)));
            End(desk);
        }
        void BaoKeyboard(){
            Shade("M 320 828 C 324 806 334 800 353 800 L 781 800 C 798 800 806 811 810 829 L 860 960 C 869 990 853 1009 832 1009 L 313 1009 C 288 1009 277 988 286 961 Z","DED8D5","7F7475",795,1012);
            Shade("M 323 813 C 326 801 335 797 351 797 L 782 797 C 796 797 802 803 805 815 L 855 958 C 861 979 848 987 827 987 L 313 987 C 296 987 286 975 292 956 Z","FFF9F1","CFC7C4",795,990);
            Line("DFFFFAF4",3,310,986,837,986);
            for(int row=0;row<4;row++){
                float pitch=46+row*2;
                for(int col=0;col<10;col++){
                    if(row==0&&col>2&&col<8)continue;
                    bool space=row==0&&col==2;
                    float x=569+(col-4.5f)*pitch+(space?2.5f*pitch:0);
                    var key=At(x,814+40*row,0,(pitch*(space?6:1)-6)/42f,1+.045f*row);
                    bool accent=row==3&&col==9;
                    bool edge=col==0||col==9||row==0&&!space;
                    Box(-22,1,44,39,9,"453C2931");
                    Box(-21,0,42,36,8,accent?"9A372B":space?"B48762":edge?"888081":"B6ABA6");
                    Shade("M -21 8 C -21 2 -17 0 -12 0 L 12 0 C 18 0 21 3 21 9 L 21 19 C 21 26 17 28 12 28 L -12 28 C -18 28 -21 25 -21 19 Z",
                        accent?"FF9984":space?"FFE7BD":edge?"E5DFDF":"FFFFFF",
                        accent?"D54532":space?"F6C892":edge?"BEB6B5":"EEE7DF",-1,29);
                    End(key);
                }
            }
        }
        void BaoMouse(){
            var device=At(935,902,-7);
            E(0,4,51,55,"897778");
            using(var shape=new GraphicsPath()){
                shape.AddEllipse(-49,-58,98,109);
                using(var surface=new PathGradientBrush(shape)){
                    surface.CenterPoint=new PointF(-13,-22);
                    surface.CenterColor=ColorOf("FFFEFA");surface.SurroundColors=new[]{ColorOf("D5C7BE")};
                    g.FillPath(surface,shape);
                }
            }
            Arc("7F8E7B79",2,-46,-3,-26,5,28,5,46,-3);
            Line("95867470",2,0,4,0,49);
            Box(-8,3,16,25,7,"988C89");
            Box(-6,3,12,21,6,"EC7059");
            Arc("CCFFCCB9",2,-3,7,-3,5,2,5,3,7);
            End(device);
        }
        internal static PointF BaoPalm(Brain b,bool left){
            float r=left?0:b.SeaReach,follow=Curve((r-.36f)/.56f);
            var p=DeskPalm(r);
            float tap=Curve(left?b.LeftTap:b.RightTap)*(1-Curve(r/.123f));
            float x=left?DeskKeyX(true,0)+45:p.X+10+10*r+12*b.DeskMouseX*follow;
            float y=p.Y-11+13*r+9*b.DeskMouseY*follow;
            return new PointF(DeskX+x*DeskScale,DeskY+y*DeskScale+3*tap-1.6f*b.DeskRebound(left)*(1-follow));
        }

        // Standard human rig, calibrated to the front sweater at desk scale.
        // Work in 3D so that a wrist coming towards the viewer can overlap the
        // elbow on screen without shortening the upper arm or moving its socket.
        static class BaoBones {
            internal static readonly float Half,Drop,Upper2,Lower2;
            static BaoBones(){
                using(var rig=Rig.Template(false)){
                    PointF n=rig.At(0,252,390),a=rig.At(1,252,390),e=rig.At(2,252,390),w=rig.At(3,252,390);
                    Half=n.X-a.X;Drop=a.Y-n.Y;
                    Upper2=(e.X-a.X)*(e.X-a.X)+(e.Y-a.Y)*(e.Y-a.Y);
                    Lower2=(w.X-e.X)*(w.X-e.X)+(w.Y-e.Y)*(w.Y-e.Y);
                }
            }
        }
        PointF BaoSocket(int side){
            return baoCoat.AtPoint(side*(BaoBones.Half+2)/.87f,(BaoBones.Drop+10)/.73f);
        }
        static PointF BaoElbow(PointF a,PointF wrist,int side){
            double x=wrist.X-a.X,y=wrist.Y-a.Y,z=58;
            double d2=x*x+y*y+z*z;
            double t=(d2+BaoBones.Upper2-BaoBones.Lower2)/(2*d2);
            // Project an outward and downward elbow pole onto the bend plane.
            double dot=(1.25*side*x+.92*y-.45*z)/d2;
            double u=1.25*side-dot*x,v=.92-dot*y,w=-.45-dot*z;
            double h=Math.Sqrt(Math.Max(0,BaoBones.Upper2-t*t*d2)/(u*u+v*v+w*w));
            return new PointF(a.X+(float)(t*x+h*u),a.Y+(float)(t*y+h*v));
        }
        void BaoDeskArm(Brain b,int side,float x,float y){
            bool left=side<0;
            float r=left?0:b.SeaReach;
            var a=BaoSocket(side);
            float root=-12+18*Curve((r-.44f)/.52f);
            var wrist=new PointF(x-side*root,y-14+2*r);
            var elbow=BaoElbow(a,wrist,side);
            float cuffSize=15.6f;
            if(r<.1f||r>.85f)E(x,y+12,15,3,"21342124");
            // The standing hands point down. Here the back of each hand
            // faces the viewer and fingers flex independently over the keys.
            float key=Curve(left?b.LeftTap:b.RightTap)*(1-Curve(r/.123f));
            float outer=DeskFinger(b,left)==(left?0:1)?key:0;
            float inner=key-outer;
            if(!left){outer+=b.SeaPress(false);inner+=b.SeaPress(true);}
            var hand=At(x,y,0,-side,1);
            // A continuous curve from the cuff to the back of the hand.
            // Both ends remain covered when the palm rolls onto the mouse.
            Shade("M 7 -4 C 14 -4 19 3 18 8 C 17 12 13 12 11 8 L 7 5 Z","FFE5D7","D3846F",-5,12);
            using(var knuckles=new GraphicsPath())
            using(var skin=new LinearGradientBrush(new Point(0,-20),new Point(0,9),ColorOf("D89078"),ColorOf("FFE4D5"))){
                skin.InterpolationColors=new ColorBlend{
                    Colors=new[]{ColorOf("CD8069"),ColorOf("FFCFB9"),ColorOf("FFE9DC"),ColorOf("FFE0CC")},
                    Positions=new[]{0f,.36f,.79f,1f}};
                knuckles.AddBezier(root-9,-12,root-8,-18,root+8,-18,root+9,-12);
                knuckles.AddBezier(root+9,-12,root+10,-7,14,-9,14,3);
                knuckles.AddBezier(14,3,8,6,-10,6,-14,3);
                knuckles.AddBezier(-14,3,-14,-9,root-10,-7,root-9,-12);
                knuckles.CloseFigure();
                g.FillPath(skin,knuckles);
            }
            Shade("M -14 3 C -15 -10 12 -12 14 3 L 13 5 L -13 5 Z","FFE3D0","FFE2D1",-10,6);
            End(hand);
            BaoSleeve(a,elbow,wrist,cuffSize);
            hand=At(x,y,0,-side,1);
            BaoDigit(-10.5f,7+outer*2,-8);
            BaoDigit(-3.5f,8+outer*3,-4);
            BaoDigit(3.5f,9+inner*3,2);
            BaoDigit(10.5f,8+inner*3,6);
            End(hand);
        }
        void BaoDigit(float x,float length,float tilt){
            var part=At(x,0,tilt,1,length/12);
            Shade("M -3.9 0 C -4.1 3 -4 8 -3.4 10 C -2.5 13 2.8 13 3.4 10 C 4 7 4 3 3.9 0 Z","FFE6D7","E69D87",-1,15);
            Arc("75B46A57",.95f,-3.6f,3,-4.3f,12,-2,12,0,12);
            Arc("36FFEEE1",1.1f,.4f,3,.9f,5,.6f,7,.4f,8);
            End(part);
        }
    }
}
