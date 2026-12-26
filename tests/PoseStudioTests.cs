using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Tuanli;

internal static class PoseStudioTests {
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool ok,string label){if(!ok)throw new Exception("Pose studio: "+label);}
    static void Capture(Form view,string name){
        using(var img=new Bitmap(view.Width,view.Height)){
            view.DrawToBitmap(img,view.ClientRectangle);
            img.Save("build/"+name+".png",System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static void Layout(PoseStudio studio){
        foreach(Control item in studio.Controls)if(item.Visible){
            Check(studio.ClientRectangle.Contains(item.Bounds),"outside form "+item.Name);
            foreach(Control other in studio.Controls)if(item!=other&&other.Visible)
                Check(!item.Bounds.IntersectsWith(other.Bounds),"overlap "+item.Name+" / "+other.Name);
        }
    }
    static void Open(PoseStudio w){
        w.Opacity=0;
        w.Show();
        Application.DoEvents();
        Layout(w);
    }
    static void Click(PoseStudio w,string id){
        ((Button)w.Controls[id]).PerformClick();Application.DoEvents();
    }
    static void Drop(PoseStudio w,string path){
        var data=new DataObject(DataFormats.FileDrop,new string[]{path});
        var e=new DragEventArgs(data,0,0,0,DragDropEffects.Copy,DragDropEffects.None);
        typeof(PoseStudio).GetMethod("OnDragEnter",Private).Invoke(w,new object[]{e});
        Check(e.Effect==DragDropEffects.Copy,"drop rejected");
        typeof(PoseStudio).GetMethod("OnDragDrop",Private).Invoke(w,new object[]{e});
        var timer=Stopwatch.StartNew();
        while(!w.Controls["file"].Enabled){
            Check(timer.ElapsedMilliseconds<15000,"import timeout");
            Application.DoEvents();Thread.Sleep(10);
        }
        Application.DoEvents();
    }
    [STAThread]static int Main(string[] args){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        try{
            var root=Path.GetFullPath("build/pose-studio-"+Guid.NewGuid().ToString("N"));
            var folder=Directory.CreateDirectory(Path.Combine(root,"半身演示")).FullName;
            foreach(string frame in new[]{"idle","left","right","sit-left","sit-right"})
                File.Copy("bob.png",Path.Combine(folder,frame+".png"));
            File.Copy("cheer.png",Path.Combine(folder,"wave.png"));
            var archive=Path.Combine(root,"demo.zip");
            ZipFile.CreateFromDirectory(folder,archive);
            int count=0;
            using(var w=new PoseStudio(null,"auto",()=>count++)){
                Open(w);
                Check(!w.Controls["apply"].Enabled&&!w.Controls["restore"].Enabled,"empty actions");
                Capture(w,"pose-empty");
                Click(w,"guide");Check(count==1,"guide action");
                Drop(w,Path.GetFullPath("bob.png"));
                Check(w.Controls["apply"].Enabled&&w.Controls["idle"].Enabled&&w.Controls["auto"].Enabled,"single frame");
                Check(!w.Controls["type"].Enabled&&!w.Controls["sit"].Enabled&&!w.Controls["lie"].Enabled,"absent frames");
                Click(w,"sit");Check(w.SelectedPose=="auto","disabled selection");
                Click(w,"half");Check(w.SelectedHalf,"half setting");
                Click(w,"dark");Capture(w,"pose-single");
                Drop(w,folder);
                Check(w.SelectedPath==folder&&w.SelectedHalf,"folder and half detection");
                Check(w.Controls["type"].Enabled&&w.Controls["sit"].Enabled,"supported posture variants");
                Click(w,"type");Click(w,"pause");Check(w.SelectedPose=="type"&&w.Controls["pause"].AccessibleName=="继续预览","pause");
                Click(w,"pause");Check(w.Controls["pause"].AccessibleName=="暂停预览","resume");
                Drop(w,archive);
                Check(w.SelectedPath==archive,"ZIP source");
                Click(w,"sit");
                Drop(w,Path.Combine(root,"missing.zip"));
                Check(w.SelectedPath==archive&&w.SelectedPose=="sit"&&w.Controls["apply"].Enabled,"failed import preserved last valid pack");
                Click(w,"apply");Check(w.DialogResult==DialogResult.OK&&!w.Restore&&w.SelectedPath==archive,"apply");
            }
            string sample=args.Length==0?folder:args[0];
            using(var pack=PosePack.Load(sample)){
                bool original=pack.Half;
                using(var w=new PoseStudio(pack,"missing",()=>count++)){
                    Open(w);
                    Check(w.SelectedPose=="auto"&&w.SelectedPath==null,"invalid pose fallback");
                    Click(w,original?"full":"half");
                    Check(w.SelectedHalf!=original&&pack.Half==original,"preview does not mutate borrowed pack");
                    Click(w,original?"half":"full");
                    Click(w,"idle");Capture(w,"pose-preview");
                    Click(w,"type");Capture(w,"pose-typing");
                    if(args.Length>0){
                        Click(w,"idle");Capture(w,"pose-fairy");
                        Click(w,"type");Capture(w,"pose-fairy-type");
                        Click(w,"dark");
                        foreach(string key in new[]{"idle","sit","lie","prone","type","tap","wave"}){
                            Click(w,key);
                            Capture(w,"pose-fairy-"+key+"-dark");
                        }
                        Click(w,"dark");
                        Click(w,"sit");
                        Thread.Sleep(780);
                        Application.DoEvents();
                        Capture(w,"pose-fairy-sit");
                    }
                    typeof(PoseStudio).GetMethod("ScaleFor",Private).Invoke(w,new object[]{new Rectangle(0,0,1600,1000),1.5f});
                    Layout(w);Capture(w,"pose-dpi");
                    Click(w,"cancel");
                    Check(w.DialogResult==DialogResult.Cancel,"cancel");
                }
                Check(pack.Preview.Width>0,"borrowed pack lifetime");
                using(var w=new PoseStudio(pack,"idle",null)){
                    Open(w);Click(w,"wave");Click(w,"apply");
                    Check(w.DialogResult==DialogResult.OK&&!w.Restore&&w.SelectedPose=="wave"&&w.SelectedPath==null,"reused active pack");
                }
                using(var w=new PoseStudio(pack,"idle",null)){
                    Open(w);Click(w,"restore");
                    Check(w.Restore&&w.DialogResult==DialogResult.OK&&w.SelectedPath==null,"restore");
                }
            }
            Console.WriteLine("Pose studio passed: empty, PNG, folder, ZIP, missing frames, typing, pause, DPI, failed import, cancel, apply and restore.");
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
