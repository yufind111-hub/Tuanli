using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Tuanli {
    internal struct WindowEdge {
        internal readonly long Id;
        internal readonly Rectangle Bounds;
        internal WindowEdge(long id, Rectangle bounds) { Id=id; Bounds=bounds; }
    }

    // One geometry sample shared by the lead and all guests. Only visible bounds and
    // transient window IDs are retained, in front-to-back order, never titles or text.
    internal sealed class DesktopWorld {
        internal Rectangle[] Areas { get; private set; }
        internal bool Multi { get; set; }
        internal WindowEdge[] Windows { get; private set; }
        static readonly WindowEdge[] Empty=new WindowEdge[0];
        double nextWindows, nextScreens;
        bool watching;
        internal DesktopWorld() {
            Areas=new[]{SystemInformation.WorkingArea};
            Windows=Empty;
        }
        internal DesktopWorld(Rectangle[] areas,params WindowEdge[] windows){
            Multi=true; SetScene(areas,windows);
        }
        internal void SetScene(Rectangle[] areas,params WindowEdge[] windows){
            if(areas==null||areas.Length==0)throw new ArgumentException("Missing monitor");
            Areas=areas;Windows=windows??Empty;
        }
        internal void Update(double time,bool allowWindows,bool multiMonitor){
            Multi=multiMonitor;
            if(time>=nextScreens){
                nextScreens=time+.65;
                Screen[] screens=Screen.AllScreens;
                if(screens.Length>0)Areas=Array.ConvertAll(screens,s=>s.WorkingArea);
            }
            if(!allowWindows){watching=false;Windows=Empty;return;}
            if(watching&&time<nextWindows)return;
            watching=true;nextWindows=time+.10;
            Windows=SampleWindows();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Rect { internal int Left,Top,Right,Bottom; }
        delegate bool Enumerator(IntPtr handle, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(Enumerator callback, IntPtr data);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out uint process);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr handle,int index);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr handle,out Rect bounds);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int type,out Rect bounds,int length);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int type,out int flags,int length);
        static WindowEdge[] SampleWindows(){
            var list=new List<WindowEdge>(12);
            uint process=GetCurrentProcessId();
            IntPtr shell=GetShellWindow();
            EnumWindows(delegate(IntPtr h,IntPtr unused){
                uint owner;int hidden;Rect bounds;
                const int toolWindow=0x80, transparent=0x20, noActivate=0x08000000;
                if(h==shell||!IsWindowVisible(h)||IsIconic(h)||
                    GetWindowThreadProcessId(h,out owner)==0||owner==process||
                    (GetWindowLong(h,-20)&(toolWindow|transparent|noActivate))!=0)return true;
                if(DwmGetWindowAttribute(h,14,out hidden,4)==0&&hidden!=0)return true; // DWMWA_CLOAKED
                if(DwmGetWindowAttribute(h,9,out bounds,16)!=0&&!GetWindowRect(h,out bounds))return true;
                var rect=Rectangle.FromLTRB(bounds.Left,bounds.Top,bounds.Right,bounds.Bottom);
                if(rect.Width>=120&&rect.Height>=76)list.Add(new WindowEdge(h.ToInt64(),rect));
                return list.Count<32;
            },IntPtr.Zero);
            return list.ToArray();
        }
        internal bool Exposed(int index,double x,double y){
            var pt=new Point((int)Math.Round(x),(int)Math.Round(y));
            for(int i=0;i<index;i++)if(Windows[i].Bounds.Contains(pt))return false;
            return true;
        }
        internal int Find(long id){
            for(int i=0;i<Windows.Length;i++)if(Windows[i].Id==id)return i;
            return -1;
        }
        internal bool Includes(Rectangle area){
            return Array.IndexOf(Areas,area)>=0;
        }
        internal Rectangle Nearest(double x,double y){
            double best=double.MaxValue;
            Rectangle chosen=Areas[0];
            foreach(var area in Areas){
                double dx=Math.Max(0,Math.Max(area.Left-x,x-area.Right));
                double dy=Math.Max(0,Math.Max(area.Top-y,y-area.Bottom));
                double distance=dx*dx+dy*dy;
                if(distance<best){best=distance;chosen=area;}
            }
            return chosen;
        }
    }
    // Simulate in desktop pixels. The y-origin is the top of the translucent form,
    // not the feet. Monitor bounds include that form; window contacts use the feet.
    internal sealed class Trail {
        enum Mode { Air, Floor, Wall, Side, Ledge, Crossing }
        Mode state;
        Rectangle area, otherArea, previousWindow;
        int width,height,direction,rollSign;
        bool active,dropped,verticalPass;
        long support,ignore;
        double x,y,vy,peak,clock,sinceJump,sinceRest,rest,roll,impact,flightSpeed,ignoreFor;
        double fromX,fromY,toX,toY,passLength,entry;
        double Feet { get{return height*(346.0/374.0);} }
        double Center { get{return x+width*(215.0/440.0);} }
        double Right { get{return Math.Max(area.Left,area.Right-width);} }
        double Floor { get{return Math.Max(area.Top,area.Bottom-height);} }
        internal bool Attached { get{return active&&(state==Mode.Ledge||state==Mode.Side||state==Mode.Wall);} }
        internal bool InFlight { get{return dropped||(active&&(state==Mode.Air||state==Mode.Crossing||roll>0));} }

        internal void Drop(){active=false; dropped=true;}
        internal void Reset(Brain b){
            active=dropped=false;
            b.Stride=0;
            b.Climb=b.Rest=b.Roll=b.ImpactSquash=b.Airborne=0;
            b.Perched=false;b.TravelPhase=null;b.TravelTurn=0;b.EntryWeight=1;
        }
        internal Point Step(Rectangle field,Size size,Point origin,Brain b,double dt){
            return Step(new DesktopWorld(new[]{field}),size,origin,b,dt,null);
        }
        static double Clamp(double a,double min,double max){return Math.Max(min,Math.Min(max,a));}
        static double Ease(double x){x=Clamp(x,0,1);return x*x*(3-2*x);}
        void Enter(Mode next){
            state=next;clock=0;
        }
        void Init(DesktopWorld world,Size size,Point origin,Brain b){
            active=true;width=size.Width;height=size.Height;
            b.TravelTurn=b.Steps.BodyTurn;
            b.TravelPhase=0;b.MovieTime=0;
            area=world.Nearest(origin.X+.5*width,origin.Y+.5*height);
            x=Clamp(origin.X,area.Left,Right);
            y=Clamp(origin.Y,area.Top,Floor);
            if(direction==0||dropped)direction=x<(area.Left+Right)*.5?1:-1;
            support=ignore=0;
            ignoreFor=roll=impact=sinceRest=rest=0;
            sinceJump=(int)b.Friend*.37;
            BeginFall(0,dropped?0:.55);
            // A release just below the edge is snapped to it, even on low frame rates.
            int pick=-1;
            double near=height*(dropped?.16:.035);
            for(int i=0;i<world.Windows.Length;i++){
                Rectangle w=world.Windows[i].Bounds;
                double diff=Math.Abs(y+Feet-w.Top);
                if(diff<near&&CanLand(world,i)){
                    pick=i;near=diff;
                }
            }
            if(pick>=0)Sit(world.Windows[pick]);
            else if(dropped)TrySide(world,true);
            else if(y>=Floor){Enter(Mode.Floor);hold=0;}
            // Start with the feet closest together in either direction.
            // Ease the limbs into their first step while the clock accelerates.
            entry=state==Mode.Floor?0:1;
            if(b.WalkMovie==null&&state==Mode.Floor&&direction>0)b.TravelPhase=.5;
            dropped=false;
        }
        internal Point Step(DesktopWorld world,Size size,Point origin,Brain b,double dt,Rectangle[] obstacles){
            if(!active||width!=size.Width||height!=size.Height||!world.Includes(area)||
                (state==Mode.Crossing&&(!world.Multi||!world.Includes(otherArea))))
                Init(world,size,origin,b);
            if(state==Mode.Side||state==Mode.Ledge)Follow(world);
            Gait gait=b.WalkMovie==null?Gait.For(b.Nature):b.WalkMovie.Gait;
            // Preserve the existing jump ranges and rebound timing.
            double flight=width*(b.Friend==Companion.Bee?.28:b.Friend==Companion.Whale?.40:
                b.Friend==Companion.CustomA?.59:b.Friend==Companion.CustomB?.49:.54);
            double phase=b.TravelPhase??0;
            // Substep to keep narrow ledges reliable when the UI is busy.
            double left=Math.Min(dt,.25);
            while(left>0){
                double h=Math.Min(left,1.0/100);left-=h;
                clock+=h;
                if(ignoreFor>0){ignoreFor-=h;if(ignoreFor<=0)ignore=0;}
                impact=Math.Max(0,impact-h);
                roll=Math.Max(0,roll-h);
                // Advance only on the floor or an exposed ledge. A moving
                // window, an obstacle, flight and climbing never drive phase.
                int previousDirection=direction;
                double previousPhase=phase;
                switch(state){
                    case Mode.Crossing: Cross();break;
                    case Mode.Air: Fall(world,flight,h);break;
                    case Mode.Floor: Walk(world,gait,ref phase,h,b);break;
                    case Mode.Side: Ascend(world,h);break;
                    case Mode.Wall:
                        y=Math.Max(area.Top,y-height*h*1.48);
                        if(clock>1.15||y<=area.Top){
                            direction=-direction;BeginFall(-height*.82,1.24);
                        }
                        break;
                    case Mode.Ledge: AlongTop(world,gait,ref phase,h,b);break;
                }
                if(state!=Mode.Crossing){
                    if(obstacles!=null&&state!=Mode.Side&&state!=Mode.Wall)Avoid(obstacles,h);
                    x=Clamp(x,area.Left,Right);y=Clamp(y,area.Top,Floor);
                }
                if(b.WalkMovie!=null&&previousPhase!=phase)b.MovieTime+=h;
                if(b.WalkMovie==null&&previousDirection!=direction)phase=WalkCycle.Wrap(WalkCycle.Stance-phase);
                bool sitting=(state==Mode.Floor||state==Mode.Ledge)&&clock<hold;
                rest=Clamp(rest+(sitting?h/Brain.StopDuration:-5*h),0,1);
                // Turn into a new heading without flipping the upper body on
                // contact with a window edge or a second pet.
                b.TravelTurn+=(float)Clamp(direction-b.TravelTurn,-h*9,h*9);
            }
            entry=Clamp(entry+Math.Min(dt,.25)/.125,0,1);
            b.EntryWeight=(float)Ease(entry);
            b.TravelPhase=phase;
            b.Stride=direction;
            b.Climb=state==Mode.Side||state==Mode.Wall?direction:0;
            b.Rest=(float)Ease(rest);
            b.Perched=state==Mode.Ledge;
            b.Airborne=(float)(state==Mode.Air?Ease(clock/.11):state==Mode.Crossing&&!verticalPass?Math.Sin(Math.PI*Clamp(clock/passLength,0,1)):0);
            b.ImpactSquash=(float)Math.Sin(Math.PI*impact/.19);
            b.Roll=roll>0?(float)(360*rollSign*Ease(1-roll/.57)):0;
            return new Point((int)Math.Round(x),(int)Math.Round(y));
        }

        double hold;
        void BeginFall(double velocity,double horizontal){
            Enter(Mode.Air);support=0;
            vy=velocity;peak=y;flightSpeed=horizontal;
        }
        void Fall(DesktopWorld world,double speed,double h){
            double y0=y;
            x+=direction*speed*flightSpeed*h;
            if(x<area.Left||x>Right)direction=x<area.Left?1:-1;
            vy=Math.Min(height*5.7,vy+height*8.6*h);
            y+=vy*h;peak=Math.Min(y,peak);
            if(y<area.Top){y=area.Top;vy=Math.Max(0,vy);}
            if(vy<=0)return;
            int landing=-1;
            double stop=Floor;
            for(int i=0;i<world.Windows.Length;i++){
                double top=world.Windows[i].Bounds.Top-Feet;
                if(y0<=top&&y>=top&&top<stop&&CanLand(world,i)){
                    landing=i;stop=top;
                }
            }
            if(y<stop)return;
            y=stop;
            if(vy>height*.92)impact=.19;
            if(landing>=0){Sit(world.Windows[landing]);return;}
            if(vy>height*2.1){
                if(y-peak>height*1.07&&roll<=0){
                    roll=.57;rollSign=direction;
                }
                BeginFall(-vy*.30,1.26);
            }else{
                Enter(Mode.Floor);
                hold=0;
            }
        }

        void Walk(DesktopWorld world,Gait gait,ref double phase,double h,Brain b){
            sinceRest+=h;sinceJump+=h;
            if(clock<hold)return;
            if(roll<=0&&TrySide(world,false))return;
            x+=direction*(b.WalkMovie==null?gait.Advance(width,ref phase,h):
                b.WalkMovie.Advance(width,ref phase,h,b.MovieTime));
            if((direction<0&&x<=area.Left)||(direction>0&&x>=Right)){
                x=Clamp(x,area.Left,Right);direction=x<=area.Left?-1:1;
                if(world.Multi&&StartCrossing(world))return;
                if(area.Height>height*1.4){
                    Enter(Mode.Wall);return;
                }
                direction=-direction;
            }
            if(sinceRest>=6.4){
                hold=clock+2.5;sinceRest=-5.5;sinceJump=0;
            }else if(sinceJump>=3.1&&roll<=0&&(b.WalkMovie==null||!b.WalkMovie.Tracked)){
                // Don't cut from a tracked video to an unrelated jumping sprite mid-step.
                sinceJump=0;BeginFall(-height*2.43,1.1);
            }
        }

        bool Usable(Rectangle w){
            return w.Width>width*.44&&w.Top-Feet>=area.Top&&w.Top-Feet<=Floor&&
                w.Right>area.Left+width*.43&&w.Left<area.Right-width*.43;
        }
        bool CanLand(DesktopWorld world,int i){
            WindowEdge edge=world.Windows[i];Rectangle w=edge.Bounds;
            return edge.Id!=ignore&&Usable(w)&&Center>=w.Left+width*.05&&Center<=w.Right-width*.05&&
                world.Exposed(i,Center,w.Top);
        }
        void Sit(WindowEdge edge){
            Enter(Mode.Ledge);
            previousWindow=edge.Bounds;support=edge.Id;
            y=previousWindow.Top-Feet;
            if(Center<previousWindow.Left+width*.30)direction=1;
            else if(Center>previousWindow.Right-width*.30)direction=-1;
            hold=4.6;sinceRest=sinceJump=0;
        }
        void Detach(){
            ignore=support;ignoreFor=2.2;
            BeginFall(0,1);
        }
        void Follow(DesktopWorld world){
            int i=world.Find(support);
            if(i<0){Detach();return;}
            Rectangle w=world.Windows[i].Bounds;
            double nextX=x+(state==Mode.Side&&direction<0?w.Right-previousWindow.Right:w.Left-previousWindow.Left);
            double nextY=y+w.Top-previousWindow.Top;
            Rectangle monitor=world.Nearest(nextX+width*.5,nextY+height*.5);
            if(world.Multi)area=monitor;
            if(!Usable(w)||nextY<area.Top||nextY>Floor||nextX<area.Left-width*.32||nextX>Right+width*.32){
                Detach();return;
            }
            previousWindow=w;
            x=Clamp(nextX,area.Left,Right);y=nextY;
            if(state==Mode.Ledge&&!CanLand(world,i))Detach();
        }
        void AlongTop(DesktopWorld world,Gait gait,ref double phase,double h,Brain b){
            if(clock<hold)return;
            x+=direction*(b.WalkMovie==null?gait.Advance(width,ref phase,h):
                b.WalkMovie.Advance(width,ref phase,h,b.MovieTime));
            if(clock>hold+5.5||x<=area.Left||x>=Right||
                Center<=previousWindow.Left+width*.06||Center>=previousWindow.Right-width*.06){
                ignore=support;ignoreFor=2.2;
                BeginFall(-height*1.17,1.45);
            }
        }
        double WallX(Rectangle w,int side){
            return side>0?w.Left-width*.72:w.Right-width*.26;
        }
        bool TrySide(DesktopWorld world,bool release){
            for(int i=0;i<world.Windows.Length;i++){
                var edge=world.Windows[i];
                Rectangle w=edge.Bounds;
                if(edge.Id==ignore||!Usable(w)||y+Feet<w.Top+height*.09||
                   w.Bottom<y-height*.60)continue;
                int side=Center<(w.Left+w.Right)*.5?1:-1;
                double wall=WallX(w,side);
                if(wall<area.Left||wall>Right)continue;
                double gap=(wall-x)*side;
                if(release?Math.Abs(gap)>width*.22:side!=direction||gap< -width*.02||gap>width*.025)continue;
                double edgeX=side>0?w.Left+2:w.Right-2;
                if(!world.Exposed(i,edgeX,Math.Min(w.Bottom-2,y+height*.51))||
                   !world.Exposed(i,edgeX,w.Top))continue;
                Enter(Mode.Side);direction=side;
                support=edge.Id;previousWindow=w;roll=0;
                return true;
            }
            return false;
        }
        void Ascend(DesktopWorld world,double h){
            Rectangle w=previousWindow;
            int i=world.Find(support);
            double wall=WallX(w,direction);
            if(i<0||wall<area.Left||wall>Right||
                !world.Exposed(i,direction>0?w.Left+2:w.Right-2,Math.Min(w.Bottom-2,y+height*.5))){
                Detach();return;
            }
            double gap=y+Feet-w.Top;
            double goal=wall+direction*width*.42*Ease(1-gap/(height*.58));
            x+=Clamp(goal-x,-width*h*1.5,width*h*1.5);
            y-=height*h*(1.02+.19*Math.Sin(clock*12));
            if(y+Feet<=w.Top){
                if(CanLand(world,i))Sit(world.Windows[i]);else Detach();
            }
        }
        // Cross only when there is enough overlapping workspace for the whole pet.
        // A staggered pair of displays first needs a climb to their shared height.
        bool StartCrossing(DesktopWorld world){
            foreach(Rectangle next in world.Areas){
                if(next==area||next.Width<width||next.Height<height)continue;
                int offset=direction>0?next.Left-area.Right:area.Left-next.Right;
                if(offset<0||offset>Math.Min(110,width*.5))continue;
                int bottom=Math.Min(area.Bottom,next.Bottom);
                int top=Math.Max(area.Top,next.Top);
                if(bottom-top<height)continue;
                toX=direction>0?next.Left:next.Right-width;
                toY=bottom-height;
                fromX=x;fromY=y;otherArea=next;verticalPass=false;
                passLength=.98+Math.Abs(fromY-toY)/(height*1.5);
                Enter(Mode.Crossing);return true;
            }
            foreach(Rectangle next in world.Areas){
                if(next==area||next.Width<width||next.Height<height)continue;
                int left=Math.Max(area.Left,next.Left);
                int right=Math.Min(area.Right,next.Right);
                if(right-left<width)continue;
                int offset=Math.Max(area.Top-next.Bottom,next.Top-area.Bottom);
                if(offset<0||offset>Math.Min(110,height*.55))continue;
                verticalPass=true;otherArea=next;
                toX=direction>0?right-width:left;
                toY=next.Top<area.Top?next.Bottom-height:next.Top;
                fromX=x;fromY=y;
                passLength=.95+Math.Abs(fromY-toY)/(height*1.65)+Math.Abs(fromX-toX)/width;
                Enter(Mode.Crossing);return true;
            }
            return false;
        }
        void Cross(){
            double p=Clamp(clock/passLength,0,1);
            if(verticalPass){
                double align=Math.Abs(fromX-toX)/width/passLength;
                x=fromX+(toX-fromX)*(align>0?Ease(p/align):1);
                y=fromY+(toY-fromY)*Ease((p-align)/(1-align));
            }else{
                double align=1-.98/passLength;
                y=fromY+(toY-fromY)*(align>0?Ease(p/align):1);
                double move=Ease((p-align)/(1-align));
                x=fromX+(toX-fromX)*move;
                y-=Math.Min(height*.12,Math.Max(0,toY-Math.Max(area.Top,otherArea.Top)))*Math.Sin(Math.PI*move);
            }
            if(p<1)return;
            area=otherArea;
            if(verticalPass)direction=-direction;
            sinceJump=0;BeginFall(0,1);
        }
        void Avoid(Rectangle[] obstacles,double h){
            foreach(var rect in obstacles){
                if(rect.IsEmpty||Math.Abs(y+.55*height-rect.Y-.55*rect.Height)>.29*(height+rect.Height))continue;
                double gap=rect.X+.5*rect.Width-(x+.5*width);
                double overlap=.307*(width+rect.Width)-Math.Abs(gap);
                if(overlap<=0)continue;
                int away=gap>0?-1:1;
                if(direction!=away){direction=away;impact=.19;}
                x+=direction*Math.Min(overlap,h*width*1.65);
            }
        }
    }
}
