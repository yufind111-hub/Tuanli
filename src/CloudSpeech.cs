using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Tuanli {
    internal sealed class SpeechError:Exception {
        internal SpeechError(string message):base(message){}
    }
    internal static class CloudSpeech {
        internal const int Limit=16000044;
        static readonly HttpClient client=BobEngine.CreateClient();
        internal static string Hint(Exception error){
            if(error is SpeechError)return error.Message;
            if(error is OperationCanceledException)return "合成超时，请稍后重试。";
            return BobEngine.ConnectionHint(error)??"无法合成或播放，请检查语音接口和音频设备。";
        }
        internal static async Task<byte[]> Synthesize(SpeechService route,bool silicon,string text,CancellationToken token){
            token.ThrowIfCancellationRequested();
            var s=route.Copy();
            try{s.Check(silicon,true);}catch(ArgumentException e){throw new SpeechError(e.Message);}
            if(String.IsNullOrWhiteSpace(text)||text.Length>4096)
                throw new SpeechError("请使用 1 到 4096 个字符的朗读内容。");
            var body=new JavaScriptSerializer().Serialize(new{
                model=s.Model,voice=s.Speaker,input=text,speed=s.Speed/100.0,response_format="wav"
            });
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token))
            using(var req=new HttpRequestMessage(HttpMethod.Post,s.Address())){
                timeout.CancelAfter(45000);
                var ct=timeout.Token;
                if(s.Key!="")req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",s.Key);
                req.Content=new StringContent(body,Encoding.UTF8,"application/json");
                try{
                    using(var response=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false))
                    using(ct.Register(response.Dispose)){
                        if(!response.IsSuccessStatusCode){
                            switch((int)response.StatusCode){
                                case 401:case 403:throw new SpeechError("鉴权失败，请检查语音密钥和模型权限。");
                                case 402:throw new SpeechError("语音服务余额不足。");
                                case 404:throw new SpeechError("未找到语音接口，请检查地址和模型。");
                                case 429:throw new SpeechError("服务限流或额度不足，请稍后重试。");
                                case 400:case 422:throw new SpeechError("请检查模型、音色、语速及 WAV 支持。");
                                default:throw new SpeechError("语音服务返回 HTTP "+(int)response.StatusCode+"。");
                            }
                        }
                        if(response.Content==null||response.Content.Headers.ContentLength>Limit)
                            throw new SpeechError("语音服务未返回可用的音频。");
                        using(var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using(var output=new MemoryStream()){
                            int n;byte[] buffer=new byte[16384];
                            while((n=await stream.ReadAsync(buffer,0,buffer.Length,ct).ConfigureAwait(false))>0){
                                if(output.Length+n>Limit)throw new SpeechError("音频过大，请缩短回复。");
                                output.Write(buffer,0,n);
                            }
                            ct.ThrowIfCancellationRequested();
                            return Wave(output.ToArray());
                        }
                    }
                }catch(Exception){ct.ThrowIfCancellationRequested();throw;}
            }
        }
        // WAV from speech servers can include LIST/JUNK chunks and streaming
        // length sentinels. Canonicalise before SoundPlayer and mouth analysis.
        internal static byte[] Wave(byte[] input){
            var bad=new SpeechError("需要 WAV 格式的 16 位 PCM 音频，请检查接口。");
            if(input==null||input.Length<46||input.Length>Limit||Encoding.ASCII.GetString(input,0,4)!="RIFF"||
                Encoding.ASCII.GetString(input,8,4)!="WAVE")throw bad;
            int start=0,count=0,hz=0,channels=0;
            for(int p=12;p<=input.Length-8;){
                string name=Encoding.ASCII.GetString(input,p,4);
                int size=BitConverter.ToInt32(input,p+4);
                p+=8;
                if(name=="data"&&(size==-1||size==0||size==Int32.MaxValue))size=input.Length-p;
                if(size<0||size>input.Length-p)throw bad;
                if(name=="fmt "){
                    if(size<16||BitConverter.ToUInt16(input,p)!=1||BitConverter.ToUInt16(input,p+14)!=16)throw bad;
                    channels=BitConverter.ToUInt16(input,p+2);hz=BitConverter.ToInt32(input,p+4);
                    if(channels<1||channels>2||hz<8000||hz>96000||
                       BitConverter.ToUInt16(input,p+12)!=channels*2||BitConverter.ToInt32(input,p+8)!=hz*channels*2)throw bad;
                }else if(name=="data"){start=p;count=size;break;}
                p+=size+(size&1);
            }
            if(hz==0||count<2||count%(channels*2)!=0||count>hz*channels*2*180)throw bad;
            using(var data=new MemoryStream(count+44))
            using(var w=new BinaryWriter(data)){
                w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(count+36);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)channels);
                w.Write(hz);w.Write(hz*channels*2);w.Write((short)(channels*2));w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));w.Write(count);w.Write(input,start,count);
                return data.ToArray();
            }
        }
    }
}
