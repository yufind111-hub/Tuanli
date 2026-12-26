using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.IO;
using System.Text;

namespace Tuanli {
    internal sealed partial class CharacterEditor {
        internal Companion PreviewFriend=Companion.Whale;
        internal Bitmap PreviewPicture;
        internal int PreviewTheme;
        ComboBox shelf;
        Label shelfHint;
        Button useCard,removeCard;
        void ListCards(int index){
            shelf.Items.Clear();
            for(int i=0;i<draft.Profiles.Count;i++){
                var c=new CharacterData();draft.Profiles[i].Apply(c);
                shelf.Items.Add((i+1).ToString("00")+"    "+c.Name+"  ·  "+Persona.Styles[Persona.Style(c)]);
            }
            int n=shelf.Items.Count;
            shelf.Enabled=useCard.Enabled=removeCard.Enabled=n>0;
            if(n==0)shelf.Items.Add("还没有收藏的性格卡");
            shelf.SelectedIndex=Math.Max(0,Math.Min(n-1,index));
            shelfHint.Text="本角色的收藏    "+n+" / "+Persona.MaxCards;
        }
        void KeepDraft(){
            try{
                ReadProfile();Character.Validate(draft);
                ListCards(draft.KeepProfile(CharacterShare.Snapshot(draft)));
                Message("已加入收藏草稿，点「保存」后保留。",false);
            }catch(InvalidDataException e){Message(e.Message,true);}
        }
        void RemoveDraft(){
            int i=shelf.SelectedIndex;
            if(i<0||i>=draft.Profiles.Count)return;
            if(MessageBox.Show(this,"从收藏中移除「"+draft.Profiles[i].Name+"」？当前人设和记忆将保留。","移除收藏",
                MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
            draft.Profiles.RemoveAt(i);ListCards(i);
            Message("点「保存」后移除，点「取消」可撤销。",false);
        }
        internal void AcceptProfile(CharacterData c,bool rememberPrevious){
            ReadProfile();
            Character.Validate(c);
            if(rememberPrevious){
                Character.Validate(draft);
                draft.KeepProfile(CharacterShare.Snapshot(draft));
            }
            // Copy only public fields. No aliasing between active draft and shelf.
            var next=new CharacterData();
            CharacterShare.Snapshot(c).Apply(next);
            next.Address=Value("address");next.CloseAddress=Value("close");next.RecallLife=stories.Checked;
            draft.CueFaces=next.CueFaces;draft.VoiceStyle=next.VoiceStyle;draft.CueMoves=next.CueMoves;draft.CueLines=next.CueLines;
            Fill(next);FillExtras(next);react.Checked=next.Actions;frequency.SelectedIndex=next.Frequency;
            presets.SelectedIndex=0;ListCards(draft.Profiles.Count-1);
            ReadProfile();Switch(0);
            Message("已填入草稿，点「保存」后生效。",false);
        }
        void Trial(CharacterData c,string notice,bool replace){
            try{
                if(c==null){ReadProfile();c=draft.Copy();}
                Character.Validate(c);
                using(var f=new PersonaTrial(c,notice,replace,PreviewFriend,PreviewPicture??currentPicture,currentSkin,PreviewTheme)){
                    if(f.ShowDialog(this)==DialogResult.OK)AcceptProfile(c,replace&&f.KeepOld);
                }
            }catch(InvalidDataException e){Message(e.Message,true);}
        }
        void OpenCard(string path){
            try{
                var parsed=PersonaImport.Load(path);
                Trial(parsed.Card,parsed.Notice,true);
            }catch(InvalidDataException e){Message(e.Message,true);}
            catch(Exception){Message("无法读取卡片，请检查格式、编码或文件权限。",true);}
        }
        void BrowseCard(){
            using(var picker=new OpenFileDialog{
                Title="选择一张性格卡",Filter="性格卡与角色包|*.txt;*.md;*.json;*.zip|文本卡|*.txt;*.md|JSON 角色卡|*.json|团栗或社区角色包|*.zip",
                RestoreDirectory=true,CheckFileExists=true}){
                if(picker.ShowDialog(this)==DialogResult.OK)OpenCard(picker.FileName);
            }
        }
        void BuildShelf(Panel p){
            Header(p,"性格卡与分享","在「试聊与动作」设置每个场景的表情。点右下角「保存」后生效。");
            ButtonAt(p,"tryFaces","表情与口型",368,0,144,35,Mint,Teal,OpenFaces);
            var area=new Panel{BackColor=Mint,AllowDrop=true};
            area.SetBounds(0,73,512,91);p.Controls.Add(area);
            LabelAt(area,"拖入一张性格卡",17,10,298,34,11,Ink,true);
            LabelAt(area,"TXT  /  MD  /  JSON  /  ZIP    ·    本机解析",17,44,308,28,9,Muted);
            ButtonAt(area,"import","导入性格卡",347,24,149,42,Teal,Color.White,BrowseCard);
            area.DragEnter+=(s,e)=>{
                var list=e.Data.GetData(DataFormats.FileDrop) as string[];
                e.Effect=list!=null&&list.Length==1?DragDropEffects.Copy:DragDropEffects.None;
            };
            area.DragDrop+=(s,e)=>{
                var list=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(list!=null&&list.Length==1)BeginInvoke(new Action(()=>OpenCard(list[0])));
            };
            shelfHint=LabelAt(p,"",0,180,280,29,10.5f,Ink,true);
            ButtonAt(p,"keepCard","收藏当前草稿",368,177,144,33,Mint,Teal,KeepDraft);
            shelf=Choice(p,"shelf","性格卡收藏",0,225,315,"");
            useCard=ButtonAt(p,"useCard","切换",327,219,91,37,Teal,Color.White,()=>{
                int i=shelf.SelectedIndex;if(i<0||i>=draft.Profiles.Count)return;
                var c=new CharacterData();draft.Profiles[i].Apply(c);Trial(c,"本角色的收藏",true);
            });
            removeCard=ButtonAt(p,"removeCard","移除",428,219,84,37,Soft,Muted,RemoveDraft);
            ListCards(0);
            ButtonAt(p,"tryCard","试聊与动作",0,271,147,36,Mint,Teal,()=>Trial(null,"当前草稿",false));
            LabelAt(p,"切换会保留聊天、记忆、称呼和模型设置。",159,273,350,33,9,Muted);
            var divider=new Panel{BackColor=Soft};divider.SetBounds(0,327,512,1);p.Controls.Add(divider);
        }

        // Isolated local preview. It has no chat service, transcript or reward callback.
        internal sealed class PersonaTrial : Form {
            internal bool KeepOld {get{return keep.Checked;}}
            readonly CheckBox keep;
            readonly CharacterData card;
            readonly ComboBox style,scene,motion,face;
            readonly TextBox answer,input,details;
            readonly Label reply,user,hint,caption;
            readonly Button inspect;
            readonly Stage stage;
            bool loading;
            int active=-1;
            internal PersonaTrial(CharacterData c,string notice,bool replace,Companion friend,Bitmap picture,PosePack skin,int theme){
                card=c;Text="团栗 · 性格卡预览";Name="personaTrial";
                BackColor=Color.White;ForeColor=Ink;Font=new Font("Microsoft YaHei UI",10);
                FormBorderStyle=FormBorderStyle.FixedDialog;ShowInTaskbar=false;MaximizeBox=MinimizeBox=false;
                AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;StartPosition=FormStartPosition.CenterParent;
                ClientSize=new Size(784,556);AutoScroll=true;
                var side=new Panel{BackColor=Paper};side.SetBounds(0,0,312,556);Controls.Add(side);
                LabelAt(side,CharacterData.Short(c.Name,13),22,18,272,38,16,Ink,true);
                caption=LabelAt(side,"",23,56,270,28,9.5f,Teal,true);
                stage=new Stage(friend,picture,skin,theme);stage.SetBounds(2,88,308,262);side.Controls.Add(stage);
                user=LabelAt(side,"",19,355,274,33,9.7f,Muted);user.TextAlign=ContentAlignment.MiddleRight;
                reply=LabelAt(side,"",19,391,274,83,11,Teal,true);
                reply.BackColor=Mint;reply.Padding=new Padding(12,3,10,3);
                LabelAt(side,"本机模拟，不调用模型，不留记录。\n实际动作取决于当前形象的素材。",21,486,278,58,9,Muted);
                LabelAt(this,"试聊与动作",336,17,224,37,15,Ink,true);
                inspect=ButtonAt(this,"inspect","查看人设",636,17,124,35,Soft,Teal,Toggle);
                LabelAt(this,notice,336,57,424,39,9,Muted);
                var area=new Panel{Name="controls"};area.SetBounds(336,104,424,341);Controls.Add(area);
                LabelAt(area,"互动风格",0,0,92,31,10,Ink,true);
                style=Choice(area,"style","互动风格",97,2,327,Persona.Styles);style.SelectedIndex=card.VoiceStyle;
                LabelAt(area,"触发场景",0,46,92,31,10,Ink,true);
                scene=Choice(area,"scene","触发场景",97,48,327,Persona.Events);
                LabelAt(area,"回应动作",0,92,92,31,10,Ink,true);
                motion=Choice(area,"motion","回应动作",97,94,151,Persona.Moves);
                LabelAt(area,"表情",262,92,45,31,10,Ink,true);
                face=Choice(area,"face","回应表情",309,94,115,Brain.Faces);
                LabelAt(area,"专属台词",0,138,92,31,10,Ink,true);
                answer=new TextBox{Name="cueLine",AccessibleName="专属台词",MaxLength=60,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};
                answer.SetBounds(97,140,327,30);area.Controls.Add(answer);
                hint=LabelAt(area,"",97,170,327,40,9,Muted);
                LabelAt(area,"换句话试试",0,217,224,30,10,Ink,true);
                input=new TextBox{Name="trialInput",AccessibleName="试聊内容",MaxLength=120,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};
                input.SetBounds(0,255,298,30);area.Controls.Add(input);
                ButtonAt(area,"simulate","试一下",311,248,113,39,Teal,Color.White,Simulate);
                input.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Simulate();}};
                LabelAt(area,"试试「你真可爱」「想吃布丁吗」「我有点难过」",0,296,424,33,9,Muted);
                details=new TextBox{Name="summary",AccessibleName="识别到的人设",ReadOnly=true,Multiline=true,WordWrap=true,ScrollBars=ScrollBars.Vertical,
                    BorderStyle=BorderStyle.None,Visible=false,BackColor=Color.White,ForeColor=Ink};
                details.SetBounds(336,104,424,341);Controls.Add(details);
                keep=Check(this,"keepOld","切换时自动收藏原人设",replace,449);keep.SetBounds(336,449,424,30);keep.Visible=replace;
                if(!replace)LabelAt(this,"确认后可在主窗口保存。",336,449,424,30,9,Muted);
                var cancel=ButtonAt(this,"closeTrial","取消",485,494,103,41,Soft,Ink,()=>DialogResult=DialogResult.Cancel);
                CancelButton=cancel;
                ButtonAt(this,"applyTrial",replace?"填入草稿":"确认修改",600,494,160,41,Teal,Color.White,()=>DialogResult=DialogResult.OK);
                style.SelectedIndexChanged+=delegate{card.VoiceStyle=style.SelectedIndex;ShowResult(true);};
                scene.SelectedIndexChanged+=delegate{LoadEvent(scene.SelectedIndex);};
                motion.SelectedIndexChanged+=delegate{if(!loading){card.CueMoves[active]=motion.SelectedIndex;ShowResult(true);}};
                face.SelectedIndexChanged+=delegate{if(!loading){card.CueFaces[active]=face.SelectedIndex;ShowResult(true);}};
                answer.TextChanged+=delegate{if(!loading){card.CueLines[active]=answer.Text.Trim();ShowResult(false);}};
                LoadEvent(0);
            }
            protected override void OnLoad(EventArgs e){
                base.OnLoad(e);var area=Screen.FromControl(this).WorkingArea;
                if(Height>area.Height||Width>area.Width){Size=new Size(Math.Min(Width+20,area.Width),Math.Min(Height,area.Height));CenterToScreen();}
            }
            void Toggle(){
                bool show=!details.Visible;
                inspect.Text=show?"返回试聊":"查看人设";
                Controls["controls"].Visible=!show;details.Visible=show;
                if(!show)return;
                var text=new StringBuilder();
                string[] labels={"人物背景","性格特点","说话语气","兴趣爱好","口头禅","语气示例","开场白","人格底色","情感偏好","相处方式","语言铁律","禁用表达"};
                string[] values={card.Identity,card.Traits,card.Tone,card.Interests,card.Phrase,card.Example,card.Welcome,card.Values,card.Likes,card.Relation,card.Rules,card.Forbidden};
                for(int i=0;i<labels.Length;i++)if(values[i]!="")text.AppendLine("【"+labels[i]+"】").AppendLine(values[i]).AppendLine();
                text.AppendLine("【各场景的短句和动作】");
                for(int i=0;i<Persona.Events.Length;i++)text.AppendLine(Persona.Events[i]+" · "+Persona.Moves[Persona.Move(card,(Cue)i)]+" · "+Brain.Faces[(int)Persona.Face(card,(Cue)i)]+"    "+Persona.Line(card,(Cue)i));
                text.AppendLine().AppendLine("【状态规则】");
                foreach(var line in card.Responses)text.AppendLine(line);
                text.AppendLine().AppendLine("【作息】");
                foreach(var t in card.Clock)text.AppendLine((t.Minute/60).ToString("00")+":"+(t.Minute%60).ToString("00")+"  "+t.Name+" · "+Routine.Modes[t.Mode]+(t.Quiet?" · 勿扰":""));
                details.Text=text.ToString();details.SelectionStart=0;details.ScrollToCaret();
            }
            void LoadEvent(int i){
                loading=true;active=i;
                input.Text=Persona.Samples[i];answer.Text=card.CueLines[i];motion.SelectedIndex=card.CueMoves[i];face.SelectedIndex=card.CueFaces[i];
                loading=false;ShowResult(true);
            }
            void ShowResult(bool replay){
                Cue cue=(Cue)active;int move=Persona.Move(card,cue);
                caption.Text=Persona.Styles[Persona.Style(card)]+"    ·    "+Persona.Moves[move]+"  ·  "+Brain.Faces[(int)Persona.Face(card,cue)];
                string value=Persona.Line(card,cue);
                hint.Text=card.CueLines[active]==""?"留空跟随风格，最多可写 60 字":"已自定义，清空可恢复跟随风格";
                user.Text=CharacterData.Short(input.Text,17);
                reply.Text=value;
                if(replay)stage.Play(move,Persona.Face(card,cue),value);
            }
            void Simulate(){
                var s=input.Text.Trim();if(s=="")return;
                if(card.Welcome!=""&&Persona.Hello(s,card.Name)){
                    user.Text=CharacterData.Short(s,17);reply.Text=card.Style(card.Welcome);
                    int gesture=Persona.Move(card,Cue.Return);
                    caption.Text=Persona.Styles[Persona.Style(card)]+"    ·    见面问候";
                    stage.Play(gesture,Persona.Face(card,Cue.Return),reply.Text);return;
                }
                Affect request=Persona.FaceRequest(s,card.Name);
                if(request!=Affect.Neutral){
                    user.Text=s;reply.Text="看，这是我的「"+Brain.Faces[(int)request]+"」！";
                    stage.Play(9,request,reply.Text);return;
                }
                Cue cue=Persona.Match(s,card.Name,true);
                if(cue==Cue.None){
                    user.Text=CharacterData.Short(s,17);reply.Text="这句话会交给聊天模型。可以先选一个触发场景试试。";
                    stage.Play(9);return;
                }
                scene.SelectedIndex=(int)cue;input.Text=s;ShowResult(true);
            }
            sealed class Stage:Panel {
                readonly Brain b=new Brain(new Random(18));
                readonly CatArt art=new CatArt();
                readonly Timer timer=new Timer{Interval=33};
                readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
                double previous;
                internal Stage(Companion friend,Bitmap picture,PosePack skin,int theme){
                    DoubleBuffered=true;BackColor=Paper;
                    b.Sound=false;b.Friend=friend;b.Picture=picture;b.Skin=skin;b.Theme=theme;b.SleepAfter=0;
                    timer.Tick+=delegate{
                        double now=clock.Elapsed.TotalSeconds;
                        b.Tick(Math.Min(.09,now-previous));previous=now;Invalidate();
                        if(now>=2.7&&!b.Talking)timer.Stop();
                    };
                }
                internal void Play(int pose,Affect expression=Affect.Neutral,string words=null){
                    b.Perform(pose);if(pose==9)b.Tick(2.6);
                    b.ShowFace(expression,10);b.SpeakText(words);
                    clock.Restart();previous=0;timer.Start();Invalidate();
                }
                protected override void OnPaint(PaintEventArgs e){art.Frame(e.Graphics,Width,Height,b,0,0);}
                protected override void Dispose(bool disposing){
                    if(disposing){timer.Dispose();b.Dispose();art.Dispose();}
                    base.Dispose(disposing);
                }
            }
        }
    }
}
