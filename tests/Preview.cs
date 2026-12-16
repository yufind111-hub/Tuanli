using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.IO;

namespace Tuanli
{
    static class Preview
    {
        // Same animation code as the transparent desktop surface, on a solid background for the GIF.
        static int Main(){
            const int w=384,h=328;
            int edge=0;
            using(var cat=new CatArt())
            using(var b=new Brain(new Random(98)))
            using(var bmp=new Bitmap(w,h,PixelFormat.Format24bppRgb))
            using(var g=Graphics.FromImage(bmp))
            using(var output=File.Create("build/preview.rgb")){
                var data=new byte[w*h*3];
                b.Theme=1;
                for(int i=0;i<450;i++){
                    if(i>5&&i<42&&i%2==0)b.Key();
                    if(i==49)b.Dress(5);
                    if(i==52)b.HighFive(-1);
                    if(i==81)b.Choose(2);
                    if(i==83){b.Dress(7);b.Weather=2;}
                    if(i==89)b.Play(true);
                    if(i==146)b.GrabBall(b.BallX,b.BallY);
                    if(i>=146&&i<164)b.MoveBall(319-7*(i-146),180-7*(i-146));
                    if(i==164)b.Toss();
                    if(i==194)b.TugTail();
                    if(i==233)b.Choose(1);
                    if(i==235){b.Dress(6);b.Weather=0;}
                    if(i>=236&&i<264)b.Stroke(20,210+75*Math.Sin((i-236)*.25));
                    if(i>=297&&i<335)b.Stride=1;else b.Stride=0;
                    if(i==335)b.Feed();
                    if(i==402)b.Nap();
                    b.Tick(.04);
                    float look=0;
                    g.Clear(Color.FromArgb(255,246,227));
                    cat.Frame(g,w,h,b,look,look*.68f);
                    var pixels=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
                    Marshal.Copy(pixels.Scan0,data,0,data.Length);bmp.UnlockBits(pixels);
                    for(int k=0;k<data.Length;k+=3){
                        byte blue=data[k];data[k]=data[k+2];data[k+2]=blue;
                        if(blue!=227&&(k<3*w||k>=data.Length-3*w||k%(3*w)==0||k%(3*w)==3*w-3))edge++;
                    }
                    output.Write(data,0,data.Length);
                }
            }
            Console.WriteLine("450 frames. Cropped border pixels: "+edge);
            return edge==0?0:1;
        }
    }
}
