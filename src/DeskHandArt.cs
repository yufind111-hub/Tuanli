using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace Tuanli {
    // The base hand points down the keyboard with its thumb on screen right.
    // Mirroring around the wrist keeps both thumbs on the inside of the keys.
    internal struct DeskHandPose {
        internal Registration Map;
        internal int Frame;

        internal static DeskHandPose Make(PointF wrist,float angle,float height,int side,float reach,float press){
            int group=(int)Math.Round(reach*2);
            int frame=7*group+3+(int)Math.Round(Math.Max(-1,Math.Min(1,press))*3);
            float c=(float)Math.Cos(angle)*height/800f,s=(float)Math.Sin(angle)*height/800f;
            return new DeskHandPose{Frame=frame,Map=new Registration{
                A=-side*c,B=-side*s,C=-s,D=c,X=wrist.X,Y=wrist.Y}};
        }
    }

    internal static class DeskHandArt {
        const int Zoom=3, W=60*Zoom,H=48*Zoom;
        // Orthographic hand in local wrist coordinates. Blend the knuckles
        // into the back of the hand but keep the curled digits separate.
        sealed class Surface {
            readonly float[] depth=new float[W*H];
            readonly float[] nail=new float[W*H];
            internal Surface(){
                for(int i=0;i<depth.Length;i++)depth[i]=-50;
            }
            void Oval(double x,double y,double z,double a,double b,double c,double blend){
                int first=Math.Max(0,(int)((y+10-b)*Zoom));
                int last=Math.Min(H-1,(int)((y+10+b)*Zoom));
                int left=Math.Max(0,(int)((x+30-a)*Zoom));
                int right=Math.Min(W-1,(int)((x+30+a)*Zoom));
                for(int j=first;j<=last;j++){
                    double v=((j+.5)/Zoom-10-y)/b;
                    for(int i=left;i<=right;i++){
                        double u=((i+.5)/Zoom-30-x)/a,q=1-u*u-v*v;
                        if(q<=0)continue;
                        double next=z+c*Math.Sqrt(q);
                        int k=j*W+i;
                        double d=Math.Max(0,blend-Math.Abs(depth[k]-next));
                        depth[k]=(float)(Math.Max(depth[k],next)+d*d/(4*blend));
                    }
                }
            }
            void Finger(double x,double y,double r,double span,double bend,double lean,double tap){
                // A descending arc from knuckle to pad. The active fingertip
                // reaches for a key while the other fingers stay tucked.
                double tx=0,ty=0;
                for(int i=0;i<=22;i++){
                    double t=i/22.0;
                    double u=x+lean*t*(1.5-.5*t);
                    double v=y+(span+3*tap)*t*(1.55-.55*t);
                    double z=3.0+1.8*Math.Sin(t*Math.PI)-bend*t*t-1.8*tap*t;
                    double radius=r*(1-.18*t);
                    Oval(u,v,z,radius,radius,3.3-.65*t,.12);
                    if(i==18){tx=u;ty=v;}
                }
                for(int j=0;j<H;j++){
                    double dy=((j+.5)/Zoom-10-ty)/1.65;
                    if(Math.Abs(dy)>1)continue;
                    for(int i=0;i<W;i++){
                        double dx=((i+.5)/Zoom-30-tx)/(r*.49);
                        nail[j*W+i]=(float)Math.Max(0,Math.Min(1,(1-dx*dx-dy*dy)*4));
                    }
                }
            }
            internal void Build(double grip,double press){
                Oval(0,-2,0,8.6,12,5,.5);
                Oval(0,7,1,11.9,11,6,3);
                Oval(0,12,1.6,15.6,8,6,3);
                Oval(11,13,1.2,5.6,6.8,4,2);
                Finger(11.5,12,3.9,6.3-grip,5,6-2*grip,0);
                Finger(-10.8+grip,13.8,3.85,6.4-grip,5.4,-1.5,0);
                Finger(-3.9,14.5,4,8.2,5.5,-.7,0);
                Finger(3.45,15.1,4.1,9.1+grip,5.9,.4,Math.Max(0,-press));
                Finger(10.65-grip,14,4.05,9.3+grip,5.3,1.4,Math.Max(0,press));
            }
            float Z(int k){return Math.Max(depth[k],-7);}
            static int Ch(double x){return (int)Math.Max(0,Math.Min(255,x));}
            internal void Shade(int[] pixels,int offset){
                for(int y=1;y<H-1;y++)for(int x=1;x<W-1;x++){
                    int k=y*W+x;
                    if(depth[k]<-25)continue;
                    double u=(Z(k-1)-Z(k+1))*Zoom*.5,v=(Z(k-W)-Z(k+W))*Zoom*.5;
                    double inv=1/Math.Sqrt(1+u*u+v*v);
                    double lit=Math.Max(0,(-.32*u-.46*v+.83)*inv);
                    double gloss=Math.Pow(Math.Max(0,(-.16*u-.24*v+.957)*inv),16);
                    double shade=Math.Min(1,Math.Max(0,(y/(double)Zoom-12)/10));
                    double light=lit*.70+.30*shade;
                    double rim=1-inv;
                    double glint=gloss*10+14*nail[k];
                    int r=Ch(201+67*light+glint-16*rim);
                    int g=Ch(122+94*light+glint-19*rim);
                    int b=Ch(99+95*light+glint-16*rim);
                    pixels[offset+y*W*7+x]=Color.FromArgb(r,g,b).ToArgb();
                }
            }
        }
        internal static Bitmap Sheet(){
            var image=new Bitmap(W*7,H*3,PixelFormat.Format32bppPArgb);
            var pixels=new int[image.Width*image.Height];
            for(int j=0;j<3;j++)for(int f=0;f<7;f++){
                var surface=new Surface();
                surface.Build(j*.5,(f-3)/3.0);
                surface.Shade(pixels,H*j*image.Width+W*f);
            }
            var bits=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.WriteOnly,image.PixelFormat);
            try{System.Runtime.InteropServices.Marshal.Copy(pixels,0,bits.Scan0,pixels.Length);}
            finally{image.UnlockBits(bits);}
            return image;
        }
        internal static void Draw(Graphics g,Bitmap image,DeskHandPose pose){
            pose.Map.ApplyTo(g);
            g.DrawImage(image,new Rectangle(-30,-10,60,48),pose.Frame%7*W,pose.Frame/7*H,W,H,GraphicsUnit.Pixel);
        }
    }
}
