using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text;
using System.Web.Script.Serialization;
using System.Collections.Generic;
namespace Tuanli {
// Assemble the offline workshop from the same matrices as the live player.
internal sealed partial class WalkWorkshop {
 string code,title;
 Dictionary<string,string> textures;
 RigLayers layout;
 int w,h,kind;
 PointF[] pt;
 Graphics g;
 string dark="19344B",white="FFF9EB",coral="FA7257",blue="2D5870",main,shade;
 List<object> layers;
 JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=50000000};
 object[] models=new object[3];
 Color C(string c){return ColorTranslator.FromHtml("#"+c);}
 void E(float x,float y,float a,float b,string col){using(var br=new SolidBrush(C(col)))g.FillEllipse(br,x-a,y-b,2*a,2*b);}
 PointF P(float x,float y){return new PointF(x,y);}
 void L(PointF a,PointF b,float r,string co){using(var pen=new Pen(C(co),r*2)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,a,b);}}
 void R(float x,float y,float dx,float dy,float r,string co){
  using(var path=new GraphicsPath())using(var br=new SolidBrush(C(co))){
    r=Math.Min(r,Math.Min(dx,dy)/2);float d=r*2;
    path.AddArc(x,y,d,d,180,90);path.AddArc(x+dx-d,y,d,d,270,90);
    path.AddArc(x+dx-d,y+dy-d,d,d,0,90);path.AddArc(x,y+dy-d,d,d,90,90);path.CloseFigure();g.FillPath(br,path);
  }
 }
 void Part(int id,Action paint,bool hide=false,int x=0,int y=0,int width=0,int height=0){
   string bone=RigLayers.Bones[id],file=(view=="front"?"":view+"-")+bone+".png";
   if(width==0){width=w;height=h;}
   using(var bmp=new Bitmap(width,height,PixelFormat.Format32bppArgb)){
     using(g=Graphics.FromImage(bmp)){
       g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
       paint();
     }
     using(var buffer=new MemoryStream()){
       bmp.Save(buffer,ImageFormat.Png);
       textures.Add(file,Convert.ToBase64String(buffer.ToArray()));
     }
     if(id==14)layout.Board=new Rectangle(x,y,width,height);
     if(id==15)layout.Mouse=new Rectangle(x,y,width,height);
     layout.Masks[Array.IndexOf(RigLayers.Views,view)]|=1<<id;
   }
   layers.Add(new{bone=bone,view=view,file=file,hideAtDesk=hide,left=x,top=y,width=width,height=height});
 }
 void Limb(int j,bool end){
   bool quad=kind==2,leg=j>=2;
   int k=1+j*3;PointF a=pt[k],b=pt[k+1],c=pt[k+2];
   bool far=quad&&(j==0||j==3)||view=="side"&&(j==0||j==2);
   string col=far?blue:shade;
   float r=quad?28:leg?34:29;
   if(!end){
      Part(2+2*j,delegate{L(a,b,r+3,col);E(a.X,a.Y,r+4,r+4,col);},leg);
      Part(3+2*j,delegate{L(b,c,r,col);E(b.X,b.Y,r-2,r-2,far?dark:main);E(b.X,b.Y,10,10,white);},leg);
   }else{
      Part(10+j,delegate{
        if(leg||quad){
           float d=view=="side"?-14:quad?12:j==2?-5:5;
           R(c.X-45+d,c.Y-19,90,60,27,dark);R(c.X-45+d,c.Y-25,90,55,26,far?blue:main);
           L(P(c.X-17+d,c.Y-10),P(c.X+d,c.Y-10),4,white);
        }else{
           E(c.X,c.Y+11,37,39,dark);E(c.X,c.Y+6,37,38,white);
           E(c.X+(j==0?26:-26),c.Y+4,16,21,white);
           E(c.X,c.Y,10,10,coral);
        }
      },leg);
   }
 }
 void Face(float x,float y,float k,bool profile){
    var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(k,k);
    R(-120,-56,240,121,58,white);R(-111,-49,222,107,50,dark);
    for(int i=-1;i<=1;i+=2){
       float a=profile&&i>0?10:14;E(55*i,0,a,22,"A4F7DF");E(55*i-2,-10,5,6,white);
       R(76*i-13,20,26,9,4,coral);
    }
    using(var pen=new Pen(C(white),6)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawBezier(pen,-15,14,-6,25,6,25,15,14);}
    g.Restore(state);
 }
 void Badge(int x,int y){
   E(x,y,31,31,shade);E(x,y,26,26,white);
   E(x,y,17,17,coral);E(x,y,7,7,white);
 }
 void Board(int x,int y,int width,int height,int mx,int my){
    Part(14,delegate{
       R(3,9,width-6,height-12,25,dark);R(3,3,width-6,height-15,23,blue);
       float pitch=(width-28)/10f,rh=(height-31)/4f;
       for(int row=0;row<4;row++)for(int i=0;i<10;i++){
           if(row==0&&i>=3&&i<=7)continue;
           bool bar=row==0&&i==2;
           R(15+pitch*i,9+row*rh,pitch*(bar?6:1)-5,rh-5,7,bar?"FFD275":i==9&&row==3?coral:i==0||i==9?"80D8CF":white);
       }
    },false,x,y,width,height);
    Part(15,delegate{
        if(kind==0)g.ScaleTransform(76f/86,97f/110);
        R(3,kind==0?8:7,80,kind==0?99:102,39,dark);R(3,kind==0?3:1,80,kind==0?96:99,39,white);R(5,44,76,5,2,blue);
        R(41,46,4,54,2,blue);R(33,48,20,32,9,coral);
    },false,mx,my,kind==0?76:86,kind==0?97:110);
 }
 string view="front";
 void TurnArt(){
   view="side";
   Limb(2,false);Limb(2,true);Limb(3,false);Limb(3,true);
   Limb(0,false);Limb(0,true);
   for(int pass=1;pass<=2;pass++){
     view=pass==1?"mid":"side";
     bool side=pass==2;
     {
       Part(0,delegate{
          R(134,82,372,492,171,shade);R(134,68,372,479,171,main);
          E(320,99,91,16,"FFCC74");
          R(side?158:171,403,side?200:242,121,55,white);Badge(side?249:287,463);
          R(150,337,340,31,15,coral);
          var save=g.Save();g.TranslateTransform(side?250:284,237);g.ScaleTransform(side?-.91f:-1.12f,1.23f);
          Face(0,0,1,side);g.Restore(save);
          E(side?434:470,234,24,35,shade);E(side?434:470,234,13,21,white);
       });
     }
   }
   Limb(1,false);Limb(1,true);
   view="front";
 }
 object Frame(WhaleWalk walk){
    var values=new List<double>();
    foreach(var a in walk.Bones)
       foreach(double x in new[]{a.A,a.B,a.C,a.D,a.X,a.Y})values.Add(Math.Round(x,5));
    return new{matrix=values,body=walk.BodyView,head=walk.HeadView,right=walk.Right,flip=walk.Mirror};
 }
 object Turn(bool moving=false){
    var frames=new List<object>();
    var q=new WhaleWalk();
    for(int k=0;k<24;k++){
      double u=k/23.0;
      var clock=new Motion(moving?0:.25,-Math.Cos(Math.PI*u),moving?1:0,224,0);
      q.Sample(pt,h,.85f,kind==1,clock,kind==0?w:0);
      frames.Add(Frame(q));
    }
    return frames;
 }
 object RightTrack(){
    var frames=new List<object>();var q=new WhaleWalk();
    for(int i=0;i<24;i++){
        double t=i/24.0;
        var clock=new Motion(t,1,1,224,new WalkCycle(t,1,84,1).Elevation(12)*800/300);
        q.Sample(pt,h,.85f,false,clock,640); frames.Add(Frame(q));
    }
    return frames;
 }
 object Tracks(Rig rig){
   var tracks=new List<object>();
   for(int a=1;a<=9;a++){
     var motion=new RigMotion();
     var frames=new List<object>();
     int count=a==3?24:72;
     for(int i=0;i<count;i++){
       double t=a==3?(double)i/count*Gait.For(Temper.Guest).Seconds:i/24.0;
       motion.Sample(rig,w,h,t,a,layout,null);
       if(motion.Turn!=null){frames.Add(Frame(motion.Turn));continue;}
       var values=new List<double>();
       if(kind==0&&motion.DeskBones!=null){
         for(int z=0;z<motion.DeskBones.Length;z++){
            var a2=motion.DeskTexture(z);
            foreach(double x in new[]{a2.A,a2.B,a2.C,a2.D,a2.X,a2.Y})values.Add(Math.Round(x,6));
         }
         var palms=new List<object>();
         if(motion.UseHandBacks)foreach(var item in motion.HandBacks){
            var m=item.Map;
            palms.Add(new {frame=item.Frame,map=new[]{m.A,m.B,m.C,m.D,m.X,m.Y}});
         }
         frames.Add(new{matrix=values,body=0,head=0,flip=false,palms=palms});
         continue;
       }
       foreach(var mat in motion.Bone){
         values.Add(Math.Round(mat.Angle,5));values.Add(Math.Round(mat.X,2));values.Add(Math.Round(mat.Y,2));
       }
       frames.Add(values);
     }
     tracks.Add(frames);
   }
   return tracks;
 }
 void Model(int id,string output){
   kind=id;w=id==2?800:640;h=id==2?640:800;
   code=new[]{"01-Human","02-Unified","03-Quadruped"}[id];
   title=new[]{"青柚 · 双足人形","杏仁 · 头身一体","云朵 · 四足"}[id];
   main=new[]{"29B9A7","F7AB47","779AF3"}[id];shade=new[]{"137F79","D27034","4B68BC"}[id];
   layout=new RigLayers(w,h);textures=new Dictionary<string,string>();
   layers=new List<object>();
   if(id==0)HumanModel();
   else{
   pt=id==1?new[]{P(320,316),P(158,354),P(105,452),P(122,565),P(482,354),P(535,452),P(518,565),P(245,532),P(236,625),P(226,716),P(395,532),P(404,625),P(414,716)}:
   new[]{P(535,288),P(438,357),P(420,448),P(446,535),P(555,365),P(533,458),P(564,554),P(256,365),P(283,459),P(239,554),P(179,360),P(204,451),P(153,535)};
   if(id==2){Limb(3,false);Limb(3,true);}
   else{Limb(2,false);Limb(3,false);Limb(2,true);Limb(3,true);}
   if(id==1){
    Part(0,delegate{
       R(134,82,372,492,171,shade);R(134,68,372,479,171,main);
       E(320,99,91,16,"FFCC74");R(184,403,272,121,55,white);Badge(320,463);
       R(150,337,340,31,15,coral);Face(320,237,1.23f,false);
    });
   }else{
    Part(0,delegate{
      using(var p=new Pen(C(shade),47)){p.StartCap=p.EndCap=LineCap.Round;g.DrawBezier(p,210,330,55,346,58,211,97,164);}
      E(97,164,25,25,coral);R(131,256,453,184,90,shade);R(129,246,452,169,81,main);
      R(226,350,245,66,33,white);Badge(342,383);
    });
    Part(1,delegate{
      for(int i=-1;i<=1;i+=2){
        float x=536+101*i;
        using(var br=new SolidBrush(C(shade)))g.FillPolygon(br,new[]{P(x-55,155),P(x+i*32,41),P(x+55,155)});
        E(x+i*27,68,16,16,shade);E(x+i*22,91,14,21,coral);
      }
      R(382,96,308,224,92,dark);R(382,85,308,220,92,main);Face(556,202,1.0f,true);
      R(461,299,153,38,19,coral);
    });
    Limb(2,false);Limb(2,true);
   }
   if(id==1)Board(60,478,404,139,481,489);
   if(id==2)Board(230,451,370,138,616,460);
   Limb(0,false);
   Limb(1,false);Limb(0,true);Limb(1,true);
   if(id<2)TurnArt();
   }
   object meta=id==0?(object)new{name=title,body="full",groundY=760,canvas=new[]{w,h},layers=layers,deskForeshortening=layout.DeskForeshortening,deskHandBacks=layout.DeskHandBacks}:new{name=title,body="full",groundY=id==0?760:id==1?757:595,canvas=new[]{w,h},layers=layers};
   var rig=new Rig{Points=new float[26],Motion=0,Structure=id,Strength=85};
   for(int i=0;i<13;i++){rig.Points[i*2]=pt[i].X/w;rig.Points[i*2+1]=pt[i].Y/h;}
   if(output!=null){
     using(var stream=new FileStream(Path.Combine(output,code+".zip"),FileMode.CreateNew))
     using(var zip=new ZipArchive(stream,ZipArchiveMode.Create)){
       Write(zip,"pack.json",Encoding.UTF8.GetBytes(json.Serialize(meta)));
       Write(zip,"skeleton.rig.json",Encoding.UTF8.GetBytes(rig.Encode()));
       foreach(var kv in textures)Write(zip,kv.Key,Convert.FromBase64String(kv.Value));
     }
   }
   models[id]=id==0?(object)new{turn=Turn(),movingTurn=Turn(true),rightTrack=RightTrack(),hands=DeskSprites(),code=code,meta=meta,rig=rig,textures=textures,tracks=Tracks(rig)}:new {turn=id<2?Turn():null,code=code,meta=meta,rig=rig,textures=textures,tracks=Tracks(rig)};
 }
 void Write(ZipArchive zip,string key,byte[] data){
   using(var stream=zip.CreateEntry(key).Open())stream.Write(data,0,data.Length);
 }
 internal string Generate(string output=null){
   using(var input=typeof(WalkWorkshop).Assembly.GetManifestResourceStream("Workshop.tpl")){
     if(input==null)throw new InvalidDataException("未找到离线工坊模板。");
     for(int i=0;i<3;i++)Model(i,output);
     using(var reader=new StreamReader(input,Encoding.UTF8))return reader.ReadToEnd().Replace("__DATA__",json.Serialize(models));
   }
 }
}
}
