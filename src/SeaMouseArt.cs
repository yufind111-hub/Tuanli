using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli {
    internal partial class CatArt {
        // The same illustrated device is visible through all finger gaps.
        // Its wheel and contact lights share a local origin with the grip.
        void WhaleMouseDevice(Brain b,float dx,float dy){
            var mouse=At(dx,dy);
            E(931,940,60,14,"21324067");
            DeskSprite(DeskFrame.Mouse);
            for(int k=0;k<2;k++){
                bool right=k==1;
                float side=right?-1:1;
                var button=At(935,902,0,side,1);
                float push=b.SeaPress(right);
                if(push>.01f){
                    Color tint=right?Color.FromArgb(127,220,217):Color.FromArgb(255,153,123);
                    using(var light=new SolidBrush(Color.FromArgb((int)(255*push),tint)))
                        g.FillPath(light,PathOf("M 5 2 C 15 3 32 -1 42 -8 C 41 14 28 29 3 29 L 2 20 L 10 16 L 10 8 Z"));
                    // Keep the held switch legible even under the fingertips.
                    using(var rim=new Pen(Color.FromArgb((int)(255*push),tint),4.8f)){
                        rim.StartCap=rim.EndCap=LineCap.Round;
                        g.DrawBezier(rim,2,43,17,42,32,36,39,26);
                    }
                }
                float age=b.SeaClickAge(right);
                if(age>=0&&age<.32f){
                    float f=age/.32f;
                    var rays=At(42+11*f,35+8*f,38);
                    for(int i=-1;i<=1;i++){
                        var ray=At(0,0,31*i);
                        Line(right?"259EAC":"F78565",5*(1-f)+.65f,1,0,2+15*(1-f),0);
                        End(ray);
                    }
                    End(rays);
                }
                End(button);
            }
            End(mouse);
        }
    }
}
