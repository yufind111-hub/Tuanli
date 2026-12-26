using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Tuanli {
    internal sealed class ReplicaState {
        internal int Status=-1,Remaining=-1;
        internal bool Trainable {get{return Status>=0&&Status<=4&&Status!=1&&Remaining!=0;}}
        internal string Description {
            get{
                string[] labels={"未训练","训练中，请稍后查询","已完成，可以试听","训练失败，请检查录音","已激活，可以试听"};
                string result=Status>=0&&Status<labels.Length?labels[Status]:"状态待确认，请稍后查询";
                return result+(Remaining<0?"":"  ·  剩余 "+Remaining+" 次训练");
            }
        }
    }
    // Only the named Volcengine host can receive credentials. Never follow
    // redirects or audio URLs returned by the service.
    internal sealed class VolcSpeech {
        const string Root="https://openspeech.bytedance.com/api/v3/tts/";
        const string Speech="unidirectional/sse",Train="voice_clone",Query="get_voice";
        internal const int MaxSample=10*1024*1024;
        internal static readonly VolcSpeech Live=new VolcSpeech(BobEngine.CreateClient());
        readonly HttpClient client;
        internal VolcSpeech(HttpClient transport){client=transport;}

        internal async Task<byte[]> Speak(VolcLibrary account,Replica voice,string text,Affect mood,CancellationToken token){
            if(voice==null)throw new SpeechError("请先选择音色。");
            if(String.IsNullOrWhiteSpace(text)||text.Length>4096)throw new SpeechError("请使用 1 到 4096 个字符的朗读内容。");
            voice.Validate();
            int speed=voice.Speed,volume=voice.Volume;
            // Some cloned voices do not accept emotion tags. Use the common
            // prosody controls so neither style instructions nor context leak.
            if(voice.Expressive){
                switch(mood){
                    case Affect.Joy:case Affect.Surprise:case Affect.Proud:speed+=9;volume+=5;break;
                    case Affect.Angry:speed+=5;volume+=9;break;
                    case Affect.Sad:case Affect.Sleepy:case Affect.Sulky:speed-=12;volume-=12;break;
                    case Affect.Shy:case Affect.Love:case Affect.Plead:speed-=6;volume-=7;break;
                }
            }
            var parameters=new Map{
                {"speaker",voice.Id},{"text",text},
                {"audio_params",new{format="pcm",sample_rate=24000,
                    speech_rate=Math.Min(200,Math.Max(50,speed))-100,
                    loudness_rate=Math.Min(200,Math.Max(50,volume))-100}}
            };
            if(voice.Version==2)parameters["model"]="seed-tts-2.0-standard";
            var raw=await Post(account,Speech,new{req_params=parameters},voice.Version,token).ConfigureAwait(false);
            return DecodeAudio(raw,token);
        }
        internal Task<ReplicaState> Status(VolcLibrary account,Replica voice,CancellationToken token){
            voice.Validate();
            return State(account,Query,new{speaker_id=voice.Id},voice.Id,token);
        }
        internal Task<ReplicaState> Upload(VolcLibrary account,Replica voice,byte[] sample,string format,int language,CancellationToken token){
            token.ThrowIfCancellationRequested();
            voice.Validate();
            if(sample==null||sample.Length==0||sample.Length>MaxSample||
               Array.IndexOf(new[]{"wav","mp3","ogg","m4a","aac"},format)<0||language<0||language>7)
                throw new SpeechError("请检查录音格式、语种和大小，音频不能超过 10 MB。");
            return State(account,Train,new{speaker_id=voice.Id,language=language,
                audio=new{format=format,data=Convert.ToBase64String(sample)}},voice.Id,token);
        }
        async Task<ReplicaState> State(VolcLibrary account,string action,object body,string id,CancellationToken token){
            var data=await Post(account,action,body,0,token).ConfigureAwait(false);
            var json=Parse(Encoding.UTF8.GetString(data));
            int code=Number(json,"code",0);
            if(code!=0&&code!=20000000)throw Error(code);
            if(json.ContainsKey("speaker_id")&&!Object.Equals(id,json["speaker_id"]))throw new SpeechError("返回的音色 ID 不匹配。");
            return new ReplicaState{Status=Number(json,"status",-1),Remaining=Number(json,"available_training_times",-1)};
        }
        async Task<byte[]> Post(VolcLibrary account,string action,object body,int version,CancellationToken token){
            token.ThrowIfCancellationRequested();account.CheckKey(true);
            var serializer=new JavaScriptSerializer{MaxJsonLength=16*1024*1024};
            using(var req=new HttpRequestMessage(HttpMethod.Post,Root+action))
            using(var lifetime=CancellationTokenSource.CreateLinkedTokenSource(token)){
                req.Headers.Add("X-Api-Request-Id",Guid.NewGuid().ToString());
                if(account.Legacy){
                    req.Headers.Add(action==Speech?"X-Api-App-Id":"X-Api-App-Key",account.AppId);
                    req.Headers.Add("X-Api-Access-Key",account.Key);
                }else req.Headers.Add("X-Api-Key",account.Key);
                if(action==Speech)req.Headers.Add("X-Api-Resource-Id",version==1?"seed-icl-1.0":"seed-icl-2.0");
                req.Content=new StringContent(serializer.Serialize(body),Encoding.UTF8,"application/json");
                lifetime.CancelAfter(action==Train?90000:45000);
                var ct=lifetime.Token;
                try{
                    using(var response=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false))
                    using(ct.Register(response.Dispose)){
                        if(!response.IsSuccessStatusCode)throw Error((int)response.StatusCode);
                        int limit=action==Speech?24*1024*1024:1024*1024;
                        if(response.Content==null||response.Content.Headers.ContentLength>limit)throw Invalid();
                        using(var input=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using(var output=new MemoryStream()){
                            var chunk=new byte[32768];int count;
                            while((count=await input.ReadAsync(chunk,0,chunk.Length,ct).ConfigureAwait(false))!=0){
                                if(output.Length+count>limit)throw Invalid();
                                output.Write(chunk,0,count);
                            }
                            ct.ThrowIfCancellationRequested();return output.ToArray();
                        }
                    }
                }catch(Exception){ct.ThrowIfCancellationRequested();throw;}
            }
        }
        static SpeechError Error(int code){
            switch(code){
                case 401:case 403:return new SpeechError("鉴权失败，请检查豆包语音密钥和复刻权限。");
                case 402:case 429:return new SpeechError("请检查火山引擎剩余额度与并发限制。");
                case 400:return new SpeechError("请求被拒绝，请检查音色 ID、复刻版本及录音格式。");
                default:return new SpeechError("火山引擎返回错误 "+code+"，请核对音色和服务状态。");
            }
        }
        static SpeechError Invalid(){return new SpeechError("语音数据不完整或格式异常，请检查服务状态。");}
        static Map Parse(string value){
            try{
                var json=new JavaScriptSerializer{MaxJsonLength=24*1024*1024,RecursionLimit=16}.Deserialize<Map>(value);
                if(json==null)throw Invalid();
                return json;
            }catch(ArgumentException){throw Invalid();}catch(InvalidOperationException){throw Invalid();}
        }
        static int Number(Map json,string key,int missing){
            object value;int n;
            if(!json.TryGetValue(key,out value))return missing;
            if(!Int32.TryParse(Convert.ToString(value),out n))throw Invalid();
            return n;
        }
        // The SSE transport splits base64 PCM into events, not HTTP packets.
        // Never play a partial request or a server-supplied WAV header.
        internal static byte[] DecodeAudio(byte[] bytes,CancellationToken token){
            using(var text=new StreamReader(new MemoryStream(bytes),Encoding.UTF8))
            using(var audio=new MemoryStream())
            using(var writer=new BinaryWriter(audio)){
                audio.Position=44;
                string line;bool complete=false;
                while((line=text.ReadLine())!=null){
                    token.ThrowIfCancellationRequested();
                    if(line.StartsWith("data:",StringComparison.Ordinal))line=line.Substring(5).Trim();
                    else if(!line.StartsWith("{",StringComparison.Ordinal))continue;
                    if(line=="")continue;
                    var item=Parse(line);
                    int code=Number(item,"code",-1);
                    if(code==20000000){complete=true;break;}
                    if(code!=0)throw Error(code);
                    object field;
                    if(!item.TryGetValue("data",out field)||field==null)continue;
                    var payload=field as string;if(payload==null)throw Invalid();
                    byte[] raw;
                    try{raw=Convert.FromBase64String(payload);}catch(FormatException){throw Invalid();}
                    if(audio.Position+raw.Length>CloudSpeech.Limit)throw Invalid();
                    writer.Write(raw);
                }
                int count=(int)audio.Position-44;
                if(!complete||count<2||count%2!=0)throw Invalid();
                audio.Position=0;
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+count);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);
                writer.Write((short)1);writer.Write((short)1);writer.Write(24000);writer.Write(48000);
                writer.Write((short)2);writer.Write((short)16);writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(count);
                return audio.ToArray();
            }
        }
    }
}
