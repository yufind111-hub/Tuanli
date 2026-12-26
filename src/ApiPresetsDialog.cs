using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Tuanli {
    // 管理「兼容 OpenAI」的接口预设。名称只是标签，真正发请求的仍是地址 / 模型 / 密钥。
    internal sealed class ApiPresetsDialog : Form {
        readonly ListBox list=new ListBox();
        readonly TextBox name=new TextBox(),url=new TextBox(),model=new TextBox(),key=new TextBox();
        readonly Label status=new Label();
        readonly List<ApiPreset> presets=new List<ApiPreset>();
        int showing=-1;
        static readonly Color Ink=Color.FromArgb(65,52,45),Teal=Color.FromArgb(31,119,104);
        static readonly Color Soft=Color.FromArgb(100,86,75);
        internal ApiPreset Selected;

        internal ApiPresetsDialog(List<ApiPreset> source){
            Text="团栗 · 接口预设";ShowInTaskbar=false;
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            StartPosition=FormStartPosition.CenterParent;
            Font=new Font("Microsoft YaHei UI",10f);
            AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(420,500);BackColor=Color.FromArgb(255,251,244);ForeColor=Ink;
            if(source!=null)foreach(var preset in source)presets.Add(preset.Clone());
            var title=LabelAt("接口预设",14,16,300,28);
            title.Font=new Font(Font.FontFamily,13,FontStyle.Bold);
            LabelAt("给每个服务商存一组地址 / 模型 / 密钥，用的时候直接切。最多 "+ChatProfile.MaxPresets+" 条。",
                14,44,392,34).ForeColor=Soft;
            list.Name="presetList";list.AccessibleName="接口预设列表";
            list.SetBounds(14,82,392,116);list.IntegralHeight=false;
            Controls.Add(list);
            Field("名称",name,212);
            Field("地址",url,248);
            Field("模型",model,284);
            Field("密钥",key,320);
            key.UseSystemPasswordChar=true;
            name.MaxLength=40;url.MaxLength=1024;model.MaxLength=1024;key.MaxLength=1024;
            url.AccessibleName="预设地址";model.AccessibleName="预设模型";key.AccessibleName="预设密钥";
            name.Name="presetName";url.Name="presetUrl";model.Name="presetModel";key.Name="presetKey";
            name.TextChanged+=delegate{ClearStatus();};
            var add=ButtonAt("新增",14,358,124,32,Teal,Color.White);
            var update=ButtonAt("更新选中",148,358,124,32,Color.FromArgb(220,242,234),Teal);
            var remove=ButtonAt("删除选中",282,358,124,32,Color.FromArgb(239,231,221),Ink);
            add.Name="presetAdd";update.Name="presetUpdate";remove.Name="presetRemove";
            add.Click+=delegate{Add();};
            update.Click+=delegate{ApplyEdit();};
            remove.Click+=delegate{Remove();};
            status.SetBounds(14,394,392,34);status.ForeColor=Teal;Controls.Add(status);
            var pick=ButtonAt("用这条",14,434,124,38,Teal,Color.White);
            var save=ButtonAt("保存并关闭",148,434,124,38,Color.FromArgb(220,242,234),Teal);
            var cancel=ButtonAt("取消",282,434,124,38,Color.FromArgb(239,231,221),Ink);
            pick.Name="presetUse";save.Name="presetSave";cancel.Name="presetCancel";
            pick.Click+=delegate{Use();};
            save.Click+=delegate{if(Flush()){Selected=null;DialogResult=DialogResult.OK;}};
            cancel.Click+=delegate{DialogResult=DialogResult.Cancel;};
            AcceptButton=save;
            list.SelectedIndexChanged+=delegate{Fill();};
            FillList(-1);
        }

        internal List<ApiPreset> Result{
            get{
                var copy=new List<ApiPreset>();
                foreach(var preset in presets)copy.Add(preset.Clone());
                return copy;
            }
        }

        Label LabelAt(string text,int x,int y,int w,int h){
            var label=new Label{Text=text};label.SetBounds(x,y,w,h);Controls.Add(label);return label;
        }

        void Field(string caption,TextBox box,int y){
            LabelAt(caption,14,y+3,60,26);
            box.SetBounds(78,y,328,30);Controls.Add(box);
        }

        Button ButtonAt(string text,int x,int y,int w,int h,Color bg,Color fg){
            var btn=new Button{Text=text,BackColor=bg,ForeColor=fg,FlatStyle=FlatStyle.Flat};
            btn.FlatAppearance.BorderSize=0;btn.SetBounds(x,y,w,h);Controls.Add(btn);return btn;
        }

        void FillList(int pick){
            list.Items.Clear();
            foreach(var preset in presets)list.Items.Add(preset);
            if(presets.Count==0){
                showing=-1;
                list.SelectedIndex=-1;
                return;
            }
            if(pick<0||pick>=presets.Count)pick=0;
            list.SelectedIndex=pick;
        }

        // 选中列表项时把内容铺到输入框；已在编辑且来源不同才覆盖，避免打断输入。
        void Fill(){
            int index=list.SelectedIndex;
            if(index<0||index>=presets.Count){showing=-1;return;}
            if(showing==index)return;
            var preset=presets[index];
            showing=index;
            name.Text=preset.Name;url.Text=preset.Url;model.Text=preset.Model;key.Text=preset.Key;
            ClearStatus();
        }

        void ClearStatus(){status.Text="";}

        void Say(string message,bool error){
            status.ForeColor=error?Color.FromArgb(166,68,54):Teal;
            status.Text=message;
        }

        bool Read(out ApiPreset preset){
            preset=null;
            string title=name.Text.Trim(),address=url.Text.Trim(),engine=model.Text.Trim(),secret=key.Text.Trim();
            if(title.Length==0){Say("请给这条预设起个名字，例如「MiniMax M2」。",true);return false;}
            if(address.Length==0||engine.Length==0){Say("接口地址和模型名称都要填。",true);return false;}
            try{ChatOptions.CompletionUrl(address);}
            catch(Exception){
                Say("地址要以 http:// 或 https:// 开头，指向 /v1 或完整聊天地址。",true);
                return false;
            }
            preset=new ApiPreset{Name=title,Url=address,Model=engine,Key=secret};
            return true;
        }

        void Add(){
            ApiPreset preset;
            if(!Read(out preset))return;
            if(presets.Count>=ChatProfile.MaxPresets){
                Say("已经到 "+ChatProfile.MaxPresets+" 条上限，先删掉不用的。",true);
                return;
            }
            presets.Add(preset);
            showing=-1;
            FillList(presets.Count-1);
            Say("已加入「"+preset.Name+"」，点「保存并关闭」才写入磁盘。",false);
        }

        // 名字不能叫 Update：Form 自带 Control.Update()，隐藏它会触发 CS0108。
        void ApplyEdit(){
            ApiPreset preset;
            int index=list.SelectedIndex;
            if(index<0||index>=presets.Count){Say("先在列表里选一条要更新的预设。",true);return;}
            if(!Read(out preset))return;
            presets[index]=preset;
            showing=-1;
            FillList(index);
            Say("已更新「"+preset.Name+"」。",false);
        }

        void Remove(){
            int index=list.SelectedIndex;
            if(index<0||index>=presets.Count){Say("先在列表里选一条要删除的预设。",true);return;}
            string title=presets[index].Name;
            presets.RemoveAt(index);
            showing=-1;
            FillList(index>0?index-1:0);
            name.Clear();url.Clear();model.Clear();key.Clear();
            Say("已删除「"+title+"」。",false);
        }

        void Use(){
            if(!Flush())return;
            int index=list.SelectedIndex;
            if(index<0||index>=presets.Count){
                if(presets.Count==0){Say("还没有预设，先新增一条。",true);return;}
                index=0;
            }
            Selected=presets[index].Clone();
            DialogResult=DialogResult.OK;
        }

        // 点「用这条」「保存并关闭」时，把输入框里还没落盘的改动带上。
        bool Flush(){
            if(showing<0)return true;
            if(showing>=presets.Count)return true;
            var current=presets[showing];
            string title=name.Text.Trim(),address=url.Text.Trim(),engine=model.Text.Trim(),secret=key.Text.Trim();
            if(title==current.Name&&address==current.Url&&engine==current.Model&&secret==current.Key)return true;
            ApiPreset preset;
            if(!Read(out preset))return false;
            presets[showing]=preset;
            FillList(showing);
            return true;
        }
    }
}
