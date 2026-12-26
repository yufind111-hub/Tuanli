using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Tuanli {
    internal static class CharacterShare {
        // Both directions are an explicit allow-list. Never serialize a CharacterData or a session.
        public sealed class Profile {
            public string Format="Tuanli/1",Name="",Identity="",Traits="",Tone="",Interests="",Phrase="",Example="",Welcome="";
            public string Values="",Likes="",Relation="",Rules="",Forbidden="";
            public int Length=0,Frequency=2;
            public bool UseClock=true,LinkMotion=true,Feel=true,Actions=true;
            public Routine[] Clock=null;
            public string[] Responses=CharacterData.StandardResponses();
            public int FeelingMinutes=45,NicknameBond=100;
            public int VoiceStyle=0;
            public string[] CueLines=Persona.BlankLines();
            public int[] CueFaces=new int[(int)Cue.None];
            public int[] CueMoves=new int[(int)Cue.None];
            internal void Apply(CharacterData c){
                Persona.Check(VoiceStyle,CueLines,CueMoves,CueFaces);
                if(Clock==null||Clock.Length!=7||Clock.Any(x=>x==null)||Responses==null)
                    throw new InvalidDataException("性格卡的作息或情绪规则不完整。");
                c.CueFaces=(int[])CueFaces.Clone();c.VoiceStyle=VoiceStyle;c.CueMoves=(int[])CueMoves.Clone();c.CueLines=(string[])CueLines.Clone();
                if(Format!="Tuanli/1")throw new InvalidDataException("不支持此角色格式。");
                c.Name=Name;c.Identity=Identity;c.Traits=Traits;c.Tone=Tone;c.Interests=Interests;
                c.Phrase=Phrase;c.Example=Example;c.Welcome=Welcome;c.Values=Values;c.Likes=Likes;
                c.Relation=Relation;c.Rules=Rules;c.Forbidden=Forbidden;c.Length=Length;c.Frequency=Frequency;
                c.UseClock=UseClock;c.LinkMotion=LinkMotion;c.Feel=Feel;c.Actions=Actions;c.Clock=Clock.Select(x=>x.Copy()).ToArray();
                c.Responses=(string[])Responses.Clone();c.FeelingMinutes=FeelingMinutes;c.NicknameBond=NicknameBond;
                Character.Validate(c);
            }
        }
        internal static Profile Snapshot(CharacterData c){
            return new Profile{CueFaces=(int[])c.CueFaces.Clone(),VoiceStyle=c.VoiceStyle,CueLines=(string[])c.CueLines.Clone(),CueMoves=(int[])c.CueMoves.Clone(),Name=c.Name,Identity=c.Identity,Traits=c.Traits,Tone=c.Tone,Interests=c.Interests,
                Phrase=c.Phrase,Example=c.Example,Welcome=c.Welcome,Values=c.Values,Likes=c.Likes,Relation=c.Relation,
                Rules=c.Rules,Forbidden=c.Forbidden,Length=c.Length,Frequency=c.Frequency,UseClock=c.UseClock,
                LinkMotion=c.LinkMotion,Feel=c.Feel,Actions=c.Actions,Clock=c.Clock.Select(x=>x.Copy()).ToArray(),
                Responses=(string[])c.Responses.Clone(),FeelingMinutes=c.FeelingMinutes,NicknameBond=c.NicknameBond};
        }
        internal static void Export(string file,CharacterData c,PosePack skin,Bitmap picture=null){
            Character.Validate(c);
            var p=Snapshot(c);
            var json=new JavaScriptSerializer();
            string temp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)),Guid.NewGuid().ToString("N")+".zip");
            try{
                if(skin!=null)skin.SaveSnapshot(temp);
                using(var zip=ZipFile.Open(temp,skin==null?ZipArchiveMode.Create:ZipArchiveMode.Update)){
                    if(skin==null&&picture!=null){
                        using(var ms=new MemoryStream()){
                            picture.Save(ms,ImageFormat.Png);
                            using(var stream=zip.CreateEntry("idle.png").Open())ms.WriteTo(stream);
                        }
                        using(var w=new StreamWriter(zip.CreateEntry("pack.json").Open(),new UTF8Encoding(false)))w.Write(json.Serialize(new{name=c.Name,body="full"}));
                    }
                    using(var w=new StreamWriter(zip.CreateEntry("character.json").Open(),new UTF8Encoding(false)))w.Write(json.Serialize(p));
                }
                Import(temp);
                if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        internal static CharacterData Import(string file){
            if(new FileInfo(file).Length>96*1024*1024)throw new InvalidDataException("文件超过 96 MB。");
            using(var zip=ZipFile.OpenRead(file)){
                if(zip.Entries.Count>96||zip.Entries.Count(e=>e.FullName=="character.json")!=1)
                    throw new InvalidDataException("未找到唯一的 character.json，请选择团栗分享的角色包。");
                var entry=zip.GetEntry("character.json");
                if(entry.Length>32768)throw new InvalidDataException("人设文件过大。");
                using(var input=entry.Open()){
                    var bytes=new byte[checked((int)entry.Length)];int at=0;
                    while(at<bytes.Length){
                        int n=input.Read(bytes,at,bytes.Length-at);if(n<=0)throw new InvalidDataException("文件不完整。");
                        at+=n;
                    }
                    if(input.ReadByte()!=-1)throw new InvalidDataException("文件长度不符。");
                    var p=new JavaScriptSerializer{RecursionLimit=8,MaxJsonLength=32768}.Deserialize<Profile>(new UTF8Encoding(false,true).GetString(bytes));
                    var c=new CharacterData();p.Apply(c);return c;
                }
            }
        }
    }
    internal sealed partial class CharacterEditor {
        readonly PosePack currentSkin;
        readonly Bitmap currentPicture;
        void BuildShare(){
            var p=pages[7];BuildShelf(p);
            bool media=currentSkin!=null||currentPicture!=null;
            LabelAt(p,"导出当前草稿",0,342,512,30,11,Ink,true);
            var include=Check(p,"include",media?"同时导出自定义形象与可用动作":"内置形象随团栗提供，导出时只包含人设",false,379);
            include.Enabled=media;include.Width=333;
            LabelAt(p,"ZIP 是明文，仅导出当前草稿。记忆、收藏、称呼和服务设置留在本机。",0,428,512,42,9,Muted);
            ButtonAt(p,"export","导出角色 ZIP",354,374,158,39,Teal,Color.White,()=>{
                ReadProfile();
                using(var dlg=new SaveFileDialog{FileName="团栗-角色包.zip",DefaultExt="zip",Filter="团栗角色包|*.zip",RestoreDirectory=true}){
                    if(dlg.ShowDialog(this)!=DialogResult.OK)return;
                    try{
                        CharacterShare.Export(dlg.FileName,draft,include.Checked?currentSkin:null,include.Checked?currentPicture:null);
                        Message("已导出角色包。",false);
                    }catch(InvalidDataException e){Message(e.Message,true);}
                    catch(Exception){Message("导出失败，请换个文件名或目录。",true);}
                }
            });
        }
    }
}
