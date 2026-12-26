using System;

namespace Tuanli
{
    internal enum Mood
    {
        Idle, Pet, Happy, Poke, Sad, Angry, Feed, Lick, Yawn, Sleep, Wake, Look, Drag,
        Five, Tail, Stretch, Play, Dress, Drop, Bounce, Chimes, Midnight, Spring
    }

    // Controller and animator run on the same UI thread. All clocks are seconds
    // of elapsed time supplied by Tick, including the gesture and sleep timers.
    internal sealed partial class Brain : IDisposable
    {
        readonly Random random;
        readonly Sounds sounds = new Sounds();
        double phase, duration, lastActivity, nextTrick, nextBlink, lookSide;
        Mood lastTrick;
        double lastStroke = -10, distanceStroked, lastPoke = -10;
        int pokes;
        bool fallingAsleep;
        double napGuard, movementStart, lastMovement = -10, droopAtEntry;
        int movements;
        bool rightNext;
        double leftHit = -10, rightHit = -10, mouseHit = -10;
        double effort;
        public double Hurry {get{return Ease((effort-3)/4);}}
        double mouseArrival, mouseLeave = -10, reachAtArrival;

        public Mood State { get; private set; }
        public double Time { get; private set; }
        public double Progress { get { return duration == 0 ? 0 : Math.Min(1, phase / duration); } }
        public double SleepAfter { get; set; }
        public bool Sleeping { get { return State == Mood.Sleep || fallingAsleep; } }
        // Settle during the end of a yawn. Start a wake-up from the actual
        // previous position, even when input interrupted a half-finished yawn.
        public double Drowsiness
        {
            get
            {
                if (State == Mood.Sleep) return 1;
                if (Event == Surprise.Break) return .87 * Ease(EventProgress/.22) * Ease((1-EventProgress)/.23);
                if (fallingAsleep) return Ease((Progress - .7) / .3);
                return droopAtEntry * (1 - Ease(phase / .135));
            }
        }
        public bool Sound
        {
            get { return sounds.Enabled; }
            set { sounds.Enabled = value; }
        }

        public double Blink
        {
            get
            {
                if (State != Mood.Idle && State != Mood.Look && !Playing) return 0;
                if (Event == Surprise.Break) return Ease(EventProgress/.18) * Ease((1-EventProgress)/.16);
                double t = Time - nextBlink;
                return Ease(t / .055) * (1 - Ease((t - .074) / .11));
            }
        }
        public double GazeX
        {
            get
            {
                if (State != Mood.Look) return 0;
                double p = Progress;
                if(PastimeNow==Pastime.Tidy)return .78;
                if(PastimeNow==Pastime.Watch)return 1.5*Ease((p-.15)/.63)-.75;
                return lookSide * (Ease(p / .15) - 1.84 * Ease((p - .42) / .17)
                                 + .84 * Ease((p - .81) / .19));
            }
        }
        public double GazeY
        {
            get
            {
                if(PastimeNow==Pastime.Tidy)return .72;
                if(PastimeNow==Pastime.Watch)return -.6;
                return State != Mood.Look ? 0 : -.72 * Math.Sin(Progress * Math.PI)
                    + .24 * Math.Sin(Progress * Math.PI * 2);
            }
        }

        // Key indexes are animation coordinates chosen independently of user input.
        public int LeftKey { get; private set; }
        public int RightKey { get; private set; }
        // These are screen coordinates. A busy mouse takes the screen-right
        // hand, leaving the screen-left hand available for keystrokes.
        partial void SeaDeskLayout(ref bool busy,ref double reach);
        public double LeftTap { get { return Hit(Time - leftHit); } }
        public double RightTap { get { return Hit(Time - rightHit) * (1 - MouseReach); } }
        public double MousePress { get { return Hit(Time - mouseHit); } }
        public double MouseReach {get{bool busy;return HandReach(out busy);}}
        double HandReach(out bool busy)
        {
            double reach=Time>=mouseLeave?1-Ease((Time-mouseLeave)/.21):
                reachAtArrival+(1-reachAtArrival)*Ease((Time-mouseArrival)/.15);
            busy=Time<mouseLeave||reach>=.08;
            SeaDeskLayout(ref busy,ref reach);
            return reach;
        }
        static double Hit(double age)
        {
            return Ease(age / .043) * (1 - Ease((age - .072) / .109));
        }
        static double Ease(double x)
        {
            return x <= 0 ? 0 : x >= 1 ? 1 : x * x * (3 - 2 * x);
        }

        public Brain() : this(new Random()) { }
        internal Brain(Random random)
        {
            this.random = random;
            BondLevel=1; Joy=85;
            SleepAfter = 120;
            LeftKey = RightKey = 2;
            nextBlink = 1.6 + random.NextDouble() * 2;
            nextTrick = 6 + random.NextDouble() * 5;
        }

