using System;
namespace Tuanli {
    internal enum Pastime { None, Snack, Nap, Watch, Ball, Tidy }
    internal sealed partial class Brain {
        internal static readonly string[] PastimeNames={"休息","吃点心","打个盹","看云朵","玩毛线球","整理便签"};
        internal Pastime PastimeNow {get;private set;}
        internal Action<Pastime> FinishedActivity {get;set;}
        double pastimeStart;
        static readonly double[] lengths={1,2.6,18,4.6,7.2,4.3};
        internal float ActivityPhase {get{return (float)Math.Min(1,Math.Max(0,(Time-pastimeStart)/lengths[(int)PastimeNow]));}}
        internal bool BeginActivity(Pastime kind){
            if(kind==Pastime.None||State!=Mood.Idle||QuietTime||Sleeping||Party||Stride!=0||Holding||ShowingWords||PastimeNow!=Pastime.None)return false;
            var save=Interacted;
            try{
                Interacted=null;
                switch(kind){
                    case Pastime.Snack:Feed();break;
                    case Pastime.Nap:BeginNap(false);break;
                    case Pastime.Ball:Play(true);break;
                    case Pastime.Watch:case Pastime.Tidy:
                        lookSide=kind==Pastime.Watch?-.72:.78;Enter(Mood.Look,lengths[(int)kind]);break;
                }
                PastimeNow=kind;pastimeStart=Time;
                if(kind==Pastime.Ball)ShowFace(Affect.Proud,2);
                if(kind==Pastime.Tidy)ShowFace(Affect.Shy,1.9);
                return true;
            }finally{Interacted=save;}
        }
        internal void EndActivity(){
            if(PastimeNow==Pastime.None)return;
            PastimeNow=Pastime.None;
            if(Holding)return;
            var save=Interacted;
            try{
                Interacted=null;
                if(Sleeping)Wake();
                else if(State==Mood.Feed||State==Mood.Play||State==Mood.Look)Enter(Mood.Idle,0);
            }finally{Interacted=save;}
        }
        void AdvanceActivity(){
            if(PastimeNow==Pastime.None)return;
            if(Holding){PastimeNow=Pastime.None;return;}
            if(ActivityPhase<1)return;
            var done=PastimeNow;
            if(done==Pastime.Snack)PastimeNow=Pastime.None;
            else EndActivity();
            if(FinishedActivity!=null)FinishedActivity(done);
        }
    }
}
