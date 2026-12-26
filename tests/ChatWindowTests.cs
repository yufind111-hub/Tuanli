using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Tuanli;

// Run from the project root. No app instance, profile, model, voice or network required.
class ChatWindowTests
{
    static void Check(bool condition,string why) { if (!condition) throw new Exception(why); }
    static void Capture(ChatWindow chat,string name)
    {
        using (var bitmap=new Bitmap(chat.Width,chat.Height)) {
            chat.DrawToBitmap(bitmap,chat.ClientRectangle);
            bitmap.Save("build/"+name+".png",ImageFormat.Png);
        }
    }
    static void Layout(ChatWindow chat,Rectangle area,Rectangle pet)
    {
        Check(area.Contains(chat.Bounds),"Off-screen "+chat.Bounds);
        Check(!pet.IntersectsWith(chat.Bounds),"Pet covered");
        foreach (Control a in chat.Controls) {
            Check(chat.ClientRectangle.Contains(a.Bounds),"Outside form "+a.Name);
            foreach (Control b in chat.Controls)
                Check(a==b || !a.Bounds.IntersectsWith(b.Bounds),"Overlap "+a.Name+" / "+b.Name);
        }
    }
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static bool Key(TextBox box,Keys key)
    {
        var args=new KeyEventArgs(key);
        typeof(TextBox).GetMethod("OnKeyDown",Hidden).Invoke(box,new object[]{args});
        return args.SuppressKeyPress;
    }
    [STAThread]
    static int Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        try {
            Directory.CreateDirectory("build");
            var area=Screen.PrimaryScreen.WorkingArea;
            using (var bob=new Bitmap("bob.png")) {
                var pet=new Rectangle(area.Right-188,area.Bottom-212,180,200);
                using (var chat=new ChatWindow(bob,pet,false)) {
                    int sends=0, stopped=0, cleared=0, settings=0, voice=0;
                    string sent=null;
                    chat.SendText += t => { sent=t; sends++; };
                    chat.StopRequested += () => stopped++;
                    chat.ClearRequested += () => { cleared++; chat.ClearMessages(); };
                    chat.SettingsRequested += () => settings++;
                    chat.VoiceChanged += on => voice+=on?1:-1;
                    chat.SetVoice(true);
                    chat.SetStatus("本地 AI · 可以聊天",true);
                    Check(!chat.Visible && !chat.TopMost && voice==0,"Opening side effect");
                    chat.Opacity=0;
                    chat.Show();
                    Application.DoEvents();
                    Layout(chat,area,pet);
                    Check(sends==0,"Unsolicited message");
                    Capture(chat,"ai-chat-welcome");
                    Action<string> click = id => ((Button)chat.Controls[id]).PerformClick();
                    var input=(TextBox)chat.Controls["draft"];
                    input.Text="  ";
                    click("submit");
                    Check(sends==0,"Whitespace sent");
                    input.Text="明天再聊";
                    click("seed0");
                    Check(sent=="给我打打气" && input.Text=="明天再聊","Suggestion or draft lost");
                    click("seed1"); click("seed2");
                    Check(sends==3 && sent=="聊聊今天","Suggestions");
                    input.Text=" 今天有点累，能给我打打气吗？ ";
                    Check(!Key(input,Keys.Shift|Keys.Enter) && sends==3,"Shift Enter");
                    Check(Key(input,Keys.Enter) && input.Text=="" && sent=="今天有点累，能给我打打气吗？","Enter");
                    chat.AddMessage(true,sent);
                    chat.AddMessage(false,"当然！先借你我的肩膀靠一会儿。今天最累的那件事，想说给我听听吗？");
                    chat.AddMessage(true,"赶完了报告，终于能歇会儿了。");
                    chat.AddMessage(false,"太棒啦！来，击个掌！要不要一起玩球？");
                    Capture(chat,"ai-chat");
                    chat.SetBusy(true);
                    chat.SetStatus("鲍勃正在想…",true);
                    input.Text="先等等";
                    Check(Key(input,Keys.Enter),"Enter not consumed while busy");
                    click("seed1");
                    click("submit");
                    Check(stopped==1 && sends==4 && input.Text=="先等等","Stop or busy");
                    click("voice"); click("settings");
                    Check(voice==-1 && settings==1,"Voice or settings");
                    for (int i=0;i<30;i++) chat.AddMessage(i%2==0,"第 "+i+" 条消息");
                    chat.AddMessage(false,"换行测试。\n"+new string('A',140)+"\n可以继续写。");
                    Capture(chat,"ai-chat-busy");
                    var history=chat.Controls["history"];
                    var offset=history.GetType().GetField("scroll",Hidden);
                    float bottom=(float)offset.GetValue(history);
                    var processKey=typeof(ChatWindow).GetMethod("ProcessCmdKey",Hidden);
                    processKey.Invoke(chat,new object[]{new Message(),Keys.PageUp});
                    Check((float)offset.GetValue(history)<bottom,"Page up");
                    processKey.Invoke(chat,new object[]{new Message(),Keys.PageDown});
                    Check((float)offset.GetValue(history)==bottom,"Page down");
                    chat.SetBusy(false);
                    click("submit");
                    Check(sends==5 && sent=="先等等","Resume");
                    click("clear");
                    Check(cleared==1 && (float)offset.GetValue(history)==0,"Clear");
                    chat.SetStatus("本地模型尚未就绪，请稍等片刻再试。",false);
                    var scaledArea=new Rectangle(chat.Left-10,chat.Top-10,1000,1200);
                    typeof(ChatWindow).GetMethod("ScaleFor",Hidden).Invoke(chat,new object[]{scaledArea,1.5f});
                    Layout(chat,scaledArea,Rectangle.Empty);
                    chat.AddMessage(true,"今天有点累，能给我打打气吗？");
                    chat.AddMessage(false,"当然！先借你我的肩膀靠一会儿。今天最累的那件事，想说给我听听吗？");
                    chat.AddMessage(false,"换行测试。\n"+new string('A',72)+"\n可以继续写。");
                    input.Text="这是第一行\r\n这是第二行";
                    Capture(chat,"ai-chat-dpi");
                    click("close");
                    Check(chat.IsDisposed,"Close");
                }
                pet.Location=area.Location;
                using (var chat=new ChatWindow(bob,pet,true)) {
                    chat.AddMessage(false,"已有记录");
                    Check(!chat.Visible && chat.TopMost && bob.Width>0,"Borrowed bitmap or z order");
                    Layout(chat,area,pet);
                    chat.Opacity=0;
                    chat.Show();
                    typeof(ChatWindow).GetMethod("ProcessCmdKey",Hidden).Invoke(chat,new object[]{new Message(),Keys.Escape});
                    Check(chat.IsDisposed,"Escape");
                }
            }
            Console.WriteLine("Bob chat layout, events, keyboard, stop, history and portrait lifetime passed.");
            return 0;
        } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