        internal int PersonalPose {get;set;}
        internal int AfterTouch {get;set;}
        void PersonalGesture(int pose){
            var save=Interacted;
            try{
                Interacted=null;
                lastActivity=Time;
                switch(pose){
                    case 1:case 2:Enter(Mood.Pet,1.7);break;
                    case 3:Enter(Mood.Angry,1.55);break;
                    case 4:Enter(Mood.Happy,1.7);break;
                    case 5:HighFive(1);break;
                    case 6:Enter(Mood.Look,2.4);break;
                    case 7:Enter(Mood.Poke,1.3);break;
                    case 8:Enter(Mood.Yawn,1.9);break;
                }
                PersonalPose=pose;
            }finally{Interacted=save;}
        }
        void Enter(Mood mood, double length)
        {
            if(PastimeNow!=Pastime.None&&!(PastimeNow==Pastime.Nap&&mood==Mood.Sleep))PastimeNow=Pastime.None;
            PersonalPose=AfterTouch=0;
            if(mood!=Mood.Idle)CancelParty();
            Mood previous = State;
            if(mood!=Mood.Play)Holding=false;
            droopAtEntry = Drowsiness;
            afterMeal = mood == Mood.Happy && previous == Mood.Feed;
            if (mood != Mood.Idle || surprise == Surprise.Signature) surprise=Surprise.None;
            GestureSerial++;
            State = mood;
            MoodFace(mood,length);
            duration = length;
            phase = 0;
            if (mood != Mood.Yawn) fallingAsleep = false;
            if (mood != Mood.Idle)
            {
                leftHit = rightHit = mouseHit = mouseLeave = -10;
                ResetSeaMouse();
                effort=0;
            }
            if (mood == Mood.Idle)
                nextTrick = Time + (8 + random.NextDouble() * 11) * rhythms[(int)Nature];

            if (mood != Mood.Pet) distanceStroked = 0;
            if (mood != Mood.Poke && mood != Mood.Sad && mood != Mood.Angry && mood != Mood.Idle)
                pokes = 0;
            // Leave the purr intact while the cat smiles.
            if (previous != Mood.Pet || mood != Mood.Happy)
                sounds.Play(mood);
            if(Interacted!=null)Interacted(mood);
        }

        public void Tick(double dt)
        {
            if (!(dt > 0) || double.IsInfinity(dt)) return;
            Time += dt;
            effort=Math.Max(0,effort-dt*5);
            StepMotion(dt);
            AdvanceActivity();
            if (Time >= nextBlink + .184)
                nextBlink = Time + 2.1 + random.NextDouble() * 3.2;

            // A held caress loops the breathing and purr without restarting the pose.
            if (State == Mood.Pet && phase <= .8 && Time - lastStroke < .22)
            {
                phase = Math.Min(.8, phase + dt);
                sounds.Play(Mood.Pet);
            }
            else phase += dt;

            if (!WaitingForWords && PastimeNow==Pastime.None && IsAmbient && !fallingAsleep && SleepAfter > 0 && Time - lastActivity >= SleepAfter)
            {
                BeginNap(false);
                phase = Math.Max(phase, Time - lastActivity - SleepAfter);
            }

            // Preserve overrun so low frame rates don't lengthen the animation chains.
            while (duration > 0 && phase >= duration)
            {
                double extra = phase - duration;
                if(AfterTouch>0)PersonalGesture(AfterTouch);
                else if ((State == Mood.Pet && PersonalPose==0) || State == Mood.Feed)
                    Enter(Mood.Happy, 1.4);
                else if (fallingAsleep)
                    Enter(Mood.Sleep, 0);
                else
                    Enter(Mood.Idle, 0);
                phase = extra;
            }

            if (State == Mood.Idle&&!Party&&!WaitingForWords) Ambient();
        }

        // A click completes one caress without accumulating pointer travel.
        internal void PatHead(double localX)
        {
            if (Sleeping) { Wake(); return; }
            if (Holding) return;
            caressTarget=Limit((localX-211)/77,-1,1);
            StrokeInput(0,true);
        }

        public void Stroke(double distance)
        {
            if (distance>0) StrokeInput(distance,false);
        }

        void StrokeInput(double distance,bool clicked)
        {
            if (State == Mood.Drag || State == Mood.Feed || Playing || State==Mood.Five || State==Mood.Tail) return;
            if ((Sleeping && Time < napGuard) || (State == Mood.Wake && phase < .3)) return;
            lastActivity = Time;
            if (Time - lastStroke > .32) distanceStroked = 0;
            lastStroke = Time;
            distanceStroked += distance;
            if (!clicked && distanceStroked < 36) return;
            distanceStroked = 0;
            if (State != Mood.Pet || phase > 1.35)
                Enter(Mood.Pet, 1.6);
        }

