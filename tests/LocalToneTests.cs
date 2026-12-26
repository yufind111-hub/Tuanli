using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Tuanli;
class LocalToneTests {
    static T Get<T>(Control c,string key) where T:Control{return (T)c.Controls.Find(key,true)[0];}
    static void Check(bool value,string name){Console.WriteLine(name+" "+value);if(!value)throw new Exception(name);}
    [STAThread] static int Main(){
        try{
            Application.EnableVisualStyles();
            var folder=Path.Combine(Path.GetTempPath(),"tone-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var store=new VoiceProfile(folder);
            var runtime=Environment.GetEnvironmentVariable("TUANLI_TEST_VOICE")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tuanli","engines","4.0.0","voice","runtime");
            bool damaged;
            var config=store.Load(out damaged);
            var old=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<VoiceConfig>("{\"Provider\":0}");
            old.Validate();Check(old.Offline.For("bob").Id==134,"role default");
            Check(LocalTone.DefaultFor("cat").Id==123&&LocalTone.DefaultFor("cat").Speed==95&&
                  LocalTone.DefaultFor("bee").Id==134&&LocalTone.DefaultFor("whale").Id==112&&
                  LocalTone.DefaultFor("square").Id==32&&LocalTone.DefaultFor("square").Speed==115&&
                  LocalTone.DefaultFor("bob").Id==134&&LocalTone.DefaultFor("bob").Speed==100&&
                  Math.Abs(LocalTone.DefaultFor("bob").Pitch-1.42f)<0.001f&&
                  LocalTone.DefaultFor("bob").Muffle==70&&
                  LocalTone.DefaultFor("other").Id==10&&LocalTone.DefaultFor("other").Pitch==1f&&
                  LocalTone.DefaultFor("other").Muffle==0&&
                  LocalTone.DefaultFor("other").Id==10&&LocalTone.DefaultFor("other").Speed==100,"default table");
            int played=0;
            using(var engine=new BobVoice(runtime)){
                Check(engine.Available,"runtime");
                using(var panel=new VoiceSettings(store,config,true,(wav,ct)=>{played=wav.Length;return Task.FromResult(0);},false,"whale","大肥鱼",engine)){
                    panel.Opacity=0;panel.Show();Application.DoEvents();
                    var box=Get<ComboBox>(panel,"localSpeaker");
                    Check(box.Items.Count==174&&box.SelectedIndex==112&&box.Visible,"choices");
                    box.SelectedIndex=0;Get<Button>(panel,"prevTone").PerformClick();
                    Check(box.SelectedIndex==173,"previous");
                    Get<Button>(panel,"star").PerformClick();
                    Get<Button>(panel,"nextTone").PerformClick();
                    Check(box.SelectedIndex==0,"next");
                    Get<CheckBox>(panel,"onlyStars").Checked=true;
                    Check(box.Items.Count==1,"filter");
                    Get<CheckBox>(panel,"onlyStars").Checked=false;
                    var bandBox=Get<ComboBox>(panel,"bandFilter");
                    Check(bandBox.Items.Count==7,"band list");
                    box.SelectedIndex=62;
                    bandBox.SelectedIndex=4;
                    Check(box.Items.Count==67,"band filter");
                    Check(((string)box.Items[0]).StartsWith("女声·标准"),"band label");
                    Check(box.SelectedItem!=null&&((string)box.SelectedItem).Contains("062"),"band keeps selection");
                    bandBox.SelectedIndex=0;
                    // 切档位不改变角色已选的音色，只改变可选列表。
                    Check(box.Items.Count==174&&box.SelectedItem!=null&&((string)box.SelectedItem).Contains("062"),"band restore");
                    box.SelectedIndex=0;
                    Get<NumericUpDown>(panel,"localRate").Value=1.25M;
                    Get<Button>(panel,"preview").PerformClick();
                    for(int i=0;i<500&&played==0;i++){Thread.Sleep(20);Application.DoEvents();}
                    Console.WriteLine(Get<Label>(panel,"status").Text);
                    Check(played>44,"preview");
                    Get<CheckBox>(panel,"onlyStars").Checked=false;
                    Get<Button>(panel,"resetTone").PerformClick();
                    Check(box.SelectedIndex==112,"reset");
                    box.SelectedIndex=173;Get<NumericUpDown>(panel,"localRate").Value=1.25M;
                    Get<Button>(panel,"done").Focus();
                    for(int k=0;k<24;k++){Application.DoEvents();Thread.Sleep(40);}
                    using(var img=new Bitmap(panel.Width,panel.Height)){
                        panel.DrawToBitmap(img,new Rectangle(Point.Empty,panel.Size));img.Save("build/voice650.png");
                    }
                    panel.Close();
                }
                var restored=store.Load(out damaged);
                Check(!damaged&&restored.Offline.For("whale").Id==173&&restored.Offline.For("whale").Speed==125&&
                      restored.Offline.Favorites.Contains(173)&&restored.Offline.For("bob").Id==134&&config.Offline.Favorites.Count==0,"isolation and persistence");
                var slow=engine.SynthesizeAsync("你好，今天一起加油吧。",CancellationToken.None,new LocalTone{Id=0,Speed=65}).GetAwaiter().GetResult();
                var fast=engine.SynthesizeAsync("你好，今天一起加油吧。",CancellationToken.None,new LocalTone{Id=0,Speed=175}).GetAwaiter().GetResult();
                Check(fast.Length>44&&slow.Length>fast.Length,"rate");
                try{new LocalTone{Id=174}.Check();return 2;}catch(ArgumentException){}
            }
            return 0;
        }catch(Exception ex){Console.WriteLine(ex.GetType()+" "+ex.Message);return 1;}
    }
}
