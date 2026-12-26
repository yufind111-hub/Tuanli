using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed partial class Pet {
        SpeechWindow speech;
        bool ReadingBubble {get{return brain.ShowingWords&&brain.Source!=SpeechOrigin.Notice;}}
        bool ReadingReply {get{return ReadingBubble&&brain.Source==SpeechOrigin.Reply;}}
        bool OverSpeech(Point point){return speech!=null&&speech.Visible&&speech.Bounds.Contains(point);}
        Invitation SuggestActivity(string line){
            if(brain.Playing||brain.Sleeping||brain.Party)return Invitation.None;
            if(Book.Current.Food<35||Regex.IsMatch(line,"饿|想吃|点心|零食"))return Invitation.Snack;
            if(Book.Current.Power<28||Regex.IsMatch(line,"困|睁不开|晚安|打盹"))return Invitation.Nap;
            if(Regex.IsMatch(line,"玩球|玩会儿|一起玩|陪我玩"))return Invitation.Ball;
            return Invitation.Five;
        }
        void DismissSpeech(){
            if(brain.PageLips)brain.StopSpeaking();
            brain.ClearWords();
            if(speech!=null)speech.ClearCard();
        }
        void UseSpeech(SpeechButton button,int id){
            if(ending||id!=brain.MessageId||!brain.ShowingWords)return;
            if(button==SpeechButton.Close){DismissSpeech();return;}
            if(paused||editingSkin||held||brain.Party)return;
            if(button==SpeechButton.Reply){
                var opener=id==generatedBubble?brain.Message:null;
                DismissSpeech();OpenChat();
                if(opener!=null&&conversation!=null)conversation.AcceptOpening(opener);
                if(Chatting)chat.FocusReply();
            }else if(button==SpeechButton.Action&&brain.Offer!=Invitation.None){
                var invitation=brain.Offer;DismissSpeech();
                if(brain.Playing||brain.Sleeping)return;
                switch(invitation){
                    case Invitation.Snack:Command("feed",0);break;
                    case Invitation.Ball:Command("play",1);break;
                    case Invitation.Nap:Command("nap",1);break;
                    case Invitation.Five:AtDesk(false);brain.HighFive(1);Active();break;
                }
            }
        }
        void SyncSpeech(){
            if(!Visible||ending||!ready||brain.Message==null||brain.Party||brain.MessageUntil==0||
                (brain.Source==SpeechOrigin.Reply&&!role.Data.DesktopReplies)){
                if(speech!=null&&speech.Card!=null)speech.ClearCard();
                return;
            }
            if(speech==null)speech=new SpeechWindow(this,UseSpeech);
            var avoid=Chatting&&chat.Visible&&chat.WindowState!=FormWindowState.Minimized?chat.Bounds:Rectangle.Empty;
            if(!speech.RefreshCard(brain,role.Data,Book.Dark,avoid))DismissSpeech();
        }
    }

    // A separate no-activate layered window leaves the pet's hit tests, scale,
    // walking physics and keyboard focus alone even when a reply fills six lines.
    internal sealed class SpeechWindow : Form {
        readonly Form pet;
        readonly Action<SpeechButton,int> command;
        Surface surface;
        internal SpeechCard Card {get;private set;}
        int revision=-1,lastPage=-1,drawn=-1;
        SpeechButton hot,pressed;
        float zoom=1,tip;
        TipSide side;
        Rectangle previousPet,previousAvoid,previousArea;
        double now;
        bool pending;
        internal SpeechWindow(Form parent,Action<SpeechButton,int> callback){
            pet=parent;command=callback;
            Text="团栗 · 桌面气泡";Name="desktopSpeech";
            AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams{
            get{var cp=base.CreateParams;cp.ExStyle|=0x80000|0x80|0x08000000;return cp;}
        }
        protected override void WndProc(ref Message msg){
            if(msg.Msg==0x21){msg.Result=new IntPtr(3);return;}
            base.WndProc(ref msg);
        }
        internal void ClearCard(){
            if(Visible)Hide();
            if(Card!=null){Card.Dispose();Card=null;}
            if(surface!=null){surface.Dispose();surface=null;}
            revision=-1;pressed=hot=SpeechButton.None;AccessibleDescription=null;
            previousPet=Rectangle.Empty;
        }
        protected override void Dispose(bool disposing){
            if(disposing)ClearCard();base.Dispose(disposing);
        }

        static int Fit(int value,int lo,int hi){return Math.Max(lo,Math.Min(hi,value));}
        static long Intersection(Rectangle a,Rectangle b){
            var r=Rectangle.Intersect(a,b);return (long)r.Width*r.Height;
        }
        internal static Rectangle Place(Rectangle work,Rectangle actor,Rectangle avoid,Size size,out TipSide tipSide){
            int w=size.Width,h=size.Height;
            int x=actor.Left+(actor.Width-w)/2,y=actor.Top+(actor.Height-h)/2;
            Point[] anchors={new Point(x,actor.Top-h),new Point(x,actor.Bottom),
                new Point(actor.Right,y),new Point(actor.Left-w,y)};
            long best=long.MaxValue;Rectangle result=Rectangle.Empty;tipSide=TipSide.Bottom;
            for(int i=0;i<anchors.Length;i++){
                var p=anchors[i];
                var r=new Rectangle(Fit(p.X,work.Left,work.Right-w),Fit(p.Y,work.Top,work.Bottom-h),w,h);
                long score=Intersection(r,actor)*5+Intersection(r,avoid)*3+i;
                if(score>=best)continue;
                result=r;tipSide=(TipSide)i;best=score;
            }
            return result;
        }
        void PositionCard(Rectangle avoid){
            var actor=pet.Bounds;var area=Screen.FromRectangle(actor).WorkingArea;
            if(!pending&&previousArea==area&&previousPet==actor&&previousAvoid==avoid)return;
            previousArea=area;previousPet=actor;previousAvoid=avoid;
            var center=new Point(actor.Left+actor.Width/2,actor.Top+actor.Height/2);
            zoom=Math.Min(Native.Scale(center),Math.Min(area.Width/(float)Card.Size.Width,area.Height/(float)Card.Size.Height));
            var size=new Size(Math.Max(1,(int)Math.Round(zoom*Card.Size.Width)),Math.Max(1,(int)Math.Round(zoom*Card.Size.Height)));
            var box=Place(area,actor,avoid,size,out side);
            tip=(side==TipSide.Top||side==TipSide.Bottom?center.X-box.Left:center.Y-box.Top)/zoom;
            if(surface==null||surface.Size!=size){
                if(surface!=null)surface.Dispose();
                surface=new Surface(size);
            }
            if(Bounds!=box)Bounds=box;
            drawn=-1;pending=false;
        }
        internal bool RefreshCard(Brain b,CharacterData actor,bool dark,Rectangle avoid){
            now=b.Time;
            if(Card==null||revision!=b.MessageId||Card.Dark!=dark){
                bool same=Card!=null&&revision==b.MessageId;
                int old=same?Card.Reader.Page:0;
                bool hold=same&&Card.Reader.Pinned;
                if(Card!=null)Card.Dispose();
                Card=new SpeechCard(b.Message,actor,b.Source,b.Offer,dark,now);
                Card.Reader.Go(old,now);Card.Reader.Pinned=hold;
                revision=b.MessageId;pending=true;pressed=hot=SpeechButton.None;
                lastPage=same?old:-1;
            }
            if(TopMost!=pet.TopMost)TopMost=pet.TopMost;
            PositionCard(avoid);
            bool hover=Visible&&Bounds.Contains(Cursor.Position);
            if(!Card.Reader.Step(now,hover))return false;
            if(Card.Reader.Page!=lastPage){
                lastPage=Card.Reader.Page;
                string line=Card.PageText;
                AccessibleDescription=line;
                if(b.PageLips)b.SpeakPage(line,Card.Reader.Remaining);
                if(lastPage>0&&actor.PageFeeling&&actor.Actions&&b.Source==SpeechOrigin.Reply){
                    var face=Persona.ReplyFace(line,"");
                    if(face!=Affect.Neutral)b.ShowFace(face,Math.Min(6,Card.Reader.Remaining));
                }
                drawn=-1;
            }
            // Keep other idle events from replacing unread pages.
            b.MessageUntil=now+Card.Reader.Remaining+Math.Max(0,Card.Reader.Text.Pages.Count-lastPage-1)*4.5+.35;
            if(!Visible){
                Form prior=null;
                foreach(Form open in Application.OpenForms)
                    if(open.ContainsFocus){prior=open;break;}
                Show(pet);
                // Some window managers still activate an owned layered form
                // on first show. Restore only the focus this form took.
                if(ContainsFocus&&prior!=null&&prior!=this&&prior.Visible&&!prior.IsDisposed){
                    if(prior.ActiveControl!=null)prior.ActiveControl.Focus();
                    else prior.Focus();
                }
                drawn=-1;
            }
            return Render();
        }
        bool Render(){
            if(Card==null||surface==null)return true;
            int frame=(int)(Card.Reader.Fraction*100)*4+(Card.Reader.Pinned?1:0)+(Card.Reader.Hover?2:0);
            if(frame==drawn)return true;
            var g=surface.Canvas;
            g.Clear(Color.Transparent);
            var save=g.Save();g.ScaleTransform(zoom,zoom);
            Card.Draw(g,side,tip,hot);
            g.Restore(save);
            if(!surface.Present(Handle,Location))return false;
            drawn=frame;return true;
        }
        SpeechButton Hit(Point p){return Card==null?SpeechButton.None:Card.Hit(new PointF(p.X/zoom,p.Y/zoom));}
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            var which=Hit(e.Location);
            if(hot==which)return;
            hot=which;Cursor=hot==SpeechButton.None?Cursors.Default:Cursors.Hand;
            drawn=-1;Render();
        }
        protected override void OnMouseLeave(EventArgs e){
            base.OnMouseLeave(e);hot=SpeechButton.None;Cursor=Cursors.Default;drawn=-1;
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button==MouseButtons.Left)pressed=Hit(e.Location);
        }
        protected override void OnMouseUp(MouseEventArgs e){
            base.OnMouseUp(e);
            var button=pressed;pressed=SpeechButton.None;
            if(e.Button==MouseButtons.Left&&button!=SpeechButton.None&&button==Hit(e.Location))ActivateButton(button);
        }
        internal void ActivateButton(SpeechButton button){
            if(Card==null||Card.HitBox(button).IsEmpty)return;
            var r=Card.Reader;
            switch(button){
                case SpeechButton.Pause:r.Pinned=!r.Pinned;break;
                case SpeechButton.Back:case SpeechButton.Forward:
                    r.Go(r.Page+(button==SpeechButton.Back?-1:1),now);break;
                default:command(button,revision);return;
            }
            drawn=-1;Render();
        }
    }
}
