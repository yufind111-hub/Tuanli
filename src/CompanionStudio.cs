using System;
using System.Drawing;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed partial class CharacterEditor {
        readonly OfflineLibrary companionLibrary;
        void OpenCompanion(){
            ReadProfile();
            var trial=draft.Copy();
            trial.Remember=remember.Checked;
            trial.Local=modelIds[local.SelectedIndex];
            if(service.Mode==ChatMode.Compatible){trial.RemoteModel=Value("remote");trial.RemoteServer=endpoint;}
            if(!trial.Remember||!sendNotes.Checked)trial.ShareWith="";
            else if(endpoint!="")trial.ShareWith=endpoint;
            using(var f=new CompanionStudio(trial,service,PreviewFriend,PreviewPicture??currentPicture,currentSkin,PreviewTheme,companionLibrary)){
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                f.Apply(draft);
                Message("已更新陪伴草稿，点「保存」后生效。",false);
            }
        }
        internal sealed class CompanionStudio:Form {
            readonly CharacterData account;
            readonly CheckBox life,follow,generation;
            readonly ComboBox rate,limit;
            readonly Button[] tabs=new Button[3];
            readonly Panel[] sheets=new Panel[3];
            readonly PreviewStage stage;
            readonly Label sceneTitle,sceneNote,info;
            readonly string scope;
            readonly Button[] choices=new Button[5];
            static readonly string[] instructions={
                "预览不会改变存档，也不会调用模型。",
                "饿了会自己找点吃的，吃完增加饱腹度。",
                "累了打个短盹，睡醒恢复精力。按键可唤醒。",
                "看看飘过的云朵，让视线跟着云走。",
                "拍几下毛线球。你也可以伸手接住它。",
                "收好自己的小便签。不会操作电脑文件。"
            };
            internal CompanionStudio(CharacterData data,ChatOptions service,Companion who,Bitmap picture,PosePack skin,int theme,OfflineLibrary library=null){
                account=data.Copy();scope=Opening.Scope(data,service);
                Text="团栗 · 自主陪伴";Name="companionStudio";
                BackColor=Color.White;ForeColor=Ink;Font=new Font("Microsoft YaHei UI",10);
                StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
                AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
                MaximizeBox=MinimizeBox=ShowInTaskbar=false;ClientSize=new Size(820,558);AutoScroll=true;
                var rail=new Panel{BackColor=Paper};rail.SetBounds(0,0,344,558);Controls.Add(rail);
                LabelAt(rail,CharacterData.Short(data.Name,11),20,16,300,38,15,Ink,true);
                sceneTitle=LabelAt(rail,"",22,57,300,29,10,Teal,true);
                stage=new PreviewStage(who,picture,skin,theme);stage.SetBounds(6,89,332,282);rail.Controls.Add(stage);
                for(int i=0;i<5;i++){
                    int id=i+1;
                    choices[i]=ButtonAt(rail,"demo"+id,Brain.PastimeNames[id],
                        i<3?16+106*i:16+159*(i-3),381+44*(i/3),i<3?99:152,36,Soft,Ink,()=>Demo(id));
                }
                sceneNote=LabelAt(rail,"",20,470,306,68,9.2f,Muted);
                LabelAt(this,"自主陪伴",367,17,230,37,15,Ink,true);
                LabelAt(this,data.Stage,610,21,183,32,10,Teal,true).TextAlign=ContentAlignment.MiddleRight;
                for(int i=0;i<3;i++){
                    int idx=i;
                    tabs[i]=ButtonAt(this,"lifeTab"+i,new[]{"生活与情绪","主动话题","活动记录"}[i],368+i*144,69,138,36,Soft,Ink,()=>Tab(idx));
                    sheets[i]=new Panel{Name="section"+i};sheets[i].SetBounds(368,118,428,356);Controls.Add(sheets[i]);
                }
                var p=sheets[0];
                life=Flag(p,"dailyEnabled","空闲时自己安排活动",data.OwnLife,2);
                LabelAt(p,"活动间隔",0,47,106,32,10,Ink,true);
                rate=Choice(p,"dailyRate","自主活动间隔",113,49,309,"悠闲 · 5 分钟","自然 · 约 3 分钟","活泼 · 约 1 分半");
                rate.SelectedIndex=data.LifeRate;
                rate.Enabled=life.Checked;life.CheckedChanged+=delegate{rate.Enabled=life.Checked;};
                LabelAt(p,"根据性格、饱腹度和精力选择活动。聊天、勿扰、固定姿势和专注时段会暂停。需要开启「作息与动作」中的空闲动作。",0,86,428,65,9.2f,Muted);
                follow=Flag(p,"nextDay","心情低落时，第二天问候一次",data.NextDayCare,155);
                LabelAt(p,"只记下关心的类别和时间。需要开启记忆、情绪延续、共同回忆与主动搭话。说「好多了」或「别再问了」可取消。",0,190,428,60,9.2f,Muted);
                var tone=new Panel{BackColor=Mint};tone.SetBounds(0,260,424,88);p.Controls.Add(tone);
                LabelAt(tone,"现在的心情  ·  "+data.ToneAt(DateTime.Now),13,5,398,32,10.2f,Teal,true);
                LabelAt(tone,"情绪会随时间缓和，也会受安慰和玩闹影响。\n熟悉后，称呼、搭话频率和邀请方式会跟着变化。",13,35,399,47,9.2f,Ink);
                var q=sheets[1];
                var effective=data.Effective(service);
                string target=effective.Mode==ChatMode.Offline?"本机离线 · "+(library!=null?library.Label(effective.LocalId):
                    effective.LocalId==OfflineLibrary.Original?"原有模型 · bob.gguf":OfflineAsset.Find(effective.LocalId).Name):
                    effective.Mode==ChatMode.VTuber?"Open-LLM-VTuber · 使用本机台词":
                    ChatOptions.CompletionUrl(effective.Url).Host+"  ·  "+effective.Model;
                var serviceLabel=LabelAt(q,target,0,2,424,42,9.7f,Teal,true);
                serviceLabel.BackColor=Mint;serviceLabel.Padding=new Padding(10,0,10,0);
                generation=Flag(q,"aiOpening","允许当前服务主动生成聊天话题",scope!=""&&scope==data.OpeningScope,56);
                generation.Enabled=scope!=""&&data.DesktopReplies&&data.Frequency>0;
                if(!generation.Enabled)generation.Checked=false;
                LabelAt(q,"每天最多",0,102,104,31,10,Ink,true);
                limit=Choice(q,"openingLimit","每天最多生成次数",112,103,311,"1 次","3 次","6 次");
                limit.SelectedIndex=Array.IndexOf(new[]{1,3,6},data.OpeningLimit);
                info=LabelAt(q,"",0,146,424,48,9.3f,Teal,true);
                LabelAt(q,"开启后，在 8 点至 22 点的空闲时段，向上方服务发送人设、当前状态和最近一轮模型对话。只使用同一服务最近 7 天内的对话。不会额外发送记忆卡、草稿或整段聊天记录。",0,195,424,86,9.4f,Ink);
                LabelAt(q,"同一轮只试一次，间隔至少 30 分钟，失败也计数。外部服务可能计费。本机模型会占用内存。失败会使用本机台词。",0,282,424,61,9.2f,Muted);
                Action refresh=delegate{
                    limit.Enabled=generation.Checked;
                    info.Text=scope==""?"当前服务不支持主动生成，可继续用本机台词。":
                        !generation.Enabled?"请先打开主动搭话与桌面聊天回复。":
                        !generation.Checked?"已关闭 · 只使用本机台词。":
                        "今日已尝试 "+(data.OpeningDay==CharacterMemory.Day(DateTime.Now)?data.OpeningsUsed:0)+" 次。更换服务或模型后需重新开启。";
                };
                generation.CheckedChanged+=delegate{refresh();};refresh();
                var log=sheets[2];
                LabelAt(log,"最近完成的自主活动",0,1,418,34,11,Ink,true);
                if(data.ActivityIds.Length==0)LabelAt(log,"第一次自主活动完成后，会记在这里。",0,50,415,68,10,Muted);
                for(int j=0;j<data.ActivityIds.Length;j++){
                    int y=44+j*41;
                    var row=new Panel{BackColor=j%2==0?Paper:Color.White};row.SetBounds(0,y,424,38);log.Controls.Add(row);
                    LabelAt(row,new DateTime(data.ActivityTimes[j]).ToString("MM 月 dd 日   HH:mm"),11,1,181,35,9.5f,Muted);
                    LabelAt(row,Brain.PastimeNames[data.ActivityIds[j]],206,1,196,35,10,Teal,true);
                }
                LabelAt(log,"仅保留最近 6 次的活动类型和时间，随角色加密保存。\n不会导出到性格卡，也不计入互动奖励。",0,298,425,53,9.1f,Muted);
                CancelButton=ButtonAt(this,"cancelLife","取消",531,493,111,41,Soft,Ink,()=>DialogResult=DialogResult.Cancel);
                ButtonAt(this,"applyLife","确认修改",652,493,144,41,Teal,Color.White,()=>DialogResult=DialogResult.OK);
                LabelAt(this,"确认后在主窗口保存",369,493,152,39,9,Muted);
                Tab(0);Demo((int)data.ChooseActivity(DateTime.Now,0));
            }
            CheckBox Flag(Panel p,string id,string label,bool value,int y){
                var flag=Check(p,id,label,value,y);flag.Width=424;return flag;
            }
            void Tab(int active){
                for(int i=0;i<3;i++){
                    sheets[i].Visible=i==active;tabs[i].BackColor=i==active?Teal:Soft;tabs[i].ForeColor=i==active?Color.White:Ink;
                }
            }
            void Demo(int id){
                for(int j=0;j<choices.Length;j++){
                    choices[j].BackColor=j==id-1?Mint:Color.White;choices[j].ForeColor=j==id-1?Teal:Ink;
                }
                sceneTitle.Text=Persona.Styles[Persona.Style(account)]+"  ·  预览 "+Brain.PastimeNames[id];
                sceneNote.Text=instructions[id]+"\n"+instructions[0];
                stage.Play((Pastime)id);
            }
            internal void Apply(CharacterData d){
                d.OwnLife=life.Checked;d.NextDayCare=follow.Checked;d.LifeRate=rate.SelectedIndex;
                d.OpeningLimit=new[]{1,3,6}[limit.SelectedIndex];d.OpeningScope=generation.Checked?scope:"";
            }
            protected override void OnLoad(EventArgs e){
                base.OnLoad(e);var area=Screen.FromControl(this).WorkingArea;
                if(Height>area.Height||Width>area.Width){Size=new Size(Math.Min(Width+20,area.Width),Math.Min(Height,area.Height));CenterToScreen();}
            }
            sealed class PreviewStage:Panel {
                readonly Companion who;
                readonly Bitmap texture;
                readonly PosePack pack;
                readonly int outfit;
                readonly CatArt art=new CatArt();
                readonly Timer timer=new Timer{Interval=32};
                readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
                Brain actor;
                internal PreviewStage(Companion friend,Bitmap picture,PosePack skin,int theme){
                    DoubleBuffered=true;BackColor=Paper;who=friend;texture=picture;pack=skin;outfit=theme;
                    timer.Tick+=delegate{
                        double dt=Math.Min(.09,clock.Elapsed.TotalSeconds);clock.Restart();
                        actor.Tick(dt);Invalidate();
                        if(actor.PastimeNow==Pastime.None&&actor.State==Mood.Idle)timer.Stop();
                    };
                }
                internal void Play(Pastime id){
                    if(actor!=null)actor.Dispose();
                    actor=new Brain(new Random(19)){Sound=false,SleepAfter=0,Friend=who,Picture=texture,Skin=pack,Theme=outfit};
                    actor.BeginActivity(id);clock.Restart();timer.Start();Invalidate();
                }
                protected override void OnPaint(PaintEventArgs e){if(actor!=null)art.Frame(e.Graphics,Width,Height,actor,0,0);}
                protected override void Dispose(bool disposing){
                    if(disposing){timer.Dispose();if(actor!=null)actor.Dispose();art.Dispose();}
                    base.Dispose(disposing);
                }
            }
        }
    }
}
