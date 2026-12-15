using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("团栗")]
[assembly: AssemblyDescription("团栗 · 橘白猫桌宠")]
[assembly: AssemblyProduct("团栗")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
namespace Tuanli
{
    internal static class Program
    {
        [STAThread] static void Main(){
            bool fresh;
            using(var gate=new Mutex(true,@"Local\Tuanli.DesktopPet.Singleton",out fresh))
            using(var restore=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Tuanli.DesktopPet.Show")){
                if(!fresh){restore.Set();return;}
                try{
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    using(var window=new Pet(restore))Application.Run(window);
                }catch(Exception ex){
                    MessageBox.Show(ex.Message,"团栗遇到问题",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }finally{gate.ReleaseMutex();}
            }
        }
    }

    internal sealed class Pet : Form
    {
        readonly Settings config;
        readonly Brain brain=new Brain();
        readonly CatArt art=new CatArt();
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
        readonly Stopwatch clock=new Stopwatch();
        readonly NotifyIcon tray=new NotifyIcon();
        readonly EventWaitHandle restore;
        readonly Icon badge;
        Surface surface;
        PetPanel panel;
        bool ready,registered,held,dragging,hasStroke,paused,displayChanged,ending;
        Point anchor,start,lastStroke,previous;
        MouseButtons previousButtons;
        float gazeX,gazeY;
        double last,renderAt,activeUntil,lastKey=-1;
        int failures;

        protected override CreateParams CreateParams {
            get{
                var cp=base.CreateParams;
                cp.ExStyle|=0x80000|0x80|0x08000000; // layered tool window, no focus stealing
                return cp;
            }
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        internal Pet(EventWaitHandle restoreEvent) : this(restoreEvent,new Settings()){}
        internal Pet(EventWaitHandle restoreEvent,Settings settings){
            config=settings;
            restore=restoreEvent;
            Text="团栗";FormBorderStyle=FormBorderStyle.None;
            AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
            ShowInTaskbar=false;
            SetStyle(ControlStyles.StandardDoubleClick,false);
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Tuanli.ico"))
                badge=new Icon(stream,64,64);
            Icon=badge;
            tray.Icon=badge;tray.Text="团栗 · 右键打开面板";
            tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left&&!Visible)Reveal();else OpenPanel(Cursor.Position);};
            try{config.Read();}catch(Exception e){Notice("无法读取偏好，将使用默认值。"+e.Message);}
            brain.SleepAfter=config.Minutes*60;brain.Sound=config.Sound;TopMost=config.Top;
            timer.Interval=16;
            timer.Tick+=Next;
            LayoutPet(!config.Position.HasValue,config.Position??Point.Empty,false);
        }
        protected override void OnLoad(EventArgs e){
            base.OnLoad(e);
            tray.Visible=true;ready=true;
            previous=Cursor.Position; previousButtons=MouseButtons;
            clock.Start();ApplySync();DrawFrame();timer.Start();
        }
        protected override void OnShown(EventArgs e){base.OnShown(e);ApplySync();}
        void Notice(string text){if(tray.Visible)tray.ShowBalloonTip(3500,"团栗",text,ToolTipIcon.Info);}
        void Persist(){
            try{config.Save(Location);} catch(Exception ex){Notice("没能保存设置。"+ex.Message);}
        }
        static int Bound(int x,int a,int b){return Math.Min(Math.Max(a,b),Math.Max(x,a));}
        static Point InArea(Rectangle area, Point p,Size sz){
            return new Point(Bound(p.X,area.Left,area.Right-sz.Width),Bound(p.Y,area.Top,area.Bottom-sz.Height));
        }
        void LayoutPet(bool home,Point pos,bool centered){
            var screen=home?Screen.PrimaryScreen:Screen.FromPoint(pos);
            Rectangle area=screen.WorkingArea;
            float z=Math.Min(Native.Scale(home?area.Location:pos)*config.Scale/100f,Math.Min(area.Width/304f,area.Height/258f));
            int w=Math.Max(80,(int)Math.Round(304*z));
            var size=new Size(w,(int)Math.Round(w*(double)CatArt.Height/CatArt.Width));
            if(home)pos=new Point(area.Left+12,area.Bottom-size.Height-2);
            else if(centered)pos.Offset(-size.Width/2,-size.Height/2);
            Bounds=new Rectangle(InArea(area,pos,size),size);
            if(ready)DrawFrame();
        }
        Point Center{get{return new Point(Left+Width/2,Top+Height/2);}}
        void ApplySync(){
            if(!ready)return;
            bool enable=Visible&&config.Sync&&!paused;
            if(enable==registered)return;
            if(Native.Keyboard(Handle,enable))registered=enable;
            else if(enable){
                config.Sync=false;
                Notice("系统未能启用键鼠同步，可从菜单重试。");
            }
        }
        protected override void WndProc(ref Message msg){
            if(msg.Msg==0x00FF && registered && config.Sync && Visible && !paused && brain.Time-lastKey>=.045 && Native.KeyboardActivity(msg.LParam)){
                lastKey=brain.Time;
                brain.Key();Active();
            }
            if(msg.Msg==0x007E || msg.Msg==0x02E0)displayChanged=true;
            if(msg.Msg==0x0021){msg.Result=new IntPtr(3);return;}
            base.WndProc(ref msg);
        }
        void Active(){activeUntil=brain.Time+.66;renderAt=0;}
        void Next(object sender,EventArgs e){
            if(restore.WaitOne(0)){Reveal();if(!config.Top)BringToFront();Active();}
            if(!Visible)return;
            if(displayChanged&&!held){displayChanged=false;LayoutPet(false,Center,true);}
            var pos=Cursor.Position;
            var buttons=MouseButtons;
            double now=clock.Elapsed.TotalSeconds,dt=now-last;last=now;
            bool moved=previous!=pos;
            bool click=(buttons&~previousButtons)!=0;
            bool listen=config.Sync&&!paused&&!held;
            brain.Tick(Math.Min(dt,4));
            if(listen&&(moved||click)&&!Bounds.Contains(pos)){
                brain.Mouse(click);Active();
            }
            previous=pos;previousButtons=buttons;
            float targetX=listen?Math.Max(-1f,Math.Min(1f,(pos.X-Center.X)/(Width*1.05f))):0;
            float targetY=listen?Math.Max(-1f,Math.Min(1f,(pos.Y-Center.Y)/(Height*1.4f))):0;
            float k=(float)(1-Math.Exp(-dt*10));
            gazeX+=(targetX-gazeX)*k;gazeY+=(targetY-gazeY)*k;
            if(held||brain.Time>=renderAt||brain.Blink>0)DrawFrame();
        }
        void DrawFrame(){
            if(!IsHandleCreated||ClientSize.Width<=0||ClientSize.Height<=0||ending)return;
            if(surface==null||surface.Size!=ClientSize){
                if(surface!=null)surface.Dispose();
                surface=new Surface(ClientSize);
            }
            surface.Canvas.Clear(Color.Transparent);
            art.Frame(surface.Canvas,surface.Size.Width,surface.Size.Height,brain,gazeX,gazeY);
            if(surface.Present(Handle,Location))failures=0;
            else if(++failures==3)Notice("暂时无法更新透明窗口，请检查显示设置。");
            renderAt=brain.Time+(brain.State==Mood.Sleep?.09:brain.State==Mood.Idle&&brain.Time>activeUntil?.055:.018);
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left)return;
            anchor=PointToScreen(e.Location); start=Location;
            held=true;Capture=true;hasStroke=false;
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            Point pos=PointToScreen(e.Location);
            if(held){
                int x=pos.X-anchor.X,y=pos.Y-anchor.Y;
                if(!dragging&&Math.Abs(x)+Math.Abs(y)>SystemInformation.DragSize.Width){
                    dragging=true;brain.Drag(true);
                }
                if(dragging){
                    Location=InArea(Screen.FromPoint(pos).WorkingArea,new Point(start.X+x,start.Y+y),Size);
                    Active();
                }
                return;
            }
            float scale=CatArt.Width/(float)ClientSize.Width;
            float px=e.X*scale-211,py=e.Y*scale-145;
            bool head=px*px/(119*119)+py*py/(102*102)<1;
            if(head&&hasStroke&&!paused){
                float dx=(pos.X-lastStroke.X)*scale,dy=(pos.Y-lastStroke.Y)*scale;
                if(dx*dx+dy*dy<3600)brain.Stroke(Math.Sqrt(dx*dx+dy*dy));
                Active();
            }
            lastStroke=pos;hasStroke=head;
        }
        protected override void OnMouseLeave(EventArgs e){hasStroke=false;base.OnMouseLeave(e);}
        void ReleasePet(bool poke){
            if(!held)return;
            held=false; Capture=false;
            if(dragging){
                dragging=false;brain.Drag(false);
                LayoutPet(false,Center,true);Persist();
            }else if(poke)brain.Poke();
            Active();
        }
        protected override void OnMouseUp(MouseEventArgs e){
            if(e.Button==MouseButtons.Left)ReleasePet(true);
            if(e.Button==MouseButtons.Right&&!held)OpenPanel(PointToScreen(e.Location));
            base.OnMouseUp(e);
        }
        protected override void OnMouseCaptureChanged(EventArgs e){
            if(!Capture&&held)ReleasePet(false);
            base.OnMouseCaptureChanged(e);
        }
        void Reveal(){
            if(!Visible){
                last=clock.Elapsed.TotalSeconds;
                previous=Cursor.Position;previousButtons=MouseButtons;
                Show();timer.Interval=16;ApplySync();DrawFrame();
            }
        }
        void OpenPanel(Point p){
            if(panel!=null&&!panel.IsDisposed){panel.Close();return;}
            bool auto=false;
            try{auto=Settings.Starts;}catch(Exception ex){Notice(ex.Message);}
            var state=new PanelState{Visible=Visible,Sleeping=brain.Sleeping,Sync=config.Sync,Sound=config.Sound,
                Top=config.Top,AutoStart=auto,Scale=config.Scale,SleepMinutes=config.Minutes};
            paused=true;ApplySync();
            panel=new PetPanel(state,badge,Command);
            panel.FormClosed+=delegate {
                paused=false;
                if(!ending){previous=Cursor.Position;previousButtons=MouseButtons;ApplySync();}
            };
            panel.Popup(p);
        }
        internal void Command(string action,int value){
            if(action=="quit"){Close();return;}
            if(action=="feed"||action=="home"||action=="nap")Reveal();
            switch(action){
                case "feed":brain.Feed();break;
                case "nap":if(value==1)brain.Nap();else brain.Wake();break;
                case "visible":
                    if(value==1)Reveal();else {Hide();ApplySync();timer.Interval=250;}
                    break;
                case "home":LayoutPet(true,Point.Empty,false);break;
                case "scale":config.Scale=value;LayoutPet(false,Center,true);break;
                case "sync":config.Sync=value==1;ApplySync();break;
                case "top":TopMost=config.Top=value==1;break;
                case "sound":brain.Sound=config.Sound=value==1;break;
                case "auto":
                    try{Settings.Starts=value==1;}
                    catch(Exception ex){Notice("无法更改开机启动。"+ex.Message);if(panel!=null)panel.Close();}
                    break;
                case "minutes":config.Minutes=value;brain.SleepAfter=value*60;break;
            }
            if(action=="scale"||action=="sync"||action=="top"||action=="sound"||action=="minutes"||action=="home")Persist();
            Active();
        }
        protected override void Dispose(bool disposing){
            if(disposing&&!ending){
                ending=true;ready=false;
                if(registered)Native.Keyboard(Handle,false);
                if(panel!=null&&!panel.IsDisposed)panel.Close();
                timer.Dispose();tray.Visible=false;tray.Dispose();
                brain.Dispose();art.Dispose();if(surface!=null)surface.Dispose();badge.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
