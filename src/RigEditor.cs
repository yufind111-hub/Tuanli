using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed class RigEditor : Form {
        const int W=916,H=626;
        static readonly Color paper=Color.FromArgb(255,251,244),ink=Color.FromArgb(62,52,45),
            muted=Color.FromArgb(114,103,94),line=Color.FromArgb(231,222,210),teal=Color.FromArgb(24,116,99),
            mint=Color.FromArgb(218,241,232),orange=Color.FromArgb(226,111,49);
        static readonly string[] paws={"颈根","远前肩","远前肘","远前爪","近前肩","近前肘","近前爪","远后髋","远后膝","远后爪","近后髋","近后膝","近后爪"};
        string[] joints {get{return rig.Structure==2?paws:human;}}
        static readonly string[] human={"颈部","左肩","左肘","左手","右肩","右肘","右手","左髋","左膝","左脚","右髋","右膝","右脚"};
        static readonly string[] guide={"放在头部与躯干的连接处。","对准上臂与躯干的连接处。","对准手臂弯曲的位置。","放在手掌中心。",
            "对准大腿与躯干的连接处。","对准腿部弯曲的位置。","放在脚踝附近。"};
        readonly Bitmap image;
        readonly RigLayers layers;
        readonly Timer timer=new Timer{Interval=33};
        readonly Stopwatch clock=new Stopwatch();
        readonly List<string> history=new List<string>();
        readonly ComboBox joint=new ComboBox(),motion=new ComboBox();
        readonly TrackBar strength=new TrackBar{Minimum=1,Maximum=100,TickStyle=TickStyle.None,AutoSize=false};
        readonly string initial;
        readonly float zoom;
        readonly RectangleF area;
        Rig rig;
        int drag=-1;
        Point? grip;
        bool play,mirror,sync,sliding;
        string dragStart;
        internal string Result;

        internal RigEditor(Bitmap source,string data):this(source,data,null){}
        readonly bool standalone;
        internal RigEditor(Bitmap source,string data,RigLayers layers=null,Func<bool> switchPack=null){
            standalone=switchPack!=null;
            image=source;this.layers=layers;
            rig=Rig.Decode(data)??Rig.Fit(image);initial=rig.Encode();
            Text="团栗 · 骨骼工坊";BackColor=paper;ForeColor=ink;DoubleBuffered=true;
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
            var mouse=Cursor.Position;var screen=Screen.FromPoint(mouse).WorkingArea;
            zoom=Math.Min(Native.Scale(mouse),Math.Min((screen.Width-16f)/W,(screen.Height-16f)/H));
            Font=new Font("Microsoft YaHei UI",15*zoom,GraphicsUnit.Pixel);
            ClientSize=new Size(Px(W),Px(H));
            Location=new Point(screen.Left+(screen.Width-Width)/2,screen.Top+(screen.Height-Height)/2);
            using(var p=Round(0,0,Width,Height,Px(20)))Region=new Region(p);
            float s=Math.Min(462f/image.Width,404f/image.Height);
            area=new RectangleF(280-image.Width*s/2,325-image.Height*s/2,image.Width*s,image.Height*s);

            Add("import","导入骨架",606,15,106,36,()=>Transfer(false));
            Add("export","导出骨架",722,15,106,36,()=>Transfer(true));
            Add("close","关闭",856,15,36,36,()=>DialogResult=DialogResult.Cancel);
            Add("undo","撤销",366,80,72,34,Undo);
            Add("reset","重置",446,80,74,34,()=>Replace(Rig.Decode(initial),false));
            Add("pause","暂停预览",406,80,114,34,Pause);
            Add("fit","按轮廓定位",560,107,126,33,()=>Replace(Rig.Fit(image),true));
            Add("normal","标准人形",694,107,95,33,()=>Replace(Rig.Template(false),true));
            Add("small","Q 版人形",797,107,95,33,()=>Replace(Rig.Template(true),true));
            Add("united","头身一体",560,148,162,34,()=>Replace(Rig.Unified(),true));
            Add("quad","四足宠物",730,148,162,34,()=>Replace(Rig.Quadruped(),true));
            Choice(joint,"joint","当前关节",joints,560,247,164,0);
            joint.SelectedIndexChanged+=delegate{if(!sync)Play(false);};
            Add("mirror","左右对称",742,242,150,35,()=>{mirror=!mirror;Play(false);});
            Controls["mirror"].Enabled=rig.Structure!=2;
            Choice(motion,"motion","预览动作",Rig.Names,560,381,332,rig.Motion);
            motion.SelectedIndexChanged+=delegate{
                if(sync||motion.SelectedIndex<0)return;
                Remember(rig.Encode());rig.Motion=motion.SelectedIndex;clock.Reset();Play(true);
            };
            strength.Name="strength";strength.AccessibleName="动作幅度";strength.Value=rig.Strength;strength.TabIndex=Controls.Count;
            strength.Bounds=BoundsOf(600,433,236,35);strength.BackColor=paper;Controls.Add(strength);
            strength.ValueChanged+=delegate{
                if(sync)return;
                if(!sliding)Remember(rig.Encode());
                sliding=strength.Capture;
                rig.Strength=strength.Value;if(!play)Play(true);else Invalidate();
            };
            strength.MouseCaptureChanged+=delegate{if(!strength.Capture)sliding=false;};
            Add("edit","调整关节",560,493,161,44,()=>Play(false));
            Add("preview","预览动作",731,493,161,44,()=>Play(true));
            if(standalone)Add("switch","打开形象",24,573,108,38,()=>{if(switchPack())DialogResult=DialogResult.Retry;});
            else Add("disable","停用骨骼",24,573,108,38,()=>{Result=null;DialogResult=DialogResult.OK;});
            CancelButton=Add("cancel","取消",636,571,102,40,()=>DialogResult=DialogResult.Cancel);
            if(standalone){
                Controls["cancel"].Visible=false;
                Add("save","结束试用",748,571,144,40,()=>DialogResult=DialogResult.OK);
            }else Add("save","保存骨骼",748,571,144,40,()=>{Result=rig.Encode();DialogResult=DialogResult.OK;});
            timer.Tick+=delegate{Invalidate(BoundsOf(24,66,512,484));};Play(false);
        }
        int Px(float n){return (int)Math.Round(n*zoom);}
        Rectangle BoundsOf(int x,int y,int w,int h){return Rectangle.FromLTRB(Px(x),Px(y),Px(x+w),Px(y+h));}
        void Choice(ComboBox box,string key,string title,string[] values,int x,int y,int w,int index){
            box.Name=key;box.AccessibleName=title;box.DropDownStyle=ComboBoxStyle.DropDownList;box.TabIndex=Controls.Count;
            box.FlatStyle=FlatStyle.Flat;box.ForeColor=ink;box.Items.AddRange(values);box.SelectedIndex=index;
            box.Bounds=BoundsOf(x,y,w,29);Controls.Add(box);
        }
        void Remember(string before){
            if(history.Count>0&&history[history.Count-1]==before)return;
            if(history.Count==50)history.RemoveAt(0);
            history.Add(before);Controls["undo"].Enabled=true;
        }
        void Undo(){
            if(history.Count==0)return;
            var previous=Rig.Decode(history[history.Count-1]);history.RemoveAt(history.Count-1);
            Replace(previous,false,false);
        }
        void Replace(Rig next,bool keepMotion,bool record=true){
            if(next==null)return;
            if(keepMotion){next.Motion=rig.Motion;next.Strength=rig.Strength;}
            string before=rig.Encode();
            if(record&&before!=next.Encode())Remember(before);
            rig.Dispose();rig=next;sync=true;
            for(int i=0;i<joints.Length;i++)joint.Items[i]=joints[i];
            if(rig.Structure==2)mirror=false;
            Controls["mirror"].Enabled=rig.Structure!=2;
            motion.SelectedIndex=rig.Motion;strength.Value=rig.Strength;sync=false;
            Play(false);
        }
        void Transfer(bool save){
            using(FileDialog dialog=save?(FileDialog)new SaveFileDialog():new OpenFileDialog()){
                dialog.Filter="团栗骨架 (*.rig.json)|*.rig.json";dialog.RestoreDirectory=true;
                if(save)dialog.FileName="角色.rig.json";
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                try{
                    if(save){File.WriteAllText(dialog.FileName,rig.Encode());return;}
                    var file=new FileInfo(dialog.FileName);
                    var next=file.Length>8192?null:Rig.Decode(File.ReadAllText(file.FullName));
                    if(next==null)throw new InvalidDataException("请选择有效的 13 关节骨架文件。");
                    Replace(next,false);
                }catch(Exception ex){MessageBox.Show(this,ex.Message,"骨架文件");}
            }
        }
        void Play(bool on){
            play=on;
            if(on)clock.Start();else clock.Reset();
            Controls["undo"].Enabled=history.Count>0;
            Controls["undo"].Visible=Controls["reset"].Visible=!on;Controls["pause"].Visible=on;
            RefreshPlayback();
        }
        void Pause(){
            if(!play){Play(true);return;}
            if(clock.IsRunning)clock.Stop();else clock.Start();
            RefreshPlayback();
        }
        void RefreshPlayback(){
            timer.Enabled=clock.IsRunning;
            Controls["pause"].Text=Controls["pause"].AccessibleName=clock.IsRunning?"暂停预览":"继续预览";
            Controls["preview"].Text=Controls["preview"].AccessibleName=!play?"预览动作":clock.IsRunning?"预览中":"继续预览";
            Controls["mirror"].AccessibleName=mirror?"左右对称，已开启":"左右对称，已关闭";
            Invalidate(true);
        }
        PointF Dot(int i){var p=rig.At(i,area.Width,area.Height);return new PointF(area.X+p.X,area.Y+p.Y);}
        int Nearest(float x,float y){
            int hit=-1;float best=15*15;
            for(int i=0;i<13;i++){
                var p=Dot(i);float d=(p.X-x)*(p.X-x)+(p.Y-y)*(p.Y-y);
                if(d<best){hit=i;best=d;}
            }
            return hit;
        }
        static int Pair(int i){return i==0?0:(i-1)/3%2==0?i+3:i-3;}
        void MoveJoint(int i,float x,float y){
            x=Math.Max(0,Math.Min(1,x));y=Math.Max(0,Math.Min(1,y));
            rig.Points[i*2]=x;rig.Points[i*2+1]=y;
            if(mirror&&i>0){int j=Pair(i);rig.Points[j*2]=1-x;rig.Points[j*2+1]=y;}
            rig.Dispose();Invalidate();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
            if(keyData==(Keys.Control|Keys.Z)&&drag<0){Undo();return true;}
            if(keyData==Keys.Space&&!(ActiveControl is Button)&&!motion.DroppedDown&&!joint.DroppedDown){Pause();return true;}
            if(!play&&drag<0&&ActiveControl==null&&keyData>=Keys.Left&&keyData<=Keys.Down){
                int i=joint.SelectedIndex;var p=Dot(i);
                Remember(rig.Encode());
                MoveJoint(i,(p.X-area.X+(keyData==Keys.Left?-1:keyData==Keys.Right?1:0))/area.Width,
                    (p.Y-area.Y+(keyData==Keys.Up?-1:keyData==Keys.Down?1:0))/area.Height);return true;
            }
            return base.ProcessCmdKey(ref msg,keyData);
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
            if(e.Y<Px(64)){grip=e.Location;Capture=true;return;}
            if(play)return;
            ActiveControl=null;drag=Nearest(e.X/zoom,e.Y/zoom);
            if(drag>=0){joint.SelectedIndex=drag;dragStart=rig.Encode();Capture=true;Invalidate();}
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            if(grip.HasValue&&Capture){
                var p=Cursor.Position;var r=Screen.FromPoint(p).WorkingArea;
                Location=new Point(Math.Max(r.Left,Math.Min(r.Right-Width,p.X-grip.Value.X)),
                    Math.Max(r.Top,Math.Min(r.Bottom-Height,p.Y-grip.Value.Y)));return;
            }
            float x=e.X/zoom,y=e.Y/zoom;
            Cursor=!play&&(drag>=0||Nearest(x,y)>=0)?Cursors.SizeAll:Cursors.Default;
            if(drag<0||play||!Capture)return;
            MoveJoint(drag,(x-area.X)/area.Width,(y-area.Y)/area.Height);
        }
        protected override void OnMouseUp(MouseEventArgs e){Capture=false;base.OnMouseUp(e);}
        protected override void OnMouseCaptureChanged(EventArgs e){
            if(!Capture){
                if(drag>=0&&dragStart!=null&&rig.Encode()!=dragStart)Remember(dragStart);
                drag=-1;dragStart=null;grip=null;
            }
            base.OnMouseCaptureChanged(e);
        }
        static GraphicsPath Round(float x,float y,float w,float h,float r){
            var p=new GraphicsPath();float d=r*2;
            p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);
            p.CloseFigure();return p;
        }
        static void Box(Graphics g,float x,float y,float w,float h,float r,Color fill,Color border){
            using(var path=Round(x,y,w,h,r))using(var b=new SolidBrush(fill))using(var p=new Pen(border)){
                g.FillPath(b,path);g.DrawPath(p,path);
            }
        }
        static void Word(Graphics g,string text,float x,float y,float size,Color color,bool bold=false,bool center=false){
            using(var f=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var b=new SolidBrush(color))
            using(var format=new StringFormat(StringFormat.GenericTypographic){
                LineAlignment=StringAlignment.Center,Alignment=center?StringAlignment.Center:StringAlignment.Near}){
                g.DrawString(text,f,b,x,y,format);
            }
        }
        void Prepare(Graphics g){
            g.ScaleTransform(zoom,zoom);g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        }
        sealed class Tool : Button {
            internal Tool(){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint,true);}
            protected override void OnPaint(PaintEventArgs e){
                var form=(RigEditor)Parent;var g=e.Graphics;g.Clear(BackColor);form.Prepare(g);
                float w=Width/form.zoom,h=Height/form.zoom;
                bool hover=Enabled&&ClientRectangle.Contains(PointToClient(MousePosition));
                bool dark=Name=="save"||Name=="preview"&&form.play||Name=="edit"&&!form.play;
                bool pale=Name=="fit"||Name=="mirror"&&form.mirror;
                Color fill=dark?teal:pale?mint:Color.White;
                Color fg=!Enabled?Color.FromArgb(160,167,162):dark?Color.White:pale?teal:ink;
                if(hover)fill=dark?Color.FromArgb(17,94,80):Color.FromArgb(227,246,239);
                Box(g,1,1,w-2,h-2,10,fill,hover||Focused&&ShowFocusCues?teal:dark||pale?fill:line);
                if(Name=="close"){
                    using(var p=new Pen(muted,1.8f)){g.DrawLine(p,12,12,24,24);g.DrawLine(p,24,12,12,24);}return;
                }
                if(Name=="mirror"){
                    Word(g,Text,16,h/2,14,fg,true);
                    var c=form.mirror?teal:Color.FromArgb(170,177,176);
                    Box(g,w-52,h/2-9,36,18,9,c,c);g.FillEllipse(Brushes.White,w-(form.mirror?32:50),h/2-7,14,14);return;
                }
                if(Name=="pause"||Name=="preview"&&!form.play){
                    using(var b=new SolidBrush(fg)){
                        float a=w/2-38,c=h/2;
                        if(Name=="pause"&&form.clock.IsRunning){g.FillRectangle(b,a,c-6,3,12);g.FillRectangle(b,a+6,c-6,3,12);}
                        else g.FillPolygon(b,new[]{new PointF(a,c-6),new PointF(a+10,c),new PointF(a,c+6)});
                    }
                    Word(g,Text,w/2+9,h/2,14,fg,true,true);return;
                }
                Word(g,Text,w/2,h/2,Name=="undo"||Name=="reset"?13:14,fg,dark||pale,true);
            }
        }
        Button Add(string id,string text,int x,int y,int w,int h,Action click){
            var b=new Tool{Name=id,Text=text,AccessibleName=text,Bounds=BoundsOf(x,y,w,h),
                BackColor=y==80?mint:paper,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,TabIndex=Controls.Count};
            b.Click+=delegate{click();};Controls.Add(b);return b;
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);var g=e.Graphics;Prepare(g);
            if(!BoundsOf(24,66,512,484).Contains(e.ClipRectangle)){
                using(var p=new Pen(teal,3))using(var b=new SolidBrush(teal))using(var a=new SolidBrush(orange)){
                    g.DrawLines(p,new[]{new Point(29,41),new Point(39,24),new Point(52,35)});
                    g.FillEllipse(b,24,36,10,10);g.FillEllipse(b,47,30,10,10);g.FillEllipse(a,33,18,12,12);
                }
                Word(g,"骨骼工坊",72,32,24,ink,true);
                Word(g,(layers==null?"单图":"分层")+"   ·   "+(rig.Structure==2?"四足宠物":rig.Structure==1?"头身一体":"人形")+"   ·   13 个关节",188,35,14,muted);
                Word(g,"起始骨架",560,81,18,ink,true);
                Word(g,"关节微调",560,217,18,ink,true);
                Word(g,rig.Structure==2?"侧身朝右，按远近分":"左右以画面为准",791,218,13,muted);
                int i=joint.SelectedIndex;
                Word(g,rig.Structure==2?joints[i]+"   "+(i==0?"头与躯干连接处":i%3==0?"爪垫落地点":i%3==1?"贴近躯干":"腿部弯折点"):joints[i]+"   "+guide[i==0?0:1+(i-1)%3+(i>6?3:0)],560,302,14,teal,true);
                Word(g,"动作预览",560,354,18,ink,true);
                if(rig.Motion==0)Word(g,"自动轮播",834,355,13,muted);
                Word(g,"幅度",560,445,14,muted);
                Word(g,rig.Strength+"%",865,445,16,teal,true,true);
                Word(g,play?"暂停后可调整幅度，对比同一帧。":"拖动圆点定位，选中后用方向键微调。",560,475,13,muted);
                using(var p=new Pen(line)){
                    g.DrawLine(p,560,192,892,192);g.DrawLine(p,560,328,892,328);g.DrawLine(p,24,558,892,558);
                }
                Word(g,standalone?"独立试用 · 切换或退出前，点「导出骨架」保留调整。":"返回形象工坊后，点击「应用形象」生效。",151,591,14,muted);
            }
            Box(g,24,66,512,484,18,mint,mint);
            if(!play)using(var dot=new SolidBrush(Color.FromArgb(44,57,146,121)))
                for(int x=44;x<=516;x+=20)for(int y=133;y<=534;y+=20)g.FillEllipse(dot,x,y,2,2);
            double seconds=clock.Elapsed.TotalSeconds;
            int id=play&&rig.Motion==0?Rig.PreviewAction(seconds):rig.Motion;
            string status=play?(clock.IsRunning?"预览中":"已暂停")+"   ·   "+Rig.Names[id]:"选中   ·   "+joints[joint.SelectedIndex];
            Word(g,status,44,97,15,teal,true);
            g.SetClip(new Rectangle(30,115,500,433),CombineMode.Intersect);
            if(play){
                // 留出手脚摆动与跳跃的空间。
                g.TranslateTransform(280,325);g.ScaleTransform(.89f,.89f);g.TranslateTransform(-280,-325);
                rig.Draw(g,image,area,seconds,id,layers);return;
            }
            g.DrawImage(image,area);
            if(mirror)using(var axis=new Pen(Color.FromArgb(180,teal),1.5f){DashStyle=DashStyle.Dash})
                g.DrawLine(axis,280,118,280,539);
            using(var edge=new Pen(Color.FromArgb(203,Color.White),5))using(var bone=new Pen(teal,2)){
                foreach(var pen in new[]{edge,bone}){
                    for(int k=1;k<13;k+=3){
                        int parent=rig.Structure==2&&k>6?k-6:0;
                        g.DrawLines(pen,new[]{Dot(parent),Dot(k),Dot(k+1),Dot(k+2)});
                    }
                    g.DrawLine(pen,Dot(7),Dot(10));
                }
            }
            int chosen=joint.SelectedIndex;
            for(int j=0;j<=13;j++){
                if(j==chosen)continue;
                int k=j==13?chosen:j;var p=Dot(k);bool active=k==chosen;
                float r=active?7:5.5f;
                using(var b=new SolidBrush(active?orange:teal))using(var outline=new Pen(Color.White,2)){
                    g.FillEllipse(b,p.X-r,p.Y-r,2*r,2*r);g.DrawEllipse(outline,p.X-r,p.Y-r,2*r,2*r);
                    if(active||mirror&&Pair(chosen)==k)
                        using(var halo=new Pen(b,2))g.DrawEllipse(halo,p.X-10,p.Y-10,20,20);
                }
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing){timer.Dispose();rig.Dispose();}
            base.Dispose(disposing);
        }
    }
}
