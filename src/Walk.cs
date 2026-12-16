using System;
using System.Drawing;
using System.Windows.Forms;

namespace Tuanli {
    // Keep the saved desk position separate from a temporary trip along the screen.
    internal sealed class Trail {
        double x,y,t,jump,climb;
        int direction;
        bool started;
        public void Reset(Brain b){started=false;b.Stride=b.Climb=0;}
        public Point Step(Rectangle area,Size size,Point origin,Brain b,double dt){
            double min=area.Left,max=Math.Max(min,area.Right-size.Width);
            double top=area.Top,floor=Math.Max(top,area.Bottom-size.Height);
            double speed=size.Width*(b.Friend==Companion.Bee?.49:b.Friend==Companion.Whale?.27:.36);
            if(!started){
                started=true;x=origin.X;y=origin.Y;t=0;climb=0;jump=0;
                if(direction==0)direction=x<(min+max)*.5?1:-1;
            }
            t+=dt;
            if(climb>0){
                climb+=dt;
                double p=Math.Min(1,climb/3.8);
                y=floor-Math.Min(size.Height*1.8,floor-top)*Math.Sin(p*Math.PI);
                b.Climb=direction*(float)Math.Sin(p*Math.PI*2);
                if(p>=1){direction=-direction;climb=0;b.Climb=0;}
            }else{
                y=Math.Min(floor,y+speed*dt*1.8);
                x+=direction*speed*dt;
                if((x>=max||x<=min)&&y>=floor){climb=.001;jump=0;}
                else if(t>3.2&&y>=floor){jump=.78;t=0;}
            }
            x=Math.Min(max,Math.Max(min,x));y=Math.Min(floor,Math.Max(top,y));
            jump=Math.Max(0,jump-dt);
            double lift=jump>0?size.Height*.51*4*jump/.78*(1-jump/.78):0;
            b.Stride=direction;
            return new Point((int)x,(int)Math.Max(top,y-lift));
        }
    }

    internal sealed class Guest : Form {
        readonly Brain b=new Brain();
        readonly CatArt art=new CatArt();
        readonly Surface sprite;
        readonly Action<int> select;
        readonly Trail path=new Trail();
        double next;
        Point grip,anchor;
        bool moved;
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
        }
        public void Greet(int side){b.HighFive(side);}
        public void Step(double dt,Brain lead,bool roam,Point target){
            b.Tick(dt);b.Theme=lead.Theme;b.Weather=lead.Weather;
            if(roam&&b.State==Mood.Idle&&!Capture)Location=path.Step(Screen.FromRectangle(Bounds).WorkingArea,Size,Location,b,dt);
            else path.Reset(b);
            if(b.Time<next)return;
            next=b.Time+(roam||b.State!=Mood.Idle?.032:.07);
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
