using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Tuanli
{
    internal sealed class PanelState
    {
        public bool Visible, Sleeping, Sync, Sound, Top, AutoStart;
        public int Scale = 100, SleepMinutes = 2;
    }

    // Real buttons keep normal Windows keyboard navigation and accessible names.
    internal sealed class PetPanel : Form
    {
        const int W = 344, H = 448;
        static readonly int[] Delays = { 1, 2, 5, 10, 0 };
        static readonly Color Paper = C(0xFFFBF4), Ink = C(0x502D2B), Muted = C(0x866853),
            Line = C(0xEEDFCF), Mint = C(0x368D85), Hover = C(0xFFF0DA), Pressed = C(0xFFE1BB);
        readonly PanelState state;
        readonly Icon avatar;
        readonly Action<string, int> perform;
        float zoom = 1;

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } // CS_DROPSHADOW
        }

        public PetPanel(PanelState state, Icon icon, Action<string, int> perform)
        {
            this.state = state;
            this.avatar = icon;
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
            Stepper(143, "scale", -1);
            Stepper(143, "scale", 1);
            Stepper(185, "minutes", -1);
            Stepper(185, "minutes", 1);
            Switch(235, "sync", "键鼠同步", () => state.Sync, v => state.Sync = v);
            Switch(273, "sound", "互动音效", () => state.Sound, v => state.Sound = v);
            Switch(311, "top", "桌宠置顶", () => state.Top, v => state.Top = v);
            Switch(349, "auto", "开机启动", () => state.AutoStart, v => state.AutoStart = v);
            Footer(14, 138, "home", "回到屏幕角落", Muted);
            Footer(226, 104, "quit", "退出团栗", C(0xA95042));
            AddButton(302, 10, 30, 30, "关闭面板", Close,
                (g, hot, down) => {
                    if (hot) Box(g, 1, 1, 28, 28, 14, down ? Pressed : Hover);
                    Glyph(g, "close", 5, 5, hot ? Ink : Muted);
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
                    using (var pen = new Pen(Ink) { DashStyle = DashStyle.Dot }) g.DrawPath(pen, r);
            }
        }

        void AddButton(int x, int y, int w, int h, string label, Action click, Action<Graphics,bool,bool> draw)
        {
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
            string key = index == 0 ? "feed" : index == 1 ? "nap" : "visible";
            AddButton(18 + index * 106, 77, 96, 50, label, () => Commit(key, value),
                (g, hot, down) => {
                    Box(g, 0, 0, 96, 50, 14, C(bg));
                    if (hot) Box(g, 0, 0, 96, 50, 14, Color.FromArgb(down ? 34 : 16, Ink));
                    Glyph(g, symbol, 16, 15, C(fg));
                    Label(g, label, 43, 25, 15, C(fg), true);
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
                Box(g, 1, 1, 32, 32, 10, hot && !limit ? (down ? Pressed : Hover) : C(0xF7EFE4));
                Glyph(g, size ? (left ? "minus" : "plus") : (left ? "prev" : "next"),
                    7, 7, limit ? C(0xCDBAAA) : Ink);
            });
        }

        void Switch(int y, string key, string label, Func<bool> get, Action<bool> set)
        {
            AddButton(12, y, 320, 38, label, () => {
                set(!get());
                perform(key, get() ? 1 : 0);
                Invalidate(true);
            }, (g, hot, down) => {
                bool on = get();
                if (hot) Box(g, 0, 0, 320, 38, 11, down ? Pressed : Hover);
                Glyph(g, key, 12, 9, Muted);
                Label(g, label, 43, 19, 15, Ink);
                Box(g, 274, 9, 38, 21, 10.5f, on ? Mint : C(0xD5C8BA));
                Box(g, on ? 293.5f : 276.5f, 11.5f, 16, 16, 8, Color.White);
            });
        }

        void Footer(int x, int w, string key, string label, Color ink)
        {
            AddButton(x, 402, w, 36, label, () => Commit(key, 1), (g, hot, down) => {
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
            if (avatar != null) {
                // DrawIcon uses device pixels on .NET Framework, ignoring world scaling.
                var saved = g.Save();
                g.ResetTransform();
                using (var pic = new Icon(avatar, Pixel(40), Pixel(40)))
                    g.DrawIcon(pic, new Rectangle(Pixel(22), Pixel(18), Pixel(40), Pixel(40)));
                g.Restore(saved);
            }
            Label(g, "团栗", 78, 27, 21, Ink, true);
            Box(g, 133, 26, 7, 7, 3.5f, !state.Visible ? Muted : state.Sleeping ? C(0x8A79B8) : Mint);
            Label(g, !state.Visible ? "已隐藏" : state.Sleeping ? "打盹中" : "陪伴中", 146, 29, 13, Muted);
            Label(g, "来回滑动摸头  ·  轻点戳戳  ·  按住拖动", 78, 53, 13, Muted);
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
