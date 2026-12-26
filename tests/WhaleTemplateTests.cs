using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using Tuanli;

internal static class WhaleTemplateTests {
    static void Require(bool ok,string text){if(!ok)throw new Exception(text);}
    static double Distance(PointF a,PointF b){return Math.Abs(a.X-b.X)+Math.Abs(a.Y-b.Y);}
    static void Check(PosePack p,int id){
        var l=p.Layers;var r=p.Skeleton;
        Require(l.Turnable&&p.Warnings.Length==0&&r.Structure==id,"view metadata "+p.Name+" "+String.Join(",",p.Warnings));
        if(id==0)using(var reference=PosePack.BuiltInWalk()){
            var standard=reference.Layers;
            Require(l.Directional&&l.Parts.Count==48&&r.Encode()==reference.Skeleton.Encode(),"Doubao anchors");
            Require(l.Board==standard.Board&&l.Mouse==standard.Mouse&&l.GroundY==standard.GroundY&&
                l.DeskHandBacks&&l.DeskForeshortening==standard.DeskForeshortening,"desk parameters");
            for(int i=0;i<48;i++){
                var actual=l.Parts[i];var expected=standard.Parts[i];
                Require(actual.bone==expected.bone&&actual.view==expected.view&&actual.hideAtDesk==expected.hideAtDesk,"layer "+i);
            }
        }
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
                        Require(pose.BodyView==2&&pose.Mirror==(id!=0&&sign>0)&&pose.Right==(id==0&&sign>0),"facing");
                        var a=pose.Bones;
                        if(id==1)Require(a[0].Equals(a[1]),"unified");
                        for(int j=0;j<4;j++){
                            int n=2+j*2,i=1+j*3;
                            seam=Math.Max(seam,Distance(a[n].At(r.At(i+1,w,h)),a[n+1].At(r.At(i+1,w,h))));
                            seam=Math.Max(seam,Distance(a[n+1].At(r.At(i+2,w,h)),a[10+j].At(r.At(i+2,w,h))));
                        }
                        int leg=pose.Right?half:1-half;
                        var contact=a[12+leg].At(r.At(9+3*leg,w,h));
                        double x=sign*Gait.Progress(phase)*Gait.For(b.Nature).Distance+(pose.Mirror?-1:1)*contact.X*height/h;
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
            Require(q.Layers.Turnable&&q.Layers.GroundY==l.GroundY&&q.Layers.Masks[2]==l.Masks[2],"library restore");
        }
        File.Delete(tmp);
    }
    [STAThread] static int Main(string[] args){
        try{Run(args);return 0;}
        catch(Exception error){Console.WriteLine(error.Message+" "+error.StackTrace);return 1;}
    }
    static void Run(string[] args){
        string dir=args.Length>0?args[0]:Path.Combine("build","template-test-"+Guid.NewGuid().ToString("N"));
        if(args.Length==0){
            Directory.CreateDirectory(dir);
            var html=new WalkWorkshop().Generate(dir);
            Require(!html.Contains("__DATA__")&&html.Contains("side-body.png"),"workshop");
            Require(File.ReadAllText(Pet.WriteWorkshop(dir))==html,"same embedded template");
            Console.WriteLine(dir);
        }
        using(var human=PosePack.Load(Path.Combine(dir,"01-Human.zip")))
        using(var capsule=PosePack.Load(Path.Combine(dir,"02-Unified.zip"))){
            Check(human,0);Check(capsule,1);
            if(args.Length<=1)return;
            Render(human,capsule);
        }
    }
    static void Render(PosePack a,PosePack b){
        Directory.CreateDirectory("build/Walking");
        using(var pet=new Brain{Friend=Companion.CustomA,Sound=false})
        using(var font=new Font("Microsoft YaHei UI",16,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var ink=new SolidBrush(Color.FromArgb(32,56,77)))
        using(var pen=new Pen(Color.FromArgb(217,220,214))){
            for(int f=0;f<160;f++){
                int n=f%80,dir=f<80?1:-1;
                double phase=Math.Min(3,n/24.0);
                double root=Gait.Progress(phase)*84;
                float facing=n<72?dir:dir*(float)Math.Cos(Math.PI*(n-72)/8);
                pet.Stride=dir;pet.TravelPhase=phase;pet.TravelTurn=facing;
                pet.EntryWeight=1;
                float x=(float)(dir>0?root:252-root);
                using(var bitmap=new Bitmap(650,460))
                using(var g=Graphics.FromImage(bitmap)){
                    g.Clear(Color.FromArgb(249,248,244));
                    for(int k=0;k<2;k++){
                        float ground=212+225*k;
                        g.DrawString(k==0?"01   双足人形":"02   头身一体",font,ink,18,18+225*k);
                        g.DrawLine(pen,18,ground,632,ground);
                        for(int j=0;j<23;j++)g.DrawLine(pen,29+j*27,ground,29+j*27,ground+(j%3==0?9:4));
                        var st=g.Save();
                        g.TranslateTransform(108+x*.64f,ground-345*.64f);g.ScaleTransform(.64f,.64f);
                        pet.Skin=k==0?a:b;
                        PoseRenderer.Paint(g,pet);
                        pet.Skin=null;g.Restore(st);
                    }
                    bitmap.Save("build/Walking/"+f.ToString("D3")+".png",ImageFormat.Png);
                }
            }
        }
    }
}
