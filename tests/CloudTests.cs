using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Tuanli;

static class CloudTests {
    static void Check(bool ok,string label){
        if(!ok)throw new Exception(label);
        Console.WriteLine("Cloud OK "+label);
    }
    static void Networking(){
        Program.ConfigureNetwork();
        bool sw;
        Check(AppDomain.CurrentDomain.SetupInformation.TargetFrameworkName==".NETFramework,Version=v4.8"&&
            AppContext.TryGetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto",out sw)&&!sw&&
            AppContext.TryGetSwitch("Switch.System.Net.DontEnableSystemDefaultTlsVersions",out sw)&&!sw&&
            ServicePointManager.SecurityProtocol==SecurityProtocolType.SystemDefault,
            "OS negotiates TLS on the standalone build");
        Check(ServicePointManager.ServerCertificateValidationCallback==null,"system certificate validation");
        Check(ChatOptions.CompletionUrl("https://localhost:9443/v1").Host=="localhost","keep TLS host for certificate check");
        var error=new HttpRequestException("private",new WebException("private",WebExceptionStatus.SecureChannelFailure));
        var trust=new HttpRequestException("private",new WebException("private",WebExceptionStatus.TrustFailure));
        Check(BobEngine.ConnectionHint(error).Contains("TLS")&&!BobEngine.ConnectionHint(error).Contains("private")&&
            BobEngine.ConnectionHint(trust).Contains("证书"),"redacted TLS diagnostics");
    }
    // Only an explicit --https probe sends these two anonymous HEAD requests.
    // Never read app settings, use an API key or send chat messages.
    static void Live(){
        const string site="https://www.microsoft.com/";
        using(var client=BobEngine.CreateClient())
        using(var req=new HttpRequestMessage(HttpMethod.Head,site)){
            client.Timeout=TimeSpan.FromSeconds(15);
            using(var reply=client.SendAsync(req).GetAwaiter().GetResult())
                Check((int)reply.StatusCode>=200&&(int)reply.StatusCode<400,"HTTP client TLS reply "+(int)reply.StatusCode);
        }
        var check=(HttpWebRequest)WebRequest.Create(site);
        check.Timeout=15000;check.Method="HEAD";check.AllowAutoRedirect=false;check.UserAgent="Tuanli/4.1";
        using(var reply=(HttpWebResponse)check.GetResponse())
            Check((int)reply.StatusCode>=200&&(int)reply.StatusCode<400,"update client TLS reply "+(int)reply.StatusCode);
    }
    static void Edit(ChatSettings form,string name,string text){form.Controls[name].Text=text;}
    static void Click(ChatSettings form,string name){((Button)form.Controls[name]).PerformClick();}
    static void Pump(){
        var delay=System.Diagnostics.Stopwatch.StartNew();
        while(delay.ElapsedMilliseconds<1150){Application.DoEvents();Thread.Sleep(15);}
    }
    static void Loopback(string dir){
        var service=new TcpListener(IPAddress.Loopback,0);
        service.Start();
        try{
            var profile=new ChatProfile(dir);
            var endpoint="http://127.0.0.1:"+((IPEndPoint)service.LocalEndpoint).Port+"/v1";
            using(var f=new ChatSettings(new ChatOptions(),new OfflineLibrary(Path.Combine(dir,"ai","runtime")),profile)){
                f.Shown+=delegate{
                    ((ComboBox)f.Controls["service"]).SelectedIndex=2;
                    Edit(f,"url",endpoint);Edit(f,"model","unit-model");Edit(f,"key","unit-value");
                    Click(f,"done");
                };
                f.ShowDialog();
            }
            bool bad;
            var saved=new ChatProfile(dir).Load(out bad);
            Check(!bad&&saved.Url==endpoint&&saved.Mode==ChatMode.Compatible&&!service.Pending(),"modal save sends no requests");
            var mock=Task.Run(delegate{
                using(var socket=service.AcceptTcpClient())
                using(var stream=socket.GetStream())
                using(var reader=new StreamReader(stream,Encoding.ASCII)){
                    stream.ReadTimeout=5000;
                    var line=reader.ReadLine();
                    Check(line=="POST /v1/chat/completions HTTP/1.1","restored endpoint");
                    int length=0;bool auth=false;
                    while(!String.IsNullOrEmpty(line=reader.ReadLine())){
                        if(line=="Authorization: Bearer unit-value")auth=true;
                        if(line.StartsWith("Content-Length: "))length=Int32.Parse(line.Substring(16));
                        if(line.StartsWith("Expect: 100-continue",StringComparison.OrdinalIgnoreCase)){
                            var ack=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                            stream.Write(ack,0,ack.Length);
                        }
                    }
                    Check(auth&&length>0&&length<65536,"synthetic authorization restored");
                    var body=new char[length];
                    Check(reader.ReadBlock(body,0,length)==length&&new String(body).Contains("\"model\":\"unit-model\""),"restored model");
                    string request=new String(body);
                    Check(request.Contains("role-test-tone")&&request.Contains("role-test-identity")&&
                          !request.Contains("private-test-note"),"custom persona sent, private notes excluded");
                    const string json="{\"choices\":[{\"message\":{\"content\":\"OK\"}}]}";
                    var reply=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: application/json\r\nContent-Length: "+json.Length+"\r\n\r\n"+json);
                    stream.Write(reply,0,reply.Length);
                }
            });
            using(var engine=new BobEngine(dir))
            using(var timeout=new CancellationTokenSource(9000)){
                engine.Persona=CharacterData.Default("cat","测试");
                engine.Persona.Tone="role-test-tone";engine.Persona.Identity="role-test-identity";
                engine.Persona.Notes.Add(new Memo{Text="private-test-note"});
                string reply=engine.ReplyAsync(saved,"test",timeout.Token).GetAwaiter().GetResult();
                mock.GetAwaiter().GetResult();
                Check(reply=="OK","chat using reloaded profile and local mock service");
            }
        }finally{service.Stop();}
    }
    static void Run(string dir){
        var profile=new ChatProfile(dir);
        bool error;
        var options=profile.Load(out error);
        const string fake="synthetic-test-value";
        const string url="https://example.invalid/v1";
        using(var f=new ChatSettings(options,new OfflineLibrary(Path.Combine(dir,"ai","runtime")),profile)){
            f.Show();Application.DoEvents();
            ((ComboBox)f.Controls["service"]).SelectedIndex=2;
            Edit(f,"url",url);Edit(f,"model","sample");Edit(f,"key",fake);
            Pump();
            var saved=profile.Load(out error);
            Check(!error&&saved.Mode==ChatMode.Compatible&&saved.Url==url&&saved.Model=="sample"&&saved.Key==fake&&
                f.Controls["saveStatus"].Text.Contains("已保存"),"automatic save while open");
            Edit(f,"model","new-model");
            f.Close();Application.DoEvents();
            Check(profile.Load(out error).Model=="new-model","close flushes pending edits");
        }
        using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var pet=new Pet(ev,new Settings(dir))){
            var loaded=(ChatOptions)typeof(Pet).GetField("options",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(pet);
            Check(loaded.Mode==ChatMode.Compatible&&loaded.Url==url&&loaded.Model=="new-model"&&loaded.Key==fake,"pet restores provider at startup");
        }
        options=profile.Load(out error);
        using(var f=new ChatSettings(options,new OfflineLibrary(Path.Combine(dir,"ai","runtime")),profile)){
            f.Show();Application.DoEvents();
            var key=(TextBox)f.Controls["key"];
            Check(key.UseSystemPasswordChar&&key.Text==fake,"masked key on reopen");
            Edit(f,"url","http://example.invalid");
            Check(key.Text=="","edited URL cannot inherit a key");
            Click(f,"done");Application.DoEvents();
            Check(f.Visible&&profile.Load(out error).Key==fake&&options.Key==fake,"invalid draft leaves profile and active key unchanged");
            Edit(f,"url","https://different.invalid/v1");
            Pump();
            Check(profile.Load(out error).Key=="","empty key persists to new provider");
            Click(f,"undo");
            f.Close();
            Check(profile.Load(out error).Url==url&&options.Key==fake,"undo restores previously saved provider");
        }
        using(var f=new ChatSettings(options,new OfflineLibrary(Path.Combine(dir,"ai","runtime")),profile)){
            f.Show();Application.DoEvents();
            Click(f,"clearKey");
            Check(profile.Load(out error).Key==""&&options.Key=="","explicit key removal persists immediately");
            Edit(f,"key",fake);
            ((ComboBox)f.Controls["service"]).SelectedIndex=0;
            f.Close();
            var saved=profile.Load(out error);
            Check(saved.Mode==ChatMode.Offline&&saved.Key==fake,"offline switch preserves recent edits");
        }
        using(var f=new ChatSettings(options,new OfflineLibrary(Path.Combine(dir,"ai","runtime")),profile)){
            f.Show();Application.DoEvents();
            ((ComboBox)f.Controls["service"]).SelectedIndex=2;
            Click(f,"done");f.Close();
            Check(profile.Load(out error).SameConnection(options)&&options.Key==fake&&options.Mode==ChatMode.Compatible,"return to compatible mode");
        }
        using(File.Open(Path.Combine(dir,"chat.dat"),FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var f=new ChatSettings(options,new OfflineLibrary(Path.Combine(dir,"ai","runtime")),profile)){
            f.Show();Application.DoEvents();
            Edit(f,"model","unsaved");Click(f,"done");
            Check(f.Visible&&f.Controls["saveStatus"].Text.Contains("无法")&&options.Model=="new-model","save failure is visible, no partial update");
            f.Close();
        }
        Check(profile.Load(out error).Model=="new-model","last valid profile intact");
    }
    [STAThread] static int Main(string[] args){
        string dir=Path.GetFullPath(Path.Combine("build","cloud-"+Guid.NewGuid().ToString("N")));
        try{
            Networking();
            if(args.Length>0&&args[0]=="--https"){Live();return 0;}
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Run(dir);Loopback(dir);return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{
            string file=Path.Combine(dir,"chat.dat");
            if(File.Exists(file))File.Delete(file);
            if(Directory.Exists(dir)&&Directory.GetFileSystemEntries(dir).Length==0)Directory.Delete(dir);
        }
    }
}
