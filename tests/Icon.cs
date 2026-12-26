using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;
namespace Tuanli {
    static class IconBuilder {
        static void Main(string[] args){
            int[] dims={16,20,24,32,40,48,64,96,128,256};
            var frames=new List<byte[]>();
            using(var art=new CatArt())
            using(var output=new BinaryWriter(File.Create(args[0]))){
                output.Write((ushort)0); output.Write((ushort)1); output.Write((ushort)dims.Length);
                int offset=6+16*dims.Length;
                foreach(int n in dims){
                    using(var bitmap=new Bitmap(n,n,PixelFormat.Format32bppArgb))
                    using(var g=Graphics.FromImage(bitmap))
                    using(var stream=new MemoryStream()){
                        art.Portrait(g,n);
                        bitmap.Save(stream,ImageFormat.Png);
                        var data=stream.ToArray();
                        output.Write((byte)n); output.Write((byte)n); output.Write((ushort)0);
                        output.Write((ushort)1);output.Write((ushort)32);
                        output.Write(data.Length);output.Write(offset);
                        offset+=data.Length;frames.Add(data);
                    }
                }
                foreach(var frame in frames) output.Write(frame);
            }
        }
    }
}
