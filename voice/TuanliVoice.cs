using System;
using System.IO;
using System.Text;
using SherpaOnnx;

// One utterance per process. Native code and its memory stay isolated from the desktop app.
// args: <speaker> <speed> [pitchMilli] [muffle]
//   pitchMilli  1000..2000  音高倍率（×1000）。先按 1/倍率 拉长合成，再重采样回原长，
//                           于是音高上去、语速不变，输出仍是 8 kHz。
//   muffle      0..100      「嘴里含东西」强度：闷共鸣 + 瞬态抹平 + 腔内短反射。
internal static class TuanliVoice
{
    private const int Rate = 8000;

    private static int Main(string[] args)
    {
        try
        {
            int speaker=10,speed=100,pitch=1000,muffle=0;
            if(args.Length!=0){
                if(args.Length<2||args.Length>4)return 2;
                if(!int.TryParse(args[0],out speaker)||!int.TryParse(args[1],out speed))return 2;
                if(args.Length>2&&!int.TryParse(args[2],out pitch))return 2;
                if(args.Length>3&&!int.TryParse(args[3],out muffle))return 2;
                if(speaker<0||speaker>=174||speed<50||speed>200||pitch<1000||pitch>2000||
                    muffle<0||muffle>100)return 2;
            }
            using (var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8))
            {
                var text = input.ReadToEnd().Trim();
                if (text.Length == 0 || text.Length > 512) return 2;
                float shift = pitch / 1000f;
                var config = new OfflineTtsConfig();
                config.Model.NumThreads = 2;
                config.Model.Provider = "cpu";
                config.Model.Vits.Model = "model.onnx";
                config.Model.Vits.Tokens = "tokens.txt";
                config.Model.Vits.Lexicon = "lexicon.txt";
                config.Model.Vits.NoiseScale = 0.55f;
                config.Model.Vits.NoiseScaleW = 0.55f;
                config.Model.Vits.LengthScale = 1;
                config.MaxNumSentences = 1;
                config.SilenceScale = 0.2f;
                config.RuleFsts = "phone.fst,date.fst,number.fst";
                using (var tts = new OfflineTts(config))
                {
                    // 拉长到 shift 倍再压缩回去：音高 ×shift，时长不变
                    var audio = tts.Generate(text, (speed / 100f) / shift, speaker);
                    try
                    {
                        if (audio.NumSamples <= 0 || audio.NumSamples > 8000000) return 3;
                        WriteWave(Shape(audio.Samples, shift, muffle), Rate);
                    }
                    finally { audio.Dispose(); }
                }
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.GetType().Name);
            return 1;
        }
    }

    // 音高搬移 + 含东西处理，始终保持 8 kHz 单声道输出。
    private static float[] Shape(float[] source, float shift, int muffle)
    {
        if (shift <= 1.001f && muffle == 0) return source;
        float[] x = (float[])source.Clone();
        if (shift > 1.001f)
        {
            // 重采样前先挡住 > 3900/shift 的部分，否则下采样会折返成沙声
            Lowpass(x, 3900.0 / shift);
            int target = (int)(x.Length / shift);
            if (target < 1) target = 1;
            x = Resample(x, target);
        }
        if (muffle > 0)
        {
            float m = muffle / 100f;
            Peaking(x, 700, 2.0, 4.0 * m);   // 口腔被占据后的闷共鸣
            Transient(x, 0.75f * m);         // p/b/t/d 的喷气被抹平
            Echo(x, 0.11f * m);              // 声音在嘴里多反射一次
        }
        float peak = 0;
        for (int i = 0; i < x.Length; i++) { float a = Math.Abs(x[i]); if (a > peak) peak = a; }
        if (peak > 0.92f)
        {
            float g = 0.92f / peak;
            for (int i = 0; i < x.Length; i++) x[i] *= g;
        }
        return x;
    }

    private static float[] Resample(float[] x, int n)
    {
        var y = new float[n];
        double step = (double)x.Length / n;
        for (int i = 0; i < n; i++)
        {
            double t = i * step;
            int k = (int)t;
            double f = t - k;
            float a = x[k];
            float b = k + 1 < x.Length ? x[k + 1] : a;
            y[i] = (float)(a + (b - a) * f);
        }
        return y;
    }

    private static void Lowpass(float[] x, double f0)
    {
        double w0 = 2 * Math.PI * f0 / Rate, cw = Math.Cos(w0), sw = Math.Sin(w0);
        double alpha = sw / (2 * 0.707);
        double a0 = 1 + alpha;
        double b0 = (1 - cw) / 2 / a0, b1 = (1 - cw) / a0, b2 = (1 - cw) / 2 / a0;
        double a1 = -2 * cw / a0, a2 = (1 - alpha) / a0;
        double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double xi = x[i];
            double yi = b0 * xi + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = xi; y2 = y1; y1 = yi;
            x[i] = (float)yi;
        }
    }

    private static void Peaking(float[] x, double f0, double q, double gainDb)
    {
        if (gainDb <= 0.01) return;
        double A = Math.Pow(10, gainDb / 40);
        double w0 = 2 * Math.PI * f0 / Rate, cw = Math.Cos(w0), sw = Math.Sin(w0);
        double alpha = sw / (2 * q);
        double a0 = 1 + alpha / A;
        double b0 = (1 + alpha * A) / a0, b1 = -2 * cw / a0, b2 = (1 - alpha * A) / a0;
        double a1 = -2 * cw / a0, a2 = (1 - alpha / A) / a0;
        double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double xi = x[i];
            double yi = b0 * xi + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = xi; y2 = y1; y1 = yi;
            x[i] = (float)yi;
        }
    }

    private static void Transient(float[] x, float strength)
    {
        if (strength <= 0.01f) return;
        float att = (float)(1 - Math.Exp(-1.0 / (0.009 * Rate)));
        float rel = (float)(1 - Math.Exp(-1.0 / (0.045 * Rate)));
        float env = 0;
        for (int i = 0; i < x.Length; i++)
        {
            float a = Math.Abs(x[i]);
            env += (a - env) * (a > env ? att : rel);
            float ratio = (env + 0.015f) / (a + 0.015f);
            float g = (float)Math.Pow(Math.Min(1f, ratio), strength);
            x[i] *= g;
        }
    }

    private static void Echo(float[] x, float wet)
    {
        if (wet <= 0.001f) return;
        var y = (float[])x.Clone();
        int d1 = (int)(0.023 * Rate), d2 = (int)(0.031 * Rate);
        for (int i = d2; i < x.Length; i++)
            y[i] += 0.55f * wet * x[i - d1] + 0.45f * wet * x[i - d2];
        Array.Copy(y, x, x.Length);
    }

    private static void WriteWave(float[] samples, int rate)
    {
        using (var writer = new BinaryWriter(new BufferedStream(Console.OpenStandardOutput(), 32768)))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + samples.Length * 2);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(samples.Length * 2);
            foreach (float sample in samples)
                writer.Write((short)Math.Max(-32768f, Math.Min(32767f, 32767f * sample)));
        }
    }
}
