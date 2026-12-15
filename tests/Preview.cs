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
                for(int i=0;i<288;i++){
                    if(i>4&&i<30&&i%4==0)b.Key();
                    if(i>=30&&i<43)b.Mouse(i==35);
                    if(i==51)b.Stroke(60);
                    if(i==96||i==107||i==121)b.Poke();
                    if(i==150)b.Feed();
                    if(i==216)b.Nap();
                    if(i==269)b.Wake();
                    b.Tick(.05);
                    float look=i>=23&&i<52?(float)Math.Sin((i-23)*Math.PI/29):0;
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
            Console.WriteLine("288 frames. Cropped border pixels: "+edge);
            return edge==0?0:1;
        }
    }
}
