using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Tuanli {
    internal partial class CatArt {
        // Both arms share the embroidered right sleeve in a mirrored shoulder
        // space. Flexion is relative to the upper arm, not to the canvas.
        void SeaPalm(bool open){
            const string ink="3D2338";
            if(!open){
                Shape("M -16 6 C -18 -8 -12 -18 1 -19 C 10 -21 19 -14 18 -4 C 24 4 16 15 7 15 C -1 21 -14 18 -16 6 Z","FFF1E5",ink,2);
                Shape("M -15 6 C -8 14 11 16 18 4 C 16 16 -10 26 -15 6 Z","ECAEA3");
                Arc("BD797D",1.4f,-10,-5,-6,-11,0,-11,4,-6);
                Arc("EBB6AD",1.2f,2,-16,3,-14,4,-13,4,-10);
                Arc("EBB6AD",1.2f,8,-15,9,-13,10,-12,10,-9);
                return;
            }
            // Palm faces the viewer. The thumb is on its medial edge.
            Shape("M -12 8 C -13 0 -19 -2 -26 -14 C -30 -23 -23 -26 -19 -21 L -13 -15 L -17 -34 C -18 -41 -10 -42 -9 -35 L -5 -23 L -6 -43 C -5 -50 3 -50 3 -43 L 4 -24 L 9 -41 C 12 -47 19 -44 17 -38 L 14 -21 L 21 -31 C 26 -37 32 -32 28 -25 L 22 -11 C 20 -3 12 2 12 10 Z","FFF1E6",ink,2.3f);
            Shape("M -11 4 C 2 5 13 0 22 -13 C 19 -3 12 2 11 8 L -11 8 Z","F2BDB3");
            E(1,-12,10,7,"FFD9D1");
            Arc("D18B86",1.5f,-12,-15,-8,-16,-4,-10,-4,-6);
            Arc("FFFAEF",2,6,-18,9,-19,12,-18,13,-17);
        }
        void SeaSleeve(bool right,float shoulder,float fore,float wrist,float spread,float spark){
            var s=At(right?443:305,405,0,right?1:-.85f,right?1:.91f);
            g.RotateTransform(shoulder);
            g.TranslateTransform(-443,-405);
            // Painted underlap at the shoulder and elbow remains hidden in
            // the bind pose and prevents holes throughout the rotation.
            E(450,409,24,25,"292948","17142F",2);
            Shape("M 428 413 C 425 393 446 378 460 387 C 484 394 500 394 495 417 C 498 426 509 437 505 448 C 501 463 487 468 470 457 L 457 443 C 434 446 434 430 428 413 Z","32335F","18162F",2);
            SeaCut("M 434 421 L 451 407 L 460 389 L 489 398 L 494 421 L 507 442 L 492 436 L 477 436 L 457 443 L 442 444 Z");
            Arc("242044",3,456,442,450,431,452,426,459,421);
            var elbow=SeaHinge(487,444,fore-shoulder);
            var hand=At(438,492,-134+wrist);
            // Roll the fingertips out of the fist from the cuff. Both shapes
            // share the same pivot and overlap while the palm turns forward.
            float unfold=Curve(spread);
            if(unfold<.96f){
                float size=1-Curve((unfold-.16f)/.84f);
                var fist=At(0,-6-3*unfold,0,size,size);
                SeaPalm(false);End(fist);
            }
            if(unfold>.04f){
                float width=Curve(unfold/.73f),length=unfold*(.68f+.32f*unfold);
                var palm=At(0,-6*(1-unfold),-12*(1-unfold),width,length);
                SeaPalm(true);End(palm);
            }
            if(spark>0){
                var effect=At(0,-28,0,2.25f,2.25f);
                SparkRing(0,0,spark,31);End(effect);
            }
            End(hand);
            Shape("M 470 437 C 480 422 503 424 508 444 C 512 453 493 477 457 501 C 444 507 424 488 428 472 Z","333361","18152F",2);
            SeaCut("M 426 477 L 463 442 C 478 433 486 416 500 427 L 515 445 L 492 477 L 457 504 C 440 501 426 487 426 477 Z");
            Arc("1A1832",2.3f,427,476,430,490,442,501,456,503);
            End(elbow);End(s);
        }
        void SeaActionArm(Brain b,bool right,float time,float t,float strength,float stride,bool travel,float jump,Footfall step){
            float side=right?1:-1;
            bool five=b.State==Mood.Five&&b.PawSide==side;
            bool wave=five||b.State==Mood.Happy||b.Party||b.State==Mood.Stretch||b.State==Mood.Wake;
            float shoulder=0,fore=0,wrist=0,spark=0;
            float open=0;
            if(travel&&b.Climb!=0){
                float reach=(1+side*stride)*.5f;
                shoulder=-25-48*reach;fore=-124-96*reach;
                wrist=-5*side*stride;open=reach;
            }else if(travel){
                float activity=b.Steps.Weight;
                // The far sleeve is mirrored by SeaSleeve. Convert from the SAME
                // screen coordinates as the ankle to each local shoulder space.
                float outward=side*(.78f*step.ArmX+.22f*step.Wrist);
                float up=step.ArmUp;
                // Project the forward hand up and in front of the apron. Solve
                // in the sleeve's bind space so both bone lengths stay fixed.
                float upper,lower;
                var wristPoint=new PointF((right?27:35)+outward*30-9*up,(right?119:123)-up*49);
                RigMotion.Reach(PointF.Empty,new PointF(44,39),new PointF(-5,87),wristPoint,1,out upper,out lower);
                shoulder=upper*57.29578f*activity;
                fore=(upper+lower)*57.29578f*activity;
                wrist=6*side*step.Wrist;

            }else if(wave){
                // Release the waist first. Swing the forearm along the
                // outside of the silhouette before opening beside the face.
                float start=b.Party?1:Curve((t-.025f)/.21f)*Curve((1-t)/.22f);
                float lift=b.Party?1:Curve((t-.112f)/.215f)*Curve((.945f-t)/.232f);
                float reach=b.Party?1:Curve((t-.07f)/.22f)*Curve((.985f-t)/.23f);
                float hold=b.Party?1:Curve((t-.29f)/.10f)*Curve((.74f-t)/.12f);
                float wag=hold*(five?Sin(7*Math.PI*(t-.305)):Sin(time*8.5+side*.72f));
                float wind=start*(1-lift);
                shoulder=9*wind-49*reach+3*wag-4*jump;
                fore=-75*start-102*lift+6*wag;
                wrist=-22*lift+10*wag;
                open=b.Party?1:Curve((t-.19f)/.145f)*Curve((.84f-t)/.14f);
                if(five)spark=(t-.337f)*2.7f;
            }else if(b.State==Mood.Feed){
                shoulder=12*strength;fore=(right?51:27)*strength;
            }else if(b.State==Mood.Drag||b.Sleeping){
                float relax=b.Sleeping?(float)b.Drowsiness:1;
                shoulder=relax*(26+5*Sin(time*4+side));fore=-37*relax;
            }else if(b.Playing&&((b.BallX>200)==right)){
                float hit=Clamp(b.Approach+Curve(1-b.Contact/.38));
                shoulder=-29*hit;fore=-135*hit;
            }else if(b.State==Mood.Tail&&right){
                shoulder=-20*strength;fore=-96*strength;
            }else{
                shoulder=1.4f*Sin(time*3.4-.45);fore=-.7f*Sin(time*3.4);
            }
            SeaSleeve(right,shoulder,fore,wrist,open,spark>0&&spark<1?spark:0);
        }

        // Two short ballistic hops with distinct launch and contact phases.
        static float SeaJump(Mood mood,float t){
            if(mood!=Mood.Happy)return 0;
            bool first=t<.5f;
            float u=Clamp(first?(t-.148f)/.276f:(t-.555f)/.247f);
            return 4*u*(1-u)*(first?1:.74f);
        }
        static float SeaCompression(float t){
            // Anticipation, compression on contact, smaller second landing
            // and a last damped return. Positive displacement is downwards.
            float prep=Curve(t/.094f)*Curve((.148f-t)/.054f);
            float first=Curve((t-.414f)/.058f)*Curve((.555f-t)/.083f);
            float last=Curve((t-.79f)/.06f)*Curve((.938f-t)/.088f);
            float settle=Curve((t-.897f)/.055f)*Curve((1-t)/.048f);
            return 16*prep+18*first+14*last-3*settle;
        }
        // Keep shoe contact independent of shoulder roll, breathing and hair.
        void SeaFoot(bool right,Footfall step,float weight,float airborne){
            float dx=step.X/(2*SeaStandingScale)+(right?1:-1)*4*weight;
            float sweep=-dx*.34f+(right?-6:6)*airborne;
            float rad=sweep*.017453293f;
            float sa=Sin(rad),ca=(float)Math.Cos(rad)-1;
            float ax=right?13:-10,ay=right?90:87;
            // Solve the rigid hip offset at the ankle. Counter-rotate the
            // shoe on the support leg to keep both heels at constant height.
            float x=dx-(ax*ca-ay*sa)*(1-airborne);
            float rise=step.Lift*(right?30:33)-(right?0:18)*weight+ax*sa+ay*ca+airborne*(right?7:16);
            var state=At(x,0);
            SeaLeg(right,sweep,rise,step.Pitch-sweep);
            End(state);
        }
        // Pose in the sprite's original coordinate system. The grounded feet
        // sit outside the breathing/lean hierarchy; the head owns all face FX.
        void SeaPuppet(Brain b,float time,float t,float v,float look,float lean,float lift,bool travel){
            var original=At(0,0,0,2,2);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            bool climb=travel&&b.Climb!=0;
            var steps=travel?b.Steps:new WalkCycle();
            float stride=steps.Weight;
            float turns=travel?(float)b.WalkPhase:0;
            float cycle=climb?time*11:turns*(float)(2*Math.PI);
            float phase=climb?Sin(cycle)*stride:travel?steps.Twist:0;
            float swing=climb?Sin(cycle+Math.PI*.5)*stride:Sin(cycle)*stride;
            bool walking=travel&&!climb;
            float tired=travel?b.Rest:(float)b.Drowsiness;
            float inhale=Sin(time*(tired>.5?1.96:3.4));
            float jump=SeaJump(b.State,t);
            float tail=b.State==Mood.Tail?v:b.PersonalPose==3?v*.83f:0;
            float tap=b.State==Mood.Five?v:0;
            float roll=2.3f*Sin(time*2.4)+tail*(14*Sin(t*17)-4)-5*phase+3*jump;
            float flick=5*Sin(time*2.4-.9)+tail*24*Sin(t*17-1.1)+5*swing;
            float excitement=fx.Heart+fx.Smile+fx.Heat+fx.Drool;
            roll+=excitement*4*Sin(time*7.4)-fx.Tear*4;
            flick+=excitement*6*Sin(time*7.4-.85)-fx.Tear*6;
            if(walking){roll-=2.8f*steps.Sway;flick+=3.4f*steps.Twist;}
            float turn=walking?steps.BodyTurn:0;
            float yaw=walking?steps.HeadTurn:0;
            // The tail trails behind the pelvis and passes behind the dress
            // during a turn, independently of the face and accessories.
            float tailSpan=1-2*Math.Max(0,turn);
            if(Math.Abs(tailSpan)>.035f){
                var fluke=At(380,598+(walking?lift*.55f:0),0,tailSpan,1);
                g.TranslateTransform(-380,-598);
                SeaFluke(roll,flick);End(fluke);
            }
            float rise=climb?47:29;
            for(int i=0;i<2;i++){
                bool right=i==1;
                float side=right?1:-1;
                if(walking){
                    SeaFoot(right,right?steps.Right:steps.Left,stride,b.Airborne);
                    continue;
                }
                float flight=Math.Max(0,swing*side);
                float toe=flight*12+side*jump*12;
                float sweep=-phase*side*Math.Sign(b.Stride)*(climb?12:14)+side*(jump*9-6*b.Airborne);
                float step=flight*rise+jump*(right?20:32)+(right?0:-17*stride);
                // Keep the stance shoe on the ground despite hip rotation.
                float rad=sweep*.017453293f;
                step+=stride*((right?22:-25)*Sin(rad)+(right?155:136)*((float)Math.Cos(rad)-1));
                SeaLeg(right,sweep,step,toe);
            }
            float bounce=(4-3*stride)*inhale-(walking?0:7*swing*swing)+lift+13*tired;
            if(b.State==Mood.Happy)bounce=SeaCompression(t)-2*jump+2*inhale;
            if(walking){
                lean=steps.ParamBodyAngleZ;
            }
            var body=SeaHinge(377,587,lean,walking?steps.Sway*7:phase*4,bounce);
            float nod=look*4+1.35f*Sin(time*2.6-.6)-tired*10-2*phase;
            if(walking)nod+=1.3f*phase-.55f*steps.Sway-3.4f*yaw;
            if(b.State==Mood.Happy)nod+=.22f*SeaCompression(Math.Max(0,t-.025f))-jump*3;
            if(b.PersonalPose==6)nod+=v*(4+3*Sin(t*12));
            if(b.PersonalPose==2)nod+=v*6;
            if(b.State==Mood.Pet)nod+=v*Sin(time*7)*6;
            if(b.State==Mood.Feed)nod+=v*(5+3*Sin(t*33));
            if(b.State==Mood.Five)nod-=b.PawSide*5*v;
            if(b.State==Mood.Tail)nod+=v*8;
            float drag=Sin(time*2.3-.6)*1.3f+phase*3.5f-lean*.35f+3*jump;
            // Keep the roots under the head. Only the hair tips lag the turn.
            var locks=At(380+27*yaw,312,0,1-.089f*Math.Abs(yaw),1);
            using(var trail=new Matrix(1,0,-.15f*yaw,1,0,0))g.MultiplyTransform(trail);
            g.TranslateTransform(-380,-312);
            SeaHair(nod*.6f+drag);
            End(locks);
            var chest=At(377+turn*15,465,0,1-.138f*Math.Abs(turn),1);
            g.TranslateTransform(-377,-465);
            // Walking brings the far cuff in front of the apron. Other actions
            // keep it behind the sash. Keep the draw order stable for the cycle.
            if(!walking)SeaActionArm(b,false,time,t,v,phase,travel,jump,steps.Left);
            SeaBodice();
            SeaSkirt(-lean*.45f+phase*4+Sin(cycle-.8)*stride*1.6f+2*jump);
            if(walking)SeaActionArm(b,false,time,t,v,phase,true,jump,steps.Left);
            bool raised=b.State==Mood.Happy||b.State==Mood.Five||b.State==Mood.Stretch||b.State==Mood.Wake||b.Party||climb;
            if(!raised){

                SeaActionArm(b,true,time,t,v,phase,travel,jump,steps.Right);
            }
            End(chest);
            float fins=Sin(time*3.2)*2+tap*Sin(t*19)*11-tired*8;
            float chew=b.State==Mood.Feed?Clamp(1-Math.Abs(t-.38f)*13)+Clamp(1-Math.Abs(t-.56f)*13)+Clamp(1-Math.Abs(t-.74f)*13):0;
            var head=At(380+27*yaw,347,0,1-.089f*Math.Abs(yaw),1);
            g.TranslateTransform(-380,-347);
            SeaHead(time,nod,fins,drag*2.1f+4*Sin(time*4.1),tired>.65f,chew,yaw);
            End(head);
            if(raised){

                SeaActionArm(b,true,time,t,v,phase,travel,jump,steps.Right);
            }
            End(body);End(original);
        }
    }
}
