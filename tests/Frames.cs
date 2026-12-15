using System;
using System.Drawing;
namespace Tuanli{
    class Frames{
        static void Main(){
            using(var b=new Brain(new Random(41)))
            using(var art=new CatArt())
            using(var frame=new Bitmap(440*3,374*3))
            using(var g=Graphics.FromImage(frame)){
                g.Clear(Color.FromArgb(247,239,217));
                for(int i=0;i<9;i++){
                    switch(i){
                    case 1:b.Stroke(58);b.Tick(.61);break;
                    case 2:b.Poke();b.Tick(.28);break;
                    case 3:b.Poke();b.Tick(.65);break;
                    case 4:b.Poke();b.Tick(.38);break;
                    case 5:b.Feed();b.Tick(.69);break;
                    case 6:b.Nap();b.Tick(2.72);break;
                    case 7:b.Wake();b.Tick(1);b.Mouse(true);b.Tick(.16);b.Key();b.Tick(.06);break;
                    case 8:b.Nap();b.Tick(.84);break;
                    }
                    var s=g.Save();g.TranslateTransform(i%3*440,i/3*374);
                    art.Frame(g,440,374,b,i==7?.9f:0,i==7?.5f:0);
                    g.Restore(s);
                }
                frame.Save("build/poses.png");
            }
        }
    }
}
