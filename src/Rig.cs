using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

namespace Tuanli {
    // Joint positions are fractions of the trimmed idle image. The four
    // chains each have a root, a hinge and an end effector.
    internal sealed partial class Rig : IDisposable {
        public float[] Points {get;set;}
        public int Motion {get;set;}
        // 0 is the original human layout, including files saved before 6.1.
        public int Structure {get;set;}
        internal static Rig Unified(){
            return new Rig{Structure=1,Strength=75,Points=new float[]{
                .5f,.44f, .16f,.48f,.09f,.64f,.16f,.75f, .84f,.48f,.91f,.64f,.84f,.75f,
                .39f,.79f,.38f,.88f,.36f,.96f, .61f,.79f,.62f,.88f,.64f,.96f}};
        }
        internal static Rig Quadruped(){
            return new Rig{Structure=2,Strength=75,Points=new float[]{
                .69f,.43f, .77f,.60f,.73f,.75f,.78f,.92f, .64f,.60f,.60f,.77f,.65f,.95f,
                .36f,.59f,.42f,.75f,.35f,.92f, .23f,.59f,.29f,.77f,.22f,.95f}};
        }
        public int Strength {get;set;}
        internal static readonly string[] Names={"自动互动","呼吸","挥手","行走","打字","开心","跳舞","指向","鞠躬","键鼠"};
        internal static int PreviewAction(double seconds){return 1+(int)(Math.Max(0,seconds)/3)%(Names.Length-1);}
        internal static Rig Template(bool small){
            var r=new Rig{Strength=75,Points=new float[26]};
            float neck=small?.51f:.29f;
            r.Points[0]=.5f;r.Points[1]=neck;
            float[] x={.29f,.18f,.1f,.39f,.37f,.36f};
            float[] y={.07f,.28f,.43f,.47f,.71f,.96f};
            for(int j=0;j<2;j++)for(int k=0;k<6;k++){
                int i=2*(1+(k%3)+3*j+6*(k/3));
                r.Points[i]=j==0?x[k]:1-x[k];r.Points[i+1]=neck+(1-neck)*y[k];
            }
            return r;
        }
        internal string Encode(){return new JavaScriptSerializer().Serialize(this);}
        internal static Rig Decode(string data){
            if(String.IsNullOrEmpty(data)||data.Length>2048)return null;
            try{
                var r=new JavaScriptSerializer{RecursionLimit=5}.Deserialize<Rig>(data);
                if(r==null||r.Points==null||r.Points.Length!=26||r.Structure<0||r.Structure>2||r.Motion<0||r.Motion>=Names.Length||r.Strength<1||r.Strength>100)return null;
                foreach(float f in r.Points)if(!(f>=0&&f<=1))return null;
                return r;
            }catch(Exception){return null;}
        }
        internal PointF At(int i,float w,float h){return new PointF(Points[i*2]*w,Points[i*2+1]*h);}
        // Sample a smooth inverse skinning field on a regular grid. Each node
        // blends the inverse transforms of nearby bones in image coordinates.
        const int Step=6;
        Bitmap surface,bound;
        readonly RigMotion player=new RigMotion();
        int[] pixels,output;
        int width,height,cols,rows,pad;
        PointF Node(int i){
            var p=At(i,width-2*pad,height-2*pad);
            return new PointF(p.X+pad,p.Y+pad);
        }
        float[,] weights;
        PointF[] grid;
        public void Dispose(){
            if(surface!=null)surface.Dispose();
            surface=bound=null;pixels=output=null;weights=null;grid=null;
        }
        static float Distance(float x,float y,PointF a,PointF b){
            float dx=b.X-a.X,dy=b.Y-a.Y;
            x-=a.X;y-=a.Y;
            float t=Math.Max(0,Math.Min(1,(x*dx+y*dy)/Math.Max(1,dx*dx+dy*dy)));
            x-=dx*t;y-=dy*t;return x*x+y*y;
        }
        void Bind(Bitmap source){
            bound=source;
            float s=Math.Min(1,420f/Math.Max(source.Width,source.Height));
            width=Math.Max(2,(int)(source.Width*s));height=Math.Max(2,(int)(source.Height*s));
            pad=Math.Max(2,height/7);width+=2*pad;height+=2*pad;
            pixels=new int[width*height];output=new int[pixels.Length];
            surface=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(surface)){
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(source,new Rectangle(pad,pad,width-2*pad,height-2*pad),0,0,source.Width,source.Height,GraphicsUnit.Pixel);
            }
            var data=surface.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadOnly,surface.PixelFormat);
            try{Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}finally{surface.UnlockBits(data);}
            cols=(width-1)/Step+2;rows=(height-1)/Step+2;
            grid=new PointF[cols*rows];weights=new float[grid.Length,10];
            var p=new PointF[13];for(int i=0;i<13;i++)p[i]=Node(i);
            var hip=new PointF((p[7].X+p[10].X)/2,(p[7].Y+p[10].Y)/2);
            var head=Structure==2?new PointF(p[0].X+(width-2*pad)*.13f,p[0].Y-(height-2*pad)*.24f):new PointF(p[0].X,0);
            float radius=Math.Max(2,(height-2*pad)*.075f);
            for(int n=0;n<grid.Length;n++){
                float x=n%cols*Step,y=n/cols*Step,total=0;
                for(int j=0;j<10;j++){
                    int i=1+3*((j-2)/2)+j%2;
                    float d=j==0?Distance(x,y,p[0],hip)*.52f:j==1?Distance(x,y,head,p[0])*.3f:Distance(x,y,p[i],p[i+1]);
                    float w=1/(1+d/(radius*radius));
                    if(j>=2&&y<p[0].Y)w*=Math.Max(0,1-(p[0].Y-y)/radius);
                    if(j==1&&y>p[0].Y)w*=Math.Max(0,1-(y-p[0].Y)/radius);
                    if(Structure==1&&j>=2){
                        if(j<6)w*=Math.Min(1,Math.Max(0,(Math.Abs(x-p[0].X)-(width-2*pad)*.19f)/radius));
                        else w*=Math.Min(1,Math.Max(0,(y-hip.Y+radius)/radius));
                    }
                    if(Structure!=2&&j>=2&&j<6&&y>hip.Y)w*=Math.Max(0,1-(y-hip.Y)/radius);
                    weights[n,j]=w*w;total+=w*w;
                }
                // An outer lock of hair or hem is far from every joint.
                // Anchor such low-confidence regions to the body instead of
                // normalising a tiny limb weight to full strength.
                if(y>p[0].Y-radius){
                    float anchor=.21f*Math.Min(1,(y-p[0].Y+radius)/radius);
                    weights[n,0]+=anchor;total+=anchor;
                }
                for(int j=0;j<10;j++)weights[n,j]/=total;
            }
        }
        struct Transform {
            internal float c,s,x,y;
            internal Transform(BoneTransform forward,int pad){
                c=forward.C;s=-forward.S;
                var offset=forward.Unapply(new PointF(-pad,-pad));
                x=offset.X+pad;y=offset.Y+pad;
            }
        }
        readonly Transform[] bones=new Transform[10];
        static int Mix(int a,int b,int f){
            unchecked{
                uint t=(uint)f,u=256-t;
                const uint mask=0x00ff00ff;
                return (int)(((((uint)a&mask)*u+((uint)b&mask)*t)>>8&mask)|
                    ((((uint)a>>8&mask)*u+((uint)b>>8&mask)*t)&0xff00ff00));
            }
        }
        void Warp(){
            for(int n=0;n<grid.Length;n++){
                float x=n%cols*Step,y=n/cols*Step,u=0,v=0;
                for(int j=0;j<10;j++){
                    float w=weights[n,j];var m=bones[j];
                    u+=w*(x*m.c-y*m.s+m.x);v+=w*(x*m.s+y*m.c+m.y);
                }
                grid[n]=new PointF(u,v);
            }
            for(int y=0;y<height;y++){
                int row=y/Step*cols;float f=(y%Step)/(float)Step;
                for(int x=0;x<width;x+=Step){
                    int n=row+x/Step;
                    var a=grid[n];var b=grid[n+1];var c=grid[n+cols];var d=grid[n+cols+1];
                    float u=a.X+(c.X-a.X)*f,v=a.Y+(c.Y-a.Y)*f;
                    float du=(b.X+(d.X-b.X)*f-u)/Step,dv=(b.Y+(d.Y-b.Y)*f-v)/Step;
                    int end=Math.Min(width,x+Step);
                    for(int h=x;h<end;h++,u+=du,v+=dv){
                        int value=0;
                        if(u>=-.5f&&v>=-.5f&&u<width-.5f&&v<height-.5f){
                            int i=(int)u,j=(int)v,q=j*width+i;
                            int right=i+1<width?1:0,down=j+1<height?width:0;
                            int fx=Math.Max(0,(int)((u-i)*256)),fy=Math.Max(0,(int)((v-j)*256));
                            value=Mix(Mix(pixels[q],pixels[q+right],fx),Mix(pixels[q+down],pixels[q+down+right],fx),fy);
                        }
                        output[y*width+h]=value;
                    }
                }
            }
            var data=surface.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,surface.PixelFormat);
            try{Marshal.Copy(output,0,data.Scan0,output.Length);}finally{surface.UnlockBits(data);}
        }
        internal void Draw(Graphics g,Bitmap source,RectangleF box,double t,int action,RigLayers layers=null,Brain input=null,float crouch=0,float stageHeight=0){
            if(layers!=null){
                player.Sample(this,layers.Canvas.Width,layers.Canvas.Height,t,action,layers,input,crouch,stageHeight);
                layers.Paint(g,box,player);
                return;
            }
            if(bound!=source){Dispose();Bind(source);}
            player.Sample(this,width-2*pad,height-2*pad,t,action,null,input);
            for(int j=0;j<bones.Length;j++)bones[j]=new Transform(player.Bone[j],pad);
            Warp();
            box.Inflate(box.Width*pad/(width-2*pad),box.Height*pad/(height-2*pad));
            g.DrawImage(surface,box,new RectangleF(0,0,width,height),GraphicsUnit.Pixel);
        }
    }
}
