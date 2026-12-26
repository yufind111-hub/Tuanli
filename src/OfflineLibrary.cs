using System;
using System.IO;
using System.Globalization;

namespace Tuanli {
    // All IDs and file names come from this built-in catalog, never from
    // a response header, user-provided path or remote executable manifest.
    internal sealed class OfflineAsset {
        internal readonly string Id,Name,Description,Hash,Url,Backup;
        internal readonly long Size;
        internal OfflineAsset(string id,string name,string description,long size,string hash,string repo,string file){
            Id=id;Name=name;Description=description;Size=size;Hash=hash;
            if(repo==null){Url=file;return;}
            Url="https://modelscope.cn/models/"+repo+"/resolve/master/"+file;
            Backup="https://huggingface.co/"+repo+"/resolve/main/"+file;
        }
        internal static string Format(long bytes){
            return bytes>=1000000000L?(bytes/1e9).ToString("0.00",CultureInfo.InvariantCulture)+" GB":
                (bytes/1e6).ToString(bytes<10000000?"0.0":"0",CultureInfo.InvariantCulture)+" MB";
        }
        internal static readonly OfflineAsset Engine=new OfflineAsset("llama-b13435","聊天运行库","Windows x64 CPU",27614131,
            "370cb8d2d0c1735a5fb83eec6d4a6916f39566b9fbb864baee9f0d409b47189c",null,
            "https://github.com/ggml-org/llama.cpp/releases/download/b13435/llama-b13435-bin-win-cpu-x64.zip");
        internal static readonly OfflineAsset[] Models={
            new OfflineAsset("qwen3-17","通义千问 3 · 1.7B","日常陪聊，速度和表达比较均衡",1834426016L,
                "061b54daade076b5d3362dac252678d17da8c68f07560be70818cace6590cb1a",
                "Qwen/Qwen3-1.7B-GGUF","Qwen3-1.7B-Q8_0.gguf"),
            new OfflineAsset("qwen3-06","通义千问 3 · 0.6B","下载最小，适合简单问候和旧电脑",639446688L,
                "9465e63a22add5354d9bb4b99e90117043c7124007664907259bd16d043bb031",
                "Qwen/Qwen3-0.6B-GGUF","Qwen3-0.6B-Q8_0.gguf"),
            new OfflineAsset("deepseek-r1-15","DeepSeek R1 · 1.5B","Qwen 蒸馏版，适合问答，回复可能稍慢",1117321312L,
                "f3bdf9cf31dee4b57ae4e455a1cb0d01b5c2c1b50d72d3112141c195506c2840",
                "unsloth/DeepSeek-R1-Distill-Qwen-1.5B-GGUF","DeepSeek-R1-Distill-Qwen-1.5B-Q4_K_M.gguf"),
            new OfflineAsset("qwen3-4","通义千问 3 · 4B","适合较复杂的问题，内存和 CPU 占用更高",2497280256L,
                "7485fe6f11af29433bc51cab58009521f205840f5b4ae3a32fa7f92e8534fdf5",
                "Qwen/Qwen3-4B-GGUF","Qwen3-4B-Q4_K_M.gguf")
        };
        internal static OfflineAsset Find(string id){
            return Array.Find(Models,x=>x.Id==id);
        }
    }

    internal sealed class OfflineLibrary {
        internal const string Original="original";
        internal readonly string Legacy,Managed,Models;
        internal OfflineLibrary(string runtime){
            Legacy=Path.GetFullPath(runtime);
            var root=Path.GetDirectoryName(Legacy);
            Managed=Path.Combine(root,OfflineAsset.Engine.Id);
            Models=Path.Combine(root,"models");
        }
        internal static long Length(string path){
            try{var fi=new FileInfo(path);return fi.Exists?fi.Length:0;}
            catch(IOException){return 0;}
            catch(UnauthorizedAccessException){return 0;}
        }
        internal static bool EngineReady(string dir){
            foreach(var name in new[]{"llama-server.exe","llama.dll","ggml.dll","ggml-base.dll","llama-server-impl.dll",
                "llama-common.dll","libomp.dll","mtmd.dll","ggml-cpu-x64.dll"})
                if(Length(Path.Combine(dir,name))==0)return false;
            return true;
        }
        internal string EngineFolder{get{return EngineReady(Managed)?Managed:Legacy;}}
        internal bool HasEngine{get{return EngineReady(EngineFolder);}}
        internal string ModelPath(string id){
            if(id==Original)return Path.Combine(Legacy,"bob.gguf");
            var model=OfflineAsset.Find(id);
            if(model==null)throw new ArgumentException("请从列表选择离线模型。");
            return Path.Combine(Models,model.Id+".gguf");
        }
        internal string PartPath(OfflineAsset item){return Path.Combine(Models,item.Id+".part");}
        internal bool HasOriginal{get{return Length(ModelPath(Original))>0;}}
        internal bool Ready(string id){
            if(!HasEngine)return false;
            if(id==Original)return HasOriginal;
            var model=OfflineAsset.Find(id);
            return model!=null&&Length(ModelPath(id))==model.Size;
        }
        internal string Label(string id){
            if(id!=Original)return OfflineAsset.Find(id).Name;
            long bytes=Length(ModelPath(Original));
            return bytes==1107414400L||bytes==OfflineAsset.Models[0].Size?"通义千问 3 · 1.7B（原有）":"原有模型 · bob.gguf";
        }
    }
}
