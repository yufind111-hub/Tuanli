using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Tuanli {
    // All hit regions are laid out in the same logical units as their artwork.
    internal sealed class Studio : Form {
        internal const int W=868,H=608;
        readonly Settings cfg;
        readonly Brain actor;
        readonly Action<string,int> send;
        readonly CatArt art=new CatArt();
        readonly Timer timer=new Timer();
        readonly List<Hit> hits=new List<Hit>();
        class Hit {public Rectangle Rect; public string Label; public Action Run;}
        Life book{get{return cfg.Book;}}
        bool dark{get{return book.Dark;}}
        Color paper{get{return C(dark?0x20232C:0xFBF7EF);}}
        Color tile{get{return C(dark?0x303441:0xFFFFFF);}}
        Color ink{get{return C(dark?0xFFF5E4:0x432E27);}}
        Color subtle{get{return C(dark?0xC4BFBC:0x836E60);}}
        Color soft{get{return C(dark?0x424654:0xF5EEE4);}}
        Color mint{get{return C(dark?0x7BDBC2:0x1F7968);}}
        Color green{get{return C(dark?0x365950:0xDCF3E8);}}
        Color rule{get{return C(dark?0x454A58:0xECDFCE);}}
        static Color C(int n){return Color.FromArgb(unchecked((int)0xFF000000)|n);}
        static readonly Color ActionColor=C(0x227C69);
        int tab,focus=-1,hover=-1,history;
        bool bag,drag,picking;
        int month,day;
        Point grip;
        float scale;
        Graphics g;
        string note;
        DateTime until;
        public Studio(Settings settings,Brain active,Action<string,int> perform,Point near){
            cfg=settings;actor=active;send=perform;
            Text="团栗 · 管理中心";FormBorderStyle=FormBorderStyle.None;
            AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
            DoubleBuffered=true;KeyPreview=true;BackColor=paper;
            var area=Screen.FromPoint(near).WorkingArea;
            scale=Math.Min(Native.Scale(near),Math.Min((area.Width-22f)/W,(area.Height-22f)/H));
            ClientSize=new Size((int)(W*scale),(int)(H*scale));
            Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
            using(var path=Round(0,0,Width,Height,20*scale))Region=new Region(path);
            timer.Interval=66;timer.Tick+=delegate{if(WindowState!=FormWindowState.Minimized&&(tab==0||note!=null||DateTime.Now.Second!=second))Invalidate();};
            timer.Start();
        }
        int second;
        internal string CharacterName,CharacterTraits;
        string CurrentName {get{return CharacterData.Short(CharacterName??book.Name(book.Selected),4);}}
        protected override void Dispose(bool disposing){
            if(disposing){timer.Dispose();art.Dispose();}
            base.Dispose(disposing);
        }
        public void Toast(string message){note=message;until=DateTime.Now.AddSeconds(3.2);Invalidate();}
        internal void Page(int page){tab=page;picking=false;focus=hover=-1;Invalidate();}
        int Find(Point p){return hits.FindIndex(h=>h.Rect.Contains((int)(p.X/scale),(int)(p.Y/scale)));}
        protected override void OnMouseMove(MouseEventArgs e){
            if(drag){
                var a=Screen.FromPoint(Cursor.Position).WorkingArea;
                Location=new Point(Math.Max(a.Left,Math.Min(a.Right-Width,Cursor.Position.X-grip.X)),
                    Math.Max(a.Top,Math.Min(a.Bottom-Height,Cursor.Position.Y-grip.Y)));return;
            }
            int j=Find(e.Location);
            if(hover!=j){hover=j;Cursor=j>=0?Cursors.Hand:Cursors.Default;Invalidate();}
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
            pressed=Find(e.Location);
            if(pressed<0&&e.Y<scale*68){drag=true;Capture=true;grip=e.Location;}
        }
        int pressed=-1;
        protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)drag=false;base.OnMouseCaptureChanged(e);}
        protected override void OnMouseUp(MouseEventArgs e){
            drag=false;Capture=false;
            int i=Find(e.Location);
            if(i>=0&&i==pressed&&e.Button==MouseButtons.Left)InvokeHit(i);
            pressed=-1;
        }
        void InvokeHit(int i){
            if(i<0||i>=hits.Count)return;
            var a=hits[i].Run;hits.Clear();hover=-1;
            a();if(!IsDisposed)Refresh();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            if(key==Keys.Escape){if(picking)Page(3);else Close();return true;}
            if((key&Keys.KeyCode)==Keys.Tab&&hits.Count>0){
                focus=(focus+((key&Keys.Shift)!=0?-1:1)+hits.Count)%hits.Count;
                AccessibleName=hits[focus].Label;Invalidate();return true;
            }
            if(key==Keys.Enter||key==Keys.Space){InvokeHit(focus);return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        static GraphicsPath Round(float x,float y,float w,float h,float r){
            var p=new GraphicsPath();float d=Math.Min(Math.Min(w,h),2*r);
            p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
        }
        void Box(int x,int y,int w,int h,int r,Color fill,Color? edge=null,float width=1){
            if(w<=0||h<=0)return;
            using(var path=Round(x,y,w,h,r)){
                using(var brush=new SolidBrush(fill))g.FillPath(brush,path);
                if(edge.HasValue)using(var pen=new Pen(edge.Value,width))g.DrawPath(pen,path);
            }
        }
        void Dot(int x,int y,int r,Color color){Box(x-r,y-r,r*2,r*2,r,color);}
        void TextAt(string label,int x,int y,int size,Color color,bool bold=false,bool mid=false){
            using(var font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var b=new SolidBrush(color))
            using(var fmt=new StringFormat(StringFormat.GenericTypographic){Alignment=mid?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center})
                g.DrawString(label,font,b,x,y,fmt);
        }
        void Area(int x,int y,int w,int h,string label,Action run){
            if(hover==hits.Count||focus==hits.Count)
                Box(x+1,y+1,w-2,h-2,12,Color.FromArgb(18,mint),focus==hits.Count?mint:Color.FromArgb(100,mint),1.7f);
            hits.Add(new Hit{Rect=new Rectangle(x,y,w,h),Label=label,Run=run});
        }
        void Button(int x,int y,int w,int h,string label,Action run,bool main=false){
            Box(x,y,w,h,12,main?ActionColor:soft);
            TextAt(label,x+w/2,y+h/2,14,main?Color.White:ink,true,true);
            Area(x,y,w,h,label,run);
        }
        void Coin(int x,int y){
            Dot(x,y,10,C(0xCE7B24));Dot(x,y-1,9,C(0xFFCB56));Dot(x,y-1,6,C(0xED9A30));
            Box(x-1,y-5,3,8,1,C(0xFFF3A9));
        }
        protected override void OnPaint(PaintEventArgs e){
            g=e.Graphics;hits.Clear();second=DateTime.Now.Second;
            g.Clear(paper);g.ScaleTransform(scale,scale);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAlias;
            Box(1,1,W-2,H-2,20,paper,rule,2);
            art.Profile(g,Companion.Cat,1,44,36,50);
            TextAt("团栗",76,34,23,ink,true);
            string[] pages={"伙伴","装扮","成长","设置"};
            for(int i=0;i<4;i++){
                int slot=i,x=198+i*99;
                if(tab==i)Box(x,16,90,38,15,green);
                TextAt(pages[i],x+45,35,16,tab==i?mint:subtle,tab==i,true);
                Area(x,16,90,38,pages[i],()=>Page(slot));
            }
            Box(638,17,101,36,18,soft);Coin(658,36);TextAt(book.Coins.ToString(),678,35,15,ink,true);
            TextAt("−",784,34,21,subtle,false,true);Area(764,15,40,40,"最小化",()=>WindowState=FormWindowState.Minimized);
            TextAt("×",828,34,23,subtle,false,true);Area(808,15,40,40,"关闭",Close);
            Box(25,69,818,1,1,rule);
            if(tab==0)Home();else if(tab==1)Wardrobe();else if(tab==2)Growth();else Options();
            if(picking)BirthdayPicker();
            else if(note!=null&&DateTime.Now<until){
                Box(190,550,488,40,18,C(0x244D46));
                TextAt(note,434,570,14,Color.White,true,true);
            }else note=null;
        }
        void Meadow(){
            var state=g.Save();
            using(var path=Round(26,90,442,340,23)){
                g.SetClip(path,CombineMode.Intersect);
                bool night=actor.Hour>=19||actor.Hour<6;
                Color sky=C(night?0x34436C:book.Weather==1?0xAFC9D5:0xA7E3E3);
                using(var gradient=new LinearGradientBrush(new Point(0,89),new Point(0,431),sky,C(night?0x8375A5:0xFFF2C7)))
                    g.FillPath(gradient,path);
                Dot(395,155,49,Color.FromArgb(54,255,248,205));
                Dot(395,155,35,C(0xFFEEA7));
                if(night){Dot(381,145,30,C(0x47517A));for(int j=0;j<18;j++)Dot(48+j*83%380,107+j*47%138,1+j%2,C(0xFFF8C7));}
                else for(int i=0;i<3;i++){
                    int x=42+i*177,y=187+(i%2)*32;
                    var white=C(0xFFFDF0);Box(x,y,92,20,10,white);Dot(x+28,y,16,white);Dot(x+50,y-7,21,white);
                }
                using(var b=new SolidBrush(C(night?0x525C82:0x94CEAC)))g.FillEllipse(b,-139,273,536,313);
                using(var b=new SolidBrush(C(night?0x3B5267:0x72B99F)))g.FillEllipse(b,160,245,566,367);
                using(var b=new SolidBrush(C(night?0x334558:0xCEE4A2)))g.FillEllipse(b,-117,333,797,243);
                for(int i=0;i<20;i++){
                    int x=38+i*71%419,y=363+(i*41+i*i*7)%67;
                    Dot(x,y,3,C(0xFFF8CE));Dot(x+4,y-3,3,Color.White);Dot(x+5,y+2,2,C(0xFCA546));
                }
                Box(46,109,143,33,16,Color.FromArgb(222,255,253,240));
                TextAt((night?"晚安":"你好")+"，"+CurrentName,117,125,15,C(0x36534A),true,true);
                var pet=g.Save();g.TranslateTransform(71,116);
                art.Frame(g,352,300,actor,0,0);g.Restore(pet);
            }
            g.Restore(state);
        }
        void Meter(int y,string text,int n,Color color){
            TextAt(text,516,y,14,subtle,true);
            Box(579,y-5,190,10,5,soft);Box(579,y-5,190*n/100,10,5,color);
            TextAt(n.ToString(),801,y,14,ink,true,true);
        }
        void Home(){
            Meadow();
            int id=book.Selected;Care pet=book.Current;
            Box(486,90,356,340,22,tile,rule);
            TextAt(CurrentName,514,128,24,ink,true);
            Box(619,114,68,28,12,green);TextAt("Lv. "+pet.Level,653,128,14,mint,true,true);
            CheckIn(705,110);
            TextAt(CharacterData.Short(CharacterTraits??actor.Trait,10)+"   ·   "+pet.Wish,515,162,14,subtle);
            int progress=pet.Level==100?50:pet.Bond%50;
            TextAt("亲密度   "+progress+" / 50",515,198,14,ink,true);
            TextAt(pet.Stage,782,198,13,mint,true,true);
            Box(515,216,297,9,5,soft);Box(515,216,297*progress/50,9,5,C(0xE67A7D));
            Meter(254,"饱食",pet.Food,C(0xF4A447));Meter(290,"心情",pet.Joy,C(0xEC8596));Meter(326,"精力",pet.Power,C(0x51B59D));
            Button(514,362,92,44,"投喂",()=>send("feed",1),true);
            Button(618,362,92,44,actor.Playing?"收球":"玩球",()=>send("play",actor.Playing?0:1));
            Button(722,362,92,44,actor.Sleeping?"叫醒":"睡觉",()=>send("nap",actor.Sleeping?0:1));
            TextAt("我的伙伴",29,463,18,ink,true);
            TextAt("点击头像切换",130,464,13,subtle);
            Button(441,443,129,35,"人设与记忆",()=>send("character",0),true);
            Button(582,443,123,35,"聊一聊",()=>send("chat",0));
            Button(718,443,123,35,book.Group?"结束同屏":"一起登场",()=>send("group",0),book.Group);
            for(int i=0;i<5;i++){
                int x=27+166*i,j=i;
                bool exists=i<book.Count,chosen=id==i&&actor.Skin==null;
                Box(x,493,151,89,16,chosen?green:tile,chosen?mint:rule,chosen?2:1);
                if(i<3)art.Profile(g,(Companion)i,book.Outfit,x+37,536,62);
                else if(exists)Thumb(book.Pictures[i],x+38,535,58);
                if(exists){
                    TextAt(chosen?CurrentName:book.Name(i),x+74,524,15,ink,true);
                    TextAt(chosen?"陪伴中":"Lv. "+book.Pets[i].Level,x+74,550,13,mint);
                    Area(x,493,151,89,book.Name(i),()=>send("friend",j));
                }else{
                    TextAt("＋",x+75,520,23,subtle,false,true);
                    TextAt("导入形象",x+75,552,14,subtle,false,true);
                    Area(x,493,151,89,"导入形象",()=>send("import",book.Count));
                }
            }
        }
        void Thumb(Bitmap pic,int x,int y,int size){
            float k=size/(float)Math.Max(pic.Width,pic.Height);
            g.DrawImage(pic,x-pic.Width*k/2,y-pic.Height*k/2,pic.Width*k,pic.Height*k);
        }
        void CheckIn(int x,int y){
            DateTime today=DateTime.Today;
            if(String.CompareOrdinal(book.LastDate,Life.DateKey(today))>=0)
                TextAt("今日已签到",x+57,y+18,14,mint,true,true);
            else Button(x,y,115,36,"签到  +"+(25+Life.Bonus(book.ActiveStreak(today)+1)),()=>send("daily",0),true);
        }
        void Wardrobe(){
            TextAt(bag?"我的背包":"装扮商店",29,113,22,ink,true);
            TextAt("已收集 "+book.Items+" / "+Life.Styles.Length,157,115,14,subtle);
            Button(612,93,106,39,"全部装扮",()=>bag=false,!bag);
            Button(730,93,111,39,"我的背包",()=>bag=true,bag);
            int count=0;
            // Put both milestone gifts in the last column.
            foreach(int i in new[]{0,1,2,3,8,4,5,6,7,9}){
                if(bag&&!book.Has(i))continue;
                int x=27+165*(count%5),y=152+202*(count/5),j=i;count++;
                bool wearing=i==book.Outfit,owned=book.Has(i);
                Box(x,y,154,187,18,tile,wearing?mint:rule,wearing?2:1);
                Dot(x+77,y+56,42,wearing?green:soft);
                if(book.Selected<3)art.Profile(g,actor.Friend,i,x+77,y+56,95);
                else{Thumb(actor.Picture,x+77,y+55,78);art.Badge(g,i,x+106,y+33,35);}
                if(i>=8){
                    Box(x+8,y+9,38,20,9,C(0xFFE4AC));
                    TextAt("稀有",x+27,y+19,12,C(0x8C4A19),true,true);
                }
                TextAt(Life.Styles[i],x+77,y+116,16,ink,true,true);
                if(wearing)TextAt("正在佩戴",x+77,y+154,14,mint,true,true);
                else if(!owned&&i>=8)Button(x+10,y+136,134,36,i==8?"连续签到 7 天":"伙伴达到 5 级",()=>Page(2));
                else Button(x+10,y+136,134,36,owned?"佩戴":Life.Prices[i]+" 金币解锁",()=>send(owned?"theme":"buy",j),!owned&&book.Coins>=Life.Prices[i]);
            }
            TextAt("装扮由所有伙伴共享。达成成长目标后，稀有装扮会自动放进背包。",30,570,14,subtle);
        }
        void Growth(){
            DateTime today=DateTime.Today;
            Care pet=book.Current;
            int earned=0;
            for(int i=0;i<Life.Awards.Length;i++)if(book.Earned(i))earned++;
            TextAt("成长足迹",28,113,22,ink,true);
            TextAt("累计签到 "+book.Days+" 天     ·     互动 "+book.Visits+" 次     ·     已获成就 "+earned+" / "+Life.Awards.Length,149,115,14,subtle);
            Box(27,145,398,110,18,green);
            Dot(82,200,38,Color.FromArgb(160,tile));
            if(book.Selected<3)art.Profile(g,actor.Friend,book.Outfit,82,200,84);
            else Thumb(actor.Picture,82,200,66);
            TextAt(book.Name(book.Selected)+"   ·   "+pet.Stage,137,173,17,ink,true);
            TextAt("Lv. "+pet.Level+"    已相伴 "+pet.DaysTogether(today)+" 天",137,201,14,mint,true);
            DateTime met;
            bool anniversary=Life.ReadDate(pet.MetOn,out met)&&met.Year<today.Year&&met.AddYears(today.Year-met.Year)==today;
            TextAt(anniversary?"今天是相伴 "+(today.Year-met.Year)+" 周年！":pet.Next,137,229,13,ink);
            for(int i=0;i<Life.Awards.Length;i++){
                int x=27+i%2*205,y=269+i/2*80;
                bool ok=book.Earned(i),hidden=i==7&&!ok;
                Box(x,y,193,69,15,tile,ok?mint:rule);
                Dot(x+32,y+34,21,ok?green:soft);
                if(hidden)TextAt("?",x+32,y+34,20,subtle,true,true);
                else{
                    art.Badge(g,new[]{1,2,7,4,5,6,8,9}[i],x+32,y+34,35);
                    if(!ok)Dot(x+32,y+34,22,Color.FromArgb(145,soft));
                }
                TextAt(hidden?"隐藏成就":Life.Awards[i],x+63,y+22,15,ok?mint:ink,true);
                TextAt(hidden?"同一天多陪陪它":Life.Goals[i],x+63,y+47,13,subtle);
                if(ok){
                    Dot(x+176,y+19,9,ActionColor);
                    using(var pen=new Pen(Color.White,2))g.DrawLines(pen,new[]{new Point(x+172,y+19),new Point(x+175,y+22),new Point(x+180,y+16)});
                }
            }
            Box(442,145,399,153,18,tile,rule);
            int streak=book.ActiveStreak(today);
            bool done=book.LastDate==Life.DateKey(today);
            int checkedCount=streak%7==0&&done?7:streak%7;
            TextAt("连续签到 "+streak+" 天",464,176,17,ink,true);
            CheckIn(705,158);
            for(int d=1;d<=7;d++){
                bool filled=d<=checkedCount,next=!done&&d==checkedCount+1;
                int x=484+(d-1)*52;
                Box(x-20,204,40,34,11,filled?ActionColor:next?green:soft,next?mint:Color.Transparent);
                TextAt(d.ToString(),x,221,15,filled?Color.White:next?mint:subtle,true,true);
                bool bonus=Life.Bonus(d)>0;
                TextAt("+"+(25+Life.Bonus(d)),x,256,13,bonus?C(dark?0xFFD478:0xA05911):subtle,bonus,true);
            }
            TextAt("每 7 天一轮，漏签后从第 1 天开始。",464,280,12,subtle);
            Box(442,312,399,266,18,tile,rule);
            TextAt("陪伴日记",464,344,17,ink,true);
            const int rows=5;
            int pages=Math.Max(1,(book.Journal.Count+rows-1)/rows);
            history=Math.Min(history,pages-1);
            Button(687,328,62,32,"上一页",()=>history=Math.Max(0,history-1));
            Button(756,328,62,32,"下一页",()=>history=Math.Min(pages-1,history+1));
            if(book.Journal.Count==0)TextAt("从摸摸头开始，记下第一件小事。",464,410,15,subtle);
            using(var font=new Font("Microsoft YaHei UI",13,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(ink))
            using(var format=new StringFormat{LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter}){
                for(int i=0;i<rows&&history*rows+i<book.Journal.Count;i++){
                    Dot(467,386+i*34,4,mint);
                    g.DrawString(book.Journal[history*rows+i],font,brush,new RectangleF(481,371+i*34,342,30),format);
                }
            }
            TextAt((history+1)+" / "+pages,642,552,12,subtle,false,true);
        }
        void Toggle(int x,int y,string name,bool value,string key){
            TextAt(name,x,y,15,ink,true);Box(x+293,y-12,46,24,12,value?ActionColor:subtle);
            Dot(x+(value?327:305),y,9,Color.White);
            Area(x-6,y-20,355,40,name,()=>send(key,value?0:1));
        }
        void Options(){
            TextAt("偏好设置",28,113,22,ink,true);
            TextAt("团栗  5.0.0",730,113,14,subtle);
            Box(27,148,397,431,18,tile,rule);
            Box(442,148,398,431,18,tile,rule);
            Toggle(55,185,"深色模式",book.Dark,"dark");
            Toggle(55,230,"桌面漫游",book.Roam,"roam");
            Toggle(55,275,"多宠同屏",book.Group,"group");
            Toggle(55,320,"互动音效",cfg.Sound,"sound");
            TextAt("音量",55,365,15,ink,true);
            for(int i=1;i<=5;i++){
                int n=i*20;Button(117+i*47,349,43,32,n.ToString(),()=>send("volume",n),cfg.Sound&&cfg.Volume==n);
            }
            TextAt("场景天气",55,412,15,ink,true);
            for(int i=0;i<3;i++){
                int j=i;Button(172+76*i,395,70,34,new[]{"晴","雨","雪"}[i],()=>send("weather",j),book.Weather==j);
            }
            TextAt("休息提醒",55,466,15,ink,true);
            Button(207,447,186,38,new[]{"关闭","每 30 分钟","每 45 分钟","每 60 分钟"}[book.Reminder],()=>send("remind",0));
            Toggle(55,520,"窗口攀爬与停靠",book.Ledges,"ledges");
            TextAt(book.Roam?"漫游时可沿窗口边缘攀爬、停靠":"开启桌面漫游后生效",55,551,13,subtle);
            Toggle(470,181,"鼠标互动、工作和节日彩蛋",book.Surprises,"surprises");
            TextAt("生日祝福",470,222,15,ink,true);
            Button(646,204,161,36,book.Birthday==0?"设置生日":(book.Birthday/100)+" 月 "+(book.Birthday%100)+" 日",OpenBirthday);
            Box(470,255,337,1,1,rule);
            TextAt("本机存档",470,281,16,ink,true);
            TextAt("成长、装扮、形象与部分偏好",620,281,13,subtle);
            Button(470,303,161,36,"立即备份",()=>send("backup",0),true);
            Button(646,303,161,36,"恢复备份",()=>send("restore",0));
            Button(470,355,187,32,"形象与动作   ·   PNG / ZIP",()=>send("poses",0),true);
            if(cfg.HasBundledPets)Button(674,355,133,32,"恢复内置形象",()=>send("originals",0));
            Button(470,396,161,36,book.Count>3?"替换"+book.Name(3):"导入伙伴一",()=>send("import",3));
            Button(646,396,161,36,book.Count>4?"替换"+book.Name(4):"导入伙伴二",()=>send("import",4));
            Box(470,451,337,1,1,rule);
            Toggle(470,481,"每天检查 GitHub 更新",book.Updates,"updates");
            Button(470,511,337,40,"检查新版本",()=>send("check",1));
        }
        void OpenBirthday(){
            picking=true;focus=hover=-1;
            month=book.Birthday==0?DateTime.Today.Month:book.Birthday/100;
            day=book.Birthday==0?DateTime.Today.Day:book.Birthday%100;
        }
        void SaveBirthday(int value){
            Page(3);
            send("birthday",value);
        }
        void BirthdayPicker(){
            hits.Clear();
            Box(0,0,W,H,20,Color.FromArgb(132,17,24,30));
            Box(212,43,444,522,20,tile,rule);
            TextAt("生日祝福",239,79,21,ink,true);
            TextAt(month+" 月 "+day+" 日",571,80,16,mint,true,true);
            TextAt("只在本机保存月日。开启彩蛋后，生日当天有惊喜。",239,111,14,subtle);
            for(int m=1;m<=12;m++){
                int n=m;
                Button(239+(m-1)%6*66,136+(m-1)/6*42,58,35,m+" 月",()=>{
                    month=n;day=Math.Min(day,DateTime.DaysInMonth(2000,n));
                },m==month);
            }
            Box(239,229,389,1,1,rule);
            for(int d=1;d<=DateTime.DaysInMonth(2000,month);d++){
                int n=d;
                Button(239+(d-1)%7*56,246+(d-1)/7*46,51,39,d.ToString(),()=>day=n,d==day);
            }
            Button(239,499,94,40,"清除生日",()=>SaveBirthday(0));
            Button(421,499,93,40,"取消",()=>Page(3));
            Button(526,499,102,40,"保存",()=>SaveBirthday(month*100+day),true);
        }
    }
}
