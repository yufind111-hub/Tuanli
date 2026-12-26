using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Tuanli {
    internal sealed class Replica {
        public string Id="",Name="";
        public int Version=2,Speed=100,Volume=100;
        public bool Expressive=false;
        internal Replica Copy(){return (Replica)MemberwiseClone();}
        internal void Validate(){
            if(String.IsNullOrWhiteSpace(Id)||!Regex.IsMatch(Id,@"\A[A-Za-z0-9_-]{1,256}\z")||Id=="custom_speaker_id")
                throw new ArgumentException("请填写控制台分配的 Speaker ID，例如 S_ 开头的音色 ID。");
            if(String.IsNullOrWhiteSpace(Name)||Name.Length>32||Regex.IsMatch(Name,@"\p{Cc}"))
                throw new ArgumentException("请为音色填写 1 到 32 个字的名称。");
            if((Version!=1&&Version!=2)||Speed<50||Speed>200||Volume<50||Volume>200)
                throw new ArgumentException("请检查复刻版本、语速和音量。");
        }
        public override string ToString(){return Name+"  ·  "+Version+".0  ·  "+Id;}
    }
    internal sealed class VolcLibrary {
        public string Key="",AppId="";
        public bool Legacy=false;
        public List<Replica> Voices=new List<Replica>();
        public Dictionary<string,string> Bindings=new Dictionary<string,string>();
        public List<string> Enabled=new List<string>();
        internal Replica Find(string id){return Voices.Find(v=>v.Id==id);}
        internal Replica Bound(string role){
            string id;
            return Bindings.TryGetValue(role,out id)?Find(id):null;
        }
        internal void Bind(string role,string id){
            if(id==null){Bindings.Remove(role);Enabled.Remove(role);return;}
            if(Find(id)==null)throw new ArgumentException("请选择已保存的音色。");
            Bindings[role]=id;
        }
        internal void Remove(string id){
            foreach(string role in new List<string>(Bindings.Keys))
                if(Bindings[role]==id)Bind(role,null);
            Voices.RemoveAll(v=>v.Id==id);
        }
        internal void CheckKey(bool required){
            if(Key==null||Key.Length>1024||Regex.IsMatch(Key,@"[^\x21-\x7e]")||
               AppId==null||!Regex.IsMatch(AppId,@"\A[0-9]{0,32}\z"))
                throw new ArgumentException("请检查密钥格式，旧版 App ID 应为数字。");
            if(required&&(Key==""||Legacy&&AppId==""))
                throw new ArgumentException(Legacy?"请填写旧版 App ID 和 Access Token。":"请填写豆包语音控制台的 API Key。");
        }
        internal void Validate(){
            if(Voices==null||Bindings==null||Enabled==null)throw new ArgumentException("音色库无效。");
            CheckKey(Enabled.Count!=0);
            var ids=new HashSet<string>();
            foreach(var v in Voices){
                if(v==null||!ids.Add(v.Id))throw new ArgumentException("该音色 ID 已存在，请直接从列表选择。");
                v.Validate();
            }
            foreach(var pair in Bindings)if(!ids.Contains(pair.Value))throw new ArgumentException("角色绑定的音色不存在。");
            foreach(var role in Enabled)if(Bound(role)==null)throw new ArgumentException("请先给当前角色绑定音色。");
        }
        internal VolcLibrary Copy(){
            var copy=(VolcLibrary)MemberwiseClone();
            copy.Voices=Voices.ConvertAll(v=>v.Copy());
            copy.Bindings=new Dictionary<string,string>(Bindings);
            copy.Enabled=new List<string>(Enabled);
            return copy;
        }
    }
}
