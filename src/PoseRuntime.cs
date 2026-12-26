using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows.Forms;

namespace Tuanli {
    // Store only validated image data. A failed import or write never changes
    // the selected appearance, the active pet's original picture or its growth.
    internal sealed class PoseStorage {
        readonly string folder;
        string Current {get{return Path.Combine(folder,"current.txt");}}
        internal string FileName {get;private set;}
        internal string Mode {get;private set;}
        internal bool Enabled {get;private set;}
        internal PoseStorage(string home){
            folder=Path.Combine(home,"Poses");
            Mode="auto";
        }
        // Identify the installed PNG, not the on-screen bitmap. Converting a
        // translucent image to premultiplied alpha can change its decoded pixels.
        static string Identity(string archive,string name){
            using(var zip=ZipFile.OpenRead(archive)){
                var idle=zip.GetEntry("idle.png");
                if(idle==null||idle.Length>24*1024*1024)return null;
                using(var input=idle.Open())
                using(var data=new MemoryStream()){
                    var title=Encoding.UTF8.GetBytes(name);
                    data.Write(title,0,title.Length);input.CopyTo(data);
                    return Character.Hash(data.ToArray());
                }
            }
        }
        // Keep the original four-line selection record and idle PNG intact.
        static string ReadRig(string path){
            using(var zip=ZipFile.OpenRead(path)){
                var entry=zip.GetEntry("skeleton.rig.json");
                if(entry==null||entry.Length>8192)return null;
                using(var reader=new StreamReader(entry.Open(),Encoding.UTF8))return reader.ReadToEnd();
            }
        }
        static void WriteRig(string path,string data){
            using(var zip=ZipFile.Open(path,ZipArchiveMode.Update)){
                var entry=zip.GetEntry("skeleton.rig.json");
                if(entry!=null)entry.Delete();
                if(data!=null)using(var writer=new StreamWriter(zip.CreateEntry("skeleton.rig.json").Open(),new UTF8Encoding(false)))writer.Write(data);
            }
        }
        internal PosePack Load(){
            if(!File.Exists(Current))return null;
            var lines=File.ReadAllLines(Current,Encoding.UTF8);
            if(lines.Length!=4||!(lines[0]=="custom-a.zip"||lines[0]=="custom-b.zip"||lines[0]=="example.zip"))
                throw new InvalidDataException("形象选择记录不完整。");
            FileName=lines[0];Mode=lines[1];Enabled=lines[2]=="on";
            var pack=PosePack.Load(Path.Combine(folder,FileName));
            pack.CharacterKey=Identity(Path.Combine(folder,FileName),pack.Name);
            if(!PoseRenderer.Supported(pack,Mode)||Array.IndexOf(PoseRenderer.Modes,Mode)<0)Mode="auto";
            pack.Half=lines[3]=="half";
            if(pack.Half||ReadRig(Path.Combine(folder,FileName))==null){
                if(pack.Skeleton!=null)pack.Skeleton.Dispose();
                pack.Skeleton=null;
            }
            return pack;
        }
        static void Replace(string temp,string path){
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }
        internal void Save(PosePack pack,string mode,bool half,bool enabled,bool copy){
            Directory.CreateDirectory(folder);
            string next=FileName;
            string rig=half||pack.Skeleton==null?null:pack.Skeleton.Encode();
            bool fresh=copy||next==null;
            if(fresh||ReadRig(Path.Combine(folder,next))!=rig){
                next=next=="custom-a.zip"?"custom-b.zip":"custom-a.zip";
                string draft=Path.Combine(folder,Guid.NewGuid().ToString("N")+".zip");
                if(fresh)pack.SaveSnapshot(draft);
                else File.Copy(Path.Combine(folder,FileName),draft);
                WriteRig(draft,rig);
                pack.CharacterKey=Identity(draft,pack.Name);
                Replace(draft,Path.Combine(folder,next));
            }
            string tmp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
            File.WriteAllLines(tmp,new[]{next,mode,enabled?"on":"off",half?"half":"full"},new UTF8Encoding(false));
            Replace(tmp,Current);
            Mode=mode;FileName=next;Enabled=enabled;
        }
    }

