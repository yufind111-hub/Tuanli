// Compile with src/Brain.cs and src/Sounds.cs. Runs without touching the desktop or audio device.
using System;
using System.Collections.Generic;
using Tuanli;

internal static class BrainTests
{
    static void Require(bool ok, string reason)
    {
        if (!ok) throw new Exception(reason);
    }

    static void Gestures()
    {
        using (Brain b = new Brain())
        {
            Require(!b.Sound && b.State == Mood.Idle, "quiet first start");
            b.Stroke(20);
            b.Tick(.5);
            b.Stroke(20);
            Require(b.State == Mood.Idle, "isolated short movements are not a caress");
            b.Stroke(18);
            Require(b.State == Mood.Pet, "distance-based caress");
            for (int i = 0; i < 120; i++) { b.Stroke(4); b.Tick(.025); }
            Require(b.State == Mood.Pet && b.Progress == .5, "hold pose while continuously petting");
            b.Tick(.82);
            Require(b.State == Mood.Happy, "caress reward");
            b.Tick(1.4);
            b.Poke();
            Require(b.State == Mood.Poke, "first poke");
            b.Tick(1.41);
            b.Poke();
            Require(b.State == Mood.Poke, "poke counter reset");
            b.Tick(.21);
            b.Poke();
            Require(b.State == Mood.Sad, "second poke");
            b.Tick(.1);
            b.Poke();
            b.Tick(.44);
            b.Poke();
            Require(b.State == Mood.Angry && b.Progress > .3, "repeated pokes must not stall the swat");
            b.Feed();
            b.Tick(.45);
            b.Mouse(true);
            b.Stroke(150);
            b.Key();
            b.Feed();
            Require(b.State == Mood.Feed && b.Progress > .16, "one uninterrupted meal");
            b.Tick(2.4);
            Require(b.State == Mood.Happy && b.Progress > 0, "meal carries excess time to happy animation");
            b.Tick(1.5);
            Require(b.State == Mood.Idle, "back to desk");
            b.Drag(true);
            b.Feed();
            b.Poke();
            b.Nap();
            b.Tick(130);
            Require(b.State == Mood.Drag, "drag has priority");
            b.Drag(false);
            Require(b.State == Mood.Idle, "drop");
        }
    }

    static void Sleep()
    {
        using (Brain b = new Brain())
        {
            b.Nap();
            b.Tick(.2);
            b.Mouse(true);
            b.Key();
            Require(b.State == Mood.Yawn && b.Sleeping, "nap ignores residual menu selection events");
            b.Tick(1.4);
            Require(b.Drowsiness > .2 && b.Drowsiness < .8, "gradual descent");
            b.Tick(.45);
            b.Stroke(120);
            b.Mouse(true);
            b.Key();
            Require(b.State == Mood.Sleep && b.Drowsiness == 1, "sleep after yawn");
            b.Tick(.6);
            b.Mouse(false);
            b.Tick(1);
            b.Mouse(false);
            Require(b.State == Mood.Sleep, "ignore pointer jitter");
            for (int i = 0; i < 5; i++) { b.Tick(.045); b.Mouse(false); }
            Require(b.State == Mood.Wake, "sustained movement wakes cat");
            b.Tick(1);
            b.Nap();
            b.Tick(2);
            b.Poke();
            Require(b.State == Mood.Wake && !b.Sleeping && b.Drowsiness == 1, "direct poke bypasses grace period");
            b.Tick(.1);
            Require(b.Drowsiness > 0 && b.Drowsiness < .4, "quick rise");
            b.Tick(.9);
            b.SleepAfter = 5;
            for (int i = 0; i < 12; i++) { b.Key(); b.Tick(1); }
            Require(b.State == Mood.Idle, "active typing defers sleep");
            b.Tick(4.1);
            Require(b.State == Mood.Yawn, "automatic yawn");
            b.Tick(1.85);
            Require(b.State == Mood.Sleep, "automatic nap");
            b.Key();
            Require(b.State == Mood.Wake, "keystroke immediately wakes auto-napping cat");
            b.Tick(1);
            b.Tick(8);
            Require(b.State == Mood.Sleep, "long frame skips completed yawn");
            b.Wake();
            Require(b.State == Mood.Wake, "explicit wake");
        }
    }

    static void Paws()
    {
        using (Brain b = new Brain())
        {
            b.Key();
            b.Tick(.055);
            Require(b.LeftTap > .95 && b.RightTap == 0, "left paw");
            b.Tick(.14);
            b.Key();
            b.Tick(.055);
            Require(b.LeftTap == 0 && b.RightTap > .95, "right paw alternates");
            b.Mouse(true);
            b.Tick(.145);
            Require(b.MousePress > .95 && b.MouseReach > .95, "mouse click at end of reach");
            for (int i = 0; i < 14; i++)
            {
                b.Mouse(false);
                b.Key();
                b.Tick(.055);
                Require(b.LeftTap > .95 && b.RightTap == 0, "type with free paw");
                b.Tick(.11);
            }
            b.Tick(.75);
            Require(b.LeftTap + b.RightTap + b.MousePress + b.MouseReach == 0, "release");
        }
    }

    static void Idle()
    {
        using (Brain b = new Brain(new Random(7)))
        {
            b.SleepAfter = 0;
            bool blinked = false;
            var observed = new HashSet<Mood>();
            for (int i = 0; i < 36000; i++)
            {
                b.Tick(.02);
                observed.Add(b.State);
                blinked |= b.Blink > .9;
                Require(Math.Abs(b.GazeX) <= 1 && Math.Abs(b.GazeY) <= 1, "gaze range");
                Require(b.Progress >= 0 && b.Progress <= 1, "progress range");
            }
            Require(!observed.Contains(Mood.Sleep), "disable automatic sleep");
            Require(blinked && observed.Contains(Mood.Look) && observed.Contains(Mood.Lick)
                && observed.Contains(Mood.Yawn), "varied idle routine");
        }
    }

    static void CheckAudio()
    {
        foreach (Mood cue in new[] { Mood.Pet, Mood.Sad, Mood.Poke, Mood.Happy, Mood.Angry, Mood.Wake, Mood.Feed })
        {
            byte[] wav = Sounds.Synthesize(cue);
            Require(BitConverter.ToInt32(wav, 4) == wav.Length - 8 && BitConverter.ToInt32(wav, 40) == wav.Length - 44,
                    "RIFF sizes");
            Require(BitConverter.ToInt32(wav, 24) == 22050 && BitConverter.ToInt16(wav, 34) == 16, "PCM format");
            int peak = 0;
            for (int i = 44; i < wav.Length; i += 2)
                peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(wav, i)));
            Require(peak > 1000 && peak < 20000, "audio headroom for " + cue);
            Require(BitConverter.ToInt16(wav, 44) == 0 && BitConverter.ToInt16(wav, wav.Length - 2) == 0,
                "fade endpoints");
        }
    }

    static void Main()
    {
        Gestures();
        Sleep();
        Paws();
        Idle();
        CheckAudio();
        Console.WriteLine("Tuanli: gestures, sleep, paws, idle actions and audio synthesis passed.");
    }
}
