using System;

namespace Tuanli {
    // Distances are measured on the same 440-wide stage as the artwork.
    // One cycle is two steps. Tiny boots need a shorter stride than long legs.
    internal struct Gait {
        internal readonly float Distance;
        internal readonly double Seconds;
        internal Gait(float distance,double seconds){Distance=distance;Seconds=seconds;}
        internal static Gait For(Temper type){
            switch(type){
                case Temper.Cat:return new Gait(100,.63);
                case Temper.Bee:return new Gait(64,.88);
                case Temper.Whale:return new Gait(88,.88);
                case Temper.Sponge:return new Gait(94,.80);
                case Temper.Bob:return new Gait(56,.74);
                default:return new Gait(84,.86);
            }
        }
        // Integrate velocity 2*sin(phase)^2, rather than sampling velocity at
        // frame boundaries. Exactly half a cycle advances one step at any FPS.
        internal static double Progress(double turns){
            const double frequency=4*Math.PI;
            return turns-Math.Sin(frequency*turns)/frequency;
        }
        internal double Advance(int width,ref double phase,double dt){
            double next=phase+dt/Seconds;
            double delta=Progress(next)-Progress(phase);
            phase=WalkCycle.Wrap(next);
            return delta*Distance*width/440.0;
        }
    }

    internal struct Footfall {
        // X is in stage pixels. ArmX and Wrist are signed screen directions
        // with unit amplitude. Mirrored sleeves convert at the shoulder.
        internal float X,Lift,Pitch,ArmX,ArmUp,Wrist;
        internal bool Planted;
    }
    internal struct WalkCycle {
        internal const double Stance=.5;
        internal const double Tau=2*Math.PI;
        internal readonly float Sway,Bob,Twist,Weight,Heading;
        // Equivalent turn and bank channels for the native layered renderer.
        // In screen space positive roll tips the top of the body to the right.
        internal readonly float ParamBodyAngleX,ParamAngleX,ParamBodyAngleZ;
        internal float BodyTurn {get{return ParamBodyAngleX/21;}}
        internal float HeadTurn {get{return ParamAngleX/26;}}
        internal readonly float Compression;
        internal static float Peak(int width){
            // Body movement in monitor pixels at supported desktop scales.
            float high=Math.Max(8,Math.Min(12,width*10f/304));
            return Math.Min(20,high*440/Math.Max(1,width));
        }
        internal float Elevation(float peak){return peak*(Bob-.14f*Compression);}
        internal readonly Footfall Left,Right;
        // Order: far front, near front, far hind, near hind. Diagonal pairs share contact.
        internal Footfall Paw(int index){return index==0||index==3?Left:Right;}
        internal Footfall Side(int side){return side<0?Left:Right;}
        internal static double Wrap(double t){return t-Math.Floor(t);}
        static float Sin(double v){return (float)Math.Sin(v);}
        static float Cos(double v){return (float)Math.Cos(v);}
        static Footfall At(double phase,float direction,float length,float amount){
            double u=Wrap(phase);
            // The planted leg cancels the exact same displacement as the
            // window. The other leg swings through, with zero speed at contact.
            double half=u<Stance?u:u-Stance;
            double advance=(.25-Gait.Progress(half))*(u<Stance?1:-1);
            double q=Math.Max(0,(u-Stance)*2);
            double angle=Tau*u;
            float height=Sin(Math.PI*q);
            float lift=height*height*amount;
            float arm=-Cos(angle-.14);
            return new Footfall{
                X=(float)advance*length*direction*amount,Planted=u<=Stance,Lift=lift,
                Pitch=direction*lift*(4+15*Sin(Tau*q)),
                ArmX=direction*arm*amount,Wrist=-direction*Cos(angle-.43)*amount,
                ArmUp=amount*Math.Max(0,-Cos(angle+.86))
            };
        }
        internal WalkCycle(double phase,float direction,float length,float amount,float? facing=null){
            Weight=amount;
            Heading=direction;
            Right=At(phase,direction,length,amount);
            Left=At(phase+.5,direction,length,amount);
            double angle=Tau*Wrap(phase);
            Sway=Sin(angle-.12)*amount;
            float arc=Math.Abs(Sin(angle));
            Bob=arc*amount;
            float contact=Math.Max(0,1-arc*3.6f);
            Compression=contact*contact*amount;
            float turn=(facing??direction)*amount;
            ParamBodyAngleX=21*turn;
            ParamAngleX=26*turn;
            ParamBodyAngleZ=2.15f*turn+.82f*Sway;
            Twist=Cos(angle-.08)*amount;
        }
    }
    internal sealed partial class Brain {
        internal double? TravelPhase {get;set;}
        internal float TravelTurn {get;set;}
        internal float EntryWeight=1;
        internal float MovingWeight {get{return EntryWeight*(1-Rest)*(1-Airborne);}}
        double stoppedAt=-1,stoppedPhase;
        float stoppedHeading,stoppedAmount,stoppedTurn;
        Companion stoppedFriend;
        internal const double StopDuration=.25;
        internal bool Settling {
            get{return Stride==0&&State==Mood.Idle&&Friend==stoppedFriend&&Time-stoppedAt<StopDuration&&stoppedAmount>0;}
        }
        internal float WalkFade {get{return Stride!=0?EntryWeight:Settling?(float)(1-Ease((Time-stoppedAt)/StopDuration)):0;}}
        internal void ReleaseStride(){
            stoppedAt=Time;stoppedFriend=Friend;stoppedPhase=WalkPhase;
            stoppedHeading=Math.Sign(Stride);stoppedTurn=TravelPhase.HasValue?TravelTurn:stoppedHeading;
            stoppedAmount=State==Mood.Idle&&Climb==0&&Roll==0?MovingWeight:0;
        }
        internal double WalkPhase {
            get{return Settling?stoppedPhase:TravelPhase??WalkCycle.Wrap(Time/Gait.For(Nature).Seconds);}
        }
        internal WalkCycle Steps {
            get{
                if(Settling)return new WalkCycle(stoppedPhase,stoppedHeading,Gait.For(Nature).Distance,stoppedAmount*WalkFade,stoppedTurn);
                float dir=Math.Sign(Stride);
                return new WalkCycle(WalkPhase,dir,Gait.For(Nature).Distance,
                    Stride==0?0:MovingWeight,TravelPhase.HasValue?TravelTurn:dir);
            }
        }
    }
}
