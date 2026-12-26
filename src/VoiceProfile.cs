using System;
using System.Collections.Generic;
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

    // 每个角色记住自己的语音路线：走哪条路、那条路上的哪个音色、要不要自动朗读。
    // 老存档里没有这张表，读出来是空的，于是全部回落到 VoiceConfig 上的全局默认值，
    // 升级前后的听感完全一致，不需要迁移脚本。
    internal sealed class RoleVoice {
        public int Provider=0;
        public string Speaker="";
        public bool Speak=false;
        internal RoleVoice Copy(){return (RoleVoice)MemberwiseClone();}
        internal void Validate(){
            if(Provider<0||Provider>3)throw new ArgumentException("角色语音服务无效。");
            if(Speaker==null||Speaker.Length>256||Regex.IsMatch(Speaker,@"\p{Cc}"))
                throw new ArgumentException("角色音色 ID 无效。");
        }
    }

    internal sealed class VoiceConfig {
        public LocalLibrary Offline=new LocalLibrary();
        public int Provider=0;
        public bool ReadReplies=false;
        public Dictionary<string,RoleVoice> Roles=new Dictionary<string,RoleVoice>();
        public SpeechService Silicon=new SpeechService{Url=SpeechService.Silicon,Model=SpeechService.Cosy,Speaker=SpeechService.Cosy+":claire"};
        public SpeechService Custom=new SpeechService();
        public VolcLibrary Volc=new VolcLibrary();
        internal bool Cloud {get{return Provider!=0;}}
        // 当前角色实际使用的路线；没有单独设置过的角色跟随全局默认值。
        internal RoleVoice RoleOf(string role){
            RoleVoice voice=null;
            return Roles!=null&&role!=null&&Roles.TryGetValue(role,out voice)?voice:null;
        }
        internal RoleVoice Role(string role){
            if(Roles==null)Roles=new Dictionary<string,RoleVoice>();
            string key=role??"";
            RoleVoice voice;
            if(!Roles.TryGetValue(key,out voice)||voice==null){
                voice=new RoleVoice{Provider=Provider,Speak=ReadReplies};
                Roles[key]=voice;
            }
            return voice;
        }
        internal int ProviderFor(string role){
            var voice=RoleOf(role);
            return voice==null?Provider:voice.Provider;
        }
        internal bool CloudFor(string role){return ProviderFor(role)!=0;}
        internal SpeechService SelectedFor(string role){
            int provider=ProviderFor(role);
            SpeechService route=provider==1?Silicon:provider==2?Custom:null;
            if(route==null)return null;
            var voice=RoleOf(role);
            if(voice==null||String.IsNullOrEmpty(voice.Speaker))return route;
            // 只换音色 ID，账号与地址仍共用同一份配置。
            var copy=route.Copy();copy.Speaker=voice.Speaker;return copy;
        }
        internal bool ReadFor(string role){
            if(ProviderFor(role)==3)return Volc.Enabled.Contains(role??"");
            var voice=RoleOf(role);
            return voice==null?ReadReplies:voice.Speak;
        }
        internal void SetRead(string role,bool value){
            if(ProviderFor(role)==3){
                if(value){
                    Volc.CheckKey(true);
                    if(Volc.Bound(role)==null)throw new ArgumentException("请先绑定当前角色的音色。");
                    if(!Volc.Enabled.Contains(role))Volc.Enabled.Add(role);
                }else Volc.Enabled.Remove(role);
                return;
            }
            Role(role).Speak=value;
            // 全局默认值跟随最近一次操作：没有单独设置过的角色（比如新角色）沿用这条路线，
            // 而已经有绑定的角色各自不变。
            ReadReplies=value;
        }
        internal SpeechService Selected {get{return Provider==1?Silicon:Provider==2?Custom:null;}}
        internal VoiceConfig Copy(){
            var copy=new VoiceConfig{Offline=Offline.Copy(),Provider=Provider,ReadReplies=ReadReplies,
                Silicon=Silicon.Copy(),Custom=Custom.Copy(),Volc=Volc.Copy(),
                Roles=new Dictionary<string,RoleVoice>()};
            if(Roles!=null)foreach(var pair in Roles)
                if(pair.Value!=null)copy.Roles[pair.Key]=pair.Value.Copy();
            return copy;
        }
        // 某条云端路线是否真的会出声：全局默认或任一角色选中它并开了朗读。
        bool Routing(int provider){
            if(Provider==provider&&ReadReplies)return true;
            if(Roles==null)return false;
            foreach(var voice in Roles.Values)if(voice!=null&&voice.Provider==provider&&voice.Speak)return true;
            return false;
        }
        // 校验时用「每个角色实际会用的音色」，否则按角色存的音色 ID 会被误判成没填。
        // 只有真正绑定到角色的路线才要求模型和音色齐全；全局默认只做格式检查，
        // 免得没绑定过的角色把已绑定角色的设置拦下来。
        void ValidateRoute(int provider){
            bool strict=Routing(provider);
            SpeechService baseRoute=provider==1?Silicon:Custom;
            bool loose=Provider==provider&&ReadReplies;
            if(Roles!=null)foreach(var voice in Roles.Values){
                if(voice==null||voice.Provider!=provider||!voice.Speak)continue;
                if(String.IsNullOrEmpty(voice.Speaker)){loose=true;continue;}
                var route=baseRoute.Copy();route.Speaker=voice.Speaker;
                route.Check(provider==1,strict);
            }
            if(loose)baseRoute.Check(provider==1,false);
        }
        internal void Validate(){
            if(Provider<0||Provider>3||Volc==null||Silicon==null||Custom==null)throw new ArgumentException("请选择语音服务。");
            if(Roles==null)Roles=new Dictionary<string,RoleVoice>();
            foreach(var pair in Roles){
                if(String.IsNullOrEmpty(pair.Key)||pair.Key.Length>128||pair.Value==null)
                    throw new ArgumentException("角色语音设置无效。");
                pair.Value.Validate();
            }
            if(Offline==null)throw new ArgumentException("本地音色库无效。");
            Offline.Check();
            Volc.Validate();
            ValidateRoute(1);ValidateRoute(2);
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
