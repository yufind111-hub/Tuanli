using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Tuanli;

internal class VoiceTests {
    static void Check(bool ok,string s){if(!ok)throw new Exception(s);}
    static void Until(Func<bool> condition){
        var clock=Stopwatch.StartNew();
        while(!condition()){
            Application.DoEvents();Thread.Sleep(12);
            if(clock.ElapsedMilliseconds>=6000)throw new Exception("Timed out waiting for voice test");
        }
    }
    static byte[] Audio(){
        using(var output=new MemoryStream())
        using(var w=new BinaryWriter(output)){
            w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(-1);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(24000);w.Write(48000);w.Write((short)2);w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("JUNK"));w.Write(1);w.Write((short)0);
            w.Write(Encoding.ASCII.GetBytes("data"));w.Write(-1);w.Write(new byte[4800]);
            return output.ToArray();
        }
    }
    static Task<string> Reply(TcpListener server,int status){
        return Task.Run(delegate{
            using(var socket=server.AcceptTcpClient())
            using(var stream=socket.GetStream())
            using(var reader=new StreamReader(stream,Encoding.GetEncoding(28591))){
                stream.ReadTimeout=4500;
                Check(reader.ReadLine()=="POST /v1/audio/speech HTTP/1.1","endpoint");
                string line;int length=0;bool auth=false;
                while(!String.IsNullOrEmpty(line=reader.ReadLine())){
                    if(line=="Authorization: Bearer voice-test-token")auth=true;
                    if(line.StartsWith("Content-Length: "))length=Int32.Parse(line.Substring(16));
                    if(line.StartsWith("Expect: 100-continue",StringComparison.OrdinalIgnoreCase)){
                        var ack=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                        stream.Write(ack,0,ack.Length);
                    }
                }
                Check(auth&&length>0&&length<=16384,"synthetic authorization, bounded body");
                var chars=new char[length];Check(reader.ReadBlock(chars,0,length)==length,"body");
                string body=Encoding.UTF8.GetString(Encoding.GetEncoding(28591).GetBytes(chars));
                var data=new JavaScriptSerializer().DeserializeObject(body) as System.Collections.Generic.Dictionary<string,object>;
                Check(data.Count==5&&(string)data["model"]=="unit-tts"&&(string)data["voice"]=="unit-voice"&&
                    (string)data["response_format"]=="wav"&&Math.Abs(Convert.ToDouble(data["speed"])-1.25)<.001,"no extra context");
                var bytes=status==200?Audio():Encoding.UTF8.GetBytes("private response body");
                byte[] head=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+" Test\r\nContent-Type: audio/wav\r\nConnection: close\r\nContent-Length: "+bytes.Length+"\r\n\r\n");
                stream.Write(head,0,head.Length);stream.Write(bytes,0,bytes.Length);
                return (string)data["input"];
            }
        });
    }
    static T Get<T>(Control f,string key) where T:Control{return (T)f.Controls.Find(key,true).Single();}
    static void Run(string folder,TcpListener server){
        var profile=new VoiceProfile(folder);bool damaged;
        var cfg=profile.Load(out damaged);
        Check(!damaged&&!cfg.ReadReplies&&!profile.Exists,"new user offline");
        var endpoint="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port;
        foreach(var u in new[]{"http://example.invalid","https://example.invalid/a?token","https://user@example.invalid","https://example.invalid/v1/chat/completions"}){
            try{new SpeechService{Url=u}.Address();throw new Exception("invalid endpoint");}catch(ArgumentException){}
        }
        Check(new SpeechService{Url=endpoint+"/v1/audio/speech/"}.Address().AbsolutePath=="/v1/audio/speech","complete URL");
        Check(new SpeechService{Url="https://domain.invalid"}.Address().AbsolutePath=="/v1/audio/speech","base URL");
        Check(CloudSpeech.Wave(Audio()).Length==4844,"metadata normalized");
        foreach(var bytes in new[]{new byte[100],new byte[0],Audio().Take(52).ToArray()}){
            try{CloudSpeech.Wave(bytes);throw new Exception("bad audio");}catch(SpeechError){}
        }
        int calls=0;
        cfg.Provider=1;
        using(var f=new VoiceSettings(profile,cfg,false,(bytes,ct)=>{
            Check(Brain.Envelope(bytes)!=null&&bytes.Length==4844,"canonical PCM");
            calls++;return Task.Delay(15,ct);
        })){
            f.Opacity=0;f.Shown+=delegate{
                using(var image=new Bitmap(f.Width,f.Height)){
                    f.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));image.Save("build/voice-panel.png");
                }
                var sources=Get<ComboBox>(f,"source");
                var key=Get<TextBox>(f,"key");
                var url=Get<TextBox>(f,"url");
                var on=Get<CheckBox>(f,"readReplies");
                Check(url.ReadOnly&&key.UseSystemPasswordChar&&Get<ComboBox>(f,"speaker").Items.Count==8,"preset and mask");
                key.Text="preset-test";
                sources.SelectedIndex=2;
                Check(key.Text==""&&!on.Checked,"separate provider credentials");
                url.Text=endpoint;key.Text="must-clear";url.Text+="/v1";
                Check(key.Text=="","bound to endpoint");
                key.Text="voice-test-token";Get<TextBox>(f,"model").Text="unit-tts";
                Get<TextBox>(f,"customSpeaker").Text="unit-voice";Get<NumericUpDown>(f,"rate").Value=1.25M;
                Get<TextBox>(f,"sample").Text="只发试听句。";on.Checked=true;
                Until(()=>profile.Exists&&f.Saved.ReadReplies);
                Check(!server.Pending(),"saving never sends text");
                var req=Reply(server,200);
                Get<Button>(f,"preview").PerformClick();
                Until(()=>Get<Button>(f,"preview").Text=="试听");
                Check(Get<Label>(f,"status").Text.Contains("试听完成"),"preview success message");
                Check(calls==1,"no preview received");
                Check(req.GetAwaiter().GetResult()=="只发试听句。","preview text");
                var test=Get<Button>(f,"preview");
                test.PerformClick();Until(()=>server.Pending());
                using(var ignored=server.AcceptTcpClient()){test.PerformClick();}
                Application.DoEvents();
                Console.WriteLine("Voice OK stopped pending preview");
                Check(test.Text=="试听"&&calls==1,"cancellation while waiting for audio");
                Get<Button>(f,"done").PerformClick();
            };
            Check(f.ShowDialog()==DialogResult.OK,"modal close");
        }
        var loaded=profile.Load(out damaged);
        Check(!damaged&&loaded.ReadReplies&&loaded.Provider==2&&loaded.Silicon.Key=="preset-test"&&
              loaded.Selected.Key=="voice-test-token"&&loaded.Selected.Speed==125,"reload protected profile");
        var path=Path.Combine(folder,"voice.dat");
        Check(!Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains("voice-test-token"),"no plaintext");
        var cancelled=new CancellationToken(true);
        try{CloudSpeech.Synthesize(loaded.Selected,false,"test",cancelled).GetAwaiter().GetResult();throw new Exception("cancel ignored");}
        catch(OperationCanceledException){}
        Check(!server.Pending(),"cancel before send");
        using(var chat=new ChatWindow(null,new Rectangle(40,40,200,200),false))
        using(var b=new Brain{Sound=false,Friend=Companion.Whale})
        using(var session=new ChatSession(chat,b,()=>{},()=>0,new ChatOptions(),folder,new ChatProfile(folder))){
            chat.Opacity=0;chat.Show();Application.DoEvents();
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            var good=Reply(server,200);
            Get<TextBox>(chat,"draft").Text="击掌";Get<Button>(chat,"submit").PerformClick();
            Until(()=>good.IsCompleted&&Get<Button>(chat,"submit").AccessibleName=="发送");
            Check(good.GetAwaiter().GetResult()==b.Message,"voice did not match chat");
            Check(chat.AccessibleDescription.IndexOf("无法")<0&&chat.AccessibleDescription.IndexOf("失败")<0,"silent playback: "+chat.AccessibleDescription);
            Console.WriteLine("Voice OK chat playback completed using synthetic silence at volume zero");
            b.Tick(2);
            // This harness pumps DoEvents without Application.Run. A temporary
            // message loop can remove the WinForms context between turns.
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            var req=Reply(server,401);
            Get<TextBox>(chat,"draft").Text="击掌";Get<Button>(chat,"submit").PerformClick();
            Until(()=>req.IsCompleted&&Get<Button>(chat,"submit").AccessibleName=="发送");
            string spoken=req.GetAwaiter().GetResult();
            Check(!String.IsNullOrEmpty(spoken)&&spoken==b.Message&&chat.AccessibleDescription.Contains("鉴权失败")&&
                !chat.AccessibleDescription.Contains("private"),"reply saved on failed audio");
            Get<Button>(chat,"voice").PerformClick();
            Check(!profile.Load(out damaged).ReadReplies,"quick mute persists");
            chat.Close();
        }
        File.WriteAllText(path,"broken");
        Check(!profile.Load(out damaged).ReadReplies&&damaged,"damaged profile disabled");
        Console.WriteLine("Voice OK: encrypted settings, UI, provider separation, preview, PCM, cancel, reply only, sanitized errors and mute");
    }
    [STAThread] static int Main(){
        var server=new TcpListener(IPAddress.Loopback,0);
        try{
            AppDomain.CurrentDomain.UnhandledException+=delegate(object o,UnhandledExceptionEventArgs a){
                var ex=a.ExceptionObject as Exception;
                if(ex!=null)Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message);
            };
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Control.CheckForIllegalCrossThreadCalls=true;
            Application.EnableVisualStyles();Program.ConfigureNetwork();server.Start();
            Run(Directory.CreateDirectory("build/voice-test-"+Guid.NewGuid().ToString("N")).FullName,server);return 0;
        }catch(Exception ex){Console.WriteLine("Error "+ex.GetType().Name);try{Console.WriteLine(ex.Message);}catch{}try{var t=new StackTrace(ex);for(int i=0;i<t.FrameCount;i++)Console.WriteLine(t.GetFrame(i).GetMethod().Name);}catch{}return 1;}finally{server.Stop();}
    }
}
