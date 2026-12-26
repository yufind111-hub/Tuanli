using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Tuanli {
internal sealed partial class WalkWorkshop {
 // The left/right names are screen slots in the bind pose. A turn swaps
 // depth, never the file names or the local coordinates of the anchors.
 void HumanModel(){
    pt=new[]{P(320,239),P(255,288),P(232,389),P(220,483),
             P(385,288),P(408,389),P(420,483),P(284,441),P(283,585),
             P(281,725),P(356,441),P(357,585),P(359,725)};
    layout.DeskHandBacks=true;
    layout.DeskForeshortening=28;
    view="front";
    foreach(int bone in new[]{6,7,8,9,12,13,0,1})HumanPart(bone,0,false);
    Board(120,376,312,112,446,377);
    foreach(int bone in new[]{2,3,4,5,10,11})HumanPart(bone,0,false);
    foreach(int direction in new[]{-1,1}){
        int near=direction>0?0:1,far=1-near;
        string side=direction>0?"sideRight":"side";
        view=side;
        HumanArm(far,direction,true);
        HumanLeg(far,direction,true);
        HumanLeg(near,direction,false);
        view=direction>0?"midRight":"mid";
        HumanPart(0,direction,false);HumanPart(1,direction,false);
        view=side;
        HumanPart(0,direction,false);HumanPart(1,direction,false);
        HumanArm(near,direction,false);
    }
    view="front";
 }
 void HumanArm(int j,int direction,bool far){
    HumanPart(2+j*2,direction,far);
    HumanPart(10+j,direction,far);
    HumanPart(3+j*2,direction,far);
 }
 void HumanLeg(int j,int direction,bool far){
    HumanPart(6+j*2,direction,far);
    HumanPart(12+j,direction,far);
    HumanPart(7+j*2,direction,far);
 }
 void HumanPart(int bone,int direction,bool far){
    bool mid=view=="mid"||view=="midRight";
    bool leg=bone>=6&&bone<=9||bone>=12;
    Part(bone,delegate{
       if(bone<2){
           int offset=direction*(mid?16:32);
           if(bone==0){
               R(296,207,48,85,21,dark);
               R(244,256,152,201,54,shade);
               R(244,254,152,183,52,main);
               R(252,241,136,36,17,coral);
               int badge=320+offset;
               R(badge-40,312,80,76,23,white);
               Badge(badge,350);
           }else{
               int tip=320-offset/2;
               L(P(tip,95),P(tip,53),7,dark);
               E(tip,49,17,17,coral);E(tip-5,43,5,5,"FFD4A5");
               R(195,123,250,79,35,shade);
               R(204,72,232,173,67,dark);
               R(204,64,232,171,67,white);
               if(direction!=0){
                   int ear=320-direction*(mid?107:93);
                   E(ear,163,22,34,shade);E(ear,163,15,24,main);E(ear-3,156,6,10,white);
               }
               g.TranslateTransform(320+offset,156);
               g.ScaleTransform(direction==0?.84f:mid?.737f:.638f,.88f);
               R(-120,-56,240,121,58,dark);
               for(int i=-1;i<=1;i+=2){
                  E(55*i,0,i==direction?11:14,22,"A4F7DF");
                  E(55*i-3,-9,5,6,white);
                  R(76*i-13,20,26,9,4,coral);
               }
               using(var pen=new Pen(C(white),6)){
                  pen.StartCap=pen.EndCap=LineCap.Round;
                  g.DrawBezier(pen,-15,14,-6,25,6,25,15,14);
               }
           }
           return;
       }
       if(bone>=10){
           var wrist=pt[3+(bone-10)*3];
           g.TranslateTransform(wrist.X,wrist.Y);
           if(leg){
               int d=direction==0?(bone==12?-4:4):direction*12;
               R(d-37,-12,74,47,18,dark);
               R(d-37,-16,74,40,17,far?blue:main);
               R(d-15,9,30,7,3,white);
           }else{
               // Draw the thenar edge toward travel on both hands. The
               // knuckles face out; the finger pads curl inward on the far side.
               int thumb=direction==0?(bone==10?1:-1):direction;
               g.ScaleTransform(thumb,1);
               string skin=far?"EFAD8A":"FFCEAA",shadow=far?"CC8069":"E99878";
               R(-12,-10,24,32,10,skin);
               R(-15,4,far?25:29,35,11,skin);
               for(int i=0;i<4;i++){
                   float x=-11+6*i;
                   float y=43+(i==1?6:i==2?5:0);
                   L(P(x,27),P(x+(far?-3:0),y),3.9f,shadow);
                   L(P(x,26),P(x+(far?-3:0),y-1),3.3f,skin);
               }
               L(P(7,15),P(far?13:20,33),5.7f,shadow);
               L(P(7,14),P(far?13:20,32),5.2f,skin);
               if(far)L(P(-10,23),P(4,26),1.25f,shadow);
               else E(-5,12,5,4,"FFDFBD");
           }
           return;
       }
       int k=(bone-2)/2*3+1+(bone%2);
       var a=pt[k];var b=pt[k+1];
       string cloth=leg?(far?"1C425D":blue):(far?shade:main);
       int radius=leg?(far?28:30):(far?18:20);
       if(bone%2==0){L(a,b,radius,cloth);return;}
       g.TranslateTransform(a.X,a.Y);
       double dx=b.X-a.X,dy=b.Y-a.Y;
       float span=(float)Math.Sqrt(dx*dx+dy*dy);
       g.RotateTransform((float)(-Math.Atan2(dx,dy)*180/Math.PI));
       R(-radius,-radius,2*radius,span+radius, radius,cloth);
       R(-radius,span-2*radius,2*radius,2*radius+4,6,cloth);
       R(-radius,span-14,2*radius,18,5,leg?dark:shade);
       if(!leg)R(-radius,span-18,2*radius,5,2,white);
    },leg);
 }
 string DeskSprites(){
    using(var sheet=DeskHandArt.Sheet())
    using(var buffer=new MemoryStream()){
       sheet.Save(buffer,ImageFormat.Png);
       return Convert.ToBase64String(buffer.ToArray());
    }
 }
}
}
