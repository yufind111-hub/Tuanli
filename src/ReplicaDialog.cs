using System;
using System.IO;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed class ReplicaDialog:Form {
        readonly TextBox nickname=new TextBox(),speakerId=new TextBox();
        readonly ComboBox version=new ComboBox(),language=new ComboBox();
        readonly CheckBox consent=new CheckBox();
        readonly Label status,filename;
        readonly Button save,remove,query,select,train;
        readonly VolcLibrary account;
        readonly Replica original;
        readonly VolcSpeech service;
        internal Replica Result {get;private set;}
        string file;
        CancellationTokenSource operation;
        static readonly Color Teal=Color.FromArgb(26,117,101),Soft=Color.FromArgb(111,95,81);
        Label Caption(string value,int x,int y,int w,int h){
            var label=new Label{Text=value,UseMnemonic=false,ForeColor=Soft};
            label.SetBounds(x,y,w,h);Controls.Add(label);return label;
        }
        Button ActionButton(string id,string title,int x,int y,int width,bool primary=false){
            var b=new Button{Name=id,Text=title,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                BackColor=primary?Teal:Color.FromArgb(221,242,234),ForeColor=primary?Color.White:Teal};
            b.SetBounds(x,y,width,36);b.FlatAppearance.BorderSize=0;Controls.Add(b);return b;
        }
        void Field(Control input,string id,string caption,int y){
            Caption(caption,24,y+3,122,26);
            input.Name=id;input.AccessibleName=caption;input.SetBounds(147,y,321,30);Controls.Add(input);
        }
        internal ReplicaDialog(VolcLibrary library,Replica item,VolcSpeech api=null){
            original=item;account=library;service=api??VolcSpeech.Live;
            bool edit=item!=null;
            Text=edit?"管理音色 · 火山引擎":"添加音色 · 火山引擎";
            FormBorderStyle=FormBorderStyle.FixedDialog;ShowInTaskbar=MaximizeBox=MinimizeBox=false;
            StartPosition=FormStartPosition.CenterParent;
            Font=new Font("Microsoft YaHei UI",10);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            BackColor=Color.FromArgb(255,251,244);ForeColor=Color.FromArgb(62,51,45);
            AutoScroll=true;ClientSize=new Size(492,edit?566:337);
            var title=Caption(edit?"音色与录音训练":"添加音色或空白槽位",24,16,429,34);
            title.ForeColor=ForeColor;title.Font=new Font(Font.FontFamily,14,FontStyle.Bold);
            Field(nickname,"nickname","音色名称",64);nickname.MaxLength=32;
            Field(speakerId,"speakerId","Speaker ID",106);speakerId.MaxLength=256;speakerId.ReadOnly=edit;
            version.DropDownStyle=ComboBoxStyle.DropDownList;
            version.Items.AddRange(new[]{"声音复刻 2.0","声音复刻 1.0"});
            Field(version,"version","合成版本",148);
            version.SelectedIndex=edit&&item.Version==1?1:0;
            if(edit){nickname.Text=item.Name;speakerId.Text=item.Id;}
            int bottom=edit?508:280;
            save=ActionButton("save",edit?"保存":"添加",341,bottom,127,true);
            save.Click+=delegate{
                try{
                    var next=edit?original.Copy():new Replica();
                    next.Id=speakerId.Text.Trim();next.Name=nickname.Text.Trim();next.Version=version.SelectedIndex==1?1:2;
                    next.Validate();
                    if(!edit&&account.Find(next.Id)!=null)throw new ArgumentException("此音色已存在，请从列表选择「管理 / 训练」。");
                    Result=next;DialogResult=DialogResult.OK;
                }catch(ArgumentException e){Report(e.Message,true);}
            };
            var close=ActionButton("close","取消",224,bottom,106);close.DialogResult=DialogResult.Cancel;
            CancelButton=close;AcceptButton=save;
            status=Caption("",24,edit?441:197,445,edit?61:77);status.Name="result";
            if(!edit){
                Report("请从豆包语音控制台复制音色 ID。已有音色添加后即可试听。新槽位添加后，选择「管理 / 训练」上传录音。",false);
                return;
            }
            remove=ActionButton("remove","本机移除",24,bottom,111);
            remove.ForeColor=Color.FromArgb(154,59,46);remove.BackColor=Color.FromArgb(250,230,223);
            remove.Click+=delegate{
                int count=0;
                foreach(string id in account.Bindings.Values)if(id==item.Id)count++;
                if(MessageBox.Show(this,"从本机移除「"+item.Name+"」并解除 "+count+" 个角色绑定？火山引擎中的音色会保留。",
                    "移除音色",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
                    DialogResult=DialogResult.OK;
            };
            query=ActionButton("query","查询状态",24,197,116);query.Click+=delegate{Run(false);};
            Caption("查询云端训练进度和可用次数",151,204,322,28);
            select=ActionButton("choose","选择录音",24,249,116);
            filename=Caption("支持 WAV、MP3、M4A、OGG、AAC",151,256,317,26);
            filename.AutoEllipsis=true;
            select.Click+=delegate{
                using(var picker=new OpenFileDialog{Filter="音频文件|*.wav;*.mp3;*.m4a;*.ogg;*.aac",Title="选择本人或已获授权的录音"}){
                    if(picker.ShowDialog(this)!=DialogResult.OK)return;
                    file=picker.FileName;filename.Text=Path.GetFileName(file);consent.Checked=false;
                    Report("录音尚未上传。建议使用单人、无背景音乐的清晰录音，最大 10 MB。",false);
                }
            };
            language.DropDownStyle=ComboBoxStyle.DropDownList;
            language.Items.AddRange(new[]{"中文","英语","日语","西班牙语","印尼语","葡萄牙语","德语","法语"});
            language.SelectedIndex=0;Field(language,"language","录音语种",302);
            consent.Name="consent";consent.Text="这是我的声音，或我已获授权上传并复刻该声音";
            consent.SetBounds(24,345,450,32);Controls.Add(consent);
            train=ActionButton("train","上传并训练",24,389,140,true);
            train.Enabled=false;
            consent.CheckedChanged+=delegate{train.Enabled=consent.Checked&&file!=null&&operation==null;};
            train.Click+=delegate{Run(true);};
            Caption("训练可能收费，并会占用训练次数。",174,396,300,32);
            Report("已有音色无需重新训练。上传前会核对槽位并请你确认。",false);
        }
        void Report(string text,bool error){
            status.Text=text;status.ForeColor=error?Color.FromArgb(162,67,49):Teal;
        }
        void Busy(bool value){
            foreach(Control c in new Control[]{query,save,remove,language,consent,version,select,nickname})c.Enabled=!value;
            train.Enabled=!value&&file!=null&&consent.Checked;
            Controls["close"].Text=value?"停止等待":"取消";
        }
        internal static byte[] Recording(string path,out string format){
            format=Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var reader=new BinaryReader(f)){
                if(f.Length<16||f.Length>VolcSpeech.MaxSample)throw new SpeechError("请选择不超过 10 MB 的有效录音。");
                var data=reader.ReadBytes((int)f.Length);
                string header=Encoding.ASCII.GetString(data,0,12);
                bool valid=format=="wav"&&header.StartsWith("RIFF")&&header.EndsWith("WAVE")||
                    format=="m4a"&&header.Substring(4,4)=="ftyp"||format=="ogg"&&header.StartsWith("OggS")||
                    (format=="aac"||format=="mp3")&&(header.StartsWith("ID3")||data[0]==255&&(data[1]&224)==224);
                if(!valid)throw new SpeechError("录音内容与扩展名不匹配，请检查文件格式。");
                return data;
            }
        }
        async void Run(bool upload){
            if(operation!=null||upload&&(!consent.Checked||file==null))return;
            var job=operation=new CancellationTokenSource();
            Busy(true);
            bool submitted=false;
            try{
                Report("正在查询槽位…",false);
                var state=await service.Status(account,original,job.Token);
                job.Token.ThrowIfCancellationRequested();
                if(!upload){Report(state.Description,false);return;}
                if(!state.Trainable){Report(state.Description+"，暂不能训练。",true);return;}
                string format;byte[] data=Recording(file,out format);
                string note="将「"+Path.GetFileName(file)+"」上传至火山引擎。\n目标音色  "+original.Name+
                    "\nSpeaker ID  "+original.Id+"\n"+state.Description+
                    "\n\n训练可能覆盖该槽位已有的声音并产生费用。提交后关闭窗口无法撤回。确认上传并训练？";
                if(MessageBox.Show(this,note,"确认上传录音",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2)!=DialogResult.Yes){Report("已取消，没有上传录音。",false);return;}
                job.Token.ThrowIfCancellationRequested();
                submitted=true;
                Report("正在提交录音，停止等待不会撤销云端训练。",false);
                state=await service.Upload(account,original,data,format,language.SelectedIndex,job.Token);
                job.Token.ThrowIfCancellationRequested();
                Report("已提交。"+state.Description+"。稍后可查询状态。",state.Status==3);
            }catch(Exception ex){
                if(!job.IsCancellationRequested){
                    var hint=ex is ArgumentException?ex.Message:ex is IOException||ex is UnauthorizedAccessException?
                        "无法读取录音文件。":ex is OperationCanceledException?"请求超时。":CloudSpeech.Hint(ex);
                    Report(hint+(submitted?" 请先查询状态，避免重复提交。":""),true);
                }
            }finally{
                if(operation==job&&!IsDisposed){operation=null;consent.Checked=false;Busy(false);}
                job.Dispose();
            }
        }
        protected override void OnFormClosing(FormClosingEventArgs e){
            if(operation!=null)operation.Cancel();
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing){
            if(disposing&&operation!=null){var pending=operation;operation=null;pending.Cancel();}
            base.Dispose(disposing);
        }
        protected override void OnLoad(EventArgs e){
            base.OnLoad(e);
            var area=Screen.FromControl(Owner??this).WorkingArea;
            if(Height>area.Height-16){
                int h=ClientSize.Height;
                Height=area.Height-16;Width+=SystemInformation.VerticalScrollBarWidth;
                AutoScrollMinSize=new Size(0,h);Top=area.Top+8;
            }
        }
    }
}
