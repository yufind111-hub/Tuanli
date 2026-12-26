using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Tuanli {
    internal sealed class SpeechService {
        internal const string Silicon="https://api.siliconflow.cn/v1";
        internal const string Cosy="FunAudioLLM/CosyVoice2-0.5B";
        public string Url="",Model="",Speaker="",Key="";
        public int Speed=100;
        internal SpeechService Copy(){return (SpeechService)MemberwiseClone();}
        internal Uri Address(){
            if(String.IsNullOrWhiteSpace(Url)||Url.Length>1024||Regex.IsMatch(Url,@"[\s\p{Cc}\\]")||
               Url.TrimEnd('/').EndsWith("/chat/completions",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("请填写语音接口的基础地址或完整 /audio/speech 地址。");
            try{return ChatOptions.ApiUrl(Url,"/audio/speech");}
            catch(UriFormatException){throw new ArgumentException("语音接口地址格式不正确。");}
        }
        internal void Check(bool silicon,bool usingService){
            if(Url==null||Key==null||Key.Length>1024||Regex.IsMatch(Key,@"[^\x21-\x7e]"))
                throw new ArgumentException("密钥格式无效，请检查空格和换行。");
            if(silicon&&(Url!=Silicon||Model!=Cosy))throw new ArgumentException("硅基流动预设无效。");
            if(Url!=""||usingService||Key!="")Address();
            if(Model==null||Speaker==null||Model.Length>180||Speaker.Length>256||
                Regex.IsMatch(Model+Speaker,@"\p{Cc}")||Speed<50||Speed>200)
                throw new ArgumentException("请检查模型、音色和语速。");
            if(!usingService)return;
            if(silicon&&Key=="")throw new ArgumentException("请先填写硅基流动的 API 密钥。");
            if(String.IsNullOrWhiteSpace(Model)||String.IsNullOrWhiteSpace(Speaker))
                throw new ArgumentException("请输入服务商的语音模型和音色 ID。");
        }
    }

    internal sealed class VoiceConfig {
        public int Provider=0;
        public bool ReadReplies=false;
        public SpeechService Silicon=new SpeechService{Url=SpeechService.Silicon,Model=SpeechService.Cosy,Speaker=SpeechService.Cosy+":claire"};
        public SpeechService Custom=new SpeechService();
        public VolcLibrary Volc=new VolcLibrary();
        internal bool Cloud {get{return Provider!=0;}}
        internal bool ReadFor(string role){return Provider==3?Volc.Enabled.Contains(role):ReadReplies;}
        internal void SetRead(string role,bool value){
            if(Provider!=3){ReadReplies=value;return;}
            if(value){
                Volc.CheckKey(true);
                if(Volc.Bound(role)==null)throw new ArgumentException("请先绑定当前角色的音色。");
                if(!Volc.Enabled.Contains(role))Volc.Enabled.Add(role);
            }else Volc.Enabled.Remove(role);
        }
        internal SpeechService Selected {get{return Provider==1?Silicon:Provider==2?Custom:null;}}
        internal VoiceConfig Copy(){
            return new VoiceConfig{Provider=Provider,ReadReplies=ReadReplies,Silicon=Silicon.Copy(),Custom=Custom.Copy(),Volc=Volc.Copy()};
        }
        internal void Validate(){
            if(Provider<0||Provider>3||Volc==null||Silicon==null||Custom==null)throw new ArgumentException("请选择语音服务。");
            Volc.Validate();
            Silicon.Check(true,ReadReplies&&Provider==1);Custom.Check(false,ReadReplies&&Provider==2);
        }
    }
    // Dedicated encrypted profile. Chat credentials and character exports never
    // contain voice credentials, even if both services share a hostname.
    internal sealed class VoiceProfile {
        static readonly byte[] Purpose=Encoding.UTF8.GetBytes("Tuanli.VoiceProfile.v1");
        readonly string path;
        internal VoiceProfile(string folder){path=Path.Combine(folder,"voice.dat");}
        internal bool Exists {get{return File.Exists(path);}}
        internal VoiceConfig Load(out bool damaged){
            damaged=false;
            try{
                var f=new FileInfo(path);
                if(!f.Exists)return new VoiceConfig();
                if(f.Length<=0||f.Length>1048576)throw new InvalidDataException();
                byte[] plain=ProtectedData.Unprotect(File.ReadAllBytes(path),Purpose,DataProtectionScope.CurrentUser);
                try{
                    var value=new JavaScriptSerializer().Deserialize<VoiceConfig>(Encoding.UTF8.GetString(plain));
                    if(value==null)throw new InvalidDataException();
                    value.Validate();return value;
                }finally{Array.Clear(plain,0,plain.Length);}
            }catch(Exception){damaged=true;return new VoiceConfig();}
        }
        internal void Save(VoiceConfig settings){
            settings.Validate();
            byte[] plain=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(settings));
            try{
                var cipher=ProtectedData.Protect(plain,Purpose,DataProtectionScope.CurrentUser);
                if(cipher.Length>1048576)throw new ArgumentException("音色库过大，请移除不用的音色。");
                ChatProfile.Replace(path,cipher);
            }
            finally{Array.Clear(plain,0,plain.Length);}
        }
    }
}
