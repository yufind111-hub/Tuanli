using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Tuanli;

internal static class ChatProfileTests {
    static void Check(bool ok,string name){
        if(!ok)throw new Exception("Chat profile failed: "+name);
        Console.WriteLine("Chat profile OK "+name);
    }

    static ChatOptions Sample(){
        return new ChatOptions{
            Mode=ChatMode.Compatible,Vt="ws://localhost:12394/client-ws",
            Url="https://example.invalid/custom-service/v1",Model="测试模型-411",
            Key="synthetic-only-411.abc+/=",Speak=true
        };
    }

    static void Reject(ChatProfile store,Action<ChatOptions> change){
        var value=Sample();
        change(value);
        try{store.Save(value);}
        catch(ArgumentException ex){
            if(!ex.Message.Contains(Sample().Key))return;
        }
        throw new Exception("Invalid profile accepted or field included in error");
    }

    static void Damaged(ChatProfile store,string file,byte[] bytes,string label){
        File.WriteAllBytes(file,bytes);
        bool damaged;
        var value=store.Load(out damaged);
        Check(damaged&&value.SameConnection(new ChatOptions())&&
            bytes.SequenceEqual(File.ReadAllBytes(file)),label);
    }

    static void Run(string folder,Guid nonce){
        var store=new ChatProfile(folder);
        string file=Path.Combine(folder,"chat.dat");
        bool damaged;
        Check(store.Load(out damaged).SameConnection(new ChatOptions())&&!damaged&&
            !Directory.Exists(folder),"first launch does not write");
        var sample=Sample();
        store.Save(sample);
        byte[] first=File.ReadAllBytes(file);
        foreach(var field in new[]{sample.Model,sample.Url,sample.Vt,sample.Key}){
            if(Encoding.UTF8.GetString(first).Contains(field)||Encoding.Unicode.GetString(first).Contains(field))
                throw new Exception("Unprotected profile field");
        }
        Check(Directory.GetFiles(folder).Length==1,"single encrypted file");
        var start=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,nonce.ToString("N")){
            UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
        using(var child=Process.Start(start))
            Check(child.WaitForExit(15000)&&child.ExitCode==0,"fresh process restores connection without voice");

        Reject(store,x=>x.Mode=(ChatMode)99);
        Reject(store,x=>x.Vt="ws://example.invalid:12393/client-ws");
        Reject(store,x=>x.Vt="ws://localhost:65536/client-ws");
        Reject(store,x=>x.Url="http://example.invalid/v1");
        Reject(store,x=>x.Url+="?key="+x.Key);
        Reject(store,x=>x.Model=" ");
        Reject(store,x=>x.Model+="\n");
        Reject(store,x=>x.Key+="\r\nX-Example: user");
        Reject(store,x=>x.Key=new string('k',1025));
        Check(first.SequenceEqual(File.ReadAllBytes(file)),"validation preserves previous configuration");

        sample.Key="replacement-test-value";
        sample.Model="revision-v2";
        bool blocked=false;
        using(File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
            try{store.Save(sample);}
            catch(IOException){blocked=true;}
            catch(UnauthorizedAccessException){blocked=true;}
        }
        Check(blocked&&first.SequenceEqual(File.ReadAllBytes(file))&&Directory.GetFiles(folder).Length==1,
            "failed replace preserves previous file and removes draft");
        store.Save(sample);
        Check(store.Load(out damaged).SameConnection(sample)&&!damaged,"persist changes");
        sample.Mode=ChatMode.Offline;
        store.Save(sample);
        Check(store.Load(out damaged).SameConnection(sample)&&!damaged,"offline mode retains provider");
        sample.Key="";
        sample.Mode=ChatMode.Compatible;
        store.Save(sample);
        Check(store.Load(out damaged).SameConnection(sample)&&!damaged,"blank key replaces old key");

        first[first.Length/2]^=1;
        Damaged(store,file,first,"modified ciphertext");
        Damaged(store,file,new byte[0],"empty file");
        Damaged(store,file,new byte[65537],"oversize file");
        var bad=Encoding.UTF8.GetBytes("Compatible\n"+sample.Vt+"\nhttp://example.invalid\nsample\nplaceholder");
        Damaged(store,file,ProtectedData.Protect(bad,Encoding.UTF8.GetBytes("Tuanli.ChatProfile.v1"),
            DataProtectionScope.CurrentUser),"validate after decrypt");
        sample.Mode=ChatMode.VTuber;
        store.Save(sample);
        Check(store.Load(out damaged).SameConnection(sample)&&!damaged,"recover after explicit edit");
    }

    static int Main(string[] args){
        Guid nonce=args.Length==0?Guid.NewGuid():Guid.ParseExact(args[0],"N");
        string folder=Path.GetFullPath(Path.Combine("build","chat-profile-"+nonce.ToString("N")));
        if(args.Length>0){
            bool damaged;
            var value=new ChatProfile(folder).Load(out damaged);
            return value.SameConnection(Sample())&&!value.Speak&&!damaged?0:1;
        }
        try{Run(folder,nonce);return 0;}
        catch(Exception ex){Console.WriteLine(ex.Message);return 1;}
        finally{
            if(Directory.Exists(folder)){
                File.Delete(Path.Combine(folder,"chat.dat"));
                Directory.Delete(folder);
            }
        }
    }
}
