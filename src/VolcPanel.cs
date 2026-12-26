using System;
using System.Drawing;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed partial class VoiceSettings {
        readonly Panel volcPanel=new Panel();
        readonly ComboBox auth=new ComboBox(),replicas=new ComboBox();
        readonly TextBox volcKey=new TextBox(),appId=new TextBox(),volcSample=new TextBox();
        readonly NumericUpDown tempo=new NumericUpDown(),gain=new NumericUpDown();
        readonly CheckBox express=new CheckBox();
        readonly string role,roleName;
        Label accountHint,binding,appLabel;
        Button bind,editVoice;
        Replica SelectedReplica {get{return replicas.SelectedItem as Replica;}}
        void Place(Control c,string id,int x,int y,int width,string hint){
            c.Name=id;c.AccessibleName=hint;
            c.SetBounds(x,y,width,30);volcPanel.Controls.Add(c);
        }
        void BuildVolc(){
            volcPanel.Name="volcPanel";volcPanel.SetBounds(0,104,504,362);Controls.Add(volcPanel);
            var p=volcPanel;
            auth.DropDownStyle=ComboBoxStyle.DropDownList;
            auth.Items.AddRange(new[]{"API Key","旧版凭据"});
            Place(auth,"auth",24,4,104,"火山引擎鉴权方式");
            volcKey.UseSystemPasswordChar=true;volcKey.MaxLength=1024;
            Place(volcKey,"volcKey",136,4,269,"API Key 或旧版 Access Token");
            ButtonAt(p,"清除","clearVolc",411,3,72,30,false).Click+=delegate{volcKey.Clear();Commit();};
            accountHint=LabelAt(p,"使用豆包语音控制台的 API Key，与聊天密钥分开保存。",24,43,465,27);
            accountHint.ForeColor=Soft;
            appLabel=LabelAt(p,"App ID",24,46,100,26);appId.MaxLength=32;
            Place(appId,"appId",136,42,131,"旧版 App ID");
            var legacyHint=LabelAt(p,"上方填 Access Token",277,45,203,28);legacyHint.ForeColor=Soft;
            legacyHint.Name="legacyHint";
            LabelAt(p,"复刻音色",24,89,90,28);
            replicas.DropDownStyle=ComboBoxStyle.DropDownList;
            Place(replicas,"replicas",116,85,260,"已添加的复刻音色");
            ButtonAt(p,"＋ 添加","addReplica",385,84,98,31,false).Click+=delegate{Manage(false);};
            binding=LabelAt(p,"",24,131,229,28);binding.ForeColor=Teal;
            bind=ButtonAt(p,"绑定角色","bind",255,125,109,32,false);
            editVoice=ButtonAt(p,"管理 / 训练","manage",371,125,112,32,false);
            editVoice.Click+=delegate{Manage(true);};
            bind.Click+=delegate{
                var v=SelectedReplica;if(v==null)return;
                bool remove=draft.Volc.Bound(role)==v;
                draft.Volc.Bind(role,remove?null:v.Id);
                loading=true;read.Checked=false;loading=false;
                SyncSelection();Changed();
                if(Commit())ShowStatus(remove?"已解除当前角色的绑定。":"已绑定「"+CharacterData.Short(roleName,8)+"」。勾选右上角可自动朗读。",false);
            };
            LabelAt(p,"语速",24,179,66,26);LabelAt(p,"音量",266,179,64,26);
            foreach(var box in new[]{tempo,gain}){
                box.Minimum=50;box.Maximum=200;box.Increment=5;box.Value=100;
                box.ValueChanged+=delegate{Tune();};
            }
            Place(tempo,"volcSpeed",116,175,89,"音色语速百分比");
            Place(gain,"volcVolume",341,175,101,"音色音量百分比");
            LabelAt(p,"%",210,179,35,26);LabelAt(p,"%",447,179,35,26);
            express.Text="情绪联动";express.AutoSize=false;Place(express,"emotion",24,215,117,"跟随回复情绪调节语速与音量");
            express.CheckedChanged+=delegate{Tune();};
            LabelAt(p,"随回复情绪微调语速和音量",148,219,326,26).ForeColor=Soft;
            LabelAt(p,"试听文本",24,264,90,27);
            volcSample.MaxLength=150;volcSample.Text="你好呀，今天也一起加油吧！";
            Place(volcSample,"volcSample",116,260,367,"试听文本");
            volcSample.TextChanged+=delegate{if(playing!=null){CancelPreview();ShowStatus("试听已停止。",false);}};
            LabelAt(p,"试听发送上方文本，自动朗读发送当前角色的新回复。\nAI 合成可能收费。音色参数由绑定该音色的角色共用。",24,305,462,55).ForeColor=Soft;
            auth.SelectedIndexChanged+=delegate{
                if(loading)return;
                loading=true;volcKey.Clear();appId.Clear();loading=false;
                draft.Volc.Legacy=auth.SelectedIndex==1;
                AuthView();AccountChanged();
            };
            volcKey.TextChanged+=delegate{AccountChanged();};
            appId.TextChanged+=delegate{AccountChanged();};
            replicas.SelectedIndexChanged+=delegate{
                if(loading)return;
                CancelPreview();SyncSelection();
                ShowStatus("可试听选中的音色。绑定后才用于当前角色。",false);
            };
        }
        void AuthView(){
            appLabel.Visible=appId.Visible=volcPanel.Controls["legacyHint"].Visible=draft.Volc.Legacy;
            accountHint.Visible=!draft.Volc.Legacy;
        }
        void AccountChanged(){
            if(loading)return;
            draft.Volc.Key=volcKey.Text.Trim();draft.Volc.AppId=appId.Text.Trim();
            // A new account must explicitly re-enable each role.
            draft.Volc.Enabled.Clear();loading=true;read.Checked=false;loading=false;
            Changed();
        }
        void LoadVolc(){
            var lib=draft.Volc;
            auth.SelectedIndex=lib.Legacy?1:0;AuthView();
            volcKey.Text=lib.Key;appId.Text=lib.AppId;
            ReloadList(lib.Bound(role));
        }
        void ReloadList(Replica preferred){
            bool was=loading;loading=true;
            replicas.Items.Clear();
            foreach(var v in draft.Volc.Voices)replicas.Items.Add(v);
            if(preferred!=null)replicas.SelectedItem=preferred;
            if(replicas.SelectedIndex<0&&replicas.Items.Count>0)replicas.SelectedIndex=0;
            read.Checked=draft.ReadFor(role);
            SyncSelection();loading=was;
        }
        void SyncSelection(){
            bool was=loading;loading=true;
            var v=SelectedReplica;var active=draft.Volc.Bound(role);
            binding.Text=CharacterData.Short(roleName,5)+" · "+(active==null?"未绑定":CharacterData.Short(active.Name,7));
            bind.Text=active!=null&&active==v?"解除绑定":"绑定角色";
            bind.Enabled=editVoice.Enabled=preview.Enabled=tempo.Enabled=gain.Enabled=express.Enabled=v!=null;
            tempo.Value=v==null?100:v.Speed;gain.Value=v==null?100:v.Volume;express.Checked=v!=null&&v.Expressive;
            loading=was;
        }
        void Tune(){
            var v=SelectedReplica;if(loading||v==null)return;
            v.Speed=(int)tempo.Value;v.Volume=(int)gain.Value;v.Expressive=express.Checked;
            Changed();
        }
        void Manage(bool editing){
            CancelPreview();if(!Commit())return;
            var current=editing?SelectedReplica:null;
            using(var form=new ReplicaDialog(draft.Volc,current)){
                if(form.ShowDialog(this)!=DialogResult.OK)return;
                var lib=draft.Volc;var result=form.Result;
                if(result==null)lib.Remove(current.Id);
                else if(current==null)lib.Voices.Add(result);
                else lib.Voices[lib.Voices.IndexOf(current)]=result;
                ReloadList(result??lib.Bound(role));Changed();
                if(Commit())ShowStatus(result==null?"已从本机音色库移除。":"音色已保存。可试听或绑定到「"+CharacterData.Short(roleName,8)+"」。",false);
            }
        }
    }
}