    internal sealed partial class Pet {
        PosePack loadedSkin;
        PoseStorage skins;
        bool editingSkin;
        void LoadSkin(){
            skins=new PoseStorage(config.AiFolder);
            try{
                loadedSkin=skins.Load();
                if(skins.Enabled){brain.Skin=loadedSkin;brain.SkinPose=skins.Mode;}
            }catch(Exception){Notice("未能读取动作包，已显示原伙伴。可以在「形象与动作」中重新导入。");}
        }
        void HideSkin(){
            if(brain.Skin==null)return;
            try{skins.Save(loadedSkin,brain.SkinPose,loadedSkin.Half,false,false);}
            catch(IOException){Notice("下次启动可能会重新显示自定义形象。");}
            catch(UnauthorizedAccessException){Notice("无法保存形象设置。");}
            brain.StopSeaPointer();brain.Skin=null;brain.SkinPose="auto";brain.SkinFrame="idle";
            Active();
        }
        internal void ApplySkin(string path,string mode,bool half,string rigData=""){
            PosePack next=path==null?loadedSkin:PosePack.Load(path);
            if(next==null)throw new InvalidDataException("请选择图片或动作包。");
            var previous=loadedSkin;
            var oldRig=next.Skeleton;
            // No override keeps the supplied skeleton. The editor sends null for an explicit disable.
            if(rigData==""&&oldRig!=null)rigData=oldRig.Encode();
            next.Skeleton=half?null:Rig.Decode(rigData);
            try{
                if(!PoseRenderer.Supported(next,mode)||Array.IndexOf(PoseRenderer.Modes,mode)<0)
                    throw new InvalidDataException("动作包中没有这个姿势。");
                skins.Save(next,mode,half,true,next!=previous);
            }catch{if(next.Skeleton!=null)next.Skeleton.Dispose();next.Skeleton=oldRig;if(next!=previous)next.Dispose();throw;}
            if(oldRig!=null)oldRig.Dispose();
            bool reopen=Chatting;CloseChat();AtDesk(true);
            next.Half=half;
            brain.StopSeaPointer();
            loadedSkin=brain.Skin=next;
            ChooseCharacter();
            brain.SkinPose=mode;brain.SkinSince=brain.Time;brain.WorkPosture="auto";
            if(previous!=null&&previous!=next)previous.Dispose();
            if(brain.Playing)brain.Play(false);
            if(brain.Sleeping)brain.Wake();
            Reveal();Active();DrawFrame();
            if(reopen)OpenChat();
        }
        string walkRole;
        void LoadWalkMovie(){
            if(walkRole==role.Id)return;
            walkRole=role.Id;brain.SetMovie(null);
            try{brain.SetMovie(VideoWalk.Load(config.AiFolder,role.Id));}
            catch(Exception){Notice("未能读取视频动作，已使用原来的步态。");}
        }
        bool EditWalkMovie(Form parent){
            using(var dialog=new WalkStudio(config.AiFolder,role.Id,role.Data.Name,Book.Roam){TopMost=true,Icon=badge}){
                if(dialog.ShowDialog(parent)!=DialogResult.OK)return false;
                brain.SetMovie(dialog.TakeResult());
                if(brain.WalkMovie!=null&&dialog.StartRoam&&!Book.Roam)Command("roam",0);
                else{Active();DrawFrame();}
                return true;
            }
        }
        void EditSkin(){
            if(editingSkin||ending)return;
            editingSkin=true;
            bool before=paused;paused=true;ApplySync();AtDesk(true);
            try{
                using(var editor=new PoseStudio(loadedSkin,skins.Mode,OpenPoseGuide,EditWalkMovie,OpenWorkshop,EditActions){TopMost=true,Icon=badge}){
                    if(editor.ShowDialog()!=DialogResult.OK||ending)return;
                    if(editor.Restore){
                        bool reopen=Chatting;CloseChat();HideSkin();ChooseCharacter();
                        if(reopen)OpenChat();
                    }
                    else ApplySkin(editor.SelectedPath,editor.SelectedPose,editor.SelectedHalf,editor.RigData);
                }
            }catch(Exception e){Notice("暂未更改形象。"+e.Message);}
            finally{
                editingSkin=false;paused=before;previous=Cursor.Position;previousButtons=MouseButtons;
                if(!ending){ApplySync();lastInput=brain.Time;Active();}
            }
        }
        internal static string WritePoseGuide(string root){
            string dir=Path.Combine(root,"Help");
            Directory.CreateDirectory(dir);
            byte[] bytes;
            using(var source=typeof(Pet).Assembly.GetManifestResourceStream("PoseGuide.html"))
            using(var copy=new MemoryStream()){
                if(source==null)throw new FileNotFoundException("未找到 AI 提示词工作台。");
                source.CopyTo(copy);bytes=copy.ToArray();
            }
            var file=Path.Combine(dir,"团栗-角色动作提示词.html");
            if(File.Exists(file)){
                if(new FileInfo(file).Length==bytes.Length&&System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(file),bytes))return file;
                file=Path.Combine(dir,"团栗-角色动作提示词-"+Guid.NewGuid().ToString("N")+".html");
            }
            using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))output.Write(bytes,0,bytes.Length);
            return file;
        }
        internal static string WriteWorkshop(string root){
            string dir=Path.Combine(root,"Help");
            Directory.CreateDirectory(dir);
            string file=Path.Combine(dir,"团栗-侧身模板-6.4.0.html");
            string html=new WalkWorkshop().Generate();
            if(File.Exists(file)){
                if(new FileInfo(file).Length<4000000&&File.ReadAllText(file)==html)return file;
                file=Path.Combine(dir,"团栗-侧身模板-"+Guid.NewGuid().ToString("N")+".html");
            }
            using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=new StreamWriter(output,new UTF8Encoding(false)))writer.Write(html);
            return file;
        }
        void OpenWorkshop(){
            Process.Start(new ProcessStartInfo(WriteWorkshop(config.AiFolder)){UseShellExecute=true});
        }
        void OpenPoseGuide(){
            Process.Start(new ProcessStartInfo(WritePoseGuide(config.AiFolder)){UseShellExecute=true});
        }
    }
}
