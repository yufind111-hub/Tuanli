using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using Tuanli;

class AnatomyTests {
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    static void Bindings(){
        using(var one=Rig.Unified())
        using(var pet=Rig.Quadruped())
        using(var old=Rig.Template(false)){
            foreach(var rig in new[]{one,pet,old})using(var copy=Rig.Decode(rig.Encode()))
                Check(copy!=null&&copy.Structure==rig.Structure,"lost rig type");
            one.Structure=9;Check(Rig.Decode(one.Encode())==null,"invalid rig type");one.Structure=1;
            var demo=new RigMotion();
            for(int action=1;action<Rig.Names.Length;action++)for(int i=0;i<36;i++){
                demo.Sample(one,400,460,i*.08,action,null,null);
                var a=demo.Bone[0];var b=demo.Bone[1];
                Check(a.Angle==b.Angle&&a.X==b.X&&a.Y==b.Y,"one-piece neck drift");
            }
            for(int i=0;i<2;i++){
                double phase=.25+.5*i;
                demo.Sample(pet,400,400,phase*Gait.For(Temper.Guest).Seconds,3,null,null);
                var cycle=new WalkCycle(phase,1,100,1);
                for(int j=0;j<4;j++){
                    var tip=pet.At(j*3+3,400,400);
                    var world=demo.Bone[10+j].Apply(tip);
                    bool raised=(j==0||j==3)==(i==0);
                    Check(cycle.Paw(j).Planted!=raised,"diagonal pair");
                    Check(Math.Abs(tip.Y-world.Y-(raised?9.3f:0))<.6f,"paw height "+j);
                }
            }
            using(var img=new Bitmap(128,128))
            using(var form=new RigEditor(img,old.Encode())){
                form.Show();
                ((Button)form.Controls["quad"]).PerformClick();
                Check(!form.Controls["mirror"].Enabled&&((ComboBox)form.Controls["joint"]).Items[3].ToString()=="远前爪","quad layout");
                ((Button)form.Controls["united"]).PerformClick();
                Check(form.Controls["mirror"].Enabled,"mirror reset");
                ((Button)form.Controls["save"]).PerformClick();
                using(var saved=Rig.Decode(form.Result))Check(saved.Structure==1,"preset save");
            }
        }
        Console.WriteLine("Anatomy OK presets, editor, rigid head and diagonal footfalls");
    }
    static void Legacy(){
        string home=System.IO.Path.Combine("build","anatomy-profile",Guid.NewGuid().ToString("N"));
        var old=new Character(home,"bee","蜜糖蜂");
        // The bee's built-in card now carries its own name, so the legacy name has to
        // be written explicitly to reproduce a save made before that rename.
        old.Data.Name="蜜糖蜂";old.Data.Identity="一只忙着收集花蜜的小蜜蜂";old.Data.Interests="花园、跳舞、分享蜂蜜";
        old.Data.Tone="自定义语气";old.Save(old.Data);
        var soy=new Character(home,"bee","豆奶");
        Check(!soy.Unreadable&&soy.Data.Name==soy.Defaults.Name&&soy.Data.Identity==soy.Defaults.Identity&&
            soy.Data.Interests==soy.Defaults.Interests&&soy.Data.Tone=="自定义语气","legacy default migration");
        soy.Save(soy.Data);
        var bun=new Character(home,"bee","豆包");
        Check(bun.Data.Name==bun.Defaults.Name&&bun.Data.Tone=="自定义语气","Doubao upgrade");
        soy.Data.Name="豆花";soy.Data.Identity="自定义身份";soy.Save(soy.Data);
        var next=new Character(home,"bee","豆包");
        Check(next.Data.Name=="豆花"&&next.Data.Identity=="自定义身份","user character override");
        Console.WriteLine("Anatomy OK encrypted character migration and custom persona");
    }
    static void Sheet(){
        using(var art=new CatArt())
        using(var square=new Bitmap("package/stage/portrait.png"))
        using(var bob=new Bitmap("package/stage/bob.png"))
        using(var pair=new BobPair(new Bitmap("package/stage/cheer.png")))
        using(var sheet=new Bitmap(320*5,272*4))
        using(var g=Graphics.FromImage(sheet)){
            g.Clear(Color.FromArgb(246,243,235));bob.Tag=pair;square.Tag="square";
            int[] actors={1,0,3,4};
            for(int row=0;row<4;row++)for(int i=0;i<5;i++){
                int id=actors[row];
                using(var b=new Brain(new Random(41)){Friend=(Companion)id,Theme=0,Sound=false,ExternalSpeech=true}){
                    if(id==3)b.Picture=square;if(id==4)b.Picture=bob;
                    if(i==0){b.Key();b.Tick(.06);}
                    if(i==1){b.HighFive(1);b.Tick(.34);}
                    if(i==2){b.Nap();b.Tick(2.72);}
                    if(i>=3){b.Stride=i==3?1:-1;b.TravelPhase=i==3?.25:.67;b.TravelTurn=b.Stride;}
                    var save=g.Save();g.TranslateTransform(i*320,row*272);art.Frame(g,320,272,b,0,0);g.Restore(save);
                }
            }
            sheet.Save("build/Anatomy.png",ImageFormat.Png);
        }
        Console.WriteLine("Anatomy OK 20 action previews");
    }
    [STAThread]static int Main(){
        try{Sheet();Bindings();Legacy();return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
