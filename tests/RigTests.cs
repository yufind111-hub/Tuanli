using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Tuanli;
class RigTests {
    [STAThread] static void Main(){
        Application.EnableVisualStyles();
        if(Rig.Decode("{}")!=null||Rig.Decode("bad")!=null)throw new Exception();
        string home=Path.GetFullPath("build/rig-"+Guid.NewGuid().ToString("N"));
        using(var p=PosePack.Load(File.Exists("examples/绮月-全身动作包.zip")?"examples/绮月-全身动作包.zip":"bob.png")){
            p.Skeleton=File.Exists("examples/绮月.rig.json")?Rig.Decode(File.ReadAllText("examples/绮月.rig.json")):Rig.Template(false);
            using(var editor=new RigEditor(p.Preview,p.Skeleton.Encode()))
            using(var shot=new Bitmap(editor.Width,editor.Height)){
                editor.Show();Application.DoEvents();editor.DrawToBitmap(shot,editor.ClientRectangle);shot.Save("build/rig-ui.png");
            }
            using(var bmp=new Bitmap(900,310))using(var g=Graphics.FromImage(bmp)){
                g.Clear(Color.Beige);
                for(int i=0;i<3;i++){
                    p.Skeleton.Motion=i+1;
                    PoseRenderer.DrawPreview(g,new Rectangle(i*300,0,300,310),p,"auto",.25,p.Skeleton);
                }
                bmp.Save("build/rig-test.png");
                int diff=0;
                for(int y=0;y<310;y++)for(int x=0;x<300;x++)if(bmp.GetPixel(x,y)!=bmp.GetPixel(x+300,y))diff++;
                if(diff<50)throw new Exception("wave stationary");
            }
            using(var frame=new Bitmap(300,300))using(var g=Graphics.FromImage(frame))foreach(bool small in new[]{true,false})using(var preset=Rig.Template(small)){for(int m=1;m<=6;m++)for(int f=0;f<6;f++)preset.Draw(g,p.Preview,new RectangleF(24,24,240,240),f*.15,m);}
            var store=new PoseStorage(home);store.Save(p,"auto",false,true,true);
            using(var copy=store.Load()){
                if(copy.Skeleton.Encode()!=p.Skeleton.Encode())throw new Exception("restore");
                string id=copy.CharacterKey;
                copy.Skeleton.Strength=39;
                store.Save(copy,"auto",false,true,false);
                using(var saved=store.Load()){
                    if(saved.CharacterKey!=id||saved.Skeleton.Strength!=39)throw new Exception("identity");
                    saved.Skeleton.Dispose();saved.Skeleton=null;
                    store.Save(saved,"auto",false,true,false);
                    using(var plain=store.Load())if(plain.Skeleton!=null||plain.CharacterKey!=id)throw new Exception("unbind");
                }
            }
        }
        Console.WriteLine("Rig OK");
    }
}



