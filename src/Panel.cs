using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Tuanli
{
    internal sealed class PanelState
    {
        public bool Visible, Sleeping, Sync, Sound, Top, AutoStart, Playing;
        public int Theme=1, Volume=60;
        public Companion Friend;
        public Bitmap Picture {get;set;}
        public Bitmap[] Pictures {get;set;}
        internal PosePack Costume {get;set;}
        internal Func<string> ActiveName {get;set;}
        public bool Roam {get;set;}
        public bool Dark {get;set;}
        public int Scale = 100, SleepMinutes = 2;
    }

    // Real buttons keep normal Windows keyboard navigation and accessible names.
    internal sealed class PetPanel : Form
    {
        const int W = 344, FriendRow = 58;
        readonly int H, chatHeight;
        static readonly string[] Names={"团栗","蜜糖蜂","海盐鲸","伙伴一","伙伴二"};
        readonly CatArt artwork = new CatArt();
        static readonly int[] Delays = { 1, 2, 5, 10, 0 };
        readonly Color Paper = C(0xFFFBF4), Ink = C(0x502D2B), Muted = C(0x866853),
            Line = C(0xEEDFCF), Mint = C(0x368D85), Hover = C(0xFFF0DA), Pressed = C(0xFFE1BB);
        readonly PanelState state;
        readonly Action<string, int> perform;
        float zoom = 1;

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } // CS_DROPSHADOW
        }

        public PetPanel(PanelState state, Action<string, int> perform)
        {
            this.state = state;
            chatHeight=46;
            H=532+FriendRow+chatHeight;
            if(state.Dark){
                Paper=C(0x24252F);Ink=C(0xFFF4E4);Muted=C(0xE3D6C5);Line=C(0x474958);
                Hover=C(0x393B46);Pressed=C(0x474958);
            }
            this.perform = perform;
            Text = "团栗";
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Paper;
            ClientSize = new Size(W, H);

            MainAction(0, "feed", "投喂", 1, 0xFFB05F, 0x693819);
            MainAction(1, state.Sleeping ? "wake" : "nap", state.Sleeping ? "叫醒" : "睡觉",
                state.Sleeping ? 0 : 1, 0xEEEAFB, 0x625289);
            MainAction(2, state.Visible ? "hide" : "show", state.Visible ? "隐藏" : "显示",
                state.Visible ? 0 : 1, 0xDFF1E8, 0x256D60);
            Stepper(227, "scale", -1);
            Stepper(227, "scale", 1);
            Stepper(269, "minutes", -1);
            Stepper(269, "minutes", 1);
            Switch(319, "sync", "键鼠同步", () => state.Sync, v => state.Sync = v);
            Switch(357, "sound", "互动音效", () => state.Sound, v => state.Sound = v);
            Switch(395, "top", "桌宠置顶", () => state.Top, v => state.Top = v);
            Switch(433, "auto", "开机启动", () => state.AutoStart, v => state.AutoStart = v);
            Footer(14, 138, "home", "回到屏幕角落", Muted);
            Footer(226, 104, "quit", "退出团栗", state.Dark?C(0xFFABA0):C(0xA95042));
            AddButton(302, 10, 30, 30, "关闭面板", Close,
                (g, hot, down) => {
                    if (hot) Box(g, 1, 1, 28, 28, 14, down ? Pressed : Hover);
                    Glyph(g, "close", 5, 5, hot ? Ink : Muted);
                });
            MainAction(3,"play",state.Playing?"收球":"玩球",state.Playing?0:1,0xFFE0DC,0x993F53);
            Wardrobe(0,"原味");Wardrobe(1,"小雏菊");Wardrobe(2,"草莓糖");Wardrobe(3,"月光蓝");
            for(int i=1;i<=5;i++)Volume(i);
            AddButton(275,357,57,38,"切换音效",delegate{
                state.Sound=!state.Sound;
                perform("sound",state.Sound?1:0);Invalidate(true);
            },(g,hot,down)=>{
                Box(g,11,9,38,21,10.5f,state.Sound?Mint:C(0xD5C8BA));
                Box(g,state.Sound?30.5f:13.5f,11.5f,16,16,8,Color.White);
            });
            int count=3;
            for(int i=3;i<Names.Length;i++)if(PictureAt(i)!=null)count++;
            int slot=0;
            for(int i=0;i<Names.Length;i++){
                Bitmap picture=PictureAt(i);
                if(i>=3&&picture==null)continue;
                if((int)state.Friend==i)state.Picture=picture;
                FriendButton(i,picture,slot++,count);
            }
            AddButton(209,10,87,31,"管理中心",()=>Commit("center",0),(g,hot,down)=>{
                Box(g,0,0,87,31,12,hot?C(0x246F65):C(0x307F74));
                Label(g,"管理中心",43,15,14,Color.White,true,true);
            });
            string roam=state.Roam?"停下":"漫游";
            AddButton(153,486+chatHeight,72,36,roam,()=>Commit("roam",0),(g,hot,down)=>{
                Color ink=state.Dark?C(0x8CE3CC):C(0x267569);
                Box(g,0,1,72,34,11,down?Pressed:hot?Hover:state.Dark?C(0x2B4646):C(0xDFF1E8));
                Glyph(g,state.Roam?"pause":"roam",8,8,ink);
                Label(g,roam,33,18,14,ink,true);
            });
            AddButton(177,482,149,41,"和"+ActiveTitle()+"聊聊",()=>Commit("chat",0),(g,hot,down)=>{
                Box(g,0,0,149,41,13,down?C(0x165B54):hot?C(0x216F67):C(0x277F72));
                Box(g,11,9,30,23,8,C(0xFFE297));
                Label(g,"AI",26,20,13,C(0x68420F),true,true);
                string title=ActiveTitle();
                Label(g,"和"+title+"聊聊",92,20,title.Length>3?13:15,Color.White,true,true);
            });
            int poseWidth=149;
            AddButton(18,482,poseWidth,41,"形象与动作",()=>Commit("poses",0),(g,hot,down)=>{
                Box(g,0,0,poseWidth,41,13,down?C(0xF6C3C9):hot?C(0xF9D7D5):C(0xFBE2E1));
                float x=poseWidth/2f;
                using(var b=new SolidBrush(C(0xA24F6B))){
                    g.FillEllipse(b,x-52,15,13,13);
                    g.FillEllipse(b,x-52,9,4,10);g.FillEllipse(b,x-43,9,4,10);
                }
                Label(g,"形象与动作",x+11,20,15,C(0x893D58),true,true);
            });
            foreach(Control c in Controls)c.TabIndex=c.Top*W+c.Left;
        }

        string ActiveTitle(){
            string title=state.ActiveName!=null?state.ActiveName():state.Costume!=null?state.Costume.Name:FriendName((int)state.Friend,state.Picture);
            var words=new System.Globalization.StringInfo(title);
            return words.LengthInTextElements<=4?title:words.SubstringByTextElements(0,3)+"…";
        }
        Bitmap PictureAt(int index){
            if(index<3)return null;
            if(state.Pictures!=null&&index<state.Pictures.Length)return state.Pictures[index];
            return index==(int)state.Friend?state.Picture:null;
        }
        static string FriendName(int index,Bitmap picture){
            if(picture!=null&&picture.Tag is IBobPortrait)return "鲍勃";
            if(picture!=null&&object.Equals(picture.Tag,"square"))return "海绵宝宝";
            return Names[index];
        }
        void Portrait(Graphics g,int index,Bitmap picture,float x,float y,float size){
            if(index<3)artwork.Profile(g,(Companion)index,state.Theme,x,y,size);
            else if(picture!=null){
                float k=size/Math.Max(picture.Width,picture.Height);
                var saved=g.Save();
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(picture,x-picture.Width*k/2,y-picture.Height*k/2,picture.Width*k,picture.Height*k);
                g.Restore(saved);
            }
        }
        void FriendButton(int index,Bitmap picture,int slot,int count){
            string name=FriendName(index,picture);
            int step=count==5?63:count==4?79:105;
            int w=count==5?56:count==4?71:98;
            AddButton(18+slot*step,149,w,48,name,delegate{
                state.Friend=(Companion)index;
                state.Costume=null;
                state.Picture=picture;
                perform("friend",index);Invalidate(true);
            },(g,hot,down)=>{
                bool selected=state.Costume==null&&(int)state.Friend==index;
                Color tint=index==4?C(0xEAE5FF):index==3?C(0xDDF3E9):index==2?C(0xDDF2FB):index==1?C(0xFFF0B8):C(0xFFE6CC);
                Color ink=index==4?C(0x625292):index==3?C(0x217663):index==2?C(0x266B94):index==1?C(0x946009):C(0xA04F23);
                Box(g,1,1,w-2,46,13,selected||hot?tint:state.Dark?Hover:C(0xF8F1E7));
                if(selected)using(var pen=new Pen(ink,1.6f))
                    using(var r=Round(1,1,w-2,46,13))g.DrawPath(pen,r);
                bool compact=count>3;
                Portrait(g,index,picture,compact?w/2f:25,compact?16:24,compact?(hot?28:25):(hot?46:42));
                Label(g,name,compact?w/2f:69,compact?37:24,compact?12:13,selected||hot?ink:state.Dark?Muted:C(0x765844),selected,true);
            },true);
        }

        protected override void Dispose(bool disposing){
            if(disposing)artwork.Dispose();
            base.Dispose(disposing);
        }

        void Wardrobe(int index,string title){
            AddButton(18+index*79,149,71,64,title,delegate{
                state.Theme=index;
                perform("theme",index);
                Invalidate(true);
            }, (g,hot,down)=>{
                bool chosen=state.Theme==index;
                Color tint=index==2?C(0xFFE4E6):index==3?C(0xE9EAFF):index==1?C(0xDDF3E9):C(0xFFE6C6);
                Color outline=index==2?C(0xC34A69):index==3?C(0x6465B2):index==1?C(0x21816E):C(0xB26023);
                Box(g,1,1,69,62,13,chosen||hot?tint:state.Dark?Hover:C(0xF8F1E7));
                if(chosen)using(var line=new Pen(outline,1.6f))
                    using(var shape=Round(1,1,69,62,13))g.DrawPath(line,shape);
                artwork.Badge(g,index,35,22,hot?36:32);
                Label(g,title,35.5f,48,13,chosen||hot?outline:state.Dark?Muted:C(0x765844),chosen,true);
            });
        }

        void Volume(int step){
            AddButton(153+step*17,358,17,36,"音量 "+step*20+"%",delegate{
                state.Volume=step*20;
                state.Sound=true;
                perform("volume",state.Volume);Invalidate(true);
            },(g,hot,down)=>{
                int height=4+3*step;
                Box(g,2,28-height,12,height,3,hot?C(0xF2A258):
                    state.Sound&&state.Volume>=step*20?Mint:C(0xE2D5C7));
            });
        }

        public void Popup(Point screenLocation)
        {
            Rectangle area = Screen.FromPoint(screenLocation).WorkingArea;
            float dpi = Native.Scale(screenLocation);
            // Leave room for the shadow even on a small high-DPI laptop screen.
            zoom = Math.Min(dpi, Math.Min((area.Width - 18f) / W, (area.Height - 18f) / H));
            int w = Pixel(W), h = Pixel(H);
            int x = screenLocation.X + w + 16 <= area.Right ? screenLocation.X + 6 : screenLocation.X - w - 6;
            int y = Math.Min(screenLocation.Y, area.Bottom - h - 9);
            Bounds = new Rectangle(Math.Max(area.Left + 9, x), Math.Max(area.Top + 9, y), w, h);
            foreach (Control control in Controls) {
                var b = (Item)control;
                var rect = b.Logical;
                b.Bounds = Rectangle.FromLTRB(Pixel(rect.Left), Pixel(rect.Top), Pixel(rect.Right), Pixel(rect.Bottom));
            }
            using (var shape = Round(0, 0, w, h, 19 * zoom)) Region = new Region(shape);
            Show();
            if (!IsDisposed) Activate();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (Visible && !Disposing && !IsDisposed) Close();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        int Pixel(float size) { return (int)Math.Round(size * zoom); }

        void Commit(string action, int value)
        {
            Close();
            perform(action, value);
        }

        sealed class Item : Button
        {
            internal Rectangle Logical;
            internal Action<Graphics, bool, bool> Draw;
            protected override void OnPaint(PaintEventArgs e)
            {
                var panel = (PetPanel)Parent;
                var g = e.Graphics;
                g.Clear(panel.BackColor);
                panel.Prepare(g);
                bool hot = ClientRectangle.Contains(PointToClient(MousePosition));
                Draw(g, hot, hot && Capture);
                if (Focused && ShowFocusCues)
                    using (var r = Round(1, 1, Logical.Width - 2, Logical.Height - 2, 9))
                    using (var pen = new Pen(panel.Ink) { DashStyle = DashStyle.Dot }) g.DrawPath(pen, r);
            }
        }

        void AddButton(int x, int y, int w, int h, string label, Action click, Action<Graphics,bool,bool> draw, bool friendRow=false)
        {
            if(!friendRow&&y>=149)y+=FriendRow;
            var rect = new Rectangle(x, y, w, h);
            var b = new Item {
                AccessibleName = label, Logical = rect, Bounds = rect, TabIndex = Controls.Count,
                Draw = draw, Cursor = Cursors.Hand, FlatStyle = FlatStyle.Flat
            };
            b.Click += (sender, args) => click();
            Controls.Add(b);
        }

        void MainAction(int index, string symbol, string label, int value, int bg, int fg)
        {
            string key = index == 0 ? "feed" : index == 1 ? "nap" : index==3?"play":"visible";
            int slot=index==3?1:index==0?0:index+1;
            AddButton(18 + slot * 79, 76, 71, 62, label, () => Commit(key, value),
                (g, hot, down) => {
                    Box(g, 0, 0, 71, 62, 14, C(bg));
                    if (hot) Box(g, 0, 0, 71, 62, 14, Color.FromArgb(down ? 34 : 16, Ink));
                    string icon=symbol;
                    if(symbol=="feed"&&state.Friend==Companion.Bee)icon="honey";
                    if(symbol=="feed"&&state.Picture!=null&&state.Picture.Tag is IBobPortrait)icon="banana";
                    Glyph(g,icon,25,10,C(fg));
                    Label(g, label, 35.5f, 44, 14, C(fg), true,true);
                });
        }

        void Stepper(int y, string key, int dir)
        {
            bool size = key == "scale", left = dir < 0;
            string name = size ? (left ? "缩小" : "放大") : (left ? "上一档入睡时间" : "下一档入睡时间");
            Func<bool> disabled = () => size && (left ? state.Scale <= 75 : state.Scale >= 175);
            AddButton(left ? 192 : 292, y, 34, 34, name, () => {
                if (disabled()) return;
                if (size) state.Scale += dir * 25;
                else {
                    int slot = Array.IndexOf(Delays, state.SleepMinutes);
                    state.SleepMinutes = Delays[(slot + dir + Delays.Length) % Delays.Length];
                }
                perform(key, size ? state.Scale : state.SleepMinutes);
                Invalidate(true);
            }, (g, hot, down) => {
                bool limit = disabled();
                Box(g, 1, 1, 32, 32, 10, hot && !limit ? (down ? Pressed : Hover) : state.Dark?C(0x393B46):C(0xF7EFE4));
                Glyph(g, size ? (left ? "minus" : "plus") : (left ? "prev" : "next"),
                    7, 7, limit ? C(0xCDBAAA) : Ink);
            });
        }

        void Switch(int y, string key, string label, Func<bool> get, Action<bool> set)
        {
            AddButton(12, y, key=="sound"?150:320, 38, label, () => {
                set(!get());
                perform(key, get() ? 1 : 0);
                Invalidate(true);
            }, (g, hot, down) => {
                bool on = get();
                if (hot) Box(g, 0, 0, key=="sound"?150:320, 38, 11, down ? Pressed : Hover);
                Glyph(g, key, 12, 9, Muted);
                Label(g, label, 43, 19, 15, Ink);
                if(key=="sound")return;
                Box(g, 274, 9, 38, 21, 10.5f, on ? Mint : C(0xD5C8BA));
                Box(g, on ? 293.5f : 276.5f, 11.5f, 16, 16, 8, Color.White);
            });
        }

        void Footer(int x, int w, string key, string label, Color ink)
        {
            AddButton(x, 486+chatHeight, w, 36, label, () => Commit(key, 1), (g, hot, down) => {
                if (hot) Box(g, 0, 0, w, 36, 10, down ? Pressed : Hover);
                Glyph(g, key, 10, 8, ink);
                Label(g, label, 38, 18, 14, ink);
            });
        }

        void Prepare(Graphics g)
        {
            g.ScaleTransform(zoom, zoom);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Paper);
            Prepare(g);
            using (var path = Round(.7f, .7f, W - 1.4f, H - 1.4f, 18.5f))
            using (var p = new Pen(C(0xDFCBB8), 1.4f)) g.DrawPath(p, path);
            Box(g, 18, 14, 49, 49, 24.5f, C(0xFFE9CC));
            if(state.Costume!=null)Portrait(g,3,state.Costume.Preview,42,38,48);
            else Portrait(g,(int)state.Friend,state.Picture,42,38,state.Picture!=null?42:47);
            bool bob=state.Picture!=null&&state.Picture.Tag is IBobPortrait;
            bool square=state.Picture!=null&&object.Equals(state.Picture.Tag,"square");
            string name=ActiveTitle();
            int fontSize=square||name.Length>=4?15:18;
            Label(g,name,73,27,fontSize,Ink,true);
            int status=83+name.Length*fontSize;
            Box(g, status, 26, 7, 7, 3.5f, !state.Visible ? Muted : state.Sleeping ? C(0x8A79B8) : Mint);
            Label(g, !state.Visible ? "已隐藏" : state.Sleeping ? "打盹中" : state.Playing?"玩球中":state.Roam?"漫游中":"陪伴中", status+13, 29, 13, Muted);
            string hint=bob?"摸头会欢呼  ·  点手击掌  ·  投喂香蕉":
                square?"滑动摸头  ·  点手击掌  ·  轻点脸颊":
                state.Picture!=null?"滑动摸头  ·  点手击掌  ·  轻点身体":
                state.Friend==Companion.Bee?"滑动摸头  ·  点手击掌  ·  轻碰翅膀":
                state.Friend==Companion.Whale?"滑动摸头  ·  点鳍击掌  ·  轻碰尾鳍":"滑动摸头  ·  点爪击掌  ·  轻碰尾巴";
            if(state.Costume!=null)hint="自定义形象  ·  "+state.Costume.Count+" 帧  ·  点击下方切换姿势";
            Label(g,state.Playing?"拖住球再松手，试试抛接球":hint,74,53,13,Muted);
            var settingsLayer=g.Save();
            g.TranslateTransform(0,84+FriendRow);
            Glyph(g, "scale", 24, 150, Muted);
            Label(g, "桌宠大小", 55, 160, 15, Ink);
            Label(g, state.Scale + "%", 259, 160, 14, Ink, true, true);
            Glyph(g, "minutes", 24, 192, Muted);
            Label(g, "空闲入睡", 55, 202, 15, Ink);
            Label(g, state.SleepMinutes == 0 ? "从不" : state.SleepMinutes + " 分钟", 259, 202, 13, Ink, true, true);
            using (var p = new Pen(Line)) {
                g.DrawLine(p, 23, 227, 321, 227);
                g.DrawLine(p, 23, 395, 321, 395);
            }
            g.Restore(settingsLayer);
        }

        static Color C(int rgb) { return Color.FromArgb(unchecked((int)0xFF000000) | rgb); }
        static GraphicsPath Round(float x, float y, float w, float h, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
        static void Box(Graphics g, float x, float y, float w, float h, float r, Color c)
        {
            using (var b = new SolidBrush(c))
            using (var path = Round(x, y, w, h, r)) g.FillPath(b, path);
        }
        static void Label(Graphics g, string text, float x, float y, int size, Color ink, bool bold = false, bool center = false)
        {
            using (var font = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(ink))
            using (var sf = new StringFormat(StringFormat.GenericTypographic) {
                Alignment = center ? StringAlignment.Center : StringAlignment.Near,
                LineAlignment = StringAlignment.Center
            }) g.DrawString(text, font, brush, x, y, sf);
        }

        // Line icons on a 20-unit grid, independent of emoji and installed symbol fonts.
        static void Glyph(Graphics g, string name, float x, float y, Color ink)
        {
            var saved = g.Save();
            g.TranslateTransform(x, y);
            using (var p = new Pen(ink, 1.7f) {
                LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round
            }) {
                switch (name) {
                    case "banana":
                        g.DrawBezier(p,2,15,8,23,21,14,16,4);
                        g.DrawBezier(p,2,15,10,16,15,10,14,5);
                        g.DrawLines(p,new[]{new Point(14,5),new Point(12,2),new Point(15,1),new Point(16,4)});
                        break;
                    case "roam":
                        g.DrawEllipse(p,2,6,6,8);
                        g.DrawEllipse(p,12,1,6,8);
                        g.DrawLine(p,4,17,6,17);
                        g.DrawLine(p,14,12,16,12);
                        break;
                    case "pause":
                        Box(g,4,3,4,14,2,ink);
                        Box(g,12,3,4,14,2,ink);
                        break;
                    case "honey":
                        using(var jar=Round(2,6,16,13,4))g.DrawPath(p,jar);
                        using(var lid=Round(1,2,18,4,2))g.DrawPath(p,lid);
                        g.DrawBezier(p,3,10,12,7,9,17,17,12);break;
                    case "play":
                        g.DrawEllipse(p,2,1,16,16);
                        g.DrawBezier(p,2,9,7,8,10,6,12,1);
                        g.DrawBezier(p,4,13,9,12,14,8,16,4);
                        g.DrawBezier(p,10,10,14,12,13,20,20,18);
                        break;
                    case "feed":
                        g.DrawBezier(p, 5, 10, 9, 2, 16, 4, 20, 10);
                        g.DrawBezier(p, 5, 10, 9, 18, 16, 16, 20, 10);
                        g.DrawPolygon(p, new[] { new Point(5,10), new Point(0,6), new Point(0,14) });
                        g.DrawArc(p, 11, 3, 10, 14, 145, 70);
                        Box(g, 14.5f, 8, 2.5f, 2.5f, 1.25f, ink);
                        break;
                    case "nap":
                        g.DrawArc(p, 2, 2, 16, 16, 12, 248);
                        g.DrawBezier(p, 8.6f, 2, 7, 9, 11, 13, 18, 11.7f);
                        g.DrawLine(p, 15, 1, 15, 6); g.DrawLine(p, 12.5f, 3.5f, 17.5f, 3.5f);
                        break;
                    case "wake":
                        g.DrawEllipse(p, 5.5f, 5.5f, 9, 9);
                        g.TranslateTransform(10, 10);
                        for (int i = 0; i < 8; i++) { g.DrawLine(p, 0, 7, 0, 9); g.RotateTransform(45); }
                        break;
                    case "show": case "hide":
                        g.DrawBezier(p, 1, 10, 5, 2, 15, 2, 19, 10);
                        g.DrawBezier(p, 1, 10, 5, 18, 15, 18, 19, 10);
                        if (name == "hide") g.DrawLine(p, 3, 17, 17, 3);
                        else g.DrawEllipse(p, 7, 7, 6, 6);
                        break;
                    case "sync":
                        using (var r = Round(1, 4, 18, 12, 2)) g.DrawPath(p, r);
                        for (int c = 4; c <= 16; c += 3) g.DrawLine(p, c, 8, c + .1f, 8);
                        g.DrawLine(p, 6, 12, 14, 12);
                        break;
                    case "sound":
                        g.DrawPolygon(p, new[] { new Point(2,7), new Point(5,7), new Point(10,3),
                            new Point(10,17), new Point(5,13), new Point(2,13) });
                        g.DrawArc(p, 6, 6, 8, 8, -35, 70);
                        g.DrawArc(p, 2, 2, 16, 16, -40, 80);
                        break;
                    case "top":
                        g.TranslateTransform(10, 10); g.RotateTransform(32);
                        g.DrawPolygon(p, new[] { new Point(-4,-8), new Point(4,-8), new Point(3,-2),
                            new Point(6,2), new Point(-6,2), new Point(-3,-2) });
                        g.DrawLine(p, 0, 2, 0, 9);
                        break;
                    case "auto":
                        g.DrawArc(p, 2.5f, 2.5f, 15, 15, -57, 294); g.DrawLine(p, 10, 1, 10, 9);
                        break;
                    case "home":
                        g.DrawLines(p, new[] { new Point(2,9), new Point(10,2), new Point(18,9) });
                        g.DrawLines(p, new[] { new Point(4,8), new Point(4,17), new Point(16,17), new Point(16,8) });
                        g.DrawLine(p, 10, 17, 10, 13);
                        break;
                    case "quit":
                        g.DrawLines(p, new[] { new Point(10,3), new Point(3,3), new Point(3,17), new Point(10,17) });
                        g.DrawLine(p, 8, 10, 18, 10);
                        g.DrawLines(p, new[] { new Point(14,6), new Point(18,10), new Point(14,14) });
                        break;
                    case "scale":
                        g.DrawLines(p, new[] { new Point(3,11), new Point(3,17), new Point(9,17) });
                        g.DrawLines(p, new[] { new Point(11,3), new Point(17,3), new Point(17,9) });
                        g.DrawLine(p, 4, 16, 16, 4);
                        break;
                    case "minutes":
                        g.DrawEllipse(p, 2, 2, 16, 16);
                        g.DrawLines(p, new[] { new Point(10,5), new Point(10,10), new Point(13,12) });
                        break;
                    case "minus": case "plus":
                        g.DrawLine(p, 5, 10, 15, 10);
                        if (name == "plus") g.DrawLine(p, 10, 5, 10, 15);
                        break;
                    case "prev": case "next":
                        int d = name == "prev" ? 1 : -1;
                        g.DrawLines(p, new[] { new Point(10 + d * 2,5), new Point(10 - d * 3,10), new Point(10 + d * 2,15) });
                        break;
                    case "close":
                        g.DrawLine(p, 5, 5, 15, 15); g.DrawLine(p, 15, 5, 5, 15);
                        break;
                }
            }
            g.Restore(saved);
        }
    }
}
