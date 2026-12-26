using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Tuanli {
    // A second process is needed because production sampling skips all of our own
    // windows. Drive only that process over anonymous stdin/stdout pipes.
    internal static class LiveEdgeTests {
        sealed class TestBorder : Form {
            protected override bool ShowWithoutActivation { get { return true; } }
            internal TestBorder(){
                Text="团栗 · 窗口边缘测试";
                BackColor=Color.FromArgb(234,249,243);
                FormBorderStyle=FormBorderStyle.FixedSingle;
                AutoScaleMode=AutoScaleMode.None;
                TopMost=true;
                StartPosition=FormStartPosition.Manual;
                Rectangle area=Screen.PrimaryScreen.WorkingArea;
                Bounds=new Rectangle(area.X+area.Width/3,area.Y+area.Height*2/5,
                    Math.Min(380,area.Width/3),Math.Min(160,area.Height/4));
                Controls.Add(new Label { Text="正在检查窗口移动与最小化，完成后自动关闭。", Dock=DockStyle.Fill,
                    TextAlign=ContentAlignment.MiddleCenter, ForeColor=Color.FromArgb(28,95,86) });
            }
            protected override void OnShown(EventArgs e){
                base.OnShown(e);
                Console.WriteLine(Handle.ToInt64());
                var input=new Thread(ReadCommands){IsBackground=true};
                input.Start();
            }
            void ReadCommands(){
                try{
                    // Read the pipe as UTF-8 and let the reader drop a byte order
                    // mark. The parent may prefix the line with one, and the console
                    // code page would otherwise turn it into mojibake.
                    var reader=new StreamReader(Console.OpenStandardInput(),new UTF8Encoding(false),true);
                    while(true){
                        string command=reader.ReadLine();
                        if(command==null||command=="close"){BeginInvoke(new Action(Close));return;}
                        BeginInvoke(new Action(delegate{
                            if(command=="move")Location=new Point(Left+43,Top+31);
                            if(command=="minimize")WindowState=FormWindowState.Minimized;
                        }));
                    }
                }catch(InvalidOperationException){ /* Window was closed early. */ }
            }
        }
        static double time;
        static Rectangle Sample(DesktopWorld world,long id,Func<Rectangle,bool> ready){
            var watch=Stopwatch.StartNew();
            do{
                world.Update(time+=.2,true,false);
                int index=world.Find(id);
                Rectangle rect=index<0?Rectangle.Empty:world.Windows[index].Bounds;
                if(ready(rect))return rect;
                Thread.Sleep(25);
            }while(watch.ElapsedMilliseconds<2400);
            throw new Exception("The test window did not reach the expected state.");
        }
        static void Check(bool ok,string feature){
            if(!ok)throw new Exception(feature);
            Console.WriteLine("Pass: "+feature);
        }
        [STAThread] static int Main(string[] args){
            Application.EnableVisualStyles();
            if(args.Length==1&&args[0]=="--window"){
                using(var form=new TestBorder())
                using(var expiry=new System.Windows.Forms.Timer{Interval=15000}){
                    expiry.Tick+=delegate{form.Close();};
                    expiry.Start();Application.Run(form);
                }
                return 0;
            }
            try{
                var start=new ProcessStartInfo(Application.ExecutablePath,"--window"){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
                };
                using(var child=Process.Start(start))
                using(var brain=new Brain(new Random(1))){
                    try{
                        var world=new DesktopWorld();
                        long id=long.Parse(child.StandardOutput.ReadLine());
                        Rectangle edge=Sample(world,id,r=>!r.IsEmpty);
                        Check(edge.Width>=120&&edge.Height>=76,"Real external window frame sampled");
                        var route=new Trail();
                        var size=new Size(180,153);
                        Point origin=new Point(edge.Left+(edge.Width-size.Width)/2,edge.Top-142);
                        route.Drop();
                        Point p=route.Step(world,size,origin,brain,.02,null);
                        Check(route.Attached&&brain.Perched,"Real top edge supports a resting pet");
                        child.StandardInput.WriteLine("move");
                        Rectangle moved=Sample(world,id,r=>!r.IsEmpty&&r.X!=edge.X&&r.Y!=edge.Y);
                        Point p2=route.Step(world,size,p,brain,.025,null);
                        Check(brain.Perched&&p2.X-p.X==moved.X-edge.X&&p2.Y-p.Y==moved.Y-edge.Y,
                            "Pet follows test window movement in both axes");
                        child.StandardInput.WriteLine("minimize");
                        Sample(world,id,r=>r.IsEmpty);
                        Point p3=route.Step(world,size,p2,brain,.08,null);
                        Check(!route.Attached&&route.InFlight&&!brain.Perched&&p3.Y>p2.Y,
                            "Minimizing the test window detaches pet and starts gravity");
                        child.StandardInput.WriteLine("close");
                        Check(child.WaitForExit(3000)&&child.ExitCode==0,"Temporary test window disposed");
                        Sample(world,id,r=>r.IsEmpty);
                    }finally{
                        if(!child.HasExited){child.StandardInput.Close();child.WaitForExit(2000);}
                    }
                }
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
