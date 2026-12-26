using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Tuanli;

internal static class BobVoiceTests
{
    static void Check(bool pass, string message)
    {
        if (!pass) throw new Exception(message);
    }

    static void CheckCancelled(Task<byte[]> task)
    {
        try { task.GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { return; }
        throw new Exception("Expected voice cancellation.");
    }

    static void Main(string[] args)
    {
        string directory = args.Length == 0 ? "voice/runtime" : args[0];
        using (var missing = new BobVoice(Path.Combine(directory, "missing")))
            Check(!missing.Available, "Missing voice pack incorrectly detected.");

        using (var voice = new BobVoice(directory))
        using (var cancel = new CancellationTokenSource())
        {
            if (!voice.Available && args.Length == 0)
            {
                Console.WriteLine("Offline speech pack absent. Integration tests skipped.");
                return;
            }
            Check(voice.Available, "Incomplete voice pack.");
            string hello = "你好，我是鲍勃。今天过得怎么样？";
            Task<byte[]> work = voice.SynthesizeAsync(hello, cancel.Token);
            Thread.Sleep(100);
            var watch = Stopwatch.StartNew();
            cancel.Cancel();
            CheckCancelled(work);
            Check(watch.ElapsedMilliseconds < 3000, "Slow voice cancellation.");
            CheckCancelled(voice.SynthesizeAsync(hello, cancel.Token));

            var wave = voice.SynthesizeAsync(hello, CancellationToken.None).GetAwaiter().GetResult();
            Check(wave.Length > 16044 && Encoding.ASCII.GetString(wave, 0, 4) == "RIFF" &&
                  Encoding.ASCII.GetString(wave, 8, 4) == "WAVE" &&
                  BitConverter.ToInt32(wave, 4) == wave.Length - 8 &&
                  BitConverter.ToInt16(wave, 20) == 1 && BitConverter.ToInt16(wave, 22) == 1 &&
                  BitConverter.ToInt32(wave, 24) == 8000 && BitConverter.ToInt16(wave, 34) == 16 &&
                  BitConverter.ToInt32(wave, 40) == wave.Length - 44, "Unexpected Mandarin WAV.");
            int voiced = 0;
            for (int i = 44; i < wave.Length; i += 2)
                if (Math.Abs((int)BitConverter.ToInt16(wave, i)) > 200) ++voiced;
            Check(voiced > 2000, "Silent voice.");
            if (args.Length > 1) File.WriteAllBytes(args[1], wave);

            work = voice.SynthesizeAsync(hello, CancellationToken.None);
            Thread.Sleep(100);
            voice.Dispose();
            CheckCancelled(work);
            Check(!voice.Available, "Voice still available after disposal.");
            Console.WriteLine("BobVoice OK. PCM 8000 Hz, {0} bytes, {1} non-silent samples. Stop and disposal passed.", wave.Length, voiced);
        }
    }
}
