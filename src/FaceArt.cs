using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli {
    internal partial class CatArt {
        FacePose fx;
        float lookX,lookY,lips,blinkNow,beat;
        bool speaking,expressive;
        void FaceInputs(Brain b,float x,float y){
            fx=b==null?new FacePose():b.Expression;
            speaking=b!=null&&b.Talking&&b.SpeechOn&&!b.Sleeping;
            expressive=b!=null&&b.CurrentFace!=Affect.Neutral;
            lips=speaking?b.Lip:0;
            lookX=b!=null&&b.FollowEyes?x:0;lookY=b!=null&&b.FollowEyes?y:0;
            blinkNow=b==null?0:(float)b.Blink;
            beat=b==null?0:Sin(b.Time*5);
        }
        void Glints(float x,float y,float size){
            if(fx.Heart>.025f)Heart(x,y,size*fx.Heart*(1.38f+.09f*beat),-10);
            if(fx.Shine>.025f){
                Star(x,y,size*fx.Shine*(1.35f+.12f*beat),"FFE77B");
                Star(x+size*16,y-size*14,size*fx.Shine*.51f,"FFFDE5");
            }
        }
        void Droplet(float x,float y,float k){
            if(k<.02f)return;
            var drop=At(x,y,0,k,k);
            Shape("M 0 -14 C -4 -5 -10 1 -10 7 C -10 19 10 19 10 7 C 10 0 3 -7 0 -14 Z","9DE0FF","4B6792",3);
            E(-3,5,3,4,"FFFFFF");
            End(drop);
        }

        // Each mask is in the original drawing's head space. Eye whites and
        // irises are clipped together before drawing the upper lash and brow.
        void WhaleEye(bool desk,int side,float shut,float smile,float yaw){
            bool l=side<0;
            float cx=desk?(l?554:710):(l?643:850);
            float cy=desk?483:(l?551:562);
            float rx=desk?(l?.85f:.94f):(l?1.01f:1.26f);
            float ry=desk?.82f:1;
            string skin=desk?"FFEFE6":"FFF5EE";
            string mask=desk?(l?
                "M 498 464 L 512 441 L 549 438 C 576 434 594 457 597 481 L 595 515 L 534 515 L 519 504 L 516 493 Z":
                "M 660 470 C 670 443 683 431 717 440 L 747 442 L 774 467 L 747 500 L 725 519 L 668 515 Z"):(l?
                "M 584 525 L 614 500 C 654 492 682 500 695 539 L 692 593 L 611 593 L 592 561 Z":
                "M 779 534 C 801 503 862 501 888 511 L 929 556 L 891 610 L 846 617 L 780 598 Z");
            // Match the warmer cheek colour along the bottom of each aperture.
            using(var wash=new LinearGradientBrush(new PointF(cx,cy+19*ry),new PointF(cx,cy+51*ry),ColorOf(skin),ColorOf(desk?"FFDFD5":"FFE7E3")))
                g.FillPath(wash,PathOf(mask));
            if(desk){
                if(l)Line("FFEFE6",6,546,404,573,421);
                else Line("FFEFE6",6,673,420,701,404);
            }else{
                if(l)Line("FFF5EE",7,639,452,680,484);
                else Line("FFF5EE",7,795,488,840,464);
            }
            // The skin wash covers the original eye. Turn the gaze and
            // foreshorten the far eye without moving the mask into the hair.
            cx+=17*yaw;
            rx*=1-.17f*Math.Max(0,side*yaw);
            var local=At(cx,cy,side*(desk?-4:5),side*rx,ry);
            float d=1-shut;
            float offset=fx.Slant*18*d;
            float arc=(1-smile)*17-smile*37;
            float inner=(-10+offset)*d+9*shut;
            float outer=(-13-offset)*d+9*shut;
            float top=(-56+fx.Flat*20-fx.Wide*4)*d+(9+arc)*shut;
            float bottom=41*d+(9+arc)*shut;
            const string lash="381625";
            if(d>.035f){
                var clip=g.Save();
                using(var aperture=new GraphicsPath()){
                    aperture.AddBezier(-44,inner,-32,top,24,top-3*d,47,outer);
                    aperture.AddBezier(47,outer,43,bottom+15*d,-34,bottom+14*d,-44,inner);
                    aperture.CloseFigure();
                    using(var white=new LinearGradientBrush(new Point(0,-36),new Point(0,22),ColorOf("EAD5DB"),ColorOf("FFFEFC")))g.FillPath(white,aperture);
                    g.SetClip(aperture,CombineMode.Intersect);
                    float ix=-8+side*(lookX*12+fx.Side*12),iy=7+lookY*9;
                    float scale=1-.27f*fx.Wide;
                    var iris=At(ix,iy,0,scale,scale);
                    using(var blue=new LinearGradientBrush(new Point(0,-31),new Point(0,35),ColorOf("0E103D"),ColorOf("65C7FF")))
                        g.FillEllipse(blue,-32,-38,64,77);
                    E(0,0,32,38,null,"131735",3);
                    E(1,21,25,14,"775DAEFF");
                    E(0,-3,13,21,"101550");
                    Arc("B9EFFF",4,-18,27,-8,31,6,34,18,26);
                    E(-13*side,-20,10,10,"FFFFFF");
                    E(13*side,12,4.6f,4.6f,"F4FFFF");
                    Glints(0,0,1.24f);
                    End(iris);
                }
                End(clip);
            }
            Arc(lash,9+4*d,-44,inner,-32,top,24,top-3*d,47,outer);
            Line(lash,6,36,outer-7*d,56,outer-7,48,outer);
            if(d>.26f)Line(lash,5,31,outer-16*d,39,outer-25*d);
            if(shut<.97f){
                float tilt=fx.Slant*11;
                Arc("573652",4,-22,-63+tilt,-12,-69+tilt,3,-70-tilt,14,-68-tilt);
            }
            if(fx.Tear>.04f){
                E(15,33,21*fx.Tear,8*fx.Tear,"B9DDFF","5782B2",2);
                E(16,31,9*fx.Tear,3*fx.Tear,"FFFFFF");
                if(fx.Tear>.8f)Droplet(28,53+4*beat,(fx.Tear-.8f)*5);
            }
            End(local);
            float pink=fx.Blush+.46f*fx.Heat;
            if(pink>.03f){
                float x=desk?(l?555:708):(l?629:855),y=desk?528:(l?607:621);
                var blush=At(x,y,0,pink*ry,pink*ry);
                E(0,0,46,20,"42FC577C");E(0,0,33,13,"44FF6886");
                for(int i=-1;i<=1;i++)Line("C9E36C80",3,i*13-4,6,i*13+4,-7);
                End(blush);
            }
        }
        void WhaleFace(bool desk,bool sleeping,float chew,float yaw=0){
            float lid=sleeping?1:Math.Max(blinkNow,fx.Lid);
            WhaleEye(desk,-1,lid,fx.Smile,yaw);
            WhaleEye(desk,1,lid,fx.Smile,yaw);
            var mouth=At(desk?632:723,desk?548:640,0,desk?.85f:1,desk?.82f:1);
            using(var wash=new LinearGradientBrush(new Point(0,-40),new Point(0,37),ColorOf(desk?"FFEFE7":"FFF5F0"),ColorOf(desk?"FFEBE1":"FFF5EE")))
                g.FillEllipse(wash,-37,-36,74,72);
            g.TranslateTransform(26*yaw,0);
            float gap=sleeping?0:speaking?lips*26:fx.Gap*(1-chew);
            float width=sleeping?18:speaking?17+8*lips+6*fx.Smile:fx.Width;
            float curl=sleeping?8:fx.Curl*(speaking?.56f:1);
            if(chew>.1f){width=22;curl=9;gap=0;E(41,2,14+chew*6,12,"5EF8BFBB");}
            SmallMouth(width,gap,curl,fx.Round);
            Droplet(28,19+beat*4,fx.Drool);
            End(mouth);
            if(fx.Heat>.05f){
                var flare=At(desk?795:968,desk?397:438,12,fx.Heat,fx.Heat);
                for(int i=0;i<4;i++){
                    Arc("FFFFFF",13,5,-25,6,-12,12,-6,25,-5);
                    Arc("EE5461",7,5,-25,6,-12,12,-6,25,-5);
                    g.RotateTransform(90);
                }
                End(flare);
            }
            if(fx.Flat>.03f)Droplet(desk?794:969,desk?446:487,1.8f*fx.Flat);
        }
        void SmallMouth(float width,float gap,float curl,float round){
            const string ink="812D43";
            float w=width,y=-gap*.8f-curl*.5f;
            if(gap<3){
                Arc(ink,5.6f,-w,y,-w*.4f,y+curl*1.44f,w*.4f,y+curl*1.44f,w,y);
                return;
            }
            using(var outline=new GraphicsPath()){
                float top=y+curl-1-round*gap;
                outline.AddBezier(-w,y,-w*.65f,top,w*.65f,top,w,y);
                float floor=y+gap*2.66f+curl;
                outline.AddBezier(w,y,w*.94f,floor,-w*.94f,floor,-w,y);
                outline.CloseFigure();
                g.FillPath(B("A23951"),outline);
                var save=g.Save();
                g.SetClip(outline,CombineMode.Intersect);
                using(var tongue=new LinearGradientBrush(new Point(0,-8),new Point(0,26),ColorOf("FF909C"),ColorOf("FFCDD0")))
                    g.FillEllipse(tongue,-w*1.07f,y+gap*.6f+curl*.75f,2.14f*w,gap*2);
                End(save);
                using(var p=P(ink,3.5f))g.DrawPath(p,outline);
            }
        }
    }
}
