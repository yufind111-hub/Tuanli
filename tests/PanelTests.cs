using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Tuanli;
class Test {
  static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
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
          Check(p.Controls.Count==29,"Wrong number of buttons");
          foreach(Control c in p.Controls)foreach(Control other in p.Controls)
            if(c!=other)Check(!c.Bounds.IntersectsWith(other.Bounds),"Overlap "+c.AccessibleName+" "+other.AccessibleName);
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
      Console.WriteLine("All checks passed.");
      return 0;
    } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
  }
}
