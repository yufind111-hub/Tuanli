using System;
using System.Collections.Generic;
using System.IO;
using System.Media;

namespace Tuanli
{
    // Short, original PCM cues generated on first use. No disk, network or microphone.
    internal sealed class Sounds : IDisposable
    {
        const int Rate = 22050;
        const double Tau = 2 * Math.PI;
        readonly Dictionary<Mood, SoundPlayer> clips = new Dictionary<Mood, SoundPlayer>();
        SoundPlayer current;
        int playedAt;
        bool enabled;
        int volume=60;
        public int Volume
        {
            get { return volume; }
            set {
                int level=Math.Max(20,Math.Min(value,100));
                if(level==volume)return;
                bool on=Enabled;
                Clear();
                volume=level;
                Enabled=on;
            }
        }
        public bool Enabled
        {
            get { return enabled; }
            set
            {
                enabled = value;
                if (!enabled && current != null) { current.Stop(); current = null; }
            }
        }

        public void Play(Mood mood)
        {
            if (!enabled) return;
            SoundPlayer player;
            if (!clips.TryGetValue(mood, out player))
            {
                byte[] wav = Synthesize(mood,volume);
                if (wav == null) return; // Dragging, working and spontaneous idle actions are quiet.
                player = new SoundPlayer(new MemoryStream(wav, false));
                clips.Add(mood, player);
            }
            if (player == current && unchecked(Environment.TickCount - playedAt) < (mood == Mood.Pet ? 1410 : 110))
                return;
            try
            {
                player.Play();
                current = player;
                playedAt = Environment.TickCount;
            }
            catch (InvalidOperationException) { enabled = false; }
            catch (System.ComponentModel.Win32Exception) { enabled = false; }
            catch (TimeoutException) { enabled = false; }
        }

