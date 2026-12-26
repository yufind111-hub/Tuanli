// Reproducible preview. All character positions come from the desktop solver.
// Only the wallpaper and the moving example window are simulated.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using Tuanli;

internal class Demo {
    const int W=560,H=392,Count=150;
    static Color C(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
    static void Box(Graphics g,int x,int y,int w,int h,int r,int color){
        using(var p=new GraphicsPath())using(var brush=new SolidBrush(C(color))){
            p.AddArc(x,y,r*2,r*2,180,90);p.AddArc(x+w-2*r,y,r*2,r*2,270,90);
            p.AddArc(x+w-2*r,y+h-2*r,r*2,r*2,0,90);p.AddArc(x,y+h-2*r,r*2,r*2,90,90);
            p.CloseFigure();g.FillPath(brush,p);
        }
    }
    static void Label(Graphics g,string txt,int x,int y,float px,int color){
        using(var font=new Font("Microsoft YaHei UI",px,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(C(color)))g.DrawString(txt,font,brush,x,y);
    }
    static void Background(Graphics g){
        g.Clear(C(0xe0f4ec));g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var b=new SolidBrush(C(0xffedba)))g.FillEllipse(b,439,28,84,84);
        using(var b=new SolidBrush(C(0xb2e2d2)))g.FillEllipse(b,-172,247,594,312);
        using(var b=new SolidBrush(C(0x8bcebb)))g.FillEllipse(b,120,277,738,273);
        Label(g,"团栗   /   3.2",23,22,17,0x286156);
        Box(g,0,356,W,54,1,0xf5fbfa);
        for(int i=0;i<2;i++)Box(g,207+i*8,368,7,7,1,0x328abd);
        for(int i=0;i<2;i++)Box(g,207+i*8,376,7,7,1,0x328abd);
        Box(g,245,369,19,14,2,0xf1aa49);Box(g,245,367,9,4,2,0xf1aa49);Box(g,245,373,19,11,2,0xffca57);
        Box(g,285,367,17,17,6,0x2a988a);Box(g,289,371,9,9,4,0xb6f4d1);
        Box(g,323,366,16,18,3,0x7fa9db);Box(g,326,370,10,2,1,0xffffff);Box(g,326,375,8,2,1,0xffffff);
        Label(g,"09:41",490,366,12,0x426761);
    }
    static void Note(Graphics g,int x,int y){
        Box(g,x+1,y+5,264,142,14,0x92c8b6);
        Box(g,x,y,264,142,14,0xffffff);
        Box(g,x+1,y+1,262,29,13,0xfff6e1);
        Box(g,x+1,y+15,262,16,1,0xfff6e1);
        Label(g,"今天的小计划",x+12,y+6,12,0x745246);
        Box(g,x+207,y+14,10,2,1,0x987966);
        using(var p=new Pen(C(0x987966),1.6f)){
            g.DrawLine(p,x+237,y+11,x+245,y+19);g.DrawLine(p,x+245,y+11,x+237,y+19);
        }
        string[] lines={"喝一杯温水","陪团栗玩一会儿","起身走一走"};
        for(int i=0;i<3;i++){
            int t=y+45+i*30;
            Box(g,x+19,t,15,15,5,i<2?0x339d89:0xe2e9e7);
            if(i==0||i==1)using(var p=new Pen(Color.White,2))g.DrawLines(p,new[]{new Point(x+22,t+7),new Point(x+26,t+10),new Point(x+31,t+4)});
            Label(g,lines[i],x+43,t-2,13,0x465f59);
        }
    }
    static double Ease(double x){x=Math.Max(0,Math.Min(1,x));return x*x*(3-2*x);}
    static void Main(){
        var areas=new[]{new Rectangle(0,0,W,356)};
        var world=new DesktopWorld(areas);
        var route=new Trail();route.Drop();
        var pos=new Point(89,220);
        var size=new Size(156,133);
        var data=new byte[W*H*3];
        bool climbed=false,perched=false,rolled=false;
        using(var b=new Brain(new Random(34)))
        using(var frame=new Bitmap(W,H,PixelFormat.Format24bppRgb))
        using(var art=new CatArt())
        using(var stream=File.Create("build/desktop.bgr")){
            b.Theme=1;
            for(int k=0;k<Count;k++){
                double t=k*.04;
                double drift=Ease((t-1.76)/1.5);
                int x=201+(int)(66*drift),y=165+(int)(27*drift);
                if(t<3.84)world.SetScene(areas,new WindowEdge(17,new Rectangle(x,y,264,142)));
                else world.SetScene(areas);
                b.Tick(.04);
                pos=route.Step(world,size,pos,b,.04,null);
                climbed|=b.Climb!=0;perched|=b.Perched;rolled|=b.Roll!=0;
                using(var g=Graphics.FromImage(frame)){
                    Background(g);
                    string status=b.Climb!=0?"沿窗攀爬":b.Perched?drift>0&&drift<1?"跟随窗口":"窗沿歇脚":b.Roll!=0?"落地翻滚":b.Airborne>0?"自由落下":"桌面漫步";
                    Label(g,status,22,51,23,0x224a44);
                    if(t<3.84)Note(g,x,y);
                    else if(t<4.04){
                        var s=g.Save();float z=(float)Ease((4.04-t)/.2);
                        g.TranslateTransform(330,367);g.ScaleTransform(z,z);Note(g,x-330,y-367);g.Restore(s);
                    }
                    var a=g.Save();g.TranslateTransform(pos.X,pos.Y);art.Frame(g,size.Width,size.Height,b,0,-.15f);g.Restore(a);
                }
                if(k==58||k==14||k==114)frame.Save("build/demo-"+k+".png",ImageFormat.Png);
                var rgb=frame.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
                Marshal.Copy(rgb.Scan0,data,0,data.Length);frame.UnlockBits(rgb);stream.Write(data,0,data.Length);
            }
        }
        if(!climbed||!perched||!rolled)throw new Exception("Incomplete preview trajectory");
    }
}
