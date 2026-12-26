using System;
using System.IO;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Tuanli
{
    internal sealed partial class Settings
    {
        readonly string Folder, FileName;
        internal string AiFolder {get{return Folder;}}
        public Settings() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tuanli")) {}
        internal Settings(string directory){
            Folder=directory;
            FileName=Path.Combine(Folder,"settings.ini");
        }
        const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
        static string Command { get {return "\""+Application.ExecutablePath+"\"";} }
        public bool Sync=true,Top=true,Sound;
        public int Scale=100,Minutes=2,Theme=1,Volume=60;
        public Companion Friend;
        public Point? Position;
        public static bool Starts{
            get{
                using(var key=Registry.CurrentUser.OpenSubKey(Run))
                    return key!=null && string.Equals(key.GetValue("Tuanli") as string,Command,StringComparison.OrdinalIgnoreCase);
            }
            set{
                using(var key=Registry.CurrentUser.CreateSubKey(Run)){
                    if(value)key.SetValue("Tuanli",Command);
                    else if(Starts)key.DeleteValue("Tuanli",false);
                }
            }
        }
        public void Read(){
            if(!File.Exists(FileName))return;
            int? x=null,y=null;
            foreach(string line in File.ReadAllLines(FileName)){
                string[] a=line.Split('=');int n;
                if(a.Length!=2||!int.TryParse(a[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out n))continue;
                switch(a[0]){
                    case "scale": if(n>=75&&n<=175&&n%25==0)Scale=n;break;
                    case "minutes": if(n==0||n==1||n==2||n==5||n==10)Minutes=n;break;
                    case "left": x=n;break;
                    case "top": y=n;break;
                    case "sound": Sound=n==1;break;
                    case "volume": if(n>=20&&n<=100&&n%20==0)Volume=n;break;
                    case "theme": if(n>=0&&n<=9)Theme=n;break;
                    case "friend": if(n>=0&&n<=(int)Companion.CustomB)Friend=(Companion)n;break;
                    case "sync": Sync=n==1;break;
                    case "pinned": Top=n==1;break;
                }
            }
            if(x.HasValue&&y.HasValue&&Math.Abs((long)x.Value)<1000000&&Math.Abs((long)y.Value)<1000000)
                Position=new Point(x.Value,y.Value);
        }
        public void Save(Point location){
            Position=location;
            Directory.CreateDirectory(Folder);
            var tmp=FileName+".new";
            File.WriteAllLines(tmp,new[]{
                "scale="+Scale,"minutes="+Minutes,"sound="+(Sound?1:0),"sync="+(Sync?1:0),
                "pinned="+(Top?1:0),"left="+location.X,"top="+location.Y,
                "theme="+Theme,"volume="+Volume,"friend="+(int)Friend
            });
            if(File.Exists(FileName))File.Replace(tmp,FileName,null);else File.Move(tmp,FileName);
        }
    }
}
