using System;
using System.Windows.Forms;
using System.Drawing;
using System.Reflection;
class Smoke{
 const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
 static T State<T>(SeaPreview w,string field){return (T)typeof(SeaPreview).GetField(field,Private).GetValue(w);}
 static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
 static void DeskIdle(Tuanli.Brain b,string message){
  Check(b.WhaleTyping&&b.SeaReach<.001f&&b.SeaPress(false)<.001&&b.SeaPress(true)<.001&&b.LeftTap==0&&b.RightTap==0,message);
 }
 static void Trial(SeaPreview w,Action<int> step){
  // Exercise only the preview's stage callbacks. No real desktop input is sent.
  var track=typeof(SeaPreview).GetMethod("TrackStage",Private);
  float z=State<float>(w,"zoom");
  Action<MouseButtons,int,int,bool> pointer=(button,x,y,release)=>{
   var e=new MouseEventArgs(button,button==MouseButtons.None?0:1,(int)Math.Round(x*z),(int)Math.Round(y*z),0);
   track.Invoke(w,new object[]{e,release});
  };
  Click(w,"键鼠互动");
  var b=State<Tuanli.Brain>(w,"brain");
  DeskIdle(b,"Open pointer trial at keyboard");
  pointer(MouseButtons.None,540,140,false);
  Check(!State<bool>(w,"hasPosition"),"Panel must not activate the stage");
  for(int i=0;i<480;i++){
   step(1);
   DeskIdle(b,"No input must not restart the demonstration");
  }
  Capture(w,"mouse-idle");
  var keyDown=typeof(SeaPreview).GetMethod("OnKeyDown",Private);
  Action tap=()=>keyDown.Invoke(w,new object[]{new KeyEventArgs(Keys.K)});
  tap();step(1);tap();step(1);
  Check(b.LeftTap>.95&&b.RightTap==0&&b.SeaReach==0,"Suppress duplicate tap at 25 ms");
  tap();step(2);
  Check(b.RightTap>.95&&b.SeaReach==0,"Accept next hand at 50 ms");step(11);
  for(int i=0;i<32;i++){pointer(MouseButtons.None,212,290,false);step(1);}
  DeskIdle(b,"Repeated stationary coordinates");
  foreach(MouseButtons button in new[]{MouseButtons.Left,MouseButtons.Right}){
   pointer(button,212,290,false);step(2);
   pointer(button,212,290,true);step(12);
   DeskIdle(b,"No reach from a stationary click");
  }
  for(int i=0;i<16;i++){pointer(MouseButtons.None,212-8*i,290-7*i,false);step(1);}
  Check(State<bool>(w,"manual")&&b.WhaleTyping&&b.SeaReach>.98&&b.PointerX<-.44&&b.PointerY<-.24,"Manual motion");
  tap();step(2);Check(b.LeftTap>.95&&b.RightTap==0&&b.SeaReach>.98,"Free hand typing");
  step(40);
  DeskIdle(b,"Hand returns without any new input");
  foreach(MouseButtons button in new[]{MouseButtons.Left,MouseButtons.Right}){
   for(int i=0;i<18;i++){pointer(MouseButtons.None,119+i*10,200+i*9,false);step(1);}
   pointer(button,289,353,false);step(1);
   pointer(button,289,353,true);step(2);
   bool right=button==MouseButtons.Right;
   Check(b.SeaPress(right)>.95&&b.SeaPress(!right)<.01,"Brief click during mouse movement");
   step(9);
   Check(b.SeaPress(right)<.01,"Brief click releases correctly");
  }
  for(int i=0;i<18;i++){pointer(MouseButtons.None,119+i*10,200+i*9,false);step(1);}
  Check(b.SeaReach>.98,"Second movement");
  pointer(MouseButtons.Left,98,180,false);step(10);
  Check(b.SeaPress(false)>.99&&b.SeaPress(true)<.01,"Manual left down");
  pointer(MouseButtons.Left,420,345,false);step(10);
  Check(b.PointerX>.48&&b.PointerY>.24&&b.SeaPress(false)>.99&&b.SeaClickAge(false)>.4,"Continuous left drag");
  pointer(MouseButtons.Left,541,375,true);step(8);
  Check(b.SeaPress(false)<.01&&b.SeaPress(true)<.01&&b.PointerX<=1,"Left release outside stage");
  pointer(MouseButtons.Right,405,222,false);step(11);
  Check(b.SeaPress(true)>.99&&b.SeaPress(false)<.01,"Manual right down");
  pointer(MouseButtons.Right,112,126,false);step(12);
  Check(b.PointerX<-.46&&b.PointerY<-.58&&b.SeaPress(true)>.99&&b.SeaClickAge(true)>.4,"Continuous right drag");
  Capture(w,"mouse-manual");
  pointer(MouseButtons.Right,112,126,true);step(9);
  Check(b.SeaPress(false)<.01&&b.SeaPress(true)<.01,"Manual right release");
  Click(w,"暂停");
  double pausedAt=b.Time;float frozenX=b.PointerX;
  pointer(MouseButtons.Left,430,393,false);
  tap();
  Check(b.Time==pausedAt&&b.PointerX==frozenX&&State<MouseButtons>(w,"pressed")==MouseButtons.None,"Paused pointer input");
  Click(w,"继续");
  step(2);Check(b.LeftTap==0&&b.RightTap==0,"Paused keyboard input");step(42);
  for(int i=0;i<480;i++){
   step(1);
   DeskIdle(b,"Idle after drag");
  }
  Check(State<bool>(w,"manual")&&!State<bool>(w,"auto")&&State<Tuanli.Brain>(w,"brain")==b,"Stay in live mode after a prolonged stop");
  Capture(w,"mouse-return");
  Click(w,"重播当前动作");
  var replay=State<Tuanli.Brain>(w,"brain");
  step(32);DeskIdle(replay,"Replay starts with both hands at the keyboard");
  step(56);Check(replay.SeaPress(false)>.99,"Scripted left drag restored");
  step(217);
  Check(State<bool>(w,"manual")&&State<Tuanli.Brain>(w,"brain")==replay,"One-shot replay stops in live mode");
  pointer(MouseButtons.Left,406,150,false);step(10);
  DeskIdle(replay,"Click at a different location after replay must not reach");
  pointer(MouseButtons.Left,406,150,true);
  step(400);DeskIdle(replay,"No replay loop");
  pointer(MouseButtons.None,200,120,false);step(2);
  Check(State<bool>(w,"manual")&&replay.SeaReach>0,"Real movement reaches after replay");
  Click(w,"重播当前动作");step(88);
  var interrupted=State<Tuanli.Brain>(w,"brain");
  Check(interrupted.SeaPress(false)>.99,"Scripted left button is down");
  pointer(MouseButtons.Right,155,370,false);step(10);
  DeskIdle(interrupted,"Early takeover clears scripted motion and button state");
  pointer(MouseButtons.Right,155,370,true);
  Click(w,"自动演示");step(96);
  var tour=State<Tuanli.Brain>(w,"brain");
  Check(!State<bool>(w,"manual")&&State<bool>(w,"auto")&&tour.State==Tuanli.Mood.Five,"Restart full automatic tour");
  for(int i=0;i<650&&State<int>(w,"action")!=10;i++)step(1);
  Check(State<int>(w,"action")==10,"Pointer is in tour");
  pointer(MouseButtons.Right,220,110,false);step(32);
  DeskIdle(tour,"Full tour starts at the keyboard");
  step(55);
  Check(!State<bool>(w,"manual")&&tour.SeaPress(false)>.99&&tour.SeaPress(true)<.01,"Full tour ignores stage input");
  step(196);DeskIdle(tour,"Return to keyboard within full tour");
  step(22);Check(tour.State==Tuanli.Mood.Happy,"Full tour moves to the next action");
  Console.WriteLine("Manual preview passed: tap pacing, desk idle, stage bounds, both drags, release, pause, replay handoff and automatic tour.");
 }
 // Invoke the same tile callbacks without showing the window or starting its
 // timer. PerformClick() skips hidden controls. Only step() advances time.
 static void Click(Form w,string name){
  foreach(Button c in w.Controls)if(c.AccessibleName==name){
   c.GetType().GetMethod("OnClick",Private).Invoke(c,new object[]{EventArgs.Empty});return;
  }
  throw new Exception(name);
 }
 static void Paint(Control c,Graphics g){
  using(var args=new PaintEventArgs(g,c.ClientRectangle))
   c.GetType().GetMethod("OnPaint",Private).Invoke(c,new object[]{args});
 }
 static void Capture(Form w,string view){
  using(var bmp=new Bitmap(w.ClientSize.Width,w.ClientSize.Height)){
   using(var g=Graphics.FromImage(bmp)){
    g.Clear(w.BackColor);
    var state=g.Save();Paint(w,g);g.Restore(state);
    foreach(Button c in w.Controls){
     state=g.Save();g.TranslateTransform(c.Left,c.Top);Paint(c,g);g.Restore(state);
    }
   }
   bmp.Save("build/sea-preview-"+view+".png");
  }
 }
 [STAThread] static void Main(){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
  using(var w=new SeaPreview()){
    Capture(w,"stage");
    Check(!w.Visible&&!State<System.Windows.Forms.Timer>(w,"timer").Enabled,"Preview must stay off screen");
    DeskIdle(State<Tuanli.Brain>(w,"brain"),"Open at keyboard");
    Check(State<bool>(w,"manual")&&!State<bool>(w,"auto"),"Live by default");
    Click(w,"切换背景明暗");Click(w,"右击掌");var m=typeof(SeaPreview).GetMethod("Advance",BindingFlags.NonPublic|BindingFlags.Instance);
    m.Invoke(w,new object[]{.6});Click(w,"暂停");Capture(w,"night");
    Click(w,"打字");m.Invoke(w,new object[]{.05});Capture(w,"typing");
    Click(w,"切换背景明暗");Click(w,"键鼠互动");Click(w,"半速播放");
    Click(w,"重播当前动作");
    var b=(Tuanli.Brain)typeof(SeaPreview).GetField("brain",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(w);
    Action<int> step=n=>{for(int i=0;i<n;i++)m.Invoke(w,new object[]{.025});};
    step(36);DeskIdle(b,"Stationary lead-in");
    step(55);
    if(!b.WhaleTyping||b.SeaReach<.99||b.SeaPress(false)<.99||b.SeaPress(true)>.02)throw new Exception("L hold");
    Capture(w,"mouse-left");
    step(40);
    if(b.SeaPress(false)>.02||b.SeaPress(true)>.02)throw new Exception("L up");
    step(40);
    if(!b.WhaleTyping||b.SeaPress(true)<.99||b.SeaPress(false)>.02)throw new Exception("R hold");
    Click(w,"切换背景明暗");Capture(w,"mouse-right");
    Click(w,"暂停");Check(State<bool>(w,"paused"),"Pause");
    Click(w,"继续");Check(!State<bool>(w,"paused"),"Resume");
    step(50);
    if(b.SeaPress(false)>.02||b.SeaPress(true)>.02)throw new Exception("R up");
    step(54);
    if(b.SeaReach>.01||b.SeaPress(true)>.02)throw new Exception("Release");
    Trial(w,step);
    for(int i=0;i<1000;i++)m.Invoke(w,new object[]{.04});
  }
 }
}
