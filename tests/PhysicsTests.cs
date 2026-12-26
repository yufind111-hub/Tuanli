using System;
using System.Drawing;

namespace Tuanli {
    internal static class PhysicsTests {
        static readonly Size Size=new Size(228,194);
        static readonly Rectangle ScreenA=new Rectangle(0,0,1100,900);
        static readonly WindowEdge Window=new WindowEdge(1,new Rectangle(400,330,460,470));

        static void Check(bool condition,string message){
            if(!condition)throw new Exception(message);
            Console.WriteLine("Pass: "+message);
        }
        static void WindowCases(Brain b){
            var route=new Trail();
            var world=new DesktopWorld(new[]{ScreenA},Window);
            route.Drop();
            Point p=route.Step(world,Size,new Point(510,164),b,.02,null);
            Check(route.Attached&&b.Perched&&Math.Abs(p.Y-151)<=1,"Drop within reach of a window top");
            world.SetScene(new[]{ScreenA},new WindowEdge(1,new Rectangle(337,383,460,440)));
            Point p2=route.Step(world,Size,p,b,.05,null);
            Check(p2.X==p.X-63&&p2.Y==p.Y+53&&b.Perched,"Window follow with resizing");
            world.SetScene(new[]{ScreenA});
            p=route.Step(world,Size,p2,b,.04,null);
            Check(!route.Attached&&route.InFlight&&!b.Perched&&p.Y>p2.Y,"Window removal releases pet");

            route.Drop();world.SetScene(new[]{ScreenA},Window);
            p=route.Step(world,Size,new Point(236,500),b,.02,null);
            Check(b.Climb>0&&route.Attached&&!b.Perched,"Left window wall catch");
            for(int n=0;n<120;n++)p=route.Step(world,Size,p,b,.02,null);
            Check(b.Perched&&b.Rest>.85&&p.Y==151,"Climb, roll over the lip and rest");
            for(int n=0;n<580;n++)p=route.Step(world,Size,p,b,.02,null);
            Check(!b.Perched,"Perch timeout");
            route.Drop();p=route.Step(world,Size,new Point(800,500),b,.02,null);
            Check(b.Climb<0&&route.Attached,"Right window wall catch");
            for(int n=0;n<130;n++)p=route.Step(world,Size,p,b,.02,null);
            Check(b.Perched&&p.Y==151,"Right wall leads onto window top");

            route.Drop();p=new Point(511,6);
            for(int n=0;n<12;n++)p=route.Step(world,Size,p,b,.08,null);
            Check(b.Perched&&p.Y==151,"Swept landing test on fast descent");
            world.SetScene(new[]{ScreenA},new WindowEdge(2,new Rectangle(0,0,1100,900)),Window);
            route.Drop();p=new Point(511,6);
            for(int n=0;n<12;n++)p=route.Step(world,Size,p,b,.08,null);
            Check(!b.Perched&&p.Y>151,"Covered windows and maximized windows are not ledges");
            route.Reset(b);
            Check(!route.Attached&&!route.InFlight&&b.Stride==0&&b.Roll==0&&b.ImpactSquash==0&&b.Rest==0&&b.Airborne==0,"Reset visuals on cancellation");
        }

        static void MotionCases(Brain b,double dt){
            var route=new Trail();
            Rectangle area=new Rectangle(-1920,0,1920,990);
            Point p=new Point(-1800,45);
            var world=new DesktopWorld(new[]{area});
            bool wall=false,hop=false,roll=false,impact=false,bounce=false,rest=false;
            double elapsed=0;
            while(elapsed<80){
                Point prior=p;
                p=route.Step(world,Size,p,b,dt,null);
                if(!area.Contains(new Rectangle(p,Size)))throw new Exception("Pet outside monitor");
                if(b.Climb!=0)wall=true;
                if(elapsed>24&&b.Climb==0&&p.Y<760)hop=true;
                if(b.Roll!=0)roll=true;
                if(b.ImpactSquash>.1)impact=true;
                if(impact&&elapsed<2&&p.Y<prior.Y)bounce=true;
                if(b.Rest>.9&&p.Y==area.Bottom-Size.Height)rest=true;
                elapsed+=dt;
            }
            Check(wall&&hop&&roll&&impact&&bounce&&rest,"Gravity, roll, bounce, hop, floor rest, edge climbing at dt="+dt);
        }

        static void MonitorCases(Brain b){
            var route=new Trail();
            var west=new Rectangle(-1200,-120,1200,905);
            var world=new DesktopWorld(new[]{west,ScreenA});
            Point p=new Point(-685,580);
            bool crossed=false;
            for(int n=0;n<1400;n++){
                var prior=p;
                p=route.Step(world,Size,p,b,.02,null);
                if(Math.Abs(p.X-prior.X)>10)throw new Exception("Discontinuous crossing");
                if(p.X>=0){crossed=true;break;}
            }
            Check(crossed,"Traverse staggered monitors from negative X to primary");
            world.SetScene(new[]{west});
            p=route.Step(world,Size,p,b,.02,null);
            Check(west.Contains(new Rectangle(p,Size)),"Unplug monitor during travel");
            world.SetScene(new[]{west,ScreenA});world.Multi=false;
            for(int n=0;n<1400;n++){
                p=route.Step(world,Size,p,b,.02,null);
                if(!west.Contains(new Rectangle(p,Size)))throw new Exception("Single monitor lock");
            }
            var upper=new Rectangle(0,-954,1100,928);
            world.SetScene(new[]{upper,ScreenA});world.Multi=true;
            route.Reset(b);
            p=new Point(214,703);crossed=false;
            for(int n=0;n<1400;n++){
                p=route.Step(world,Size,p,b,.02,null);
                if(upper.Contains(new Rectangle(p,Size))){crossed=true;break;}
            }
            Check(crossed,"Vertical monitor crossing over taskbar gap");
        }

        static void CollisionCases(Brain b){
            var route=new Trail();
            Point p=new Point(150,706);
            var world=new DesktopWorld(new[]{ScreenA});
            var obstacles=new[]{new Rectangle(471,706,228,194)};
            bool reversed=false;
            for(int n=0;n<114;n++){
                p=route.Step(world,Size,p,b,.02,obstacles);
                if(p.X>337)throw new Exception("Actor passed through a peer");
                if(b.Stride<0)reversed=true;
            }
            Check(reversed,"Peers turn on contact");
        }
        [STAThread] static int Main(){
            try{
                using(var brain=new Brain(new Random(1))){
                    WindowCases(brain);
                    foreach(double h in new[]{.008,.02,1.0/30,.10})MotionCases(brain,h);
                    MonitorCases(brain);
                    CollisionCases(brain);
                }
                var live=new DesktopWorld();
                live.Update(1,true,true);
                live.Update(1.1,false,false);
                Check(live.Areas.Length>0&&live.Windows.Length==0&&!live.Multi,"Monitor sampling and opt-out");
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
