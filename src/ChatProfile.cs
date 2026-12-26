using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Tuanli {
    // Keep the endpoint, model and credential in one protected record. Neither
    // chat history nor voice preferences belong in this file.
    internal sealed class ChatProfile {
        const int MaxFileSize=65536;
        static readonly Encoding Utf8=new UTF8Encoding(false,true);
        static readonly byte[] Purpose=Utf8.GetBytes("Tuanli.ChatProfile.v1");
        readonly string file;

        internal string Folder {get{return Path.GetDirectoryName(file);}}
        internal ChatProfile(string folder){
            file=Path.Combine(folder,"chat.dat");
        }

        internal static bool ValidVt(string address){
            Uri uri;
            return address!=null&&address.Length<=1024&&
                Regex.IsMatch(address,@"\Aws://(127\.0\.0\.1|localhost)(:[0-9]{1,5})?/client-ws\z",
                    RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)&&
                Uri.TryCreate(address,UriKind.Absolute,out uri)&&uri.Port>0;
        }

        internal static void Validate(ChatOptions value){
            if(value==null||!Enum.IsDefined(typeof(ChatMode),value.Mode))
                throw new ArgumentException("请选择对话服务。");
            if(value.LocalId!=OfflineLibrary.Original&&OfflineAsset.Find(value.LocalId)==null)
                throw new ArgumentException("请从列表选择离线模型。");
            if(!ValidVt(value.Vt))
                throw new ArgumentException("请使用本机地址，例如 ws://127.0.0.1:12393/client-ws。");
            if(String.IsNullOrWhiteSpace(value.Url)||value.Url.Length>1024||Regex.IsMatch(value.Url,@"[\s\p{Cc}\\]"))
                throw new ArgumentException("请检查接口地址。");
            try{ChatOptions.CompletionUrl(value.Url);}
            catch(UriFormatException){throw new ArgumentException("请检查接口地址。");}
            if(String.IsNullOrWhiteSpace(value.Model)||value.Model.Length>1024||Regex.IsMatch(value.Model,@"\p{Cc}"))
                throw new ArgumentException("请填写有效的模型名称。");
            if(value.Key==null||value.Key.Length>1024||Regex.IsMatch(value.Key,@"[^\x21-\x7e]"))
                throw new ArgumentException("密钥中包含空格或无效字符，请检查后再试。");
        }

        internal ChatOptions Load(out bool damaged){
            damaged=false;
            try{
                byte[] cipher;
                using(var reader=new BinaryReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))){
                    long size=reader.BaseStream.Length;
                    if(size<=0||size>MaxFileSize)throw new InvalidDataException();
                    cipher=reader.ReadBytes((int)size);
                    if(cipher.Length!=size)throw new EndOfStreamException();
                }
                byte[] plain=ProtectedData.Unprotect(cipher,Purpose,DataProtectionScope.CurrentUser);
                try{
                    string[] fields=Utf8.GetString(plain).Split('\n');
                    ChatMode mode;
                    if((fields.Length!=5&&fields.Length!=6)||!Enum.TryParse(fields[0],out mode)||fields[0]!=mode.ToString())
                        throw new InvalidDataException();
                    var result=new ChatOptions{Mode=mode,Vt=fields[1],Url=fields[2],Model=fields[3],Key=fields[4]};
                    if(fields.Length==6)result.LocalId=fields[5];
                    Validate(result);
                    return result;
                }finally{Array.Clear(plain,0,plain.Length);}
            }catch(FileNotFoundException){return new ChatOptions();}
            catch(DirectoryNotFoundException){return new ChatOptions();}
            catch(Exception ex){
                if(!(ex is IOException||ex is InvalidDataException||ex is CryptographicException||
                     ex is UnauthorizedAccessException||ex is System.Security.SecurityException||ex is ArgumentException))throw;
                // Do not send to a partially restored provider or overwrite an unreadable file.
                damaged=true;
                return new ChatOptions();
            }
        }

        internal void Save(ChatOptions value){
            Validate(value);
            // All fields exclude newlines. Encrypt before touching the filesystem.
            byte[] plain=Utf8.GetBytes(String.Join("\n",value.Mode.ToString(),value.Vt,value.Url,value.Model,value.Key,value.LocalId));
            byte[] cipher;
            try{cipher=ProtectedData.Protect(plain,Purpose,DataProtectionScope.CurrentUser);}
            finally{Array.Clear(plain,0,plain.Length);}
            if(cipher.Length>MaxFileSize)throw new InvalidDataException("聊天设置过大。");
            Replace(file,cipher);
        }
        internal static void Replace(string file,byte[] cipher){
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    stream.Write(cipher,0,cipher.Length);
                    stream.Flush(true);
                }
                if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
            }finally{
                if(File.Exists(temp))File.Delete(temp);
            }
        }
    }
}
