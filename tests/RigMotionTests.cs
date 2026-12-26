using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Windows.Forms;
using Tuanli;

internal class RigMotionTests {
    static void Check(bool value,string label){if(!value)throw new Exception(label);}
    static double Gap(PointF a,PointF b){return Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y));}
    static void Geometry(Rig r,RigLayers layers,int width,int height){
        var motion=new RigMotion();
        for(int id=1;id<Rig.Names.Length;id++)for(int f=0;f<90;f++){
            motion.Sample(r,width,height,f/30.0,id,layers,null);
            for(int j=0;j<4;j++){
                int root=1+3*j,bone=2+2*j;
                var a=r.At(root,width,height);var b=r.At(root+1,width,height);var c=r.At(root+2,width,height);
                var aa=motion.Bone[0].Apply(a);var bb=motion.Bone[bone].Apply(b);var cc=motion.Bone[bone+1].Apply(c);
                Check(Gap(aa,motion.Bone[bone].Apply(a))<.001&&Gap(bb,motion.Bone[bone+1].Apply(b))<.001&&
                      Gap(cc,motion.Bone[10+j].Apply(c))<.001,"joint continuity");
                Check(Math.Abs(Gap(aa,bb)-Gap(a,b))<.001&&Math.Abs(Gap(bb,cc)-Gap(b,c))<.001,"bone lengths");
                Check(Gap(c,motion.Bone[bone+1].Unapply(cc))<.001,"inverse consistency");
            }
        }
    }
    static void Controls(PosePack p){
        using(var brain=new Brain(new Random(42)){Skin=p,Sound=false,SeaDeskRest=true,SleepAfter=0})
        using(var bmp=new Bitmap(440,374))
        using(var g=Graphics.FromImage(bmp)){
            var motion=new RigMotion();
            brain.WhalePointer(.12f,0,false,false);brain.Tick(.05);
            brain.WhalePointer(.12f,0,true,false);brain.Mouse(true);brain.Tick(.07);
            Check(brain.SeaReach==0,"stationary click");
            brain.WhalePointer(.52f,0,true,false);brain.Mouse(false);brain.Tick(.27);
            Check(brain.SeaReach>.99f&&brain.SeaPress(false)>.9,"moving mouse");
            brain.Key();brain.Tick(.05);
            Check(brain.LeftTap>.95&&brain.RightTap<.01,"free hand when dragging");
            motion.Sample(p.Skeleton,768,1080,brain.Time,9,p.Layers,brain);
            var wrist=motion.Bone[5].Apply(p.Skeleton.At(6,768,1080));
            Check(Math.Abs(wrist.X-670)<22&&wrist.Y>745&&wrist.Y<818,"wrist at mouse "+wrist);
            PoseRenderer.Paint(g,brain);Check(brain.SkinFrame=="idle","mouse overrides typing still");bmp.Save("build/rig-pointer.png");
            brain.Tick(.50);
            Check(brain.SeaReach==0,"hand back on keys");
            motion.Sample(p.Skeleton,768,1080,brain.Time,9,p.Layers,brain);
            wrist=motion.Bone[5].Apply(p.Skeleton.At(6,768,1080));
            Check(wrist.X>395&&wrist.X<510,"wrist at keyboard "+wrist);
            brain.Skin=null;
        }
    }
    static void CheckSnapshot(PosePack p,string home){
        var storage=new PoseStorage(home);
        storage.Save(p,"auto",false,true,true);
        using(var restored=storage.Load()){
            Check(restored.Skeleton.Encode()==p.Skeleton.Encode()&&restored.Layers.Parts.Count==12,"saved skeleton");
            Check(restored.Preview.Size==p.Preview.Size&&restored.Layers.Parts[3].dest==p.Layers.Parts[3].dest,"shared coordinates");
            string id=restored.CharacterKey;
            restored.Skeleton.Motion=7;
            storage.Save(restored,"auto",false,true,false);
            using(var changed=storage.Load()){
                Check(changed.CharacterKey==id&&changed.Skeleton.Motion==7,"change action");
                changed.Skeleton.Dispose();changed.Skeleton=null;
                storage.Save(changed,"auto",false,true,false);
                using(var off=storage.Load())Check(off.Skeleton==null&&off.Layers!=null,"disable after restart");
            }
        }
    }
    static void Reject(string home,string json){
        var dir=Path.Combine(home,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"pack.json"),json);
        File.Copy("examples/Tangerine/parts.png",Path.Combine(dir,"parts.png"));
        try{using(var invalid=PosePack.Load(dir))throw new Exception("bad layer accepted");}
        catch(InvalidDataException){}
    }
    static void Render(PosePack p){
        using(var image=new Bitmap(1350,1500))
        using(var g=Graphics.FromImage(image)){
            g.Clear(Color.FromArgb(238,245,249));
            for(int i=0;i<9;i++){
                p.Skeleton.Motion=i+1;
                var area=new Rectangle(i%3*450,i/3*500,450,500);
                PoseRenderer.DrawPreview(g,area,p,"auto",i==8?1.39:.23,p.Skeleton);
            }
            image.Save("build/rig-sheet.png");
        }
        p.Skeleton.Motion=0;
        using(var editor=new RigEditor(p.Preview,p.Skeleton.Encode(),p.Layers))
        using(var shot=new Bitmap(editor.Width,editor.Height)){
            editor.Opacity=0;editor.ShowInTaskbar=false;editor.Show();Application.DoEvents();
            editor.DrawToBitmap(shot,editor.ClientRectangle);
            shot.Save("build/rig-layer-ui.png");
            Check(editor.Controls["motion"]!=null&&editor.Controls["fit"]!=null,"new controls");
            var choice=(ComboBox)editor.Controls["motion"];choice.SelectedIndex=9;
            ((Button)editor.Controls["pause"]).PerformClick();
            Check(editor.Controls["pause"].Text=="继续预览","pause");
            ((Button)editor.Controls["edit"]).PerformClick();
            ((Button)editor.Controls["undo"]).PerformClick();
            Check(choice.SelectedIndex==0,"undo");
        }
        using(var studio=new PoseStudio(p,"auto",null))
        using(var shot=new Bitmap(studio.Width,studio.Height)){
            studio.Opacity=0;studio.ShowInTaskbar=false;studio.Show();Application.DoEvents();
            studio.DrawToBitmap(shot,studio.ClientRectangle);
            shot.Save("build/rig-layer-studio.png");
            Check(!studio.Controls["half"].Enabled&&studio.RigData!=null,"whole-body parts");
            ((Button)studio.Controls["idle"]).PerformClick();
            Check(studio.SelectedPose=="idle"&&studio.RigData!=null,"fixed idle keeps binding");
            foreach(Control entry in studio.Controls)
                if(entry.AccessibleName=="键鼠")((Button)entry).PerformClick();
            using(var rig=Rig.Decode(studio.RigData))Check(studio.SelectedPose=="auto"&&rig.Motion==9,"shortcut");
            ((Button)studio.Controls["auto"]).PerformClick();
            using(var rig=Rig.Decode(studio.RigData))Check(rig.Motion==0,"resume interaction");
        }
        using(var a=new Bitmap(300,300))
        using(var b=new Bitmap(300,300)){
            using(var g=Graphics.FromImage(a))PoseRenderer.DrawPreview(g,new Rectangle(0,0,300,300),p,"idle",.2,p.Skeleton);
            using(var g=Graphics.FromImage(b))PoseRenderer.DrawPreview(g,new Rectangle(0,0,300,300),p,"idle",25.4,p.Skeleton);
            for(int x=0;x<300;x+=3)for(int y=0;y<300;y+=3)
                Check(a.GetPixel(x,y)==b.GetPixel(x,y),"fixed idle cannot cycle");
        }
        bool invoked=false;
        using(var editor=new RigEditor(p.Preview,p.Skeleton.Encode(),p.Layers,delegate{invoked=true;return false;}))
        using(var shot=new Bitmap(editor.Width,editor.Height)){
            editor.Opacity=0;editor.ShowInTaskbar=false;editor.Show();Application.DoEvents();
            ((Button)editor.Controls["switch"]).PerformClick();
            Check(invoked&&editor.DialogResult==DialogResult.None&&editor.Controls["disable"]==null,"standalone");
            editor.DrawToBitmap(shot,editor.ClientRectangle);
            shot.Save("build/rig-standalone.png");
        }
    }
    [STAThread] static int Main(string[] args){
        try{
            Application.EnableVisualStyles();
            string root=Path.GetFullPath("build/rig-v2-"+Guid.NewGuid().ToString("N"));
            using(var pack=PosePack.Load(args.Length==0?"examples/Tangerine":args[0])){
                Check(pack.Skeleton!=null&&pack.Layers.Parts.Count==12&&pack.Preview.Width==768,"layers");
                Check(pack.Preview.GetPixel(2,2).A<16&&pack.Preview.GetPixel(384,270).A>160,"transparency");
                Render(pack);Geometry(pack.Skeleton,pack.Layers,768,1080);Controls(pack);CheckSnapshot(pack,root);
                using(var fit=Rig.Fit(pack.Preview)){
                    Check(fit.Points[1]>.32&&fit.Points[1]<.61&&fit.Points[2]<fit.Points[8],"fit chibi "+fit.Encode());
                    Console.WriteLine("Fit neck "+fit.Points[1]);
                }
            }
            string hybrid=Path.Combine(root,"mixed.zip");
            ZipFile.CreateFromDirectory("examples/Tangerine",hybrid);
            using(var zip=ZipFile.Open(hybrid,ZipArchiveMode.Update))
                zip.CreateEntryFromFile("examples/Tangerine/props.png","type.png");
            using(var mixed=PosePack.Load(hybrid)){
                Check(mixed.Has("type"),"hybrid pack");
                Controls(mixed);
            }
            using(var bitmap=new Bitmap(12,12))
            using(var normal=Rig.Fit(bitmap)){
                Geometry(normal,null,274,476);
                Check(Rig.Decode(normal.Encode())!=null,"fit fallback");
            }
            float a,b;
            RigMotion.Reach(PointF.Empty,PointF.Empty,new PointF(2,0),PointF.Empty,1,out a,out b);
            Check(a==0&&b==0,"degenerate chain");
            const string prefix="{\"canvas\":[768,1080],\"layers\":[{\"file\":\"parts.png\",";
            Reject(root,prefix+"\"bone\":\"unmapped\"}]}");
            Reject(root,prefix+"\"bone\":\"body\",\"x\":-1,\"y\":0,\"w\":4,\"h\":2}]}");
            Reject(root,prefix+"\"bone\":\"body\",\"left\":0,\"top\":1,\"width\":2147483647,\"height\":3}]}");
            Reject(root,prefix+"\"bone\":\"head\"}]}");
            Console.WriteLine("RigMotion OK: 9 actions, 2 skeletons, joints, IK, alpha, input, snapshot, editor and invalid layers");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.Message+" "+e.StackTrace);return 1;}
    }
}
