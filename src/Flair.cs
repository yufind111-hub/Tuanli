using System;

namespace Tuanli {
    internal partial class CatArt {
        // All motion is applied to the same body transform as the regular pose.
        void Temperament(Brain b,ref float dx,ref float dy,ref float angle,ref float scale){
            float time=(float)b.Time;
            if(b.State==Mood.Idle&&b.Stride==0&&b.Extras){
                float strength=(float)b.NearStrength, toward=(float)b.NearX;
                if(b.Joy<35||b.Nature==Temper.Whale){
                    dx-=17*toward;dy+=9*strength;angle-=5*toward;
                }else{
                    dx+=18*toward;angle+=6*toward;
                    dy-=(b.Nature==Temper.Bee?9+6*Sin(7*time):5)*strength;
                    scale+=.016f*strength;
                }
            }
            if(b.Nuzzle){
                float z=Env(b.Progress),rub=Sin(b.Time*8);
                dx+=z*rub*10;angle+=z*rub*4;dy-=z*(2+2*Sin(b.Time*16));
            }
            if(b.DoubleFive){
                angle*=.52f;dx*=.52f;dy-=5*Env(b.Progress);
            }
            if(b.StarParty)dy-=Math.Abs(Sin(b.Progress*2*Math.PI))*6*Env(b.Progress);
            float t=(float)b.EventProgress,beat=Env(t);
            switch(b.Event){
                case Surprise.Signature:
                    float frequency=b.Nature==Temper.Bee?22:b.Nature==Temper.Whale?6:13;
                    dx+=beat*Sin(t*frequency)*10;angle+=beat*Sin(t*frequency)*7;
                    dy-=beat*Math.Abs(Sin(t*frequency))*9;
                    break;
                case Surprise.Sprint:
                    angle+=beat*Sin(21*time)*2;
                    break;
                case Surprise.Birthday:case Surprise.Festival:
                    dy-=beat*9*Math.Abs(Sin(t*11));angle+=beat*Sin(t*11)*5;
                    break;
                case Surprise.Night:
                    angle-=beat*6;dy+=beat*6;
                    break;
            }
        }
        void Flair(Brain b){
            if(b.Stride!=0)return;
            if(b.Nuzzle){
                float p=(float)(b.Time*1.31%1);
                Heart(75+9*Sin(5*p),176-71*p,.9f*Env(p)*Env(b.Progress),-17);
            }
            if(b.DoubleFive){
                SparkRing(b.PawSide<0?333:87,186,(float)b.Progress*1.34f-.21f,59);
            }
            if(b.StarParty){
                float age=(float)b.Progress,light=Env(age);
                for(int i=0;i<9;i++){
                    double a=Math.PI*(.11+(i+1.3*age)/12);
                    float x=219-181*Sin(a+Math.PI/2), y=199-174*Sin(a);
                    float sz=light*(.75f+.43f*Sin(i*3.8+age*10));
                    if(sz>.03f)Star(x,y,sz,i%2==0?"FFE072":"9EF1DC");
                }
            }
            float t=(float)b.EventProgress, k=Env(t);
            if(k<.02f)return;
            switch(b.Event){
                case Surprise.Signature:Signature(b.Nature,t,k);break;
                case Surprise.Sprint:
                    for(int s=-1;s<=1;s+=2){
                        var flash=At(214+154*s,125+11*Sin(t*18+s),s*17,s*k,k);
                        Shape("M -11 -26 L 12 -26 L 0 -5 L 15 -5 L -8 28 L -3 5 L -18 5 Z","FFDD4D",Ink,3.2f);
                        End(flash);
                        Star(214+167*s,88+8*s,(.52f+.27f*Sin(18*t+s))*k,"FFF4A8");
                    }
                    break;
                case Surprise.Break:
                    var cup=At(59,177+5*Sin(6*t),-5,k,k);
                    Arc(Ink,12,12,-9,39,-17,36,12,12,6);
                    Arc("FFEDCF",5,12,-9,39,-17,36,12,12,6);
                    Box(-22,-16,41,37,10,"FFF5DE",Ink,3.4f);
                    E(-1,-14,20,5,"935E48",Ink,2.7f);
                    Heart(-2,4,.65f,-7);
                    for(int j=-1;j<=1;j+=2)
                        Arc("C0FFF1D5",4,j*8,-24,j*12+5*Sin(t*21),-36,j*5,-35,j*10,-49);
                    End(cup);
                    break;
                case Surprise.Night:
                    var moon=At(59,126+6*Sin(t*6),17*Sin(t*4),k,k);
                    Accessory(3,0);End(moon);
                    break;
                case Surprise.Festival:case Surprise.Birthday:
                    for(int i=0;i<16;i++){
                        float p=(t*1.9f+i*.31f)%1;
                        float x=(i%2==0?49:385)+20*Sin(7*p+i);
                        float y=59+208*p,z=Env(p)*k;
                        if(z<.02f)continue;
                        var strip=At(x,y,360*p+i*17,z,z);
                        Box(-4,-8,8,16,2,i%3==0?"EC8398":i%3==1?"65DECA":"FFE683",Ink,1.9f);
                        End(strip);
                    }
                    var gift=At(61,160+5*Sin(14*t),-8,k,k);
                    if(b.Event==Surprise.Birthday){
                        Line(Ink,10,0,-13,0,-32);Line("70D7C0",5,0,-13,0,-32);
                        E(1,-41,6,9+2*Sin(35*t),"FFBC54",Ink,2.7f);
                        Box(-27,-14,54,33,6,"F28AA5",Ink,3);
                        Box(-26,3,52,6,1,"FFD78F");
                        Box(-29,-20,58,14,6,White,Ink,3);
                        Line(Ink,4,-32,19,32,19);
                    }else{
                        Box(-24,-17,48,41,6,"F5829C",Ink,3.2f);
                        Box(-27,-19,54,13,4,"FFF4C4",Ink,3);
                        Box(-5,-18,10,41,2,"FFCB56",Ink,2.2f);
                        var bow=At(0,-22,0,.69f,.69f);Accessory(4,0);End(bow);
                    }
                    End(gift);
                    break;
            }
        }
        void Signature(Temper who,float t,float k){
            switch(who){
                case Temper.Bob:
                    // A small toss, up from the keyboard and down into the same hand.
                    Banana(51+20*Sin(7*t),235-141*4*t*(1-t),k*.89f);
                    Star(83,105-11*Sin(t*6),k*.57f,"FFF496");
                    break;
                case Temper.Sponge:case Temper.Whale:
                    if(who==Temper.Sponge){
                        var wand=At(60+8*Sin(t*9),198,-11+13*Sin(9*t),k,k);
                        Line(Ink,10,0,0,0,-36);Line("FC9EB0",5,0,0,0,-36);
                        E(0,-48,14,14,"6CD5FBFF",Ink,6);E(0,-48,14,14,null,"FEB5C2",2.7f);
                        End(wand);
                    }
                    for(int i=0;i<6;i++){
                        float p=(t*1.3f+i*.18f)%1, size=(11+i%3*4)*Env(p)*k;
                        if(size<.8f)continue;
                        bool left=who==Temper.Sponge||i%2==0;
                        float x=(left?56:380)+17*Sin(5*p+i);
                        float y=who==Temper.Sponge?151-110*p:226-176*p;
                        var bubble=At(x,y,0,size/17,size/17);
                        E(0,0,17,17,"9FC5F6FB","50758D",2.7f);
                        Arc("F5B9E9",3,3,12,9,11,11,7,12,4);
                        Arc("FFFFFF",4,-12,-3,-11,-9,-7,-11,-3,-12);End(bubble);
                    }
                    break;
                case Temper.Bee:
                    for(int i=0;i<4;i++){
                        float p=(t+i*.25f)%1,z=Env(p)*k*.67f;
                        if(z<.02f)continue;
                        var flower=At((i%2==0?56:377)+14*Sin(7*p),199-124*p,123*t+i*63,z,z);
                        Accessory(i%2==0?1:6,0);End(flower);
                    }
                    break;
                default:
                    for(int i=0;i<4;i++){
                        float p=(t*1.33f+i*.25f)%1,z=k*Env(p);
                        if(z<.03f)continue;
                        var note=At((i%2==0?59:375)+14*Sin(6*p+i),222-147*p,11*Sin(9*p),z,z);
                        Line(Ink,8,0,4,0,-22,13,-18);
                        Line("89E1D5",3,0,4,0,-22,13,-18);
                        E(-7,5,10,8,i%2==0?"FF9DB7":"8EE4D0",Ink,3);
                        End(note);
                    }
                    break;
            }
        }
    }
}
