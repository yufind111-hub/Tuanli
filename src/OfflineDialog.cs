using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed class OfflineDialog : Form {
        static readonly Color Teal=Color.FromArgb(23,115,100),Mint=Color.FromArgb(220,242,234),
            Ink=Color.FromArgb(64,52,44),Subtle=Color.FromArgb(104,91,81),Paper=Color.FromArgb(255,251,244);
        readonly OfflineLibrary library;
        readonly string current;
        readonly Button[] actions=new Button[OfflineAsset.Models.Length];
        readonly Button back,original;
        readonly Label status,engine;
        readonly ProgressBar progress;
        CancellationTokenSource operation;
        bool closing;
        internal string Selected{get;private set;}

        static Label Caption(Control parent,string text,int x,int y,int w,int h,Color color,float size,bool bold){
            var field=new Label{Text=text,ForeColor=color,BackColor=Color.Transparent,UseMnemonic=false,
                Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular),
                TextAlign=ContentAlignment.MiddleLeft};
            field.SetBounds(x,y,w,h);parent.Controls.Add(field);return field;
        }
        static Button ActionButton(Control parent,string title,int x,int y,int w,int h,bool primary){
            var button=new Button{Text=title,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                BackColor=primary?Teal:Mint,ForeColor=primary?Color.White:Teal,
                Font=new Font("Microsoft YaHei UI",9.5f,FontStyle.Bold)};
            button.FlatAppearance.BorderSize=0;
            button.SetBounds(x,y,w,h);parent.Controls.Add(button);return button;
        }
        internal OfflineDialog(OfflineLibrary library,string current){
            this.library=library;this.current=current;
            Name="offlineDialog";Text="团栗 · 离线模型";BackColor=Paper;ForeColor=Ink;
            FormBorderStyle=FormBorderStyle.FixedDialog;ShowInTaskbar=MinimizeBox=MaximizeBox=false;
            StartPosition=FormStartPosition.CenterParent;
            Font=new Font("Microsoft YaHei UI",10f);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(606,552);
            Caption(this,"选一个模型，安装后就能聊",21,12,558,33,Ink,14,true);
            Caption(this,"任选一款即可，第一次建议选推荐款。安装完成后会自动切换。",22,47,566,24,Subtle,9.5f,false);
            for(int i=0;i<actions.Length;i++){
                var item=OfflineAsset.Models[i];
                var card=new Panel{BackColor=i==0?Color.FromArgb(236,247,242):Color.White};
                card.SetBounds(22,82+80*i,562,72);Controls.Add(card);
                Caption(card,item.Name,12,6,222,27,Ink,10.5f,true);
                if(i==0){
                    var tag=Caption(card,"推荐",178,9,48,23,Teal,9,true);
                    tag.TextAlign=ContentAlignment.MiddleCenter;tag.BackColor=Color.FromArgb(208,236,224);
                }
                Caption(card,item.Description,12,34,300,26,Subtle,9f,false);
                var size=Caption(card,OfflineAsset.Format(item.Size),317,6,98,26,Ink,10,true);
                size.TextAlign=ContentAlignment.MiddleCenter;
                var link=new LinkLabel{Text="下载地址",TextAlign=ContentAlignment.MiddleCenter,LinkColor=Teal,
                    ActiveLinkColor=Ink,LinkBehavior=LinkBehavior.HoverUnderline,AccessibleName=item.Name+" 下载地址",Name="link-"+item.Id};
                link.SetBounds(317,34,98,26);card.Controls.Add(link);
                link.LinkClicked+=delegate{ShowLinks(item);};
                var button=ActionButton(card,"安装并使用",434,16,114,40,true);
                button.Name="install-"+item.Id;
                button.Click+=delegate{Choose(item.Id);};
                actions[i]=button;
            }
            engine=Caption(this,"",22,406,562,26,Subtle,9.3f,false);
            progress=new ProgressBar{Minimum=0,Maximum=1000,Style=ProgressBarStyle.Continuous};
            progress.SetBounds(24,440,558,9);Controls.Add(progress);
            status=Caption(this,"",22,454,566,41,Teal,9.3f,false);
            status.Name="progressText";
            original=ActionButton(this,"切回原有模型",23,500,174,36,false);
            original.Name="original";original.Click+=delegate{Choose(OfflineLibrary.Original);};
            back=ActionButton(this,"返回",468,500,115,36,false);back.Name="back";
            back.Click+=delegate{if(operation!=null)Pause();else Close();};
            UpdateButtons();
            IdleNote();
        }
        void IdleNote(){
            progress.Visible=false;status.ForeColor=Teal;
            status.Text="仅点击安装时联网。支持中断后继续下载，切换时保留原模型。";
        }
        void UpdateButtons(){
            bool busy=operation!=null;
            for(int i=0;i<actions.Length;i++){
                var model=OfflineAsset.Models[i];
                bool installed=library.Ready(model.Id),active=installed&&model.Id==current;
                var button=actions[i];
                button.Enabled=!busy&&!active;
                button.Text=active?"使用中":installed?"切换使用":OfflineLibrary.Length(library.PartPath(model))>0?"继续安装":"安装并使用";
                button.AccessibleName=model.Name+" "+button.Text;
                button.BackColor=installed?Mint:Teal;button.ForeColor=installed?Teal:Color.White;
            }
            bool originalInUse=current==OfflineLibrary.Original&&library.Ready(current);
            original.Visible=library.HasOriginal;
            original.Enabled=!busy&&!originalInUse;
            original.Text=originalInUse?"原有模型使用中":library.HasEngine?"切回原有模型":"为原模型安装运行库";
            engine.Text=library.HasEngine?"本机已有聊天运行库，无需重复下载。":
                "首次安装会自动下载约 "+OfflineAsset.Format(OfflineAsset.Engine.Size)+" 的 Windows 运行库，之后各模型共用。";
            back.Text=busy?"暂停安装":"返回";back.Enabled=true;
        }
        void Pause(){
            if(operation==null)return;
            back.Enabled=false;status.Text="正在暂停…";operation.Cancel();
        }
        protected override void OnFormClosing(FormClosingEventArgs e){
            if(operation!=null){
                closing=true;Pause();
                if(e.CloseReason==CloseReason.UserClosing)e.Cancel=true;
            }
            base.OnFormClosing(e);
        }
        async void Choose(string id){
            if(operation!=null)return;
            var running=operation=new CancellationTokenSource();
            UpdateButtons();
            status.ForeColor=Teal;status.Text="正在检查可用空间和已有文件…";
            progress.Value=0;progress.Visible=true;
            var reporter=new Progress<InstallStatus>(s=>{
                if(IsDisposed||operation!=running||running.IsCancellationRequested)return;
                double ratio=s.Total>0?Math.Min(1.0,(double)s.Done/s.Total):0;
                progress.Value=(int)(1000*ratio);
                status.Text=s.Stage+(s.Total<=1?"":"    "+(int)(100*ratio)+"%    "+OfflineAsset.Format(s.Done)+" / "+OfflineAsset.Format(s.Total));
            });
            try{
                var install=new OfflineInstall(library,running.Token,reporter);
                await Task.Run(()=>install.Install(id),running.Token);
                running.Token.ThrowIfCancellationRequested();
                Selected=id;
            }catch(OperationCanceledException){
                if(!IsDisposed)status.Text="已暂停。再次点击安装即可继续。";
            }catch(Exception e){
                if(!IsDisposed){
                    status.ForeColor=Color.FromArgb(166,68,54);
                    status.Text=e is UnauthorizedAccessException?"无法写入本机模型目录，请检查文件夹权限。":
                        e is InvalidDataException||e is IOException?e.Message:"安装未完成，请检查网络和可用空间后重试。";
                }
            }finally{
                operation=null;running.Dispose();
                if(!IsDisposed){progress.Visible=false;UpdateButtons();}
            }
            if(IsDisposed)return;
            if(closing)Close();
            else if(Selected!=null)DialogResult=DialogResult.OK;
        }
        void ShowLinks(OfflineAsset item){
            using(var links=new Form{Text="下载地址 · "+item.Name,ShowInTaskbar=false,MaximizeBox=false,MinimizeBox=false,
                StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
                BackColor=Paper,Font=Font,AutoScaleDimensions=new SizeF(96,96),AutoScaleMode=AutoScaleMode.Dpi,ClientSize=new Size(557,347)}){
                Caption(links,item.Name+"    "+OfflineAsset.Format(item.Size),19,10,510,32,Ink,12,true);
                var note=Caption(links,"自动安装时会校验文件。也可以复制地址，在浏览器中下载。",20,284,510,48,Teal,9.5f,false);
                string[] names={"魔搭 · 模型文件","Hugging Face · 备用模型文件","GitHub · Windows x64 聊天运行库"};
                string[] urls={item.Url,item.Backup,OfflineAsset.Engine.Url};
                for(int i=0;i<urls.Length;i++){
                    int y=50+i*78;
                    Caption(links,names[i],20,y,505,25,Subtle,9.5f,false);
                    var box=new TextBox{ReadOnly=true,Text=urls[i],AccessibleName=names[i],BackColor=Color.White,ForeColor=Ink};
                    box.SetBounds(22,y+29,420,30);links.Controls.Add(box);
                    var copy=ActionButton(links,"复制地址",452,y+26,83,32,false);
                    copy.Click+=delegate{
                        try{Clipboard.SetText(box.Text);note.Text="地址已复制，可以粘贴到浏览器中。";}
                        catch(System.Runtime.InteropServices.ExternalException){box.Focus();box.SelectAll();note.Text="已选中地址，可按 Ctrl+C 复制。";}
                    };
                }
                links.ShowDialog(this);
            }
        }
    }
}
