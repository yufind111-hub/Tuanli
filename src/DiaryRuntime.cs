using System;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Tuanli {
    internal static class DiaryWriter {
        internal static bool Authorized(CharacterData c,ChatOptions settings){
            return c.Tracking&&c.Diary.WritingScope!=""&&c.Diary.WritingScope==Opening.Scope(c,settings);
        }
        internal static string Request(DiaryPage p){
            return "日期 "+p.Day+"。心情 "+p.Mood+"。已经写好的经历："+p.Lead()+"。"+
                "只续写两句第一人称感想，全部用中文，不夹杂英文，约40到70字。第一句以「我觉得」开头，说自己的心情；第二句以「我想」开头，写一个具体的小愿望。"+
                "只输出这两句。不要复述经历，不写动作、场景、时间地点、天气、他人感受、对话或结果，不要求对方来陪你。";
        }
        internal static bool Reflection(string s){
            return s!=null&&s.Length>=8&&s.Length<=260&&s.StartsWith("我")&&s.Contains("我想")&&
                !Regex.IsMatch(s,@"[\x00-\x08\x0b\x0c\x0e-\x1f]|https?://|<think>|\d{7,}|你说|你觉得|我摸|摸了|摸你|摸摸|窗边|窗外|阳光|下雨|天气|公园|街上|已经去|我们去了|[“”]");
        }
        internal static async Task<string> Generate(CharacterData c,ChatOptions settings,DiaryPage p,OfflineLibrary library,CancellationToken token){
            token.ThrowIfCancellationRequested();
            if(!Authorized(c,settings)||p.Bits==0)throw new InvalidOperationException("未启用日记模型。");
            var route=c.Effective(settings);
            var style=new CharacterData{Name=c.Name,Forbidden=c.Forbidden,Remember=false};
            using(var model=new BobEngine(library,route.LocalId){Persona=style}){
                model.DiaryInstructions="你是桌面伙伴「"+c.Name+"」，在写自己的日记。性格："+c.Traits+"。语气："+c.Tone+
                    "。遵循表达习惯："+c.Rules+"。不要写这些词："+c.Forbidden+"。仅依据提供的当天事实。";
                string s=(await model.ReplyAsync(route,Request(p),token).ConfigureAwait(false)).Trim();
                token.ThrowIfCancellationRequested();
                if(!Reflection(s))throw new InvalidDataException();
                return style.Style(p.Lead()+"\r\n\r\n"+s);
            }
        }
        // Reserve a request and a readable entry atomically, before network I/O.
        internal static DiaryPage Prepare(Character owner,DateTime now,ChatOptions settings,bool canWrite){
            var c=owner.Data;
            if(owner.Unreadable||!c.Tracking)return null;
            var page=c.Diary.Due(now);
            if(page==null)return null;
            string day=CharacterMemory.Day(now);
            bool generate=canWrite&&String.CompareOrdinal(c.Diary.Attempt,day)<0&&Authorized(c,settings);
            var draft=c.Copy();var entry=draft.Diary.On(page.Day);
            entry.Text=DiaryBook.Local(draft,entry);entry.Origin="本机整理";
            if(generate)draft.Diary.Attempt=day;
            if(!owner.TryUpdate(draft))return null;
            return generate?entry.Copy():null;
        }
        internal static bool Finish(Character owner,ChatOptions settings,DiaryPage submitted,string text){
            if(!Authorized(owner.Data,settings)||String.IsNullOrWhiteSpace(text))return false;
            var next=owner.Data.Copy();var row=next.Diary.On(submitted.Day);
            if(row==null||row.Text!=submitted.Text||row.Origin!="本机整理")return false;
            row.Text=text;row.Origin=settings.Mode==ChatMode.Offline?"离线模型":"兼容接口";
            return owner.TryUpdate(next);
        }
    }
    internal sealed partial class Pet {
        CancellationTokenSource writing;
        double diaryCheck;
        void CancelWriting(){
            var job=writing;writing=null;
            if(job!=null)job.Cancel();
        }
        OfflineLibrary DiaryLibrary(){
            return new OfflineLibrary(Path.Combine(config.AiFolder,"engines","4.0.0","ai","runtime"));
        }
        void DiaryTick(DateTime now){
            if(ending||writing!=null||brain.Time<diaryCheck||role==null)return;
            diaryCheck=brain.Time+30;
            var c=role.Data;
            if(role.Unreadable||!c.Tracking||c.Diary.Due(now)==null)return;
            try{
                bool model=!damagedChatProfile&&DiaryWriter.Authorized(c,options);
                if(model&&(pendingOpening!=null||Chatting&&(!chat.Enabled||conversation.BusyForDiary)))return;
                // An active local server owns the model. Wait for the chat window
                // to release it instead of loading a second copy in the background.
                if(model&&Chatting&&options.Mode==ChatMode.Offline&&conversation.LocalModelLoaded)return;
                var library=DiaryLibrary();
                if(model&&options.Mode==ChatMode.Offline&&!library.Ready(c.Effective(options).LocalId))model=false;
                var entry=DiaryWriter.Prepare(role,now,options,model);
                if(entry!=null)WriteDay(role,entry,options.Copy(),library);
            }catch(Exception){diaryCheck=brain.Time+300;}
        }
        async void WriteDay(Character owner,DiaryPage page,ChatOptions service,OfflineLibrary library){
            var job=writing=new CancellationTokenSource();
            try{
                job.CancelAfter(TimeSpan.FromSeconds(service.Mode==ChatMode.Offline?85:35));
                string text=await DiaryWriter.Generate(owner.Data.Copy(),service,page,library,job.Token);
                if(job==writing&&!job.IsCancellationRequested&&!ending&&role==owner&&service.SameConnection(options))
                    DiaryWriter.Finish(owner,options,page,text);
            }catch(Exception){/* Retain the local version. No automatic retry. */}
            finally{if(writing==job)writing=null;job.Dispose();}
        }
        bool usingDiary;
        void EditDiary(){
            if(ending||usingDiary||paused||role==null)return;
            if(role.Unreadable){Notice("暂时无法读取角色存档，原文件已保留。");return;}
            CancelWriting();CancelOpening();brain.EndActivity();
            paused=usingDiary=true;ApplySync();
            if(Chatting)conversation.Stop();
            try{
                var owner=role;var next=role.Data.Copy();
                using(var dialog=new CharacterEditor.DiaryStudio(next,options,DiaryLibrary(),false){Icon=badge,TopMost=TopMost}){
                    dialog.Persist=()=>role==owner&&owner.TryUpdate(next);
                    if(dialog.ShowDialog(hub!=null&&!hub.IsDisposed?(Form)hub:this)==DialogResult.OK&&!ending){
                        if(Chatting)conversation.Reload();
                        diaryCheck=0;
                    }
                }
            }finally{
                paused=usingDiary=false;
                if(!ending){previous=Cursor.Position;previousButtons=MouseButtons;ApplySync();Active();}
            }
        }
    }
}
