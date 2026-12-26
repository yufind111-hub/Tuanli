using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace Tuanli
{
    internal partial class CatArt
    {
        void Floating(Mood state,float t,float v,float time){
            if(state==Mood.Pet||state==Mood.Happy){
                for(int i=0;i<3;i++){
                    float k=(time*.86f+i*.333f)%1;
                    Heart(343+26*Sin(4*k+i),145-89*k,v*Sin(k*3.14159f)*(i==0?1.24f:.86f),18*Sin(5*k));
                }
            }
            if((state==Mood.Poke||state==Mood.Wake)&&v>.03f){
                var bang=At(349,93,-11,v,v);
                Line(Ink,14,0,-20,-2,0); Line("FFCA4F",7,0,-20,-2,0);
                E(-3,14,6,6,"FFCA4F",Ink,3);End(bang);
            }
            if(state==Mood.Sad&&v>.03f) {
                var drop=At(127,190+35*t,8,v,v);
                Shape("M 0 -12 C 3 -4 9 1 9 6 C 9 18 -9 18 -9 6 C -9 1 -3 -5 0 -12 Z","84D6EF",Ink,2.6f);E(-3,5,2,3,White);End(drop);
            }
            if(state==Mood.Angry&&v>.03f){
                var h=At(330,96,-15+8*Sin(time*30),v,v);
                for(int i=0;i<4;i++){
                    Arc(Ink,9,5,-16,5,-8,8,-5,16,-5);Arc("FF634A",4.6f,5,-16,5,-8,8,-5,16,-5);g.RotateTransform(90);
                }
                End(h);
            }
            if(state==Mood.Sleep){
                for(int i=0;i<3;i++){
                    float q=(time*.38f+i/3f)%1;
                    float size=(.3f+.95f*q)*Env(q,.14f,.78f);
                    if(size<.02f)continue;
                    var f=At(337+33*q+9*Sin(7*q),181-110*q,9-20*q,size,size);
                    Line(Ink,10,-8,-10,8,-10,-8,10,8,10);
                    Line("A2E5D9",4,-8,-10,8,-10,-8,10,8,10); End(f);
                }
            }
        }
        public void Frame(Graphics canvas,int w,int h,Brain b,float cursorX,float cursorY) {
            if(!b.FollowEyes){cursorX=0;cursorY=0;}
            FaceInputs(b,cursorX,cursorY);
            g=canvas;Prepare(g);theme=b.Theme;friend=b.Friend;square=b.Picture!=null&&object.Equals(b.Picture.Tag,"square");
            bobPair=b.Picture==null?null:b.Picture.Tag as BobPair;
            festival=b.Season;
            cheering=bobPair!=null&&(b.State==Mood.Happy||b.HolidayJoy);
            var scene=At(0,0,0,w/(float)Width,h/(float)Height);
            float time=(float)b.Time,t=(float)b.Progress;
            if(b.Party)FestivalBack(b);else Climate(b,time);
            var content=g.Save();
            if(festiveHat){
                float z=b.SceneScale;
                g.TranslateTransform(215*(1-z),346*(1-z));g.ScaleTransform(z,z);
            }
            if(b.Actions!=null&&b.Actions.Paint(g,b)){
                End(content);DailyArt(b);Bubble(b);End(scene);return;
            }
            float peak=WalkCycle.Peak(w);
            if(b.WalkMovie!=null&&b.Stride!=0&&b.State==Mood.Idle&&!b.Party&&
               b.Roll==0&&b.Climb==0&&b.Airborne==0&&b.Rest<.85f){
                var movie=b.WalkMovie;
                movie.Draw(g,movie.Index(b.MovieTime),b.Stride<0,215,346,398,322);
                End(content);Bubble(b);End(scene);return;
            }
            if(b.ImageBody){
                PoseRenderer.Paint(g,b,peak);
                float pulse=b.Sleeping?1:Env(t);
                if(b.Playing){SparkRing((float)b.ContactX,222,(float)b.Contact,40);Yarn(b);}
                if(b.State==Mood.Five&&!b.Party)SparkRing(304,125,t*1.34f-.21f,42);
                if(b.State==Mood.Feed&&pulse>0)Star(311,143,.95f*pulse,"FFE270");
                if(b.SkinFrame=="tap")Star(360,241,.9f,"FFCB4D");
                Floating(b.State,t,pulse,time);
                End(content);
                if(b.Party)FestiveFront(b);
                else{if(b.ShowHat&&b.State!=Mood.Drag&&!b.Playing)DeskHoliday(b);DailyArt(b);Bubble(b);}
                End(scene);return;
            }
            if((b.Stride!=0||(b.Settling&&b.WalkMovie==null))&&b.State==Mood.Idle){
                Travel(b,time,b.Climb==0?b.Steps.HeadTurn:b.Stride,cursorY,peak);
                End(content);Bubble(b);End(scene);return;
            }
            Mood m=b.State;
            float v=m==Mood.Drag||m==Mood.Sleep?1:Env(t);
            float tired=(float)b.Drowsiness;
            float breath=Sin(time*(tired>0?1.96:3.4));
            float gx=cursorX,gy=cursorY;
            if(m==Mood.Look){gx=(float)b.GazeX;gy=(float)b.GazeY;}
            if(m!=Mood.Idle && m!=Mood.Look) {gx*=1-v;gy*=1-v;}
            if(b.Playing){
                gx=2*Clamp((b.BallX-50)/320)-1;
                gy=2*Clamp((b.BallY-20)/285)-1;
            }
            float slouch=tired*37,dx=-7*tired,dy=breath*2.2f+slouch,angle=gx*3-7*tired,scale=1,chew=0;
            float left=(float)b.LeftTap,right=(float)b.RightTap,reach=(float)b.MouseReach,press=(float)b.MousePress;
            float swipe=0,lick=0,drag=m==Mood.Drag?1:0;
            switch(m) {
                case Mood.Pet: angle+=v*(5*Sin(time*6)+5*(float)b.Caress);dy-=v*7;dx=v*(3*Sin(time*6)+12*(float)b.Caress);break;
                case Mood.Poke: angle+=v*7*Sin(t*8);scale+=.035f*v;dy-=10*v;break;
                case Mood.Sad:angle-=v*7;dy+=v*10;break;
                case Mood.Angry:dx=Sin(t*51)*4*v;swipe=Curve((t-.13)/.16)*Curve((.6-t)/.25);angle-=swipe*6;break;
                case Mood.Feed:
                    chew=Clamp(1-Math.Abs(t-.38f)*13)+Clamp(1-Math.Abs(t-.56f)*13)+Clamp(1-Math.Abs(t-.74f)*13);
                    gy=v*.47f;gx=v*.48f*(1-Curve(t/.4));dy+=v*(8+9*chew);angle-=4*v;break;
                case Mood.Happy:dy-=v*(6+6*Sin(t*15));angle+=v*6*Sin(t*10);break;
                case Mood.Yawn:dy-=v*12;angle+=v*5;break;
                case Mood.Wake:dy-=18*Env(t,.1f,.36f);angle+=v*5*Sin(t*23);break;
                case Mood.Drag:angle=2*Sin(time*7);break;
                case Mood.Tail:gx=-.94f*v;gy=.55f*v;angle-=v*10;dx-=12*v;break;
                case Mood.Five:angle=-b.PawSide*8*v;dx=-b.PawSide*12*v;dy-=6*v;break;
                case Mood.Stretch:dy+=17*v;angle+=v*4*Sin(t*5);break;
                case Mood.Lick:lick=v;angle-=v*10;dx-=v*8;dy+=v*(7+4*Sin(t*33));break;
            }
            if(b.PersonalPose==6){gx=0;gy=.3f*v;dy+=v*(5-3*Sin(12*t));angle=v*2*Sin(t*6);}
            if(b.PersonalPose==2){dy+=v*11;angle-=v*3;}
            float swing=(float)b.Swing,lift=(float)b.Lift;
            float hurry=(float)b.Hurry;
            dy+=hurry*(7+3*Sin(time*26));
            gy+=hurry*(.74f-gy);gx*=1-hurry;
            angle+=swing*.73f;dx+=swing*1.3f;
            Temperament(b,ref dx,ref dy,ref angle,ref scale);
            if(b.Party){
                float beat=b.PartyAge*(b.Nature==Temper.Bee?8:b.Nature==Temper.Whale?4:6);
                gx=b.HolidayJoy?0:-.47f;gy=b.HolidayJoy?-.5f:.38f;
                angle+=6*Sin(beat);dx+=6*Sin(beat);
                dy-=Math.Abs(Sin(beat))*(b.HolidayJoy?12:5);
            }
            float stretch=m==Mood.Stretch?Env(t,.34f,.64f):0;
            float squash=Clamp(1-b.Landing/.32)*Sin(20*b.Landing)*.058f;
            if(friend==Companion.Whale&&SeaArt.Ready){
                if(b.Playing||m==Mood.Look){lookX=gx;lookY=gy;}
                SeaFrame(b,time,t,v,gx,gy,dx,dy,angle,scale,squash);
                End(content);
                if(b.Party)FestiveFront(b);
                else{if(b.ShowHat&&b.State!=Mood.Drag&&!b.Playing)DeskHoliday(b);DailyArt(b);Bubble(b);}
                End(scene);return;
            }
            bool rigDesk=b.DoubaoDesk&&EnsureBaoRig()&&baoWalk.Layers.DeskHandBacks&&
                !baoWalk.Layers.Board.IsEmpty&&!baoWalk.Layers.Mouse.IsEmpty;
            bool bao=b.DoubaoDesk&&(rigDesk||SeaArt.Ready);
            bool sharedDesk=bao||b.JoinedDesk;
            if(sharedDesk&&b.FollowEyes){
                gx+=(b.PointerX-gx)*b.SeaReach;gy+=(b.PointerY-gy)*b.SeaReach;
                lookX=gx;lookY=gy;
            }
            bool handsAtDesk=m==Mood.Idle||m==Mood.Look||m==Mood.Pet||m==Mood.Poke||m==Mood.Happy||
                m==Mood.Sad||m==Mood.Yawn||m==Mood.Wake||m==Mood.Dress;
            if(rigDesk&&handsAtDesk&&!b.Playing&&!b.Party){
                PaintedDesk(b,true,angle,Math.Max(-5,Math.Min(7,dy)),v);
                Floating(m,t,v,time);
                SparkRing(258,78,(float)b.DressAge,41);
                Flair(b);End(content);
                if(b.ShowHat)DeskHoliday(b);
                DailyArt(b);Bubble(b);End(scene);return;
            }
            float bx=(bao?201:211)+dx+gx*7,by=157+dy+lift+4*gy+2*(left+right);
            if(!square&&bobPair==null)by=Math.Max(by,(b.Picture==null?126:156)*scale+Math.Abs(angle)*1.65f+3);
            if(!sharedDesk){E(204,337,184,17,"22412827"); E(191,341,140,10,"22412827");}
            float twitch=m==Mood.Tail?v*(16+19*Sin(t*28)):swing*.8f;
            if(friend==Companion.Cat)Tail(time,tired,twitch);
            else if(friend==Companion.Bee){
                var behind=g.Save();
                if(bao)g.SetClip(new RectangleF(0,0,Width,DeskY+813*DeskScale),CombineMode.Intersect);
                SoyDesk(bx,by,angle,tired,time,bao?201:211);
                End(behind);
            }
            else if(friend==Companion.Whale)Flukes(time,tired,twitch);
            if(bobPair!=null){
                BobDesk(b,bx,by,angle,scale,squash,gx,gy,tired,v);
            }else if(square){
                // Lean, bounce and settle around the waist, keeping all clothing on the same body.
                float tilt=angle*.68f;
                float sy=.96f*scale-.118f*tired-squash*.65f;
                float sx=scale+squash*.65f;
                float radians=(float)(tilt*Math.PI/180);
                float baseY=244+(by-157-37*tired)*.58f+tired*12;
                bx=211+(bx-211)*.56f+96*sy*Sin(radians);
                by=baseY-96*sy*(float)Math.Cos(radians);
                by=Math.Max(by,140*sy+105*sx*Math.Abs(Sin(radians))+4);
                var pose=new Pose{X=bx,Y=by,Angle=tilt,Width=sx,Height=sy};
                PortraitBody(b,pose,gx,gy,tired,v);
            }else if(friend!=Companion.Bee)Body(breath,dy*.08f+lift*.45f,swing+3*Sin(time*2)+angle*.38f);
            float mx=366+gx*12,my=309+gy*10;
            if(rigDesk)PaintedDesk(b,false,0,0);
            else if(sharedDesk)SharedDevices(b);
            else{MouseDevice(mx,my,press);Keyboard(b);}
            float ax=136+(84+23*b.LeftKey-136)*left+lick*50;
            float ay=272+left*16-lick*46+drag*9*Sin(time*16);
            float rx=266+(205+23*b.RightKey-266)*right;
            float ry=272+right*16-drag*9*Sin(time*16);
            rx+=(mx-rx)*reach;ry+=(my-ry-6)*reach+4*press-18*Sin(reach*3.14159);
            if(sharedDesk){
                PointF a=BaoPalm(b,true),r=BaoPalm(b,false);
                ax=a.X+lick*50;ay=a.Y-lick*46+drag*9*Sin(time*16);
                rx=r.X;ry=r.Y-drag*9*Sin(time*16);
                // Round gloves end at the wheel. Leave both click lights visible.
                if(b.JoinedDesk)ry-=reach*(5-2*Math.Max(b.SeaPress(false),b.SeaPress(true)));
            }
            rx-=swipe*8;ry-=swipe*74;
            ax+=swing-19*stretch;rx+=swing+22*stretch;
            ay+=lift*.58f+34*stretch;ry+=lift*.58f+34*stretch;
            float five=m==Mood.Five?Env(t,.18f,.68f):0;
            bool aiming=b.Playing&&b.Approach>0;
            float bat=aiming?(float)b.Approach:b.Playing?Curve(1-b.Contact/.38):0;
            float aim=aiming?(float)b.AimX:(float)b.ContactX;
            int side=aiming?(aim<210?-1:1):b.PawSide;
            float liftL=side<0?five+bat:0,liftR=side>0?five+bat:0;
            if(b.DoubleFive)liftL=liftR=five;
            if(b.Party){
                five=Env(b.OpenAge/2.3,.12f,.76f);
                liftL=Math.Max(five,Env((b.PartyAge-.5)/2.3)*(.8f+.19f*Sin(10*b.PartyAge)));
                liftR=five;
            }
            float lTarget=five>0?87:aim,rTarget=five>0?333:aim;
            ax+=(lTarget-ax)*liftL;rx+=(rTarget-rx)*liftR;
            ay-=five>0?liftL*(86+4*Sin(t*22)):liftL*49;
            ry-=five>0?liftR*(86+4*Sin(t*22)):liftR*49;
            if(!cheering&&!sharedDesk)E(ax,289+17*left+stretch*32,27-liftL*16,7,"35532B32");
            if(!cheering&&!sharedDesk)E(rx,289+17*right+reach*27+stretch*32,27-liftR*16,7,"35532B32");
            bool handsBusy=bao&&(m==Mood.Feed||m==Mood.Sleep);
            if(!handsBusy&&lick==0&&liftL==0){
                if(bao)BaoDeskArm(b,-1,ax,ay);
                else Paw(-1,ax,ay,0,1,-6+tired*5,false);
            }
            if(!handsBusy&&swipe==0&&liftR==0){
                if(bao)BaoDeskArm(b,1,rx,ry);
                else Paw(1,rx,ry,0,b.JoinedDesk?1-.20f*reach:1,7+reach*10,false);
            }
            if(!square&&bobPair==null){
                if(friend==Companion.Bee){
                    // Keep the same face size when a gesture takes over the sleeves.
                    if(rigDesk&&!b.Party){scale*=BaoDeskScale;by+=15*tired;}
                    else{scale*=.91f;by=Math.Max(by-14,145*scale+4);}
                }
                if(bao){
                    if(m==Mood.Sleep)BaoNap(bx);
                    if(m==Mood.Feed)BaoBite(bx,by,angle,t,chew,scale,true);
                    if(m==Mood.Five&&!b.Party){
                        if(liftL>0)BaoFive(-1,liftL,t);
                        if(liftR>0)BaoFive(1,liftR,t);
                    }
                }
                var head=At(bx,by,angle,scale+squash,scale-.09f*tired-squash);
                if(b.Picture!=null)PictureHead(b.Picture,time);
                else Face(m,gx,gy,(float)b.Blink,t,v,time,chew,tired);
                if(hurry>.03f&&friend!=Companion.Bee){
                    for(int i=-1;i<=1;i+=2){
                        var brow=At(54*i,-12,0,i*hurry,hurry);
                        Arc(Ink,4,-15,6,-9,5,4,0,12,-6);
                        End(brow);
                    }
                    var bead=At(-93,-24+8*Sin(time*7),-8,hurry,hurry);
                    Shape("M 0 -15 C 3 -6 11 0 11 7 C 11 21 -11 21 -11 7 C -11 -1 -4 -7 0 -15 Z","95D7EF",Ink,3);
                    E(-4,5,2,4,White);End(bead);
                }
                End(head);
            }
            if(hurry>.1f)for(int i=0;i<3;i++){
                float shift=5*Sin(26*time+i*2);
                Line(Ink,3*hurry,87-i*6,247+i*9+shift,71-i*6,232+i*9+shift);
                Line(Ink,3*hurry,321+i*6,247+i*9-shift,337+i*6,232+i*9-shift);
            }
            if(!bao||m!=Mood.Five||b.Party){
                if(lick>0||liftL>0)Paw(-1,ax,ay,liftL+lick,1+.36f*liftL,22*lick-14*liftL,liftL>.42f);
                if(swipe>0||liftR>0)Paw(1,rx,ry,swipe+liftR,1+swipe*.47f+.36f*liftR,-18*swipe+14*liftR,swipe+liftR>.42f);
            }
            if(!bao&&left>.3f)Star(ax-32,ay-18,.72f*left,"FFCF55");
            if(!bao&&right>.3f)Star(rx+32,ry-18,.72f*right,"FFCF55");
            if(five>0&&!b.Party)SparkRing(bao?201+b.PawSide*125:b.PawSide<0?87:333,bao?137:186,t*1.34f-.21f,59);
            if(b.Playing){SparkRing((float)b.ContactX,222,(float)b.Contact,40);Yarn(b);}
            if(m==Mood.Tail&&v>.03f){
                var a=At(37,114+9*Sin(t*9),-15,v,v);
                Arc(Ink,6,-9,-8,-8,-26,24,-15,4,0);Line(Ink,6,4,0,2,6);E(1,17,3.8f,3.8f,Ink);End(a);
            }
            SparkRing(bx+85,by-55,(float)b.DressAge,41);
            SparkRing(112,315,(float)b.Landing-.07f,26);
            SparkRing(290,315,(float)b.Landing-.07f,26);
            if(bao&&m==Mood.Feed)BaoBite(bx,by,angle,t,chew,scale,false);
            else if(m==Mood.Feed){
                float jump=Curve(t/.35);
                float sz=Curve(t/.12)*(1-.29f*Curve((t-.36)/.06)-.31f*Curve((t-.54)/.06)-.4f*Curve((t-.71)/.08));
                PointF mouth=bobPair!=null||square?joined.Mouth(bobPair!=null):friend==Companion.Bee?new PointF(bx+6,by+44):new PointF(bx+15,by+46);
                float foodX=374+(mouth.X-374)*jump,foodY=257+(mouth.Y-257)*jump-14*Sin(3.14159*jump);
                if(bobPair!=null)Banana(foodX,foodY,sz);
                else Fish(foodX,foodY,24-28*jump,sz);
                for(int j=0;j<3;j++){
                    float q=(t-.38f-.18f*j)*6;
                    if(q>0&&q<1){
                        Star(bx+38+q*21,by+39-16*q,.8f*Sin(q*3.14159),"FFE270");
                        Star(bx-35-q*15,by+45+7*q,.6f*Sin(q*3.14159),"FFE270");
                    }
                }
            }
            Floating(m,t,v,time);Flair(b);End(content);
            if(b.Party)FestiveFront(b);
            else{if(b.ShowHat&&b.State!=Mood.Drag&&!b.Playing)DeskHoliday(b);DailyArt(b);Bubble(b);}
            End(scene);
        }
    }
}
