using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Tuanli
{
    // Receive only the header of device notifications. No key data, text, hook or clipboard access.
    internal static class Native
    {
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int cx,int cy,uint flags);
        internal static void Present(Form window,bool focus){
            if(window.IsDisposed||!window.Visible||!window.Enabled)return;
            if(focus&&window.WindowState==FormWindowState.Minimized)window.WindowState=FormWindowState.Normal;
            // Reorder once on explicit open. A pet restore must not take keyboard focus.
            SetWindowPos(window.Handle,window.TopMost?new IntPtr(-1):IntPtr.Zero,0,0,0,0,0x0013);
            if(focus)window.Activate();
        }
        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
        // Use shorter waits only for active animation on Windows builds with process-scoped timers.
        static readonly bool shortWaits=Environment.OSVersion.Version.Build>=19041;
        internal static bool FrameClock(bool active){
            if(!shortWaits)return false;
            if(active)return timeBeginPeriod(1)==0;
            timeEndPeriod(1);return false;
        }
        [StructLayout(LayoutKind.Sequential)] struct Device {
            public ushort page,usage;
            public uint flags;
            public IntPtr target;
        }
        [StructLayout(LayoutKind.Sequential)] struct Header {
            public uint type,size;
            public IntPtr device, wParam;
        }
        [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterRawInputDevices(ref Device device,uint count,uint bytes);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr handle,uint mode,out Header header,ref uint size,uint headerSize);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point pt, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int kind,out uint x,out uint y);
        public static float Scale(Point where) {
            uint x,y;
            return GetDpiForMonitor(MonitorFromPoint(where,2),0,out x,out y)==0?x/96f:1;
        }
        public static bool Keyboard(IntPtr handle,bool on){
            var device=new Device { page=1,usage=6,flags=on?0x100u:1u,target=on?handle:IntPtr.Zero };
            return RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf(typeof(Device)));
        }
        static readonly uint headerSize=(uint)Marshal.SizeOf(typeof(Header));
        public static bool KeyboardActivity(IntPtr token){
            Header header; uint n=headerSize;
            return GetRawInputData(token,0x10000005u,out header,ref n,headerSize)==headerSize && header.type==1;
        }
    }

    // Reuse a premultiplied 32-bit top-down DIB instead of allocating native bitmaps every frame.
    internal sealed class Surface : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct DIB {
            public uint header;
            public int width,height;
            public ushort planes,bpp;
            public uint compression,image,x,y,colors,important;
        }
        [StructLayout(LayoutKind.Sequential,Pack=1)]
        struct Blend { public byte op,flags,alpha,format; }
        [DllImport("gdi32.dll",SetLastError=true)] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll",SetLastError=true)] static extern IntPtr CreateDIBSection(IntPtr dc,ref DIB dib,uint rgb,out IntPtr pixels,IntPtr map,uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr handle,IntPtr dest,ref Point point,ref Size size,IntPtr src,ref Point from,uint key,ref Blend blend,uint flags);
        IntPtr dc,bitmap,prev;
        Bitmap buffer;
        public Graphics Canvas {get;private set;}
        public Size Size {get;private set;}
        public Surface(Size size){
            Size=size;
            try{
                dc=CreateCompatibleDC(IntPtr.Zero);
                if(dc==IntPtr.Zero)throw new Win32Exception();
                IntPtr bits;
                DIB info=new DIB{header=40,width=size.Width,height=-size.Height,planes=1,bpp=32};
                bitmap=CreateDIBSection(dc,ref info,0,out bits,IntPtr.Zero,0);
                if(bitmap==IntPtr.Zero)throw new Win32Exception();
                prev=SelectObject(dc,bitmap);
                if(prev==IntPtr.Zero)throw new Win32Exception();
                buffer=new Bitmap(size.Width,size.Height,size.Width*4,PixelFormat.Format32bppPArgb,bits);
                Canvas=Graphics.FromImage(buffer);
            }catch{ Dispose();throw; }
        }
        public bool Present(IntPtr handle, Point location){
            Canvas.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
            var zero=Point.Empty;var size=Size;
            var blend=new Blend {alpha=255,format=1};
            return UpdateLayeredWindow(handle,IntPtr.Zero,ref location,ref size,dc,ref zero,0,ref blend,2);
        }
        public void Dispose(){
            if(Canvas!=null)Canvas.Dispose();
            if(buffer!=null)buffer.Dispose();
            if(prev!=IntPtr.Zero)SelectObject(dc,prev);
            if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
            if(dc!=IntPtr.Zero)DeleteDC(dc);
            bitmap=prev=dc=IntPtr.Zero;Canvas=null;buffer=null;
        }
    }
}
