using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Tuanli {
    internal enum SpeechButton { None, Back, Forward, Reply, Action, Pause, Close }
    internal enum TipSide { Bottom, Top, Left, Right }

    // One set of measurements for the live bubble, settings preview and hit testing.
    internal sealed class SpeechCard : IDisposable {
        internal readonly SpeechReader Reader;
        internal readonly Invitation Offer;
        internal readonly Size Size;
        internal readonly bool Dark;
        internal readonly string Title;
        internal readonly float Line;
        readonly Font body,meta,small;
        readonly StringFormat format=SpeechPages.Format();
        readonly Color paper,ink,soft,accent,shade,edge,buttonText;
        readonly bool mini;
        readonly int w,h;
        internal readonly SpeechOrigin Origin;
        internal const int Pad=13;
        static Color C(int n){return Color.FromArgb(255,(n>>16)&255,(n>>8)&255,n&255);}
        internal SpeechCard(string message,CharacterData options,SpeechOrigin kind,Invitation offer,bool dark,double now){
            Dark=dark;Origin=kind;
            paper=C(dark?0x242938:0xFFFCF6);
            ink=C(dark?0xFFF6E8:0x39312E);
            soft=C(dark?0xB1BBD2:0x74665B);
            shade=C(dark?0x304848:0xE4F3EE);
            edge=C(dark?0x596274:0xDFD6C6);
            accent=C(dark?0x84E2C9:0x166F63);
            buttonText=C(dark?0x1F3335:0xFFFFFF);
            body=new Font("Microsoft YaHei UI",new[]{14,16,19}[options.SpeechSize],FontStyle.Regular,GraphicsUnit.Pixel);
            meta=new Font("Microsoft YaHei UI",13,FontStyle.Bold,GraphicsUnit.Pixel);
            small=new Font("Microsoft YaHei UI",12,FontStyle.Regular,GraphicsUnit.Pixel);
            Title=kind==SpeechOrigin.Reminder?"小提醒":kind==SpeechOrigin.Notice?"团栗":CharacterData.Short(options.Name,10);
            Offer=offer;
            using(var image=new Bitmap(1,1))
            using(var canvas=Graphics.FromImage(image)){
                canvas.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                Line=(float)Math.Ceiling(body.GetHeight(canvas))+4;
                var text=new SpeechPages(canvas,body,message,310,options.SpeechRows);
                Reader=new SpeechReader(text,options.SpeechSpeed,now);
                mini=kind==SpeechOrigin.Notice&&text.Rows==1&&text.Pages.Count==1;
                int min=mini?124:text.Pages.Count>1||offer!=Invitation.None?350:269;
                w=Math.Max(min,Math.Min(mini?382:350,(int)Math.Ceiling(text.Widest)+(mini?58:40)));
                h=(int)(Line*text.Rows)+(mini?17:89);
                Size=new Size(w+Pad*2,h+Pad*2);
            }
        }
        internal string PageText {get{return String.Join("\n",Reader.Text.Pages[Reader.Page]);}}
        internal Rectangle HitBox(SpeechButton button){
            int y=h-44;
            switch(button){
                case SpeechButton.Close:return new Rectangle(w-36,mini?(h-28)/2:6,28,28);
                case SpeechButton.Back:if(!mini&&Reader.Page>0)return new Rectangle(w-78,y,30,30);break;
                case SpeechButton.Forward:if(!mini&&Reader.Page+1<Reader.Text.Pages.Count)return new Rectangle(w-44,y,30,30);break;
                case SpeechButton.Reply:if(!mini)return new Rectangle(16,y,62,29);break;
                case SpeechButton.Action:if(!mini&&Offer!=Invitation.None)return new Rectangle(85,y,68,29);break;
                case SpeechButton.Pause:if(!mini)return new Rectangle(Reader.Text.Pages.Count>1?w-164:w-90,y,75,29);break;
            }
            return Rectangle.Empty;
        }
        internal SpeechButton Hit(PointF point){
            int x=(int)(point.X-Pad),y=(int)(point.Y-Pad);
            for(int i=1;i<=(int)SpeechButton.Close;i++)if(HitBox((SpeechButton)i).Contains(x,y))return (SpeechButton)i;
            return SpeechButton.None;
        }
        static void Round(Graphics g,Color color,float x,float y,float width,float height,float r){
            if(width<=0||height<=0)return;
            float d=Math.Min(2*r,Math.Min(width,height));
            using(var p=new GraphicsPath())
            using(var b=new SolidBrush(color)){
                p.AddArc(x,y,d,d,180,90);p.AddArc(x+width-d,y,d,d,270,90);
                p.AddArc(x+width-d,y+height-d,d,d,0,90);p.AddArc(x,y+height-d,d,d,90,90);
                p.CloseFigure();g.FillPath(b,p);
            }
        }
        void Label(Graphics g,string s,Font font,Color color,Rectangle rect){
            using(var b=new SolidBrush(color))
            using(var f=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
                g.DrawString(s,font,b,rect,f);
            }
        }
        void Control(Graphics g,SpeechButton id,string text,SpeechButton hot,bool fill){
            Rectangle r=HitBox(id);if(r.IsEmpty)return;
            bool active=id==hot;
            Round(g,active||fill?accent:shade,r.X,r.Y,r.Width,r.Height,14);
            Label(g,text,meta,active||fill?buttonText:accent,r);
        }
        void Tail(Graphics g,TipSide side,float pointer){
            var save=g.Save();
            bool vertical=side==TipSide.Top||side==TipSide.Bottom;
            float middle=Math.Max(21,Math.Min((vertical?w:h)-21,pointer-Pad));
            if(side==TipSide.Bottom)g.TranslateTransform(middle,h-1);
            else if(side==TipSide.Top){g.TranslateTransform(middle,1);g.RotateTransform(180);}
            else if(side==TipSide.Left){g.TranslateTransform(1,middle);g.RotateTransform(90);}
            else{g.TranslateTransform(w-1,middle);g.RotateTransform(-90);}
            using(var p=new GraphicsPath()){
                p.AddBezier(-11,-1,-6,-1,-3,10,0,10);
                p.AddBezier(0,10,3,10,6,-1,11,-1);
                using(var b=new SolidBrush(paper))g.FillPath(b,p);
                using(var pen=new Pen(edge,1.3f))g.DrawPath(pen,p);
            }
            g.Restore(save);
        }
        internal void Draw(Graphics g,TipSide side,float tip,SpeechButton hot){
            var before=g.Save();
            g.TranslateTransform(Pad,Pad);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            for(int j=6;j>=1;j--)Round(g,Color.FromArgb(6,37,31,24),-j,3-j,w+2*j,h+2*j,18+j);
            Round(g,edge,-1,-1,w+2,h+2,18);Round(g,paper,0,0,w,h,17);
            Tail(g,side,tip);
            var close=HitBox(SpeechButton.Close);
            int cx=close.X+14,cy=close.Y+14;
            if(hot==SpeechButton.Close)Round(g,shade,cx-13,cy-13,26,26,13);
            using(var p=new Pen(soft,1.7f){StartCap=LineCap.Round,EndCap=LineCap.Round}){
                g.DrawLine(p,cx-4,cy-4,cx+4,cy+4);g.DrawLine(p,cx+4,cy-4,cx-4,cy+4);
            }
            if(!mini){
                using(var a=new SolidBrush(accent)){
                    g.FillEllipse(a,18,17,7,7);
                    g.DrawString(Title,meta,a,32,11,format);
                }
                if(Reader.Text.Pages.Count>1){
                    string page=(Reader.Page+1)+" / "+Reader.Text.Pages.Count;
                    Label(g,page,small,soft,new Rectangle(w-140,7,103,26));
                }
            }
            int row=0;
            using(var brush=new SolidBrush(ink)){
                foreach(string s in Reader.Text.Pages[Reader.Page]){
                    float width=g.MeasureString(s,body,PointF.Empty,format).Width;
                    float limit=w-(mini?54:34);
                    var state=g.Save();
                    g.TranslateTransform(mini?15:18,(mini?10:38)+Line*row++);
                    if(width>limit)g.ScaleTransform(limit/width,1);
                    g.DrawString(s,body,brush,PointF.Empty,format);
                    g.Restore(state);
                }
            }
            if(!mini){
                Control(g,SpeechButton.Reply,"接话",hot,true);
                Control(g,SpeechButton.Action,new[]{"","击掌","投喂","玩球","小睡"}[(int)Offer],hot,false);
                var pause=HitBox(SpeechButton.Pause);
                bool pinned=Reader.Pinned;
                string caption=pinned?"继续":hot==SpeechButton.Pause?"暂停":Reader.Hover?"已停留":"暂停";
                if(hot==SpeechButton.Pause||pinned)Round(g,shade,pause.X,pause.Y,pause.Width,pause.Height,14);
                Label(g,caption,small,pinned?accent:soft,new Rectangle(pause.X+16,pause.Y,pause.Width-16,pause.Height));
                float ix=pause.Left+17,iy=pause.Top+14;
                if(pinned){
                    using(var pen=new SolidBrush(accent))g.FillPolygon(pen,new[]{new PointF(ix-2,iy-5),new PointF(ix-2,iy+5),new PointF(ix+5,iy)});
                }else{
                    Round(g,soft,ix-2,iy-4,2,9,1);Round(g,soft,ix+3,iy-4,2,9,1);
                }
                if(Reader.Text.Pages.Count>1){
                    for(int dir=-1;dir<=1;dir+=2){
                        var id=dir<0?SpeechButton.Back:SpeechButton.Forward;
                        bool enabled=!HitBox(id).IsEmpty;
                        int x=w-(dir<0?63:29),y=h-29;
                        if(hot==id)Round(g,shade,x-14,y-14,28,28,14);
                        using(var p=new Pen(enabled?accent:edge,2){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
                            g.DrawLines(p,new[]{new Point(x-2*dir,y-5),new Point(x+3*dir,y),new Point(x-2*dir,y+5)});
                    }
                }
                Round(g,shade,20,h-8,w-40,2.3f,1.1f);
                Round(g,accent,20,h-8,(float)(Reader.Fraction*(w-40)),2.3f,1.1f);
            }
            g.Restore(before);
        }
        public void Dispose(){body.Dispose();meta.Dispose();small.Dispose();format.Dispose();}
    }
}
