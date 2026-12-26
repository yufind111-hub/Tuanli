using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("团栗")]
[assembly: AssemblyDescription("团栗 · 互动桌宠")]
[assembly: AssemblyProduct("团栗")]
[assembly: AssemblyVersion("5.0.0.0")]
[assembly: AssemblyFileVersion("5.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
namespace Tuanli
{
    internal static class Program
    {
        [STAThread] static void Main(){
            // csc builds this as a standalone EXE. Set the network switches before
            // any System.Net objects are created, including the update checker.
            ConfigureNetwork();
            bool fresh;
            using(var gate=new Mutex(true,@"Local\Tuanli.DesktopPet.Singleton",out fresh))
            using(var restore=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Tuanli.DesktopPet.Show")){
                if(!fresh){restore.Set();return;}
                try{
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    using(var window=new Pet(restore)){
                        if(Array.IndexOf(Environment.GetCommandLineArgs(),"--show-whale")>=0)
                            window.Shown+=(s,e)=>window.Command("friend",(int)Companion.Whale);
                        Application.Run(window);
                    }
                }catch(Exception ex){
                    MessageBox.Show(ex.Message,"团栗遇到问题",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }finally{gate.ReleaseMutex();}
            }
        }
        internal static void ConfigureNetwork(){
            AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto",false);
            AppContext.SetSwitch("Switch.System.Net.DontEnableSystemDefaultTlsVersions",false);
        }
    }

    internal sealed partial class Pet : Form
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
        Point anchor,start,lastStroke,previous,downPoint,dragPoint;
        MouseButtons previousButtons;
        float gazeX,gazeY;
        double last,renderAt,activeUntil,lastKey=-1;
        int failures;
        bool fastClock;
        void FastClock(bool active){
            if(active!=fastClock)fastClock=Native.FrameClock(active);
        }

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
            config=settings;brain.ExternalSpeech=true;
            chatProfile=new ChatProfile(config.AiFolder);
            options=chatProfile.Load(out damagedChatProfile);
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
            config.LoadLife();
            ChooseCharacter();
            brain.Picture=Book.Pictures[Book.Selected];brain.Hour=DateTime.Now.Hour;brain.Weather=Book.Weather;
            brain.Interacted=Reward;
            brain.SleepAfter=config.Minutes*60;brain.Sound=config.Sound;TopMost=config.Top;
            brain.Theme=config.Theme;brain.Volume=config.Volume;brain.Friend=config.Friend;UpdateActors();
            timer.Interval=8;
            timer.Tick+=Next;
            LayoutPet(!config.Position.HasValue,config.Position??Point.Empty,false);
        }
        protected override void OnLoad(EventArgs e){
            base.OnLoad(e);
            LoadSkin();
            if(brain.Skin!=null)ChooseCharacter();
            tray.Visible=true;ready=true;
            previous=Cursor.Position; previousButtons=MouseButtons;
            clock.Start();ApplySync();DrawFrame();timer.Start();
            BeginWorld();
        }
        protected override void OnShown(EventArgs e){base.OnShown(e);ApplySync();}
        void Notice(string text){if(tray.Visible)tray.ShowBalloonTip(3500,"团栗",text,ToolTipIcon.Info);}
        void Persist(){
            try{config.Save(Book.Roam&&config.Position.HasValue?config.Position.Value:Location);} catch(Exception ex){Notice("没能保存设置。"+ex.Message);}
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
            if(!enable)brain.StopSeaPointer();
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
                AtDesk(true);brain.Key();Active();
            }
            if(msg.Msg==0x007E || msg.Msg==0x02E0)displayChanged=true;
            if(msg.Msg==0x0021){msg.Result=new IntPtr(3);return;}
            base.WndProc(ref msg);
        }
        void Active(){if(brain.Time>=activeUntil)renderAt=0;activeUntil=brain.Time+.66;}
        void Next(object sender,EventArgs e){
            if(restore.WaitOne(0)){Reveal();if(!config.Top)BringToFront();Active();}
            if(!Visible)return;
            if(displayChanged&&!held){displayChanged=false;AtDesk(false);LayoutPet(false,Center,true);Gather();}
            var pos=Cursor.Position;
            var buttons=MouseButtons;
            double now=clock.Elapsed.TotalSeconds,dt=now-last;last=now;
            bool moved=previous!=pos;
            bool click=(buttons&~previousButtons)!=0;
            bool listen=config.Sync&&!paused&&!held;
            brain.Tick(Math.Min(dt,4));
            if(!paused)brain.StepChatMotion();
            bool outside=!Bounds.Contains(pos)&&!OverSpeech(pos);
            brain.SeaDeskRest=listen&&!walking&&!route.InFlight;
            if(listen&&(brain.Friend==Companion.Whale&&!brain.ImageBody||brain.SkinUsesRig)){
                var screen=Screen.FromPoint(pos).Bounds;
                bool left=outside&&(buttons&MouseButtons.Left)!=0;
                bool right=outside&&(buttons&MouseButtons.Right)!=0;
                brain.WhalePointer(2f*(pos.X-screen.X)/screen.Width-1,2f*(pos.Y-screen.Y)/screen.Height-1,left,right);
            }
            if(listen&&(moved||click)&&outside){
                brain.Mouse(click);Active();
            }
            previous=pos;previousButtons=buttons;
            float targetX=listen?Math.Max(-1f,Math.Min(1f,(pos.X-Center.X)/(Width*1.05f))):0;
            float targetY=listen?Math.Max(-1f,Math.Min(1f,(pos.Y-Center.Y)/(Height*1.4f))):0;
            float k=(float)(1-Math.Exp(-dt*10));
            gazeX+=(targetX-gazeX)*k;gazeY+=(targetY-gazeY)*k;
            brain.Nearby(targetX,targetY,listen);
            WorldTick(Math.Min(dt,.1),listen&&click);
            if(held||brain.Time+.002>=renderAt||brain.Blink>0)DrawFrame();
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
            SyncSpeech();
            double interval=brain.Party?1.0/36:brain.State==Mood.Sleep?.083:brain.Stride==0&&brain.State==Mood.Idle&&brain.Time>activeUntil&&!brain.Talking&&brain.CurrentFace==Affect.Neutral?.055:1.0/60;
            FastClock(interval<.03&&Visible);
            renderAt=renderAt>0&&renderAt<=brain.Time+.002?Math.Max(brain.Time,renderAt+interval):brain.Time+interval;
        }
        Point ActorPoint(Point p){
            float z=brain.SceneScale;
            return new Point((int)Math.Round(215+(p.X-215)/z),(int)Math.Round(346+(p.Y-346)/z));
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left)return;
            anchor=dragPoint=PointToScreen(e.Location); start=Location;
            downPoint=new Point(e.X*440/ClientSize.Width,e.Y*374/ClientSize.Height);
            if(brain.GiftHit(downPoint.X,downPoint.Y)){OpenGift(DateTime.Today);return;}
            downPoint=ActorPoint(downPoint);
            brain.GrabBall(downPoint.X,downPoint.Y);
            held=true;Capture=true;hasStroke=false;
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            Point pos=PointToScreen(e.Location);
            if(held){
                if(brain.Holding){
                    var point=ActorPoint(new Point(e.X*440/ClientSize.Width,e.Y*374/ClientSize.Height));
                    brain.MoveBall(point.X,point.Y);
                    Active();return;
                }
                int x=pos.X-anchor.X,y=pos.Y-anchor.Y;
                if(!dragging&&Math.Abs(x)+Math.Abs(y)>SystemInformation.DragSize.Width){
                    dragging=true;brain.Drag(true);
                }
                if(dragging){
                    brain.DragDelta((pos.X-dragPoint.X)*440.0/Width,(pos.Y-dragPoint.Y)*374.0/Height);
                    dragPoint=pos;
                    Location=InArea(Screen.FromPoint(pos).WorkingArea,new Point(start.X+x,start.Y+y),Size);
                    Active();
                }
                return;
            }
            float scale=CatArt.Width/(float)ClientSize.Width;
            float px=(e.X*scale-215)/brain.SceneScale+4,py=(e.Y*scale-346)/brain.SceneScale+201;
            bool head=brain.ImageBody?brain.TouchHead(px+211,py+145):
                brain.Friend==Companion.Whale?brain.WhaleHeadHit(px+211,py+145):px*px/(119*119)+py*py/(102*102)<1;
            if(head&&hasStroke&&!paused&&!brain.Party){
                float dx=(pos.X-lastStroke.X)*scale,dy=(pos.Y-lastStroke.Y)*scale;
                if(dx*dx+dy*dy<3600)brain.Stroke(Math.Sqrt(dx*dx+dy*dy),px+211);
                Active();
            }
            lastStroke=pos;hasStroke=head;
        }
        protected override void OnMouseLeave(EventArgs e){hasStroke=false;base.OnMouseLeave(e);}
        void ReleasePet(bool poke){
            if(!held)return;
            held=false; Capture=false;
            if(brain.Holding)brain.Toss();
            else if(dragging){
                dragging=false;brain.Drag(false);
                LayoutPet(false,Center,true);config.Position=Location;Persist();
                if(Book.Roam){route.Drop();lastInput=brain.Time-4;}
            }else if(poke){
                int x=downPoint.X,y=downPoint.Y;
                bool wing=brain.Friend==Companion.Bee&&(x<95||x>327)&&y>=114&&y<270;
                if(brain.ImageBody){
                    if(brain.SkinBounds.Contains(x,y)&&y>brain.SkinBounds.Top+brain.SkinBounds.Height*.36&&
                       (Math.Abs(x-220)>brain.SkinBounds.Width*.2||y>=brain.SkinBounds.Bottom-40))
                        brain.HighFive(x<220?-1:1);
                    else brain.Poke();
                }
                else if(brain.Friend==Companion.Whale)brain.WhaleTouch(x,y);
                else if(wing||(x<80&&y>153&&y<278))brain.TugTail();
                else if(y>=247&&y<302&&(Math.Abs(x-136)<36||Math.Abs(x-266)<36))brain.HighFive(x<200?-1:1);
                else brain.Poke();
            }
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
                Show();timer.Interval=8;ApplySync();UpdateActors();worldCheck=0;DrawFrame();Gather();
            }
        }
        void OpenPanel(Point p){
            if(panel!=null&&!panel.IsDisposed){panel.Close();return;}
            bool auto=false;
            try{auto=Settings.Starts;}catch(Exception ex){Notice(ex.Message);}
            var state=new PanelState{Visible=Visible,Sleeping=brain.Sleeping,Sync=config.Sync,Sound=config.Sound,
                Top=config.Top,AutoStart=auto,Scale=config.Scale,SleepMinutes=config.Minutes,
                Playing=brain.Playing,Volume=config.Volume,Theme=config.Theme,Friend=config.Friend,Picture=brain.Picture,Pictures=Book.Pictures,Roam=Book.Roam,Dark=Book.Dark};
            state.Costume=brain.Skin;
            state.ActiveName=()=>role.Data.Name;
            CancelOpening();brain.EndActivity();
            paused=true;ApplySync();
            panel=new PetPanel(state,Command);
            panel.FormClosed+=delegate {
                paused=false;
                if(!ending){previous=Cursor.Position;previousButtons=MouseButtons;ApplySync();}
            };
            panel.Popup(p);
        }
        internal void Command(string action,int value){
            if(action=="quit"){Close();return;}
            if(action=="friend"||action=="visible"||action=="poses"||action=="play"||action=="nap"||action=="feed"||action=="restore"||action=="center"||action=="import"){
                CancelOpening();brain.EndActivity();
            }
            if(action=="poses"){EditSkin();return;}
            if(action=="character"){EditCharacter();return;}
            if(action=="chat"){OpenChat();return;}
            bool reopen=action=="friend"&&Chatting;
            if(action=="friend"&&value>=0&&value<Book.Count){
                if(value==Book.Selected&&brain.Skin==null&&brain.Picture==Book.Pictures[value]&&(int)brain.Friend==value)return;
                CloseChat();HideSkin();
            }
            if((action=="visible"&&value==0)||
               action=="originals"||action=="restore"||action=="import")CloseChat();
            if(action=="top"&&Chatting)chat.TopMost=value==1;
            if(StudioAction(action,value))return;
            if(action=="visible"||action=="friend"||action=="home")brain.CancelParty();
            if(action=="home"||action=="scale"||action=="friend"||action=="nap"||action=="feed"||action=="play"||action=="visible")AtDesk(false);
            if(action=="feed"||action=="home"||action=="nap"||action=="play")Reveal();
            switch(action){
                case "feed":brain.Feed();break;
                case "play":brain.Play(value==1);break;
                case "theme":if(Book.Has(value)){brain.Dress(value);Book.Outfit=config.Theme=brain.Theme;Book.Dirty=true;Persist();}break;
                case "friend":if(value>=0&&value<Book.Count){
                    brain.Choose(value);config.Friend=brain.Friend;Book.Selected=value;Book.Meet(DateTime.Today);UpdateActors();
                    Book.Dirty=true;Persist();Gather();ChooseCharacter();
                    if(reopen)OpenChat();
                }break;
                case "volume":brain.Volume=config.Volume=value;brain.Sound=config.Sound=true;Persist();break;
                case "nap":if(value==1)brain.Nap();else brain.Wake();break;
                case "visible":
                    if(value==1)Reveal();else {Dismiss();DismissSpeech();Hide();FastClock(false);ApplySync();timer.Interval=250;}
                    break;
                case "home":LayoutPet(true,Point.Empty,false);config.Position=Location;lastInput=brain.Time;break;
                case "scale":config.Scale=value;LayoutPet(false,Center,true);config.Position=Location;break;
                case "sync":config.Sync=value==1;ApplySync();break;
                case "top":TopMost=config.Top=value==1;if(hub!=null&&!hub.IsDisposed)hub.TopMost=TopMost;break;
                case "sound":brain.Sound=config.Sound=value==1;break;
                case "auto":
                    try{Settings.Starts=value==1;}
                    catch(Exception ex){Notice("无法更改开机启动。"+ex.Message);if(panel!=null)panel.Close();}
                    break;
                case "minutes":config.Minutes=value;brain.SleepAfter=value*60;break;
            }
            if(action=="scale"||action=="sync"||action=="top"||action=="sound"||action=="minutes"||action=="home")Persist();
            if(action=="scale"||action=="top"||action=="home")Gather();
            if(action=="friend"||action=="theme")FlushBook();
            Active();
        }
        protected override void Dispose(bool disposing){
            if(disposing&&!ending){
                ending=true;ready=false;
                FastClock(false);
                if(speech!=null)speech.Dispose();
                EndWorld();
                if(loadedSkin!=null)loadedSkin.Dispose();
                if(registered)Native.Keyboard(Handle,false);
                if(panel!=null&&!panel.IsDisposed)panel.Close();
                timer.Dispose();tray.Visible=false;tray.Dispose();
                brain.Dispose();art.Dispose();if(surface!=null)surface.Dispose();badge.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
