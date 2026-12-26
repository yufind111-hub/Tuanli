using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli {
    internal sealed partial class Brain {
        internal float DeskRebound(bool left){
            double phase=(Time-(left?leftHit:rightHit)-.132)/.122;
            return phase>0&&phase<1?(float)Math.Pow(Math.Sin(Math.PI*phase),2):0;
        }
    }

    internal partial class CatArt {
        // The desk never moves with a tap or a reach. Render at one uniform
        // scale in backplate coordinates, including mouse and contact lights.
        internal const float DeskScale=.323f,DeskX=.6f,DeskY=-2.7f;
        void LayeredDesk(Brain b,float time){
            if(deskRig==null)deskRig=new DeskRig(this);
            var desk=At(DeskX,DeskY,0,DeskScale,DeskScale);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            E(574,996,299,17,"19314469");
            g.DrawImage(SeaArt.Desk,0,0,1361,1156);
            float r=b.SeaReach;
            if(b.FollowEyes&&r>0){
                lookX=lookX*(1-r)+b.PointerX*r;lookY=lookY*(1-r)+b.PointerY*r;
            }
            WhaleFace(true,false,0);
            if(festiveHat)HatAt(647,192,6,2.34f,time);
            else SeaPin(476,300,1.98f,time);
            float dx=12*b.DeskMouseX,dy=9*b.DeskMouseY;
            WhaleMouseDevice(b,dx,dy);
            DeskKeyHand(b,true,0);
            DeskReachHand(b,r,dx,dy);
            deskRig.trim.Draw(g);
            End(desk);
        }

        static int DeskFinger(Brain b,bool left){return (left?b.LeftKey:b.RightKey)%2;}
        static float DeskKeyX(bool left,int finger){return (left?428:672)+48*finger;}
        void DeskKeyLight(bool left,int finger,float press){
            float x=DeskKeyX(left,finger);
            if(press>.01f){
                // Light only the face of the key under the active finger.
                using(var light=new SolidBrush(Color.FromArgb((int)(press*215),255,169,120))){
                    var cap=PathOf("M 9 0 L 32 0 C 42 0 42 7 42 12 C 42 23 38 24 31 24 L 9 24 C 1 24 0 21 0 13 C 0 4 3 0 9 0 Z");
                    var key=At(x,856+3*press);
                    g.FillPath(light,cap);
                    End(key);
                    using(var led=new Pen(light,4))g.DrawLine(led,x+6,886,x+36,886);
                }
            }
        }
        void DeskKeyHand(Brain b,bool left,float reach){
            float press=Curve(left?b.LeftTap:b.RightTap);
            float rebound=b.DeskRebound(left);
            int finger=DeskFinger(b,left);
            DeskKeyLight(left,finger,press);
            if(left){
                // The cuff pivots around the folded sleeve. Let the near
                // fingertips settle first, then give the wrist a small lift.
                float roll=(finger==0?3.1f:.95f)*press;
                var sleeve=g.Save();
                g.SetClip(PathOf("M 431 612 L 547 612 L 547 764 L 490 767 C 453 767 428 759 426 729 Z"),CombineMode.Intersect);
                DeskSprite(DeskFrame.Left);
                End(sleeve);
                var wrist=SeaHinge(428,707,roll-.8f*rebound,0,(finger==0?2.4f:4.8f)*press-1.9f*rebound);
                g.SetClip(PathOf("M 300 682 L 416 708 C 443 699 486 715 499 754 L 550 785 L 550 918 L 300 918 Z"),CombineMode.Intersect);
                DeskSprite(DeskFrame.Left);
                End(wrist);
                return;
            }
            float weight=1-Curve(reach/.123f);
            float twist=(finger==0?1:-1)*press*weight;
            DrawReach(DeskPose(reach,press*weight),reach,0,0,twist,(2*press-2.5f*rebound)*weight);
        }

        void DeskReachHand(Brain b,float reach,float dx,float dy){
            DeskFrame frame=DeskPose(reach,0);
            if(frame==DeskFrame.Rest){DeskKeyHand(b,false,reach);return;}
            float follow=Curve((reach-.36f)/.56f);
            float left=b.SeaPress(false),right=b.SeaPress(true);
            DrawReach(frame,reach,dx*follow,dy*follow,.8f*(left-right),3*Math.Max(left,right));
        }

        // Centres measured on the original ink, in plate coordinates. The palm
        // follows one arch in both directions while the drawings supply the
        // change in foreshortening. A small amount of authored spacing remains.
        static readonly Point[] DeskPalms={new Point(707,844),new Point(707,844),
            new Point(780,789),new Point(824,797),new Point(888,804),new Point(915,867)};
        const string KeyboardFold="M 628 756 L 762 755 C 795 753 796 714 850 719 L 995 720 L 995 921 L 628 921 Z";
        static readonly string[] DeskFolds={
            KeyboardFold,KeyboardFold,
            "M 628 756 L 764 754 C 785 727 795 715 811 705 C 834 685 862 669 891 664 L 995 662 L 995 921 L 628 921 Z",
            "M 628 701 L 755 695 C 793 668 826 666 850 675 L 995 683 L 995 921 L 628 921 Z",
            "M 628 761 L 775 761 C 776 723 807 691 855 702 L 995 706 L 995 921 L 628 921 Z",
            "M 628 782 L 776 778 C 777 749 809 719 854 741 L 995 744 L 995 921 L 628 921 Z"
        };
        static PointF DeskPalm(float reach){
            float arc=reach*(1-reach);
            return new PointF(707+208*reach+48*arc,844+23*reach-244*arc);
        }
        void DrawReach(DeskFrame frame,float reach,float dx,float dy,float twist,float down){
            Point palm=DeskPalms[(int)frame];
            PointF target=DeskPalm(reach);
            dx+=.86f*(target.X-palm.X)+3*reach;
            dy+=.88f*(target.Y-palm.Y)+down;
            // Rotate the whole painted sleeve about the palm so the upper
            // arm turns back toward its socket. Never scale or shear the art.
            float ax=palm.X-789,ay=palm.Y-682;
            float angle=(float)(Math.Atan2(ay+dy,ax+dx)-Math.Atan2(ay,ax))*57.29578f;
            angle=Math.Max(-12,Math.Min(12,angle))+twist;

            // The original shoulder stays behind the moving fold. Crop across
            // that fold, well clear of the trim, fingers and illustrated cuff.
            var root=g.Save();
            g.SetClip(PathOf("M 725 614 L 871 614 L 871 730 C 861 759 840 786 809 790 C 785 790 751 778 737 752 L 725 740 Z"),CombineMode.Intersect);
            DeskSprite(DeskFrame.Grip);
            End(root);
            var hand=SeaHinge(palm.X,palm.Y,angle,dx,dy);
            g.SetClip(PathOf(DeskFolds[(int)frame]),CombineMode.Intersect);
            DeskSprite(frame);
            End(hand);
        }
    }
}
