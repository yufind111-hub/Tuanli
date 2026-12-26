using System;
using System.Collections;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Tuanli;

class CompanionTests {
    static T Field<T>(object obj,string name){
        return (T)obj.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(obj);
    }
    static void Check(bool ok,string message){
        if(!ok)throw new Exception(message);
        Console.WriteLine("AI OK "+message);
    }
    static void WaitFor(Func<bool> check){
        var watch=Stopwatch.StartNew();
        while(!check()&&watch.ElapsedMilliseconds<60000){Application.DoEvents();Thread.Sleep(10);}
        if(!check())throw new Exception("Chat timed out");
    }
    static void Click(Form win,string name){
        ((Button)win.Controls[name]).PerformClick();
        Application.DoEvents();
    }
    static void Send(Form win,string text){
        win.Controls["draft"].Text=text;Click(win,"submit");
    }
    static void Capture(Form win,string file){
        using(var bmp=new Bitmap(win.ClientSize.Width,win.ClientSize.Height)){
            win.DrawToBitmap(bmp,win.ClientRectangle);bmp.Save("build/"+file+".png");
        }
    }
    static void Reject(string url){
        try{ChatOptions.CompletionUrl(url);throw new Exception("bad url accepted");}
        catch(ArgumentException){}
    }
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        try{
            string root=args.Length==0?Directory.GetCurrentDirectory():Path.GetFullPath(args[0]);
            Reject("http://example.org/v1");Reject("file:///C:/test");Reject("https://abc@example.org");Reject("https://example.org/?key=123");
            Check(ChatOptions.CompletionUrl("http://localhost:11434/v1/").AbsoluteUri=="http://127.0.0.1:11434/v1/chat/completions","provider routing");
            Check(BobEngine.Clean("<think>private</think>鲍勃：你好")=="你好","reasoning hidden");
            using(var actor=new Brain()){
                int rewards=0;actor.Interacted=m=>rewards++;
                Check(actor.ChatCommand("别跟我玩球，我想聊聊天")==null,"no unintended play");
                actor.ChatCommand("击掌");Check(actor.State==Mood.Five,"high five");
                actor.ChatCommand("抱抱我");Check(actor.State==Mood.Pet,"comfort");
                actor.ChatCommand("晚安");Check(actor.Sleeping,"sleep");
                actor.ChatCommand("醒醒");Check(!actor.Sleeping,"wake");
                actor.Respond("嗨","[sleep]","joy");Check(actor.State==Mood.Happy&&rewards==0,"no rewards or unsafe model actions");
                actor.HighFive(1);Check(rewards==1,"normal actions still yield rewards");
            }
            var cfg=new Settings(Path.GetFullPath("build/companion-profile/"+Guid.NewGuid().ToString("N")));
            using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset))
            using(var pet=new Pet(ev,cfg)){
                pet.Show();Application.DoEvents();
                pet.Command("friend",0);
                pet.Command("chat",0);Application.DoEvents();
                var win=Field<ChatWindow>(pet,"chat");
                var brain=Field<Brain>(pet,"brain");
                Check(win.Visible&&cfg.Book.Selected==0&&win.Text.Contains("团栗聊天"),"chat without changing pet");
                var docs=Path.Combine(cfg.AiFolder,"Help");
                Check(!Directory.Exists(docs),"guide does not open on startup");
                Check(win.AccessibleDescription.Contains("未装模型"),"fresh profile has no model");
                Send(win,"今天还好吗？");
                var answers=Field<IList>(win.Controls["history"],"lines");
                Check(answers.Count==2&&Field<string>(answers[1],"Text").Contains("模型下载指南"),"opt-in prompt for missing model");
                Check(!Directory.Exists(Path.Combine(cfg.AiFolder,"engines")),"no runtime auto-download");
                var help=ChatSettings.GuideFile(docs);
                var page=File.ReadAllText(help);
                Check(page==File.ReadAllText("package/ModelGuide.html")&&page.Contains("Qwen3-1.7B-Q8_0.gguf")&&
                    page.Contains("llama-b13435-bin-win-cpu-x64.zip")&&!page.Contains("<script")&&help==ChatSettings.GuideFile(docs),"guide and direct links available offline");
                File.WriteAllText(help,"kept");
                Check(ChatSettings.GuideFile(docs)!=help&&File.ReadAllText(help)=="kept","preserve customized guide");
                Field<ChatSession>(pet,"conversation").ConfirmClear=()=>true;
                Click(win,"clear");
                Click(win,"seed1");Check(brain.Playing,"quick play");
                Send(win,"收球");Check(!brain.Playing,"return ball");
                Send(win,"击掌");Check(brain.State==Mood.Five,"chat to pet");
                Click(win,"clear");Check(Field<IList>(win.Controls["history"],"lines").Count==0,"erase view");
                pet.Command("friend",1);Check(win.IsDisposed,"switch closes chat");
                using(var local=new ChatWindow(cfg.Book.Pictures[4],pet.Bounds,false))
                using(var session=new ChatSession(local,brain,()=>{},()=>0,new ChatOptions(),root,new ChatProfile(cfg.AiFolder))){
                    local.Show();Application.DoEvents();
                    var lines=Field<IList>(local.Controls["history"],"lines");
                    if(File.Exists(Path.Combine(root,"ai","runtime","bob.gguf"))){
                        Send(local,"你好，你叫什么名字？");WaitFor(()=>local.Controls["submit"].AccessibleName=="发送");
                        Check(lines.Count==2&&local.AccessibleDescription.StartsWith("本机离线"),"live model and UI");
                        Console.WriteLine("Reply: "+Field<string>(lines[1],"Text"));
                        Send(local,"我学会了一首新曲子，给我打打气吧。");WaitFor(()=>local.Controls["submit"].AccessibleName=="发送");
                        Check(lines.Count==4&&local.AccessibleDescription.StartsWith("本机离线"),"second turn");
                        Console.WriteLine("Reply: "+Field<string>(lines[3],"Text"));
                        Capture(local,"ai-live");
                        Send(local,"讲一个长一点的故事。");Click(local,"submit");Click(local,"clear");
                        Check(lines.Count==0,"stop and clear mid-turn");
                    }
                    if(File.Exists(Path.Combine(root,"voice","runtime","TuanliVoice.exe"))){
                        Click(local,"voice");Send(local,"击掌");
                        WaitFor(()=>local.AccessibleDescription.StartsWith("正在朗读")||local.Controls["submit"].AccessibleName=="发送");
                        Check(local.AccessibleDescription.StartsWith("正在朗读"),"offline speech playback at zero test gain");
                        Click(local,"voice");Check(local.Controls["submit"].AccessibleName=="发送","interrupt playback");
                    }
                    local.Close();
                }
                using(var f=new ChatSettings(new ChatOptions(),new OfflineLibrary(Path.Combine(cfg.AiFolder,"ai","runtime")),new ChatProfile(cfg.AiFolder))){
                    f.Show();Application.DoEvents();
                    Check(f.Controls["modelGuide"].Visible,"model guide discoverable in settings");
                    var modes=Field<ComboBox>(f,"modes");
                    for(int i=0;i<3;i++){
                        modes.SelectedIndex=i;Application.DoEvents();
                        foreach(Control c in f.Controls)if(c.Visible)Check(f.ClientRectangle.Contains(c.Bounds),"chat settings bounds "+i+" "+c.Name);
                        using(var bmp=new Bitmap(f.Width,f.Height)){
                            f.DrawToBitmap(bmp,new Rectangle(Point.Empty,f.Size));bmp.Save("build/chat-settings-"+i+".png");
                        }
                    }
                    f.Close();
                }
                pet.Close();
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
