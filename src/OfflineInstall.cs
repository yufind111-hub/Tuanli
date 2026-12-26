using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Text.RegularExpressions;

namespace Tuanli {
    internal sealed class InstallStatus {
        internal readonly string Stage;
        internal readonly long Done,Total;
        internal InstallStatus(string stage,long done,long total){Stage=stage;Done=done;Total=total;}
    }

    // All blocking IO runs on a worker thread. The only writable download targets
    // are our own .part files. Neither the current model nor bob.gguf is replaced.
    internal sealed class OfflineInstall {
        readonly OfflineLibrary library;
        readonly CancellationToken cancel;
        readonly IProgress<InstallStatus> progress;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly byte[] buffer=new byte[131072];
        internal OfflineInstall(OfflineLibrary library,CancellationToken cancel,IProgress<InstallStatus> progress){
            this.library=library;this.cancel=cancel;this.progress=progress;
        }
        void Report(string text,long done,long total,bool force){
            if(progress!=null&&(force||clock.ElapsedMilliseconds>=150||done==total)){
                progress.Report(new InstallStatus(text,done,total));
                clock.Restart();
            }
        }
        internal static bool Allowed(Uri uri){
            if(uri==null||!uri.IsAbsoluteUri||uri.Scheme!=Uri.UriSchemeHttps||!uri.IsDefaultPort||
                uri.UserInfo.Length!=0||uri.Fragment.Length!=0)return false;
            string host=uri.IdnHost.ToLowerInvariant();
            return host=="github.com"||host=="release-assets.githubusercontent.com"||
                host=="objects.githubusercontent.com"||host=="modelscope.cn"||
                host.EndsWith(".modelscope.cn",StringComparison.Ordinal)||host=="huggingface.co"||
                host.EndsWith(".huggingface.co",StringComparison.Ordinal)||host.EndsWith(".hf.co",StringComparison.Ordinal);
        }
        static void CheckSpace(string folder,long needed){
            var drive=new DriveInfo(Path.GetPathRoot(folder));
            if(drive.IsReady&&drive.AvailableFreeSpace<needed+64000000L)
                throw new IOException("磁盘空间不足。请先在 "+drive.Name+" 盘预留 "+OfflineAsset.Format(needed+64000000L)+"。");
        }
        internal static void CheckRange(HttpStatusCode status,string range,long length,long start,long size){
            if(status==HttpStatusCode.OK){
                if(length>=0&&length!=size)throw new InvalidDataException("文件大小与目录不符。");
                return;
            }
            if(status!=HttpStatusCode.PartialContent||range!="bytes "+start+"-"+(size-1)+"/"+size||
                (length>=0&&length!=size-start))throw new InvalidDataException("下载源返回的续传位置不正确。");
        }
        internal void Copy(Stream input,string path,long start,OfflineAsset asset,string stage){
            using(var file=new FileStream(path,FileMode.OpenOrCreate,FileAccess.Write,FileShare.Read)){
                if(start!=0&&file.Length!=start)throw new IOException("下载文件已变更，请重试。");
                file.SetLength(start);file.Position=start;
                Report(stage,start,asset.Size,true);
                while(start<asset.Size){
                    cancel.ThrowIfCancellationRequested();
                    int len=input.Read(buffer,0,(int)Math.Min(asset.Size-start,buffer.Length));
                    cancel.ThrowIfCancellationRequested();
                    if(len==0)throw new EndOfStreamException("下载中断，已保留进度。");
                    file.Write(buffer,0,len);start+=len;Report(stage,start,asset.Size,false);
                }
                file.Flush(true);
            }
        }
        static HttpWebRequest Request(Uri url){
            if(!Allowed(url))throw new InvalidDataException("下载地址未经确认。");
            var req=(HttpWebRequest)WebRequest.Create(url);
            req.UserAgent="Tuanli/5.0.0";req.AllowAutoRedirect=false;req.Timeout=20000;req.ReadWriteTimeout=35000;
            req.KeepAlive=false;req.UseDefaultCredentials=false;
            req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            return req;
        }
        // Probe is used by the explicit network smoke test, never on startup.
        internal void Fetch(OfflineAsset item,string source,string stage,bool probe){
            string path=library.PartPath(item);
            long start=probe?0:OfflineLibrary.Length(path);
            if(!probe&&start==item.Size)return;
            if(start>item.Size){File.Delete(path);start=0;}
            var uri=new Uri(source);
            for(int redirects=0;redirects<6;redirects++){
                cancel.ThrowIfCancellationRequested();
                var req=Request(uri);
                if(probe)req.AddRange(0,15);
                else if(start>0)req.AddRange(start);
                using(cancel.Register(req.Abort))
                using(var reply=(HttpWebResponse)req.GetResponse()){
                    int code=(int)reply.StatusCode;
                    if(code==301||code==302||code==303||code==307||code==308){
                        Uri next;
                        if(!Uri.TryCreate(uri,reply.Headers["Location"],out next)||!Allowed(next))
                            throw new InvalidDataException("下载源跳转到了未授权的地址。");
                        uri=next;continue;
                    }
                    if(probe){
                        if(code!=206||reply.Headers["Content-Range"]!="bytes 0-15/"+item.Size)
                            throw new InvalidDataException("无法核对分段读取。");
                        using(var reader=new BinaryReader(reply.GetResponseStream())){
                            byte[] header=reader.ReadBytes(16);
                            if(header.Length!=16||(item==OfflineAsset.Engine?(header[0]!=80||header[1]!=75):
                                BitConverter.ToUInt32(header,0)!=0x46554747U))throw new InvalidDataException("文件头不符。");
                        }
                        return;
                    }
                    CheckRange(reply.StatusCode,reply.Headers["Content-Range"],reply.ContentLength,start,item.Size);
                    using(var input=reply.GetResponseStream())Copy(input,path,code==200?0:start,item,stage);
                    return;
                }
            }
            throw new InvalidDataException("下载源跳转次数过多。");
        }
        internal bool Verified(string path,OfflineAsset item){
            if(OfflineLibrary.Length(path)!=item.Size)return false;
            cancel.ThrowIfCancellationRequested();
            using(var file=File.OpenRead(path))
            using(var sha=SHA256.Create()){
                string stage="正在校验"+item.Name;
                Report(stage,0,item.Size,true);
                int len;
                while((len=file.Read(buffer,0,buffer.Length))>0){
                    cancel.ThrowIfCancellationRequested();
                    sha.TransformBlock(buffer,0,len,null,0);
                    Report(stage,file.Position,item.Size,false);
                }
                sha.TransformFinalBlock(new byte[0],0,0);
                return String.Equals(BitConverter.ToString(sha.Hash).Replace("-",""),item.Hash,StringComparison.OrdinalIgnoreCase);
            }
        }
        string Download(OfflineAsset item){
            string path=library.PartPath(item);
            string message=null;
            string[] sources=item.Backup==null?new[]{item.Url,item.Url}:new[]{item.Url,item.Backup};
            for(int n=0;n<sources.Length;n++){
                cancel.ThrowIfCancellationRequested();
                string stage=n==0?"正在下载"+item.Name:item.Backup==null?"正在重试运行库下载":"正在尝试备用下载源";
                Report(stage,OfflineLibrary.Length(path),item.Size,true);
                try{
                    Fetch(item,sources[n],stage,false);
                    if(Verified(path,item))return path;
                    File.Delete(path);
                    message="文件校验未通过，已丢弃异常文件，请重新安装。";
                }catch(Exception e){
                    cancel.ThrowIfCancellationRequested();
                    if(!(e is WebException||e is IOException||e is InvalidDataException))throw;
                    message=BobEngine.ConnectionHint(e)??(item==OfflineAsset.Engine?
                        "运行库下载失败，请检查 GitHub 连接后重试。":"下载未完成，请检查网络和可用空间后继续安装。");
                }
            }
            throw new IOException(message);
        }
        internal static bool RuntimeFile(string name){
            return Regex.IsMatch(name,@"\A(llama-server\.exe|LICENSE-LLVM-OpenMP|(ggml(-base|-cpu-[a-z0-9-]+)?|llama(-common|-server-impl)?|mtmd|libomp)\.dll)\z",
                RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
        }
        void Extract(string archive){
            string stage=library.Managed+".install-"+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(stage);
            try{
                Report("正在安装聊天运行库",0,1,true);
                using(var zip=ZipFile.OpenRead(archive)){
                    long extracted=0;
                    foreach(var entry in zip.Entries){
                        cancel.ThrowIfCancellationRequested();
                        if(!RuntimeFile(entry.FullName))continue;
                        extracted+=entry.Length;
                        if(extracted>128000000L)throw new InvalidDataException("运行库解压大小异常。");
                        entry.ExtractToFile(Path.Combine(stage,entry.FullName),false);
                    }
                }
                if(!OfflineLibrary.EngineReady(stage))
                    throw new InvalidDataException("运行库文件不完整，请重新安装。");
                cancel.ThrowIfCancellationRequested();
                if(Directory.Exists(library.Managed)){
                    if(OfflineLibrary.EngineReady(library.Managed))return;
                    Directory.Move(library.Managed,library.Managed+".old-"+Guid.NewGuid().ToString("N"));
                }
                Directory.Move(stage,library.Managed);
            }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
        }
        long Missing(OfflineAsset item){
            long offset=OfflineLibrary.Length(library.PartPath(item));
            return offset<=item.Size?item.Size-offset:item.Size;
        }
        internal void Install(string id){
            cancel.ThrowIfCancellationRequested();
            var asset=OfflineAsset.Find(id);
            if(asset==null&&(id!=OfflineLibrary.Original||!library.HasOriginal))
                throw new InvalidDataException("找不到原来的离线模型，请选择一个新模型。");
            var target=library.ModelPath(id);
            Directory.CreateDirectory(library.Models);
            bool ready=asset==null||Verified(target,asset);
            long need=ready?0:Missing(asset);
            if(!library.HasEngine)need+=Missing(OfflineAsset.Engine)+128000000L;
            if(need>0)CheckSpace(library.Models,need);
            if(!library.HasEngine){
                var zip=Download(OfflineAsset.Engine);
                Extract(zip);
                File.Delete(zip);
            }
            if(!ready){
                var part=Download(asset);
                cancel.ThrowIfCancellationRequested();
                if(File.Exists(target))File.Replace(part,target,null);else File.Move(part,target);
            }
            cancel.ThrowIfCancellationRequested();
            if(!library.Ready(id))throw new IOException("模型未安装完整，请重新安装。");
            Report("安装完成",1,1,true);
        }
    }
}
