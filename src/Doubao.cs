using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Tuanli {
    internal partial class CatArt {
        // Register all pivots in the artists' 1024-unit coordinates. A smaller
        // atlas is embedded in the standalone program. Keep true alpha edges.
        enum BaoPage { Front, Walk, Turn, Right, Standing }
        static readonly Rectangle[] baoCells={
            new Rectangle(0,0,768,768),new Rectangle(768,0,512,512),
            new Rectangle(768,512,160,160),new Rectangle(928,512,160,160),new Rectangle(1088,512,64,200)
        };
        static readonly Rectangle[] baoRegions={
            new Rectangle(0,0,1024,1024),new Rectangle(0,0,1024,1024),
            new Rectangle(352,48,320,320),new Rectangle(352,64,320,320),new Rectangle(400,568,128,400)
        };
        internal static Bitmap PackBao(){
            var output=new Bitmap(1280,768,PixelFormat.Format32bppArgb);
            var names=new[]{"front-kit","walk-kit","turn","turn-right","front"};
            using(var canvas=Graphics.FromImage(output)){
                canvas.InterpolationMode=InterpolationMode.HighQualityBicubic;
                canvas.PixelOffsetMode=PixelOffsetMode.HighQuality;
                for(int i=0;i<names.Length;i++){
                    using(var image=new Bitmap(Path.Combine("art","bao",names[i]+".png"))){
                        if(image.Width!=1024||image.Height!=1024)throw new InvalidDataException(names[i]+" needs a 1024 px square");
                        canvas.DrawImage(image,baoCells[i],baoRegions[i],GraphicsUnit.Pixel);
                    }
                }
            }
            // Ignore transparent dust outside the character for window hit testing.
            var bits=output.LockBits(new Rectangle(0,0,1280,768),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
            try{
                var px=new int[1280*768];
                System.Runtime.InteropServices.Marshal.Copy(bits.Scan0,px,0,px.Length);
                for(int i=0;i<px.Length;i++)if(((uint)px[i]>>24)<15)px[i]=0;
                System.Runtime.InteropServices.Marshal.Copy(px,0,bits.Scan0,px.Length);
            }finally{output.UnlockBits(bits);}
            return output;
        }
        static class BaoArt {
            internal static readonly Bitmap Atlas=Load();
            static Bitmap Load(){
                using(var stream=typeof(CatArt).Assembly.GetManifestResourceStream("bao.png")){
                    if(stream==null)return PackBao();
                    using(var image=new Bitmap(stream))return new Bitmap(image);
                }
            }
        }
        void BaoPart(BaoPage page,float x,float y,float w,float h,float px,float py){
            var cell=baoCells[(int)page];var source=baoRegions[(int)page];
            float s=cell.Width/(float)source.Width;
            var uv=new RectangleF(cell.X+(x-source.X)*s,cell.Y+(y-source.Y)*s,w*s,h*s);
            g.DrawImage(BaoArt.Atlas,new RectangleF(x-px,y-py,w,h),uv,GraphicsUnit.Pixel);
        }
        // Separate brows, eyes and lips sit on the blank face. Eye closure
        // exposes the skin rather than painting a patch over the eyelashes.
        void BaoFace(float closed,float smile,float gap,float sway,float gazeX,float gazeY,float turn=0,float rest=0){
            const BaoPage f=BaoPage.Front;
            var hair=At(0,-5*rest,sway,1+.018f*rest,1-.08f*rest);
            BaoPart(f,524,14,232,217,640,133);End(hair);
            // Lead a turn with the face inside the hair silhouette.
            var features=At(18*turn,0,0,1-.08f*Math.Abs(turn),1);
            BaoPart(f,278,34,212,207,384,133);
            float lid=Clamp(closed);
            for(int i=0;i<2;i++){
                int side=2*i-1;
                float x=side*37+3,y=25;
                var brow=At(x+1,-2-3*smile+side*fx.Slant*3,side*fx.Slant*9,.77f,.74f);
                BaoPart(f,803+109*i,55,75,32,840+109*i,70);End(brow);
                if(lid<.86f){
                    var eye=At(x+gazeX*3,y+2*lid+gazeY*2,0,.80f,.80f*(1-lid));
                    BaoPart(f,802+110*i,107,78,56,841+110*i,136);End(eye);
                    if(expressive&&lid<.45f){Glints(x,y,.36f);Droplet(x+side*9,y+16,fx.Tear*.65f);}
                }else{
                    float k=smile>.25f?-7:6;
                    Arc("472723",3,x-18,y,x-10,y+k,x+10,y+k,x+18,y);
                }
            }
            if(gap>2){
                var mouth=At(1,73,0,.51f,.46f);SmallMouth(34,gap,5,0);End(mouth);
            }else{
                var mouth=At(1,73,0,.72f+.05f*smile,.70f);
                BaoPart(f,858,198,76,35,896,215);End(mouth);
            }
            End(features);
            var fringe=At(7*turn,-2*rest,sway*.38f,1+.018f*rest,1-.045f*rest);
            BaoPart(f,11,14,233,241,127,133);End(fringe);
        }
        void SoyHead(Mood mood,float blink,float time,float strength,float chew,float rest){
            var face=At(0,-26,0,1.01f,1.01f);
            float closed=Math.Max(Math.Max(blink,fx.Lid),Math.Max(rest,chew));
            if(mood==Mood.Pet||mood==Mood.Lick)closed=Math.Max(closed,strength);
            if(mood==Mood.Sleep)closed=1;
            float smile=mood==Mood.Pet||mood==Mood.Happy?strength:fx.Smile;
            float open=speaking?lips*28:mood==Mood.Feed?22*(1-chew)*strength:
                mood==Mood.Yawn?40*strength:mood==Mood.Happy||mood==Mood.Five?18*strength:expressive?fx.Gap:0;
            BaoFace(closed,smile,open,.7f*Sin(time*2.7)-1.2f*lookX,lookX,lookY,0,rest);
            if(festiveHat)HatAt(3,-81,7,.98f,time);
            else if(theme!=0){var pin=At(64,-64,17,.97f,.97f);Accessory(theme,3*Sin(time*3));End(pin);}
            if(mood==Mood.Sleep){
                float radius=4+5*Curve(.5+.5*Sin(time*2.25));
                float x=2+radius*.88f,y=54+radius*.43f;
                E(x,y,radius,radius,"80D9F6FF","9182A6B9",1.1f);
                E(x+radius*.18f,y-radius*.55f,1.65f,1.1f,White);
            }
            End(face);
        }
        void BaoScarf(bool walk,float wave){
            // A short overlap below the knot hides the rotation of the tails.
            var loose=At(0,84,wave);g.TranslateTransform(0,-84);
            if(walk)BaoPart(BaoPage.Walk,314,389,145,125,386,306);
            else BaoPart(BaoPage.Front,308,375,151,129,383,292);
            End(loose);
            if(walk)BaoPart(BaoPage.Walk,314,299,145,103,386,306);
            else BaoPart(BaoPage.Front,308,285,151,103,383,292);
        }
        Pose baoCoat;
        void SoyDesk(float x,float y,float tilt,float rest,float time,float center){
            baoCoat=new Pose{X=center+(x-center)*.55f,Y=181+(y-157)*.42f,Angle=tilt*.33f,Width=.87f,Height=.73f-.09f*rest};
            var coat=At(baoCoat.X,baoCoat.Y,baoCoat.Angle,baoCoat.Width,baoCoat.Height);
            BaoPart(BaoPage.Front,548,273,182,235,640,273);
            var neck=At(0,4,0,.78f,.86f);
            BaoPart(BaoPage.Front,79,326,100,122,128,409);End(neck);
            var scarf=At(0,-19,0,.94f,1.02f);
            BaoScarf(false,Sin(time*2.55f)*1.2f-tilt*.28f);End(scarf);
            End(coat);
        }
        void BaoArm(int side,PointF shoulder,PointF elbow,PointF palm,float scale,bool walking,int nearSide=0){
            float vx=palm.X-elbow.X,vy=palm.Y-elbow.Y;
            float span=Math.Max(1,(float)Math.Sqrt(vx*vx+vy*vy));
            float dist=Math.Min((walking?39:32)*scale,.40f*span);
            var wrist=new PointF(palm.X-dist*vx/span,palm.Y-dist*vy/span);
            float angle=(float)Math.Atan2(-vx,vy)*57.29578f;
            if(walking&&vy>0)angle*=.68f;
            float width=(walking&&nearSide!=0?nearSide:-side)*scale;
            // The top of the wrist lives inside the ribbed cuff, even on the
            // short arm used while typing. Draw it before the forearm.
            var hand=At(wrist.X,wrist.Y,angle,width*(walking?.94f:.96f),scale*(walking?.92f:.83f));
            if(walking&&nearSide!=0){
                if(side==nearSide)BaoPart(BaoPage.Walk,394,870,58,107,425,896);
                else BaoPart(BaoPage.Walk,394,622,48,104,420,650);
            }
            else BaoPart(BaoPage.Front,389,600,66,111,431,632);
            End(hand);
            BaoSleeve(shoulder,elbow,wrist,scale*25.5f);
        }
        void SoyArm(int side,float x,float y,float swell,bool raised){
            var a=BaoSocket(side);
            var palm=new PointF(x,y);
            var elbow=Bend(a,palm,side,52);
            if(raised){
                float k=Curve((245-y)/55);
                elbow.X+=k*(x-side*14-elbow.X);
                elbow.Y+=k*(Math.Max(a.Y+28,y+35)-elbow.Y);
            }
            BaoArm(side,a,elbow,palm,.62f+.09f*(swell-1),false);
        }
        void BaoLeg(Upright p,Pose root,int side,PointF at,float pitch){
            float d=p.Depth;
            bool near=side==p.Near;
            float lift=(float)p.Clock.Lift(side*p.Near);
            float swing=(float)p.Clock.Swing;
            var hip=root.AtPoint(side*(16-2*d),184+side*2*swing);
            var ankle=new PointF(at.X-4*p.Yaw,at.Y-15);
            // Flex the knee during passing. The free foot folds back under
            // the thigh, the loaded ankle keeps the world-space contact point.
            var knee=new PointF((hip.X+ankle.X)*.5f+p.Yaw*(2+lift*9),(hip.Y+ankle.Y)*.5f-2*lift);
            float width=near?.344f:.331f;
            if(d>.34f){
                var shoe=At(at.X,at.Y,pitch,-Math.Sign(p.Yaw)*.44f,.348f);
                BaoPart(BaoPage.Walk,856,668,100,90,906,749);End(shoe);
            }else{
                var shoe=At(at.X,at.Y,pitch,-side*.35f,.33f);
                BaoPart(BaoPage.Front,367,864,97,112,420,969);End(shoe);
            }
            // Keep the outer seam continuous and shade the far leg into the coat.
            BaoFabric(hip,knee,new PointF(ankle.X,ankle.Y+2),width*44,near?NearTones:FarTones,true);
        }
        void BaoCoat(Upright p){
            bool turn=p.Depth>.38f;
            int facing=turn?p.Near:1;
            float swing=(float)p.Clock.Swing;
            var body=At(0,97,-swing*1.6f,.39f*facing,.419f);
            if(turn)BaoPart(BaoPage.Walk,548,286,174,231,635,294);
            else BaoPart(BaoPage.Front,549,275,181,232,640,281);
            End(body);
            var neck=At(0,93,0,.35f,.35f);
            BaoPart(BaoPage.Front,79,326,100,122,128,394);End(neck);
            var scarf=At(4*p.Yaw,84,0,facing*.392f,.38f);
            float drag=(float)(p.Clock.Support*Math.Sin(Math.PI*p.Clock.U-.8)*p.Clock.Drive);
            BaoScarf(turn,-4*p.Depth+4.5f*drag);End(scarf);
        }
        void BaoWalkHead(Brain b,Upright p){
            float d=Math.Abs(p.Look),closed=Math.Max(fx.Lid,Math.Max((float)b.Blink,p.Rest));
            float nod=(float)(p.Clock.Swing*.96-p.Clock.Drive*.42)*p.Near;
            var head=At(2*p.Look,46+2*p.Rest,nod);
            if(d<.58f){
                var front=At(5*p.Look,0,0,.405f-.024f*d,.41f);
                BaoFace(closed,0,0,nod,p.Look,0,p.Look);End(front);
            }else{
                // Preserve both drawn angles. Align eyes at the same height,
                // keeping the jaw just inside the upper fold of the scarf.
                bool right=p.Look>0;
                float scale=right?.358f:.344f;
                var face=At(0,0,0,scale,scale);
                g.TranslateTransform(-513,right?-216:-202);
                var cut=g.Save();
                if(right){
                    g.SetClip(PathOf("M 368 76 L 659 76 L 659 353 L 576 347 L 557 332 C 534 341 511 336 486 322 L 459 322 L 454 345 L 373 345 Z"),CombineMode.Intersect);
                    BaoPart(BaoPage.Right,368,76,290,283,0,0);
                }else{
                    g.SetClip(PathOf("M 368 57 L 659 57 L 658 346 L 586 346 L 574 325 L 556 310 C 523 328 498 338 464 324 L 456 333 L 372 341 Z"),CombineMode.Intersect);
                    BaoPart(BaoPage.Turn,368,57,290,290,0,0);
                }
                End(cut);
                if(closed>.48f){
                    for(int i=0;i<2;i++){
                        float x=right?(i==0?499:582):(i==0?441:526);
                        float s=(i==0)==right?1:.74f;
                        var lid=At(x,right?251:240,0,s,1);
                        using(var blush=new LinearGradientBrush(new Point(0,-24),new Point(0,25),ColorOf("F7CCBC"),ColorOf("FFE2D8")))
                            g.FillEllipse(blush,-35,-23,71,46);
                        Arc("482928",4,-27,0,-16,10,16,10,28,-1);End(lid);
                    }
                }
                End(face);
            }
            End(head);
        }
    }
}
