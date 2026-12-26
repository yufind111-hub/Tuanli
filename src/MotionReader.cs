using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Tuanli {
    internal static class MotionReader {
        internal static double Read(string path,string tool,CancellationToken token,Action<Bitmap,double> take){
            path=Path.GetFullPath(path);
            if(path.StartsWith(@"\\")||!File.Exists(path)||new FileInfo(path).Length>160L*1024*1024)
                throw new InvalidDataException("请选择本机 160 MB 以内的视频或动图。");
            token.ThrowIfCancellationRequested();
            switch(Path.GetExtension(path).ToLowerInvariant()){
                case ".mp4": WalkReader.Read(path,take,token,15);return 0;
                case ".gif": return Gif(path,token,take);
                case ".webm":
                    if(!ValidTool(tool))throw new InvalidDataException("首次导入 WebM 请先选择本机的 ffmpeg.exe。");
                    int frames=Decode(path,tool,"libvpx-vp9",token,take);
                    if(frames==0)frames=Decode(path,tool,"libvpx",token,take);
                    if(frames==0)throw new InvalidDataException("解码失败，请确认视频为 VP9 或 VP8，且 FFmpeg 支持 libvpx。");
                    return frames/24.0;
                default:throw new InvalidDataException("支持透明 GIF、WebM 和绿幕 MP4。");
            }
        }
        static double Gif(string path,CancellationToken token,Action<Bitmap,double> take){
            using(var gif=Image.FromFile(path)){
                if(gif.RawFormat.Guid!=ImageFormat.Gif.Guid||gif.Width>2048||gif.Height>2048)
                    throw new InvalidDataException("请用宽高均不超过 2048 的 GIF。");
                int n=gif.GetFrameCount(FrameDimension.Time);
                if(n<2||n>360)throw new InvalidDataException("GIF 需要 2 至 360 帧。");
                byte[] delays=null;
                if(Array.IndexOf(gif.PropertyIdList,0x5100)>=0)delays=gif.GetPropertyItem(0x5100).Value;
                double seconds=0;
                for(int i=0;i<n;i++){
                    token.ThrowIfCancellationRequested();
                    gif.SelectActiveFrame(FrameDimension.Time,i);
                    using(var frame=new Bitmap(gif))take(frame,seconds);
                    int delay=delays!=null&&delays.Length>=4*i+4?BitConverter.ToInt32(delays,i*4):10;
                    seconds+=(delay<=0?10:delay)/100.0;
                }
                return seconds;
            }
        }
        internal static bool ValidTool(string path){
            return !String.IsNullOrEmpty(path)&&Path.IsPathRooted(path)&&!path.StartsWith(@"\\")&&
                String.Equals(Path.GetFileName(path),"ffmpeg.exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(path);
        }
        static string Line(Stream stream){
            var line=new StringBuilder();
            for(int i=0;i<128;i++){
                int b=stream.ReadByte();
                if(b<0&&i==0)return null;
                if(b==10)return line.ToString().Trim();
                if(b<0)break;
                line.Append((char)b);
            }
            throw new InvalidDataException("解码器输出错误。");
        }
        static void Stop(Process p){try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
        // Force libvpx to decode the additional WebM alpha plane. No shell,
        // no audio, no network protocols, and no external decoder at playback.
        static int Decode(string path,string tool,string codec,CancellationToken token,Action<Bitmap,double> take){
            var info=new ProcessStartInfo(tool,"-hide_banner -loglevel error -nostdin -protocol_whitelist file,pipe -f matroska -c:v "+codec+
                " -i \""+path+"\" -map 0:v:0 -an -sn -dn -vf fps=24,scale=440:440:force_original_aspect_ratio=decrease -frames:v 361 -pix_fmt rgba -vcodec pam -f image2pipe pipe:1"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(tool)};
            using(var proc=Process.Start(info))
            using(var cancel=token.Register(()=>Stop(proc)))
            using(var timer=new System.Threading.Timer(_=>Stop(proc),null,120000,Timeout.Infinite)){
                int count=0;
                try{
                    proc.BeginErrorReadLine();
                    var stream=proc.StandardOutput.BaseStream;
                    string line;
                    while((line=Line(stream))!=null){
                        token.ThrowIfCancellationRequested();
                        if(line!="P7")throw new InvalidDataException("解码格式错误。");
                        int w=0,h=0,depth=0;
                        for(int j=0;j<12;j++){
                            line=Line(stream);
                            if(line==null||j==11)throw new EndOfStreamException();
                            if(line=="ENDHDR")break;
                            if(line.StartsWith("WIDTH "))w=Int32.Parse(line.Substring(6));
                            if(line.StartsWith("HEIGHT "))h=Int32.Parse(line.Substring(7));
                            if(line.StartsWith("DEPTH "))depth=Int32.Parse(line.Substring(6));
                        }
                        if(w<2||w>440||h<2||h>440||depth!=4)throw new InvalidDataException("透明帧格式无效。");
                        var bytes=new byte[w*h*4];
                        int at=0;
                        while(at<bytes.Length){
                            int n=stream.Read(bytes,at,bytes.Length-at);
                            if(n==0)throw new EndOfStreamException();
                            at+=n;
                        }
                        for(int i=0;i<bytes.Length;i+=4){byte r=bytes[i];bytes[i]=bytes[i+2];bytes[i+2]=r;}
                        using(var frame=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
                            var bits=frame.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
                            try{Marshal.Copy(bytes,0,bits.Scan0,bytes.Length);}finally{frame.UnlockBits(bits);}
                            take(frame,count/24.0);
                        }
                        count++;
                    }
                    proc.WaitForExit();token.ThrowIfCancellationRequested();
                    if(proc.ExitCode!=0&&count!=0)throw new InvalidDataException("视频解码中断，请重新导出。");
                    return count;
                }finally{Stop(proc);}
            }
        }
    }
}
