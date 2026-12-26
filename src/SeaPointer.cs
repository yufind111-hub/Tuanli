using System;

namespace Tuanli {
    // The desktop and preview use the same normalized samples. Track raw
    // movement separately: a gaze easing into place is not a mouse movement.
    internal sealed partial class Brain {
        const double SeaExtend=.23,SeaRest=.40,SeaReturn=.32;
        float pointerX,pointerY,rawX,rawY;
        bool movedSample,holdLeft,holdRight;
        internal float DeskMouseX { get; private set; }
        internal float DeskMouseY { get; private set; }
        double pointerTime=-10,downLeft=-10,downRight=-10,upLeft=-10,upRight=-10;
        double reachStart=-10,reachEnd=-10,fromReach,lastMotion=-10,reachDuration=SeaExtend;
        internal float PointerX { get{return pointerX;} }
        internal float PointerY { get{return pointerY;} }
        internal float SeaReach {
            get{
                if(Time>=reachEnd)return (float)(1-Ease((Time-reachEnd)/SeaReturn));
                return (float)(fromReach+(1-fromReach)*Ease((Time-reachStart)/reachDuration));
            }
        }
        // Keep the keyboard visible briefly after the wrist has returned.
        // That dwell must not reserve the hand or enable another mouse click.
        internal bool SeaUsingPointer {get{return Time<reachEnd+1.35;}}
        internal bool DoubaoDesk {get{return Friend==Companion.Bee&&Picture==null&&Skin==null;}}
        internal bool JoinedDesk {get{return Skin==null&&Picture!=null&&
            (Picture.Tag is IBobPortrait||Object.Equals(Picture.Tag,"square"));}}
        internal bool UsesDeskPointer {get{return SkinUsesRig||DoubaoDesk||JoinedDesk||Friend==Companion.Whale&&!ImageBody;}}
        bool SeaDeskActive {get{return !Party&&UsesDeskPointer;}}
        partial void SeaDeskLayout(ref bool busy,ref double reach){
            if(!SeaDeskActive)return;
            busy=Time<reachEnd+SeaReturn;
            reach=SeaReach;
        }
        partial void SeaMouseInput(ref bool handled,bool click){
            if(!SeaDeskActive)return;
            handled=true;
            if(SkinUsesRig&&click)mouseHit=Time;
            // App.Mouse can also arrive on button-down with an unchanged
            // position. Only a fresh position change starts/renews a reach.
            if(!movedSample||pointerTime!=Time)return;
            movedSample=false;
            if(Time>=reachEnd){
                fromReach=SeaReach;
                reachStart=Time;
                // Restart from the current wrist position, with acceleration
                // comparable to a full reach over the shorter remaining path.
                reachDuration=SeaExtend*Math.Sqrt(Math.Max(.04,1-fromReach));
                // A small direction change while still holding the device
                // should neither release its button nor replay the click.
                double contact=Time+.17*(1-fromReach);
                if(holdLeft&&(fromReach<.892||downLeft<0))downLeft=contact;
                if(holdRight&&(fromReach<.892||downRight<0))downRight=contact;
            }
            reachEnd=Time+SeaRest;
        }
        partial void ResetSeaMouse(){
            reachStart=reachEnd=downLeft=downRight=pointerTime=lastMotion=-10;
            upLeft=upRight=-10;DeskMouseX=DeskMouseY=0;
            holdLeft=holdRight=movedSample=false;pointerX=pointerY=rawX=rawY=0;
            fromReach=0;reachDuration=SeaExtend;
        }
        internal void StopSeaPointer(){ResetSeaMouse();}
        internal void WhalePointer(float x,float y,bool left,bool right){
            if(!SeaDeskActive||Sleeping||(State!=Mood.Idle&&State!=Mood.Look)){
                ResetSeaMouse();return;
            }
            x=Math.Max(-1,Math.Min(1,x));y=Math.Max(-1,Math.Min(1,y));
            float dx=x-rawX,dy=y-rawY;
            bool changed=pointerTime>=0&&(dx!=0||dy!=0);
            // Disregard one isolated tiny sample, but let a slow sequence of
            // sub-threshold changes move the hand even at high polling rates.
            movedSample=changed&&(dx*dx+dy*dy>=.003f*.003f||Time-lastMotion<.13);
            if(changed)lastMotion=Time;
            rawX=x;rawY=y;
            double dt=Math.Max(0,Time-pointerTime);
            float blend=(float)(1-Math.Exp(-dt*16));
            pointerX+=(x-pointerX)*blend;
            pointerY+=(y-pointerY)*blend;
            pointerTime=Time;
            // The device follows the palm after contact. Leave its last
            // position alone on a stationary click or while withdrawing.
            if(Time<reachEnd&&SeaReach>.94f){
                DeskMouseX+=(pointerX-DeskMouseX)*blend;
                DeskMouseY+=(pointerY-DeskMouseY)*blend;
            }
            double contact=Time<reachEnd?Time+.17*(1-SeaReach):-10;
            if(left&&!holdLeft)downLeft=contact;
            if(right&&!holdRight)downRight=contact;
            if(!left&&holdLeft)upLeft=Math.Max(Time,downLeft+.13);
            if(!right&&holdRight)upRight=Math.Max(Time,downRight+.13);
            holdLeft=left;holdRight=right;
        }
        internal float SeaPress(bool right){
            double down=right?downRight:downLeft;
            if(down<0)return 0;
            double age=Time-down;
            double push=Ease(age/.055);
            if(!(right?holdRight:holdLeft))push*=1-Ease((Time-(right?upRight:upLeft))/.14);
            return (float)(push*Ease((SeaReach-.72)/.28));
        }
        internal float SeaClickAge(bool right){return (float)(Time-(right?downRight:downLeft));}
    }
}
