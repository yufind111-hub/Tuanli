using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed class ChatSettings : Form {
        readonly ComboBox modes=new ComboBox();
        readonly TextBox vt=new TextBox(),url=new TextBox(),model=new TextBox(),key=new TextBox();
        readonly Label hint=new Label(),warning=new Label();
        readonly Timer delayedSave=new Timer{Interval=850};
        readonly Button clearKey;
        readonly Control[] remote;
        readonly Label service;
        readonly OfflineLibrary library;
        readonly Button install;
        readonly Label localName;
        readonly ChatOptions settings,original;
        readonly ChatProfile profile;
        int mode;
        bool pending,discarding;
        static readonly Color Ink=Color.FromArgb(65,52,45),Teal=Color.FromArgb(31,119,104);
        internal ChatSettings(ChatOptions options,OfflineLibrary library,ChatProfile profile,Action<Form> voiceSettings=null){
            settings=options;original=options.Copy();this.library=library;this.profile=profile;
            Text="团栗 · 聊天设置";ShowInTaskbar=false;
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            StartPosition=FormStartPosition.CenterParent;
            Font=new Font("Microsoft YaHei UI",10f);
            AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(438,448);BackColor=Color.FromArgb(255,251,244);ForeColor=Ink;
            LabelAt("选择对话服务",22,18,260,29).Font=new Font(Font.FontFamily,13,FontStyle.Bold);
            if(voiceSettings!=null){
                var speech=ButtonAt("AI 语音设置",287,Color.FromArgb(220,242,234),Teal);
                speech.Name="voiceSettings";speech.SetBounds(285,13,129,33);
                speech.Click+=delegate{voiceSettings(this);};
            }
            modes.DropDownStyle=ComboBoxStyle.DropDownList;
            modes.Items.AddRange(new string[]{"本机离线    ·    在这台电脑上聊天","Open-LLM-VTuber    ·    本机服务","兼容 OpenAI 的聊天接口"});
            modes.Name="service";modes.AccessibleName="对话服务";modes.SetBounds(24,57,390,32);Controls.Add(modes);
            localName=LabelAt("",22,109,252,34);localName.Name="localName";
            localName.TextAlign=ContentAlignment.MiddleLeft;localName.ForeColor=Teal;
            install=ButtonAt("一键安装模型",280,Teal,Color.White);
            install.SetBounds(280,107,134,38);install.Name="install";
            install.Click+=delegate{
                if(!Commit())return;
                using(var picker=new OfflineDialog(library,settings.LocalId)){
                    if(picker.ShowDialog(this)!=DialogResult.OK)return;
                    var next=settings.Copy();
                    next.Mode=ChatMode.Offline;next.LocalId=picker.Selected;
                    if(!Write(next))return;
                    RefreshMode();
                    Status("已启用并保存。点「完成」就可以开始聊天。",false);
                }
            };
            service=Field("服务地址",vt,options.Vt,106);
            // 地址框让出右侧一段，放「预设」入口。三条连接字段仍留在主面板，
            // 预设只负责把它们存成可切换的几组。
            var presets=ButtonAt("预设…",346,Color.FromArgb(220,242,234),Teal);
            presets.SetBounds(346,105,68,30);presets.Name="apiPresets";
            presets.Font=new Font(Font.FontFamily,9f);
            presets.Click+=delegate{EditPresets();};
            remote=new Control[]{Field("接口地址",url,options.Url,106),url,presets,
                Field("模型名称",model,options.Model,146),model,Field("密钥（可选）",key,options.Key,186),key};
            // Field() 会把输入框摆回 292 宽，所以收窄要放在它之后。
            url.Width=220;
            vt.Name="vt";url.Name="url";model.Name="model";key.Name="key";
            key.UseSystemPasswordChar=true;
            key.Width=202;
            clearKey=ButtonAt("清除密钥",331,Color.FromArgb(239,231,221),Ink);
            clearKey.Name="clearKey";clearKey.SetBounds(331,185,83,29);
            clearKey.Font=new Font(Font.FontFamily,9f);
            clearKey.Click+=delegate{key.Clear();Commit();};
            hint.ForeColor=Color.FromArgb(100,86,75);Controls.Add(hint);
            warning.Name="saveStatus";warning.SetBounds(22,334,397,49);Controls.Add(warning);
            var guide=ButtonAt("模型下载指南",22,Color.FromArgb(220,242,234),Teal);
            guide.Width=120;guide.Name="modelGuide";
            guide.Click+=delegate{OpenGuide();};
            var done=ButtonAt("完成",288,Teal,Color.White);
            var undo=ButtonAt("撤销更改",151,Color.FromArgb(239,231,221),Ink);
            done.Name="done";undo.Name="undo";AcceptButton=done;
            done.Click+=delegate{if(Commit())DialogResult=DialogResult.OK;};
            undo.Click+=delegate{
                delayedSave.Stop();
                if(!Write(original))return;
                discarding=true;DialogResult=DialogResult.Cancel;
            };
            mode=modes.SelectedIndex=(int)options.Mode;RefreshMode();
            delayedSave.Tick+=delegate{Commit();};
            modes.SelectedIndexChanged+=delegate{
                // Flush valid edits to the previous service even when switching
                // before the debounce timer fires. Never persist invalid text.
                if(pending)Commit();
                mode=modes.SelectedIndex;RefreshMode();QueueSave();
            };
            url.TextChanged+=delegate{
                // Never carry a stored bearer token to an edited endpoint.
                key.Clear();QueueSave();
            };
            key.TextChanged+=delegate{clearKey.Enabled=key.TextLength>0;QueueSave();};
            model.TextChanged+=delegate{QueueSave();};
            vt.TextChanged+=delegate{QueueSave();};
        }
        // 预设的管理放在独立窗口里，主面板只保留一行「预设…」入口。
        // 只保存不改连接时 Selected 为 null；点了「用这条」才回填地址和模型。
        void EditPresets(){
            using(var dialog=new ApiPresetsDialog(settings.Presets)){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                var next=settings.Copy();
                next.Presets=dialog.Result;
                next.Mode=ChatMode.Compatible;
                var picked=dialog.Selected;
                if(picked!=null){next.Url=picked.Url;next.Model=picked.Model;next.Key=picked.Key;}
                if(!Write(next))return;
                if(picked==null){
                    Status("接口预设已保存，共 "+next.Presets.Count+" 条。",false);
                    return;
                }
                // 先改地址（会清空密钥），最后再写回密钥，避免刚填的 token 被清掉。
                url.Text=picked.Url;model.Text=picked.Model;key.Text=picked.Key;
                Status("已切换到「"+picked.Name+"」，点「完成」生效。",false);
            }
        }
        // Extract the embedded, self-contained page only on an explicit user click.
        // No redirects, remote scripts or downloads are needed to read the instructions.
        internal static string GuideFile(string folder){
            Directory.CreateDirectory(folder);
            byte[] bytes;
            using(var source=typeof(ChatSettings).Assembly.GetManifestResourceStream("ModelGuide.html"))
            using(var output=new MemoryStream()){
                if(source==null)throw new FileNotFoundException();
                source.CopyTo(output);bytes=output.ToArray();
            }
            string path=Path.Combine(folder,"团栗-模型下载指南.html");
            if(File.Exists(path)){
                if(new FileInfo(path).Length==bytes.Length&&
                   System.Linq.Enumerable.SequenceEqual(bytes,File.ReadAllBytes(path)))return path;
                path=Path.Combine(folder,"团栗-模型下载指南-"+Guid.NewGuid().ToString("N")+".html");
            }
            using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                file.Write(bytes,0,bytes.Length);
            return path;
        }
        void OpenGuide(){
            try{
                string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tuanli","Help");
                Process.Start(new ProcessStartInfo(GuideFile(dir)){UseShellExecute=true});
            }catch(Exception){Status("无法打开指南，请用浏览器打开安装包旁的 HTML 文件。",true);}
        }
        Button ButtonAt(string name,int x,Color bg,Color fg){
            var btn=new Button{Text=name,BackColor=bg,ForeColor=fg,FlatStyle=FlatStyle.Flat};
            btn.FlatAppearance.BorderSize=0;btn.SetBounds(x,388,126,38);Controls.Add(btn);return btn;
        }
        Label LabelAt(string name,int x,int y,int w,int h){
            var label=new Label{Text=name};label.SetBounds(x,y,w,h);Controls.Add(label);return label;
        }
        Label Field(string name,TextBox box,string text,int y){
            box.Text=text;box.AccessibleName=name;box.MaxLength=1024;
            box.SetBounds(122,y,292,30);Controls.Add(box);
            return LabelAt(name,22,y+3,100,26);
        }
        void RefreshMode(){
            int m=modes.SelectedIndex;
            install.Visible=localName.Visible=m==0;
            bool installed=library.Ready(settings.LocalId);
            localName.Text=installed?"使用中  "+library.Label(settings.LocalId):"还没安装离线模型";
            service.Visible=vt.Visible=m==1;
            foreach(var c in remote)c.Visible=m==2;
            clearKey.Visible=m==2;
            clearKey.Enabled=key.TextLength>0;
            int top=m==2?230:160;
            double scale=ClientSize.Width/438.0;
            hint.SetBounds((int)(22*scale),(int)(top*scale),(int)(399*scale),(int)((331-top)*scale));
            string note=m==0?(installed?
                "可以直接聊天。点「一键安装模型」可安装其他模型，或切回已经下载的模型。\n\n首次回复时加载模型，关掉聊天窗口会释放模型内存。":
                "点「一键安装模型」，选推荐款即可。团栗会自动准备运行库，安装好后不用联网就能聊天。\n\n选好并点击安装才会下载。只玩击掌、投喂等互动可以跳过这一步。"):
                m==1?"请先启动本机服务。团栗会发送人设和消息，长期记忆需另行授权。服务端可调用云端模型、保存历史和生成语音。清空窗口不会删除服务端记录。":
                "填写 /v1 或完整聊天地址。服务商会收到人设、消息与近期上下文。更改地址会清空密钥。";
            hint.Text=note+"\n\n连接设置与聊天记录在本机加密保存。切换服务后，旧对话仅供查看。";
            Status("重启后自动恢复，仅当前 Windows 用户可用。",false);
        }
        void Status(string message,bool error){
            warning.ForeColor=error?Color.FromArgb(166,68,54):Teal;
            warning.Text=message;
        }
        void QueueSave(){
            pending=true;
            delayedSave.Stop();delayedSave.Start();
            Status("填写完成后将自动保存…",false);
        }
        bool Write(ChatOptions next){
            try{
                ChatProfile.Validate(next);
                if(!settings.SameConnection(next)){
                    profile.Save(next);
                    settings.SetConnection(next);
                }
                pending=false;
                Status("已保存到当前 Windows 账户，下次启动自动恢复。",false);
                return true;
            }catch(ArgumentException ex){Status(ex.Message,true);}
            catch(Exception){Status("无法加密或保存设置，原有配置已保留。请检查本机账户及目录权限。",true);}
            return false;
        }
        bool Commit(){
            delayedSave.Stop();
            if(!pending)return true;
            var next=settings.Copy();
            next.Mode=(ChatMode)mode;
            if(next.Mode==ChatMode.VTuber)next.Vt=vt.Text.Trim();
            if(next.Mode==ChatMode.Compatible){
                next.Url=url.Text.Trim();next.Model=model.Text.Trim();next.Key=key.Text.Trim();
            }
            return Write(next);
        }
        protected override void OnFormClosing(FormClosingEventArgs e){
            if(!discarding&&!Commit()&&e.CloseReason==CloseReason.UserClosing){
                // Let the user close even if the disk is full. Only the last
                // successful save remains active. "完成" requires valid input.
                DialogResult=DialogResult.Cancel;
            }
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing){
            if(disposing)delayedSave.Dispose();
            base.Dispose(disposing);
        }
    }
}
