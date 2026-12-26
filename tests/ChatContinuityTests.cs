using System;
using System.Collections;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Tuanli;

class ChatContinuityTests {
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static T Field<T>(object o,string name){return (T)o.GetType().GetField(name,Hidden).GetValue(o);}
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("Continuity OK "+name);}
    static void Click(Form form,string name){((Button)form.Controls.Find(name,true)[0]).PerformClick();Application.DoEvents();}
    static void Send(ChatWindow w,string text){w.Controls["draft"].Text=text;Click(w,"submit");}
    static IList Lines(ChatWindow w){return Field<IList>(w.Controls["history"],"lines");}
    static string Line(ChatWindow w,int index){return Field<string>(Lines(w)[index],"Text");}
    static ChatWindow Open(Pet p){p.Command("chat",0);Application.DoEvents();return Field<ChatWindow>(p,"chat");}
    static void Exercise(string home){
        using(var gate=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var p=new Pet(gate,new Settings(home))){
            p.Show();p.Command("friend",0);var w=Open(p);
            Send(w,"击掌");w.Controls["draft"].Text="还没输入完";
            Check(Lines(w).Count==2&&Open(p)==w,"opening active chat");
            Click(w,"close");w=Open(p);
            Console.WriteLine("Reopen lines="+Lines(w).Count+" draftLength="+w.Controls["draft"].Text.Length);
            Check(Lines(w).Count==2&&Line(w,0)=="击掌"&&w.Controls["draft"].Text=="还没输入完","reopen messages and draft");
            using(var timer=new System.Windows.Forms.Timer{Interval=80}){
                timer.Tick+=delegate{
                    var f=Application.OpenForms["characterEditor"];if(f==null)return;
                    timer.Stop();f.Controls.Find("name",true)[0].Text="小栗";Click(f,"save");
                };
                timer.Start();Click(w,"character");
            }
            Check(w.Text.Contains("小栗")&&Lines(w).Count==2&&Line(w,0)=="击掌"&&w.Controls["draft"].Text=="还没输入完","persona save preserves transcript and draft");
            Send(w,"记住我喜欢乌龙茶");
            Check(Lines(w).Count==4,"memory commands visible");
            p.Command("friend",1);w=Open(p);
            Check(Lines(w).Count==0&&w.Controls["draft"].Text=="","independent partner view");
            Send(w,"抱抱");w.Controls["draft"].Text="B-draft";
            p.Command("friend",0);w=Open(p);
            Check(Lines(w).Count==4&&Line(w,0)=="击掌","return to original conversation");
            for(int i=0;i<9;i++)Send(w,i%2==0?"摸摸头":"击掌");
            var history=w.Controls["history"];
            history.GetType().GetMethod("ScrollPage",Hidden).Invoke(history,new object[]{-1});
            float y=Field<float>(history,"scroll");int n=Lines(w).Count;
            w.Controls["draft"].Text="not-sent";Click(w,"close");w=Open(p);
            Check(Lines(w).Count==n&&Math.Abs(Field<float>(w.Controls["history"],"scroll")-y)<1,"preserved scroll position without duplicate messages");
            w.Close();p.Close();
        }
    }
    static void AfterRestart(string home){
        using(var gate=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var p=new Pet(gate,new Settings(home))){
            p.Show();p.Command("friend",0);var w=Open(p);
            Check(w.Text.Contains("小栗")&&Lines(w).Count==22&&Line(w,0)=="击掌"&&Line(w,2)=="记住我喜欢乌龙茶","separate process reloaded correct role and local history");
            Check(w.Controls["draft"].Text=="","no disk draft");
            var archive=Field<ChatArchive>(Field<ChatSession>(p,"conversation"),"archive");
            Check(archive.Record.LastUser=="摸摸头"&&archive.Record.Recent.Length==0,"command recall isolated from model chat");
            Send(w,"我刚才说了什么？");Check(Line(w,23).Contains("摸摸头"),"local last message restored");
            var path=Path.Combine(home,"ChatHistory","cat.dat");
            var raw=File.ReadAllBytes(path);
            Check(!System.Text.Encoding.UTF8.GetString(raw).Contains("乌龙茶"),"no plain transcript");
            var plain=System.Security.Cryptography.ProtectedData.Unprotect(raw,System.Text.Encoding.UTF8.GetBytes("Tuanli.ChatHistory.v1.cat"),System.Security.Cryptography.DataProtectionScope.CurrentUser);
            string body=System.Text.Encoding.UTF8.GetString(plain);
            Check(body.Contains("乌龙茶")&&!body.Contains("not-sent")&&!body.Contains("Draft")&&!body.Contains("Key"),"DPAPI record has messages only, no draft or credentials");
            var session=Field<ChatSession>(p,"conversation");
            session.ConfirmClear=()=>false;Click(w,"clear");
            Check(Lines(w).Count==24&&File.Exists(path),"cancel clearing");
            session.ConfirmClear=()=>true;Click(w,"clear");
            Check(Lines(w).Count==0&&!File.Exists(path)&&archive.Record.LastUser==null,"clear current role including file and model state");
            w.Close();w=Open(p);
            Check(Lines(w).Count==0&&!File.Exists(path)&&Field<Character>(p,"role").Data.Notes.Count==1,"clear survives reopen and keeps long term memory");
            p.Command("friend",1);w=Open(p);
            Check(Lines(w).Count==2&&Line(w,0)=="抱抱"&&w.Controls["draft"].Text=="","second partner unaffected");
            p.Close();
        }
    }
    static void More(string home){
        var store=new ChatArchive(home,"custom");
        var a=new ChatOptions{Mode=ChatMode.Compatible,Url="https://example.invalid/v1",Model="one",Key="test-only"};
        var role=CharacterData.Default("cat","团栗");
        store.Record.Bind(a,role);
        store.Record.Recent=new[]{"question","answer"};
        store.Record.LastUser="question";
        store.Record.Lines.Add(new ChatEntry{Me=true,Text="local-only-memory-command"});
        Check(store.Write(),"write new protected archive");
        var record=new ChatArchive(home,"custom").Record;
        record.Bind(a,role);
        using(var engine=new BobEngine(home)){
            engine.RestoreContext(record);var saved=new ChatRecord();
            engine.SaveContext(saved);
            Check(saved.Recent.Length==2&&saved.Recent[1]=="answer"&&saved.LastUser=="question","matching model resumes context without local control messages");
        }
        foreach(string item in new[]{"url","key","model","mode"}){
            var changed=a.Copy();record=new ChatArchive(home,"custom").Record;
            if(item=="url")changed.Url="https://other.invalid/v1";
            if(item=="key")changed.Key="different";
            if(item=="model")changed.Model="two";
            if(item=="mode")changed.Mode=ChatMode.Offline;
            record.Bind(changed,role);
            Check(record.Lines.Count==1&&record.Recent.Length==0&&record.LastUser==null,"visible transcript, provider context isolated on "+item);
        }
        var path=Path.Combine(home,"ChatHistory","custom.dat");
        var other=Path.Combine(home,"ChatHistory","other.dat");
        File.Copy(path,other);
        Check(new ChatArchive(home,"other").Damaged,"reject wrong role");
        File.WriteAllText(path,"test corruption");
        store=new ChatArchive(home,"custom");
        Check(store.Damaged&&!store.Write()&&File.ReadAllText(path)=="test corruption","unreadable record not overwritten");
        using(var w=new ChatWindow(null,new Rectangle(100,100,100,100),false)){
            for(int i=0;i<172;i++)w.AddMessage(i%2==0,"test "+i);
            var log=new ChatRecord();w.Snapshot(log);w.LoadTranscript(log);
            Check(Lines(w).Count<=160&&Line(w,Lines(w).Count-1)=="test 171","bounded scrollback");
        }
    }
    static void RealModel(string runtime,string home){
        var c=CharacterData.Default("cat","小栗");var o=new ChatOptions();
        var archive=new ChatArchive(home,"test");
        archive.Record.Bind(o,c);
        using(var timer=new CancellationTokenSource(100000)){
            using(var m=new BobEngine(runtime)){
                m.Persona=c;
                string question="我给今天的项目取名叫青柠风筝，请只说收到。";
                var reply=m.ReplyAsync(o,question,timer.Token).GetAwaiter().GetResult();
                archive.Record.Lines.Add(new ChatEntry{Me=true,Text=question});
                archive.Record.Lines.Add(new ChatEntry{Me=false,Text=reply});
                m.SaveContext(archive.Record);Check(archive.Write(),"actual offline reply saved");
            }
            var next=new ChatArchive(home,"test");
            next.Record.Bind(o,c);
            Check(next.Record.Recent.Length==2,"model conversation reopened from encrypted storage");
            using(var m=new BobEngine(runtime)){
                m.Persona=c;m.RestoreContext(next.Record);
                string answer=m.ReplyAsync(o,"我给项目起的四个字的名字是什么？只回答名字。",timer.Token).GetAwaiter().GetResult();
                Console.WriteLine("Offline recall after reload "+answer);
            }
        }
    }
    [STAThread] static int Main(string[] args){
        Program.ConfigureNetwork();
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        string home=Path.GetFullPath("build/history-"+Guid.NewGuid().ToString("N"));
        try{
            if(args.Length==2&&args[0]=="reopen"){AfterRestart(args[1]);return 0;}
            if(args.Length==1){RealModel(args[0],home);return 0;}
            Exercise(home);
            var info=new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath,"reopen \""+home+"\""){
                UseShellExecute=false,CreateNoWindow=true,WindowStyle=System.Diagnostics.ProcessWindowStyle.Hidden};
            using(var child=System.Diagnostics.Process.Start(info)){
                Check(child.WaitForExit(25000)&&child.ExitCode==0,"fresh app process restart");
            }
            More(home);return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
        finally{if(Directory.Exists(home))Directory.Delete(home,true);}
    }
}
