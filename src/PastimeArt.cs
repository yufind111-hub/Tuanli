using System;
using System.Drawing;

namespace Tuanli {
    internal partial class CatArt {
        void DailyArt(Brain b){
            var kind=b.PastimeNow;
            if(kind!=Pastime.Tidy&&kind!=Pastime.Watch)return;
            float t=b.ActivityPhase,z=Curve(t/.11)*Curve((1-t)/.11);
            if(z<.01f)return;
            if(kind==Pastime.Watch){
                float p=Curve((t-.15)/.63);
                var cloud=At(68+302*p,74-29*Sin(t*Math.PI),0,z,z);
                E(-9,-5,24,20,"FFFDF4","63769C",3);
                E(12,-2,18,16,"FFFDF4","63769C",3);
                Box(-37,-4,74,23,11,"FFFDF4","63769C",3);
                E(-9,-5,22,18,"FFFDF4");E(12,-2,16,14,"FFFDF4");
                E(-12,5,2.4f,3,"4A5074");E(10,5,2.4f,3,"4A5074");
                Arc("685378",2.3f,-5,7,-3,11,2,11,4,7);
                E(-22,9,5,2.5f,"FFBBBA");E(20,9,5,2.5f,"FFBBBA");End(cloud);
                for(int j=0;j<3;j++){
                    float k=(float)Math.Abs(Math.Sin(t*8+j));
                    Star(36+171*j,38+14*(j%2),z*(.35f+.37f*k),"FFE895");
                }
                return;
            }
            // All stationery is drawn inside the sprite. No desktop file operations.
            var desk=At(351,297,0,z,z);
            E(0,38,66,9,"262B3049");
            Box(-57,14,114,23,8,"86CBBE","443442",3);
            string[] paper={"FFD777","BFC6FF","FFF6E6"};
            for(int j=0;j<3;j++){
                float f=Curve((t-.06-.17*j)/.27);
                float ox=(j-1)*43*(1-f),h=(j==1?15:0)*(1-f);
                float y=-4-4*j-h-36*Sin(f*Math.PI);
                var note=At(ox,y,(1-f)*(j==0?-24:j==1?7:24));
                Box(-31,-24,62,46,5,paper[j],"443442",2.5f);
                Line("92756B",2,-18,-6,11,-6);Line("92756B",2,-18,3,17,3);
                if(j==2)Heart(20,-14,.38f,9);
                End(note);
            }
            Box(-57,18,114,19,6,"69BAAC","443442",3);
            Box(-14,22,28,9,4,"FFF8CD","443442",2);
            float flash=Curve((t-.65)/.14)*Curve((1-t)/.1);
            if(flash>.01f){Star(-45,-45,flash,"FFE776");Star(48,-28,.72f*flash,"FFF9D8");}
            End(desk);
        }
    }
}
