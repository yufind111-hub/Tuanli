using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Tuanli;
class SpeechTests {
    const string phrase="今天的任务都完成了吗？别忘了起来走走，看看窗外，也给自己倒杯温水。等你回来，我们再一起玩一会儿吧！";
    const string sample=phrase+"\n\n还有一件开心的事想告诉你，刚才你离开的时候，我偷偷练习了一个新动作。想看看吗？";
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    static T Field<T>(object target,string name){return (T)target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);}
    static void Layout(){
        using(var b=new Bitmap(3,3))
        using(var g=Graphics.FromImage(b)){
            string mixed="A👋🏽e\u0301🍒🇨🇳👩‍💻\n\r\n"+sample+"\r\n"+new string('a',800)+"🌱结尾。";
            foreach(var scale in new[]{1f,1.25f,1.5f,2f})foreach(int rows in new[]{2,3,4,5,6})
            foreach(int size in new[]{14,16,19}){
                using(var font=new Font("Microsoft YaHei UI",size*scale,GraphicsUnit.Pixel))
                using(var fmt=SpeechPages.Format()){
                    var layout=new SpeechPages(g,font,mixed,310*scale,rows);
                    Check(String.Concat(layout.Pages.SelectMany(x=>x))==mixed.Replace("\r","").Replace("\n",""),"lossless wrapping");
                    Check(layout.Pages.All(p=>p.Length>0&&p.Length<=rows&&p.All(s=>g.MeasureString(s,font,PointF.Empty,fmt).Width<=310*scale+.2)),"line width");
                    Check(layout.AtOffset(layout.Offsets.Last())==layout.Pages.Count-1,"anchor");
                    Check(layout.Pages[0][0].Contains("👩‍💻"),"joined emoji");
                }
            }
            foreach(var group in new[]{"🇨🇳","👩‍💻","👋🏽","e\u0301","💙"}){
                using(var font=new Font("Microsoft YaHei UI",16,GraphicsUnit.Pixel)){
                    var pages=new SpeechPages(g,font,"a"+group+"b",1,4);
                    Check(pages.Pages[0].Length==3&&pages.Pages[0][1]==group,"cluster "+group);
                }
            }
            using(var s=new SpeechCard(sample,new CharacterData{Name="团栗"},SpeechOrigin.Reply,Invitation.None,false,0)){
                var r=s.Reader;Check(r.Text.Pages.Count>=2,"multiple pages");
                double now=0;
                r.Step(.2,true);r.Step(4,true);Check(r.Fraction==1,"hover");
                r.Pinned=true;for(int i=0;i<200;i++)r.Step(now=4+i*.1,false);
                Check(r.Page==0&&r.Fraction==1,"pin");r.Pinned=false;
                for(int i=0;i<300&&r.Page==0;i++)r.Step(now+=.1,false);
                Check(r.Page==1,"advance");
                r.Go(0,now);Check(r.Page==0&&r.Fraction==1,"back");
                r.Go(r.Text.Pages.Count-1,now);
                bool open=true;for(int i=0;i<500&&open;i++)open=r.Step(now+=.1,false);
                Check(!open,"end");
            }
        }
        Console.WriteLine("Speech OK 60 text layouts, joined emoji, long tokens, hover, pin, advance, history and expiry");
    }
    static void Placement(){
        foreach(int left in new[]{-1920,0,1280}){
            var area=new Rectangle(left,-500,1280,924);
            foreach(int x in new[]{0,550,1000})foreach(int y in new[]{0,260,634}){
                var pet=new Rectangle(area.X+x,area.Y+y,280,290);
                TipSide side;var result=SpeechWindow.Place(area,pet,Rectangle.Empty,new Size(376,233),out side);
                Check(area.Contains(result)&&!result.IntersectsWith(pet),"edge");
                var alt=SpeechWindow.Place(area,pet,result,result.Size,out side);
                Check(area.Contains(alt)&&!alt.IntersectsWith(pet)&&!alt.IntersectsWith(result),"avoid chat");
            }
        }
        Console.WriteLine("Speech OK monitor edges and chat avoidance");
    }
    static void Render(){
        using(var image=new Bitmap(1128,790))
        using(var g=Graphics.FromImage(image))
        using(var art=new CatArt())
        using(var b=new Brain{Friend=Companion.Whale,Sound=false,SeaDeskRest=true}){
            b.ExternalSpeech=true;b.ShowFace(Affect.Shy);b.Tick(.25);
            g.Clear(Color.FromArgb(231,242,239));
            for(int i=0;i<2;i++){
                if(i==1){using(var night=new SolidBrush(Color.FromArgb(31,35,47)))g.FillRectangle(night,564,0,564,790);b.SeaDeskRest=false;b.ShowFace(Affect.Love);b.Tick(.32);}
                var state=g.Save();g.TranslateTransform(564*i,0);g.ScaleTransform(1.5f,1.5f);
                using(var card=new SpeechCard(sample,new CharacterData{Name="海盐鲸"},SpeechOrigin.Companion,Invitation.Five,i==1,0)){
                    if(i==1)card.Reader.Go(1,0);
                    for(int k=0;k<9;k++)card.Reader.Step(k*.25,false);
                    float top=244-card.Size.Height;
                    g.TranslateTransform(0,top);card.Draw(g,TipSide.Bottom,188,SpeechButton.None);
                    g.TranslateTransform(23,237-top);
                    art.Frame(g,330,280,b,0,0);
                }
                g.Restore(state);
            }
            image.Save("build/speech.png",ImageFormat.Png);
        }
    }
    static void Pump(){for(int i=0;i<8;i++){Thread.Sleep(24);Application.DoEvents();}}
    static void Live(){
        string temp=Directory.CreateDirectory("build/speech-tests-"+Guid.NewGuid().ToString("N")).FullName;
        var cfg=new Settings(temp);cfg.Save(new Point(50,300));
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var pet=new Pet(signal,cfg)){
            pet.Show();Pump();
            var role=Field<Character>(pet,"role");role.Data.UseClock=false;
            role.Data.Welcome=phrase;role.Data.Length=0;role.Data.SpeechRows=2;
            var b=Field<Brain>(pet,"brain");b.Sound=false;
            pet.Command("chat",0);Pump();
            var win=Field<ChatWindow>(pet,"chat");
            win.Controls["draft"].Text="你好";((Button)win.Controls["submit"]).PerformClick();Pump();
            var speech=Field<SpeechWindow>(pet,"speech");
            Check(b.Message!=null&&b.Message.Contains(phrase)&&speech.Visible&&speech.Card!=null,"long greeting in chat");
            Check(!speech.ContainsFocus,"speech stole focus");
            Check(speech.Card.Reader.Text.Pages.Count>1,"long greeting not paged, chars="+b.Message.Length);
            Check(Screen.FromControl(pet).WorkingArea.Contains(speech.Bounds),"onscreen");
            speech.ActivateButton(SpeechButton.Forward);Pump();Check(speech.Card.Reader.Page==1,"next");
            speech.ActivateButton(SpeechButton.Back);speech.ActivateButton(SpeechButton.Pause);Pump();
            Check(speech.Card.Reader.Page==0&&speech.Card.Reader.Pinned,"back pinned");
            win.Controls["draft"].Text="草稿保留";
            speech.ActivateButton(SpeechButton.Reply);Pump();
            Check(!speech.Visible&&win.Controls["draft"].Text=="草稿保留","reply does not overwrite draft");
            role.Data.DesktopReplies=false;win.Controls["draft"].Text="你好";((Button)win.Controls["submit"]).PerformClick();Pump();
            Check(!speech.Visible,"private replies");
            role.Data.DesktopReplies=true;win.Controls["draft"].Text="你好";((Button)win.Controls["submit"]).PerformClick();Pump();
            win.Close();Pump();Check(!speech.Visible,"close clears chat");
            b.DisplayWords("来击掌吧",SpeechOrigin.Companion,true,Invitation.Five);Pump();
            speech.ActivateButton(SpeechButton.Action);Pump();Check(b.State==Mood.Five,"care");
            b.DisplayWords(sample,SpeechOrigin.Companion,true);Pump();
            pet.Command("visible",0);Check(!speech.Visible&&b.Message==null,"hide clears speech");
            pet.Close();
        }
        Console.WriteLine("Speech OK live chat, desktop reply privacy, paging, reply draft, closure, action and hide");
    }
    static void Editor(){
        var data=new CharacterData{Name="海盐鲸"};
        using(var window=new CharacterEditor.SpeechStudio(data)){
            window.Show();Pump();
            using(var shot=new Bitmap(window.Width,window.Height)){
                window.DrawToBitmap(shot,new Rectangle(Point.Empty,window.Size));shot.Save("build/speech-studio.png",ImageFormat.Png);
            }
            ((ComboBox)window.Controls["speechSize"]).SelectedIndex=2;
            ((ComboBox)window.Controls["speechRows"]).SelectedIndex=4;
            ((CheckBox)window.Controls["desktopReplies"]).Checked=false;
            Check(data.SpeechSize==1&&data.SpeechRows==4&&data.DesktopReplies,"isolated draft");
            window.Apply(data);window.Close();
        }
        string root=Directory.CreateDirectory("build/speech-role-"+Guid.NewGuid().ToString("N")).FullName;
        new Character(root,"whale","海盐鲸").Save(data);
        var saved=new Character(root,"whale","海盐鲸").Data;
        Check(saved.SpeechRows==6&&saved.SpeechSize==2&&!saved.DesktopReplies,"reopen");
        var c=new CharacterData();CharacterShare.Snapshot(saved).Apply(c);
        Check(c.SpeechSize==1&&c.DesktopReplies,"keep local settings private");
        Console.WriteLine("Speech OK options, encrypted reload and export isolation");
    }
    [STAThread] static int Main(string[] args){
        // Pin the festival clock for the whole run. On 12/24, 12/25, 1/1 and the
        // lunar new year the pet plays a party animation and deliberately shows no
        // chat bubble, so a suite must not depend on the day it happens to run.
        Func<DateTime> clock=FestivalDates.Clock;
        FestivalDates.Clock=()=>new DateTime(2026,6,15,10,0,0);
        try{
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Render();Layout();Placement();
            if(args.Length==0){Editor();Live();}
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
        finally{FestivalDates.Clock=clock;}
    }
}
