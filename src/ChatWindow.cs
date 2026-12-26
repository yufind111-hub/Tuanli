using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Tuanli
{
    // All artwork is in logical pixels. The native editor stays unscaled by WinForms
    // so Chinese input methods, selection and clipboard operations work as usual.
    internal sealed class ChatWindow : Form
    {
        internal event Action<string> SendText;
        internal event Action StopRequested, ClearRequested, SettingsRequested, CharacterRequested;
        internal event Action<bool> VoiceChanged;

        const int W = 396, H = 530;
        static Color C(int rgb) { return Color.FromArgb(rgb | unchecked((int)0xFF000000)); }
        static readonly Color Paper = C(0xFFFBF3), Ink = C(0x40332D), Soft = C(0x796960),
            Mint = C(0x187565), Line = C(0xEADFD0), Yellow = C(0xFFD765);
        readonly Bitmap portrait;
        string partner="鲍勃",welcome="今天过得怎么样？我在这儿听着呢。";
        readonly Editor input = new Editor();
        readonly ToolTip tips = new ToolTip();
        readonly History history;
        readonly Tile submit, voice;
        readonly List<Tile> seeds = new List<Tile>();
        bool speaking, busy, ready;
        readonly Tile saveMemory,skipMemory;
        string suggestion="";
        Action accept;
        void ArrangeSuggestions(bool show){
            foreach(var seed in seeds)seed.Bounds=show?Rectangle.Empty:Pixels(seed.Logical);
            saveMemory.Bounds=show?Pixels(saveMemory.Logical):Rectangle.Empty;
            skipMemory.Bounds=show?Pixels(skipMemory.Logical):Rectangle.Empty;
        }
        internal void Propose(Memo card,bool conflict,Action onSave){
            accept=onSave;
            bool show=card!=null;
            suggestion=show?(conflict?"替换旧记录":("记下"+Memo.Types[card.Kind]))+" · "+card.Text:"";
            foreach(var seed in seeds)seed.Visible=!show;
            ArrangeSuggestions(show);
            saveMemory.Visible=skipMemory.Visible=show;
            tips.SetToolTip(saveMemory,show?card.Description+(conflict?"（旧记录将归档）":""):"");
            saveMemory.AccessibleName=suggestion;saveMemory.Invalidate();
        }
        string status = "准备中…";
        float zoom;
        Point? drag;

        protected override CreateParams CreateParams {
            get { var p = base.CreateParams; p.ClassStyle |= 0x20000; return p; }
        }

        internal ChatWindow(Bitmap bob, Rectangle petBounds, bool topMost)
        {
            portrait = bob;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            BackColor = Paper;
            TopMost = topMost;

            input.Name = "draft";
            input.MaxLength = 500;
            Identity(partner,welcome);
            input.AccessibleDescription = "回车发送，Shift 加回车换行";
            input.ForeColor = Ink;
            input.Multiline = input.AcceptsReturn = true;
            input.BorderStyle = BorderStyle.None;
            input.KeyDown += (s,e) => {
                if (e.KeyData != Keys.Enter || input.Composing) return;
                e.SuppressKeyPress = true;
                if (!busy) Send(input.Text, true);
            };
            input.GotFocus += (s,e) => Invalidate();
            input.LostFocus += (s,e) => Invalidate();
            Controls.Add(input);
            submit = Add("submit", "发送", 283, 467, 86, 36, delegate {
                if (busy) { if (StopRequested != null) StopRequested(); }
                else Send(input.Text, true);
            }, PaintSubmit);
            voice = Add("voice", "朗读回复", 26, 468, 106, 34, delegate {
                SetVoice(!speaking);
                if (VoiceChanged != null) VoiceChanged(speaking);
            }, PaintVoice);
            voice.BackColor = submit.BackColor = Color.White;
            SetVoice(false);
            Seed(0, 16, 126, "给我打打气", 0xFBE8E0, 0x934836);
            Seed(1, 150, 111, "一起玩球", 0xFFF0BF, 0x81570D);
            Seed(2, 269, 111, "聊聊今天", 0xDCF2EA, 0x1C7161);
            saveMemory=Add("saveMemory","记下",16,351,280,34,delegate{
                var action=accept;Propose(null,false,null);if(action!=null)action();
            },(g,hot)=>{
                Box(g,0,1,280,32,14,hot?C(0xBFE7D5):C(0xDCF2EA));
                Caption(g,suggestion,12,17,13,Mint,true,false,255);
            });
            skipMemory=Add("skipMemory","跳过",303,351,77,34,()=>Propose(null,false,null),(g,hot)=>{
                Box(g,0,1,77,32,14,hot?C(0xEDE6DC):C(0xF5EFE8));
                Caption(g,"跳过",38,17,13,Soft,true,true);
            });
            Propose(null,false,null);
            var character=Add("character","人设与记忆",164,14,94,27,delegate{
                if(CharacterRequested!=null)CharacterRequested();
            },(g,hot)=>{
                Box(g,0,0,94,27,10,hot?C(0xC9EDE1):C(0xDEF3E9));
                Caption(g,"人设与记忆",47,13,13,Mint,true,true);
            });
            tips.SetToolTip(character,"修改性格、说话方式和长期记忆");
            Header("clear", "清空当前伙伴的聊天记录，保留长期记忆", 266, () => { if (ClearRequested != null) ClearRequested(); });
            Header("settings", "聊天设置", 306, () => { if (SettingsRequested != null) SettingsRequested(); });
            Header("close", "关闭聊天", 346, Close);
            history = new History(this) { Name = "history", AccessibleName = "聊天记录", TabIndex = Controls.Count };
            Controls.Add(history);
            Place(petBounds);
            ActiveControl = input;
        }

        internal void Identity(string name,string greeting){
            partner=CharacterData.Short(name,8);
            welcome=greeting;
            Text="团栗 · 和"+name+"聊天";
            input.AccessibleName="发给"+name+"的消息";
            input.Placeholder="想跟"+partner+"说点什么？";
            Invalidate(true);
        }
        void Send(string text, bool fromEditor)
        {
            if (busy || String.IsNullOrWhiteSpace(text) || SendText == null) return;
            if (fromEditor) input.Clear();
            input.Focus();
            SendText(text.Trim());
        }

        internal void SetVoice(bool on)
        {
            speaking = on;
            voice.AccessibleName = on ? "关闭语音朗读" : "开启语音朗读";
            voice.Invalidate();
        }
        internal void SetStatus(string text, bool ready)
        {
            this.ready = ready;
            status = text ?? "";
            AccessibleDescription = status;
            tips.SetToolTip(this, status);
            Invalidate();
        }
        internal void SetBusy(bool value)
        {
            busy = value;
            foreach (var b in seeds) b.Enabled = !value;
            submit.AccessibleName = busy ? "停止" : "发送";
            submit.Invalidate();
        }
        internal void AddMessage(bool me, string text)
        {
            if (!String.IsNullOrWhiteSpace(text)) history.Append(me, text);
        }
        internal void LoadTranscript(ChatRecord record){
            history.LoadTranscript(record);
            input.Text=record.Draft;
            input.Select(Math.Min(record.Caret,input.TextLength),record.Selected);
        }
        internal void Snapshot(ChatRecord record){
            history.CaptureTranscript(record);
            record.Draft=input.Text;record.Caret=input.SelectionStart;record.Selected=input.SelectionLength;
        }
        internal void FocusReply(){if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Activate();input.Focus();}
        internal void ClearMessages() { Propose(null,false,null);history.Clear(); }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (!input.Composing) {
                if (key == Keys.Escape) { Close(); return true; }
                if (key == Keys.PageUp || key == Keys.PageDown) {
                    history.ScrollPage(key == Keys.PageUp ? -1 : 1);
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, key);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) tips.Dispose();
            base.Dispose(disposing);
        }

        int Px(float n) { return (int)Math.Round(n * zoom); }
        Rectangle Pixels(Rectangle r)
        {
            return Rectangle.FromLTRB(Px(r.Left),Px(r.Top),Px(r.Right),Px(r.Bottom));
        }
        static int Fit(int p, int min, int max) { return Math.Max(min, Math.Min(p, max)); }
        void Place(Rectangle pet)
        {
            Point center = new Point(pet.Left + pet.Width / 2, pet.Top + pet.Height / 2);
            var area = Screen.FromRectangle(pet).WorkingArea;
            ScaleFor(area, Native.Scale(center));
            int left = pet.Left - Width - 10, right = pet.Right + 10;
            int x = left >= area.Left + 6 ? left : right;
            int y = pet.Bottom - Height;
            if (x + Width > area.Right - 6) {
                x = center.X - Width / 2;
                y = pet.Top - area.Top >= area.Bottom - pet.Bottom ? pet.Top - Height - 10 : pet.Bottom + 10;
            }
            PositionIn(area,x,y);
        }
        void PositionIn(Rectangle area, int x, int y)
        {
            Location = new Point(Fit(x,area.Left+6,area.Right-Width-6),Fit(y,area.Top+6,area.Bottom-Height-6));
        }
        void ScaleFor(Rectangle area, float dpi)
        {
            float scale = Math.Min(dpi, Math.Min((area.Width-12f)/W,(area.Height-12f)/H));
            if (zoom == scale) return;
            zoom = scale;
            SuspendLayout();
            ClientSize = new Size(Px(W),Px(H));
            using (var p = Round(0,0,Width,Height,zoom*20)) Region = new Region(p);
            foreach (Control c in Controls) if (c is Tile) c.Bounds = Pixels(((Tile)c).Logical);
            ArrangeSuggestions(accept!=null);
            history.Bounds = Pixels(new Rectangle(5,76,W-10,266));
            input.ResizeFont(zoom * 15);
            input.Bounds = Pixels(new Rectangle(31,411,334,47));
            ResumeLayout();
            Invalidate(true);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && e.Y < Px(74)) {
                drag = e.Location;
                Capture = true;
            } else if (e.Button == MouseButtons.Left && e.Y > Px(398)) input.Focus();
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture) drag = null;
            base.OnMouseCaptureChanged(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!drag.HasValue || !Capture) return;
            var cursor = Cursor.Position;
            var area = Screen.FromPoint(cursor).WorkingArea;
            float old = zoom;
            ScaleFor(area, Native.Scale(cursor));
            drag = new Point(Px(drag.Value.X / old),Px(drag.Value.Y / old));
            PositionIn(area,cursor.X-drag.Value.X,cursor.Y-drag.Value.Y);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            drag = null;
            Capture = false;
            base.OnMouseUp(e);
        }

        static GraphicsPath Round(float x,float y,float w,float h,float r)
        {
            var path = new GraphicsPath();
            float d = Math.Min(2*r,Math.Min(w,h));
            path.AddArc(x,y,d,d,180,90);
            path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90);
            path.AddArc(x,y+h-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }
        static void Box(Graphics g,float x,float y,float w,float h,float r,Color fill,Color? stroke=null)
        {
            using (var path=Round(x,y,w,h,r)) {
                using (var brush=new SolidBrush(fill)) g.FillPath(brush,path);
                if (stroke.HasValue) using (var p=new Pen(stroke.Value)) g.DrawPath(p,path);
            }
        }
        static void Caption(Graphics g,string s,float x,float y,float size,Color color,bool bold=false,bool center=false,float width=0)
        {
            using (var f = new Font("Microsoft YaHei UI",size,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel))
            using (var b = new SolidBrush(color))
            using (var fmt = new StringFormat(StringFormat.GenericTypographic) {
                LineAlignment=StringAlignment.Center, Alignment=center?StringAlignment.Center:StringAlignment.Near,
                FormatFlags=StringFormatFlags.NoWrap, Trimming=StringTrimming.EllipsisCharacter }) {
                if (width > 0) g.DrawString(s,f,b,new RectangleF(x,y-12,width,24),fmt);
                else g.DrawString(s,f,b,x,y,fmt);
            }
        }
        void Prepare(Graphics g)
        {
            g.ScaleTransform(zoom,zoom);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        }
        void Avatar(Graphics g,float x,float y,float size)
        {
            Box(g,x,y,size,size,size/2,C(0xFFECAB));
            if (portrait == null) {
                Caption(g,CharacterData.Short(partner,2),x+size/2,y+size/2,size*.36f,Ink,true,true);
                return;
            }
            var saved=g.Save();
            using (var p=Round(x,y,size,size,size/2)) g.SetClip(p,CombineMode.Intersect);
            float width=size;
            g.DrawImage(portrait,x,y,width,width*portrait.Height/portrait.Width);
            g.Restore(saved);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            Prepare(g);
            Box(g,.5f,.5f,W-1,H-1,20,Paper,Line);
            Avatar(g,18,14,45);
            Caption(g,partner,75,27,17,Ink,true,false,86);
            Box(g,76,44,7,7,4,ready?C(0x249D79):C(0xDB8E2B));
            Caption(g,status,90,47,12.5f,ready?Mint:C(0x996020),false,false,173);
            Box(g,17,73,W-34,1,0.5f,Line);
            Box(g,16,400,W-32,116,17,C(0xF1EADB));
            Box(g,16,398,W-32,116,17,Color.White,input.Focused?C(0x5CA999):Line);
            Caption(g,"Shift + Enter 换行",205,485,11.5f,Soft,false,true);
        }

        sealed class Tile : Button
        {
            internal Rectangle Logical;
            internal Action<Graphics,bool> PaintTile;
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;
                g.Clear(BackColor);
                ((ChatWindow)Parent).Prepare(g);
                bool hot=Enabled && ClientRectangle.Contains(PointToClient(MousePosition));
                PaintTile(g,hot);
                if (Focused && ShowFocusCues)
                    using (var path=Round(2,2,Logical.Width-4,Logical.Height-4,10))
                    using (var p=new Pen(Ink){DashStyle=DashStyle.Dot}) g.DrawPath(p,path);
            }
        }
        Tile Add(string id,string name,int x,int y,int w,int h,Action click,Action<Graphics,bool> draw)
        {
            var b=new Tile { Name=id,AccessibleName=name,TabIndex=Controls.Count,Logical=new Rectangle(x,y,w,h),
                Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat,BackColor=Paper,PaintTile=draw };
            b.Click += (s,e) => click();
            Controls.Add(b);
            return b;
        }
        static Pen Stroke(Color color)
        {
            return new Pen(color,1.7f) { StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round };
        }
        void Header(string id,string name,int x,Action click)
        {
            var tile = Add(id,name,x,19,34,34,click,(g,hot) => {
                if (hot) Box(g,0,0,34,34,12,C(0xF5E9D7));
                using (var pen=Stroke(hot?Ink:Soft)) {
                    if (id=="close") {
                        g.DrawLine(pen,11,11,23,23); g.DrawLine(pen,11,23,23,11);
                    } else if (id=="settings") {
                        g.DrawLine(pen,9,13,25,13); g.DrawLine(pen,9,21,25,21);
                        Box(g,11,10,6,6,3,Paper,pen.Color); Box(g,17,18,6,6,3,Paper,pen.Color);
                    } else {
                        g.DrawLine(pen,9,11,25,11); g.DrawLine(pen,15,8.5f,19,8.5f);
                        g.DrawLines(pen,new[]{new Point(11,11),new Point(12,25),new Point(22,25),new Point(23,11)});
                        g.DrawLine(pen,15,15,15,21); g.DrawLine(pen,19,15,19,21);
                    }
                }
            });
            tips.SetToolTip(tile,name);
        }
        void Seed(int id,int x,int w,string name,int bg,int fg)
        {
            seeds.Add(Add("seed"+id,name,x,351,w,34,() => Send(name,false),(g,hot) => {
                var color=busy?C(0x998E85):C(fg);
                Box(g,1,1,w-2,32,16,busy?C(0xF3EEE6):C(bg),hot?(Color?)color:null);
                using (var p=Stroke(color)) {
                    if (id==0) {
                        g.DrawBezier(p,24,13,17,6,10,17,24,24);
                        g.DrawBezier(p,24,13,31,6,38,17,24,24);
                    } else if (id==1) {
                        g.DrawEllipse(p,17,10,14,14);
                        g.DrawBezier(p,17,15,21,14,23,19,22,23);
                        g.DrawBezier(p,25,11,24,15,27,18,31,18);
                    } else {
                        using (var bubble=Round(16,10,16,12,5)) g.DrawPath(p,bubble);
                        g.DrawLine(p,22,22,19,25);
                        g.DrawLine(p,21,16,27,16);
                    }
                }
                Caption(g,name,39,17,13.5f,color,true);
            }));
        }
        void PaintVoice(Graphics g,bool hot)
        {
            Color color=speaking?Mint:Soft;
            if (hot) Box(g,0,0,106,34,10,C(0xF5F4EC));
            using (var p=Stroke(color)) {
                g.DrawPolygon(p,new []{new Point(6,14),new Point(10,14),new Point(15,10),new Point(15,24),new Point(10,20),new Point(6,20)});
                if (speaking) {
                    g.DrawArc(p,12,13,8,8,-48,96); g.DrawArc(p,7,9,16,16,-42,84);
                } else {
                    g.DrawLine(p,19,15,23,19); g.DrawLine(p,19,19,23,15);
                }
            }
            Caption(g,"朗读",30,17,13,color,true);
            Box(g,65,8,33,18,9,speaking?Mint:C(0xCFC5B9));
            Box(g,speaking?82:67,10,14,14,7,Color.White);
        }
        void PaintSubmit(Graphics g,bool hot)
        {
            Box(g,0,0,86,36,12,busy?C(hot?0x933E2F:0xAC5141):hot?C(0x125E51):Mint);
            Caption(g,busy?"停止":"发送",17,18,14,Color.White,true);
            if (busy) Box(g,56,12,12,12,3,Color.White);
            else using (var p=Stroke(Color.White)) {
                g.DrawLine(p,62,25,62,11);
                g.DrawLines(p,new[]{new Point(55,18),new Point(62,11),new Point(69,18)});
            }
        }

        sealed class Editor : TextBox
        {
            internal string Placeholder="";
            internal bool Composing { get; private set; }
            Font owned;
            internal void ResizeFont(float size)
            {
                var old=owned;
                Font=owned=new Font("Microsoft YaHei UI",size,GraphicsUnit.Pixel);
                if (old!=null) old.Dispose();
            }
            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing && owned!=null) { owned.Dispose(); owned=null; }
            }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg==0x10D) Composing=true; // WM_IME_STARTCOMPOSITION
                if (m.Msg==0x10E || m.Msg==8) Composing=false;
                base.WndProc(ref m);
                // The Windows edit control's native cue banner only supports single lines.
                if ((m.Msg==15 || m.Msg==0x318) && !Composing && TextLength==0 && IsHandleCreated) {
                    using (var g=m.Msg==0x318 && m.WParam!=IntPtr.Zero ? Graphics.FromHdc(m.WParam) : CreateGraphics())
                        TextRenderer.DrawText(g,Placeholder,Font,new Point(1,0),C(0x91887E),TextFormatFlags.NoPadding);
                }
            }
        }

        sealed class History : Control
        {
            sealed class ChatLine
            {
                internal string Text;
                internal bool Me;
                internal RectangleF Bubble;
            }
            const int ViewHeight=266, ViewWidth=W-10;
            readonly ChatWindow chat;
            readonly List<ChatLine> lines=new List<ChatLine>();
            readonly Font body=new Font("Microsoft YaHei UI",15,GraphicsUnit.Pixel);
            float end, scroll;
            float? grip;
            float Limit { get { return Math.Max(0,end-ViewHeight); } }
            float Thumb { get { return Math.Max(25,ViewHeight*ViewHeight/Math.Max(end,ViewHeight)); } }
            float ThumbTop { get { return Limit>0 ? scroll/Limit*(ViewHeight-Thumb) : 0; } }

            internal History(ChatWindow owner)
            {
                chat=owner;
                BackColor=Paper;
                DoubleBuffered=true;
                TabStop=false;
            }
            protected override void Dispose(bool disposing)
            {
                if (disposing) body.Dispose();
                base.Dispose(disposing);
            }
            internal void Clear()
            {
                lines.Clear();
                end=scroll=0;
                grip=null;
                Invalidate();
            }
            internal void LoadTranscript(ChatRecord record){
                Clear();
                foreach(var entry in record.Lines)Append(entry.Me,entry.Text);
                ScrollTo(record.Offset<0?Limit:record.Offset);
            }
            internal void CaptureTranscript(ChatRecord record){
                record.Offset=Limit-scroll<4?-1:scroll;
                record.Lines.Clear();
                int remaining=180000;
                for(int i=lines.Count-1;i>=0;i--){
                    var line=lines[i];
                    if((remaining-=line.Text.Length)<0){record.Offset=-1;break;}
                    record.Lines.Add(new ChatEntry{Me=line.Me,Text=line.Text});
                }
                record.Lines.Reverse();
            }
            internal void Append(bool me,string text)
            {
                bool follow = me || Limit-scroll<4;
                if(lines.Count>=160){
                    float delta=lines[19].Bubble.Bottom+5;
                    lines.RemoveRange(0,20);
                    foreach(var entry in lines)entry.Bubble.Y-=delta;
                    end-=delta;scroll=Math.Max(0,scroll-delta);
                }
                SizeF size;
                // Measure in unscaled logical pixels. Receiving a message before
                // Show() must not create a window or move keyboard focus.
                using (var g=Graphics.FromHwnd(IntPtr.Zero)) {
                    g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    size=g.MeasureString(text,body,263);
                }
                float width=(float)Math.Ceiling(size.Width)+26;
                var bubble=new RectangleF(me?ViewWidth-13-width:52,end+10,width,(float)Math.Ceiling(size.Height)+18);
                lines.Add(new ChatLine{Text=text,Me=me,Bubble=bubble});
                end=bubble.Bottom+5;
                if (follow) scroll=me?Limit:Math.Min(Limit,bubble.Y-10);
                Invalidate();
            }
            void ScrollTo(float pos) { scroll=Math.Min(Limit,Math.Max(0,pos)); Invalidate(); }
            internal void ScrollPage(int direction) { ScrollTo(scroll+direction*(ViewHeight-24)); }
            protected override void OnMouseWheel(MouseEventArgs e)
            {
                ScrollTo(scroll-e.Delta*.45f);
                base.OnMouseWheel(e);
            }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button!=MouseButtons.Left || Limit<=0 || e.X/chat.zoom<ViewWidth-12) return;
                float y=e.Y/chat.zoom;
                if (y<ThumbTop || y>ThumbTop+Thumb) ScrollPage(y<ThumbTop?-1:1);
                else { grip=y-ThumbTop; Capture=true; }
            }
            protected override void OnMouseCaptureChanged(EventArgs e)
            {
                if (!Capture) grip=null;
                base.OnMouseCaptureChanged(e);
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (grip.HasValue && Limit>0)
                    ScrollTo((e.Y/chat.zoom-grip.Value)*Limit/(ViewHeight-Thumb));
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;
                chat.Prepare(g);
                if (lines.Count==0) { Welcome(g); return; }
                foreach (var line in lines) {
                    var r=line.Bubble;
                    r.Y-=scroll;
                    if (r.Bottom<0) continue;
                    if (r.Top>ViewHeight) break;
                    if (!line.Me) chat.Avatar(g,11,r.Y+2,32);
                    Box(g,r.X,r.Y,r.Width,r.Height,14,line.Me?Mint:Color.White,line.Me?Mint:Line);
                    using (var ink=new SolidBrush(line.Me?Color.White:Ink))
                        g.DrawString(line.Text,body,ink,new RectangleF(r.X+12,r.Y+9,r.Width-24,r.Height-12));
                }
                if (Limit>0) Box(g,ViewWidth-5,ThumbTop,4,Thumb,2,C(0xCEBBAA));
            }
            static void Spark(Graphics g,int x,int y,float scale,Color color)
            {
                var saved=g.Save();
                g.TranslateTransform(x,y);
                g.ScaleTransform(scale,scale);
                using (var p=new GraphicsPath())
                using (var b=new SolidBrush(color)) {
                    for (int i=0;i<4;i++) {
                        p.AddBezier(0,-13,2,-4,4,-2,11,0);
                        using (var rotate=new Matrix()) { rotate.Rotate(90); p.Transform(rotate); }
                    }
                    g.FillPath(b,p);
                }
                g.Restore(saved);
            }
            void Welcome(Graphics g)
            {
                Box(g,129,33,128,128,64,C(0xFFF0BD));
                Box(g,135,39,116,116,58,Paper);
                chat.Avatar(g,139,43,108);
                Spark(g,121,71,1,Yellow);
                Spark(g,262,122,.8f,C(0x62BCA3));
                Spark(g,249,52,.55f,C(0xFABA43));
                Box(g,112,113,6,6,3,C(0x77C3AF));
                Box(g,273,88,7,7,4,Yellow);
                Caption(g,"嗨，我是"+chat.partner+"！",10,184,21,Ink,true,true,ViewWidth-20);
                using(var font=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel))
                using(var brush=new SolidBrush(Soft))
                using(var fmt=new StringFormat{Alignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.LineLimit})
                    g.DrawString(chat.welcome,font,brush,new RectangleF(21,207,ViewWidth-42,53),fmt);
            }
        }
    }
}
