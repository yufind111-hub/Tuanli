using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed partial class CharacterEditor {
        void OpenDiary(){
            ReadProfile();
            var trial=draft.Copy();
            trial.Remember=remember.Checked;trial.Local=modelIds[local.SelectedIndex];
            if(service.Mode==ChatMode.Compatible){trial.RemoteModel=Value("remote");trial.RemoteServer=endpoint;}
            if(!trial.Remember||!sendNotes.Checked)trial.ShareWith="";
            else if(endpoint!="")trial.ShareWith=endpoint;
            using(var f=new DiaryStudio(trial,service,companionLibrary,true)){
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                draft.Diary=trial.Diary.Copy();
                Message("日记草稿已更新。点「保存」后生效。",false);
            }
        }

        internal sealed class DiaryStudio:Form {
            readonly CharacterData person;
            readonly DiaryBook book;
            readonly ChatOptions service;
            readonly OfflineLibrary library;
            readonly bool nested;
            readonly string scope,provider;
            readonly Button[] tabs=new Button[3],cells=new Button[42];
            readonly Panel[] sheets=new Panel[3];
            readonly Label status,month,heading,meta,events,totals,growthLine,habitLine,planLine;
            readonly Label[] amounts=new Label[8];
            readonly Panel[] fills=new Panel[8];
            readonly TextBox text;
            readonly Button local,generate,remove,done;
            readonly CheckBox enabled,learn,goals,automatic;
            readonly ComboBox time;
            DateTime date=DateTime.Today;
            bool loading,changed;
            CancellationTokenSource running;
            internal Func<bool> Persist;
            string Day {get{return CharacterMemory.Day(date);}}
            static readonly Color Clay=C(0xA44F35),Peach=C(0xFBEADF);
            internal DiaryStudio(CharacterData data,ChatOptions options,OfflineLibrary lib,bool asDraft){
                person=data;book=data.Diary;service=options.Copy();library=lib;nested=asDraft;
                scope=Opening.Scope(person,service);
                var effective=person.Effective(service);
                provider=effective.Mode==ChatMode.Offline?"本机离线 · "+(library.Ready(effective.LocalId)?library.Label(effective.LocalId):"模型未安装，可先用本机整理"):
                    effective.Mode==ChatMode.Compatible?"兼容接口 · "+ChatOptions.CompletionUrl(effective.Url).Host+" · "+effective.Model:"VTuber 暂不支持日记生成";
                Text="团栗 · "+data.Name+"的心情日记";Name="diaryStudio";
                Font=new Font("Microsoft YaHei UI",10);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
                FormBorderStyle=FormBorderStyle.FixedDialog;StartPosition=FormStartPosition.CenterParent;
                MaximizeBox=MinimizeBox=ShowInTaskbar=false;AutoScroll=true;
                BackColor=Paper;ForeColor=Ink;ClientSize=new Size(796,582);
                LabelAt(this,CharacterData.Short(data.Name,9)+"的手记",24,13,319,43,16,Ink,true);
                for(int i=0;i<3;i++){
                    int index=i;
                    tabs[i]=ButtonAt(this,"diaryTab"+i,new[]{"心情日记","情感与成长","记录设置"}[i],377+i*134,19,126,34,Paper,Teal,()=>SwitchTo(index));
                    var panel=sheets[i]=new Panel{BackColor=Color.White};
                    panel.SetBounds(21,69,754,438);Controls.Add(panel);
                }
                var p=sheets[0];
                var cal=new Panel{BackColor=C(0xF1F7F3)};
                cal.SetBounds(0,0,294,438);p.Controls.Add(cal);
                ButtonAt(cal,"prevMonth","‹",17,18,32,32,Color.White,Teal,()=>MoveMonth(-1));
                month=LabelAt(cal,"",54,18,185,32,12,Teal,true);month.TextAlign=ContentAlignment.MiddleCenter;
                ButtonAt(cal,"nextMonth","›",243,18,32,32,Color.White,Teal,()=>MoveMonth(1));
                for(int i=0;i<7;i++)
                    LabelAt(cal,"一二三四五六日"[i].ToString(),14+38*i,61,36,28,9,Muted).TextAlign=ContentAlignment.MiddleCenter;
                for(int i=0;i<42;i++){
                    int n=i;
                    cells[i]=ButtonAt(cal,"date"+i,"",14+38*(i%7),93+37*(i/7),35,34,Color.White,Ink,()=>SelectDate((DateTime)cells[n].Tag));
                }
                LabelAt(cal,"绿色为日记    杏色为待整理片段",18,317,264,28,9,Muted);
                totals=LabelAt(cal,"",18,347,260,28,9.5f,Teal,true);
                ButtonAt(cal,"today","今天",18,386,79,33,Color.White,Teal,()=>SelectDate(DateTime.Today));
                ButtonAt(cal,"last","最近记录",107,386,166,33,Mint,Teal,Last);
                heading=LabelAt(p,"",317,16,282,36,14,Ink,true);
                remove=ButtonAt(p,"deletePage","删除当天",622,18,108,32,Peach,Clay,DeletePage);
                meta=LabelAt(p,"",318,55,411,28,9.6f,Teal,true);
                text=new TextBox{Name="entry",AccessibleName="日记正文",Font=new Font("Microsoft YaHei UI",11),ForeColor=Ink,
                    Multiline=true,AcceptsReturn=true,BorderStyle=BorderStyle.None,ScrollBars=ScrollBars.Vertical,MaxLength=480,BackColor=Paper};
                text.SetBounds(319,95,410,183);p.Controls.Add(text);
                text.TextChanged+=delegate{if(!loading){changed=true;Hint("编辑中 · "+text.TextLength+" / 480 字。点右下角保存。",false);}};
                events=LabelAt(p,"",318,288,414,78,9.3f,Muted);
                local=ButtonAt(p,"compose","本机整理",318,383,123,36,Mint,Teal,()=>Compose(false));
                generate=ButtonAt(p,"writeAI","AI 写一篇",453,383,134,36,Teal,Color.White,()=>Compose(true));
                ButtonAt(p,"exportBook","导出日记",600,383,129,36,Soft,Ink,Export);
                var q=sheets[1];
                growthLine=LabelAt(q,"",24,11,710,43,13,Teal,true);
                for(int i=0;i<8;i++){
                    int x=25+365*(i%2),y=67+45*(i/2);
                    LabelAt(q,CharacterData.Axes[i],x,y,120,25,10,Ink,true);
                    amounts[i]=LabelAt(q,"",x+210,y,110,25,9.3f,Muted);amounts[i].TextAlign=ContentAlignment.MiddleRight;
                    var track=new Panel{BackColor=Soft};track.SetBounds(x,y+28,319,6);q.Controls.Add(track);
                    fills[i]=new Panel{BackColor=i==3||i==5?C(0xE89877):C(0x38977F)};track.Controls.Add(fills[i]);
                }
                LabelAt(q,"本周小目标",25,257,323,28,11,Teal,true);
                LabelAt(q,"慢慢养成的习惯",390,257,332,28,11,Teal,true);
                planLine=LabelAt(q,"",25,292,324,90,10,Ink);planLine.BackColor=Mint;planLine.Padding=new Padding(10,0,6,0);
                habitLine=LabelAt(q,"",390,292,335,90,10,Ink);habitLine.BackColor=Paper;habitLine.Padding=new Padding(10,0,6,0);
                LabelAt(q,"同一天多次互动只算一天。近 30 天出现至少 3 天的共同兴趣，会影响对话和邀请。",25,392,702,33,9.4f,Muted);
                var r=sheets[2];
                enabled=Flag(r,"tracking","按天记录互动片段与心情，晚上自动整理",book.Enabled,18);
                time=Choice(r,"hour","写日记时间",523,19,195,"18 点","19 点","20 点","21 点","22 点","23 点");
                time.SelectedIndex=book.Hour-18;
                LabelAt(r,"只记录主题和动作类别，不摘录聊天原文。错过时间会在下次运行该角色时补写。",25,54,698,28,9.2f,Muted);
                learn=Flag(r,"learn","从相处经历中学习习惯，保留原来的人设",book.Growth,88);
                goals=Flag(r,"goals","每周安排自己的小目标，空闲时偶尔发出邀请",book.Goals,126);
                automatic=Flag(r,"automatic","允许当前聊天模型自动写日记，每个角色每天最多尝试一次",DiaryWriter.Authorized(person,service),181);
                var target=LabelAt(r,CharacterData.Short(provider,58),25,222,690,33,9.7f,Teal,true);target.BackColor=Mint;
                LabelAt(r,"自动写作会向所选模型发送名字、性格、语气、表达规则、日期、心情和当天的事件类别，可能计费。不会发送日记正文、记忆卡或聊天原文。若同时允许共享记忆，对话也可参考习惯、目标与近期片段。",25,262,702,76,9.5f,Ink);
                LabelAt(r,"默认在本机整理。每个角色最多 730 个日期，满后停止新增。导出文件为明文。",25,337,701,31,9.2f,Muted);
                ButtonAt(r,"clearDiary","清空该角色日记和习惯",25,383,213,35,Peach,Clay,ClearBook);
                LabelAt(r,"不影响聊天、记忆卡和亲密度。",253,384,444,33,9.3f,Muted);
                enabled.CheckedChanged+=delegate{SyncOptions();};
                status=LabelAt(this,"",24,518,493,48,9.4f,Teal);
                var cancel=ButtonAt(this,"cancel","取消",533,525,99,37,Soft,Muted,()=>Close());
                done=ButtonAt(this,"done",nested?"确认修改":"保存",643,525,132,37,Teal,Color.White,SaveBook);
                CancelButton=cancel;
                SyncOptions();SwitchTo(0);ShowPage();
            }
            static CheckBox Flag(Control p,string id,string title,bool value,int y){
                var b=Check(p,id,title,value,y);b.Left=25;b.Width=id=="tracking"?490:695;return b;
            }
            void Hint(string s,bool error){status.Text=s;status.ForeColor=error?Clay:Teal;}
            void SyncOptions(){
                bool on=enabled.Checked&&person.Remember;
                learn.Enabled=goals.Enabled=time.Enabled=on;
                automatic.Enabled=on&&scope!="";
                book.Enabled=enabled.Checked;book.Growth=learn.Checked;book.Goals=goals.Checked;
                book.Hour=time.SelectedIndex+18;book.WritingScope=automatic.Checked&&automatic.Enabled?scope:"";
            }
            void SwitchTo(int index){
                SyncOptions();
                for(int i=0;i<3;i++){
                    sheets[i].Visible=i==index;
                    tabs[i].BackColor=i==index?Teal:Paper;tabs[i].ForeColor=i==index?Color.White:Teal;
                }
                if(index==1)ShowGrowth();
                if(index==0)Actions();
                Hint(!person.Remember?"长期记忆已关。可查看旧日记，自动记录已暂停。":
                     nested?"确认修改后，记得在角色管理中心点「保存」。":"日记随当前角色加密保存在本机。",false);
            }
            void ShowGrowth(){
                var now=DateTime.Now;
                string tendency=person.DispositionText(now);
                growthLine.Text=person.Stage+"   /   "+(person.Feel?person.HeartLabel(now):"情绪延续已关闭")+
                    (tendency==""?"":"   ·   "+tendency)+"   ·   聊天 "+book.Pages.Count(p=>p.Turns>0)+" 天";
                var values=person.Heart(now);
                for(int i=0;i<8;i++){
                    amounts[i].Text=person.Feel?values[i]+" / 100":"已关闭";
                    var holder=fills[i].Parent.ClientSize;
                    fills[i].SetBounds(0,0,holder.Width*values[i]/100,holder.Height);
                }
                var goal=person.Aim(now);
                planLine.Text=goal==null?(!person.Tracking||!book.Goals||!person.OwnLife?"需要开启记忆、日记、目标和自主生活。":"有了第一段经历后再来看看吧。"):
                    goal.Progress+"\n"+(goal.Done?"本周完成啦！下周再见。":"截至 "+goal.Until+"，空闲时自己练习。");
                string[] interests=person.HabitsAt(now);
                habitLine.Text=!book.Growth||!person.Tracking?"习惯学习已暂停。":interests.Length==0?"还在熟悉彼此。多相处几天再来看看吧。":"渐渐喜欢上了\n"+String.Join("、",interests);
            }
            void Actions(){
                var entry=book.On(Day);
                remove.Enabled=entry!=null;
                local.Enabled=entry!=null&&entry.Bits!=0;
                generate.Enabled=local.Enabled&&scope!=""&&person.Tracking;
            }
            void ShowPage(){
                loading=true;
                var first=new DateTime(date.Year,date.Month,1);
                month.Text=first.ToString("yyyy 年 M 月");
                int start=((int)first.DayOfWeek+6)%7;
                for(int i=0;i<cells.Length;i++){
                    var cell=cells[i];var d=first.AddDays(i-start);
                    cell.Visible=d.Month==first.Month;
                    if(!cell.Visible)continue;
                    cell.Tag=d;cell.Text=d.Day.ToString();
                    var page=book.On(CharacterMemory.Day(d));
                    cell.Enabled=d<=DateTime.Today;
                    cell.ForeColor=d==date?Color.White:page==null?Ink:page.Text==""?Clay:Teal;
                    cell.BackColor=d==date?Teal:page==null?Color.White:page.Text==""?Peach:C(0xCAEBDB);
                }
                totals.Text="已写 "+book.Pages.Count(p=>p.Text!="")+" 篇    ·    "+book.Pages.Count(p=>p.Text=="")+" 天待整理";
                heading.Text=date.ToString("M 月 d 日   dddd",System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
                var row=book.On(Day);
                meta.Text=row==null?"还没有日记，可以手写一篇":(row.Origin==""?"待整理":row.Origin)+(row.Mood==""?"":"    ·    "+row.Mood);
                text.Text=row==null?"":row.Text;changed=false;
                events.Text=row==null||row.Bits==0?"有互动的日子，片段会出现在这里。手写正文不会用于自动生成。":
                    "当天片段    "+CharacterData.Short(row.Summary,78);
                loading=false;Actions();
                if(book.Pages.Count>=DiaryBook.Limit)Hint("日期已满。请导出并整理旧日记。",true);
            }
            bool Store(){
                if(!changed)return true;
                if(String.IsNullOrWhiteSpace(text.Text)){
                    Hint("正文为空。需要移除整天的记录请点「删除当天」。",true);return false;
                }
                var p=book.Page(Day);if(p==null){Hint("日期已满。请先导出并整理旧日记。",true);return false;}
                p.Text=text.Text.Trim();p.Origin="手写";changed=false;return true;
            }
            void SelectDate(DateTime d){
                if(!Store())return;
                date=d.Date;ShowPage();
                if(book.Pages.Count<DiaryBook.Limit)Hint("绿色日期已有正文。修改后点右下角保存。",false);
            }
            void MoveMonth(int direction){
                var d=new DateTime(date.Year,date.Month,1);
                if(direction<0&&d.Year<1901)return;
                if(direction>0&&d.AddMonths(1)>DateTime.Today)return;
                SelectDate(d.AddMonths(direction));
            }
            void Last(){
                if(!Store())return;
                var entry=book.Pages.Where(p=>String.CompareOrdinal(p.Day,CharacterMemory.Day(DateTime.Today))<=0).OrderByDescending(p=>p.Day).FirstOrDefault();
                if(entry!=null)SelectDate(DateTime.ParseExact(entry.Day,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
            }
            bool Confirm(string body){
                return MessageBox.Show(this,body,"心情日记",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
            }
            void DeletePage(){
                if(!Confirm("移除 "+Day+" 的日记及当天片段？当天删除后不再自动补写。保存后生效。"))return;
                book.Delete(Day,DateTime.Now);ShowPage();Hint("已从草稿移除当天记录。",false);
            }
            void ClearBook(){
                if(!Confirm("清空当前角色所有日记和片段？学习到的习惯及本周进度将一起清空。保存后生效。"))return;
                book.Pages.Clear();book.Skip=CharacterMemory.Day(DateTime.Today);ShowPage();Hint("已清空日记草稿，今天不再自动记录。",false);
            }
            void Export(){
                if(!Store())return;
                if(book.Pages.Count==0){Hint("暂时没有日记。",true);return;}
                using(var save=new SaveFileDialog{Filter="Markdown 文件|*.md",Title="导出当前角色全部日记（明文，包含未保存的修改）",FileName="心情日记-"+CharacterMemory.Day(DateTime.Today)+".md"}){
                    if(save.ShowDialog(this)!=DialogResult.OK)return;
                    try{File.WriteAllText(save.FileName,book.Export(person.Name),new UTF8Encoding(true));Hint("已导出为明文，请妥善保管。",false);}
                    catch(Exception){Hint("未能导出，请选择其他文件夹。",true);}
                }
            }
            async void Compose(bool ai){
                var p=book.On(Day);if(p==null||p.Bits==0||running!=null)return;
                bool replace=!String.IsNullOrWhiteSpace(text.Text);
                if(ai){
                    if(service.Mode==ChatMode.Offline&&!library.Ready(person.Effective(service).LocalId)){
                        Hint("尚未安装离线模型。可使用本机整理，或在聊天设置安装模型。",true);return;
                    }
                    if(!Confirm(provider+"\n将提交角色名、性格、语气、表达规则、日期、心情和当天片段。仅本次，可能计费。不会发送原文。"+
                        (replace?"\n成功后会替换当前正文。":"")+"\n继续写作吗？"))return;
                }else if(replace&&!Confirm("重新整理当天片段，并替换当前正文？"))return;
                string value;
                if(!ai)value=DiaryBook.Local(person,p);
                else{
                    var job=running=new CancellationTokenSource();
                    foreach(var tab in tabs)tab.Enabled=false;
                    sheets[0].Enabled=false;done.Enabled=false;
                    Hint("正在写日记，关闭窗口可停止等待。",false);
                    try{
                        job.CancelAfter(TimeSpan.FromSeconds(service.Mode==ChatMode.Offline?85:35));
                        var temp=person.Copy();temp.Diary.WritingScope=scope;
                        value=await DiaryWriter.Generate(temp,service,p.Copy(),library,job.Token);
                        if(IsDisposed||job.IsCancellationRequested)return;
                    }catch(Exception){
                        if(!IsDisposed)Hint("没有收到可用的日记。已保留原文，可换用本机整理。",true);
                        return;
                    }finally{
                        running=null;job.Dispose();
                        if(!IsDisposed){
                            foreach(var tab in tabs)tab.Enabled=true;
                            sheets[0].Enabled=done.Enabled=true;
                        }
                    }
                }
                p.Text=value;p.Origin=ai?(service.Mode==ChatMode.Offline?"离线模型":"兼容接口"):"本机整理";
                ShowPage();Hint("请核对内容，修改后点右下角保存。",false);
            }
            void SaveBook(){
                if(!Store()){SwitchTo(0);Hint("请填写正文或删除当天记录。",true);return;}
                SyncOptions();
                if(Persist!=null&&!Persist()){Hint("保存失败，旧记录已保留。请检查磁盘空间或文件权限。",true);return;}
                DialogResult=DialogResult.OK;
            }
            protected override void OnLoad(EventArgs e){
                base.OnLoad(e);
                var area=Screen.FromControl(Owner??this).WorkingArea;
                if(Width>area.Width||Height>area.Height){
                    Size=new Size(Math.Min(area.Width,Width+SystemInformation.VerticalScrollBarWidth),Math.Min(area.Height,Height));
                    CenterToScreen();
                }
            }
            protected override void Dispose(bool disposing){
                if(disposing&&running!=null)running.Cancel();
                base.Dispose(disposing);
            }
        }
    }
}
