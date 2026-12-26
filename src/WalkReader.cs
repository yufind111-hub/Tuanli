using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace Tuanli {
    // Windows Media Foundation synchronous reader, run only on an MTA worker.
    // The unused COM methods preserve the native order without pulling in a SDK.
    internal static class WalkReader {
        const int Video=-4,All=-2;
        [DllImport("mfplat.dll")] static extern int MFStartup(int version,int flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfplat.dll")] static extern int MFCreateAttributes(out Attr attributes,int capacity);
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out Attr media);
        [DllImport("mfreadwrite.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int MFCreateSourceReaderFromURL(string url,Attr attributes,out Reader reader);
        [ComImport,Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Attr {
            void a0();void a1();void a2();void a3();
            [PreserveSig]int Get32(ref Guid key,out int value);
            void Get64(ref Guid key,out long value);
            void a6();void a7();void a8();void a9();void a10();void a11();void a12();void a13();void a14();void a15();void a16();void a17();
            void Set32(ref Guid key,int value);
            void a19();void a20();
            void SetGuid(ref Guid key,ref Guid value);
        }
        [ComImport,Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Reader {
            void r0();void Select(int index,int on);void r2();
            void Current(int index,out Attr type);
            void Set(int index,IntPtr reserved,Attr type);
            void r5();
            void Read(int index,int control,out int actual,out int flags,out long time,out Sample sample);
        }
        [ComImport,Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Sample {
            void s0();void s1();void s2();void s3();void s4();void s5();void s6();
            void s7();void s8();void s9();void s10();void s11();void s12();void s13();
            void s14();void s15();void s16();void s17();void s18();void s19();void s20();
            void s21();void s22();void s23();void s24();void s25();void s26();void s27();
            void s28();void s29();void s30();void s31();void s32();void s33();void s34();
            void s35();void s36();void s37();
            void Contiguous(out Buffer buffer);
        }
        [ComImport,Guid("045fa593-8799-42b8-bc8d-8968c6453507"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Buffer {
            void Lock(out IntPtr data,out int maxSize,out int length);
            void Unlock();
        }
        static void Check(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
        static void Release(object item){if(item!=null)Marshal.ReleaseComObject(item);}
        static Guid processing=new Guid("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d"),
            major=new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"),video=new Guid("73646976-0000-0010-8000-00aa00389b71"),
            subtype=new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),rgb=new Guid("00000016-0000-0010-8000-00aa00389b71"),
            size=new Guid("1652c33d-d6b2-4012-b834-72030849a37d"),stride=new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"),
            rotation=new Guid("c380465d-2271-428c-9b83-ecea3b4a85c1");
        internal static void Read(string path,Action<Bitmap,double> take,CancellationToken token,int maxSeconds=8){
            path=Path.GetFullPath(path);
            if(path.StartsWith(@"\\")||!File.Exists(path)||!String.Equals(Path.GetExtension(path),".mp4",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("请选择本机的 MP4 文件。");
            if(new FileInfo(path).Length>160L*1024*1024)throw new InvalidDataException("请使用 160 MB 以内的短片。");
            Check(MFStartup(0x20070,0));
            Attr options=null,output=null,format=null; Reader reader=null;
            try{
                Check(MFCreateAttributes(out options,1));options.Set32(ref processing,1);
                Check(MFCreateSourceReaderFromURL(path,options,out reader));
                reader.Select(All,0);reader.Select(Video,1);
                Check(MFCreateMediaType(out output));output.SetGuid(ref major,ref video);output.SetGuid(ref subtype,ref rgb);
                reader.Set(Video,IntPtr.Zero,output);
                reader.Current(Video,out format);
                long packed;format.Get64(ref size,out packed);
                int width=(int)(packed>>32),height=(int)packed,pitch,turn;
                if(width<32||height<32||width>4096||height>4096||(long)width*height>9000000)
                    throw new InvalidDataException("视频尺寸不合适，请使用 720p 或 1080p。");
                if(format.Get32(ref stride,out pitch)<0)pitch=-4*width;
                if(format.Get32(ref rotation,out turn)<0)turn=0;
                if(Math.Abs((long)pitch)<width*4||Math.Abs((long)pitch)>width*4+8192)
                    throw new InvalidDataException("无法读取视频行宽。");
                long start=long.MinValue;
                double next=0;
                for(int i=0;i<maxSeconds*200;i++){
                        if(i==maxSeconds*200-1)throw new InvalidDataException("帧率过高，请先转换为每秒 24 帧的短片。");
                    token.ThrowIfCancellationRequested();
                    int actual,flags;long timestamp;Sample sample=null;Buffer block=null;
                    try{
                        reader.Read(Video,0,out actual,out flags,out timestamp,out sample);
                        if((flags&0x30)!=0){
                            Release(format);format=null;
                            reader.Current(Video,out format);
                            long current; format.Get64(ref size,out current);
                            if(format.Get32(ref stride,out pitch)<0)pitch=-4*width;
                            // H.264 decoders can pad to macroblock edges on first sample.
                            int cw=(int)(current>>32),ch=(int)current;
                            if(cw<width||ch<height||cw>width+63||ch>height+63||Math.Abs((long)pitch)<width*4||Math.Abs((long)pitch)>width*4+8192)
                                throw new InvalidDataException("视频中途改变了分辨率。");
                        }
                        if((flags&1)!=0)throw new InvalidDataException("视频解码中断或分辨率变化。");
                        if((flags&2)!=0)break;
                        if(sample==null)continue;
                        if(start==long.MinValue)start=timestamp;
                        double seconds=(timestamp-start)/1e7;
                        if(seconds>=maxSeconds)throw new InvalidDataException("请先截取 "+maxSeconds+" 秒以内的视频。");
                        if(seconds+.0005<next)continue;
                        sample.Contiguous(out block);
                        IntPtr ptr;int max,bytes;
                        block.Lock(out ptr,out max,out bytes);
                        try{
                            if((long)Math.Abs(pitch)*height>bytes)throw new InvalidDataException("视频帧数据不完整。");
                            if(pitch<0)ptr=IntPtr.Add(ptr,(height-1)*(-pitch));
                            using(var raw=new Bitmap(width,height,pitch,PixelFormat.Format32bppRgb,ptr)){
                                if(turn==0)take(raw,seconds);
                                else using(var rotated=new Bitmap(raw)){
                                    rotated.RotateFlip(turn==90?RotateFlipType.Rotate90FlipNone:turn==180?RotateFlipType.Rotate180FlipNone:RotateFlipType.Rotate270FlipNone);
                                    take(rotated,seconds);
                                }
                            }
                        }finally{block.Unlock();}
                        next=(Math.Floor((seconds+.0005)*24)+1)/24;
                    }finally{Release(block);Release(sample);}
                }
            }finally{
                Release(format);Release(output);Release(reader);Release(options);MFShutdown();
            }
        }
    }
}
