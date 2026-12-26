using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed partial class CharacterEditor {
        readonly DateTimePicker[] starts=new DateTimePicker[7];
        readonly ComboBox[] modes=new ComboBox[7];
        readonly CheckBox[] quiet=new CheckBox[7];
        readonly TextBox[] labels=new TextBox[7];
        readonly Label[] stats=new Label[6];
        readonly Panel[] bars=new Panel[6];
        readonly List<int> records=new List<int>();
        ComboBox cap,show;
        CheckBox useClock,feel,linkMotion,stories;
        Label relationInfo,recordInfo,activity,durationHint;
        Panel feelingPage;
        ComboBox durationChoice,thresholdChoice;
        ListBox ledger;
        Button recover,forget;
        void Header(Panel p,string title,string info){
            LabelAt(p,title,0,0,365,36,15,Ink,true);
            LabelAt(p,info,0,39,512,27,9.1f,Muted);
        }
        void BuildRules(){
            var p=pages[3];
            Header(p,"人格底色与语言铁律","底色决定怎样看待事情。铁律决定如何开口。");
            Field(p,"values","核心信念",77,180,53);
            Field(p,"likes","情感偏好",141,160,53);
            Field(p,"relation","相处方式",205,160,53);
            Field(p,"rules","语言铁律",269,240,64);
            Field(p,"forbidden","禁用表达",345,180);
            LabelAt(p,"回复上限",0,387,85,28,9.7f,Ink,true);
            cap=Choice(p,"cap","回复上限",88,387,151,"自然长度","30 字","50 字","80 字","120 字","200 字");
            Field(p,"close","亲昵称呼",387,24,28,252,260);
            var hint=LabelAt(p,"禁用表达用顿号分隔。开心或达到指定亲密度后用亲昵称呼。\n禁用词和字数会在本机检查，其他习惯由模型理解。",0,425,512,54,9f,Teal);
            hint.BackColor=Mint;hint.Padding=new Padding(8,0,4,0);
        }
        void FillRules(CharacterData c){
            fields["values"].Text=c.Values;fields["likes"].Text=c.Likes;fields["relation"].Text=c.Relation;
            fields["rules"].Text=c.Rules;fields["forbidden"].Text=c.Forbidden;fields["close"].Text=c.CloseAddress;
            cap.SelectedIndex=Array.IndexOf(CharacterData.Caps,c.Length);
        }
        void BuildSchedule(){
            var p=pages[5];
            LabelAt(p,"作息与动作",0,0,253,36,15,Ink,true);
            useClock=Check(p,"clock","开启独立作息",false,6);useClock.SetBounds(349,5,163,29);
            LabelAt(p,"按本机时间循环。每段持续到下一段开始，支持跨过午夜。",0,42,512,27,9.2f,Muted);
            LabelAt(p,"开始时间",0,83,99,26,9.4f,Muted,true);
            LabelAt(p,"时段名称",109,83,100,26,9.4f,Muted,true);
            LabelAt(p,"活动",257,83,110,26,9.4f,Muted,true);
            LabelAt(p,"勿扰",443,83,69,26,9.4f,Muted,true);
            for(int n=0;n<7;n++){
                int y=116+n*42;
                starts[n]=new DateTimePicker{Name="start"+n,AccessibleName="开始时间 "+(n+1),Format=DateTimePickerFormat.Custom,
                    CustomFormat="HH:mm",ShowUpDown=true};
                starts[n].SetBounds(0,y,94,28);p.Controls.Add(starts[n]);
                labels[n]=new TextBox{Name="period"+n,AccessibleName="时段名称 "+(n+1),MaxLength=12,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};
                labels[n].SetBounds(109,y,132,27);p.Controls.Add(labels[n]);
                modes[n]=Choice(p,"activity"+n,"活动 "+(n+1),257,y,154,Routine.Modes);
                quiet[n]=Check(p,"quiet"+n,"",false,y);quiet[n].SetBounds(452,y,45,27);quiet[n].AccessibleName="勿扰 "+(n+1);
            }
            linkMotion=Check(p,"motion","空闲时做对应动作",true,412);linkMotion.Width=275;
            ButtonAt(p,"standard","恢复默认作息",350,408,162,32,Mint,Teal,()=>FillClock(Routine.Standard()));
            LabelAt(p,"勿扰时暂停主动搭话和提醒。固定姿势优先，缺少动作时使用待机。",0,445,512,33,9,Muted);
        }
        void FillClock(Routine[] times){
            for(int n=0;n<7;n++){
                var t=times[n];starts[n].Value=DateTime.Today.AddMinutes(t.Minute);labels[n].Text=t.Name;
                modes[n].SelectedIndex=t.Mode;quiet[n].Checked=t.Quiet;
            }
        }
        void BuildStatus(){
            var p=pages[6];LabelAt(p,"情感与关系",0,0,209,36,15,Ink,true);
            LabelAt(p,"聊天和互动都会积累默契。进入「自主陪伴」查看活动记录。",0,39,512,27,9.1f,Muted);
            ButtonAt(p,"ownLife","自主陪伴",239,0,134,34,Teal,Color.White,OpenCompanion);
            ButtonAt(p,"editStates","状态规则",386,0,126,34,Mint,Teal,()=>{p.Visible=false;feelingPage.Visible=true;});
            relationInfo=LabelAt(p,"",0,77,512,67,10.4f,Teal,true);
            relationInfo.Padding=new Padding(12,0,4,0);relationInfo.BackColor=Mint;
            string[] titles={"精力","心情","饱腹度","亲密度","困倦度","玩耍欲"};
            for(int i=0;i<6;i++){
                int x=(i%2)*266,y=163+(i/2)*55;
                LabelAt(p,titles[i],x,y,109,24,9.6f,Ink,true);
                stats[i]=LabelAt(p,"",x+110,y,130,24,9.3f,Muted);stats[i].TextAlign=ContentAlignment.MiddleRight;
                var rail=new Panel{BackColor=Soft};rail.SetBounds(x,y+29,240,7);p.Controls.Add(rail);
                bars[i]=new Panel{BackColor=i==3?C(0xDA8C7B):Teal};rail.Controls.Add(bars[i]);
            }
            activity=LabelAt(p,"",0,331,512,32,9.5f,Ink);
            feel=Check(p,"feel","让心情延续，随亲密度调整语气和称呼",true,371);
            stories=Check(p,"stories","空闲时偶尔提起共同回忆，提前一晚关心计划",true,405);
            durationHint=LabelAt(p,"",0,445,512,31,9,Muted);
            feelingPage=new Panel{BackColor=Color.White,Visible=false,Bounds=p.Bounds};Controls.Add(feelingPage);
            var q=feelingPage;
            Header(q,"状态规则","按当前情绪选择一条说话习惯。平静但困倦时，使用困倦规则。");
            for(int n=0;n<7;n++)Field(q,"response"+n,n==6?"困倦":CharacterData.Feelings[n],75+n*41,100);
            LabelAt(q,"持续时间",0,368,83,28,9.6f,Ink,true);
            durationChoice=Choice(q,"duration","持续时间",88,368,130,"15 分钟","30 分钟","45 分钟","60 分钟","120 分钟");
            LabelAt(q,"亲昵称呼",240,368,88,28,9.6f,Ink,true);
            thresholdChoice=Choice(q,"threshold","亲昵称呼阈值",328,368,184,"渐渐熟悉 · 25","好朋友 · 100","默契拍档 · 200","心有灵犀 · 450");
            ButtonAt(q,"resetStates","恢复默认规则",0,423,155,38,Soft,Ink,()=>SetResponses(new CharacterData()));
            ButtonAt(q,"backStates","返回关系页",352,423,160,38,Mint,Teal,()=>Switch(6));
        }
        void SetResponses(CharacterData c){
            for(int n=0;n<7;n++)fields["response"+n].Text=c.Responses[n];
            durationChoice.SelectedIndex=Array.IndexOf(CharacterData.Durations,c.FeelingMinutes);
            thresholdChoice.SelectedIndex=Array.IndexOf(CharacterData.Thresholds,c.NicknameBond);
        }
        void StatusPreview(){
            ReadProfile();
            durationHint.Text="心情约持续 "+draft.FeelingMinutes+" 分钟。私密卡片不会出现在桌面气泡里。";
            var now=DateTime.Now;var care=draft.Live??new Care();var current=draft.At(now);
            int[] values={care.Power,care.Joy,care.Food,draft.Bond,draft.Sleepy(now),draft.Playful(now)};
            for(int i=0;i<6;i++){
                stats[i].Text=values[i]+(i==3?" 点":" / 100");
                double scale=i==3?450:100;
                bars[i].SetBounds(0,0,(int)(Math.Min(1,values[i]/scale)*240),7);
            }
            relationInfo.Text=draft.Stage+"    ·    "+draft.ToneAt(now)+"\n"+
                (draft.FirstDay==""?"等一次新的相遇":draft.FirstDay+" 开始记录")+"    ·    聊过 "+draft.Chats+" 次";
            activity.Text=current==null?"当前未开启独立作息":"当前    "+current.Name+"    ·    "+Routine.Modes[current.Mode]+(current.Quiet?"    ·    勿扰中":"");
        }
        void FillExtras(CharacterData c){
            FillRules(c);FillClock(c.Clock);SetResponses(c);
            feel.Checked=c.Feel;stories.Checked=c.RecallLife;useClock.Checked=c.UseClock;linkMotion.Checked=c.LinkMotion;
        }
        void ReadExtras(){
            for(int n=0;n<7;n++)draft.Responses[n]=Value("response"+n);
            draft.FeelingMinutes=CharacterData.Durations[durationChoice.SelectedIndex];
            draft.NicknameBond=CharacterData.Thresholds[thresholdChoice.SelectedIndex];
            draft.Values=Value("values");draft.Likes=Value("likes");draft.Relation=Value("relation");
            draft.Rules=Value("rules");draft.Forbidden=Value("forbidden");draft.CloseAddress=Value("close");
            draft.Length=CharacterData.Caps[cap.SelectedIndex];draft.Feel=feel.Checked;draft.RecallLife=stories.Checked;
            draft.UseClock=useClock.Checked;draft.LinkMotion=linkMotion.Checked;
            for(int i=0;i<7;i++)draft.Clock[i]=new Routine{Minute=starts[i].Value.Hour*60+starts[i].Value.Minute,
                Name=labels[i].Text.Trim(),Mode=modes[i].SelectedIndex,Quiet=quiet[i].Checked};
        }
        static void CardList(ListBox list){
            list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=27;
            list.HorizontalScrollbar=false;list.BorderStyle=BorderStyle.None;list.BackColor=Color.White;
            list.HandleCreated+=delegate{using(var g=list.CreateGraphics())list.ItemHeight=(int)Math.Round(27*g.DpiY/96);};
            list.DrawItem+=(sender,e)=>{
                if(e.Index<0||e.Index>=list.Items.Count)return;
                var card=(Memo)list.Items[e.Index];var r=e.Bounds;
                float k=e.Graphics.DpiX/96;int pad=(int)(8*k),tag=(int)(72*k),state=(int)(77*k);
                bool selected=(e.State&DrawItemState.Selected)!=0;
                var now=DateTime.Today;string kind=(card.Pin?"★ ":"")+Memo.Types[card.Kind];
                using(var fill=new SolidBrush(selected?Mint:(e.Index%2==0?C(0xFAF8F4):Color.White)))
                    e.Graphics.FillRectangle(fill,r);
                var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
                TextRenderer.DrawText(e.Graphics,kind,e.Font,new Rectangle(r.X+pad,r.Y,tag,r.Height),card.Private?C(0xA54C45):Teal,flags);
                TextRenderer.DrawText(e.Graphics,card.Description.Replace("\n"," ").Replace("\r",""),e.Font,
                    new Rectangle(r.X+tag+pad,r.Y,Math.Max(1,r.Width-tag-state-2*pad),r.Height),Ink,flags);
                TextRenderer.DrawText(e.Graphics,card.Private?"仅本机":card.State(now),e.Font,
                    new Rectangle(r.Right-state-pad,r.Y,state,r.Height),Muted,flags|TextFormatFlags.Right);
            };
        }
        void BuildArchive(){
            var p=pages[4];Header(p,"记忆档案","全量保存在此处，每位伙伴最多 512 张。归档不会删除原文。");
            var search=Field(p,"search","搜索内容",76,160,28,0,340);
            show=Choice(p,"filter","筛选档案",355,76,157,"全部卡片","仅归档","仅活跃","仅本机","置顶");
            ledger=new ListBox{Name="ledger",AccessibleName="全部记忆",IntegralHeight=false,HorizontalScrollbar=true,BorderStyle=BorderStyle.FixedSingle,ForeColor=Ink};
            CardList(ledger);
            ledger.SetBounds(0,115,512,108);p.Controls.Add(ledger);
            recordInfo=LabelAt(p,"",0,231,512,36,9.2f,Teal);
            recover=ButtonAt(p,"recover","恢复",0,276,145,36,Mint,Teal,()=>ChangeRecord(false));
            forget=ButtonAt(p,"forget","彻底删除",161,276,126,36,C(0xFCE8E0),C(0x954938),()=>ChangeRecord(true));
            LabelAt(p,"更改在点保存后生效",313,277,199,32,9,Muted);
            related=LabelAt(p,"",0,406,512,68,9.1f,Teal);related.BackColor=Mint;related.Padding=new Padding(10,0,8,0);
            ledger.SelectedIndexChanged+=delegate{DescribeRecord();};
            search.TextChanged+=delegate{RefreshArchive();};show.SelectedIndexChanged+=delegate{RefreshArchive();};
        }
        Label related;
        void DescribeRecord(){
            related.Text="关联记忆\n选择一张卡片，查看提到相同事物的活跃记忆。";
            int i=ledger.SelectedIndex;recover.Enabled=forget.Enabled=i>=0;
            if(i<0){recordInfo.Text="找到 "+records.Count+" 条。选择一条查看来源、日期和清晰度。";return;}
            var m=draft.Notes[records[i]];recover.Text=m.Active(DateTime.Today)?"编辑卡片":"恢复并置顶";
            var links=CharacterMemory.Neighbors(draft.Notes,m,DateTime.Today).Take(2).Select(n=>"· "+CharacterData.Short(n.Description,31)).ToArray();
            related.Text="关联记忆\n"+(m.Private?"仅本机卡片不参与关联。":links.Length==0?"暂时没有清晰的相关片段。":String.Join("\n",links));
            recordInfo.Text=m.Origin+"    "+m.Created+"    重要度 "+m.Weight+"/5    清晰度 "+m.Clarity(DateTime.Today)+"%";
        }
        void RefreshArchive(){
            ledger.Items.Clear();records.Clear();
            for(int i=draft.Notes.Count-1;i>=0;i--){
                var m=draft.Notes[i];bool current=m.Active(DateTime.Today);int f=show.SelectedIndex;
                if(f==1&&current||f==2&&!current||f==3&&!m.Private||f==4&&!m.Pin||
                    m.Description.IndexOf(Value("search"),StringComparison.OrdinalIgnoreCase)<0)continue;
                records.Add(i);ledger.Items.Add(m);
            }
            DescribeRecord();
        }
        void ChangeRecord(bool delete){
            int i=ledger.SelectedIndex;if(i<0)return;
            int index=records[i];var m=draft.Notes[index];
            if(delete){
                if(MessageBox.Show(this,"确定删除这张卡片？保存后将无法恢复。","删除记忆",MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
                draft.Notes.RemoveAt(index);RefreshArchive();RefreshNotes();Pick(-1);return;
            }
            if(!m.Active(DateTime.Today)){
                var old=CharacterMemory.Conflict(draft,m);
                if(old!=null){
                    if(MessageBox.Show(this,"恢复时会归档当前记录\\n"+old.Text,"确认恢复",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                    old.Archived=true;if(old.Private)m.LocalOnly=true;
                }
                m.Pin=true;m.Archived=false;m.Seen=CharacterMemory.Day(DateTime.Today);
            }
            RefreshNotes();Pick(index);Switch(1);
        }
    }
}
