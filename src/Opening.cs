using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Tuanli {
    // Only the already-scoped context of completed model exchanges can seed
    // an opening. Never reconstruct it from the transcript, drafts or notes.
    internal static class Opening {
        internal static string Scope(CharacterData actor,ChatOptions service){
            if(service==null||service.Mode==ChatMode.VTuber)return "";
            var check=new ChatRecord();
            check.Bind(actor.Effective(service),actor);
            return check.Scope;
        }
        internal static bool Allowed(CharacterData c,ChatOptions service,DateTime now){
            return c.OpeningScope!=""&&c.DesktopReplies&&c.Interval>0&&!c.Silent(now)&&now.Hour>=8&&now.Hour<22&&
                c.OpeningScope==Scope(c,service)&&c.LastOpening<=now.Ticks&&CharacterData.MinutesSince(now,c.LastOpening)>=30&&
                (c.OpeningDay!=CharacterMemory.Day(now)||c.OpeningsUsed<c.OpeningLimit);
        }
        internal static ChatRecord Context(CharacterData c,ChatOptions service,ChatRecord history,DateTime now){
            if(!Allowed(c,service,now)||history==null||history.Scope!=c.OpeningScope||history.Recent.Length<2||
                history.RecentAt<=Math.Max(c.LastOpening,c.TopicClosedAt)||CharacterData.MinutesSince(now,history.RecentAt)>7*1440)return null;
            // With only a single timestamp for the context, use just the latest
            // completed exchange and skip requests to recall personal memories.
            var recent=history.Recent.Skip(history.Recent.Length-2).ToArray();
            if(BobEngine.RecallRequest(recent[0])||CharacterData.Resolved(recent[0])||CharacterData.Sense(recent[0])==2||
               Persona.Match(recent[0],c.Name,false)==Cue.Comfort||recent.Any(x=>Regex.IsMatch(x,@"私密|仅本机|验证码|密码|密钥|不要提|不要记|别再问|api[_ -]?key|https?://|\d{7,}",RegexOptions.IgnoreCase)))return null;
            if(c.Notes.Any(m=>m.Private&&m.Text!=""&&recent.Any(s=>s.Contains(m.Text))))return null;
            return new ChatRecord{Recent=recent,Scope=history.Scope,RecentAt=history.RecentAt};
        }
        internal static bool Reserve(Character role,ChatOptions service,DateTime now){
            if(role.Unreadable||!Allowed(role.Data,service,now))return false;
            var next=role.Data.Copy();
            string day=CharacterMemory.Day(now);
            next.OpeningsUsed=day==next.OpeningDay?next.OpeningsUsed+1:1;
            next.LastOpening=now.Ticks;next.OpeningDay=day;
            return role.TryUpdate(next);
        }
        internal static async Task<string> Generate(CharacterData actor,ChatOptions effective,ChatRecord context,
                                                   OfflineLibrary library,CancellationToken token){
            var persona=actor.Copy();persona.Notes.Clear();persona.Remember=false;
            var live=actor.Live;
            if(live!=null)persona.Live=new Care{Food=live.Food,Power=live.Power,Joy=live.Joy,Bond=live.Bond};
            using(var engine=new BobEngine(library,effective.LocalId){Persona=persona}){
                engine.RestoreContext(context);
                const string request="现在轮到你在桌面上主动打个招呼。自然地接续上次聊天里的一个轻松话题，不能逐字复述，不提隐私、日期、数字或任何敏感细节。别催促，不要假装知道结果。只写一句不超过45字的中文，不写旁白。没有合适话题就只输出「略过」。";
                string s=(await engine.ReplyAsync(effective,request,token).ConfigureAwait(false)).Trim();
                token.ThrowIfCancellationRequested();
                if(s.Length<3||s.Length>90||s.Contains("略过")||Regex.IsMatch(s,@"[\r\n]|验证码|密码|密钥|https?://|\d{5,}")||
                    context.Recent.Any(line=>line.Length>=8&&s.Contains(line)))return null;
                return s;
            }
        }
    }

    internal sealed partial class Pet {
        CancellationTokenSource pendingOpening;
        int generatedBubble=-1;
        void CancelOpening(){
            var pending=pendingOpening;pendingOpening=null;brain.WaitingForWords=false;
            if(pending!=null)pending.Cancel();
        }
        bool CanOpenNow(){
            return !ending&&Visible&&!paused&&!held&&!editingSkin&&!Chatting&&!brain.QuietTime&&!brain.ShowingWords&&
                !brain.Party&&brain.IdleSeconds>=12&&brain.State==Mood.Idle&&!brain.SeaDeskBusy&&!route.InFlight&&
                (hub==null||hub.IsDisposed||hub.WindowState==System.Windows.Forms.FormWindowState.Minimized);
        }
        bool StartOpening(string backup){
            var now=DateTime.Now;var data=role.Data;
            if(damagedChatProfile||role.Unreadable||!CanOpenNow()||pendingOpening!=null||!Opening.Allowed(data,options,now))return false;
            ChatArchive archive;
            if(!transcripts.TryGetValue(role.Id,out archive))archive=new ChatArchive(config.AiFolder,role.Id);
            if(archive.Damaged||archive.SaveError)return false;
            var context=Opening.Context(data,options,archive.Record,now);
            if(context==null)return false;
            var effective=data.Effective(options);
            var library=new OfflineLibrary(Path.Combine(config.AiFolder,"engines","4.0.0","ai","runtime"));
            if(effective.Mode==ChatMode.Offline&&!library.Ready(effective.LocalId))return false;
            if(!Opening.Reserve(role,options,now))return false;
            DeliverOpening(role,effective,context,library,backup);
            return true;
        }
        async void DeliverOpening(Character owner,ChatOptions service,ChatRecord context,OfflineLibrary library,string backup){
            var pending=pendingOpening=new CancellationTokenSource();brain.WaitingForWords=true;
            int before=brain.MessageId;
            string line=null;
            try{
                pending.CancelAfter(TimeSpan.FromSeconds(service.Mode==ChatMode.Offline?65:25));
                try{line=await Opening.Generate(owner.Data,service,context,library,pending.Token);}
                catch(Exception){line=null;}
                if(pending!=pendingOpening||role!=owner||!CanOpenNow()||brain.MessageId!=before||
                    !role.Data.DesktopReplies||role.Data.OpeningScope!=context.Scope||
                    Opening.Scope(role.Data,options)!=context.Scope||role.Data.Silent(DateTime.Now)||
                    DateTime.Now.Hour<8||DateTime.Now.Hour>=22)return;
                string text=line??backup;
                brain.DisplayWords(text,SpeechOrigin.Companion,true);
                if(line!=null)generatedBubble=brain.MessageId;
                if(role.Data.Actions){
                    var emotion=Persona.ReplyFace(text,"");
                    brain.ShowFace(emotion==Affect.Neutral?Affect.Shy:emotion);
                }
                Active();
            }finally{
                if(pending==pendingOpening){pendingOpening=null;brain.WaitingForWords=false;}
                pending.Dispose();
            }
        }
    }
}
