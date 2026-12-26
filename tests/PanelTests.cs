using System;
using System.Drawing;
using System.Windows.Forms;
using Tuanli;
class Test {
  static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
  static void CheckLayout(PetPanel p,int friends){
    Check(p.Controls.Count==29+friends,"Wrong number of buttons");
    Check(p.Controls[p.Controls.Count-1].AccessibleName=="形象与动作","Missing pose studio");
    Check(p.Controls[p.Controls.Count-2].AccessibleName.Contains("聊聊"),"Missing chat action");
    foreach(Control c in p.Controls){
      Check(p.ClientRectangle.Contains(c.Bounds),"Outside panel "+c.AccessibleName);
      foreach(Control other in p.Controls)
        if(c!=other)Check(!c.Bounds.IntersectsWith(other.Bounds),"Overlap "+c.AccessibleName+" "+other.AccessibleName);
    }
  }
  static void MoreFriends(Rectangle rect){
    using(var square=new Bitmap(80,80))
    using(var bob=new Bitmap(70,90))
    using(var happy=new BobPair(new Bitmap(20,20))){
      using(var g=Graphics.FromImage(square))g.Clear(Color.Gold);
      using(var g=Graphics.FromImage(bob))g.FillEllipse(Brushes.Gold,0,0,70,90);
      square.Tag="square";
      bob.Tag=happy;
      for(int n=4;n<=5;n++){
        var state=new PanelState { Visible=true,Sync=true,Roam=n==5,Dark=n==5,
            Pictures=new Bitmap[]{null,null,null,square,n==5?bob:null} };
        string called=""; int value=-1;
        using(var p=new PetPanel(state,(command,id)=>{called=command;value=id;})){
          p.Opacity=0;
          p.Popup(rect.Location);
          CheckLayout(p,n);
          Check(p.Controls[28].AccessibleName=="海绵宝宝","Square name");
          if(n==5)Check(p.Controls[29].AccessibleName=="鲍勃","Bob name");
          for(int i=0;i<n;i++){
            ((Button)p.Controls[25+i]).PerformClick();
            Check(called=="friend"&&value==i&&(int)state.Friend==i,"Friend switch "+i);
            Check(state.Picture==state.Pictures[i],"Stale portrait "+i);
          }
          using(var image=new Bitmap(p.Width,p.Height)){
            p.DrawToBitmap(image,p.ClientRectangle);
            image.Save(n==5?"build/v3-panel-bob.png":"build/v3-panel-square.png");
          }
          ((Button)p.Controls[25]).PerformClick();
          Check(state.Picture==null&&state.Friend==Companion.Cat,"Stale custom image on native friend");
          var roam=(Button)p.Controls[26+n];
          Check(roam.AccessibleName==(state.Roam?"停下":"漫游"),"Wrong roam action");
          roam.PerformClick();
          Check(called=="roam"&&value==0&&p.IsDisposed,"Roam action failed");
        }
      }
    }
  }
  [System.Runtime.InteropServices.DllImport("user32.dll")]
  static extern bool SetProcessDpiAwarenessContext(IntPtr handle);
  [STAThread]
  static int Main(){
    SetProcessDpiAwarenessContext(new IntPtr(-4));
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
    try {
      var rect = Screen.PrimaryScreen.WorkingArea;
      for (int i = 0; i < 7; i++) {
        var state = new PanelState { Visible=i!=1, Sleeping=i!=0, Sync=true, Sound=false, Top=true, AutoStart=false, Scale=100, SleepMinutes=2 };
        string called=""; int value=0;
        state.Playing=i==6;
        using(var p = new PetPanel(state,(n,v)=>{called=n; value=v;})){
          p.Opacity=0;
          p.Popup(i==0?new Point(rect.Left,rect.Top):new Point(rect.Right-1,rect.Bottom-1));
          Check(rect.Contains(p.Bounds),"Bounds "+p.Bounds.ToString()+" outside "+rect.ToString());
          Check(!p.IsDisposed && p.Visible,"Popup not opened");
          CheckLayout(p,3);
          if(i==0)using(var image=new Bitmap(p.Width,p.Height)){
            p.DrawToBitmap(image,p.ClientRectangle);image.Save("build/wardrobe.png");
          }
          Action<int,string,int> click = (idx,n,v)=>{
            called="";
            ((Button)p.Controls[idx]).PerformClick();
            Check(called==n && (n=="" || v==value),n+":"+v+" failed. got "+called+":"+value);
          };
          click(15,"theme",0);click(17,"theme",2);click(18,"theme",3);
          click(26,"friend",1);click(27,"friend",2);click(25,"friend",0);
          Check(state.Theme==3,"Switch changed outfit");
          click(20,"volume",40);click(24,"sound",0);
          click(3,"scale",75); click(3,"",0); click(4,"scale",100);
          click(4,"scale",125); click(4,"scale",150); click(4,"scale",175); click(4,"",0);
          click(5,"minutes",1); click(5,"minutes",0); click(6,"minutes",1);
          click(6,"minutes",2); click(6,"minutes",5); click(6,"minutes",10); click(6,"minutes",0);
          click(7,"sync",0); click(8,"sound",1); click(9,"top",0); click(10,"auto",1);
          Check(!p.IsDisposed && p.Visible,"Popup prematurely closed");
          Console.WriteLine("State and bounds passed "+p.Bounds);
          if(i==0) click(0,"feed",1);
          if(i==1) click(1,"nap",0);
          if(i==2) click(2,"visible",0);
          if(i==3) click(11,"home",1);
          if(i==4) click(12,"quit",1);
          if(i==5) click(14,"play",1);
          if(i==6) click(14,"play",0);
          Check(p.IsDisposed && !p.Visible,"Popup did not close");
        }
      }
      MoreFriends(rect);
      Console.WriteLine("Panel layout, 3-5 friends, portraits and roam controls passed.");
      return 0;
    } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
  }
}
