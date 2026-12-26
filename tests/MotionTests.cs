using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using System.Windows.Forms;
using Tuanli;
class MotionTests {
    static void Check(bool pass,string name){if(!pass)throw new Exception(name);Console.WriteLine("OK "+name);}
    static void Fail(Action task,string name){
        try{task();}catch(Exception){Console.WriteLine("Rejected "+name);return;}
        throw new Exception(name);
    }
    static MotionItem Add(MotionLibrary lib,string file,string action,int key,string tool){
        var item=new MotionItem{Id=Guid.NewGuid().ToString("N"),Name=Path.GetFileNameWithoutExtension(file),
            Category="日常",Trigger=action,Enabled=true,Weight=10};
        var clock=Stopwatch.StartNew();
        MotionClip.Import(file,lib.Prepare(item),tool,key,CancellationToken.None,null);
        lib.Put(item);
        using(var shot=lib.Open(item))
        using(var canvas=new Bitmap(440,374))
        using(var g=Graphics.FromImage(canvas)){
            Console.WriteLine(file+" "+shot.Count+" frames "+shot.Duration+"s in "+clock.ElapsedMilliseconds+"ms");
            Check(shot.Count>=2&&shot.Index(shot.Duration)==0&&shot.Index(shot.Duration-.00001)==shot.Count-1,"loop");
            var t=Stopwatch.StartNew();
            for(int i=0;i<shot.Count;i++){g.Clear(Color.Transparent);shot.Draw(g,i,new RectangleF(20,20,400,324));}
            Console.WriteLine("draw ms per frame "+t.Elapsed.TotalMilliseconds/shot.Count);
            int clear=0,ink=0;
            for(int y=25;y<340;y+=3)for(int x=45;x<395;x+=3){
                var c=canvas.GetPixel(x,y);if(c.A>220)ink++;if(c.A<10)clear++;
            }
            Check(clear>500&&ink>100,"alpha and subject");
            canvas.Save("build/"+action+".png",ImageFormat.Png);
        }
        return item;
    }
    static void UI(MotionLibrary library,string home){
        using(var dialog=new MotionStudio(library,"团栗",home)){
            dialog.Opacity=0;dialog.Show();Application.DoEvents();
            var controls=dialog.Controls;
            var trigger=(ComboBox)controls.Find("触发条件",true)[0];
            var filter=(ComboBox)controls.Find("分类筛选",true)[0];
            var list=(ListBox)controls.Find("动作列表",true)[0];
            var save=(Button)controls.Find("save",true)[0];
            var title=controls.Find("动作名称",true)[0];
            int n=library.Items.Count;
            dialog.Import(Path.GetFullPath("dist/团栗挥手.gif"));
            var wait=Stopwatch.StartNew();
            while(!list.Enabled&&wait.ElapsedMilliseconds<30000){Application.DoEvents();Thread.Sleep(12);}
            Check(list.Enabled&&library.Items.Count==n+1&&trigger.SelectedIndex==0,"import starts manual");
            title.Text="午后打招呼";trigger.SelectedIndex=1;
            ((ComboBox)controls.Find("动作分类",true)[0]).Text="小惊喜";
            ((NumericUpDown)controls.Find("播放权重",true)[0]).Value=35;
            ((NumericUpDown)controls.Find("动作大小",true)[0]).Value=90;
            save.PerformClick();Application.DoEvents();
            Check(library.Items[n].Scale==90&&library.Items[n].Weight==35&&library.Items[n].Trigger=="idle"&&library.Items[n].Name=="午后打招呼","save settings");
            using(var capture=new Bitmap(dialog.ClientSize.Width,dialog.ClientSize.Height)){
                dialog.Controls[0].DrawToBitmap(capture,new Rectangle(Point.Empty,capture.Size));capture.Save("qa/动作中心.png",ImageFormat.Png);
            }
            filter.SelectedItem="小惊喜";Check(list.Items.Count==1,"category filter");
            controls.Find("搜索动作名称",true)[0].Text="不存在";
            Check(list.Items.Count==0,"name filter");
            dialog.Close();
        }
    }
    [STAThread] static int Main(string[] args){
        try{
            Application.EnableVisualStyles();
            string home=Path.GetFullPath("build/motion-test-"+Guid.NewGuid().ToString("N"));
            var lib=new MotionLibrary(home,"cat");
            var idle=Add(lib,"dist/团栗挥手.gif","idle",0,null);
            var meal=Add(lib,"tests/WalkTest.mp4","feed",24,null);
            if(args.Length>0)Add(lib,"dist/团栗挥手.webm","speaking",0,args[0]);
            var sample=new MotionLibrary(home,"cat");
            Check(sample.Items.Count==lib.Items.Count&&new MotionLibrary(home,"bee").Items.Count==0,"persistent role isolation");
            var bag=new HashSet<string>();var rng=new Random(27);
            var spare=sample.Items[1];spare.Weight=30;spare.Trigger="idle";
            int hits=0;for(int i=0;i<10000;i++)if(sample.Pick("idle",rng,bag)==spare)hits++;
            Check(hits>7250&&hits<7750,"1 to 3 weighted choice");
            spare.Enabled=false;Check(sample.Pick("idle",rng,bag).Id==idle.Id,"disabled excluded");
            Fail(()=>new MotionLibrary(home,"../evil"),"invalid role");
            Fail(()=>MotionClip.Import("tests/WalkTest.mp4",Path.Combine(home,"opaque"),null,0,CancellationToken.None,null),"opaque");
            Fail(()=>MotionClip.Import("dist/团栗挥手.gif",Path.Combine(home,"cancel"),null,0,new CancellationToken(true),null),"cancel");
            Check(Directory.GetFiles(home,"*.part",SearchOption.AllDirectories).Length==0,"no residual temp");
            using(var brain=new Brain(new Random(91)){Friend=Companion.Cat,Sound=false})
            using(var art=new CatArt())
            using(var bmp=new Bitmap(440,374))
            using(var g=Graphics.FromImage(bmp)){
                brain.SetActions(lib);var p=brain.Actions;
                Action step=()=>{g.Clear(Color.Transparent);art.Frame(g,440,374,brain,0,0);};
                brain.Tick(2.55);step();Check(p.Current==idle.Id,"idle trigger");
                brain.Key();step();Check(!p.Active,"typing interrupts idle");
                brain.Tick(2.5);brain.ChatThinking=true;step();Check(!p.Active,"unbound fallback");
                brain.ChatThinking=false;brain.Feed();step();Check(p.Current==meal.Id,"feed trigger");
                brain.Stride=1;step();Check(!p.Active,"roam priority");
                brain.Stride=0;p.Play(idle,brain);step();Check(p.Current==idle.Id,"manual priority");
                brain.Tick(3.5);step();Check(p.Current!=idle.Id,"manual end");
                brain.SetActions(new MotionLibrary(home,"bee"));step();Check(!brain.Actions.Active,"no leak after role change");
            }
            var bao=new MotionLibrary(home,"bee");
            var action=Add(bao,"dist/豆包击掌.gif","five",0,null);
            action.FullCanvas=true;bao.Put(action);
            using(var b=new Brain(new Random(84)){Friend=Companion.Bee,Sound=false})
            using(var art=new CatArt())
            using(var bmp=new Bitmap(440,374))
            using(var g=Graphics.FromImage(bmp)){
                Action render=()=>{g.Clear(Color.Transparent);art.Frame(g,440,374,b,0,0);};
                b.SetActions(new MotionLibrary(home,"bee"));
                render();Check(!b.Actions.Active,"Bao native desk");
                b.HighFive(1);render();b.Tick(.63);render();
                Check(b.Actions.Current==action.Id,"Bao high five");bmp.Save("qa/豆包击掌.png",ImageFormat.Png);
                Check(bmp.GetPixel(106,302).G>170&&bmp.GetPixel(330,124).R>202,"canvas locked keyboard and raised hand");
                b.Tick(2.8);render();Check(!b.Actions.Active,"Bao gesture ends");
                action.Trigger="thinking";bao.Put(action);b.SetActions(bao);
                b.ChatThinking=true;render();Check(b.Actions.Active,"waiting for words");
                b.ChatThinking=false;b.SpeakText("欢迎回来，今天开心吗？");render();Check(!b.Actions.Active,"thinking stops");
                action.Trigger="speaking";b.SetActions(bao);render();Check(b.Actions.Active,"talking");
                b.StopSpeaking();render();Check(!b.Actions.Active,"talking stops");
                b.SetActions(bao);b.Actions.Play(action,b);render();Check(b.Actions.Active,"one shot starts");
                b.Tick(2.6);render();Check(!b.Actions.Active,"one shot stops");
                b.Key();b.Tick(.055);render();Check(!b.Actions.Active,"Bao keyboard returns");
                bmp.Save("qa/豆包键鼠.png",ImageFormat.Png);
                b.Stride=1;b.TravelTurn=1;b.TravelPhase=.33;render();Check(!b.Actions.Active,"Bao walk returns");
                bmp.Save("qa/豆包漫游.png",ImageFormat.Png);
            }
            UI(lib,home);
            lib.Remove(meal);Check(!File.Exists(lib.FileFor(meal))&&File.Exists("tests/WalkTest.mp4"),"remove only cached file");
            File.WriteAllText(lib.FileFor(idle),"damaged");
            using(var b=new Brain{Sound=false})
            using(var g=Graphics.FromImage(new Bitmap(440,374))){
                var broken=new MotionLibrary(home,"cat");broken.Items.RemoveAll(x=>x.Id!=idle.Id);
                b.SetActions(broken);b.Tick(2.5);Check(!b.Actions.Paint(g,b),"damage fallback");
            }
            Console.WriteLine("PASS");return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
