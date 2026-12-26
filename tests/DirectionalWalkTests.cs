using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using Tuanli;

internal static class DirectionalWalkTests {
    static void Require(bool ok,string text){if(!ok)throw new Exception(text);}
    static double Distance(PointF a,PointF b){return Math.Abs(a.X-b.X)+Math.Abs(a.Y-b.Y);}
    static void CheckHands(RigLayers layers,int view,int near){
        // The broader dorsal sprite belongs to the near arm, the narrower
        // curled palm edge to the far arm. Both cuffs overlap their wrists.
        int[] widths=new int[2];
        for(int j=0;j<2;j++){
            int hand=layers.Parts.FindIndex(s=>s.view==view&&s.bone==10+j);
            int cuff=layers.Parts.FindIndex(s=>s.view==view&&s.bone==3+2*j);
            Require(hand>=0&&cuff>hand,"wrist must tuck under cuff");
            var part=layers.Parts[hand];
            widths[j]=part.dest.Width;
            int y=483+30-part.dest.Y;
            int first=part.texture.Width,last=-1,gap=0;
            for(int x=0;x<part.texture.Width;x++){
                if(part.texture.GetPixel(x,y).A<120)continue;
                if(last>=0&&x>last+2)gap=x;
                first=Math.Min(first,x);last=x;
            }
            Require(first<last,"hand artwork missing");
            if(j==near){
                Require(gap>0,"thumb silhouette missing");
                Require((gap-first<last-gap)==(view==2),"thumb must point forward");
            }
        }
        Require(widths[near]>widths[1-near],"wrong palm side");
    }
    static void Check(PosePack p,int id){
        var l=p.Layers;var r=p.Skeleton;
        Require(l.Parts.Count==48&&l.Directional&&l.Turnable&&p.Warnings.Length==0&&r.Structure==id,"view metadata "+p.Name);
        CheckHands(l,2,1);CheckHands(l,4,0);
        var rig=new RigMotion();
        int w=l.Canvas.Width,h=l.Canvas.Height;
        double drift=0,seam=0;
        using(var b=new Brain{Friend=Companion.CustomA,Sound=false}){
            foreach(float height in new[]{215f,300f,365f})
            foreach(int sign in new[]{-1,1}){
                b.Stride=sign;b.TravelTurn=sign;
                for(int half=0;half<2;half++){
                    double start=0;
                    for(int f=0;f<=60;f++){
                        double phase=(half+f/60.0)*.5;
                        b.TravelPhase=phase;
                        rig.Sample(r,w,h,0,3,l,b,-b.Steps.Elevation(12)/height,height);
                        var pose=rig.Turn;
                        Require(pose.BodyView==2&&!pose.Mirror&&pose.Right==(sign>0),"facing");
                        var a=pose.Bones;
                        Require(pose.Layer(l,1)==(sign>0?4:2),"handed artwork");
                        foreach(var t in a)Require(t.A*t.D-t.C*t.B>0,"reflected artwork");
                        if(f==0){
                            // Same-side wrist travels opposite to the foot at strike.
                            int near=sign>0?0:1;
                            var wrist=a[10+near].At(r.At(3+near*3,w,h));
                            var shoulder=a[2+2*near].At(r.At(1+near*3,w,h));
                            Require((wrist.X-shoulder.X)*sign*(half==0?1:-1)<0,"counter swing");
                        }
                        if(id==1)Require(a[0].Equals(a[1]),"unified");
                        for(int j=0;j<4;j++){
                            int n=2+j*2,i=1+j*3;
                            seam=Math.Max(seam,Distance(a[n].At(r.At(i+1,w,h)),a[n+1].At(r.At(i+1,w,h))));
                            seam=Math.Max(seam,Distance(a[n+1].At(r.At(i+2,w,h)),a[10+j].At(r.At(i+2,w,h))));
                        }
                        int leg=sign>0?half:1-half;var contact=a[12+leg].At(r.At(9+3*leg,w,h));
                        double x=sign*Gait.Progress(phase)*Gait.For(b.Nature).Distance+contact.X*height/h;
                        if(f==0)start=x;
                        drift=Math.Max(drift,Math.Abs(x-start));
                    }
                }
            }
            Require(drift<.002&&seam<.002,"skate "+drift+" seam "+seam);
            Console.WriteLine(p.Name+" max drift "+drift+" max hinge error "+seam);
            int mask=0;
            for(int i=-10;i<=10;i++){
                b.TravelTurn=i/10f;
                rig.Sample(r,w,h,0,3,l,b,0,300);
                mask|=1<<rig.Turn.BodyView;
            }
            Require(mask==7,"turn sequence");
            rig.Sample(r,w,h,0,9,l,null);
            Require(rig.Turn==null&&rig.Desk,"return to desk");
        }
        string tmp=Path.Combine("build",Guid.NewGuid().ToString("N")+".zip");
        p.SaveSnapshot(tmp);
        using(var q=PosePack.Load(tmp)){
            Require(q.Layers.Directional&&q.Layers.GroundY==l.GroundY&&q.Layers.Masks[2]==l.Masks[2],"library restore");
        }
        File.Delete(tmp);
    }
    [STAThread]static void Main(){
        using(var p=PosePack.BuiltInWalk()){
            Require(p!=null,"missing bundled Doubao");
            Check(p,0);
        }
    }
}
