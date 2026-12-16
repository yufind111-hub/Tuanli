using System;

namespace Tuanli
{
    internal enum Mood
    {
        Idle, Pet, Happy, Poke, Sad, Angry, Feed, Lick, Yawn, Sleep, Wake, Look, Drag,
        Five, Tail, Stretch, Play, Dress, Drop, Bounce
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
                return lookSide * (Ease(p / .15) - 1.84 * Ease((p - .42) / .17)
                                 + .84 * Ease((p - .81) / .19));
            }
        }
        public double GazeY
        {
            get
            {
                return State != Mood.Look ? 0 : -.72 * Math.Sin(Progress * Math.PI)
                    + .24 * Math.Sin(Progress * Math.PI * 2);
            }
        }

        // Key indexes are animation coordinates chosen independently of user input.
        public int LeftKey { get; private set; }
        public int RightKey { get; private set; }
        public double LeftTap { get { return Hit(Time - leftHit); } }
        public double RightTap { get { return Hit(Time - rightHit) * (1 - MouseReach); } }
        public double MousePress { get { return Hit(Time - mouseHit); } }
        public double MouseReach
        {
            get
            {
                if (Time >= mouseLeave) return 1 - Ease((Time - mouseLeave) / .21);
                return reachAtArrival + (1 - reachAtArrival) * Ease((Time - mouseArrival) / .15);
            }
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
            SleepAfter = 120;
            LeftKey = RightKey = 2;
            nextBlink = 1.6 + random.NextDouble() * 2;
            nextTrick = 6 + random.NextDouble() * 5;
        }

        void Enter(Mood mood, double length)
        {
            Mood previous = State;
            if(mood!=Mood.Play)Holding=false;
            droopAtEntry = Drowsiness;
            State = mood;
            duration = length;
            phase = 0;
            if (mood != Mood.Yawn) fallingAsleep = false;
            if (mood != Mood.Idle)
            {
                leftHit = rightHit = mouseHit = mouseLeave = -10;
                effort=0;
            }
            if (mood == Mood.Idle)
                nextTrick = Time + 8 + random.NextDouble() * 11;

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
            if (Time >= nextBlink + .184)
                nextBlink = Time + 2.1 + random.NextDouble() * 3.2;

            // A held caress loops the breathing and purr without restarting the pose.
            if (State == Mood.Pet && phase <= .8 && Time - lastStroke < .22)
            {
                phase = Math.Min(.8, phase + dt);
                sounds.Play(Mood.Pet);
            }
            else phase += dt;

            if (IsAmbient && !fallingAsleep && SleepAfter > 0 && Time - lastActivity >= SleepAfter)
            {
                BeginNap(false);
                phase = Math.Max(phase, Time - lastActivity - SleepAfter);
            }

            // Preserve overrun so low frame rates don't lengthen the animation chains.
            while (duration > 0 && phase >= duration)
            {
                double extra = phase - duration;
                if (State == Mood.Pet || State == Mood.Feed)
                    Enter(Mood.Happy, 1.4);
                else if (fallingAsleep)
                    Enter(Mood.Sleep, 0);
                else
                    Enter(Mood.Idle, 0);
                phase = extra;
            }

            if (State == Mood.Idle && Time >= nextTrick && Time - lastActivity > 4)
            {
                // Alternate quiet grooms and curious scans, with an occasional yawn.
                int roll = random.Next(10);
                Mood trick = roll < 4 ? Mood.Look : roll < 7 ? Mood.Lick : roll < 9 ? Mood.Stretch : Mood.Yawn;
                if(Friend==Companion.Bee&&roll<6)trick=Mood.Stretch;
                if(Friend==Companion.Whale&&roll<6)trick=Mood.Look;
                if((Hour<6||Hour>=22||Weather==1)&&roll>=6)trick=Mood.Yawn;
                if(Weather==2&&roll<3)trick=Mood.Look;
                if (trick == lastTrick) trick = trick == Mood.Look ? Mood.Lick : Mood.Look;
                lastTrick = trick;
                lookSide = random.Next(2) == 0 ? -1 : 1;
                Enter(trick, trick == Mood.Look ? 2.25 : trick == Mood.Lick ? 2.35 : trick == Mood.Stretch ? 2.8 : 1.9);
            }
        }

        public void Stroke(double distance)
        {
            if (State == Mood.Drag || State == Mood.Feed || Playing || State==Mood.Five || State==Mood.Tail || !(distance > 0)) return;
            if ((Sleeping && Time < napGuard) || (State == Mood.Wake && phase < .3)) return;
            lastActivity = Time;
            if (Time - lastStroke > .32) distanceStroked = 0;
            lastStroke = Time;
            distanceStroked += distance;
            if (distanceStroked < 36) return;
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
            if (rightNext && Time >= mouseLeave && MouseReach < .08)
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

        public void Mouse(bool click)
        {
            if (!AcceptInput(!click)) return;
            if (Time >= mouseLeave)
            {
                reachAtArrival = MouseReach;
                mouseArrival = Time;
            }
            mouseLeave = Time + .46;
            if (click) mouseHit = Time + .09 * (1 - MouseReach);
        }

        public void Dispose() { sounds.Dispose(); }
    }
}
