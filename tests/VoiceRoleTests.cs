using System;
using System.IO;
using System.Text;
using Tuanli;

// 验证「每个角色记住自己的语音路线」：本地 / 云端 / 火山可以同时存在，
// 切换角色时只换声线，不动其他角色的绑定，也不需要重启。
internal class VoiceRoleTests {
    static void Check(bool ok,string name){Console.WriteLine(name+" "+ok);if(!ok)throw new Exception(name);}
    [STAThread] static int Main(){
        try{
            string dir=Directory.CreateDirectory("build/voicerole-"+Guid.NewGuid().ToString("N")).FullName;
            var store=new VoiceProfile(dir);
            bool damaged;
            var cfg=store.Load(out damaged);
            Check(!damaged&&!store.Exists,"fresh profile");

            // 团栗用本地 174 音色，大肥鱼用火山复刻，豆包用兼容 OpenAI 的接口：三条路同时在。
            cfg.Role("cat").Provider=0;
            cfg.Offline.Roles["cat"]=new LocalTone{Id=123,Speed=95};
            cfg.SetRead("cat",true);

            cfg.Volc.Key="unit-key";
            cfg.Volc.Voices.Add(new Replica{Id="S_1",Name="潮汐",Version=2});
            cfg.Volc.Bind("whale","S_1");
            cfg.Role("whale").Provider=3;
            cfg.SetRead("whale",true);

            cfg.Custom.Url="https://example.invalid/v1";cfg.Custom.Model="unit-model";cfg.Custom.Key="unit-key";
            var bee=cfg.Role("bee");bee.Provider=2;bee.Speaker="bee-voice";
            cfg.SetRead("bee",true);

            Check(cfg.ProviderFor("cat")==0&&cfg.ProviderFor("whale")==3&&cfg.ProviderFor("bee")==2,"route per role");
            Check(cfg.CloudFor("whale")&&cfg.CloudFor("bee")&&!cfg.CloudFor("cat"),"cloud flag per role");
            Check(cfg.ProviderFor("bob")==0,"unbound role follows default");
            Check(cfg.ReadFor("cat")&&cfg.ReadFor("whale")&&cfg.ReadFor("bee"),"read per role");
            Check(cfg.Offline.For("cat").Id==123&&cfg.Offline.For("cat").Speed==95,"local tone per role");
            Check(cfg.Volc.Bound("whale").Id=="S_1"&&cfg.Volc.Bound("cat")==null,"replica per role");
            Check(cfg.SelectedFor("cat")==null,"local route has no cloud service");
            Check(cfg.SelectedFor("bee").Speaker=="bee-voice","cloud speaker per role");
            Check(cfg.SelectedFor("bob")==null,"unbound role stays local");
            Check(cfg.Custom.Speaker=="","global speaker untouched");
            cfg.Validate();

            store.Save(cfg);
            var back=store.Load(out damaged);
            Check(!damaged&&store.Exists,"reload");
            Check(back.ProviderFor("cat")==0&&back.ProviderFor("whale")==3&&back.ProviderFor("bee")==2,"saved routes");
            Check(back.ReadFor("cat")&&back.ReadFor("whale")&&back.ReadFor("bee"),"saved read flags");
            Check(back.Offline.For("cat").Id==123&&back.Volc.Bound("whale").Id=="S_1"&&back.SelectedFor("bee").Speaker=="bee-voice","saved details");

            // 切换角色只影响自己的开关：关掉团栗的朗读，鲸和豆包不受影响。
            back.SetRead("cat",false);
            Check(!back.ReadFor("cat")&&back.ReadFor("whale")&&back.ReadFor("bee"),"mute one role");

            var copy=cfg.Copy();
            copy.Role("cat").Provider=1;
            copy.Offline.Roles["cat"].Id=5;
            Check(cfg.ProviderFor("cat")==0&&cfg.Offline.For("cat").Id==123,"copy isolation");

            var plain=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<VoiceConfig>("{\"Provider\":2,\"ReadReplies\":true}");
            plain.Validate();
            Check(plain.ProviderFor("bob")==2&&plain.ReadFor("bob")&&plain.RoleOf("bob")==null,"old profile migrates by falling back");

            Console.WriteLine("VoiceRole OK: per-role route, tone, replica, speaker, read flag, persistence, mute isolation and old profile fallback");
            return 0;
        }catch(Exception ex){
            Console.WriteLine("Error "+ex.GetType().Name+" "+ex.Message);
            return 1;
        }
    }
}
