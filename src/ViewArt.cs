using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace Tuanli {
    internal partial class CatArt {
        // Registration is in the original drawing coordinates. Only the embedded
        // texture resolution changes between local authoring and the installer.
        static class BobArt { internal static readonly Bitmap Sheet=LoadViews("bob-views","BobViews"); }
        static Bitmap LoadViews(string name,string source){
            using(var bytes=typeof(CatArt).Assembly.GetManifestResourceStream(name+".jpg")??
                File.OpenRead(Path.Combine("art",source+".png")))
            using(var image=new Bitmap(bytes))return new Bitmap(image);
        }
        void Patch(Bitmap sheet,string outline){
            var save=g.Save();
            var path=PathOf(outline);
            var rect=path.GetBounds();rect.Inflate(2,2);
            float k=sheet.Width/2730f;
            g.SetClip(path,CombineMode.Intersect);
            g.DrawImage(sheet,rect,new RectangleF(rect.X*k,rect.Y*k,rect.Width*k,rect.Height*k),GraphicsUnit.Pixel);
            End(save);
        }
    }
}
