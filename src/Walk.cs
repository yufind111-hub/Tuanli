using System;
using System.Drawing;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed class Guest : Form {
        readonly Brain b=new Brain();
        readonly CatArt art=new CatArt();
        readonly Surface sprite;
        readonly Action<int> select;
        readonly Trail path=new Trail();
        double next;
        Point grip,anchor;
        bool moved;
        internal Brain Actor {get{return b;}}
        public int Id{get{return (int)b.Friend;}}
        protected override CreateParams CreateParams{
            get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x08000000;return p;}
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        public Guest(int id,Rectangle position,bool top,Action<int> choose){
            select=choose;b.Friend=(Companion)id;b.SleepAfter=0;
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;TopMost=top;
            Bounds=position;sprite=new Surface(position.Size);
        }
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button==MouseButtons.Left){Capture=true;moved=false;grip=e.Location;anchor=Cursor.Position;}
        }
        protected override void OnMouseMove(MouseEventArgs e){
            if(!Capture||e.Button!=MouseButtons.Left)return;
            Point p=Cursor.Position;
            if(!moved&&Math.Abs(p.X-anchor.X)+Math.Abs(p.Y-anchor.Y)<5)return;
            moved=true;
            var r=Screen.FromPoint(p).WorkingArea;
            Location=new Point(Math.Max(r.Left,Math.Min(r.Right-Width,p.X-grip.X)),Math.Max(r.Top,Math.Min(r.Bottom-Height,p.Y-grip.Y)));
        }
        protected override void OnMouseUp(MouseEventArgs e){
            Capture=false;
            if(e.Button==MouseButtons.Right)select(Id);
            else if(!moved)b.HighFive(e.X<Width/2?-1:1);
            else path.Drop();
        }
        public void Greet(int side){b.HighFive(side);}
        public void Step(double dt,Brain lead,bool roam,Point target){
            Step(dt,lead,roam,target,null,null);
        }
        public void Step(double dt,Brain lead,bool roam,Point target,DesktopWorld world,Rectangle[] obstacles){
            b.Tick(dt);b.Theme=lead.Theme;b.Weather=lead.Weather;
            if(roam&&b.State==Mood.Idle&&!Capture&&(b.Actions==null||!b.Actions.Holds(b.Time))){
                Location=world==null?path.Step(Screen.FromRectangle(Bounds).WorkingArea,Size,Location,b,dt):
                                     path.Step(world,Size,Location,b,dt,obstacles);
            }
            else path.Reset(b);
            if(b.Time<next)return;
            next=b.Time+(roam||b.Settling||b.State!=Mood.Idle||b.Actions!=null&&b.Actions.Active?.032:.07);
            sprite.Canvas.Clear(Color.Transparent);
            art.Frame(sprite.Canvas,Width,Height,b,Math.Sign(target.X-(Left+Width/2))*.84f,0);
            sprite.Present(Handle,Location);
        }
        protected override void Dispose(bool disposing){
            if(disposing){if(sprite!=null)sprite.Dispose();art.Dispose();b.Dispose();}
            base.Dispose(disposing);
        }
    }
}
