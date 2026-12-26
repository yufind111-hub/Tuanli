using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Tuanli {
    internal sealed class ChatEntry {
        public string Text="";
        public bool Me=false;
    }

    // Only public fields are serialized. Unsent edits and window selection stay
    // in this process. The transcript is never used to reconstruct model input.
    internal sealed class ChatRecord {
        public int Version=1;
        public List<ChatEntry> Lines=new List<ChatEntry>();
        public long RecentAt=0;
        public string[] Recent=new string[0];
        public string LastUser=null,Scope="",VtHistory="",VtConfig="";
        public float Offset=-1;
        internal string Draft="";
        internal int Caret,Selected;
        internal void ForgetContext(){
            RecentAt=0;Recent=new string[0];LastUser=null;VtHistory=VtConfig="";
        }
        internal void Bind(ChatOptions options,CharacterData role){
            // A changed connection, model, credential or memory permission must
            // never inherit model messages from the previous configuration.
            var label=options.Mode==ChatMode.Offline?"offline\n"+options.LocalId:
                options.Mode==ChatMode.Compatible?"api\n"+CharacterData.Server(options)+"\n"+options.Model+"\n"+options.Key:
                "vt\n"+CharacterData.Server(options);
            byte[] bytes=Encoding.UTF8.GetBytes(label+"\n"+role.UseNotes(options));
            string digest;
            try{digest=Character.Hash(bytes);}finally{Array.Clear(bytes,0,bytes.Length);}
            if(Scope!=digest){ForgetContext();Scope=digest;}
        }
        internal void Check(){
            if(RecentAt<0||RecentAt>DateTime.MaxValue.Ticks||Version!=1||Lines==null||Lines.Count>160||Lines.Any(x=>x==null||String.IsNullOrWhiteSpace(x.Text)||x.Text.Length>32768)||
               Lines.Sum(x=>x.Text.Length)>180000||Recent==null||Recent.Length>8||Recent.Length%2!=0||
               Recent.Any(s=>s==null||s.Length>500)||Recent.Sum(s=>s.Length)>1700||LastUser!=null&&LastUser.Length>500||
               Scope==null||Scope.Length>64||VtConfig==null||VtConfig.Length>1024||VtHistory==null||
               !Regex.IsMatch(VtHistory,@"\A[a-zA-Z0-9_-]{0,128}\z")||float.IsNaN(Offset)||float.IsInfinity(Offset))
                throw new InvalidDataException();
        }
    }

    internal sealed class ChatArchive {
        static readonly Encoding Utf8=new UTF8Encoding(false,true);
        readonly string path;
        readonly byte[] purpose;
        internal ChatRecord Record=new ChatRecord();
        internal bool Damaged {get;private set;}
        internal bool SaveError {get;private set;}
        internal ChatArchive(){} // A transient session for an unbound preview.
        internal ChatArchive(string root,string id){
            if(!Regex.IsMatch(id,@"\A[a-z0-9-]{1,80}\z"))throw new ArgumentException("角色编号无效");
            path=Path.Combine(root,"ChatHistory",id+".dat");
            purpose=Utf8.GetBytes("Tuanli.ChatHistory.v1."+id);
            try{
                if(!File.Exists(path))return;
                if(new FileInfo(path).Length>4194304)throw new InvalidDataException();
                var plain=ProtectedData.Unprotect(File.ReadAllBytes(path),purpose,DataProtectionScope.CurrentUser);
                try{
                    var saved=new JavaScriptSerializer{RecursionLimit=8,MaxJsonLength=2097152}.Deserialize<ChatRecord>(Utf8.GetString(plain));
                    saved.Check();Record=saved;
                }finally{Array.Clear(plain,0,plain.Length);}
            }catch(Exception){Damaged=true;}
        }
        internal bool Write(){
            if(Damaged)return false;
            if(path==null||Record.Lines.Count==0)return true;
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Record.Check();
                var plain=Utf8.GetBytes(new JavaScriptSerializer{RecursionLimit=8,MaxJsonLength=2097152}.Serialize(Record));
                byte[] cipher;
                try{cipher=ProtectedData.Protect(plain,purpose,DataProtectionScope.CurrentUser);}
                finally{Array.Clear(plain,0,plain.Length);}
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(temp,cipher);
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
                SaveError=false;return true;
            }catch(Exception){SaveError=true;return false;}
            finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
        internal bool Clear(){
            try{
                if(path!=null&&Directory.Exists(Path.GetDirectoryName(path)))File.Delete(path);
                Record=new ChatRecord();Damaged=SaveError=false;return true;
            }catch(Exception){return false;}
        }
    }
}