        public void Poke()
        {
            if (State == Mood.Drag) return;
            lastActivity = Time;
            if (Sleeping) { Wake(); return; }
            if (State == Mood.Wake && phase < .3) return;
            if (State == Mood.Angry && phase < .82) return; // Let the swat land.
            if (Time - lastPoke > 1.3) pokes = 0;
            lastPoke = Time;
            if (++pokes == 1) Enter(Mood.Poke, .8);
            else if (pokes == 2) Enter(Mood.Sad, 1.35);
            else { pokes = 0; Enter(Mood.Angry, 1.3); }
        }

        public void Feed()
        {
            if (State == Mood.Drag || State == Mood.Feed) return;
            lastActivity = Time;
            Enter(Mood.Feed, 2.7);
        }

        public void Drag(bool active)
        {
            if (active == (State == Mood.Drag)) return;
            lastActivity = Time;
            Enter(active ? Mood.Drag : Mood.Idle, 0);
            if(!active) Drop();
        }

        internal bool WaitingForWords {get;set;}
        internal int ScheduleMode=-1;
        internal bool QuietTime=false;
        internal void RhythmGesture(int mode,bool happy){
            if(State!=Mood.Idle||Party||Holding||Playing||Stride!=0||Time-lastActivity<5)return;
            var reward=Interacted;
            try{
                Interacted=null;
                if(mode==6||mode==2)BeginNap(false);
                else if(happy)Enter(Mood.Happy,1.6);
                else if(mode==0)Enter(Mood.Stretch,1.7);
                else if(mode==4)Wave(1);
                else if(mode==5)Enter(Mood.Look,1.6);
            }finally{Interacted=reward;}
        }
        internal double IdleSeconds {get{return Time-lastActivity;}}
        public void Nap()
        {
            if (State == Mood.Drag || Sleeping) return;
            BeginNap(true);
        }

        void BeginNap(bool manual)
        {
            napGuard = manual ? Time + 2.5 : Time;
            lastMovement = -10;
            if (State != Mood.Yawn) Enter(Mood.Yawn, 1.9);
            fallingAsleep = true;
        }

        public void Wake()
        {
            if (State == Mood.Drag) return;
            lastActivity = Time;
            if (Sleeping) Enter(Mood.Wake, .9);
        }

        bool IsAmbient
        {
            get { return State == Mood.Idle || State == Mood.Lick || State == Mood.Look || State == Mood.Yawn || State==Mood.Stretch; }
        }

        // Global input can interrupt idle gestures, but must not cancel a direct
        // interaction, e.g. the same global click that initiated a feeding.
        bool AcceptInput(bool movement)
        {
            if (State == Mood.Drag) return false;
            if(PastimeNow!=Pastime.None&&!movement)EndActivity();
            if (Sleeping)
            {
                if (Time < napGuard) return false;
                if (movement)
                {
                    if (Time - lastMovement > .2) { movements = 0; movementStart = Time; }
                    lastMovement = Time;
                    if (++movements < 3 || Time - movementStart < .12) return false;
                }
                Wake();
                return false;
            }
            lastActivity = Time;
            if (!IsAmbient) return false;
            if (State != Mood.Idle) Enter(Mood.Idle, 0);
            return true;
        }

        public void Key()
        {
            if (!AcceptInput(false)) return;
            effort=Math.Min(8,effort+1);
            LastDeskInput=Time;DeskSerial++;
            Working(true);
            bool busy;HandReach(out busy);
            if (!busy && rightNext)
            {
                RightKey = (RightKey + random.Next(1, 5)) % 5;
                rightHit = Time;
                rightNext = false;
            }
            else
            {
                LeftKey = (LeftKey + random.Next(1, 5)) % 5;
                leftHit = Time;
                rightNext = true;
            }
        }

        partial void SeaMouseInput(ref bool handled,bool click);
        partial void ResetSeaMouse();
        public void Mouse(bool click)
        {
            if (!AcceptInput(!click)) return;
            LastDeskInput=Time;if(click)DeskSerial++;
            Working(false);
            bool handled=false;SeaMouseInput(ref handled,click);if(handled)return;
            if (Time >= mouseLeave)
            {
                reachAtArrival = MouseReach;
                mouseArrival = Time;
            }
            mouseLeave = Time + .46;
            if (click) mouseHit = Time + .09 * (1 - MouseReach);
        }

        public void Dispose() { SetActions(null);sounds.Dispose(); }
    }
}
