using System;

namespace Tuanli
{
    internal enum Companion { Cat, Bee, Whale, CustomA, CustomB }
    // All distances are measured on a 440 x 374 drawing surface, independent of monitor DPI.
    internal sealed partial class Brain
    {
        double swingSpeed, liftSpeed, dragX, dragY, lastRelease=-10, lastStrike=-10;
        double ballVX,ballVY,spin,ballTouched, grabbedAt,grabX,grabY,latestMove;
        double lastBounce=-10;
        int hits;
        public double Swing {get; private set;}
        public double Lift {get; private set;}
        public double Landing {get{return Time-lastRelease;}}
        public int PawSide {get; private set;}
        public double BallX {get; private set;}
        public double BallY {get; private set;}
        public double Rotation {get; private set;}
        public bool Holding {get; private set;}
        public bool Playing {get{return State==Mood.Play;}}
        public double Contact {get{return Time-lastStrike;}}
        public double Impact {get{return Time-lastBounce;}}
        public double ContactX {get;private set;}
        public double Approach {get;private set;}
        public double AimX {get;private set;}
        public double Caress {get;private set;}
        double caressTarget;
        public void Stroke(double distance,double localX){
            if(Playing||Holding)return;
            caressTarget=Limit((localX-211)/77,-1,1);
            Stroke(distance);
        }
        public double PlayAge {get{return Playing?phase:0;}}
        public int Volume {get{return sounds.Volume;}set{sounds.Volume=value;}}
        public int Theme { get; set; }
        public Companion Friend { get; set; }
        public System.Drawing.Bitmap Picture {get;set;}
        public Action<Mood> Interacted {get;set;}
        float stride;
        internal int SeaHeading=1;
        public float Stride {
            get{return stride;}
            set{if(stride!=0&&value==0)ReleaseStride();stride=value;if(value!=0&&Friend==Companion.Whale)SeaHeading=Math.Sign(value);}
        }
        public float Climb {get;set;}
        public int Weather {get;set;}
        public int Hour=12;
        public string Message;
        public double MessageUntil;
        public void Say(string message){DisplayWords(message,SpeechOrigin.Notice);}
        public void Choose(int value){
            if(value<0||value>(int)Companion.CustomB||value==(int)Friend)return;
            Friend=(Companion)value;
            dressAt=Time;
            sounds.Play(Mood.Dress);
        }
        public double DressAge {get{return Time-dressAt;}}
        double dressAt=-10;
        public void Dress(int theme){
            if(theme<0||theme>9||theme==Theme)return;
            Theme=theme; dressAt=Time;
            sounds.Play(Mood.Dress);
        }
        public void HighFive(int side){
            if(State==Mood.Drag||Holding)return;
            if(Sleeping){Wake();return;}
            PawSide=side<0?-1:1;
            lastActivity=Time;
            Enter(Mood.Five,1.34);
        }
        public void Wave(int side){
            if(State!=Mood.Idle)return;
            var reward=Interacted;double activity=lastActivity;
            try{Interacted=null;HighFive(side);}finally{Interacted=reward;lastActivity=activity;}
        }
        public void TugTail(){
            if(State==Mood.Drag||Holding)return;
            if(Sleeping){Wake();return;}
            lastActivity=Time;
            Enter(Mood.Tail,1.65);
        }
        public void DragDelta(double x,double y){
            if(State==Mood.Drag){dragX+=x;dragY+=y;}
        }
        void Drop(){
            lastRelease=Time;
            liftSpeed=Math.Max(190,liftSpeed+160);
            sounds.Play(Mood.Drop);
        }
        public void Play(bool on){
            if(State==Mood.Drag)return;
            lastActivity=Time;
            if(!on){if(Playing)Enter(Mood.Idle,0);return;}
            Enter(Mood.Play,0);
            BallX=355;BallY=270;Rotation=0;
            ballVX=-232;ballVY=-623;spin=-310;
            lastBounce=lastStrike=Time-10;Approach=0;
            hits=0;ballTouched=Time;Holding=false;
        }
        public bool HitBall(double x,double y){
            double dx=BallX-x,dy=BallY-y;
            return Playing && dx*dx+dy*dy<34*34;
        }
        public void GrabBall(double x,double y){
            if(!HitBall(x,y))return;
            grabX=BallX-x;grabY=BallY-y;
            Holding=true;
            Approach=0;
            latestMove=grabbedAt=Time;
            ballVX=ballVY=spin=0;
        }
        static double Limit(double x,double a,double b){return Math.Max(a,Math.Min(b,x));}
        public void MoveBall(double x,double y){
            if(!Holding)return;
            x=Limit(x+grabX,33,407);y=Limit(y+grabY,33,324);
            double dt=Limit(Time-latestMove,1.0/90,.12);
            latestMove=Time;
            ballVX=.5*ballVX+.5*Limit((x-BallX)/dt,-600,600);
            ballVY=.5*ballVY+.5*Limit((y-BallY)/dt,-650,650);
            Rotation+=(x-BallX)*1.7;
            BallX=x;BallY=y;
        }
        public void Toss(){
            if(!Holding)return;
            Holding=false;
            if(Time-grabbedAt<.22 && Math.Abs(ballVX)+Math.Abs(ballVY)<90){
                ballVX=BallX>215?-244:244;ballVY=-510;
            }else if(Time-latestMove>.12)ballVX=ballVY=0;
            spin=ballVX*1.4;
            ballTouched=lastActivity=Time;
            hits=0;
        }
        void StepMotion(double dt){
            // Spring equations use small fixed upper bounds even after a stalled UI frame.
            double target=State==Mood.Drag?Limit(-dragX/dt*.012,-10,10):0;
            double height=State==Mood.Drag?-8+Limit(-dragY/dt*.007,-4,5):0;
            dragX=dragY=0;
            Caress+=((Time-lastStroke<.24?caressTarget:0)-Caress)*(1-Math.Exp(-12*dt));
            if(Playing && !Holding && Time-ballTouched>16){Enter(Mood.Idle,0);lastActivity=Time;}
            double remaining=Math.Min(dt,.5);
            while(remaining>0){
                double h=Math.Min(remaining,1.0/120);
                remaining-=h;
                swingSpeed+=((target-Swing)*160-13*swingSpeed)*h;
                Swing=Limit(Swing+h*swingSpeed,-11,11);
                liftSpeed+=((height-Lift)*310-15*liftSpeed)*h;
                Lift=Limit(Lift+h*liftSpeed,-13,10);
                if(!Playing||Holding)continue;
                double oldY=BallY;
                ballVY+=1110*h; BallX+=ballVX*h; BallY+=ballVY*h;
                Rotation=(Rotation+h*spin)%360;
                if(BallX<33||BallX>407){
                    BallX=Limit(BallX,33,407);ballVX*=-.79;spin*=-.62;
                }
                if(BallY<33){BallY=33;ballVY=Math.Abs(ballVY)*.55;}
                // Only hit a descending ball that a paw can actually reach.
                if(oldY<225&&BallY>=225&&BallX>72&&BallX<348&&Time-lastStrike>.55&&hits<5){
                    ++hits;ContactX=BallX;lastStrike=Time;
                    PawSide=BallX<210?-1:1;
                    double targetX=PawSide<0?266+random.Next(45):109+random.Next(47);
                    ballVY=-542-random.Next(98);
                    ballVX=(targetX-BallX)*555/(-ballVY);
                    spin=ballVX*1.8;sounds.Play(Mood.Play);
                }
                if(BallY>324){
                    BallY=324;
                    if(ballVY>115){lastBounce=Time;sounds.Play(Mood.Bounce);}
                    ballVY=ballVY>65?-ballVY*.59:0;
                    ballVX*=Math.Pow(.21,h)*.973;
                    spin=ballVX*2;
                }
            }
            // Begin reaching before contact instead of jumping the paw to the ball.
            Approach=0;
            if(Playing&&!Holding&&hits<5&&Contact>.55&&BallY<225&&ballVY>0){
                double eta=(Math.Sqrt(ballVY*ballVY+2220*(225-BallY))-ballVY)/1110;
                AimX=BallX+ballVX*eta;
                if(AimX>72 && AimX<348)Approach=Ease(1-eta/.17);
            }
        }
    }
}
