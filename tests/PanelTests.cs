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
      using(var icon = new Icon(@"build\Tuanli.ico",64,64))
      for (int i = 0; i < 5; i++) {
        var state = new PanelState { Visible=i!=1, Sleeping=i!=0, Sync=true, Sound=false, Top=true, AutoStart=false, Scale=100, SleepMinutes=2 };
        string called=""; int value=0;
        using(var p = new PetPanel(state,icon,(n,v)=>{called=n; value=v;})){
          p.Opacity=0;
          p.Popup(i==0?new Point(rect.Left,rect.Top):new Point(rect.Right-1,rect.Bottom-1));
          Check(rect.Contains(p.Bounds),"Bounds "+p.Bounds.ToString()+" outside "+rect.ToString());
          Check(!p.IsDisposed && p.Visible,"Popup not opened");
          Check(p.Controls.Count==14,"Wrong number of buttons");
          Action<int,string,int> click = (idx,n,v)=>{
            called="";
            ((Button)p.Controls[idx]).PerformClick();
            Check(called==n && (n=="" || v==value),n+":"+v+" failed. got "+called+":"+value);
          };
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
          Check(p.IsDisposed && !p.Visible,"Popup did not close");
        }
      }
      Console.WriteLine("All checks passed.");
      return 0;
    } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
  }
}
