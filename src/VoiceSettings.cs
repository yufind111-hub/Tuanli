using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;

namespace Tuanli {
    internal sealed partial class VoiceSettings:Form {
        readonly VoiceProfile store;
        readonly VoiceConfig draft;
        readonly bool localAvailable;
        readonly Func<byte[],CancellationToken,Task> play;
        internal VoiceConfig Saved {get;private set;}
        readonly ComboBox source=new ComboBox(),speaker=new ComboBox();
        readonly TextBox customSpeaker=new TextBox(),url=new TextBox(),model=new TextBox(),key=new TextBox(),sample=new TextBox();
        readonly CheckBox read=new CheckBox();
        readonly NumericUpDown rate=new NumericUpDown();
        readonly Label status,privacy;
        readonly Button preview,clear,help;
        readonly Panel fields=new Panel();
        readonly Label local;
        readonly System.Windows.Forms.Timer delay=new System.Windows.Forms.Timer{Interval=750};
        readonly static Color Ink=Color.FromArgb(62,51,45),Teal=Color.FromArgb(26,117,101),
            Soft=Color.FromArgb(111,95,81),Mint=Color.FromArgb(221,242,234),Paper=Color.FromArgb(255,251,244);
        static readonly string[] codes={"claire","diana","anna","bella","alex","benjamin","charles","david"};
        static readonly string[] labels={"温柔女声   ·   claire","欢快女声   ·   diana","沉稳女声   ·   anna","热情女声   ·   bella",
            "沉稳男声   ·   alex","低沉男声   ·   benjamin","磁性男声   ·   charles","欢快男声   ·   david"};
        bool loading,dirty;
        CancellationTokenSource playing;
        // 面板里所有读写都针对「当前角色」：切换角色后再打开，看到和改到的都是它自己的绑定。
        int Provider {get{return draft.ProviderFor(role);}}

