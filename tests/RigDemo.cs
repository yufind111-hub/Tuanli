using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using Tuanli;

// Run from the project root. No arguments draws representative frames at their
// original indices. "preview" writes a contiguous 18-second sequence at 24 fps.
internal static class RigDemo {
    const int W=1120,H=660,Fps=24;
    const string Output="build/rig-demo";
    // Half-open frame ranges. The last two chapters last exactly 2 s and 3 s.
    static readonly int[] Cuts={0,42,90,138,186,228,276,312,360,432};
    static readonly string[] Captions={
        "头肩轻摆","抬手招呼","迈步摆臂","双手交替","抬手轻跳","左右摇摆","伸手指向","俯身致意"
    };
    static readonly Color Ink=Color.FromArgb(32,59,54),Muted=Color.FromArgb(87,106,101),
        Teal=Color.FromArgb(18,112,94),Line=Color.FromArgb(218,227,221),
        Ochre=Color.FromArgb(151,74,22),Plum=Color.FromArgb(91,73,139);

    static void Label(Graphics g,string text,float x,float y,float size,Color color,
                      bool bold=false,StringAlignment align=StringAlignment.Center){
        using(var font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))
        using(var format=new StringFormat(StringFormat.GenericTypographic)){
            format.LineAlignment=StringAlignment.Center;format.Alignment=align;
            g.DrawString(text,font,brush,new PointF(x,y),format);
        }
    }
    static void Stroke(Graphics g,Color color,float width,float x,float y,float x2,float y2){
        using(var pen=new Pen(color,width)){
            pen.StartCap=pen.EndCap=LineCap.Round;
            g.DrawLine(pen,x,y,x2,y2);
        }
    }
    static void Circle(Graphics g,float x,float y,float r,Color color){
        using(var brush=new SolidBrush(color))g.FillEllipse(brush,x-r,y-r,2*r,2*r);
    }
    static void Legend(Graphics g,int x,string name,string style,Color tint,Color ink){
        Label(g,name,x-12,553,23,Ink,true,StringAlignment.Far);
        using(var brush=new SolidBrush(tint)){
            g.FillEllipse(brush,x+1,537,32,32);
            g.FillRectangle(brush,x+17,537,66,32);
            g.FillEllipse(brush,x+67,537,32,32);
        }
        Label(g,style,x+50,553,16,ink,true);
    }
    static void Background(Graphics g){
        using(var fill=new LinearGradientBrush(new Rectangle(0,0,W,H),
            Color.FromArgb(255,255,253),Color.FromArgb(252,249,242),90f))
            g.FillRectangle(fill,0,0,W,H);
        // A compact mark echoes the joints in the rig editor.
        Stroke(g,Teal,4,41,41,57,25);
        Stroke(g,Teal,4,57,25,73,37);
        Circle(g,41,41,5,Teal);Circle(g,57,25,6,Color.FromArgb(227,126,53));Circle(g,73,37,5,Teal);
        Label(g,"骨骼工坊",94,33,25,Ink,true,StringAlignment.Near);
        Stroke(g,Line,2,216,25,216,42);
        Label(g,"团栗 6.5.6",237,34,17,Muted,false,StringAlignment.Near);
        Stroke(g,Line,1,38,66,1082,66);
        Stroke(g,Line,1,560,108,560,558);
        Legend(g,278,"橘星","分层绑定",Color.FromArgb(255,234,202),Ochre);
        Legend(g,798,"绮月","单图绑定",Color.FromArgb(236,231,251),Plum);
    }
    static string Status(int chapter,int frame){
        if(chapter<Captions.Length)return Captions[chapter];
        int local=frame-Cuts[chapter];
        if(local<13)return "双手打字";
        if(local<24)return "移向鼠标";
        if(local<53)return "移动与点击";
        return "回到键盘";
    }
    static void Timeline(Graphics g,int chapter,int frame){
        string title=Rig.Names[chapter+1];
        Label(g,title,899,33,24,Teal,true,StringAlignment.Far);
        Stroke(g,Line,2,921,25,921,42);
        Label(g,Status(chapter,frame),942,34,18,Ink,false,StringAlignment.Near);
        const int span=116;
        float progress=(float)(frame-Cuts[chapter]+1)/(Cuts[chapter+1]-Cuts[chapter]);
        for(int i=0;i<Cuts.Length-1;i++){
            int x=44+i*span;
            bool current=i==chapter;
            Stroke(g,i<chapter?Color.FromArgb(124,183,165):Line,5,x,596,x+104,596);
            if(current)Stroke(g,Teal,5,x,596,x+104*progress,596);
            Label(g,Rig.Names[i+1],x+52,625,current?21:18,current?Teal:Muted,current);
        }
    }
    static bool Selected(int chapter,int frame){
        if(chapter==8)return frame==364||frame==378||frame==396||frame==419||frame==431;
        if(chapter==4||chapter==5)return frame==198||frame==246||frame==258;
        return frame==(Cuts[chapter]+Cuts[chapter+1])/2;
    }
    static void Main(string[] args){
        bool preview=args.Length==1&&args[0]=="preview";
        if(args.Length!=0&&!preview)throw new ArgumentException("RigDemo.exe [preview]");
        Directory.CreateDirectory(Output);
        // The single-image comparison needs a sample pack and a skeleton that
        // are not part of the source tree, so the demo reports the gap and
        // stops instead of dying with a missing file.
        string singlePack="examples/绮月-全身动作包.zip";
        string singleRig="examples/绮月.rig.json";
        if(!File.Exists(singlePack)||!File.Exists(singleRig)){
            Console.WriteLine("RigDemo: sample pack missing, nothing to compare.");
            return;
        }
        using(var parts=PosePack.Load("examples/Tangerine"))
        using(var single=PosePack.Load(singlePack))
        using(var image=new Bitmap(W,H,PixelFormat.Format24bppRgb))
        using(var g=Graphics.FromImage(image)){
            if(single.Skeleton!=null)single.Skeleton.Dispose();
            single.Skeleton=Rig.Decode(File.ReadAllText(singleRig));
            if(parts.Skeleton==null||parts.Layers==null||single.Skeleton==null||single.Layers!=null)
                throw new InvalidDataException("请检查橘星分层包和绮月单图骨架。");
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            // DrawPreview reserves different motion margins for layers and
            // single images. Offset the two boxes to keep one common floor.
            var left=new Rectangle(50,52,500,500);
            var right=new Rectangle(570,3,500,552);
            int saved=0,chapter=0;
            for(int frame=0;frame<Cuts[Cuts.Length-1];frame++){
                if(frame==Cuts[chapter+1])chapter++;
                if(!preview&&!Selected(chapter,frame))continue;
                parts.Skeleton.Motion=single.Skeleton.Motion=chapter+1;
                // One continuous clock. A three-second lead aligns the bow
                // to an upright start and keeps the final mouse cycle intact.
                double seconds=3.0+frame/(double)Fps;
                Background(g);
                PoseRenderer.DrawPreview(g,left,parts,"auto",seconds,parts.Skeleton);
                PoseRenderer.DrawPreview(g,right,single,"auto",seconds,single.Skeleton);
                Timeline(g,chapter,frame);
                string file=frame.ToString("D4",CultureInfo.InvariantCulture)+".png";
                image.Save(Path.Combine(Output,file),ImageFormat.Png);
                saved++;
            }
            Console.WriteLine("RigDemo: {0} frames, {1} x {2}, {3} fps, {4}",saved,W,H,Fps,Output);
        }
    }
}
