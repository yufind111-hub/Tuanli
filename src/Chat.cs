using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed partial class Pet {
        readonly ChatProfile chatProfile;
        readonly ChatOptions options;
        bool damagedChatProfile;
        ChatWindow chat;
        ChatSession conversation;
        readonly Dictionary<string,ChatArchive> transcripts=new Dictionary<string,ChatArchive>();
        bool Chatting {get{return chat!=null&&!chat.IsDisposed;}}
        void CloseChat(){if(Chatting)chat.Close();}
        void OpenChat(){
            CancelWriting();
            CancelOpening();brain.EndActivity();
            if(Chatting){Native.Present(chat,true);return;}
            Reveal();AtDesk(true);
            if(!brain.Party)brain.Wake();
            var image=CharacterAvatar();
            chat=new ChatWindow(image,Bounds,TopMost);
            chat.CharacterRequested+=EditCharacter;
            chat.SendText+=delegate{CancelWriting();};chat.SettingsRequested+=CancelWriting;
            chat.Identity(role.Data.Name,role.Data.Greeting);
            ChatArchive archive;
            if(!transcripts.TryGetValue(role.Id,out archive)){
                archive=new ChatArchive(config.AiFolder,role.Id);
                transcripts.Add(role.Id,archive);
            }
            conversation=new ChatSession(chat,brain,Active,()=>config.Volume,options,Path.Combine(config.AiFolder,"engines","4.0.0"),chatProfile,role,archive);
            if(role.Unreadable)chat.AddMessage(false,"这个角色的设定暂时无法读取。当前使用默认人设，原文件已保留。");
            if(damagedChatProfile){
                chat.AddMessage(false,"未能读取这台电脑上的加密设置，已切回本机离线。请打开右上角的聊天设置，重新填写连接信息。");
                damagedChatProfile=false;
            }
            chat.FormClosed+=delegate{
                conversation.Dispose();conversation=null;chat=null;image.Dispose();lastInput=brain.Time;
            };
            chat.Show();Native.Present(chat,true);Active();
        }
    }

    internal sealed class ChatSession : IDisposable {
        readonly ChatWindow view;
        readonly Brain brain;
        readonly Action paint;
        readonly Func<int> volume;
        readonly BobVoice voice;
        readonly VoiceProfile voiceProfile;
        VoiceConfig speech;
        internal VolcSpeech Volcano=VolcSpeech.Live;
        bool damagedVoice;
        string VoiceRole {get{return character==null?"bob":character.Id;}}
        bool LocalSpeech {get{return options.Mode==ChatMode.VTuber||voice.Available;}}
        readonly ChatOptions options;
        readonly ChatProfile profile;
        readonly Character character;
        readonly ChatArchive archive;
        internal Func<bool> ConfirmClear;
        CharacterData Card {get{return character==null?fallback:character.Data;}}
        readonly CharacterData fallback=CharacterData.Default("bob","鲍勃");
        ChatOptions effective;
        readonly OfflineLibrary library;
        BobEngine model;
        VtChannel vt;
        CancellationTokenSource turn;
        bool closed,reading;
        internal bool Generating {get{return turn!=null&&!reading;}}
        internal bool BusyForDiary {get{return turn!=null;}}
        internal bool LocalModelLoaded {get{return model!=null&&model.Loaded;}}
        int lastBubble=-1;
        void ForgetBubble(){
            if(brain.MessageId==lastBubble)brain.ClearWords();
            lastBubble=-1;
        }
        internal ChatSession(ChatWindow view,Brain brain,Action paint,Func<int> volume,ChatOptions options,string root,ChatProfile profile,Character character=null,ChatArchive archive=null){
            this.profile=profile;this.character=character;
            this.archive=archive??new ChatArchive();
            ConfirmClear=()=>MessageBox.Show(view,"清空「"+Card.Name+"」在这台电脑上的聊天记录？\n人设、日记、长期记忆和其他伙伴的对话会保留。",
                "清空聊天记录",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
            this.view=view;this.brain=brain;this.paint=paint;this.options=options;this.volume=volume;
            library=new OfflineLibrary(Path.Combine(root,"ai","runtime"));
            voice=new BobVoice(Path.Combine(root,"voice","runtime"));
            voiceProfile=new VoiceProfile(profile.Folder);
            speech=voiceProfile.Load(out damagedVoice);
            if(!voiceProfile.Exists&&!LocalSpeech)speech.Provider=1;
            options.Speak=speech.ReadFor(VoiceRole);
            view.VoiceSettingsRequested+=OpenVoice;
            view.SendText+=Send;
            view.StopRequested+=Stop;
            view.ClearRequested+=Clear;
            view.SettingsRequested+=Settings;
            view.VoiceChanged+=Voice;
            view.LoadTranscript(this.archive.Record);
            Connect();
        }
        void OpenVoice(){OpenVoice(view);}
        void OpenVoice(Form owner){
            if(closed||turn!=null)return;
            using(var panel=new VoiceSettings(voiceProfile,speech,LocalSpeech,
                    (wav,token)=>Play(wav,volume(),token),damagedVoice,VoiceRole,Card.Name,voice)){
                panel.ShowDialog(owner);
                if(closed)return;
                if(speech!=panel.Saved)damagedVoice=false;
                speech=panel.Saved;
                options.Speak=speech.ReadFor(VoiceRole)&&(speech.CloudFor(VoiceRole)||LocalSpeech);
                view.SetVoice(options.Speak);
                Ready();
            }
        }
        void Voice(bool enable){
            if(closed)return;
            if(!enable&&reading)Stop();
            if(enable&&turn!=null){view.SetVoice(false);return;}
            if(enable){
                try{
                    int provider=speech.ProviderFor(VoiceRole);
                    if(provider==3)speech.Copy().SetRead(VoiceRole,true);
                    else if(provider==0){if(!LocalSpeech)throw new ArgumentException();}
                    else{
                        var route=speech.SelectedFor(VoiceRole);
                        if(route==null)throw new ArgumentException();
                        route.Check(provider==1,true);
                    }
                }catch(ArgumentException){view.SetVoice(false);OpenVoice();return;}
            }
            var next=speech.Copy();next.SetRead(VoiceRole,enable);
            try{
                voiceProfile.Save(next);speech=next;damagedVoice=false;
                options.Speak=enable;view.SetVoice(enable);
                if(turn==null)Ready();
            }catch(Exception){
                if(!enable)options.Speak=false;
                view.SetVoice(options.Speak);view.SetStatus("朗读设置未保存，请检查权限",false);
            }
        }
        internal void AcceptOpening(string text){
            if(closed||turn!=null||String.IsNullOrWhiteSpace(text))return;
            view.AddMessage(false,text);model.Opener=text;Save();
        }
        void Settings(){
            Stop();
            var old=options.Copy();
            using(var f=new ChatSettings(options,library,profile,OpenVoice))f.ShowDialog(view);
            if(closed)return;
            if(!old.SameConnection(options)){
                if(character!=null&&(Card.OpeningScope!=""||Card.Diary.WritingScope!="")){
                    var next=Card.Copy();next.OpeningScope="";next.Diary.WritingScope="";character.TryUpdate(next);
                }
                Reload();
            }
            else Ready();
        }
        void Clear(){
            if(closed||!ConfirmClear()||closed)return;
            Stop();
            if(!archive.Clear()){view.SetStatus("清空失败 · 请检查文件权限",false);return;}
            if(character!=null)character.ClearCare();
            view.ClearMessages();
            Connect();
        }
        void Save(){
            if(view.IsDisposed)return;
            view.Snapshot(archive.Record);
            model.SaveContext(archive.Record);
            vt.SaveContext(archive.Record);
            if(!archive.Write()&&!closed)HistoryWarning();
        }
        void HistoryWarning(){
            view.SetStatus(archive.Damaged?"旧记录读取失败 · 原件已保留":"聊天记录未保存 · 请检查磁盘",false);
        }
        internal void Reload(){
            Stop();Save();
            view.Propose(null,false,null);
            Connect();
            if(archive.Record.Lines.Count!=0&&!archive.Write())HistoryWarning();
        }
        void Connect(){
            Stop();
            ForgetBubble();
            if(model!=null)model.Dispose();
            if(vt!=null)vt.Dispose();
            effective=Card.Effective(options);
            model=new BobEngine(library,effective.LocalId){Persona=Card};vt=new VtChannel();
            archive.Record.Bind(effective,Card);
            model.RestoreContext(archive.Record);
            vt.RestoreContext(archive.Record,effective);
            if(!speech.CloudFor(VoiceRole)&&!LocalSpeech)options.Speak=false;
            view.SetVoice(options.Speak);
            Ready();
        }
        void Ready(){
            if(archive.Damaged||archive.SaveError){HistoryWarning();return;}
            if(damagedVoice){view.SetStatus("语音配置未能读取，请检查设置",false);return;}
            if(options.Mode==ChatMode.VTuber)view.SetStatus("VTuber · 本机服务",true);
            else if(options.Mode==ChatMode.Compatible)view.SetStatus("外部接口 · "+effective.Model,true);
            else if(model.Available)view.SetStatus("本机离线 · "+(Card.Local!=""?library.Label(effective.LocalId):options.Speak?"语音已开":"文字对话"),true);
            else view.SetStatus("未装模型 · 设置里一键安装",false);
        }
        internal void Stop(){
            brain.StopSpeaking();
            if(brain.MessageId==lastBubble)brain.PageLips=false;
            var old=turn;
            turn=null;reading=false;
            if(old!=null)old.Cancel();
            if(!closed&&old!=null){view.SetBusy(false);Ready();}
        }

        sealed class Clip {
            public string Text;
            public byte[] Audio;
        }
        void Offer(Memo proposed){
            if(proposed==null||character.Unreadable)return;
            var old=CharacterMemory.Conflict(Card,proposed);
            view.Propose(proposed,old!=null,delegate{
                if(closed||!Card.Remember||!Card.Suggest||character.Unreadable)return;
                if(old!=null&&MessageBox.Show(view,"原记录将归档\n"+old.Text+"\n\n新记录\n"+proposed.Description,
                    "确认更新记忆",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
                var next=Card.Copy();
                string issue=CharacterMemory.Add(next,proposed,DateTime.Now);
                if(issue==null&&!character.TryUpdate(next))issue="未能保存，请检查目录权限。";
                model.Persona=Card;
                view.AddMessage(false,issue??("已记入「"+Memo.Types[proposed.Kind]+"」"+(proposed.Day==""?"。":" · "+proposed.Day)));
                Save();
            });
        }
        async void Send(string text){
            if(turn!=null||closed||String.IsNullOrWhiteSpace(text))return;
            if(text.Length>500){view.SetStatus("每条最多 500 字",false);return;}
            var pending=turn=new CancellationTokenSource();
            var token=pending.Token;
            bool failed=false;
            try{
                brain.StopSpeaking();ForgetBubble();
                view.Propose(null,false,null);
                view.AddMessage(true,text);
                Save();
                view.SetBusy(true);
                var clips=new List<Clip>();
                Memo proposed=null;
                bool sulking=Card.TemperAt(DateTime.Now)>=20;
                bool checkedIn=Card.Concern!=0||CharacterData.MinutesSince(DateTime.Now,Card.CheckedAt)<1440;
                if(character!=null){
                    var now=DateTime.Now;
                    var note=CharacterMemory.Command(character,text,now);
                    if(note!=null){
                        model.Persona=Card;
                        view.AddMessage(false,note);return;
                    }
                    character.Observe(text,now);
                    model.Persona=Card;
                    proposed=CharacterMemory.Suggest(Card,text,now);Offer(proposed);
                }
                var cue=Persona.Match(text,Card.Name,true);
                Affect request=Persona.FaceRequest(text,Card.Name);
                bool greeting=Card.Welcome!=""&&Persona.Hello(text,Card.Name);
                string emotion="",reply=cue==Cue.None&&!greeting?brain.ChatCommand(text,Card.Name):null;
                if(request!=Affect.Neutral){
                    reply=!Card.Actions||!Card.ExpressionsOn?"先在角色设置中打开聊天动作和动态表情吧。":"看，这是我的「"+Brain.Faces[(int)request]+"」！";
                    if(Card.Actions&&Card.ExpressionsOn&&!brain.Party)brain.Wake();
                    model.RememberUser(text);
                }else if(sulking&&CharacterData.Reassuring(text)&&cue==Cue.None){
                    reply=Persona.Style(Card)==2?"好啦，和好。刚才那点小脾气，已经跑掉了。":"嗯，抱一下就好啦。我现在很开心。";
                    if(Card.Actions){brain.Perform(2);request=Affect.Love;}
                    model.RememberUser(text);
                }else if(CharacterData.Resolved(text)&&(checkedIn||text.Contains("问")||text.Contains("不想"))){
                    reply=text.Contains("问")||text.Contains("不想")?"好，先不提这件事了。":"听到你这样说，我也松了口气。";
                    if(Card.Actions)request=Affect.Shy;
                    model.RememberUser(text);
                }else if(greeting){
                    cue=Cue.Return;
                    reply=Card.Greeting;
                    if(Card.Actions)brain.Perform(Persona.Move(Card,Cue.Return));
                    model.RememberUser(text);
                }else if(cue!=Cue.None){
                    reply=Persona.Line(Card,cue);
                    if(cue==Cue.Tease&&Card.TemperAt(DateTime.Now)>=65&&Card.CueLines[(int)cue]=="")
                        reply="这回真的有点生气了，让我缓一缓嘛。";
                    if(Card.Actions)brain.Perform(Persona.Move(Card,cue));
                    model.RememberUser(text);
                }else if(reply!=null){
                    model.RememberUser(text);
                    var address=Card.AddressNow(DateTime.Now);
                    if(address!="")reply=address+"，"+reply;
                    // Catchphrases belong to natural conversation, not every command.
                }
                if(reply==null&&options.Mode==ChatMode.Offline&&!model.Available&&!BobEngine.RecallRequest(text)){
                    if(proposed!=null){view.AddMessage(false,"这件事需要我记住吗？点下方的绿色按钮就能保存。");return;}
                    view.AddMessage(false,"点右上角设置，选「本机离线」→「一键安装模型」。不知道选哪个就选推荐款。也可以打开「模型下载指南」手动安装。现在就能试试「击掌」或「一起玩球」。");
                    return;
                }
                if(reply==null){
                    if(!brain.Party)brain.Wake();
                    view.SetStatus(options.Mode==ChatMode.Offline?CharacterData.Short(Card.Name,4)+"在想 · 本机运行":"正在等服务回复…",true);
                    if(options.Mode==ChatMode.VTuber){
                        var all=new StringBuilder();
                        await vt.AskAsync(options.Vt,Card.Prompt(effective,text,DateTime.Now)+"\n用户消息\n"+text,(line,mood,wav)=>{
                            if(emotion.Length==0)emotion=mood;
                            all.Append(line);
                            clips.Add(new Clip{Text=line,Audio=wav});
                        },token);
                        reply=all.ToString().Trim();
                    }else reply=await model.ReplyAsync(effective,text,token);
                    token.ThrowIfCancellationRequested();
                    if(Card.Actions){
                        var signal=cue=Persona.Match(text,Card.Name,false);
                        if(signal!=Cue.None)brain.Perform(Persona.Move(Card,signal));
                        else brain.Respond(text,reply,emotion);
                    }
                }
                string styled=Card.Style(reply);
                if(styled!=reply)clips.Clear();
                reply=styled;
                bool cloud=options.Speak&&speech.CloudFor(VoiceRole);
                Affect tone=request!=Affect.Neutral?request:cue!=Cue.None?Persona.Face(Card,cue):Persona.ReplyFace(reply,emotion);
                if(tone==Affect.Neutral)tone=Card.LivingFace(DateTime.Now);
                if(cloud)clips.Clear(); // explicit TTS overrides VTuber audio
                bool aloud=options.Speak&&(cloud||options.Mode!=ChatMode.VTuber||clips.Count>0||voice.Available);
                if(!brain.Party){
                    if(Card.Actions&&Card.ExpressionsOn){
                        if(tone!=Affect.Neutral)brain.ShowFace(tone);
                    }
                    if(Card.DesktopReplies){
                        brain.DisplayWords(reply,SpeechOrigin.Reply,!aloud);
                        lastBubble=brain.MessageId;
                    }else brain.ClearWords();
                    if(!aloud&&(!brain.ExternalSpeech||!Card.DesktopReplies))brain.SpeakText(reply);
                }
                paint();view.AddMessage(false,reply);
                if(options.Speak)Save();
                if(aloud){
                    reading=true;
                    if(clips.Count==0)clips.Add(new Clip{Text=reply});
                    foreach(var clip in clips){
                        token.ThrowIfCancellationRequested();
                        byte[] wav=clip.Audio;
                        if(wav==null){
                            view.SetStatus(cloud?"云端合成中 · 可停止":"正在合成普通话…",true);
                            string line=clip.Text;
                            if(String.IsNullOrWhiteSpace(line))continue;
                            if(speech.ProviderFor(VoiceRole)==3)wav=await Volcano.Speak(speech.Volc,speech.Volc.Bound(VoiceRole),line,tone,token);
                            else if(cloud)wav=await CloudSpeech.Synthesize(speech.SelectedFor(VoiceRole),speech.ProviderFor(VoiceRole)==1,line,token);
                            else{
                                if(line.Length>500)line=line.Substring(0,500);
                                wav=await voice.SynthesizeAsync(line,token,speech.Offline.For(VoiceRole));
                            }
                        }
                        token.ThrowIfCancellationRequested();
                        view.SetStatus("正在朗读 · 可随时停止",true);
                        await Play(wav,volume(),token);
                    }
                }
            }catch(Exception ex){
                if(!token.IsCancellationRequested&&!closed){
                    failed=true;
                    if(reading){
                        brain.StopSpeaking();
                        if(brain.MessageId==lastBubble)brain.PageLips=false;
                        view.SetStatus(!speech.CloudFor(VoiceRole)?"朗读失败 · 已保留文字":CloudSpeech.Hint(ex),false);
                    }
                    else{
                        string reason=BobEngine.ConnectionHint(ex)??(
                            ex is TimeoutException||ex is IOException||ex is InvalidDataException?ex.Message:
                            ex is OperationCanceledException?"等待回复超时，请稍后再试。":"连接失败，请检查聊天设置与服务状态。");
                        view.SetStatus("没有收到回复",false);
                        view.AddMessage(false,"连接提示 · "+reason);
                    }
                }
            }finally{
                if(turn==pending&&!closed){
                    turn=null;reading=false;
                    view.SetBusy(false);
                    Save();
                    if(!failed)Ready();
                }
                pending.Dispose();
            }
        }

        // Playback is independent of the system volume. The WAV stays in memory.
        async Task Play(byte[] wav,int volume,CancellationToken token){
            if(wav.Length<=44||BitConverter.ToInt32(wav,28)<=0)throw new InvalidDataException();
            var envelope=brain.SpeechOn?Brain.Envelope(wav):null;
            int level=Math.Max(0,Math.Min(100,volume));
            if(BitConverter.ToInt16(wav,34)==16){
                for(int i=44;i+1<wav.Length;i+=2){
                    int value=(short)(wav[i]|wav[i+1]<<8)*level/100;
                    wav[i]=(byte)value;wav[i+1]=(byte)(value>>8);
                }
            }
            using(var stream=new MemoryStream(wav,false))
            using(var player=new SoundPlayer(stream)){
                player.Load();
                token.ThrowIfCancellationRequested();
                player.Play();
                int ticket=brain.BeginClip(envelope,BitConverter.ToInt32(wav,24));
                try{
                    using(token.Register(()=>player.Stop()))
                        await Task.Delay((int)((wav.Length-44)*1000L/BitConverter.ToInt32(wav,28))+80,token);
                }finally{brain.EndClip(ticket);}
            }
        }
        public void Dispose(){
            if(closed)return;
            closed=true;Stop();Save();ForgetBubble();vt.Dispose();voice.Dispose();model.Dispose();
            view.SendText-=Send;view.StopRequested-=Stop;view.ClearRequested-=Clear;
            view.SettingsRequested-=Settings;view.VoiceChanged-=Voice;view.VoiceSettingsRequested-=OpenVoice;
        }
    }
}
