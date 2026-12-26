using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed class MotionStudio : Form {
        static readonly Color Paper=Color.FromArgb(250,247,241), Ink=Color.FromArgb(56,46,43),
            Teal=Color.FromArgb(24,112,101), Soft=Color.FromArgb(221,239,232), Muted=Color.FromArgb(103,96,90);
        readonly MotionLibrary library;
        readonly string toolFile;
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=33};
        readonly Stopwatch clock=new Stopwatch();
        readonly ListBox list;
        readonly ComboBox filter,category,trigger,matte;
        readonly NumericUpDown weight,scale;
        readonly CheckBox enabled,dark,full;
        readonly TextBox title,search;
        readonly Label status,details,counter,tally;
        readonly PictureBox screen;
        readonly TrackBar seek;
        readonly Button play,save,remove,show,import,decoder;
        readonly Panel root;
        readonly Font bold,heading;
        MotionItem current;
        MotionClip clip;
        CancellationTokenSource job;
        bool binding,closing;
        double offset;
        string tool;
        internal MotionItem Audition {get;private set;}
        T Make<T>(string key,string text,int x,int y,int w,int h) where T:Control,new(){
            var el=new T{Name=key,Text=text,AccessibleName=text.Length>0?text:key,AutoSize=false,Bounds=new Rectangle(x,y,w,h),ForeColor=Ink};
            root.Controls.Add(el);return el;
        }
        Label Note(string text,int x,int y,int w,int h){
            var el=Make<Label>("note",text,x,y,w,h);el.TextAlign=ContentAlignment.MiddleLeft;
            el.ForeColor=Muted;el.UseMnemonic=false;el.AutoEllipsis=true;return el;
        }
        Button Btn(string key,string text,int x,int y,int w,Action action,bool primary=false){
            var b=Make<Button>(key,text,x,y,w,35);b.FlatStyle=FlatStyle.Flat;
            b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;b.BackColor=primary?Teal:Soft;b.ForeColor=primary?Color.White:Teal;
            b.Font=bold;b.Click+=delegate{action();};return b;
        }
        ComboBox Combo(string name,int x,int y,int w,string[] choices,bool edit=false){
            var el=Make<ComboBox>(name,"",x,y,w,29);
            el.DropDownStyle=edit?ComboBoxStyle.DropDown:ComboBoxStyle.DropDownList;
            el.Items.AddRange(choices);el.SelectedIndex=0;return el;
        }
        internal MotionStudio(MotionLibrary source,string role,string home){
            library=source;toolFile=Path.Combine(home,"MotionLibrary","decoder.txt");
            if(File.Exists(toolFile)&&new FileInfo(toolFile).Length<2048)tool=File.ReadAllText(toolFile).Trim();
            Text="团栗 · 动作中心";BackColor=Paper;ForeColor=Ink;Font=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel);
            bold=new Font(Font,FontStyle.Bold);heading=new Font(Font.FontFamily,23,FontStyle.Bold,GraphicsUnit.Pixel);
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedDialog;MinimizeBox=false;MaximizeBox=false;
            StartPosition=FormStartPosition.CenterScreen;AutoScroll=true;
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            ClientSize=new Size(Math.Min(918,area.Width-32),Math.Min(626,area.Height-62));
            root=new Panel{Location=Point.Empty,Size=new Size(918,626)};Controls.Add(root);
            var head=Note("动作中心",24,12,124,38);head.Font=heading;head.ForeColor=Ink;
            var who=Note(role+"  ·  当前角色",150,15,392,34);who.Font=bold;who.ForeColor=Teal;
            matte=Combo("背景处理",567,21,180,new[]{"自动识别背景","保留透明通道","绿幕 · 标准","绿幕 · 加强","绿幕 · 保留更多绿色"});
            import=Btn("import","＋ 导入动作",758,16,136,Pick,true);
            Note("我的动作",24,65,110,26).Font=bold;
            tally=Note("",144,65,160,26);tally.TextAlign=ContentAlignment.MiddleRight;
            search=Make<TextBox>("搜索动作名称","",24,98,135,28);search.MaxLength=40;
            filter=Combo("分类筛选",166,98,138,new[]{"全部分类"});
            list=Make<ListBox>("动作列表","",24,135,280,335);
            list.BackColor=Color.White;list.BorderStyle=BorderStyle.None;list.IntegralHeight=false;
            list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=55;list.DrawItem+=DrawItem;
            list.SelectedIndexChanged+=delegate{if(!binding)SelectEntry();};
            filter.SelectedIndexChanged+=delegate{if(!binding)RefreshItems(null);};
            search.TextChanged+=delegate{if(!binding)RefreshItems(null);};
            Note("按名字搜索，或拖入文件到窗口。",24,472,284,24);
            Note("透明 GIF  /  绿幕 MP4  /  WebM\n最长 15 秒，文件不超过 160 MB。\nWebM 导入需要 FFmpeg，播放无需安装。",24,500,298,72);
            decoder=Btn("decoder","选择解码器",24,577,138,SelectTool);
            var help=Btn("help","FFmpeg 官网",170,577,134,delegate{
                try{Process.Start("https://ffmpeg.org/download.html");}catch{Message("请访问 ffmpeg.org/download.html",true);}
            });
            help.Font=Font;UpdateTool();
            screen=Make<PictureBox>("动作预览","",326,66,568,279);screen.BackColor=Color.FromArgb(235,234,225);
            screen.Paint+=PaintPreview;
            play=Btn("play","播放",326,353,78,Toggle);
            seek=Make<TrackBar>("逐帧预览","",410,357,252,28);seek.TickStyle=TickStyle.None;seek.Maximum=1;
            seek.Scroll+=delegate{if(clip!=null){Pause();offset=clip.TimeAt(seek.Value);RefreshFrame();}};
            counter=Note("",668,353,114,35);counter.TextAlign=ContentAlignment.MiddleCenter;
            dark=Make<CheckBox>("dark","深色底",801,353,93,35);
            dark.CheckedChanged+=delegate{screen.BackColor=dark.Checked?Color.FromArgb(42,50,59):Color.FromArgb(235,234,225);screen.Invalidate();};
            details=Note("",326,390,438,23);
            full=Make<CheckBox>("full","保留画布",778,389,116,26);
            full.CheckedChanged+=delegate{screen.Invalidate();};
            Note("动作名称",326,420,249,23);Note("分类  ·  可自定义",594,420,260,23);
            title=Make<TextBox>("动作名称","",326,447,255,28);title.MaxLength=40;
            category=Combo("动作分类",594,447,300,new[]{"日常","互动","对话","情绪","节日"},true);category.MaxLength=16;
            Note("触发条件",326,482,149,23);Note("权重  1 – 100",490,482,110,23);
            Note("大小  40 – 100%",606,482,139,23);
            trigger=Combo("触发条件",326,508,151,MotionItem.Names);
            weight=Make<NumericUpDown>("播放权重","",490,508,103,29);weight.Minimum=1;weight.Maximum=100;weight.Value=10;
            scale=Make<NumericUpDown>("动作大小","",606,508,123,29);scale.Minimum=40;scale.Maximum=100;scale.Value=100;
            scale.ValueChanged+=delegate{screen.Invalidate();};
            enabled=Make<CheckBox>("enabled","参与自动播放",752,504,142,33);
            status=Note("",326,539,570,32);
            trigger.SelectedIndexChanged+=delegate{if(job==null&&clip!=null)ControlsState();};
            remove=Btn("remove","移除",326,577,85,Remove);remove.BackColor=Color.FromArgb(248,226,221);remove.ForeColor=Color.FromArgb(157,63,47);
            show=Btn("show","桌面播放一次",534,577,131,AuditionNow);
            save=Btn("save","保存设置",676,577,116,Save,true);
            Btn("close","关闭",803,577,91,Close);
            AllowDrop=true;
            DragEnter+=delegate(object sender,DragEventArgs e){
                if(job==null&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;
            };
            DragDrop+=delegate(object sender,DragEventArgs e){
                var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(files!=null&&files.Length==1)Import(files[0]);else Message("每次请拖入一个文件。",true);
            };
            timer.Tick+=delegate{RefreshFrame();};
            FormClosing+=delegate(object sender,FormClosingEventArgs e){
                if(job!=null){closing=true;job.Cancel();e.Cancel=true;}
            };
            RefreshCategories();RefreshItems(null);
        }
        void UpdateTool(){decoder.Text=MotionReader.ValidTool(tool)?"更换解码器":"选择解码器";}
        void SelectTool(){
            using(var dialog=new OpenFileDialog{Title="请选择可信来源的 ffmpeg.exe，仅用于 WebM 导入",Filter="FFmpeg|ffmpeg.exe"}){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                if(!MotionReader.ValidTool(dialog.FileName)){Message("请选择本机的 ffmpeg.exe。",true);return;}
                tool=dialog.FileName;UpdateTool();
                try{Directory.CreateDirectory(Path.GetDirectoryName(toolFile));File.WriteAllText(toolFile,tool);}
                catch(Exception){Message("解码器路径仅在本次窗口中有效。",true);}
            }
        }
        void DrawItem(object sender,DrawItemEventArgs e){
            if(e.Index<0||e.Index>=list.Items.Count)return;
            var item=(MotionItem)list.Items[e.Index];var selected=(e.State&DrawItemState.Selected)!=0;
            var area=e.Bounds;
            using(var fill=new SolidBrush(selected?Soft:Color.White))e.Graphics.FillRectangle(fill,area);
            var flags=TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics,item.Name,bold,new Rectangle(10,area.Y+6,area.Width-20,21),selected?Teal:Ink,flags);
            string tip=item.Category+"  /  "+item.Label+(item.Trigger=="manual"?"":item.Enabled?"  ·  权重 "+item.Weight:"  ·  已停用");
            TextRenderer.DrawText(e.Graphics,tip,Font,new Rectangle(10,area.Y+29,area.Width-20,21),Muted,flags);
        }
        void Message(string text,bool error=false){status.Text=text;status.ForeColor=error?Color.FromArgb(156,59,38):Teal;}
        void RefreshCategories(){
            binding=true;filter.Items.Clear();filter.Items.Add("全部分类");
            foreach(var name in library.Items.Select(i=>i.Category).Distinct().OrderBy(n=>n)){
                filter.Items.Add(name);if(!category.Items.Contains(name))category.Items.Add(name);
            }
            filter.SelectedIndex=0;binding=false;
        }
        void RefreshItems(string id){
            binding=true;list.BeginUpdate();list.Items.Clear();int focus=0;
            foreach(var item in library.Items){
                if(filter.SelectedIndex>0&&item.Category!=filter.Text)continue;
                if(item.Name.IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
                if(item.Id==id)focus=list.Items.Count;
                list.Items.Add(item);
            }
            list.SelectedIndex=list.Items.Count>0?focus:-1;
            list.EndUpdate();binding=false;tally.Text=list.Items.Count+" / "+library.Items.Count+" 个";
            SelectEntry();
        }
        void SelectEntry(){
            Pause();
            if(clip!=null){clip.Dispose();clip=null;}
            offset=0;current=list.SelectedItem as MotionItem;
            title.Text=current==null?"":current.Name;
            category.Text=current==null?"日常":current.Category;
            trigger.SelectedIndex=current==null?0:Array.IndexOf(MotionItem.Keys,current.Trigger);
            weight.Value=current==null?10:current.Weight;scale.Value=current==null?100:current.Scale;full.Checked=current!=null&&current.FullCanvas;enabled.Checked=current!=null&&current.Enabled;
            details.Text="";seek.Value=0;counter.Text="";
            if(current!=null){
                try{
                    clip=library.Open(current);seek.Maximum=clip.Count-1;
                    details.Text=String.Format("{0} 帧    ·    {1:0.00} 秒    ·    {2} × {3} px    ·    本机静音播放",clip.Count,clip.Duration,clip.Size.Width,clip.Size.Height);
                    Message("同一触发条件按权重随机选择。仅手动的动作不会自动触发。");
                    Toggle();
                }catch(Exception){Message("此动作无法读取，可移除后重新导入。原动作仍然可用。",true);}
            }else Message(library.Items.Count==0?"先导入动作，预览后设置触发条件。":"没有匹配的动作。");
            screen.Invalidate();ControlsState();
        }
        void ControlsState(){
            bool free=job==null;
            foreach(Control c in new Control[]{list,filter,search,matte,decoder})c.Enabled=free;
            foreach(Control c in new Control[]{play,seek,title,category,trigger,weight,scale,full,enabled,show,save})c.Enabled=free&&clip!=null;
            weight.Enabled=enabled.Enabled=free&&clip!=null&&trigger.SelectedIndex>0;
            remove.Enabled=free&&current!=null;import.Text=free?"＋ 导入动作":"取消导入";
        }
        void PaintPreview(object sender,PaintEventArgs e){
            if(clip==null){
                var box=screen.ClientRectangle;
                TextRenderer.DrawText(e.Graphics,job!=null?"正在转换动作…":current!=null?"预览不可用":"拖入视频或 GIF",heading,
                    new Rectangle(0,99,box.Width,40),dark.Checked?Color.White:Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(e.Graphics,"导入后先预览，再绑定给当前角色",Font,
                    new Rectangle(0,147,box.Width,28),dark.Checked?Color.White:Muted,TextFormatFlags.HorizontalCenter);
                return;
            }
            try{
                float h=(screen.Height-26)*(float)scale.Value/100f,w=h*398/324;
                if(full.Checked)w=h*440/374;
                clip.Draw(e.Graphics,seek.Value,new RectangleF((screen.Width-w)/2,screen.Height-14-h,w,h),full.Checked);
            }
            catch(Exception){
                Pause();clip.Dispose();clip=null;ControlsState();Message("这一帧无法解码，请重新导入。",true);
            }
        }
        void Toggle(){
            if(clip==null)return;
            if(clock.IsRunning){Pause();return;}
            play.Text="暂停";clock.Restart();timer.Start();RefreshFrame();
        }
        void Pause(){
            if(clip!=null&&clock.IsRunning)offset=(offset+clock.Elapsed.TotalSeconds)%clip.Duration;
            clock.Reset();timer.Stop();play.Text="播放";
        }
        void RefreshFrame(){
            if(clip==null)return;
            var t=(offset+clock.Elapsed.TotalSeconds)%clip.Duration;
            seek.Value=clip.Index(t);counter.Text=(seek.Value+1)+" / "+clip.Count;
            screen.Invalidate();
        }
        void Pick(){
            if(job!=null){job.Cancel();return;}
            using(var dlg=new OpenFileDialog{Filter="视频及动图|*.mp4;*.webm;*.gif",Title="选择一个动作"}){
                if(dlg.ShowDialog(this)==DialogResult.OK)Import(dlg.FileName);
            }
        }
        internal async void Import(string path){
            if(job!=null)return;
            string ext=Path.GetExtension(path).ToLowerInvariant();
            if(ext==".webm"&&!MotionReader.ValidTool(tool)){
                SelectTool();
                if(!MotionReader.ValidTool(tool)){Message("WebM 需要 FFmpeg。也可直接导入透明 GIF 或绿幕 MP4。",true);return;}
            }
            int threshold=new[]{ext==".mp4"?24:0,0,24,10,50}[matte.SelectedIndex];
            if(ext==".mp4"&&threshold==0){Message("MP4 使用绿幕抠像，请选择绿幕模式。",true);return;}
            string name=Path.GetFileNameWithoutExtension(path).Trim();
            var entry=new MotionItem{Id=Guid.NewGuid().ToString("N"),Name=String.IsNullOrWhiteSpace(name)?"新动作":name.Substring(0,Math.Min(name.Length,40)),
                Category="日常",Trigger="manual",Weight=10,Enabled=true};
            job=new CancellationTokenSource();var token=job.Token;
            string output=null;
            Pause();ControlsState();Message("正在读取片段…");screen.Invalidate();
            try{
                output=library.Prepare(entry);
                IProgress<int> progress=new Progress<int>(n=>{if(!IsDisposed&&job!=null&&job.Token==token)Message("正在转换第 "+n+" 帧…");});
                await Task.Run(()=>MotionClip.Import(path,output,tool,threshold,token,n=>progress.Report(n)),token);
                token.ThrowIfCancellationRequested();
                library.Put(entry);output=null;
                binding=true;search.Clear();binding=false;RefreshCategories();RefreshItems(entry.Id);
                Message("已导入为「仅手动」。选好触发条件后点「保存设置」。");
            }catch(OperationCanceledException){Message("已取消导入。");}
            catch(Exception e){Message(token.IsCancellationRequested?"已取消导入。":"导入失败 · "+e.Message,true);}
            finally{
                if(output!=null)try{File.Delete(output);}catch(IOException){}catch(UnauthorizedAccessException){}
                job.Dispose();job=null;
                if(!IsDisposed){ControlsState();screen.Invalidate();if(closing)Close();}
            }
        }
        void Save(){
            if(current==null)return;
            try{
                var entry=new MotionItem{Id=current.Id,Name=title.Text.Trim(),Category=category.Text.Trim(),
                    Trigger=MotionItem.Keys[trigger.SelectedIndex],Weight=(int)weight.Value,FullCanvas=full.Checked,Scale=(int)scale.Value,Enabled=enabled.Checked};
                library.Put(entry);binding=true;search.Clear();binding=false;
                RefreshCategories();RefreshItems(entry.Id);Message("已为当前角色保存。关闭动作中心后自动生效。");
            }catch(Exception e){Message(e.Message,true);}
        }
        void Remove(){
            if(current==null||MessageBox.Show(this,"从当前角色移除「"+current.Name+"」及其缓存？原文件会保留。","移除动作",
                MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
            Pause();if(clip!=null){clip.Dispose();clip=null;}
            try{library.Remove(current);RefreshCategories();RefreshItems(null);}
            catch(Exception e){RefreshItems(null);Message("移除时发生错误 · "+e.Message,true);}
        }
        void AuditionNow(){
            if(current==null||clip==null)return;
            Audition=new MotionItem{Id=current.Id,Name=current.Name,Category=current.Category,Trigger=current.Trigger,
                Enabled=current.Enabled,Weight=current.Weight,FullCanvas=full.Checked,Scale=(int)scale.Value};
            Close();
        }
        protected override void Dispose(bool disposing){
            if(disposing){
                if(job!=null)job.Cancel();
                timer.Dispose();if(clip!=null){clip.Dispose();clip=null;}
                bold.Dispose();heading.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
