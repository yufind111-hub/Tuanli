using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Globalization;

namespace Tuanli
{
    // Small drawing vocabulary. Geometry and flat brushes are shared on the UI thread.
    internal partial class CatArt : IDisposable
    {
        public const int Width = 440, Height = 374;
        Graphics g;
        readonly Dictionary<string,GraphicsPath> paths = new Dictionary<string,GraphicsPath>();
        readonly Dictionary<string,SolidBrush> colors = new Dictionary<string,SolidBrush>();
        const string Ink = "502D2B", White = "FFFBEC", Milk = "FFE4C9", Orange="FFA04B", Stripe="E76B30", Teal="368D85";
        public void Dispose(){
            foreach(var v in paths.Values) v.Dispose();
            foreach(var v in colors.Values) v.Dispose();
            foreach(var piece in seaParts.Values)piece.Dispose();
            seaParts.Clear();
            if(tide!=null){tide.Dispose();tide=null;}
            if(deskRig!=null){deskRig.Dispose();deskRig=null;}
            if(baoWalk!=null){baoWalk.Dispose();baoWalk=null;}
            if(baoKeys!=null){baoKeys.Dispose();baoKeys=null;}
            ReleaseBobParts();
            paths.Clear(); colors.Clear();
        }
        static Color ColorOf(string hex){
            uint c = uint.Parse(hex,NumberStyles.HexNumber,CultureInfo.InvariantCulture);
            return Color.FromArgb(unchecked((int)(hex.Length==6 ? (0xff000000u|c):c)));
        }
        Brush B(string color){
            SolidBrush b;
            if(!colors.TryGetValue(color,out b)) colors.Add(color,b=new SolidBrush(ColorOf(color)));
            return b;
        }
        Pen P(string color,float width){
            return new Pen(B(color),width) {LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
        }
        GraphicsState At(float x,float y,float angle=0,float sx=1,float sy=1) {
            var state=g.Save(); g.TranslateTransform(x,y); if(angle!=0) g.RotateTransform(angle); g.ScaleTransform(sx,sy); return state;
        }
        void End(GraphicsState state){ g.Restore(state); }
        void E(float x,float y,float a,float b,string fill,string stroke=null,float w=4) {
            if(a<=0 || b<=0) return;
            if(fill!=null) g.FillEllipse(B(fill),x-a,y-b,2*a,2*b);
            if(stroke!=null) using(var p=P(stroke,w)) g.DrawEllipse(p,x-a,y-b,2*a,2*b);
        }
        void Line(string col,float w,params float[] xy) {
            using(var p=P(col,w))
                for(int i=2;i<xy.Length;i+=2) g.DrawLine(p,xy[i-2],xy[i-1],xy[i],xy[i+1]);
        }
        void Arc(string col,float w,float a,float b,float c,float d,float e,float f,float h,float i){
            using(var p=P(col,w)) g.DrawBezier(p,a,b,c,d,e,f,h,i);
        }
        static float N(string[] a,ref int i){return float.Parse(a[i++],CultureInfo.InvariantCulture);}
        GraphicsPath PathOf(string data) {
            GraphicsPath path; if(paths.TryGetValue(data,out path))return path;
            path=new GraphicsPath(); float x=0,y=0;
            var a=data.Split(new[]{' ',','},StringSplitOptions.RemoveEmptyEntries);
            for(int i=0;i<a.Length;){
                var op=a[i++]; if(op=="Z"){path.CloseFigure();continue;}
                float ax=N(a,ref i),ay=N(a,ref i);
                if(op=="M"){path.StartFigure();x=ax;y=ay;continue;}
                if(op=="L")path.AddLine(x,y,ax,ay);
                else if(op=="C"){
                    float bx=N(a,ref i),by=N(a,ref i),cx=N(a,ref i),cy=N(a,ref i);
                    path.AddBezier(x,y,ax,ay,bx,by,cx,cy);ax=cx;ay=cy;
                } else throw new FormatException(op);
                x=ax;y=ay;
            }
            paths.Add(data,path);return path;
        }
        void Shape(string data,string fill,string stroke=null,float w=4) {
            var path=PathOf(data);
            if(fill!=null) g.FillPath(B(fill),path);
            if(stroke!=null)using(var p=P(stroke,w))g.DrawPath(p,path);
        }
        void Shade(string data,string top,string bottom,int y0,int y1) {
            using(var b=new LinearGradientBrush(new Point(0,y0),new Point(0,y1),ColorOf(top),ColorOf(bottom))) g.FillPath(b,PathOf(data));
        }
        void Box(float x,float y,float w,float h,float r,string c,string border=null,float s=2) {
            using(var path=new GraphicsPath()){
                float d=2*r;
                path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
                path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);path.CloseFigure();
                g.FillPath(B(c),path);
                if(border!=null)using(var p=P(border,s))g.DrawPath(p,path);
            }
        }
        static float Sin(double v){return (float)Math.Sin(v);}
        static float Clamp(double x){return (float)Math.Max(0,Math.Min(1,x));}
        static float Curve(double x){float f=Clamp(x);return f*f*(3-2*f);}
        static float Env(double t,float a=.13f,float b=.77f){return Curve(t/a)*Curve((1-t)/(1-b));}
        static void Prepare(Graphics canvas){
            canvas.SmoothingMode=SmoothingMode.AntiAlias;canvas.PixelOffsetMode=PixelOffsetMode.HighQuality;
            canvas.CompositingQuality=CompositingQuality.HighSpeed;
        }
        void Star(float x,float y,float sz,string col){
            var a=At(x,y,0,sz,sz);
            Shape("M 0 -15 C 2 -5 4 -3 11 0 C 4 2 3 5 0 14 C -3 5 -4 2 -11 0 C -4 -3 -3 -5 0 -15 Z",col,Ink,2.6f);
            End(a);
        }
        void Heart(float x,float y,float sz,float tilt){
            if(sz<.01f)return;
            var h=At(x,y,tilt,sz,sz);
            Shape("M 0 -5 C 9 -21 29 -5 0 14 C -29 -5 -9 -21 0 -5 Z","FF8290",Ink,2.7f);
            Arc("FFF1D9",2.5f,-9,-3,-9,-5,-7,-7,-6,-7);End(h);
        }
    }
}
