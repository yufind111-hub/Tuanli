using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Tuanli;
// 预设既要真的能存，也要在界面上点得顺：主面板入口的位置、
// 列表里显示的是「名称 · 站点 · 模型」，以及改完直接点「用这条」不会丢编辑。
class ChatPresetUiTests {
    static void Check(bool value,string name){Console.WriteLine(name+" "+value);if(!value)throw new Exception(name);}
    static ApiPreset P(string name,string url,string model){
        return new ApiPreset{Name=name,Url=url,Model=model,Key=""};
    }
    static Control Find(Control root,string name){
        var found=root.Controls.Find(name,true);
        return found.Length>0?found[0]:null;
    }
    static Label StatusOf(Form form){
        foreach(Control control in form.Controls)
            if(control is Label&&control.Left==14&&control.Top==394)return (Label)control;
        return null;
    }
    [STAThread] static int Main(){
        try{return Run();}
        catch(Exception ex){
            Console.WriteLine("EXCEPTION "+ex.GetType().FullName+" :: "+ex.Message);
            return 1;
        }
    }
    static int Run(){
        Application.EnableVisualStyles();
        var dir=Path.Combine(Path.GetTempPath(),"chatui-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try{
            var options=new ChatOptions();
            options.Presets.Add(P("本机 Ollama","http://127.0.0.1:11434/v1","qwen3:1.7b"));
            options.Presets.Add(P("MiniMax M2","https://api.minimax.cn/v1","MiniMax-M2"));

            // 1. 主面板：地址框让出的位置要刚好放得下「预设…」，样板切换时一起出现。
            using(var form=new ChatSettings(options,new OfflineLibrary(Path.Combine(dir,"ai","runtime")),new ChatProfile(dir))){
                form.Show();
                ((ComboBox)Find(form,"service")).SelectedIndex=2;
                Application.DoEvents();
                var entry=Find(form,"apiPresets") as Button;
                var box=Find(form,"url");
                Check(entry!=null&&entry.Visible&&entry.Text=="预设…","preset entry shown");
                Check(box.Width==220&&entry.Left>=box.Right&&entry.Right<=box.Parent.ClientSize.Width-14,"preset entry fits");
                ((ComboBox)Find(form,"service")).SelectedIndex=0;
                Application.DoEvents();
                Check(!entry.Visible,"preset entry hidden offline");
                form.Close();
            }

            // 2. 列表按标签显示，而不是类型的名字。
            using(var dialog=new ApiPresetsDialog(options.Presets)){
                dialog.Show();
                var list=Find(dialog,"presetList") as ListBox;
                Check(list.Items.Count==2&&list.Items[0].ToString()=="本机 Ollama  ·  127.0.0.1  ·  qwen3:1.7b","list labels");
                dialog.Close();
            }

            // 3. 改了名字没点「更新」，直接点「用这条」，也要把改动带上。
            using(var dialog=new ApiPresetsDialog(options.Presets)){
                dialog.Shown+=delegate{
                    ((ListBox)Find(dialog,"presetList")).SelectedIndex=1;
                    Find(dialog,"presetName").Text="MiniMax 改名";
                    ((Button)Find(dialog,"presetUse")).PerformClick();
                };
                var result=dialog.ShowDialog();
                Check(result==DialogResult.OK&&dialog.Selected!=null&&dialog.Selected.Name=="MiniMax 改名","use flushes edit");
                Check(dialog.Result.Count==2&&dialog.Result[1].Name=="MiniMax 改名"&&dialog.Result[0].Name=="本机 Ollama","result copies");
            }

            // 4. 新增一条再保存，Selected 为空（只存不切）。
            using(var dialog=new ApiPresetsDialog(options.Presets)){
                dialog.Shown+=delegate{
                    Find(dialog,"presetName").Text="示例服务";
                    Find(dialog,"presetUrl").Text="https://api.example.com/v1";
                    Find(dialog,"presetModel").Text="demo-model";
                    Find(dialog,"presetKey").Text="sk-demo";
                    ((Button)Find(dialog,"presetAdd")).PerformClick();
                    ((Button)Find(dialog,"presetSave")).PerformClick();
                };
                var result=dialog.ShowDialog();
                Check(result==DialogResult.OK&&dialog.Selected==null&&dialog.Result.Count==3,"add and save");
                Check(dialog.Result[2].Url=="https://api.example.com/v1"&&dialog.Result[2].Key=="sk-demo","added fields");
            }

            // 5. 到 16 条就该提示上限，不能再塞进去。
            var full=new List<ApiPreset>();
            for(int i=0;i<ChatProfile.MaxPresets;i++)
                full.Add(P("第"+(i+1)+"条","http://127.0.0.1:11434/v1","qwen3:1.7b"));
            string message="";
            using(var dialog=new ApiPresetsDialog(full)){
                dialog.Shown+=delegate{
                    Find(dialog,"presetName").Text="多余的";
                    Find(dialog,"presetUrl").Text="http://127.0.0.1:11434/v1";
                    Find(dialog,"presetModel").Text="m";
                    ((Button)Find(dialog,"presetAdd")).PerformClick();
                    Application.DoEvents();
                    var label=StatusOf(dialog);
                    message=label==null?"":label.Text;
                    ((Button)Find(dialog,"presetCancel")).PerformClick();
                };
                var result=dialog.ShowDialog();
                Check(result==DialogResult.Cancel,"limit cancelled");
                Check(message.Contains("上限")&&dialog.Result.Count==ChatProfile.MaxPresets,"limit message "+message);
            }

            Console.WriteLine("PASS");
            return 0;
        }finally{
            try{Directory.Delete(dir,true);}catch(Exception){}
        }
    }
}
