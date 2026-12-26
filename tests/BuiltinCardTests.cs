using System;
using System.IO;
using System.Linq;
using Tuanli;
class BuiltinCardTests {
    static readonly string[] ids={"bee","bob","square"}, names={"豆包","鲍勃","海绵宝宝"};
    static void Check(bool ok){if(!ok)throw new Exception("Card verification failed");}
    static int Main(string[] args){try{return Run(args);}catch(Exception ex){Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message);return 1;}}
    static int Run(string[] args){
        bool local=args.Length==1&&args[0]=="--apply-local";
        string home=local?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tuanli"):
            Path.Combine(Path.GetTempPath(),"TuanliCardTest-"+Guid.NewGuid().ToString("N"));
        var roles=new Character[3];
        for(int i=0;i<3;i++){
            string id=ids[i],name=names[i];
            Console.WriteLine(id);var c=CharacterData.Default(id,name);Character.Validate(c);
            Check(c.Name==name&&c.CardText().Length==13&&c.CardText().All(s=>s.Length>0));
            if(local){
                var source=PersonaImport.Load(Path.Combine(@"F:\Downloads",name+".json")).Card;
                Check(source.CardText().SequenceEqual(c.CardText()));
            }else{
                var test=new Character(home,id,name);
                Check(test.Data.CardText().SequenceEqual(c.CardText()));
                var old=CharacterData.OriginalDefault(id,name);
                old.Address="friend";test.Save(old);
                var upgraded=new Character(home,id,name);
                Check(!upgraded.Unreadable&&upgraded.Data.Address=="friend"&&upgraded.Data.CardText().SequenceEqual(c.CardText()));
                old.Tone="custom";test.Save(old);
                Check(new Character(home,id,name).Data.Tone=="custom");
            }
            var role=roles[i]=new Character(home,id,name);
            Check(!role.Unreadable);
            if(!role.Data.CardText().SequenceEqual(c.CardText())){
                role.Data.KeepProfile(CharacterShare.Snapshot(role.Data));
                role.Data.ApplyCardText(c);
            }
            Character.Validate(role.Data);
        }
        for(int i=0;i<3;i++){
            var role=roles[i];
            role.Save(role.Data);
            var read=new Character(home,ids[i],names[i]);
            Check(!read.Unreadable&&read.Data.CardText().SequenceEqual(role.Defaults.CardText()));
            Check(read.Data.Prompt(new ChatOptions(),"",DateTime.Now).Contains(read.Data.Rules));
            Console.WriteLine(ids[i]+" verified 13 fields and chat rules");
        }
        return 0;
    }
}
