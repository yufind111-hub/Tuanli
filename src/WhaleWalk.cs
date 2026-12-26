using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli {
    // Maps a pair of painted endpoints to a posed segment. Preserve the
    // perpendicular thickness of cloth even as the leg foreshortens.
    internal struct Registration {
        internal float A,B,C,D,X,Y;
        internal PointF At(PointF p){return new PointF(A*p.X+C*p.Y+X,B*p.X+D*p.Y+Y);}
        internal void ApplyTo(Graphics g){
            using(var m=new Matrix(A,B,C,D,X,Y))g.MultiplyTransform(m);
        }
        internal static Registration Pivot(PointF p,PointF target,double angle){
            float a=(float)Math.Cos(angle),b=(float)Math.Sin(angle);
            return new Registration{A=a,B=b,C=-b,D=a,X=target.X-a*p.X+b*p.Y,Y=target.Y-b*p.X-a*p.Y};
        }
        internal static Registration Segment(PointF p,PointF end,PointF target,PointF goal){
            double x=end.X-p.X,y=end.Y-p.Y,u=goal.X-target.X,v=goal.Y-target.Y;
            double l=Math.Sqrt(x*x+y*y),d=Math.Sqrt(u*u+v*v);
            if(l<1||d<1)return Pivot(p,target,0);
            double a=x/l,b=y/l;
            var r=new Registration{A=(float)(a*u/l+b*v/d),B=(float)(a*v/l-b*u/d),
                                   C=(float)(b*u/l-a*v/d),D=(float)(b*v/l+a*u/d)};
            var t=r.At(p);r.X=target.X-t.X;r.Y=target.Y-t.Y;
            return r;
        }
    }

    // Tide uses a 1024x1152 bind pose. Here the same motion clock drives
    // the imported rig's 13 anchors in its own canvas, facing screen left.
    internal sealed class WhaleWalk {
        internal readonly Registration[] Bones=new Registration[14];
        internal bool Mirror,Right;
        readonly Registration[] source=new Registration[14];
        internal int BodyView,HeadView;
        internal int Layer(RigLayers layers,int bone){
            if(bone>=14)return 0;
            int view=bone==1?HeadView:BodyView;
            if(bone>1&&view==1)view=2;
            if(Right&&view!=0)view+=2;
            return layers.SelectView(bone,view);
        }
        const double Rad=Math.PI/180;
        static PointF P(double x,double y){return new PointF((float)x,(float)y);}
        static double Mix(double a,double b,double f){return a+(b-a)*f;}
        internal void Sample(PointF[] p,float h,float strength,bool united,Motion m,float directionalWidth=0){
            bool detailed=directionalWidth>0;
            double unit=h/1152.0,depth=m.Body,k=strength;
            BodyView=Motion.View(depth);HeadView=united?BodyView:Motion.View(m.Look);
            Right=detailed&&m.Sign<0&&(BodyView!=0||HeadView!=0);
            Mirror=!detailed&&m.Sign<0&&(BodyView!=0||HeadView!=0);
            double x=(p[7].X+p[10].X)*.5,y=(p[7].Y+p[10].Y)*.5;
            double sway=9*unit*m.Swing*k;
            // Settle the pelvis into contact. The ankle target stays in stage space.
            var hip=P(x,y);
            double bounce=detailed?Math.Max(.60*m.Rise,h*.020*Math.Sqrt(Math.Max(0,m.Arc*m.Drive))):m.Rise;
            double lean=(detailed?-4.4*m.Drive+1.25*m.Swing:m.Lean)*k;
            var center=P(x+sway,y+unit*(m.Settle+(detailed?14:19)*m.Drive)-bounce);
            Bones[0]=Registration.Pivot(hip,center,lean*Rad);
            Bones[1]=united?Bones[0]:Registration.Pivot(p[0],Bones[0].At(p[0]),(m.Nod-(detailed?1.2*m.Drive:0))*Rad*k);
            for(int j=0;j<2;j++){
                int s=j*2-1,i=1+3*j,n=2+j*2;
                double a=Math.Atan2(p[i+1].X-p[i].X,p[i+1].Y-p[i].Y);
                double b=Math.Atan2(p[i+2].X-p[i+1].X,p[i+2].Y-p[i+1].Y);
                double lead=(detailed?(s*m.Arm>0?(s<0?42:27):22):14)*s*m.Arm*k*Rad;
                double baseAngle=(lean+(detailed?(s>0?-2:-4):(s>0?-8:-1.5))*depth)*Rad-lead;
                double armAngle=baseAngle+a*depth;
                var shoulder=Bones[0].At(P(Mix(p[i].X,x+(p[i].X-x)*(united?.68:detailed?.53:.76),depth),p[i].Y));
                Bones[n]=Registration.Pivot(p[i],shoulder,armAngle);
                double lower=baseAngle+b*depth+(detailed?11*depth+(s<0?-3:2)*m.Follow(s)*k:2.75*depth+4.6*m.Follow(s)*k)*Rad;
                Bones[n+1]=Registration.Pivot(p[i+1],Bones[n].At(p[i+1]),lower);
                if(detailed){
                    var elbow=Bones[n].At(p[i+1]);var hand=Bones[n+1].At(p[i+2]);
                    double reach=1-.14*depth-.12*Math.Abs(m.Arm);
                    Bones[n+1]=Registration.Segment(p[i+1],p[i+2],elbow,
                        P(Mix(elbow.X,hand.X,reach),Mix(elbow.Y,hand.Y,reach)));
                }
                // Keep the hand relaxed below the cuff instead of stiffly extending
                // the forearm. Pronation is fixed by the view, never by swing phase.
                double wristAngle=(lower-b*depth)*(detailed?1-.21*depth:1);
                Bones[10+j]=Registration.Pivot(p[i+2],Bones[n+1].At(p[i+2]),wristAngle);
                i+=6;n+=4;
                var start=p[i];var knee=p[i+1];var foot=p[i+2];
                double span=foot.Y-start.Y;
                double lane=(foot.X-x)*Mix(1,detailed?.15:.28,depth);
                double rise=m.FootRise(s)*unit*Math.Min(1,Math.Max(0,span/(h*.25)))*k;
                var ankle=P(x+lane+m.Ankle(s),foot.Y-rise-(!detailed&&s<0?unit*(30-20*m.Drive)*depth:0));
                var socket=Bones[0].At(P(x+(start.X-x)*Mix(1,.46,depth),start.Y));
                double ratio=span>1?Math.Max(.1,Math.Min(.9,(knee.Y-start.Y)/span)):.5;
                double rest=knee.X-Mix(start.X,foot.X,ratio);
                double bend=Math.Min(Math.Max(span*.28,0),detailed?rise*.78+unit*6*depth:rise*1.16+unit*(7*depth+4*m.Drive));
                var hinge=P(Mix(socket.X,ankle.X,ratio)+rest*(1-depth)-bend,Mix(socket.Y,ankle.Y,ratio));
                Bones[n]=Registration.Segment(start,knee,socket,hinge);
                Bones[n+1]=Registration.Segment(knee,foot,hinge,ankle);
                Bones[12+j]=Registration.Pivot(foot,ankle,m.FootPitch(s)*Rad*k);
            }
            if(Right)FaceRight(p,directionalWidth,hip);
        }

        // Retarget joint positions only. Both sets of artwork stay upright,
        // with their own occlusion order, lighting and asymmetric details.
        static PointF Opposite(PointF p,float width){return new PointF(width-p.X,p.Y);}
        Registration Redirect(int bone,PointF from,PointF to,float width){
            var t=source[bone];
            return Registration.Pivot(to,Opposite(t.At(from),width),-Math.Atan2(t.B,t.A));
        }
        void FaceRight(PointF[] p,float width,PointF hip){
            Array.Copy(Bones,source,Bones.Length);
            Bones[0]=Redirect(0,hip,hip,width);
            Bones[1]=Redirect(1,p[0],p[0],width);
            for(int j=0;j<4;j++){
                int other=j^1,i=1+j*3,k=1+other*3;
                for(int b=0;b<2;b++){
                    var t=source[2+other*2+b];
                    Bones[2+j*2+b]=Registration.Segment(p[i+b],p[i+b+1],
                        Opposite(t.At(p[k+b]),width),Opposite(t.At(p[k+b+1]),width));
                }
                Bones[10+j]=Redirect(10+other,p[k+2],p[i+2],width);
            }
        }
    }
}
