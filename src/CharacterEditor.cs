using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed partial class CharacterEditor : Form {
        static Color C(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
        static readonly Color Ink=C(0x40352D),Muted=C(0x796B60),Teal=C(0x177566),Mint=C(0xDDF2E9),Paper=C(0xFFF9F0),Soft=C(0xF4F1EB);
        readonly Character role;
        readonly ChatOptions service;
        readonly CharacterData draft;
        readonly string endpoint;
        readonly Dictionary<string,TextBox> fields=new Dictionary<string,TextBox>();
        readonly Panel[] pages=new Panel[8];
        readonly Button[] nav=new Button[8];
        readonly List<string> modelIds=new List<string>();
        readonly Label namePreview,status,sample,counter;
        readonly CheckBox remember,sendNotes,react,dated;
        readonly ComboBox presets,frequency,local;
        readonly ListBox notes;
        readonly DateTimePicker date;
        readonly Button put,remove,archive;
        readonly Label details;
        readonly CheckBox pin,privateNote,suggest;
        readonly ComboBox category,weight;
        readonly List<int> active=new List<int>();
        int editing=-1;
        bool updating,changed;
        static Label LabelAt(Control parent,string text,int x,int y,int w,int h,float size,Color fg,bool bold=false){
            var l=new Label{Text=text,ForeColor=fg,UseMnemonic=false,AutoEllipsis=true,BackColor=Color.Transparent,
                Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular),TextAlign=ContentAlignment.MiddleLeft};
            l.SetBounds(x,y,w,h);parent.Controls.Add(l);return l;
        }
        static Button ButtonAt(Control parent,string id,string text,int x,int y,int w,int h,Color bg,Color fg,Action click){
            var b=new Button{Text=text,Name=id,FlatStyle=FlatStyle.Flat,BackColor=bg,ForeColor=fg,Cursor=Cursors.Hand,
                Font=new Font("Microsoft YaHei UI",9.6f,FontStyle.Bold),UseMnemonic=false};
            b.FlatAppearance.BorderSize=0;b.SetBounds(x,y,w,h);parent.Controls.Add(b);b.Click+=delegate{click();};return b;
        }
        TextBox Field(Control parent,string id,string label,int top,int max,int height=28,int left=0,int width=512){
            LabelAt(parent,label,left,top,86,28,9.7f,Ink,true);
            var box=new TextBox{Name=id,AccessibleName=label,MaxLength=max,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle,
                Multiline=height>32,AcceptsReturn=height>32,ScrollBars=height>32?ScrollBars.Vertical:ScrollBars.None};
            box.SetBounds(left+88,top+1,width-88,height);parent.Controls.Add(box);fields[id]=box;
            return box;
        }
        static CheckBox Check(Control parent,string name,string text,bool value,int y){
            var box=new CheckBox{Name=name,Text=text,Checked=value,ForeColor=Ink,UseMnemonic=false};
            box.SetBounds(0,y,512,29);parent.Controls.Add(box);return box;
        }
        static ComboBox Choice(Control parent,string name,string title,int x,int y,int w,params string[] values){
            var box=new ComboBox{Name=name,AccessibleName=title,DropDownStyle=ComboBoxStyle.DropDownList,ForeColor=Ink,FlatStyle=FlatStyle.Standard};
            box.SetBounds(x,y,w,31);parent.Controls.Add(box);
            box.Items.AddRange(values);box.SelectedIndex=0;return box;
        }
        internal CharacterEditor(Character role,ChatOptions service,OfflineLibrary library,Bitmap avatar,PosePack skin=null,Bitmap picture=null){
            companionLibrary=library;
            currentPicture=picture;
            currentSkin=skin;
            this.role=role;this.service=service;draft=role.Data.Copy();endpoint=CharacterData.Server(service);
            Text="团栗 · 角色管理中心 · "+role.Data.Name;Name="characterEditor";
            BackColor=Color.White;ForeColor=Ink;Font=new Font("Microsoft YaHei UI",10f);
            FormBorderStyle=FormBorderStyle.FixedDialog;ShowInTaskbar=false;MaximizeBox=MinimizeBox=false;
            StartPosition=FormStartPosition.CenterScreen;AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(764,580);AutoScroll=true;
            var rail=new Panel{BackColor=Paper};rail.SetBounds(0,0,196,580);Controls.Add(rail);
            var face=new Panel();face.SetBounds(58,19,80,80);rail.Controls.Add(face);
            face.Paint+=(s,e)=>{
                var g=e.Graphics;var r=face.ClientRectangle;g.SmoothingMode=SmoothingMode.AntiAlias;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                using(var p=new GraphicsPath())using(var b=new SolidBrush(C(0xFFE8B1))){
                    p.AddEllipse(r);g.FillPath(b,p);g.SetClip(p);
                    if(avatar!=null)g.DrawImage(avatar,r);
                }
            };
            namePreview=LabelAt(rail,"",9,105,178,31,13,Ink,true);namePreview.TextAlign=ContentAlignment.MiddleCenter;
            int[] order={0,3,1,4,5,6,2,7};
            for(int i=0;i<nav.Length;i++){
                int n=order[i];
                nav[n]=ButtonAt(rail,"tab"+n,new[]{"人设与语气","记忆卡片","互动与模型","底色与铁律","记忆档案","作息与动作","情感与关系","性格卡与分享"}[n],17,151+i*43,162,38,Paper,Ink,()=>Switch(n));
                var sheet=new Panel();sheet.SetBounds(224,22,512,480);Controls.Add(sheet);pages[n]=sheet;
            }
            LabelAt(rail,"仅修改当前伙伴",11,542,174,26,9,Muted).TextAlign=ContentAlignment.MiddleCenter;
            var persona=pages[0];
            LabelAt(persona,"人设与语气",0,0,125,36,15,Ink,true);
            ButtonAt(persona,"openShelf","导入性格卡",128,0,106,34,Mint,Teal,BrowseCard);
            LabelAt(persona,"语气模板",243,4,79,28,9,Muted);
            presets=Choice(persona,"templates","语气模板",323,4,189,"自定义","温柔治愈","活泼元气","冷静理性","俏皮吐槽","古风雅致");
            LabelAt(persona,"模板只替换性格、语气和示例。每一项都能自己写。",0,39,512,25,9.2f,Muted);
            Field(persona,"name","角色名字",77,24,28,0,246);
            Field(persona,"address","怎么叫我",77,24,28,266,246);
            Field(persona,"identity","人物背景",116,260,52);
            Field(persona,"traits","性格特点",181,120);
            Field(persona,"tone","说话语气",220,180,52);
            Field(persona,"interests","兴趣爱好",285,100);
            Field(persona,"phrase","口头禅",324,40);
            Field(persona,"example","语气示例",363,120);
            Field(persona,"welcome","开场白",402,60);
            sample=LabelAt(persona,"",0,442,512,36,9.4f,Teal);
            sample.BackColor=Mint;sample.Padding=new Padding(9,0,4,0);
            Fill(draft);
            foreach(var box in fields.Values)box.TextChanged+=delegate{Preview();};
            presets.SelectedIndexChanged+=delegate{Template(presets.SelectedIndex);};
            ButtonAt(rail,"restore","恢复初始人设",22,503,152,34,Soft,Muted,()=>{
                draft.CueFaces=new int[(int)Cue.None];draft.VoiceStyle=0;draft.CueLines=Persona.BlankLines();draft.CueMoves=new int[(int)Cue.None];
                Fill(role.Defaults);FillRules(role.Defaults);SetResponses(role.Defaults);presets.SelectedIndex=0;Switch(0);Message("已恢复人设草稿，记忆不会被删除。",false);
            });
            var memory=pages[1];
            LabelAt(memory,"记忆卡片",0,0,250,36,15,Ink,true);
            counter=LabelAt(memory,"",246,4,266,29,9.6f,Teal,true);counter.TextAlign=ContentAlignment.MiddleRight;
            LabelAt(memory,"只显示活跃记忆。查找或恢复旧记录请打开「记忆档案」。",0,37,512,26,9,Muted);
            notes=new ListBox{Name="notes",AccessibleName="记忆列表",BorderStyle=BorderStyle.FixedSingle,ForeColor=Ink,
                IntegralHeight=false,HorizontalScrollbar=true};
            CardList(notes);
            notes.SetBounds(0,73,512,108);memory.Controls.Add(notes);
            details=LabelAt(memory,"",0,186,512,32,9.3f,Teal);details.BackColor=Mint;details.Padding=new Padding(8,0,0,0);
            var note=Field(memory,"note","记忆内容",231,160,53);
            LabelAt(memory,"记忆分类",0,298,82,27,9.6f,Ink,true);
            category=Choice(memory,"kind","记忆分类",88,298,156,Memo.Types);
            LabelAt(memory,"重要度",271,298,71,27,9.6f,Ink,true);
            weight=Choice(memory,"weight","重要度",350,298,162,"1 · 很低","2 · 较低","3 · 普通","4 · 重要","5 · 很重要");
            pin=Check(memory,"pin","置顶保留",false,335);pin.Width=116;
            privateNote=Check(memory,"private","仅本机，不上云，不在桌面展示",false,335);privateNote.Left=140;privateNote.Width=367;
            dated=Check(memory,"dated","日期提醒",false,370);dated.Width=110;
            date=new DateTimePicker{Name="date",AccessibleName="提醒日期",Format=DateTimePickerFormat.Custom,CustomFormat="yyyy-MM-dd",Enabled=false};
            date.SetBounds(140,371,153,30);memory.Controls.Add(date);
            LabelAt(memory,"仅在桌宠空闲时提醒",308,370,204,28,9,Muted);
            notes.SelectedIndexChanged+=delegate{
                if(updating)return;
                int index=notes.SelectedIndex;
                int selected=index<0?-1:active[index];
                if(changed&&selected!=editing&&!StoreNote()){updating=true;notes.SelectedIndex=active.IndexOf(editing);updating=false;return;}
                Pick(selected);
            };
            note.TextChanged+=delegate{if(!updating)changed=true;};
            category.SelectedIndexChanged+=delegate{if(!updating){changed=true;if(category.SelectedIndex==6)privateNote.Checked=true;UpdatePrivate();}};
            weight.SelectedIndexChanged+=delegate{if(!updating)changed=true;};
            pin.CheckedChanged+=delegate{if(!updating)changed=true;};
            privateNote.CheckedChanged+=delegate{if(!updating){changed=true;UpdatePrivate();}};
            dated.CheckedChanged+=delegate{date.Enabled=dated.Checked&&!privateNote.Checked;if(!updating)changed=true;};
            date.ValueChanged+=delegate{if(!updating)changed=true;};
            ButtonAt(memory,"newNote","新建",0,423,85,38,Soft,Ink,()=>{if(!changed||StoreNote())Pick(-1);});
            remove=ButtonAt(memory,"deleteNote","删除",94,423,85,38,C(0xFCE8E0),C(0x954938),()=>{
                if(editing<0)return;draft.Notes.RemoveAt(editing);RefreshNotes();Pick(-1);Message("删除将在保存后生效。",false);
            });
            archive=ButtonAt(memory,"archive","归档",188,423,85,38,Soft,Ink,()=>{
                if(editing<0||changed&&!StoreNote())return;draft.Notes[editing].Archived=true;
                RefreshNotes();Pick(-1);Message("保存后可以在记忆档案恢复。",false);
            });
            put=ButtonAt(memory,"addNote","添加记忆",343,423,169,38,Mint,Teal,()=>{if(StoreNote()){Pick(-1);Message("已加入草稿，点保存生效。",false);}});
            RefreshNotes();Pick(-1);
            BuildRules();BuildSchedule();BuildStatus();BuildArchive();BuildShare();
            FillExtras(draft);
            remember=Check(pages[4],"remember","启用记忆与提醒",draft.Remember,333);remember.Width=176;
            suggest=Check(pages[4],"suggest","从聊天中建议记忆，逐条确认",draft.Suggest,333);
            suggest.SetBounds(184,333,328,29);
            string destination=endpoint==""?"":service.Mode==ChatMode.VTuber?"Open-LLM-VTuber":ChatOptions.CompletionUrl(service.Url).Authority;
            sendNotes=Check(pages[4],"share","允许将相关记忆发给 "+CharacterData.Short(destination,30),endpoint!=""&&draft.ShareWith==endpoint,369);
            LabelAt(pages[4],"私密卡片始终留在本机。已归档的内容不会加入对话。\n清空聊天不会删除这里的卡片。",0,410,512,62,9.2f,Muted);
            sendNotes.Enabled=remember.Checked&&(endpoint!=""||draft.ShareWith!="");
            if(endpoint=="")sendNotes.Text=draft.ShareWith==""?"离线模式 · 不向外部服务共享":"已授权一个外部服务，取消勾选可撤销";
            if(endpoint==""&&draft.ShareWith!="")sendNotes.Checked=true;
            suggest.Enabled=remember.Checked;
            remember.CheckedChanged+=delegate{
                sendNotes.Enabled=remember.Checked&&(endpoint!=""||draft.ShareWith!="");suggest.Enabled=remember.Checked;
                if(!remember.Checked)sendNotes.Checked=false;
            };
            var preferences=pages[2];
            LabelAt(preferences,"互动与模型",0,0,205,36,15,Ink,true);
            ButtonAt(preferences,"speechOptions","桌面气泡",213,0,126,36,Mint,Teal,OpenSpeech);
            ButtonAt(preferences,"faceStudio","表情与口型",351,0,161,36,Mint,Teal,OpenFaces);
            LabelAt(preferences,"主动搭话",0,55,180,28,10,Ink,true);
            frequency=Choice(preferences,"frequency","主动搭话频率",177,55,335,"关闭","安静 · 约 15 分钟一次","日常 · 约 6 分钟一次","活泼 · 约 2 分钟一次");
            frequency.SelectedIndex=draft.Frequency;
            LabelAt(preferences,"默认使用本机台词。在「情感与关系 → 自主陪伴」可开启模型话题。",0,92,512,25,9,Muted);
            react=Check(preferences,"actions","根据聊天内容做出表情和动作",draft.Actions,134);
            LabelAt(preferences,"明确的「击掌」「陪我工作」「跳支舞」等指令始终可用。",0,164,512,25,9,Muted);
            LabelAt(preferences,"专属离线模型",0,213,175,28,10,Ink,true);
            local=Choice(preferences,"local","专属离线模型",177,213,335,"跟随聊天设置");
            modelIds.Add("");
            AddModel(library,OfflineLibrary.Original);
            foreach(var a in OfflineAsset.Models)AddModel(library,a.Id);
            LabelAt(preferences,"仅本机离线时生效。可先在聊天设置里一键安装模型。",0,250,512,27,9,Muted);
            var remote=Field(preferences,"remote","接口模型",301,180);
            remote.Enabled=service.Mode==ChatMode.Compatible;
            if(remote.Enabled&&draft.RemoteServer==endpoint)remote.Text=draft.RemoteModel;
            LabelAt(preferences,remote.Enabled?"只覆盖当前接口的模型名称，留空跟随聊天设置。":"选择兼容接口后，可为该伙伴单独指定模型名。",0,336,512,28,9,Muted);
            var privacy=LabelAt(preferences,"人设、状态和消息发给选用的服务。共享记忆需另行授权。\n使用 Open-LLM-VTuber 时，服务端的角色设定也会影响回复。",0,386,512,80,9.4f,Teal);
            privacy.BackColor=Mint;privacy.Padding=new Padding(10,0,10,0);
            status=LabelAt(this,"",224,510,290,56,9,Muted);
            var cancel=ButtonAt(this,"cancel","取消",522,519,89,39,Soft,Ink,()=>DialogResult=DialogResult.Cancel);
            ButtonAt(this,"save","保存",623,519,113,39,Teal,Color.White,Save);
            CancelButton=cancel;
            Switch(0);Preview();
            if(role.Unreadable)Message("旧设定无法读取。保存前会备份原文件。",true);
        }
        protected override void OnLoad(EventArgs e){
            base.OnLoad(e);
            var area=Screen.FromControl(this).WorkingArea;
            if(Height>area.Height||Width>area.Width){
                Size=new Size(Math.Min(Width+SystemInformation.VerticalScrollBarWidth,area.Width),Math.Min(Height,area.Height));
                CenterToScreen();
            }
        }
        void AddModel(OfflineLibrary library,string id){
            bool ok=library.Ready(id);
            if(!ok&&draft.Local!=id)return;
            local.Items.Add(library.Label(id)+(ok?"":"（未安装）"));modelIds.Add(id);
            if(draft.Local==id)local.SelectedIndex=modelIds.Count-1;
        }
        void Fill(CharacterData c){
            fields["name"].Text=c.Name;fields["address"].Text=c.Address;fields["identity"].Text=c.Identity;
            fields["traits"].Text=c.Traits;fields["tone"].Text=c.Tone;fields["interests"].Text=c.Interests;
            fields["phrase"].Text=c.Phrase;fields["example"].Text=c.Example;fields["welcome"].Text=c.Welcome;
        }
        string Value(string id){return fields[id].Text.Trim();}
        void Preview(){
            namePreview.Text=CharacterData.Short(Value("name"),8);
            sample.Text="见面时    "+(Value("address")==""?"":Value("address")+"，")+Value("welcome");
        }
        void Template(int index){
            if(index==0)return;
            string[][] choices={
                new[]{"细心、包容、善于倾听","轻声安慰，先接住感受，再给一个小建议。","累了就靠一会儿吧。要不要说说今天最难的那件事？"},
                new[]{"外向、乐观、行动力强","短句明快，真诚地夸具体的小进步。","又完成一件啦！先伸个懒腰，再一起选下一件吧。"},
                new[]{"耐心、理性、善于分析","先说重点，再给清晰可执行的步骤，少用感叹号。","可以先列两项，挑最容易完成的那件开始。"},
                new[]{"机灵、幽默、嘴硬心软","偶尔善意调侃，拿小事开玩笑，不挖苦对方。","再加班，连键盘都得申请年假啦。喝口水？"},
                new[]{"温和、知礼、有好奇心","温润简洁，偶尔带一点古意，尽量用白话。","夜色正好，且歇片刻。心里那件事，可愿与我说说？"}
            };
            var row=choices[index-1];fields["traits"].Text=row[0];fields["tone"].Text=row[1];fields["example"].Text=row[2];
        }
        void Switch(int next){
            if(next==4){
                if(changed&&!StoreNote())return;
                Pick(-1);RefreshArchive();
            }
            feelingPage.Visible=false;
            if(next==6)StatusPreview();
            for(int i=0;i<nav.Length;i++){
                nav[i].BackColor=next==i?Teal:Paper;nav[i].ForeColor=next==i?Color.White:Ink;pages[i].Visible=i==next;
            }
            if(Visible)nav[next].Focus();
            Message(next==1?"记忆保存在当前 Windows 账户。":"保存设定会保留当前伙伴的聊天记录。",false);
        }
        void Message(string text,bool red){status.ForeColor=red?C(0xA33D2D):Muted;status.Text=text;}
        void UpdatePrivate(){
            privateNote.Enabled=category.SelectedIndex!=6;
            dated.Enabled=!privateNote.Checked;
            date.Enabled=dated.Enabled&&dated.Checked;
        }
        void RefreshNotes(){
            updating=true;notes.Items.Clear();active.Clear();
            var now=DateTime.Today;
            for(int i=0;i<draft.Notes.Count;i++){
                var n=draft.Notes[i];if(!n.Active(now))continue;
                active.Add(i);notes.Items.Add(n);
            }
            counter.Text=active.Count+" 条活跃    "+(draft.Notes.Count-active.Count)+" 条归档";
            updating=false;
        }
        void Pick(int index){
            updating=true;
            if(index>=0&&!active.Contains(index))index=-1;
            editing=index;notes.SelectedIndex=active.IndexOf(index);
            var item=index<0?new Memo{Kind=5}:draft.Notes[index];
            fields["note"].Text=item.Text;dated.Checked=item.Day!="";
            date.Value=dated.Checked?DateTime.ParseExact(item.Day,"yyyy-MM-dd",CultureInfo.InvariantCulture):DateTime.Today;
            category.SelectedIndex=item.Kind;weight.SelectedIndex=item.Weight-1;
            pin.Checked=item.Pin;privateNote.Checked=item.Private;UpdatePrivate();
            details.Text=index<0?"新卡片    核心、情感及置顶卡片不会自然淡忘。":
                item.Origin+"    "+item.Created+"    清晰度 "+item.Clarity(DateTime.Today)+"%    上次提及 "+item.Seen;
            put.Text=index<0?"添加记忆":"更新这条记忆";remove.Enabled=archive.Enabled=index>=0;
            changed=updating=false;
        }
        bool StoreNote(){
            string text=Value("note");
            if(text.Length==0||editing<0&&draft.Notes.Count>=CharacterMemory.Limit){
                Switch(1);Message(text.Length==0?"请填写内容或删除所选卡片。":"记忆已满，请先删除一条。",true);return false;
            }
            var m=editing>=0?draft.Notes[editing].Copy():new Memo();
            var day=dated.Checked&&!privateNote.Checked?CharacterMemory.Day(date.Value):"";
            if(day!=m.Day){m.Notified=0;m.Eve=false;}
            m.Day=day;m.Text=text;m.Kind=editing<0&&category.SelectedIndex==5?CharacterMemory.Category(text,day):category.SelectedIndex;m.Weight=weight.SelectedIndex+1;
            m.Pin=pin.Checked;m.LocalOnly=privateNote.Checked||m.Kind==6;m.Archived=false;
            m.Seen=CharacterMemory.Day(DateTime.Today);m.Upgrade(DateTime.Today);
            var prior=CharacterMemory.Conflict(draft,m);
            if(prior!=null&&draft.Notes.IndexOf(prior)!=editing){
                if(MessageBox.Show(this,"将旧记录归档并保留新内容？\n"+prior.Text,"发现相似记忆",MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return false;
                prior.Archived=true;if(prior.Private)m.LocalOnly=true;
            }
            if(editing>=0)draft.Notes[editing]=m;else draft.Notes.Add(m);
            changed=false;RefreshNotes();return true;
        }
        void ReadProfile(){
            draft.Name=Value("name");draft.Address=Value("address");draft.Identity=Value("identity");
            draft.Traits=Value("traits");draft.Tone=Value("tone");draft.Interests=Value("interests");
            draft.Example=Value("example");draft.Phrase=Value("phrase");draft.Welcome=Value("welcome");
            draft.Actions=react.Checked;draft.Frequency=frequency.SelectedIndex;ReadExtras();
        }
        void Save(){
            if(changed&&!StoreNote())return;
            if(Value("name")==""){Switch(0);Message("请给角色起个名字。",true);fields["name"].Focus();return;}
            ReadProfile();
            draft.Remember=remember.Checked;draft.Suggest=suggest.Checked;
            draft.Local=modelIds[local.SelectedIndex];
            if(!draft.Remember)draft.ShareWith="";
            else if(!sendNotes.Checked&&(endpoint==""||endpoint==draft.ShareWith))draft.ShareWith="";
            else if(sendNotes.Checked&&endpoint!="")draft.ShareWith=endpoint;
            if(service.Mode==ChatMode.Compatible){
                draft.RemoteModel=Value("remote");draft.RemoteServer=draft.RemoteModel==""?"":endpoint;
            }
            if(!draft.NextDayCare||!draft.Remember||!draft.RecallLife||!draft.Feel)draft.ForgetConcern();
            if(!draft.Feel){draft.Irritation=draft.Comfort=draft.Feeling=0;draft.LastContact=draft.EmotionAt=draft.FeltAt=0;}
            if(draft.OpeningScope!=""&&(!draft.DesktopReplies||draft.OpeningScope!=Opening.Scope(draft,service)))draft.OpeningScope="";
            try{role.Save(draft);DialogResult=DialogResult.OK;}
            catch(InvalidDataException e){Message(e.Message,true);}
            catch(Exception){Message("未能保存，请检查本机账户或目录权限。",true);}
        }
    }
}
