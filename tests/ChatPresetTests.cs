using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Tuanli;
// 接口预设既要能存多组，又不能让 6.5.4 及更早的版本读坏存档，
// 所以这里同时验证往返、旧格式、超限和损坏回退四类行为。
class ChatPresetTests {
    static readonly byte[] Purpose=new UTF8Encoding(false,true).GetBytes("Tuanli.ChatProfile.v1");
    static void Check(bool value,string name){Console.WriteLine(name+" "+value);if(!value)throw new Exception(name);}
    static void Throws(Action action,string name){
        try{action();}
        catch(ArgumentException){Console.WriteLine(name+" True");return;}
        throw new Exception("no exception: "+name);
    }
    static void Write(string file,params string[] lines){
        byte[] plain=Encoding.UTF8.GetBytes(String.Join("\n",lines));
        byte[] cipher=ProtectedData.Protect(plain,Purpose,DataProtectionScope.CurrentUser);
        File.WriteAllBytes(file,cipher);
    }
    static ApiPreset Preset(string name,string url,string model,string key){
        return new ApiPreset{Name=name,Url=url,Model=model,Key=key};
    }
    static ChatOptions Base(List<ApiPreset> presets){
        return new ChatOptions{Mode=ChatMode.Compatible,Vt="ws://127.0.0.1:12393/client-ws",
            Url="https://api.minimax.cn/v1",Model="MiniMax-M2",Key="sk-abcd1234",
            LocalId=OfflineLibrary.Original,Presets=presets};
    }
    [STAThread] static int Main(){
        try{return Run();}
        catch(Exception ex){
            Console.WriteLine("EXCEPTION "+ex.GetType().FullName+" :: "+ex.Message);
            return 1;
        }
    }
    static int Run(){
        var folder=Path.Combine(Path.GetTempPath(),"chat-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try{
            var store=new ChatProfile(folder);
            var file=Path.Combine(folder,"chat.dat");
            Console.WriteLine("phase 1 roundtrip");

            // 1. 三组预设存盘再读回，字段要一一对上。
            var presets=new List<ApiPreset>();
            presets.Add(Preset("MiniMax M2","https://api.minimax.cn/v1","MiniMax-M2","sk-aaa111"));
            presets.Add(Preset("本机 Ollama","http://127.0.0.1:11434/v1","qwen3:1.7b",""));
            presets.Add(Preset("SiliconFlow","https://api.siliconflow.cn/v1","deepseek-ai/DeepSeek-V3","sk-bbb222"));
            store.Save(Base(presets));
            bool damaged;
            var back=store.Load(out damaged);
            Check(!damaged&&back.Presets.Count==3,"roundtrip count");
            Check(back.Presets[1].Name=="本机 Ollama"&&back.Presets[1].Key==""&&
                  back.Presets[2].Model=="deepseek-ai/DeepSeek-V3","roundtrip fields");
            Check(back.Url=="https://api.minimax.cn/v1"&&back.Mode==ChatMode.Compatible,"roundtrip head");
            Check(back.Presets[0].ToString().IndexOf("api.minimax.cn",StringComparison.Ordinal)>=0,"list label");

            Console.WriteLine("phase 2 legacy");
            // 2. 6.5.4 写出来的存档没有 p\t 行，读出来应该是空列表而不是 damaged。
            Write(file,"Compatible","ws://127.0.0.1:12393/client-ws","https://api.minimax.cn/v1",
                "MiniMax-M2","sk-abcd1234",OfflineLibrary.Original);
            var legacy=store.Load(out damaged);
            Check(!damaged&&legacy.Presets.Count==0&&legacy.Model=="MiniMax-M2","legacy file");

            Console.WriteLine("phase 3 too many");
            // 3. 上限 16 条，第 17 条要在保存前就被挡下。
            var many=new List<ApiPreset>();
            for(int i=0;i<ChatProfile.MaxPresets+1;i++)
                many.Add(Preset("P"+i,"http://127.0.0.1:11434/v1","qwen3:1.7b",""));
            int total=many.Count;
            Throws(delegate{store.Save(Base(many));},"too many "+total);

            Console.WriteLine("phase 4 tab name");
            // 4. 名称里的制表符会破坏行格式，必须拒绝。
            var bad=new List<ApiPreset>();
            bad.Add(Preset("a\tb","http://127.0.0.1:11434/v1","qwen3:1.7b",""));
            Throws(delegate{store.Save(Base(bad));},"tab name");

            Console.WriteLine("phase 5 damaged");
            // 5. 预设行之后又冒出头部行属于损坏，不能被当成新格式悄悄覆盖。
            Write(file,"Compatible","ws://127.0.0.1:12393/client-ws","https://api.minimax.cn/v1",
                "MiniMax-M2","sk-abcd1234",OfflineLibrary.Original,
                "p\tMiniMax\thttps://api.minimax.cn/v1\tMiniMax-M2\tsk-aaa111",
                "Offline");
            var broken=store.Load(out damaged);
            Check(damaged&&broken.Presets.Count==0,"damaged file");
            Check(File.Exists(file),"damaged kept");

            Console.WriteLine("phase 6 copy");
            // 6. Copy 必须深拷贝，改副本的预设不能影响原件。
            var source=Base(new List<ApiPreset>(presets));
            var clone=source.Copy();
            clone.Presets[0].Name="改过的名字";
            clone.Presets.RemoveAt(2);
            Check(source.Presets.Count==3&&source.Presets[0].Name=="MiniMax M2","deep copy");
            var same=source.Copy();
            Check(source.SameConnection(same),"same connection");
            same.Presets[2].Key="sk-changed";
            Check(!source.SameConnection(same),"preset change detected");

            Console.WriteLine("PASS");
            return 0;
        }finally{
            try{Directory.Delete(folder,true);}catch(Exception){}
        }
    }
}
