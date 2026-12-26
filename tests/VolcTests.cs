using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Tuanli;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal static class VolcTests {
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
    const string Events="event: 352\r\ndata: {\"code\":0,\"data\":\"AQIDBA==\"}\r\n\r\n"+
        "event: 351\ndata: {\"code\":0,\"data\":null}\n\nevent: 352\ndata: {\"code\":0,\"data\":\"BQY=\"}\n\nevent: 152\ndata: {\"code\":20000000,\"data\":null}\n\n";
    sealed class Fake:HttpMessageHandler {
        internal int calls;
        internal bool legacy;
        internal string response=Events;
        internal string path,resource;
        internal Map body;
        internal HttpStatusCode status=HttpStatusCode.OK;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token){
            calls++;
            string all=await r.Content.ReadAsStringAsync();
            body=new JavaScriptSerializer().Deserialize<Map>(all);
            Check(r.RequestUri.Host=="openspeech.bytedance.com"&&r.RequestUri.Scheme=="https"&&r.RequestUri.Query=="","fixed host");
            path=r.RequestUri.AbsolutePath;
            Check(r.Method==HttpMethod.Post&&Guid.Parse(r.Headers.GetValues("X-Api-Request-Id").Single())!=Guid.Empty,"request id");
            bool tts=path.EndsWith("/sse");
            if(legacy)Check(!r.Headers.Contains("X-Api-Key")&&r.Headers.GetValues(tts?"X-Api-App-Id":"X-Api-App-Key").Single()=="123456"&&
                r.Headers.GetValues("X-Api-Access-Key").Single()=="test-token","legacy headers");
            else Check(r.Headers.GetValues("X-Api-Key").Single()=="test-token"&&!r.Headers.Contains("X-Api-Access-Key"),"new auth");
            Check(!all.Contains("test-token")&&!all.Contains("private-name")&&r.Headers.Authorization==null,"no credential in body");
            if(tts)resource=r.Headers.GetValues("X-Api-Resource-Id").Single();
            else Check(!r.Headers.Contains("X-Api-Resource-Id"),"training auth");
            return new HttpResponseMessage(status){Content=new StringContent(response)};
        }
    }
    static void Protocol(){
        var fake=new Fake();
        using(var client=new HttpClient(fake)){
            var api=new VolcSpeech(client);
            var key=new VolcLibrary{Key="test-token"};
            var who=new Replica{Id="S_example",Name="private-name",Expressive=true,Speed=197};
            var t=CancellationToken.None;
            byte[] wav=api.Speak(key,who,"合成测试",Affect.Joy,t).GetAwaiter().GetResult();
            Check(wav.Length==50&&wav[44]==1&&wav[49]==6&&Brain.Envelope(wav)!=null&&CloudSpeech.Wave(wav).SequenceEqual(wav),"PCM assembly");
            var req=(Map)fake.body["req_params"];
            var audio=(Map)req["audio_params"];
            Check(fake.path=="/api/v3/tts/unidirectional/sse"&&fake.resource=="seed-icl-2.0"&&
                (string)req["speaker"]==who.Id&&(string)req["model"]=="seed-tts-2.0-standard"&&
                (string)req["text"]=="合成测试"&&(int)audio["speech_rate"]==100&&(int)audio["loudness_rate"]==5,"2.0 emotion and rate cap");
            who.Version=1;key.Legacy=fake.legacy=true;key.AppId="123456";
            api.Speak(key,who,"测试",Affect.Sad,t).GetAwaiter().GetResult();
            req=(Map)fake.body["req_params"];
            Check(fake.resource=="seed-icl-1.0"&&!req.ContainsKey("model")&&(int)((Map)req["audio_params"])["speech_rate"]==85,"1.0");
            fake.response="{\"speaker_id\":\"S_example\",\"status\":4,\"available_training_times\":7}";
            var status=api.Status(key,who,t).GetAwaiter().GetResult();
            Check(status.Trainable&&status.Remaining==7&&fake.path=="/api/v3/tts/get_voice"&&fake.body.Count==1,"slot status");
            fake.response="{\"speaker_id\":\"S_example\",\"status\":1,\"available_training_times\":6}";
            var res=api.Upload(key,who,wav,"wav",0,t).GetAwaiter().GetResult();
            Check(!res.Trainable&&fake.path=="/api/v3/tts/voice_clone"&&Convert.FromBase64String((string)((Map)fake.body["audio"])["data"]).SequenceEqual(wav),"training body");
            Check(!new ReplicaState{Status=2,Remaining=0}.Trainable,"no quota");
            int calls=fake.calls;
            try{api.Upload(key,who,new byte[VolcSpeech.MaxSample+1],"wav",0,t).GetAwaiter().GetResult();throw new Exception("size");}catch(SpeechError){}
            try{api.Status(key,who,new CancellationToken(true)).GetAwaiter().GetResult();throw new Exception("cancel");}catch(OperationCanceledException){}
            Check(fake.calls==calls,"no extra requests");
            foreach(var bad in new[]{Events.Substring(0,78),"data: {\"code\":0,\"data\":\"~\"}","data: {\"code\":45000001,\"message\":\"secret\"}","data: {\"code\":20000000}"}){
                try{VolcSpeech.DecodeAudio(Encoding.UTF8.GetBytes(bad),t);throw new Exception("malformed");}
                catch(SpeechError e){Check(!e.Message.Contains("secret"),"no raw response");}
            }
            fake.status=HttpStatusCode.Unauthorized;
            try{api.Status(key,who,t).GetAwaiter().GetResult();throw new Exception("401");}catch(SpeechError e){Check(e.Message.Contains("鉴权"),"provider error");}
            Console.WriteLine("Volc OK protocol: two credentials, 1.0/2.0, PCM, mood, upload, status, cancellation and errors");
        }
    }
    static T Get<T>(Control f,string name) where T:Control{return (T)f.Controls.Find(name,true).Single();}
    static void Click(Control f,string name){Get<Button>(f,name).PerformClick();}
    static void Capture(Form f,string name){
        using(var image=new Bitmap(f.Width,f.Height)){
            f.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
            image.Save("build/"+name+".png",System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static void Routing(string dir,string id,bool enabled){
        var fake=new Fake();
        using(var client=new HttpClient(fake))
        using(var chat=new ChatWindow(null,new Rectangle(40,40,200,200),false))
        using(var b=new Brain{Sound=false,Friend=Companion.Whale})
        using(var session=new ChatSession(chat,b,()=>{},()=>0,new ChatOptions(),dir,new ChatProfile(dir),new Character(dir,id,"测试角色"))){
            session.Volcano=new VolcSpeech(client);
            chat.Opacity=0;chat.Show();Application.DoEvents();
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            Get<TextBox>(chat,"draft").Text="击掌";Click(chat,"submit");
            var timer=System.Diagnostics.Stopwatch.StartNew();
            do{Application.DoEvents();Thread.Sleep(10);}while(Get<Button>(chat,"submit").AccessibleName!="发送"&&timer.ElapsedMilliseconds<5000);
            Check(Get<Button>(chat,"submit").AccessibleName=="发送"&&fake.calls==(enabled?1:0),"role request count: "+id);
            if(enabled){
                var req=(Map)fake.body["req_params"];
                Check((string)req["text"]==b.Message&&(string)req["speaker"]=="S_example","reply and speaker");
            }
            chat.Close();
        }
    }
    static void TestUI(){
        string dir=Directory.CreateDirectory("build/volc-"+Guid.NewGuid().ToString("N")).FullName;
        string path=Path.Combine(dir,"voice.dat");
        var old=Encoding.UTF8.GetBytes("{\"Provider\":2,\"ReadReplies\":true,\"Custom\":{\"Url\":\"https://example.invalid/v1\",\"Speaker\":\"voice\",\"Key\":\"old-test\",\"Model\":\"m\",\"Speed\":125}}");
        File.WriteAllBytes(path,ProtectedData.Protect(old,Encoding.UTF8.GetBytes("Tuanli.VoiceProfile.v1"),DataProtectionScope.CurrentUser));
        bool bad;var store=new VoiceProfile(dir);var config=store.Load(out bad);
        Check(!bad&&config.Volc.Voices.Count==0&&config.Custom.Key=="old-test"&&config.Custom.Speed==125,"migration");
        Func<byte[],CancellationToken,Task> play=(bytes,t)=>{throw new Exception("unexpected audio");};
        using(var f=new VoiceSettings(store,config,false,play,false,"whale","海盐鲸")){
            f.Opacity=0;
            f.Shown+=delegate{
                Get<ComboBox>(f,"source").SelectedIndex=3;
                Check(Get<TextBox>(f,"volcKey").Text==""&&!Get<CheckBox>(f,"readReplies").Checked&&!Get<Button>(f,"preview").Enabled,"no reuse");
                Get<TextBox>(f,"volcKey").Text="test-token";
                f.BeginInvoke((Action)delegate{
                    var dialog=Application.OpenForms.OfType<ReplicaDialog>().Single();
                    Get<TextBox>(dialog,"nickname").Text="潮汐";
                    Get<TextBox>(dialog,"speakerId").Text="S_example";
                    Click(dialog,"save");
                });
                Click(f,"addReplica");
                Click(f,"bind");
                Get<CheckBox>(f,"readReplies").Checked=true;
                Get<NumericUpDown>(f,"volcSpeed").Value=105;
                Get<CheckBox>(f,"emotion").Checked=true;
                Capture(f,"volc-panel");
                f.BeginInvoke((Action)delegate{
                    var dialog=Application.OpenForms.OfType<ReplicaDialog>().Single();
                    Check(!Get<Button>(dialog,"train").Enabled&&Get<TextBox>(dialog,"speakerId").ReadOnly,"no implicit upload");
                    Capture(dialog,"volc-train");
                    Get<TextBox>(dialog,"nickname").Text="潮汐声";
                    Click(dialog,"save");
                });
                Click(f,"manage");Click(f,"done");
            };
            Check(f.ShowDialog()==DialogResult.OK,"done");
        }
        config=store.Load(out bad);
        var who=config.Volc.Bound("whale");
        Check(!bad&&who!=null&&who.Name=="潮汐声"&&who.Speed==105&&who.Expressive&&config.ReadFor("whale")&&!config.ReadFor("cat"),"per role");
        Check(!Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains("test-token")&&config.Custom.Key=="old-test","isolation");
        Routing(dir,"whale",true);Routing(dir,"cat",false);
        Check(new ReplicaState{Status=0,Remaining=1}.Trainable,"untrained slot");
        var badPath=Path.Combine(dir,"bad.wav");File.WriteAllBytes(badPath,new byte[50]);
        try{string fmt;ReplicaDialog.Recording(badPath,out fmt);throw new Exception("bad file");}catch(SpeechError){}
        Console.WriteLine("Volc OK chat voice routing, disabled role, empty slot and invalid sample");
        var next=config.Copy();next.Volc.Voices.Add(new Replica{Id="S_two",Name="小猫",Version=1});
        next.Volc.Bind("cat","S_two");next.SetRead("cat",true);next.Volc.Remove("S_example");next.Validate();
        Check(next.Volc.Bound("whale")==null&&!next.ReadFor("whale")&&next.ReadFor("cat")&&config.ReadFor("whale"),"remove and copy");
        using(var f=new VoiceSettings(store,config,false,play,false,"whale","海盐鲸")){
            f.Opacity=0;f.Shown+=delegate{
                Get<ComboBox>(f,"auth").SelectedIndex=1;
                Check(!Get<CheckBox>(f,"readReplies").Checked&&Get<TextBox>(f,"volcKey").Text==""&&Get<TextBox>(f,"appId").Visible,"legacy reset");
                Click(f,"done");
            };
            f.ShowDialog();
        }
        Console.WriteLine("Volc OK forms, old config, encrypted persistence, add, bind, edit, delete and credential isolation");
    }
    [STAThread] static int Main(){
        try{
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();Protocol();TestUI();return 0;
        }catch(Exception e){Console.Error.WriteLine(e.GetType().Name+" "+e.Message);return 1;}
    }
}
