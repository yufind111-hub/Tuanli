using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed class WalkStudio:Form {
        readonly string home,id;
        readonly Color teal=Color.FromArgb(22,115,100),paper=Color.FromArgb(255,251,244);
        readonly Stopwatch time=new Stopwatch();
        readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer{Interval=32};
        readonly CancellationTokenSource cancel=new CancellationTokenSource();
        readonly Label status,summary;
        readonly Button pick,start,apply,reset;
        readonly PictureBox screen;
        readonly TrackBar seek;
        readonly NumericUpDown first,last,cycles,distance;
        readonly ComboBox direction,key;
        readonly CheckBox roam,reverse,dark,move,stabilize;
        VideoWalk draft;
        int index;
        double offset,previewTime;
        bool loading,setting,exiting;
        internal bool StartRoam {get{return roam.Checked;}}
        internal VideoWalk TakeResult(){var clip=draft;draft=null;return clip;}
        T Add<T>(string name,string text,int x,int y,int w,int h) where T:Control,new(){
            var item=new T{Name=name,Text=text,Bounds=new Rectangle(x,y,w,h),AccessibleName=text};
            Controls.Add(item);return item;
        }
        Label Note(string text,int x,int y,int w,int h){
            var note=Add<Label>("",text,x,y,w,h);note.TextAlign=ContentAlignment.MiddleLeft;return note;
        }
        Button ActionButton(string name,string text,int x,int y,int w,Action run,bool strong=false){
            var button=Add<Button>(name,text,x,y,w,36);
            button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderSize=0;
            button.ForeColor=strong?Color.White:teal;
            button.BackColor=strong?teal:Color.FromArgb(224,240,233);
            button.Cursor=Cursors.Hand;button.Click+=delegate{run();};return button;
        }
        NumericUpDown Number(string name,string label,int x,int y,int min,int max,int value){
            Note(label,x,y,91,29);
            var n=Add<NumericUpDown>(name,"",x+90,y+1,78,29);
            n.Minimum=min;n.Maximum=max;n.Value=value;n.AccessibleName=label;
            n.ValueChanged+=delegate{Changed(n);};return n;
        }
        ComboBox MenuBox(string name,string[] values,int x,int y,int width){
            var box=Add<ComboBox>(name,"",x,y,width,30);
            box.DropDownStyle=ComboBoxStyle.DropDownList;box.Items.AddRange(values);box.SelectedIndex=0;
            return box;
        }
        internal WalkStudio(string folder,string role,string title,bool on){
            home=folder;id=role;
            Text="团栗 · 视频漫游";BackColor=paper;ForeColor=Color.FromArgb(61,48,42);
            StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=false;AutoScaleMode=AutoScaleMode.None;
            Font=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
            ClientSize=new Size(852,566);
            var heading=Note("视频漫游    /    "+title,26,14,800,38);
            heading.Font=new Font(Font.FontFamily,21,FontStyle.Bold,GraphicsUnit.Pixel);
            Note("导入固定镜头、绿幕、全身原地行走的 MP4。只更改当前角色的漫游步态。",26,53,802,26);
            screen=Add<PictureBox>("preview","动作预览",26,94,420,300);
            screen.BackColor=Color.FromArgb(239,236,231);screen.Paint+=PaintClip;
            seek=Add<TrackBar>("seek","逐帧查看",22,400,428,34);
            seek.TickStyle=TickStyle.None;seek.AutoSize=false;seek.Scroll+=delegate{Pause();ShowIndex(seek.Value);};
            start=ActionButton("play","播放",26,440,82,Toggle);
            reverse=Add<CheckBox>("reverse","看反向",125,440,88,36);
            dark=Add<CheckBox>("dark","深色底",221,440,88,36);
            move=Add<CheckBox>("move","模拟移动",320,440,119,36);
            reverse.CheckedChanged+=delegate{screen.Invalidate();};
            dark.CheckedChanged+=delegate{screen.BackColor=dark.Checked?Color.FromArgb(43,48,58):Color.FromArgb(239,236,231);};
            move.CheckedChanged+=delegate{screen.Invalidate();};
            pick=ActionButton("pick","选择 MP4 视频",470,94,352,Pick,true);
            Note("支持 H.264，最长 8 秒，最多 160 MB。",470,133,355,25);
            Note("绿幕处理",470,168,97,30);
            key=MenuBox("key",new[]{"标准抠图","加强去绿","保留更多绿色"},572,169,250);
            Note("更换抠图方式后，请重新选择视频。",470,199,355,24);
            Note("原片朝向",470,236,97,30);
            direction=MenuBox("direction",new[]{"向右走","向左走"},572,237,250);
            direction.SelectedIndexChanged+=delegate{Changed(direction);};
            first=Number("first","起始帧",470,283,1,192,1);
            last=Number("last","结束帧",654,283,1,192,5);
            cycles=Number("cycles","步态周期",470,324,1,16,1);
            distance=Number("distance","周期距离",654,324,24,180,64);
            stabilize=Add<CheckBox>("stabilize","按脚步校准",470,360,140,30);
            stabilize.Checked=true;
            stabilize.CheckedChanged+=delegate{Changed(stabilize);};
            Note("左右脚各迈一步算一个周期。",470,390,352,25);
            summary=Note("",470,417,352,27);summary.ForeColor=teal;
            roam=Add<CheckBox>("roam",on?"桌面漫游已开启":"应用后开启桌面漫游",470,449,352,31);
            roam.Checked=true;roam.Enabled=!on;
            status=Note("",26,486,802,30);
            reset=ActionButton("reset","恢复原步态",26,521,150,ResetClip);
            ActionButton("cancel","取消",582,521,104,()=>Close());
            apply=ActionButton("apply","应用到角色",698,521,124,()=>Save(false),true);
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            float z=Math.Min(Native.Scale(Cursor.Position),Math.Min((area.Width-30f)/852,(area.Height-62f)/566));
            if(Math.Abs(z-1)>.01f){
                Scale(new SizeF(z,z));
                Font=new Font(Font.FontFamily,14*z,FontStyle.Regular,GraphicsUnit.Pixel);
                heading.Font=new Font(Font.FontFamily,21*z,FontStyle.Bold,GraphicsUnit.Pixel);
            }
            tick.Tick+=delegate{if(time.IsRunning&&draft!=null){previewTime=offset+time.Elapsed.TotalSeconds;ShowIndex(draft.Index(previewTime));}};
            tick.Start();AllowDrop=true;
            DragEnter+=delegate(object s,DragEventArgs e){if(!loading&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
            DragDrop+=async delegate(object s,DragEventArgs e){
                var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(files!=null&&files.Length==1)await Import(files[0]);
            };
            try{SetClip(VideoWalk.Load(home,id));}
            catch(Exception){RefreshControls();status.Text="原视频动作读取失败，请重新导入。";}
        }
        void SetClip(VideoWalk clip){
            Pause();setting=true;
            if(draft!=null)draft.Dispose();
            draft=clip;offset=0;
            if(clip!=null){
                first.Maximum=last.Maximum=clip.Count;
                first.Value=clip.First+1;last.Value=clip.Last+1;
                distance.Value=clip.Distance;cycles.Value=clip.Cycles;
                direction.SelectedIndex=clip.Left?1:0;
                stabilize.Checked=clip.Stabilize;
            }
            setting=false;RefreshControls();
            if(clip!=null){Changed(null);Toggle();}
            else status.Text="原文件不会被修改。所有处理在本机完成，不保存音轨。";
        }
        void RefreshControls(){
            bool has=draft!=null&&!loading;
            foreach(Control c in new Control[]{first,last,cycles,distance,direction,seek,start,move,reverse,apply,stabilize})c.Enabled=has;
            pick.Enabled=key.Enabled=!loading;reset.Enabled=!loading&&draft!=null;
            if(!has)summary.Text="";
            screen.Invalidate();
        }
        void Changed(Control source){
            if(setting||loading||draft==null)return;
            bool resume=source==stabilize&&time.IsRunning;
            Pause();
            int a=(int)first.Value-1,b=(int)last.Value-1;
            apply.Enabled=b-a>=3&&draft.Seconds*(b-a+1)/draft.Count/(int)cycles.Value>=.15;
            if(!apply.Enabled){status.Text="至少保留 4 帧，每个周期需达到 0.15 秒。请调整首尾帧或减少周期数。";return;}
            draft.First=a;draft.Last=b;draft.Distance=(int)distance.Value;draft.Cycles=(int)cycles.Value;
            draft.Left=direction.SelectedIndex==1;draft.Stabilize=stabilize.Checked;
            seek.Minimum=0;seek.Maximum=b;seek.Minimum=a;
            ShowIndex(source==stabilize?Math.Max(a,Math.Min(b,index)):source==last?b:a);
            if(resume)Toggle();
            var contacts=draft.Contacts;
            status.Text=!draft.Stabilize?"原速播放，按固定步频移动。反向行走会水平翻转。":
                !contacts.Reliable?"未识别到连续落脚，已保留原步态。请检查背景、朝向和完整的行走周期。":
                !draft.Tracked?"识别到 "+contacts.Steps+" 步，请把步态周期调为 "+(contacts.Steps/2)+" 后再校准。":
                String.Format("已校准 {0} 步  ·  合并 {1} 个重复帧  ·  参考周期距离 {2}  ·  反向行走会水平翻转",contacts.Steps,b-a+1-contacts.Frames.Length,contacts.SuggestedDistance);
        }
        void ShowIndex(int frame){
            index=frame;seek.Value=index;
            if(!time.IsRunning)previewTime=draft.TimeOf(index);
            summary.Text=String.Format("第 {0} / {1} 帧    ·    循环 {2:0.00} 秒",index+1,draft.Count,draft.Duration);
            screen.Invalidate();
        }
        void PaintClip(object sender,PaintEventArgs e){
            float w=screen.ClientSize.Width,h=screen.ClientSize.Height;
            if(draft==null){
                TextRenderer.DrawText(e.Graphics,loading?"正在处理…":"将绿幕 MP4 拖到这里",Font,screen.ClientRectangle,dark.Checked?Color.White:teal,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);return;
            }
            bool left=draft.Left^reverse.Checked;
            float center=w*.5f;
            if(move.Checked&&w>0){
                float lane=w*.5f;
                float along=(float)draft.TravelAt(previewTime)*h/374%(lane*2);
                if(along>=lane){along-=lane;left=!left;}
                center=w*.25f+along;
            }
            draft.Draw(e.Graphics,index,left,left?w-center:center,h*.93f,move.Checked?w*.48f:w*.91f,h*.86f);
        }
        void Pause(){time.Reset();start.Text="播放";}
        void Toggle(){
            if(time.IsRunning){Pause();return;}
            if(draft==null)return;
            offset=previewTime;
            time.Restart();start.Text="暂停";
        }
        async void Pick(){
            using(var file=new OpenFileDialog{Filter="绿幕视频 (*.mp4)|*.mp4",RestoreDirectory=true}){
                if(file.ShowDialog(this)==DialogResult.OK)await Import(file.FileName);
            }
        }
        internal async Task Import(string path){
            if(loading||exiting)return;
            Pause();loading=true;RefreshControls();status.Text="正在本地解码并去除绿幕…";
            var progress=new Progress<int>(n=>{if(!exiting&&loading)status.Text="已处理 "+n+" 帧…";});
            int mode=new[]{26,9,57}[key.SelectedIndex];
            var token=cancel.Token;
            try{
                var result=await Task.Run(()=>VideoWalk.Import(path,mode,token,((IProgress<int>)progress).Report));
                if(exiting){result.Dispose();return;}
                loading=false;SetClip(result);
            }catch(Exception ex){
                if(!exiting){
                    loading=false;RefreshControls();Changed(null);
                    status.Text=ex is InvalidDataException?ex.Message:"无法解码，请检查视频，或转为 H.264 MP4 并确认 Windows 已启用媒体功能。";
                }
            }
        }
        void ResetClip(){
            if(MessageBox.Show(this,"删除当前角色保存的视频步态，恢复原来的走路动作？","恢复原步态",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)==DialogResult.OK)Save(true);
        }
        void Save(bool clear){
            try{
                VideoWalk.Store(home,id,clear?null:draft);
                if(clear&&draft!=null){draft.Dispose();draft=null;}
                DialogResult=DialogResult.OK;
            }catch(Exception){status.Text="无法保存到本机，原设置未更改。请检查磁盘空间和权限。";}
        }
        protected override void Dispose(bool disposing){
            if(disposing&&!exiting){exiting=true;cancel.Cancel();tick.Dispose();if(draft!=null)draft.Dispose();cancel.Dispose();}
            base.Dispose(disposing);
        }
    }
}
