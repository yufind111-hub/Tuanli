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
        private const string Worker = "TuanliVoice.exe";
        private static readonly string[] RequiredFiles = {
            Worker, "sherpa-onnx.dll", "sherpa-onnx-c-api.dll", "onnxruntime.dll",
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

        public async Task<byte[]> SynthesizeAsync(string text, CancellationToken token)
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
                linked.CancelAfter(TimeSpan.FromSeconds(45));
                return await Task.Run(() => Synthesize(text, linked.Token), linked.Token).ConfigureAwait(false);
            }
        }

        private static void Stop(Process process)
        {
            try { if (!process.HasExited) process.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        private byte[] Synthesize(string text, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (!Available) throw new InvalidOperationException("本地中文语音包未就绪。");
            var info = new ProcessStartInfo(Path.Combine(directory, Worker))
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
