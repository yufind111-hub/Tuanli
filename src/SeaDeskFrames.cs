using System;
using System.Drawing;

namespace Tuanli {
    internal partial class CatArt {
        // All poses are registered to the same 1361 x 1156 illustration.
        // The installer contains one unoccluded backplate and one compact,
        // premultiplied-at-load atlas. Never decode six canvases on a keypress.
        internal enum DeskFrame { Rest, Tap, Lift, Roll, Hover, Grip, Left, Mouse }
        internal const int DeskTileW=364,DeskTileH=302;
        internal static Rectangle DeskTile(DeskFrame frame){
            int index=(int)frame;
            return new Rectangle(index%3*DeskTileW,index/3*DeskTileH,DeskTileW,DeskTileH);
        }
        internal static Point DeskOrigin(DeskFrame frame){
            if(frame==DeskFrame.Left)return new Point(300,622);
            if(frame==DeskFrame.Mouse)return new Point(860,838);
            return new Point(630,622);
        }
        internal static DeskFrame DeskPose(float reach,float tap){
            // Boundaries are in eased reach space, not elapsed milliseconds.
            // Reverse or resume the very same arc on interrupted reaches.
            // Switch near the midpoint between adjacent palms. Each middle
            // drawing lasts over 1/24 s even on the faster outbound stroke.
            if(reach<.123f)return tap>.31f?DeskFrame.Tap:DeskFrame.Rest;
            if(reach<.366f)return DeskFrame.Lift;
            if(reach<.654f)return DeskFrame.Roll;
            if(reach<.892f)return DeskFrame.Hover;
            return DeskFrame.Grip;
        }
        sealed class DeskRig : IDisposable {
            internal readonly SeaPart trim;
            internal DeskRig(CatArt owner){
                // Curl tips and apron lace are closer than the shoulder.
                trim=new SeaPart(SeaArt.Desk,owner.PathOf(
                    "M 472 610 L 794 610 L 794 632 C 791 656 785 663 769 668 C 775 684 768 694 758 699 C 764 718 753 730 743 731 L 730 755 L 552 755 L 537 722 C 522 714 516 693 529 681 C 516 675 510 657 521 641 C 510 647 502 653 490 654 C 484 667 489 676 501 676 C 482 682 472 669 472 650 Z"));
            }
            public void Dispose(){trim.Dispose();}
        }
        DeskRig deskRig;
        void DeskSprite(DeskFrame frame) {
            Rectangle src=DeskTile(frame);
            Point pos=DeskOrigin(frame);
            if(frame==DeskFrame.Mouse){src.Width=140;src.Height=128;}
            else if(frame==DeskFrame.Left)src.Width=250;
            g.DrawImage(SeaArt.Atlas,new Rectangle(pos,src.Size),src,GraphicsUnit.Pixel);
        }
    }
}