        // Mono PCM, 16-bit little-endian. Exposed internally for the offline tests.
        internal static byte[] Synthesize(Mood mood,int gain=100)
        {
            double seconds;
            switch (mood)
            {
                case Mood.Pet:   seconds = 1.4; break;
                case Mood.Feed:  seconds = 2.21; break;
                case Mood.Poke:  seconds = .16; break;
                case Mood.Sad:   seconds = .45; break;
                case Mood.Angry: seconds = .36; break;
                case Mood.Happy: seconds = .42; break;
                case Mood.Wake:  seconds = .23; break;
                case Mood.Five: seconds=.53;break;
                case Mood.Play: seconds=.24;break;
                case Mood.Bounce: seconds=.14;break;
                case Mood.Dress: seconds=.65;break;
                case Mood.Drop: seconds=.33;break;
                case Mood.Tail: seconds=.56;break;
                case Mood.Chimes:case Mood.Midnight:case Mood.Spring: seconds=2.35;break;
                default: return null;
            }

            int count = (int)(Rate * seconds);
            using (var stream = new MemoryStream(44 + count * 2))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(0x46464952); // RIFF
                writer.Write(36 + count * 2);
                writer.Write(0x45564157); // WAVE
                writer.Write(0x20746d66); // fmt
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(Rate);
                writer.Write(Rate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(0x61746164); // data
                writer.Write(count * 2);

                var rng = new Random(11);
                double phase = 0, breath = 0;
                for (int i = 0; i < count; ++i)
                {
                    double t = (double)i / Rate, x = t / seconds;
                    double white = rng.NextDouble() * 2 - 1;
                    breath += .14 * (white - breath);
                    double sample;
                    if(mood==Mood.Midnight)
                        sample=Bell(t,523)+Bell(t-.32,659)+Bell(t-.64,784)+Bell(t-.96,1047)
                               +.68*Bell(t-1.25,1568)+.64*Bell(t-1.25,784);
                    else if(mood==Mood.Spring)
                        sample=Pluck(t,392,.76)+Pluck(t-.14,440,.65)+Pluck(t-.29,523,.72)
                              +Pluck(t-.56,659,.65)+Pluck(t-.72,587,.6)+Pluck(t-.89,659,.81)
                              +Bell(t-1.21,784)+.6*Bell(t-1.21,392);
                    else if(mood==Mood.Chimes)
                        sample=Bell(t,659)+Bell(t-.22,988)+Bell(t-.44,1175)+Bell(t-.84,880)
                              +Bell(t-1.06,988)+Bell(t-1.31,1319)+Bell(t-1.31,659)*.6;
                    else if (mood == Mood.Pet)
                    {
                        // Two soft swells of a 25 Hz motor, with a little airy rasp.
                        // Higher harmonics let it read as a purr on small laptop speakers.
                        double inhale = Math.Sin(Tau * x);
                        phase += Tau * (25.2 + 1.7 * inhale + .41 * Math.Sin(18 * t)) / Rate;
                        double pulse = .56 + .44 * Math.Cos(phase);
                        double rumble = .46 * Math.Sin(phase * 4) + .26 * Math.Sin(phase * 5)
                            + .19 * Math.Sin(phase * 7) + .09 * Math.Sin(phase * 10);
                        sample = .31 * (.28 + .72 * Math.Abs(inhale)) * (.18 + .82 * pulse)
                            * (.72 * rumble + .61 * breath);
                    }
                    else if (mood == Mood.Feed)
                    {
                        // The fish lands first. Three crunches match the bite poses.
                        sample = Pluck(t, 484, .18);
                        for (int bite = 0; bite < 3; ++bite)
                        {
                            double u = t - (.38 + .18 * bite) * 2.7;
                            if (u < 0 || u > .17) continue;
                            double crackle = .46 * white + .54 * breath;
                            sample += (.22 * crackle + .1 * Math.Sin(Tau * (380 - 1300 * u) * u))
                                * Math.Exp(-28 * u) * Math.Min(1, u * 420);
                        }
                    }
                    else if(mood==Mood.Five)
                        sample=Pluck(t-.18,784,.22)+Pluck(t-.27,1174.66,.26)
                            +.19*white*Math.Exp(-Math.Abs(t-.24)*104);
                    else if(mood==Mood.Dress)
                        sample=Pluck(t,659.25,.32)+Pluck(t-.09,830.61,.36)+Pluck(t-.18,987.77,.44);
                    else if(mood==Mood.Bounce||mood==Mood.Play||mood==Mood.Drop){
                        double f=mood==Mood.Drop?198:mood==Mood.Play?472:284;
                        phase+=Tau*f*(.6+1.45*Math.Exp(-37*t))/Rate;
                        sample=(.21*Math.Sin(phase)+.06*breath)*Math.Exp(-25*t);
                        if(mood==Mood.Drop)sample+=Pluck(t-.083,1108.73,.23)*.67;
                        if(mood==Mood.Play)sample+=Pluck(t-.04,880,.19)*.58;
                    }
                    else if(mood==Mood.Tail){
                        double f=376+218*Math.Sin(x*Math.PI*1.4)+11*Math.Sin(t*41);
                        phase+=Tau*f/Rate;
                        sample=.17*Math.Pow(Math.Sin(Math.PI*x),.8)*(.69*Math.Sin(phase)
                            +.39*Math.Sin(phase*2)+.23*Math.Sin(phase*3)+.14*Math.Sin(phase*4)+.14*breath);
                    }
                    else if (mood == Mood.Happy)
                        sample = Pluck(t, 659.26, .24) + Pluck(t - .12, 987.77, .3);
                    else
                    {
                        double arc = Math.Sin(Math.PI * x);
                        double frequency = mood == Mood.Sad ? 525 - x * 228 + 72 * arc
                            : mood == Mood.Angry ? 390 + 215 * arc + 24 * Math.Sin(85 * t)
                            : mood == Mood.Poke ? 440 + 245 * arc : 402 + 362 * x;
                        phase += Tau * frequency / Rate;
                        sample = .19 * arc * (.72 * Math.Sin(phase) + .2 * Math.Sin(2 * phase)
                            + .08 * Math.Sin(3 * phase) + (mood == Mood.Angry ? .64 : .12) * breath);
                    }
                    double fade = Math.Min(1, Math.Min(i, count - i - 1) / (Rate * .012));
                    writer.Write((short)(sample * fade * 32767 * gain/100.0));
                }
                return stream.ToArray();
            }
        }

        static double Bell(double t,double frequency){
            if(t<0||t>1.04)return 0;
            double a=t*frequency*Tau;
            return .14*Math.Min(1,220*t)*Math.Exp(-4.6*t)*(Math.Sin(a)+.32*Math.Sin(2.01*a)+.16*Math.Sin(3.97*a)*Math.Exp(-8*t));
        }
        static double Pluck(double seconds, double frequencyHz, double duration)
        {
            if (seconds < 0 || seconds >= duration) return 0;
            double phase = seconds * frequencyHz * Tau;
            return .145 * Math.Min(1, 190 * seconds) * Math.Exp(-6 * seconds / duration)
                * (Math.Sin(phase) + .22 * Math.Sin(phase * 2.01));
        }

        public void Dispose(){Clear();}
        void Clear()
        {
            Enabled = false;
            foreach (SoundPlayer player in clips.Values)
            {
                Stream wave = player.Stream;
                player.Dispose();
                wave.Dispose();
            }
            clips.Clear();
        }
    }
}