        internal VoiceSettings(VoiceProfile store,VoiceConfig current,bool localAvailable,
                               Func<byte[],CancellationToken,Task> play,bool damaged=false,string role="bob",string roleName="鲍勃",BobVoice engine=null){
            offlineEngine=engine;
            this.role=role;this.roleName=roleName;
            this.store=store;this.localAvailable=localAvailable;this.play=play;
            draft=current.Copy();Saved=current;
            Text="团栗 · AI 语音设置";ShowInTaskbar=false;StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            Font=new Font("Microsoft YaHei UI",10f);ForeColor=Ink;BackColor=Paper;
            AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(508,586);AutoScroll=true;
            LabelAt(this,"AI 语音",24,15,174,32).Font=new Font(Font.FontFamily,15,FontStyle.Bold);
            read.Name="readReplies";read.Text="自动朗读新回复";read.ForeColor=Teal;
            read.SetBounds(325,19,162,28);Controls.Add(read);
            LabelAt(this,"语音服务",24,65,88,28);
            source.Name="source";source.AccessibleName="语音服务";
            source.DropDownStyle=ComboBoxStyle.DropDownList;
            source.Items.AddRange(new[]{"本地离线  ·  普通话 / VTuber","硅基流动  ·  中文 CosyVoice","自定义  ·  兼容 OpenAI 语音接口","火山引擎  ·  豆包声音复刻 1.0 / 2.0"});
            source.SetBounds(116,63,367,30);Controls.Add(source);
            fields.SetBounds(0,106,504,300);Controls.Add(fields);
            Field("接口地址",url,"url",4,366,1024);
            Field("语音模型",model,"model",47,366,180);
            Field("API 密钥",key,"key",90,274,1024);key.UseSystemPasswordChar=true;
            clear=ButtonAt(fields,"清除","clear",400,89,82,30,false);
            clear.Click+=delegate{key.Clear();Commit();};
            LabelAt(fields,"音色",24,137,78,26);
            speaker.DropDownStyle=ComboBoxStyle.DropDownList;
            speaker.Items.AddRange(labels);
            speaker.Name="speaker";speaker.AccessibleName="音色或音色 ID";speaker.MaxLength=256;
            speaker.SetBounds(116,133,366,30);fields.Controls.Add(speaker);
            customSpeaker.Name="customSpeaker";customSpeaker.AccessibleName="音色 ID";
            customSpeaker.MaxLength=256;customSpeaker.SetBounds(116,133,366,30);fields.Controls.Add(customSpeaker);
            LabelAt(fields,"语速",24,180,78,26);
            rate.Name="rate";rate.AccessibleName="语速倍数";rate.DecimalPlaces=2;rate.Increment=.05M;
            rate.Minimum=.50M;rate.Maximum=2M;rate.SetBounds(116,176,105,30);fields.Controls.Add(rate);
            LabelAt(fields,"倍",229,179,37,26);
            help=ButtonAt(fields,"获取 API 密钥","help",337,175,145,32,false);
            help.Click+=delegate{
                try{Process.Start(new ProcessStartInfo("https://cloud.siliconflow.cn/account/ak"){UseShellExecute=true});}
                catch(Exception){ShowStatus("无法打开浏览器，请前往硅基流动控制台获取密钥。",true);}
            };
            Field("试听文本",sample,"sample",220,366,150);
            sample.Text="你好呀，我是大肥鱼。今天也一起加油吧！";
            LabelAt(fields,"试听会调用当前服务，可能产生费用。",113,256,378,29).ForeColor=Soft;
            local=LabelAt(this,"",24,130,458,228);local.ForeColor=Soft;
            privacy=LabelAt(this,"",24,404,460,60);privacy.ForeColor=Soft;
            status=LabelAt(this,"",24,470,458,59);status.Name="status";
            preview=ButtonAt(this,"试听","preview",24,530,130,38,false);
            var done=ButtonAt(this,"完成","done",354,530,128,38,true);
            AcceptButton=done;done.Click+=delegate{if(Commit())DialogResult=DialogResult.OK;};
            preview.Click+=delegate{Listen();};
            delay.Tick+=delegate{Commit();};
            BuildOffline();BuildVolc();
            source.SelectedIndex=Provider;
            read.Checked=draft.ReadFor(role);
            Populate();
            source.SelectedIndexChanged+=delegate{
                if(loading)return;
                CancelPreview();
                // Do not let an unfinished URL in a hidden form prevent
                // switching providers. Leave its last valid draft on disk.
                if(Provider==2){
                    try{draft.Custom.Check(false,false);}
                    catch(ArgumentException){draft.Custom=Saved.Custom.Copy();}
                }
                if(Provider==3){
                    try{draft.Volc.Validate();}
                    catch(ArgumentException){draft.Volc=Saved.Volc.Copy();}
                }
                draft.Role(role).Provider=source.SelectedIndex;
                loading=true;read.Checked=Provider==3&&draft.ReadFor(role);loading=false;
                Populate();Changed();
            };
            url.TextChanged+=delegate{
                if(loading)return;
                loading=true;key.Clear();read.Checked=false;loading=false;Changed();
            };
            key.TextChanged+=delegate{
                if(!loading&&key.TextLength==0)read.Checked=false;
                Changed();
            };
            model.TextChanged+=delegate{Changed();};
            customSpeaker.TextChanged+=delegate{Changed();};
            speaker.SelectedIndexChanged+=delegate{Changed();};
            rate.ValueChanged+=delegate{Changed();};
            read.CheckedChanged+=delegate{Changed();};
            sample.TextChanged+=delegate{
                if(playing!=null){CancelPreview();ShowStatus("试听已停止。",false);}
            };
            if(damaged)ShowStatus("语音设置无法解密，已关闭朗读。修改后会重新保存。",true);
            else ShowStatus("有效设置会自动加密保存到当前 Windows 账户。",false);
        }
        Label LabelAt(Control parent,string text,int x,int y,int w,int h){
            var l=new Label{Text=text,UseMnemonic=false};l.SetBounds(x,y,w,h);parent.Controls.Add(l);return l;
        }
        void Field(string caption,TextBox field,string name,int y,int w,int max){
            LabelAt(fields,caption,24,y+3,90,28);
            field.AccessibleName=caption;field.Name=name;field.MaxLength=max;
            field.SetBounds(116,y,w,30);fields.Controls.Add(field);
        }
        Button ButtonAt(Control parent,string text,string name,int x,int y,int w,int h,bool main){
            var b=new Button{Text=text,Name=name,BackColor=main?Teal:Mint,ForeColor=main?Color.White:Teal,
                FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=0;b.SetBounds(x,y,w,h);parent.Controls.Add(b);return b;
        }
        protected override void OnLoad(EventArgs e){
            base.OnLoad(e);
            var area=Screen.FromControl(Owner??this).WorkingArea;
            if(Height>area.Height-16){
                int oldHeight=ClientSize.Height;
                Height=area.Height-16;Width+=SystemInformation.VerticalScrollBarWidth;
                AutoScrollMinSize=new Size(0,oldHeight);Top=area.Top+8;
            }
        }
        void Populate(){
            loading=true;
            bool volc=Provider==3;
            preview.Enabled=true;
            offlinePanel.Visible=false;
            volcPanel.Visible=volc;privacy.Visible=!volc;
            read.Text=volc?"本角色自动朗读":"自动朗读新回复";
            if(volc){
                fields.Visible=local.Visible=false;preview.Visible=true;
                LoadVolc();loading=false;return;
            }
            bool cloud=Provider!=0,preset=Provider==1;
            var route=draft.SelectedFor(role);
            fields.Visible=preview.Visible=cloud;local.Visible=!cloud;
            local.Text=(localAvailable?"本机语音或 VTuber 服务已选用。":"当前还没有本机语音包。可以在上方选择云端服务。")+
                "\n\n使用本机合成需要另行安装语音包。选择 VTuber 对话时优先播放服务端返回的音频。\n\n仅想文字聊天时，关闭右上角的自动朗读即可。";
            privacy.Text=cloud?"开启后，所有角色的新回复都会发给所选语音服务。\n试听只发送试听文本。声音由 AI 合成，不使用麦克风。":
                "此模式不会调用单独的云端朗读接口。";
            if(!cloud&&offlineEngine!=null&&offlineEngine.Available){
                local.Visible=false;offlinePanel.Visible=preview.Visible=true;
                privacy.Text="174 种音色，按基频分成 6 档 · 试听在本机完成，无需联网。使用 VTuber 时优先播放服务端返回的音频。";
                FillOffline(false);
            }
            if(cloud){
                url.ReadOnly=model.ReadOnly=preset;
                url.Text=route.Url;model.Text=route.Model;key.Text=route.Key;
                clear.Enabled=key.TextLength>0;help.Visible=preset;
                speaker.Visible=preset;customSpeaker.Visible=!preset;
                if(preset)speaker.SelectedIndex=Math.Max(0,Array.FindIndex(codes,c=>route.Speaker==SpeechService.Cosy+":"+c));
                else customSpeaker.Text=route.Speaker;
                rate.Value=route.Speed/100M;
            }
            loading=false;
        }
        void ShowStatus(string text,bool error){
            status.Text=text;status.ForeColor=error?Color.FromArgb(162,67,49):Teal;
        }
        void Changed(){
            if(loading)return;
            CancelPreview();
            clear.Enabled=key.TextLength>0;
            if(Provider==3){
                try{draft.SetRead(role,read.Checked);}
                catch(ArgumentException ex){
                    loading=true;read.Checked=false;loading=false;
                    ShowStatus(ex.Message,true);return;
                }
            }else draft.SetRead(role,read.Checked);
            var route=draft.ProviderFor(role)==1?draft.Silicon:draft.ProviderFor(role)==2?draft.Custom:null;
            if(route!=null){
                route.Url=url.Text.Trim();route.Key=key.Text.Trim();route.Model=model.Text.Trim();
                route.Speed=(int)Math.Round(rate.Value*100M);
                // 账号与地址共用一份，音色 ID 按角色记：切角色时声线跟着换。
                draft.Role(role).Speaker=Provider==1?SpeechService.Cosy+":"+codes[Math.Max(0,speaker.SelectedIndex)]:customSpeaker.Text.Trim();
            }
            // 每一个角色各存各的；全局默认只是「没单独设置过的角色」的初始值。
            draft.Provider=draft.Role(role).Provider;
            dirty=true;delay.Stop();delay.Start();ShowStatus("正在等待输入完成…",false);
        }
        bool Commit(){
            delay.Stop();
            if(!dirty)return true;
            try{
                if(Provider==0&&draft.ReadFor(role)&&!localAvailable)
                    throw new ArgumentException("本机语音包不可用，请选择云端语音或关闭朗读。");
                store.Save(draft);Saved=draft.Copy();dirty=false;
                ShowStatus("设置已加密保存。"+(Saved.ReadFor(role)?"将自动朗读新回复。":"当前未开启自动朗读。"),false);
                return true;
            }catch(ArgumentException e){ShowStatus(e.Message,true);}
            catch(Exception){ShowStatus("无法保存语音配置，请检查账户和文件夹权限。",true);}
            return false;
        }
        async void Listen(){
            if(playing!=null){CancelPreview();ShowStatus("试听已停止。",false);return;}
            if(!Commit())return;
            bool volc=Provider==3;
            bool offline=Provider==0;
            if(offline&&(offlineEngine==null||!offlineEngine.Available))return;
            string words=(offline?audition:volc?volcSample:sample).Text.Trim();
            if(String.IsNullOrWhiteSpace(words)){ShowStatus("请输入试听文本。",true);return;}
            var job=playing=new CancellationTokenSource();
            try{
                preview.Text="停止试听";ShowStatus(offline?"本机合成中…":"正在请求语音服务…",false);
                var bytes=offline?await offlineEngine.SynthesizeAsync(words,job.Token,draft.Offline.For(role)):
                    volc?await VolcSpeech.Live.Speak(draft.Volc,SelectedReplica,words,Affect.Neutral,job.Token):
                    await CloudSpeech.Synthesize(draft.SelectedFor(role),Provider==1,words,job.Token);
                job.Token.ThrowIfCancellationRequested();
                ShowStatus("正在播放试听音频…",false);
                await play(bytes,job.Token);
                if(playing==job)ShowStatus("试听完成。"+(read.Checked?"已开启自动朗读。":"可勾选右上角自动朗读。"),false);
            }catch(Exception ex){
                if(playing==job&&!job.IsCancellationRequested)ShowStatus(ex is ArgumentException?ex.Message:offline?"本地试听失败，请检查语音包和目录写入权限。":CloudSpeech.Hint(ex),true);
            }finally{
                if(playing==job){playing=null;preview.Text="试听";}
                job.Dispose();
            }
        }
        void CancelPreview(){
            var old=playing;playing=null;
            if(old!=null){preview.Text="试听";old.Cancel();}
        }
        protected override void OnFormClosing(FormClosingEventArgs e){
            CancelPreview();
            if(!Commit()&&e.CloseReason==CloseReason.UserClosing){
                e.Cancel=MessageBox.Show(this,"更改未保存。要放弃未保存的内容并退出吗？","语音设置",
                    MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes;
            }
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing){
            if(disposing){loading=true;CancelPreview();delay.Dispose();}
            base.Dispose(disposing);
        }
    }
}
