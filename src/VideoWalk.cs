using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Threading;

namespace Tuanli {
    internal sealed partial class Brain {
        internal VideoWalk WalkMovie;
        internal double MovieTime;
        internal void SetMovie(VideoWalk clip){
            if(WalkMovie!=null&&WalkMovie!=clip)WalkMovie.Dispose();
            WalkMovie=clip;MovieTime=0;
        }
    }

    // A single canvas for the entire shot preserves the recorded bounce and
    // the position of a planted foot. Never auto-crop individual frames.
    internal sealed partial class VideoWalk : IDisposable {
        const int Magic=0x314B5754,Limit=432;
        readonly List<Bitmap> pictures=new List<Bitmap>();
        internal int First,Last,Distance=64,Cycles=1;
        internal bool Left;
        internal double Seconds;
        internal int Count {get{return pictures.Count;}}
        internal double Duration {get{return Seconds*(Last-First+1)/Count;}}
        internal Gait Gait {get{return new Gait(Distance,Duration/Cycles);}}
        internal int Index(double elapsed){
            if(Tracked){
                double t=Math.Max(0,elapsed)/Duration;
                return Contacts.Frames[Contacts.Slot(t-Math.Floor(t))];
            }
            return First+(int)(Math.Max(0,elapsed)*Count/Seconds)%(Last-First+1);
        }
        internal void Draw(Graphics g,int frame,bool left,float cx,float floor,float maxW,float maxH){
            var pic=pictures[frame];
            float scale=Math.Min(maxW/pic.Width,maxH/pic.Height);
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.TranslateTransform(cx,floor+(Tracked?Contacts.Ground[frame]*scale:0));
            g.ScaleTransform(left==Left?scale:-scale,scale);
            g.DrawImage(pic,-pic.Width*.5f,-pic.Height,pic.Width,pic.Height);
            g.Restore(state);
        }
        internal static VideoWalk Import(string path,int tolerance,CancellationToken token,Action<int> progress){
            var clip=new VideoWalk();
            Rectangle common=Rectangle.Empty;
            double last=0;
            try{
                WalkReader.Read(path,(source,t)=>{
                    if(clip.Count>=192)throw new InvalidDataException("最多处理 192 帧。");
                    double scale=Math.Min(1,Limit/(double)Math.Max(source.Width,source.Height));
                    var frame=new Bitmap((int)Math.Round(scale*source.Width),(int)Math.Round(scale*source.Height),PixelFormat.Format32bppArgb);
                    clip.pictures.Add(frame);
                    using(var g=Graphics.FromImage(frame)){
                        g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                        g.DrawImage(source,0,0,frame.Width,frame.Height);
                    }
                    Rectangle area=Key(frame,tolerance);
                    common=common.IsEmpty?area:Rectangle.Union(common,area);
                    last=t;
                    if(progress!=null&&clip.Count%6==0)progress(clip.Count);
                },token);
                if(clip.Count<5||last<.15)throw new InvalidDataException("片段太短，请选择至少 0.3 秒的完整步态。");
                clip.Seconds=Math.Min(8,last*clip.Count/(clip.Count-1));
                clip.Last=clip.Count-1;clip.Cycles=Math.Max(1,(int)Math.Round(clip.Seconds/.88));
                common.Inflate(2,1);common.Intersect(new Rectangle(Point.Empty,clip.pictures[0].Size));
                for(int n=0;n<clip.Count;n++){
                    token.ThrowIfCancellationRequested();
                    var old=clip.pictures[n];
                    clip.pictures[n]=old.Clone(common,PixelFormat.Format32bppArgb);
                    old.Dispose();
                }
                clip.PrepareContacts();
                return clip;
            }catch{clip.Dispose();throw;}
        }
        internal static Rectangle Key(Bitmap image,int tolerance){
            int w=image.Width,h=image.Height;
            var bits=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
            try{
                int[] pixels=new int[w*h];
                Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);
                int minX=w,minY=h,maxX=-1,maxY=-1,solid=0,clear=0;
                int low=Math.Max(4,Math.Min(tolerance,90));
                for(int i=0;i<pixels.Length;i++){
                    int p=pixels[i],r=(p>>16)&255,g=(p>>8)&255,b=p&255;
                    int excess=g-Math.Max(r,b);
                    int alpha=255-Math.Min(255,Math.Max(0,excess-low)*255/48);
                    if(alpha<12){pixels[i]=0;clear++;continue;}
                    if(excess>0)g=Math.Min(g,Math.Max(r,b)+low/3);
                    pixels[i]=(alpha<<24)|(r<<16)|(g<<8)|b;
                    if(alpha<128)continue;
                    solid++;
                    int x=i%w,y=i/w;
                    if(x<minX)minX=x;if(x>maxX)maxX=x;
                    if(y<minY)minY=y;if(y>maxY)maxY=y;
                }
                if(clear<pixels.Length/12)throw new InvalidDataException("绿幕不足，请使用纯绿色背景，或降低保绿阈值。");
                if(solid<Math.Max(64,pixels.Length/400))throw new InvalidDataException("有一帧没有可见角色，请去掉空镜头。");
                // H.264 chroma subsampling can tint warm opaque edges even when
                // green is below red. Only desaturate the narrow key boundary.
                if(low<50){
                    for(int y=1;y<h-1;y++)for(int i=y*w+1;i<(y+1)*w-1;i++){
                        int p=pixels[i];if(p==0)continue;
                        if((p>>24)==-1&&pixels[i-1]!=0&&pixels[i+1]!=0&&pixels[i-w]!=0&&pixels[i+w]!=0)continue;
                        int r=(p>>16)&255,g=(p>>8)&255,b=p&255;
                        int neutral=(r*3+b*2)/5;
                        if(g>neutral)pixels[i]=(p&~0xff00)|(neutral<<8);
                    }
                }
                Marshal.Copy(pixels,0,bits.Scan0,pixels.Length);
                return Rectangle.FromLTRB(minX,minY,maxX+1,maxY+1);
            }finally{image.UnlockBits(bits);}
        }
        // Only post-key RGBA frames and playback settings persist. Never copy
        // the video, soundtrack or source path into the role's saved data.
        static string FileFor(string home,string id){
            if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"\A[a-z0-9-]{1,80}\z"))throw new InvalidDataException();
            return Path.Combine(home,"Walks",id+".walk");
        }
        internal static void Store(string home,string id,VideoWalk clip){
            string path=FileFor(home,id);
            if(clip==null){if(File.Exists(path))File.Delete(path);return;}
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var output=new BinaryWriter(new DeflateStream(file,CompressionLevel.Fastest))){
                    var shape=clip.pictures[0].Size;
                    output.Write(Magic);output.Write(shape.Width);output.Write(shape.Height);
                    output.Write(clip.Count);output.Write(clip.Seconds);
                    output.Write(clip.First);output.Write(clip.Last);output.Write(clip.Left);
                    output.Write(clip.Distance);output.Write(clip.Cycles);
                    var bytes=new byte[shape.Width*shape.Height*4];
                    foreach(var frame in clip.pictures){
                        var data=frame.LockBits(new Rectangle(Point.Empty,shape),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                        try{Marshal.Copy(data.Scan0,bytes,0,bytes.Length);}
                        finally{frame.UnlockBits(data);}
                        output.Write(bytes);
                    }
                    output.Write(Magic);
                    output.Write(clip.Stabilize);
                }
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        internal static VideoWalk Load(string home,string id){
            string path=FileFor(home,id);
            if(!File.Exists(path))return null;
            var clip=new VideoWalk();
            try{
                using(var input=new BinaryReader(new DeflateStream(File.OpenRead(path),CompressionMode.Decompress))){
                    if(input.ReadInt32()!=Magic)throw new InvalidDataException();
                    int w=input.ReadInt32(),h=input.ReadInt32(),n=input.ReadInt32();
                    clip.Seconds=input.ReadDouble();clip.First=input.ReadInt32();clip.Last=input.ReadInt32();
                    clip.Left=input.ReadBoolean();clip.Distance=input.ReadInt32();clip.Cycles=input.ReadInt32();
                    if(w<1||w>Limit||h<1||h>Limit||n<5||n>192||!(clip.Seconds>=.15&&clip.Seconds<=8)||
                       clip.First<0||clip.Last>=n||clip.Last-clip.First<3||clip.Distance<24||clip.Distance>180||
                       clip.Cycles<1||clip.Cycles>16||clip.Gait.Seconds<.15)throw new InvalidDataException();
                    for(int i=0;i<n;i++){
                        var bytes=input.ReadBytes(w*h*4);
                        if(bytes.Length!=w*h*4)throw new EndOfStreamException();
                        var frame=new Bitmap(w,h,PixelFormat.Format32bppArgb);clip.pictures.Add(frame);
                        var data=frame.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
                        try{Marshal.Copy(bytes,0,data.Scan0,bytes.Length);}
                        finally{frame.UnlockBits(data);}
                    }
                    if(input.ReadInt32()!=Magic)throw new InvalidDataException();
                    // 6.2.0 and 6.2.1 have no trailing playback preference.
                    clip.Stabilize=input.BaseStream.ReadByte()!=0;
                }
                clip.PrepareContacts();
                return clip;
            }catch{clip.Dispose();throw;}
        }
        public void Dispose(){foreach(var f in pictures)f.Dispose();pictures.Clear();}
    }
}
