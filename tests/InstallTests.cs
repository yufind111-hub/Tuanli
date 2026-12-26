using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using Tuanli;

internal static class InstallTests {
    static void Check(bool pass,string test){
        if(!pass)throw new Exception(test);
        Console.WriteLine("Installer OK "+test);
    }
    static void Capture(Form form,string label){
        using(var bmp=new Bitmap(form.Width,form.Height)){
            form.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
            bmp.Save("build/"+label+".png");
        }
    }
    static void RecordOldProfile(string dir){
        var bytes=Encoding.UTF8.GetBytes("Compatible\nws://localhost:12393/client-ws\nhttps://example.invalid/v1\nfiction\nsynthetic");
        File.WriteAllBytes(Path.Combine(dir,"chat.dat"),ProtectedData.Protect(bytes,
            Encoding.UTF8.GetBytes("Tuanli.ChatProfile.v1"),DataProtectionScope.CurrentUser));
        bool damaged;
        var options=new ChatProfile(dir).Load(out damaged);
        Check(!damaged&&options.LocalId==OfflineLibrary.Original&&options.Mode==ChatMode.Compatible&&
            options.Key=="synthetic","4.1.1 settings restored without migration loss");
    }
    static void NewUser(string dir,OfflineLibrary library){
        using(var chat=new ChatSettings(new ChatOptions(),library,new ChatProfile(dir))){
            chat.Show();Application.DoEvents();
            Check(chat.Controls["install"].Visible,"one-click entry in offline mode");
            Capture(chat,"offline-settings");
            ((ComboBox)chat.Controls["service"]).SelectedIndex=2;
            Check(!chat.Controls["install"].Visible&&!chat.Controls["localName"].Visible,"hidden in cloud mode");
            chat.Close();
        }
        using(var dialog=new OfflineDialog(library,OfflineLibrary.Original)){
            dialog.Show();Application.DoEvents();
            foreach(Control c in dialog.Controls)if(c.Visible)Check(dialog.ClientRectangle.Contains(c.Bounds),"model window bounds");
            foreach(var a in OfflineAsset.Models){
                Check(dialog.Controls.Find("install-"+a.Id,true)[0].Text=="安装并使用"&&
                      dialog.Controls.Find("link-"+a.Id,true).Length==1&&a.Hash.Length==64&&
                      OfflineInstall.Allowed(new Uri(a.Url))&&OfflineInstall.Allowed(new Uri(a.Backup)),a.Name+" present with links");
            }
            Capture(dialog,"offline-models");
            dialog.Close();
        }
        Check(!Directory.Exists(library.Models)&&!Directory.Exists(library.Managed),"opening chooser makes no downloads");
    }
    static void Fixtures(string dir,OfflineLibrary lib){
        Check(!OfflineInstall.Allowed(new Uri("http://modelscope.cn/model"))&&
              !OfflineInstall.Allowed(new Uri("https://modelscope.cn.example.invalid/model"))&&
              !OfflineInstall.Allowed(new Uri("https://user@modelscope.cn/model"))&&
              !OfflineInstall.RuntimeFile("../llama-server.exe")&&!OfflineInstall.RuntimeFile("other.exe"),"restricted sources and runtime files");
        OfflineInstall.CheckRange(HttpStatusCode.PartialContent,"bytes 2345678901-2497280255/2497280256",151601355,2345678901L,2497280256L);
        try{OfflineInstall.CheckRange(HttpStatusCode.PartialContent,"bytes 1-9/10",9,2,10);throw new Exception("invalid range allowed");}
        catch(InvalidDataException){Check(true,"64-bit offset and invalid range");}
        var old=OfflineAsset.Models[0];
        try{
            byte[] buffer=Encoding.UTF8.GetBytes("GGUF-sample");
            string digest;
            using(var sha=SHA256.Create())digest=BitConverter.ToString(sha.ComputeHash(buffer)).Replace("-","");
            var item=OfflineAsset.Models[0]=new OfflineAsset(old.Id,"fixture","",buffer.Length,digest,"example","fixture");
            Directory.CreateDirectory(lib.Models);Directory.CreateDirectory(lib.Legacy);
            foreach(var file in new[]{"llama-server.exe","llama.dll","ggml.dll","ggml-base.dll","llama-server-impl.dll",
                "llama-common.dll","libomp.dll","mtmd.dll","ggml-cpu-x64.dll","bob.gguf"})
                File.WriteAllText(Path.Combine(lib.Legacy,file),"fixture");
            var part=lib.PartPath(item);
            var installer=new OfflineInstall(lib,CancellationToken.None,null);
            using(var first=new MemoryStream(buffer,0,4)){
                try{installer.Copy(first,part,0,item,"");throw new Exception("early EOF accepted");}catch(EndOfStreamException){}
            }
            Check(OfflineLibrary.Length(part)==4&&!lib.Ready(item.Id),"partial download hidden");
            try{new OfflineInstall(lib,new CancellationToken(true),null).Install(item.Id);throw new Exception("cancel ignored");}
            catch(OperationCanceledException){Check(OfflineLibrary.Length(part)==4,"pause preserves bytes");}
            using(var rest=new MemoryStream(buffer,4,buffer.Length-4))installer.Copy(rest,part,4,item,"");
            Check(installer.Verified(part,item),"resume and SHA256");
            File.WriteAllBytes(part,new byte[buffer.Length]);
            Check(!installer.Verified(part,item)&&!lib.Ready(item.Id),"same-size corrupt model rejected");
            File.WriteAllBytes(part,buffer);
            var profile=new ChatProfile(dir);
            var options=new ChatOptions{Mode=ChatMode.Offline,Key="synthetic"};
            profile.Save(options);
            using(var chat=new ChatSettings(options,lib,profile))
            using(var timer=new System.Windows.Forms.Timer{Interval=100}){
                int tick=0;
                timer.Tick+=delegate{
                    if(++tick>120)throw new TimeoutException("model UI workflow");
                    var dialog=Application.OpenForms["offlineDialog"] as OfflineDialog;
                    if(dialog==null)return;
                    var button=(Button)dialog.Controls.Find("install-"+item.Id,true)[0];
                    timer.Stop();button.PerformClick();
                };
                chat.Show();Application.DoEvents();
                timer.Start();
                using(var timeout=new System.Windows.Forms.Timer{Interval=8000}){
                    timeout.Tick+=delegate{throw new TimeoutException("model install workflow");};
                    timeout.Start();((Button)chat.Controls["install"]).PerformClick();
                }
                bool damaged;
                var choice=profile.Load(out damaged);
                Check(lib.Ready(item.Id)&&choice.LocalId==item.Id&&choice.Key=="synthetic"&&!damaged&&
                    chat.Controls["localName"].Text.Contains("fixture"),"install from UI, switch, persist and keep provider key");
                Check(File.ReadAllText(lib.ModelPath(OfflineLibrary.Original))=="fixture","original model untouched");
                using(var picker=new OfflineDialog(lib,choice.LocalId)){
                    picker.Shown+=delegate{((Button)picker.Controls["original"]).PerformClick();};
                    picker.ShowDialog();Check(picker.Selected==OfflineLibrary.Original,"switch back without downloading");
                }
                chat.Close();
            }
            try{lib.ModelPath("../bad");throw new Exception("invalid path");}catch(ArgumentException){}
        }finally{OfflineAsset.Models[0]=old;}
    }
    // Optional integration check on existing test weights, using a fresh model
    // directory and the exact pinned llama.cpp archive, never a user's profile.
    static void Live(OfflineLibrary lib,string archive,string weights){
        Directory.CreateDirectory(lib.Models);
        var installer=new OfflineInstall(lib,CancellationToken.None,null);
        Check(installer.Verified(archive,OfflineAsset.Engine),"original runtime archive");
        var zip=lib.PartPath(OfflineAsset.Engine);
        File.Copy(archive,zip);
        using(var file=File.OpenWrite(zip))file.SetLength(file.Length-65536);
        var old=OfflineAsset.Models[0];
        try{
            var item=OfflineAsset.Models[0]=new OfflineAsset(old.Id,"local-test","",1107414400L,
                "40cae03d7441cde4bc0b58e4c18227c452e891561332b9c117829f1893369cef",null,old.Url);
            Check(installer.Verified(weights,item),"pre-existing local Q4 test fixture");
            File.Copy(weights,lib.PartPath(item));
            installer.Install(item.Id);
            Check(lib.Ready(item.Id)&&!File.Exists(zip)&&!File.Exists(lib.PartPath(item)),"real HTTP resume, ZIP unpack and atomic model publish");
            using(var model=new BobEngine(lib,item.Id))
            using(var limit=new CancellationTokenSource(90000)){
                var reply=model.ReplyAsync(new ChatOptions{LocalId=item.Id},"你好，你叫什么名字？",limit.Token).GetAwaiter().GetResult();
                Check(!String.IsNullOrWhiteSpace(reply),"fresh runtime completed an offline reply");
            }
        }finally{OfflineAsset.Models[0]=old;}
    }
    [STAThread] static int Main(string[] args){
        Program.ConfigureNetwork();Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        string dir=Path.GetFullPath("build/offline test "+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try{
            var lib=new OfflineLibrary(Path.Combine(dir,"ai","runtime"));
            if(args.Length==2)Live(lib,args[0],args[1]);
            else{NewUser(dir,lib);RecordOldProfile(dir);Fixtures(dir,lib);}
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
        finally{
            // Windows releases mapped model and DLL handles shortly after the
            // test server exits. Only retry removal of this run's own fixture.
            for(int attempt=0;Directory.Exists(dir);attempt++){
                try{Directory.Delete(dir,true);break;}
                catch(IOException){if(attempt==30)throw;}
                catch(UnauthorizedAccessException){if(attempt==30)throw;}
                Thread.Sleep(150);
            }
        }
    }
}
