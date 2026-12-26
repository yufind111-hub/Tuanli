using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Tuanli {
    // Indexed, independently compressed RGBA frames. Decode at most one frame per
    // draw and keep a constant crop for the whole shot, including its bounce.
    internal sealed class MotionClip : IDisposable {
        const int Magic=0x31434D54, MaxSide=440, MaxFrames=360;
        const long MaxFile=220L*1024*1024;
        readonly FileStream stream;
        readonly long[] offsets;
        readonly double[] times;
        readonly Rectangle bounds;
        readonly Bitmap image;
        readonly byte[] pixels;
        int current=-1;
        internal int Count {get{return times.Length;}}
        internal double Duration {get;private set;}
        internal Size Size {get{return bounds.Size;}}
        internal MotionClip(string path){
            stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            try{
                var r=new BinaryReader(stream);
                if(stream.Length>MaxFile||r.ReadInt32()!=Magic)throw new InvalidDataException();
                int w=r.ReadInt32(),h=r.ReadInt32(),n=r.ReadInt32();
                Duration=r.ReadDouble();
                bounds=new Rectangle(r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32());
                if(w<2||w>MaxSide||h<2||h>MaxSide||n<2||n>MaxFrames||!(Duration>=.08&&Duration<=15.05)
                    ||bounds.Width<1||bounds.Height<1||bounds.Width>w||bounds.Height>h||bounds.X<0||bounds.Y<0||
                    bounds.X>w-bounds.Width||bounds.Y>h-bounds.Height)throw new InvalidDataException();
                offsets=new long[n];times=new double[n];
                for(int i=0;i<n;i++){
                    double t=times[i]=r.ReadDouble();int length=r.ReadInt32();
                    if(!(t>=0&&t<Duration)||(i==0?t!=0:t<=times[i-1])||length<=0||length>w*h*4+4096)throw new InvalidDataException();
                    offsets[i]=stream.Position;
                    stream.Seek(length,SeekOrigin.Current);
                }
                if(stream.Position!=stream.Length)throw new InvalidDataException();
                pixels=new byte[w*h*4];image=new Bitmap(w,h,PixelFormat.Format32bppArgb);
            }catch{stream.Dispose();throw;}
        }
        internal int Index(double time){
            int i=Array.BinarySearch(times,Math.Max(0,time)%Duration);
            return i>=0?i:Math.Max(0,~i-1);
        }
        internal double TimeAt(int frame){return times[frame];}
        internal void Draw(Graphics g,int i,RectangleF area,bool fullCanvas=false){
            if(current!=i){
                stream.Position=offsets[i];
                using(var z=new DeflateStream(stream,CompressionMode.Decompress,true)){
                    int at=0;
                    while(at<pixels.Length){
                        int n=z.Read(pixels,at,pixels.Length-at);
                        if(n==0)throw new InvalidDataException("动作帧不完整。");
                        at+=n;
                    }
                }
                var bits=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
                try{Marshal.Copy(pixels,0,bits.Scan0,pixels.Length);}finally{image.UnlockBits(bits);}
                current=i;
            }
            Rectangle crop=fullCanvas?new Rectangle(Point.Empty,image.Size):bounds;
            float scale=Math.Min(area.Width/crop.Width,area.Height/crop.Height);
            float w=crop.Width*scale,h=crop.Height*scale;
            var state=g.Save();
            try{
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(image,new RectangleF(area.X+(area.Width-w)/2,area.Bottom-h,w,h),crop,GraphicsUnit.Pixel);
            }finally{g.Restore(state);}
        }
        public void Dispose(){image.Dispose();stream.Dispose();}
        static Rectangle FindSubject(Bitmap frame,bool green,int threshold,byte[] data){
            Rectangle result=green?VideoWalk.Key(frame,threshold):Rectangle.Empty;
            var bits=frame.LockBits(new Rectangle(Point.Empty,frame.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try{Marshal.Copy(bits.Scan0,data,0,data.Length);}finally{frame.UnlockBits(bits);}
            if(green)return result;
            int l=frame.Width,t=frame.Height,r=-1,b=-1,clear=0;
            for(int i=3;i<data.Length;i+=4){
                if(data[i]<12){clear++;continue;}
                int x=(i/4)%frame.Width,y=(i/4)/frame.Width;
                l=Math.Min(l,x);t=Math.Min(t,y);r=Math.Max(r,x);b=Math.Max(b,y);
            }
            if(clear<data.Length/400)throw new InvalidDataException("没有检测到透明背景。绿幕视频请选择绿幕模式，普通背景请先抠像。");
            return r<0?Rectangle.Empty:Rectangle.FromLTRB(l,t,r+1,b+1);
        }
        internal static void Import(string source,string destination,string ffmpeg,int threshold,CancellationToken token,Action<int> report){
            string tmp=destination+"."+Guid.NewGuid().ToString("N")+".part";
            try{
                using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
                using(var writer=new BinaryWriter(file)){
                    file.Position=40;
                    int count=0,w=0,h=0;
                    Rectangle common=Rectangle.Empty;
                    double last=-1;
                    byte[] bytes=null;
                    double end=MotionReader.Read(source,ffmpeg,token,(raw,time)=>{
                        token.ThrowIfCancellationRequested();
                        if(count>=MaxFrames||time>=15)throw new InvalidDataException("请截取 15 秒以内的动作。");
                        if(time<=last)return;
                        double scale=Math.Min(1,MaxSide/(double)Math.Max(raw.Width,raw.Height));
                        int width=Math.Max(2,(int)Math.Round(raw.Width*scale)),height=Math.Max(2,(int)Math.Round(raw.Height*scale));
                        if(count==0){w=width;h=height;bytes=new byte[w*h*4];}
                        if(width!=w||height!=h)throw new InvalidDataException("画面尺寸发生变化。");
                        using(var frame=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
                            using(var g=Graphics.FromImage(frame)){
                                g.CompositingMode=CompositingMode.SourceCopy;
                                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                                g.DrawImage(raw,0,0,w,h);
                            }
                            var box=FindSubject(frame,threshold>0,threshold,bytes);
                            if(!box.IsEmpty)common=common.IsEmpty?box:Rectangle.Union(common,box);
                        }
                        last=time;
                        writer.Write(time);long mark=file.Position;writer.Write(0);
                        using(var z=new DeflateStream(file,CompressionLevel.Fastest,true))z.Write(bytes,0,bytes.Length);
                        long pos=file.Position;
                        if(pos>MaxFile)throw new InvalidDataException("缓存超过 220 MB，请缩短视频。");
                        file.Position=mark;writer.Write((int)(pos-mark-4));file.Position=pos;
                        count++;if(report!=null&&count%4==0)report(count);
                    });
                    token.ThrowIfCancellationRequested();
                    if(count<2||common.IsEmpty)throw new InvalidDataException("需要至少两帧动画和可见的角色。");
                    if(end<=0)end=last*count/(count-1);
                    if(end>15.05||end<.08)throw new InvalidDataException("动作长度应在 0.08 到 15 秒之间。");
                    common.Inflate(1,1);common.Intersect(new Rectangle(0,0,w,h));
                    file.Position=0;writer.Write(Magic);writer.Write(w);writer.Write(h);writer.Write(count);
                    writer.Write(end);writer.Write(common.X);writer.Write(common.Y);writer.Write(common.Width);writer.Write(common.Height);
                }
                using(var check=new MotionClip(tmp)){}
                token.ThrowIfCancellationRequested();
                File.Move(tmp,destination);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
}
