using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Tuanli;

internal static class PoseRuntimeTests {
    static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        Console.WriteLine("Pose OK "+name);
    }
    static T Get<T>(object target,string key){
        return (T)target.GetType().GetField(key,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);
    }
    static void Layout(PosePack skin){
        using(var sheet=new Bitmap(1100,840))
        using(var page=Graphics.FromImage(sheet))
        using(var text=new Font("Microsoft YaHei UI",11))
        using(var sc=new SolidBrush(Color.FromArgb(40,78,73)))
        using(var fill=new SolidBrush(Color.FromArgb(246,241,234))){
            page.Clear(Color.FromArgb(255,252,248));
            for(int i=0;i<PosePack.Keys.Length;i++){
                int x=i%5*220,y=i/5*210;
                string key=PosePack.Keys[i];
                var bounds=new Rectangle(x+5,y+4,210,175);
                page.FillRectangle(fill,bounds);
                PoseRenderer.DrawPreview(page,bounds,skin,key,0);
                page.DrawString(key,text,sc,x+14,y+182);
            }
            sheet.Save("build/pose-sheet.png");
        }
    }
    static void Keys(PosePack p){
        foreach(var pos in new[]{"auto","type","sit","lie","prone"}){
            var stem=pos=="type"||pos=="auto"?"":pos+"-";
            using(var brain=new Brain{Skin=p,SkinPose=pos,SleepAfter=0})
            using(var art=new CatArt())
            using(var b=new Bitmap(440,374))
            using(var g=Graphics.FromImage(b)){
                brain.Tick(1);brain.Key();brain.Tick(.07);
                Check(PoseRenderer.Select(brain)==stem+"left",pos+" first keystroke");
                art.Frame(g,440,374,brain,0,0);
                var before=brain.SkinBounds;
                brain.Tick(.16);brain.Key();brain.Tick(.07);
                Check(PoseRenderer.Select(brain)==stem+"right",pos+" second keystroke");
                art.Frame(g,440,374,brain,0,0);
                var after=brain.SkinBounds;
                Check(Math.Abs(after.Bottom-before.Bottom)<.1&&Math.Abs(after.Width-before.Width)<5&&Math.Abs(after.Height-before.Height)<5,pos+" stable contact and size");
                brain.Tick(2.6);
                Check(PoseRenderer.Select(brain)==(pos=="auto"?"idle":pos),pos+" settle");
            }
        }
        using(var brain=new Brain{Skin=p,SkinPose="auto"}){
            brain.Feed();Check(PoseRenderer.Select(brain)=="feed","snack");
            brain.Tick(2.8);Check(PoseRenderer.Select(brain)=="happy","happy");
            brain.HighFive(1);Check(PoseRenderer.Select(brain)=="wave","wave");
            brain.Nap();brain.Tick(3.1);Check(PoseRenderer.Select(brain)=="lie","sleep");
        }
    }
    [STAThread]static int Main(string[] args){
        try{
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            string root=Path.GetFullPath("build/poses-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            Check(File.ReadAllText(Pet.WritePoseGuide(root))==File.ReadAllText("package/PoseGuide.html"),"offline prompt workbench");
            string input=args.Length>0?args[0]:Path.GetFullPath("examples");
            bool real=File.Exists(Path.Combine(input,"pack.json"));
            if(!real){
                input=Path.Combine(root,"fixture");Directory.CreateDirectory(input);
                foreach(string key in PosePack.Keys)File.Copy("bob.png",Path.Combine(input,key+".png"));
            }
            var storage=new PoseStorage(root);
            using(var p=PosePack.Load(input)){
                Check(p.Count==20,"all actions");
                foreach(var warn in p.Warnings)Console.WriteLine(warn);
                if(real){
                    Check(p.Warnings.Length==0,"no clipped or mismatched frames in the reference set");
                    Layout(p);
                    Keys(p);
                    if(args.Length>1)p.SaveSnapshot(args[1]);
                    string full=Path.Combine(input,"绮月-全身动作包.zip"),half=Path.Combine(input,"绮月-半身打字包.zip");
                    if(File.Exists(full))using(var zip=PosePack.Load(full)){
                        Check(zip.Count==20&&!zip.Half&&zip.Warnings.Length==0,"round-trip 20 PNG archive");
                        Keys(zip);
                    }
                    if(File.Exists(half))using(var bust=PosePack.Load(half)){
                        Check(bust.Count==5&&bust.Half&&!PoseRenderer.Supported(bust,"sit"),"half pack, disable missing poses");
                        using(var a=new Brain{Skin=bust}){
                            a.Tick(.5);a.Key();Check(PoseRenderer.Select(a)=="left","half left");
                            a.Tick(.2);a.Key();Check(PoseRenderer.Select(a)=="right","half right");
                            a.Tick(.2);a.Mouse(true);a.Tick(.12);Check(PoseRenderer.Select(a)=="tap","mouse tap");
                        }
                    }
                }
                storage.Save(p,"prone",false,true,true);
            }
            var reload=new PoseStorage(root);
            using(var p=reload.Load()){
                Check(p.Count==20&&reload.Mode=="prone"&&reload.Enabled,"persisted after closing source");
                reload.Save(p,"type",true,true,false);
            }
            using(var restored=reload.Load())Check(restored.Half&&reload.Mode=="type","body override");
            using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset)){
                var config=new Settings(root);
                using(var pet=new Pet(ev,config)){
                    pet.Show();Application.DoEvents();
                    var brain=Get<Brain>(pet,"brain");
                    int slot=config.Book.Selected;
                    var saved=config.Book.Pictures[slot];
                    Check(brain.Skin!=null&&brain.SkinPose=="type"&&brain.Skin.Half,"desktop initial pose");
                    pet.ApplySkin(null,"sit",false);
                    Check(brain.SkinPose=="sit"&&!brain.Skin.Half&&config.Book.Pictures[slot]==saved,"use pose without touching portrait");
                    try{pet.ApplySkin(Path.Combine(root,"missing.png"),"idle",false);throw new Exception("invalid import was applied");}
                    catch(InvalidDataException){}
                    Check(brain.SkinPose=="sit"&&brain.Skin!=null,"preserve active pack on failure");
                    foreach(var mode in new[]{"auto","idle","sit","lie","prone","type","tap","wave"}){
                        pet.ApplySkin(null,mode,false);
                        var r=brain.SkinBounds;
                        Check(r.Left>=0&&r.Right<=440&&r.Top>=0&&r.Bottom<=374,"render "+mode+" in bounds");
                    }
                    pet.Command("friend",1);
                    Check(brain.Skin==null&&config.Book.Selected==1&&config.Book.Pictures[slot]==saved,"built-in pet preserved");
                    pet.ApplySkin(Path.GetFullPath("bob.png"),"auto",false);
                    Check(brain.Skin.Count==1&&brain.ImageBody&&PoseRenderer.Select(brain)=="idle","single PNG stays in one piece");
                    pet.Close();
                }
                using(var pet=new Pet(ev,new Settings(root))){
                    pet.Show();Application.DoEvents();
                    var brain=Get<Brain>(pet,"brain");
                    Check(brain.Skin!=null&&brain.Skin.Count==1,"relaunch after PNG import");
                    pet.Command("friend",0);pet.Close();
                }
                using(var pack=reload.Load())Check(!reload.Enabled&&pack.Count==1,"switch back and keep last appearance");
            }
            return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
