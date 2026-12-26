using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Tuanli
{
    internal sealed class BobVoice : IDisposable
    {
        private readonly string directory;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly object sync = new object();
        private volatile bool disposed;
        private const string Worker = "TuanliVoice650.exe";
        private static readonly string[] RequiredFiles = {
            "sherpa-onnx.dll", "sherpa-onnx-c-api.dll", "onnxruntime.dll",
            "model.onnx", "lexicon.txt", "tokens.txt", "phone.fst", "date.fst", "number.fst"
        };

        public BobVoice(string runtimeDirectory)
        {
            directory = Path.GetFullPath(runtimeDirectory);
        }

        public bool Available
        {
            get
            {
                if (disposed || !Environment.Is64BitOperatingSystem) return false;
                foreach (string file in RequiredFiles)
                    if (!File.Exists(Path.Combine(directory, file))) return false;
                return true;
            }
        }

        public Task<byte[]> SynthesizeAsync(string text,CancellationToken token){
            return SynthesizeAsync(text,token,LocalTone.DefaultFor("bob"));
        }

        internal async Task<byte[]> SynthesizeAsync(string text,CancellationToken token,LocalTone tone)
        {
            token.ThrowIfCancellationRequested();
            if (String.IsNullOrWhiteSpace(text) || text.Length > 512 || text.IndexOf('\0') >= 0)
                throw new ArgumentException("请提供不超过 512 个字符的朗读内容。", "text");

            CancellationTokenSource linked;
            lock (sync)
            {
                if (disposed) throw new ObjectDisposedException("BobVoice");
                linked = CancellationTokenSource.CreateLinkedTokenSource(token, lifetime.Token);
            }

            using (linked)
            {
                tone.Check();
                linked.CancelAfter(TimeSpan.FromSeconds(45));
                return await Task.Run(() => Synthesize(text, linked.Token,tone.Id,tone.Speed,tone.Pitch,tone.Muffle), linked.Token).ConfigureAwait(false);
            }
        }

        private static void Stop(Process process)
        {
            try { if (!process.HasExited) process.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        private static readonly object workerLock=new object();
        private string PrepareWorker(){
            string path=Path.Combine(directory,Worker);
            lock(workerLock){
                using(var source=typeof(BobVoice).Assembly.GetManifestResourceStream(Worker))
                using(var buffer=new MemoryStream()){
                    source.CopyTo(buffer);
                    byte[] data=buffer.ToArray();
                    if(File.Exists(path)&&new FileInfo(path).Length==data.Length&&
                        System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(path),data))return path;
                    string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try{
                        File.WriteAllBytes(temp,data);
                        if(File.Exists(path))File.Replace(temp,path,null);
                        else File.Move(temp,path);
                    }finally{if(File.Exists(temp))File.Delete(temp);}
                }
            }
            return path;
        }
        private byte[] Synthesize(string text, CancellationToken token,int speaker,int speed,float pitch,int muffle)
        {
            token.ThrowIfCancellationRequested();
            if (!Available) throw new InvalidOperationException("本地中文语音包未就绪。");
            int pitchMilli = (int)Math.Round(pitch * 1000f);
            var info = new ProcessStartInfo(PrepareWorker(),
                speaker+" "+speed+" "+pitchMilli.ToString(System.Globalization.CultureInfo.InvariantCulture)+" "+muffle)
            {
                WorkingDirectory = directory,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            // Private pipes keep messages out of process arguments, log files and temporary WAVs.
            using (var process = Process.Start(info))
            using (var output = new MemoryStream())
            using (token.Register(() => Stop(process)))
            {
                try
                {
                    process.BeginErrorReadLine();
                    byte[] input = Encoding.UTF8.GetBytes(text);
                    using (Stream stdin = process.StandardInput.BaseStream)
                        stdin.Write(input, 0, input.Length);

                    byte[] buffer = new byte[16384];
                    Stream stdout = process.StandardOutput.BaseStream;
                    int read;
                    while ((read = stdout.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (output.Length + read > 16000044) throw new InvalidDataException();
                        output.Write(buffer, 0, read);
                    }
                    process.WaitForExit();
                    byte[] wave = output.ToArray();
                    if (process.ExitCode != 0 || wave.Length < 46 ||
                        Encoding.ASCII.GetString(wave, 0, 4) != "RIFF" ||
                        Encoding.ASCII.GetString(wave, 8, 8) != "WAVEfmt " ||
                        BitConverter.ToInt32(wave, 40) != wave.Length - 44)
                        throw new InvalidDataException("本地中文语音合成失败。");
                    return wave;
                }
                finally
                {
                    Stop(process);
                    token.ThrowIfCancellationRequested();
                }
            }
        }

        public void Dispose()
        {
            lock (sync)
            {
                if (disposed) return;
                disposed = true;
                lifetime.Cancel();
                lifetime.Dispose();
            }
        }
    }
}
