using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace Tuanli {
    internal enum ChatMode { Offline, VTuber, Compatible }

    // 一条「兼容 OpenAI」接口预设：名称只是标签，真正发请求的仍是 Url/Model/Key。
    internal sealed class ApiPreset {
        public string Name="",Url="",Model="",Key="";
        internal ApiPreset Clone(){return (ApiPreset)MemberwiseClone();}
        internal bool Same(ApiPreset other){
            return other!=null&&Name==other.Name&&Url==other.Url&&Model==other.Model&&Key==other.Key;
        }
        internal string Label(){
            Uri uri;
            string host=Uri.TryCreate(Url,UriKind.Absolute,out uri)?uri.Host:Url;
            return Name+"  ·  "+host+"  ·  "+Model;
        }
        public override string ToString(){return Label();}
    }

    // ChatProfile persists connection fields. ChatArchive and VoiceProfile are separate.
    internal sealed class ChatOptions {
        public ChatMode Mode;
        internal string LocalId=OfflineLibrary.Original;
        public string Vt="ws://127.0.0.1:12393/client-ws", Url="http://127.0.0.1:11434/v1", Model="qwen3:1.7b", Key="";
        public bool Speak;
        // 已保存的接口预设。Url/Model/Key 始终是「当前生效」的那一组，
        // 预设只是把它们记下来，方便在不同服务商之间来回切。
        public List<ApiPreset> Presets=new List<ApiPreset>();
        internal ChatOptions Copy(){
            var copy=(ChatOptions)MemberwiseClone();
            copy.Presets=new List<ApiPreset>();
            if(Presets!=null)foreach(var preset in Presets)copy.Presets.Add(preset.Clone());
            return copy;
        }
        internal void SetConnection(ChatOptions other){
            Mode=other.Mode;Vt=other.Vt;Url=other.Url;Model=other.Model;Key=other.Key;LocalId=other.LocalId;
            Presets=new List<ApiPreset>();
            if(other.Presets!=null)foreach(var preset in other.Presets)Presets.Add(preset.Clone());
        }
        internal bool SameConnection(ChatOptions other){
            return Mode==other.Mode&&Vt==other.Vt&&Url==other.Url&&Model==other.Model&&Key==other.Key&&
                LocalId==other.LocalId&&SamePresets(other.Presets);
        }
        bool SamePresets(List<ApiPreset> other){
            int count=Presets==null?0:Presets.Count;
            int theirs=other==null?0:other.Count;
            if(count!=theirs)return false;
            for(int i=0;i<count;i++)if(!Presets[i].Same(other[i]))return false;
            return true;
        }
        public static Uri CompletionUrl(string endpoint){return ApiUrl(endpoint,"/chat/completions");}
        internal static Uri ApiUrl(string endpoint,string suffix){
            Uri uri;
            if(!Uri.TryCreate(endpoint.TrimEnd('/'),UriKind.Absolute,out uri)||
                !String.IsNullOrEmpty(uri.UserInfo+uri.Query+uri.Fragment)||uri.Port<1||
                !(uri.Scheme=="https"||(uri.Scheme=="http"&&(uri.Host=="127.0.0.1"||uri.Host=="localhost"||uri.Host=="[::1]"))))
                throw new ArgumentException("仅允许 HTTPS 或本机 HTTP 地址，请移除参数和凭据。");
            var b=new UriBuilder(uri);
            // A TLS certificate for localhost must be checked against that name.
            if(uri.Host=="localhost"&&uri.Scheme=="http")b.Host="127.0.0.1";
            var path=b.Path.TrimEnd('/');
            if(path=="")path="/v1";
            if(!path.EndsWith(suffix,StringComparison.Ordinal))path+=suffix;
            b.Path=path;
            return b.Uri;
        }
    }

    internal sealed class BobEngine : IDisposable {
        internal CharacterData Persona=CharacterData.Default("bob","鲍勃");
        readonly List<string> recent=new List<string>();
        string lastUser;
        long recentAt;
        internal string Opener {get;set;}
        internal string DiaryInstructions;
        internal void RememberUser(string text){lock(sync)lastUser=text;}
        // Only completed model turns are eligible for model context. Never use the
        // visible transcript: it also contains local actions and private memory commands.
        internal void RestoreContext(ChatRecord record){
            lock(sync){
                recent.Clear();recent.AddRange(record.Recent);
                lastUser=record.LastUser;recentAt=record.RecentAt;
            }
        }
        internal void SaveContext(ChatRecord record){
            lock(sync){record.Recent=recent.ToArray();record.LastUser=lastUser;record.RecentAt=recentAt;}
        }
        readonly OfflineLibrary library;
        readonly string localId;
        readonly HttpClient http=CreateClient();
        internal static HttpClient CreateClient(){
            var client=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false,UseCookies=false}){
                Timeout=TimeSpan.FromSeconds(95), MaxResponseContentBufferSize=1024*1024};
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Tuanli/"+typeof(BobEngine).Assembly.GetName().Version.ToString(3));
            return client;
        }
        // Report connection failures without echoing exception text, headers,
        // service URLs or untrusted response bodies into the chat window.
        internal static string ConnectionHint(Exception error){
            bool tls=false;
            for(var cause=error;cause!=null;cause=cause.InnerException){
                var web=cause as WebException;
                if(cause is System.Security.Authentication.AuthenticationException)tls=true;
                if(web==null)continue;
                switch(web.Status){
                    case WebExceptionStatus.TrustFailure:
                        return "服务证书验证失败。请检查接口域名、系统时间和证书是否受信任。";
                    case WebExceptionStatus.SecureChannelFailure:tls=true;break;
                    case WebExceptionStatus.NameResolutionFailure:
                        return "无法解析服务域名，请检查接口地址和网络。";
                    case WebExceptionStatus.Timeout:
                        return "等待服务回复超时，请稍后再试。";
                }
            }
            return tls?"TLS 握手失败。请确认接口支持 HTTPS，并检查系统更新与网络代理。":null;
        }
        readonly object sync=new object();
        readonly EngineLifetime lifetime=new EngineLifetime();
        Process server;
        internal bool Loaded {get{lock(sync)return server!=null&&!disposed&&!server.HasExited;}}
        string origin, password;
        bool disposed;
        internal bool Available { get {return library.Ready(localId);} }
        internal BobEngine(string runtime):this(new OfflineLibrary(runtime),OfflineLibrary.Original){}
        internal BobEngine(OfflineLibrary library,string localId){this.library=library;this.localId=localId;}

        void Start(){
            lock(sync){
                if(disposed)throw new OperationCanceledException();
                if(server!=null&&!server.HasExited)return;
                if(!Available)throw new FileNotFoundException("请打开聊天设置，选择「本机离线」里的「一键安装模型」。");
                string folder=library.EngineFolder;
                if(server!=null){server.Dispose();server=null;}
                var listener=new TcpListener(IPAddress.Loopback,0);
                int port;
                try{listener.Start();port=((IPEndPoint)listener.LocalEndpoint).Port;}
                finally{listener.Stop();}
                origin="http://127.0.0.1:"+port;
                password=Guid.NewGuid().ToString("N");
                var info=new ProcessStartInfo(Path.Combine(folder,"llama-server.exe"),
                    "--offline --host 127.0.0.1 --port "+port+" -m \""+library.ModelPath(localId)+"\" -a bob -t "+Math.Max(1,Math.Min(6,Environment.ProcessorCount/2))+
                    " -c 4096 -np 1 --reasoning off --no-webui --no-slots --log-disable"){
                    WorkingDirectory=folder,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
                // Do not inherit a user's external model, proxy or listen settings.
                foreach(string k in new List<string>(Keys(info)))
                    if(k.StartsWith("LLAMA_",StringComparison.OrdinalIgnoreCase))info.EnvironmentVariables.Remove(k);
                info.EnvironmentVariables["LLAMA_API_KEY"]=password;
                server=Process.Start(info);
                lifetime.Track(server);
            }
        }
        static IEnumerable<string> Keys(ProcessStartInfo info){
            foreach(string key in info.EnvironmentVariables.Keys)yield return key;
        }

        async Task StartAsync(CancellationToken ct){
            await Task.Run((Action)Start,ct).ConfigureAwait(false);
            var watch=Stopwatch.StartNew();
            while(watch.Elapsed.TotalSeconds<45){
                ct.ThrowIfCancellationRequested();
                lock(sync){
                    if(disposed)throw new OperationCanceledException();
                    if(server.HasExited)throw new IOException("离线引擎已退出，请检查模型、运行库和可用内存。");
                }
                try{
                    using(var r=new HttpRequestMessage(HttpMethod.Get,origin+"/health")){
                        r.Headers.Authorization=new AuthenticationHeaderValue("Bearer",password);
                        using(var res=await http.SendAsync(r,ct).ConfigureAwait(false))
                            if(res.IsSuccessStatusCode)return;
                    }
                }catch(HttpRequestException){}
                await Task.Delay(150,ct).ConfigureAwait(false);
            }
            throw new TimeoutException("离线引擎加载超时，请关闭聊天后重试。");
        }

        // If the user asks for their last message, quote it instead of reconstructing it.
        internal static bool RecallRequest(string text){
            return Regex.IsMatch(text.Trim(),@"^(?:(?:鲍勃|你还记得|还记得|记得|请重复一下)[，, ]*)?(?:我(?:刚刚?|刚才|上次|上一句).{0,8}(?:什么|啥|哪.{0,2})|(?:我)?上一句(?:话)?(?:说了什么|是什么|是啥)?)[呀啊呢吗么嘛啦哦？?！!。 ]*$");
        }
        internal async Task<string> ReplyAsync(ChatOptions options,string text,CancellationToken ct){
            ct.ThrowIfCancellationRequested();
            bool local=options.Mode==ChatMode.Offline;
            string[] context;
            lock(sync)context=recent.ToArray();
            if(local&&RecallRequest(text))
                return lastUser==null?"这次聊天里我还没听到上一句呢。":"你上一条消息是「"+lastUser+"」";
            if(local)await StartAsync(ct).ConfigureAwait(false);
            Uri url=ChatOptions.CompletionUrl(local?origin:options.Url);
            string system=DiaryInstructions??Persona.Prompt(options,text,DateTime.Now);
            var input=new List<object>{new {role="system",content=system}};
            if(local){
                // Keep complete user/assistant pairs when a long persona leaves less room.
                int room=Math.Max(0,2800-system.Length-text.Length);
                int start=0,used=String.Join("",context).Length;
                while(start+1<context.Length&&used>room){used-=context[start].Length+context[start+1].Length;start+=2;}
                if(start>0)context=new List<string>(context).GetRange(start,context.Length-start).ToArray();
            }
            // Some model templates require alternating user and assistant turns.
            // Attach the accepted opening only to this request, never to permanent model history.
            string prompt=text,opening=Opener;
            if(!String.IsNullOrEmpty(opening)){
                if(context.Length>0)context[context.Length-1]+="\n"+opening;
                else prompt="接着你刚才的问候「"+opening+"」回复你。\n"+text;
            }
            foreach(var item in context)input.Add(new {role=input.Count%2==1?"user":"assistant",content=item});
            input.Add(new {role="user",content=prompt});
            var json=new JavaScriptSerializer{MaxJsonLength=1024*1024,RecursionLimit=30};
            var body=new Map{{"model",local?"bob":options.Model},{"messages",input},{"stream",false},{"max_tokens",local?(DiaryInstructions==null?128:280):320},{"temperature",local?0.35:0.65}};
            if(local)body.Add("chat_template_kwargs",new{enable_thinking=false});
            string key=local?password:options.Key;
            using(var req=new HttpRequestMessage(HttpMethod.Post,url)){
                if(!String.IsNullOrWhiteSpace(key))req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
                req.Content=new StringContent(json.Serialize(body),Encoding.UTF8,"application/json");
                using(var response=await http.SendAsync(req,ct).ConfigureAwait(false)){
                    if(!local&&(response.StatusCode==HttpStatusCode.Unauthorized||response.StatusCode==HttpStatusCode.Forbidden))
                        throw new IOException("服务返回 "+(int)response.StatusCode+"，请检查密钥和模型访问权限。");
                    if(!response.IsSuccessStatusCode)throw new IOException("对话服务返回 "+(int)response.StatusCode+"，请检查模型或连接设置。");
                    string raw=await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();
                    string reply;
                    try{
                        var choices=(object[])((Map)json.DeserializeObject(raw))["choices"];
                        reply=(string)((Map)((Map)choices[0])["message"])["content"];
                    }catch(Exception){throw new InvalidDataException("未收到兼容的聊天回复。");}
                    reply=Persona.Style(Clean(reply,Persona.Name));
                    if(String.IsNullOrWhiteSpace(reply))throw new InvalidDataException("没有收到正文，换个说法试试。");
                    if(reply.Length>500)reply=reply.Substring(0,Char.IsHighSurrogate(reply[498])?498:499)+"…";
                    lock(sync){
                        ct.ThrowIfCancellationRequested();
                        RememberUser(text);
                        recentAt=DateTime.Now.Ticks;Opener=null;
                        recent.Add(text); recent.Add(reply);
                        while(recent.Count>8||String.Join("",recent).Length>1700)recent.RemoveRange(0,2);
                    }
                    return reply;
                }
            }
        }

        internal static string Clean(string s,string speaker="鲍勃"){
            if(String.IsNullOrWhiteSpace(s))return "";
            int end=s.LastIndexOf("</think>",StringComparison.OrdinalIgnoreCase);
            if(end>=0)s=s.Substring(end+8);
            int start=s.IndexOf("<think>",StringComparison.OrdinalIgnoreCase);
            if(start>=0)s=s.Substring(0,start);
            return Regex.Replace(s.Trim(),@"^(?:"+Regex.Escape(speaker)+(speaker=="鲍勃"?"|Bob":"") + @")\s*[：:]\s*","",RegexOptions.IgnoreCase);
        }

        public void Dispose(){
            lock(sync){
                if(disposed)return;
                disposed=true;
                http.Dispose();
                if(server!=null){
                    try{if(!server.HasExited)server.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                    server.Dispose();
                }
                lifetime.Dispose();
            }
        }
    }
}
