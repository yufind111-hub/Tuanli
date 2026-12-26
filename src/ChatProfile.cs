using System;
using System.Collections.Generic;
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
            ValidateEndpoint(value.Url,value.Model,value.Key,"");
            if(value.Presets==null)throw new ArgumentException("接口预设无效。");
            if(value.Presets.Count>MaxPresets)
                throw new ArgumentException("接口预设最多 "+MaxPresets+" 条，请先删掉不用的。");
            foreach(var preset in value.Presets){
                if(preset==null||String.IsNullOrWhiteSpace(preset.Name)||preset.Name.Length>40||
                    Regex.IsMatch(preset.Name,@"[\t\r\n\p{Cc}]"))
                    throw new ArgumentException("请给每条预设填写不超过 40 字的名称。");
                ValidateEndpoint(preset.Url,preset.Model,preset.Key,"「"+preset.Name+"」");
            }
        }

        internal const int MaxPresets=16;

        static void ValidateEndpoint(string url,string model,string key,string what){
            if(String.IsNullOrWhiteSpace(url)||url.Length>1024||Regex.IsMatch(url,@"[\s\p{Cc}\\]"))
                throw new ArgumentException("请检查"+what+"接口地址。");
            try{ChatOptions.CompletionUrl(url);}
            catch(UriFormatException){throw new ArgumentException("请检查"+what+"接口地址。");}
            catch(ArgumentException){throw new ArgumentException("请检查"+what+"接口地址。");}
            if(String.IsNullOrWhiteSpace(model)||model.Length>1024||Regex.IsMatch(model,@"\p{Cc}"))
                throw new ArgumentException("请填写"+what+"有效的模型名称。");
            if(key==null||key.Length>1024||Regex.IsMatch(key,@"[^\x21-\x7e]"))
                throw new ArgumentException(what+"密钥中包含空格或无效字符，请检查后再试。");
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
                    string[] lines=Utf8.GetString(plain).Split('\n');
                    // 前 5~6 行是当前连接，之后每行以 p\t 开头，保存一条接口预设。
                    // 旧存档没有预设行，读出来就是空列表。
                    var head=new List<string>();
                    var presets=new List<ApiPreset>();
                    foreach(string line in lines){
                        if(line.StartsWith("p\t",StringComparison.Ordinal)){
                            string[] parts=line.Substring(2).Split('\t');
                            if(parts.Length!=4)throw new InvalidDataException();
                            presets.Add(new ApiPreset{Name=parts[0],Url=parts[1],Model=parts[2],Key=parts[3]});
                            continue;
                        }
                        if(presets.Count!=0)throw new InvalidDataException();
                        head.Add(line);
                    }
                    ChatMode mode;
                    if((head.Count!=5&&head.Count!=6)||!Enum.TryParse(head[0],out mode)||head[0]!=mode.ToString())
                        throw new InvalidDataException();
                    var result=new ChatOptions{Mode=mode,Vt=head[1],Url=head[2],Model=head[3],Key=head[4],Presets=presets};
                    if(head.Count==6)result.LocalId=head[5];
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
            // All fields exclude newlines and tabs. Encrypt before touching the filesystem.
            var lines=new List<string>{
                value.Mode.ToString(),value.Vt,value.Url,value.Model,value.Key,value.LocalId};
            foreach(var preset in value.Presets)
                lines.Add("p\t"+preset.Name+"\t"+preset.Url+"\t"+preset.Model+"\t"+preset.Key);
            byte[] plain=Utf8.GetBytes(String.Join("\n",lines));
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
