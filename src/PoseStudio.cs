using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Tuanli {
    // Current is a loan from the pet. Previews of imported files are owned by
    // this dialog. The desktop changes only after its caller commits the result.
    internal sealed class PoseStudio : Form {
        const int W=840, H=590;
        static readonly string[] keys={"auto","idle","sit","lie","prone","type","tap","wave"};
        static readonly string[] names={"自动","待机","坐姿","躺下","趴下","打字","拍键","挥手"};
        static Color C(int rgb){return Color.FromArgb(rgb|unchecked((int)0xff000000));}
        static readonly Color paper=C(0xFFFBF4), ink=C(0x41332C), muted=C(0x7B6B61), line=C(0xEBDDD0),
            teal=C(0x1B7766),mint=C(0xDCF2E9),sand=C(0xF3EAE0),white=Color.White;
        readonly PosePack original;
        readonly Action guide;
        readonly Stopwatch clock=new Stopwatch();
        readonly Timer timer=new Timer{Interval=55};
        readonly ToolTip tips=new ToolTip();
        readonly string example;
        readonly Tile[] choices=new Tile[8];
        // Use the free slots for bone actions when there are no extra stills.
        // Persist the choice on the rig, never as the name of a missing frame.
        static readonly int[] shortcuts={0,-1,2,3,4,6,8,9};
        bool Quick {get{return pack!=null&&pack.Count==1&&draft!=null&&!SelectedHalf;}}
        void Choose(int index){
            if(Quick&&index!=1){
                draft.Motion=shortcuts[index];SelectPose("auto");
            }else SelectPose(keys[index]);
        }
        int poseCount;
        Rig draft;
        internal string RigData {get{return SelectedHalf||draft==null?null:draft.Encode();}}
        void EditRig(){
            if(pack==null||SelectedHalf)return;
            using(var editor=new RigEditor(pack.Preview,RigData,pack.Layers)){
                if(editor.ShowDialog(this)!=DialogResult.OK)return;
                if(draft!=null)draft.Dispose();
                draft=Rig.Decode(editor.Result);
                SelectPose("auto");
            }
        }
        PosePack pack;
        float zoom=1;
        Point? grip;
        bool dark,dropZone,loading,disposed,returnToFront;
        string error;
        internal string SelectedPath {get;private set;}
        internal string SelectedPose {get;private set;}
        internal bool SelectedHalf {get;private set;}
        internal bool Restore {get;private set;}

        protected override CreateParams CreateParams {
            get{var p=base.CreateParams;p.ClassStyle|=0x20000;return p;}
        }
        internal PoseStudio(PosePack current,string initialPose,Action guide,Func<Form,bool> walk=null,Action workshop=null,Func<Form,bool> actions=null){
            Text="团栗 · 形象与动作";
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None;
            DoubleBuffered=true;
            BackColor=paper;
            ShowInTaskbar=true;
            AllowDrop=true;
            original=pack=current;
            this.guide=guide;
            example=FindExample();
            if(workshop!=null)Add("workshop","侧身模板",265,17,116,36,()=>{
                if(TopMost){returnToFront=true;TopMost=false;}
                try{workshop();}catch(Exception e){PinAgain();Fail("无法打开侧身模板。"+e.Message);}
            });
            Add("rig","骨骼工坊",395,17,125,36,EditRig);
            Add("file","导入 PNG / ZIP",406,141,210,42,PickFile);
            Add("folder","选择文件夹",627,141,189,42,PickFolder);
            Add("full","全身",674,81,68,31,()=>Body(false));
            Add("half","半身",748,81,68,31,()=>Body(true));
            for(int i=0;i<keys.Length;i++){
                int index=i;
                choices[i]=Add(keys[i],names[i],406+i%4*105,235+i/4*86,95,77,()=>Choose(index));
            }
            Add("report","查看素材检查",406,413,410,92,Report);
            Add("pause","暂停预览",287,88,82,31,TogglePause);
            Add("dark","切换预览底色",40,456,83,32,()=>{dark=!dark;Invalidate(true);});
            if(example!=null)Add("sample","试用示例",534,17,101,36,()=>Import(example));
            Add("guide","AI 提示词",643,17,119,36,OpenGuide).Enabled=guide!=null;
            if(actions!=null)Add("actions","动作中心",198,536,155,41,()=>{
                if(SelectedPath!=null){Fail("请先应用新形象，再设置该角色的动作。");return;}
                if(!loading&&actions(this))DialogResult=DialogResult.Cancel;
            });
            if(walk!=null)Add("movie","视频漫游",393,536,155,41,()=>{
                if(SelectedPath!=null){Fail("请先应用刚导入的形象，再为当前角色设置视频漫游。");return;}
                if(!loading&&walk(this))DialogResult=DialogResult.Cancel;
            });
            Add("restore","恢复原形象",24,538,135,38,()=>Finish(true));
            CancelButton=Add("cancel","取消",561,536,108,41,()=>DialogResult=DialogResult.Cancel);
            Add("apply","应用形象",679,536,137,41,()=>Finish(false));
            Add("close","关闭",778,17,38,36,()=>DialogResult=DialogResult.Cancel);
            var mouse=Cursor.Position;
            var area=Screen.FromPoint(mouse).WorkingArea;
            ScaleFor(area,Native.Scale(mouse));
            PositionIn(area,area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
            SetPack(current,null,initialPose);
            timer.Tick+=delegate{
                if(Visible&&WindowState!=FormWindowState.Minimized&&clock.IsRunning&&pack!=null)
                    Invalidate(Pixels(new Rectangle(24,74,362,431)));
            };
            timer.Start();
        }
        static string FindExample(){
            var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach(var file in new[]{Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"橘星-分层角色.zip"),
                Path.Combine(local,"Tuanli","Poses","example.zip"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Poses","example.zip"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"example.zip")})
                if(File.Exists(file))return file;
            return null;
        }
        void OpenGuide(){
            // The browser should be readable even if the desktop pet is pinned.
            if(TopMost){returnToFront=true;TopMost=false;}
            try{if(guide!=null)guide();}
            catch(Exception ex){PinAgain();Fail("无法打开提示词。"+ex.Message);}
        }
        void PinAgain(){
            if(returnToFront){returnToFront=false;TopMost=true;}
        }
        protected override void OnActivated(EventArgs e){
            base.OnActivated(e);
            PinAgain();
        }
        void PickFile(){
            using(var dialog=new OpenFileDialog{Title="选择角色图片或动作包",RestoreDirectory=true,
                Filter="角色图片或动作包|*.png;*.zip|透明图片|*.png|动作包|*.zip"}){
                if(dialog.ShowDialog(this)==DialogResult.OK)Import(dialog.FileName);
            }
        }
        void PickFolder(){
            using(var dialog=new FolderBrowserDialog{Description="选择包含 idle.png 或 pack.json 的角色文件夹",ShowNewFolderButton=false}){
                if(dialog.ShowDialog(this)==DialogResult.OK)Import(dialog.SelectedPath);
            }
        }
        async void Import(string path){
            if(loading||disposed)return;
            loading=true;
            error=null;
            UpdateTiles();
            try{
                string full=Path.GetFullPath(path);
                var loaded=await Task.Run(()=>PosePack.Load(full));
                if(disposed||IsDisposed||Disposing||DialogResult!=DialogResult.None){loaded.Dispose();return;}
                SetPack(loaded,full,"auto");
            }catch(Exception ex){
                if(!disposed)Fail(ex.Message);
            }finally{
                loading=false;
                if(!disposed)UpdateTiles();
            }
        }
        void Fail(string reason){
            error=String.IsNullOrWhiteSpace(reason)?"文件无法读取，请检查文件类型和大小。":reason;
            UpdateTiles();
        }
        void SetPack(PosePack value,string path,string pose){
            var old=pack;
            pack=value;
            if(draft!=null)draft.Dispose();
            draft=value==null||value.Skeleton==null?null:Rig.Decode(value.Skeleton.Encode());
            SelectedPath=path;
            SelectedHalf=value!=null&&value.Half&&value.Layers==null;
            poseCount=0;
            for(int i=1;i<keys.Length;i++)if(Available(keys[i]))poseCount++;
            SelectPose(Available(pose)?pose:"auto");
            if(old!=null&&old!=original&&old!=value)old.Dispose();
        }
        bool Has(string key){return pack!=null&&pack.Has(key);}
        bool Available(string key){
            return Array.IndexOf(keys,key)>=0&&PoseRenderer.Supported(pack,key);
        }
        void Body(bool half){SelectedHalf=half&&pack!=null&&pack.Layers==null;UpdateTiles();}
        void SelectPose(string pose){
            SelectedPose=pose;
            clock.Restart();
            UpdateTiles();
        }
        void TogglePause(){
            if(clock.IsRunning)clock.Stop();else clock.Start();
            UpdateTiles();
        }
        void Finish(bool restore){
            if(loading||(!restore&&pack==null)||(restore&&original==null))return;
            Restore=restore;
            if(restore){SelectedPath=null;SelectedPose="auto";SelectedHalf=false;}
            DialogResult=DialogResult.OK;
        }
        static string Missing(string key){
            return key=="type"?"type.png 或 left.png / right.png":key+".png";
        }
        void UpdateTiles(){
            bool ready=pack!=null&&!loading;
            Controls["rig"].Enabled=ready&&!SelectedHalf;
            tips.SetToolTip(Controls["rig"],Quick?"查看全部动作，调整骨骼和幅度":"选择全身后，用待机图绑定人形骨骼");
            foreach(string k in new[]{"file","folder","sample","movie","actions"})if(Controls[k]!=null)Controls[k].Enabled=!loading;
            foreach(string k in new[]{"full","half","apply"})Controls[k].Enabled=ready;
            Controls["half"].Enabled=ready&&pack.Layers==null;
            Controls["restore"].Enabled=original!=null&&!loading;
            Controls["pause"].Visible=Controls["dark"].Visible=pack!=null;
            Controls["pause"].AccessibleName=clock.IsRunning?"暂停预览":"继续预览";
            Controls["report"].Enabled=!loading&&(error!=null||pack!=null);
            for(int i=0;i<choices.Length;i++){
                choices[i].AccessibleName=Quick&&i>=2?Rig.Names[shortcuts[i]]:names[i];
                if(Quick){
                    choices[i].Enabled=ready;
                    choices[i].AccessibleDescription=i==1?"保留关节，暂停动作":i==0?"跟随桌面操作":"固定播放"+choices[i].AccessibleName;
                    continue;
                }
                choices[i].Enabled=ready&&Available(keys[i]);
                choices[i].AccessibleDescription=pack==null?"先导入角色":!Available(keys[i])?"缺少 "+Missing(keys[i]):
                    keys[i]==SelectedPose?"已选择":"预览"+names[i];
            }
            if(pack!=null)tips.SetToolTip(Controls["report"],"查看所有素材、缺少的帧和检查建议");
            AcceptButton=ready?(IButtonControl)Controls["apply"]:(IButtonControl)Controls["file"];
            Invalidate(true);
        }
        string[] Warnings {get{return pack==null||pack.Warnings==null?new string[0]:pack.Warnings;}}
        string Detail(){
            if(error!=null)return (pack==null?"":"已保留上次预览。")+error;
            if(pack==null)return "单图可直接待机。需要坐、躺、趴和打字等动作时，请按 AI 提示词准备对应姿势的透明 PNG。";
            if(pack.Layers!=null||draft!=null&&!SelectedHalf){
                if(draft==null)return "分层形象已载入。打开骨骼工坊，检查关节后保存即可启用。";
                if(SelectedPose!="auto")return "当前展示独立姿势。选择「自动」即可使用骨骼工坊中的动作。";
                if(draft.Motion!=0)return "当前固定播放「"+Rig.Names[draft.Motion]+"」。"+(Quick?"点「自动」可恢复键鼠互动。":"在骨骼工坊选择「自动互动」可跟随桌面操作。");
                return "正在轮播骨骼动作。应用形象后，打开「键鼠同步」可跟随桌面操作。";
            }
            if(pack.Count==1)return "全身图可在骨骼工坊定位关节，预览挥手、行走等动作。";
            string k=SelectedPose;
            if(k=="sit"||k=="lie"||k=="prone"){
                if(pack.Unstable(k+"-"))return "左右帧比例相差过大，先重新对齐此姿势。";
                if(Has(k+"-left")&&Has(k+"-right"))return "已配齐按键帧，打字时可以在当前姿势下交替拍键。";
                return "补齐 "+k+"-left.png 和 "+k+"-right.png，即可让这个姿势跟随打字。";
            }
            if(k=="type"&&pack.Unstable(""))return "左右帧比例相差过大，先重新对齐此姿势。";
            if(k=="type")return Has("left")&&Has("right")?"已配齐左右手帧。切换预览底色，检查袖口和键盘的边缘。":
                "补齐 left.png 和 right.png，即可预览左右手交替打字。";
            if(Warnings.Length>0)return Warnings[0];
            if(k=="auto")return "预览轮播可用姿势。坐、躺、趴配好左右手帧后，也能跟随打字。";
            return "切换预览底色，检查发梢、袖口和脚边是否被截断。";
        }
        void Report(){
            var body=new StringBuilder();
            if(error!=null)body.AppendLine(error).AppendLine();
            if(pack!=null&&pack.Layers!=null){
                var layers=pack.Layers;
                body.AppendLine(pack.Name+"    ·    全身    ·    "+layers.Parts.Count+" 个分件");
                body.AppendLine("画布    "+layers.Canvas.Width+" × "+layers.Canvas.Height+" px");
                body.AppendLine("骨骼    "+(draft==null?"已停用":Rig.Names[draft.Motion]+"，幅度 "+draft.Strength+"%"));
                body.AppendLine("键盘    "+(layers.Board.IsEmpty?"未配置":"已识别")+"    鼠标    "+(layers.Mouse.IsEmpty?"未配置":"已识别"));
                body.AppendLine().AppendLine(Detail()).AppendLine();
                foreach(string s in Warnings)body.AppendLine("•  "+s);
                if(layers.Turnable)body.AppendLine("已识别大肥鱼侧身行走模板");
                body.AppendLine("分件顺序（从后到前）");
                int index=1;
                foreach(var piece in layers.Parts)body.AppendLine((index++)+"    "+RigLayers.Bones[piece.bone]+(layers.Turnable?"   "+RigLayers.Views[piece.view]:"")+(piece.hideAtDesk?"    键鼠姿势隐藏":""));
                if(pack.Count>1)body.AppendLine().AppendLine("另有 "+(pack.Count-1)+" 张独立姿势图。");
            }else if(pack!=null){
                body.AppendLine(pack.Name+"    ·    "+(SelectedHalf?"半身":"全身")+"    ·    "+pack.Count+" 张素材").AppendLine();
                foreach(string s in Warnings)body.AppendLine("•  "+s);
                if(Warnings.Length>0)body.AppendLine();
                body.AppendLine("姿势与动作文件");
                for(int i=1;i<keys.Length;i++){
                    string k=keys[i];
                    string file=Available(k)?PoseRenderer.Sample(pack,k,0)+".png":Missing(k);
                    body.AppendLine((Available(k)?"已识别":"缺少")+"    "+names[i]+"    "+file);
                }
                body.AppendLine().AppendLine("打字手势");
                foreach(var k in new[]{"","sit-","lie-","prone-"}){
                    string a=k+"left",b=k+"right";
                    body.AppendLine(a+".png "+(Has(a)?"✓":"缺少")+"     "+b+".png "+(Has(b)?"✓":"缺少"));
                }
                body.AppendLine().AppendLine("其他互动");
                foreach(string k in new[]{"happy","blink","feed","walk1","walk2"})body.AppendLine(k+".png     "+(Has(k)?"已识别":"可补充"));
                body.AppendLine().AppendLine("建议保持镜头、角色比例和接触面一致。切换姿势时留意手指、袖口和道具有没有互相遮挡。");
            }
            using(var dialog=new Form())
            using(var font=new Font("Microsoft YaHei UI",14*zoom,GraphicsUnit.Pixel)){
                dialog.Text=error==null?"团栗 · 素材检查":"团栗 · 导入提示";
                dialog.BackColor=paper;dialog.Font=font;dialog.AutoScaleMode=AutoScaleMode.None;
                dialog.StartPosition=FormStartPosition.CenterParent;
                dialog.FormBorderStyle=FormBorderStyle.FixedDialog;
                dialog.MaximizeBox=dialog.MinimizeBox=dialog.ShowInTaskbar=false;
                dialog.ClientSize=new Size(Px(500),Px(430));
                var box=new TextBox{ReadOnly=true,Multiline=true,BackColor=paper,ForeColor=ink,BorderStyle=BorderStyle.None,
                    Text=body.ToString(),ScrollBars=ScrollBars.Vertical,Bounds=Pixels(new Rectangle(22,22,462,336)),AccessibleName="检查详情"};
                var ok=new Button{Text="知道了",DialogResult=DialogResult.OK,BackColor=teal,ForeColor=white,
                    FlatStyle=FlatStyle.Flat,Bounds=Pixels(new Rectangle(368,374,110,36))};
                ok.FlatAppearance.BorderSize=0;
                dialog.Controls.AddRange(new Control[]{box,ok});
                dialog.AcceptButton=dialog.CancelButton=ok;dialog.ActiveControl=ok;
                dialog.ShowDialog(this);
            }
        }
        static string Dropped(IDataObject data){
            var files=data==null?null:data.GetData(DataFormats.FileDrop) as string[];
            return files!=null&&files.Length==1?files[0]:null;
        }
        protected override void OnDragEnter(DragEventArgs e){
            base.OnDragEnter(e);
            dropZone=!loading&&Dropped(e.Data)!=null&&(e.AllowedEffect&DragDropEffects.Copy)!=0;
            e.Effect=dropZone?DragDropEffects.Copy:DragDropEffects.None;
            Invalidate();
        }
        protected override void OnDragLeave(EventArgs e){base.OnDragLeave(e);dropZone=false;Invalidate();}
        protected override void OnDragDrop(DragEventArgs e){
            base.OnDragDrop(e);dropZone=false;Invalidate();
            string path=Dropped(e.Data);
            if(path!=null&&(e.AllowedEffect&DragDropEffects.Copy)!=0)Import(path);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
            if(keyData==Keys.Escape){DialogResult=DialogResult.Cancel;return true;}
            return base.ProcessCmdKey(ref msg,keyData);
        }
        protected override void Dispose(bool disposing){
            if(disposing&&!disposed){
                disposed=true;
                timer.Dispose();tips.Dispose();if(draft!=null)draft.Dispose();
                if(pack!=null&&pack!=original)pack.Dispose();
                pack=null;
            }
            base.Dispose(disposing);
        }

        int Px(float x){return (int)Math.Round(x*zoom);}
        Rectangle Pixels(Rectangle r){return Rectangle.FromLTRB(Px(r.Left),Px(r.Top),Px(r.Right),Px(r.Bottom));}
        void ScaleFor(Rectangle area,float dpi){
            zoom=Math.Min(dpi,Math.Min((area.Width-16f)/W,(area.Height-16f)/H));
            ClientSize=new Size(Px(W),Px(H));
            using(var p=Round(0,0,Width,Height,zoom*21))Region=new Region(p);
            foreach(Tile b in Controls)b.Bounds=Pixels(b.Logical);
            Invalidate(true);
        }
        void PositionIn(Rectangle area,int x,int y){
            Location=new Point(Math.Max(area.Left+6,Math.Min(area.Right-Width-6,x)),Math.Max(area.Top+6,Math.Min(area.Bottom-Height-6,y)));
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button==MouseButtons.Left&&e.Y<Px(70)){grip=e.Location;Capture=true;}
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            if(!grip.HasValue||!Capture)return;
            var mouse=Cursor.Position;
            var area=Screen.FromPoint(mouse).WorkingArea;
            if(Screen.FromControl(this).WorkingArea!=area){
                var before=zoom;
                ScaleFor(area,Native.Scale(mouse));
                grip=new Point(Px(grip.Value.X/before),Px(grip.Value.Y/before));
            }
            PositionIn(area,mouse.X-grip.Value.X,mouse.Y-grip.Value.Y);
        }
        protected override void OnMouseUp(MouseEventArgs e){grip=null;Capture=false;base.OnMouseUp(e);}
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)grip=null;}
        static GraphicsPath Round(float x,float y,float w,float h,float r){
            float d=Math.Min(2*r,Math.Min(w,h));
            var p=new GraphicsPath();
            p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);
            p.CloseFigure();return p;
        }
        static void Box(Graphics g,float x,float y,float w,float h,float radius,Color fill,Color? edge=null){
            using(var path=Round(x,y,w,h,radius)){
                using(var brush=new SolidBrush(fill))g.FillPath(brush,path);
                if(edge.HasValue)using(var p=new Pen(edge.Value))g.DrawPath(p,path);
            }
        }
        static void Caption(Graphics g,string text,float x,float y,float size,Color fg,bool bold=false,bool center=false,float width=0,float height=0){
            using(var f=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(fg))
            using(var format=new StringFormat(StringFormat.GenericTypographic){
                LineAlignment=StringAlignment.Center,Alignment=center?StringAlignment.Center:StringAlignment.Near,
                FormatFlags=height>0?StringFormatFlags.LineLimit:StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter}){
                if(width>0){
                    float h=height>0?height:30;
                    g.DrawString(text,f,brush,new RectangleF(x,y-h/2,width,h),format);
                }else g.DrawString(text,f,brush,x,y,format);
            }
        }
        void Prepare(Graphics g){
            g.ScaleTransform(zoom,zoom);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        }
        static void Spark(Graphics g,int x,int y,float r,Color color){
            var saved=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(r,r);
            using(var path=new GraphicsPath())
            using(var brush=new SolidBrush(color)){
                path.AddBezier(0,-1,.13f,-.32f,.23f,-.18f,.85f,0);
                path.AddBezier(.85f,0,.23f,.18f,.13f,.32f,0,1);
                path.AddBezier(0,1,-.13f,.32f,-.23f,.18f,-.85f,0);
                path.AddBezier(-.85f,0,-.23f,-.18f,-.13f,-.32f,0,-1);
                g.FillPath(brush,path);
            }
            g.Restore(saved);
        }
        static void Glyph(Graphics g,string key,int x,int y,Color fg){
            var s=g.Save();g.TranslateTransform(x,y);
            using(var p=new Pen(fg,1.85f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
                switch(key){
                    case "close":g.DrawLine(p,-6,-6,6,6);g.DrawLine(p,-6,6,6,-6);break;
                    case "guide":case "auto":
                        Spark(g,-2,2,10,fg);Spark(g,6,-6,5,fg);Spark(g,7,7,3,fg);break;
                    case "sample":
                        using(var path=Round(-9,-8,18,16,4))g.DrawPath(p,path);
                        g.DrawEllipse(p,-5,-4,2,2);
                        g.DrawLines(p,new[]{new Point(-7,6),new Point(-2,1),new Point(1,4),new Point(5,0),new Point(9,4)});break;
                    case "pause":p.Width=3;g.DrawLine(p,-3,-5,-3,5);g.DrawLine(p,3,-5,3,5);break;
                    case "play":using(var b=new SolidBrush(fg))g.FillPolygon(b,new[]{new Point(-4,-7),new Point(-4,7),new Point(6,0)});break;
                    case "file":
                        g.DrawLine(p,0,-9,0,3);g.DrawLines(p,new[]{new Point(-5,-4),new Point(0,-9),new Point(5,-4)});
                        g.DrawLines(p,new[]{new Point(-8,2),new Point(-8,8),new Point(8,8),new Point(8,2)});break;
                    case "folder":
                        g.DrawPolygon(p,new[]{new Point(-9,-7),new Point(-2,-7),new Point(1,-4),new Point(9,-4),new Point(9,7),new Point(-9,7)});
                        g.DrawLine(p,-9,-1,9,-1);break;
                    case "restore":
                        g.DrawArc(p,-7,-7,14,14,-135,275);
                        g.DrawLines(p,new[]{new Point(-6,-9),new Point(-6,-4),new Point(-1,-4)});break;
                    case "arrow":g.DrawLines(p,new[]{new Point(-3,-5),new Point(2,0),new Point(-3,5)});break;
                    case "tick":g.DrawLines(p,new[]{new Point(-4,0),new Point(-1,3),new Point(4,-3)});break;
                    case "dark":g.DrawEllipse(p,-7,-7,14,14);using(var b=new SolidBrush(fg))g.FillPie(b,-7,-7,14,14,90,180);break;
                }
            }
            g.Restore(s);
        }

        sealed class Tile:Button{
            internal Rectangle Logical {get;set;}
            internal Tile(){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint,true);}
            protected override void OnPaint(PaintEventArgs e){
                var parent=(PoseStudio)Parent;
                var g=e.Graphics;
                g.Clear(BackColor);parent.Prepare(g);
                parent.RenderButton(g,this,Enabled&&ClientRectangle.Contains(PointToClient(MousePosition)));
                if(Focused&&ShowFocusCues)using(var path=Round(2,2,Logical.Width-4,Logical.Height-4,10))
                using(var pen=new Pen(ink){DashStyle=DashStyle.Dot})g.DrawPath(pen,path);
            }
        }
        Tile Add(string key,string caption,int x,int y,int w,int h,Action click){
            var b=new Tile{Name=key,AccessibleName=caption,Logical=new Rectangle(x,y,w,h),
                BackColor=paper,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,TabIndex=Controls.Count};
            b.Click+=delegate{click();};
            Controls.Add(b);
            return b;
        }
        void Choice(Graphics g,Tile b,bool hot){
            string key=b.Name;
            int action=Quick?shortcuts[Array.IndexOf(keys,key)]:-1;
            bool selected=action>=0?SelectedPose=="auto"&&draft.Motion==action:pack!=null&&SelectedPose==key;
            var fg=!b.Enabled?C(0x9D9085):selected?teal:ink;
            Box(g,1,1,93,75,12,selected?mint:hot?C(0xEDF8F2):b.Enabled?white:C(0xF5EFE8),selected||hot?teal:line);
            var sprite=Available(key)?PoseRenderer.Sample(pack,key,0):key;
            if(key=="auto")Glyph(g,key,47,27,fg);
            else if(action>0){
                using(var thumb=new Rig{Points=draft.Points,Strength=draft.Strength,Motion=action})
                    PoseRenderer.DrawPreview(g,new Rectangle(13,2,69,48),pack,"auto",action==9?1.39:action==8?1:.21,thumb);
            }else if(Has(sprite)){
                var img=pack.Frame(sprite);
                float z=Math.Min(70f/img.Width,40f/img.Height);
                g.DrawImage(img,47.5f-z*img.Width/2,26-z*img.Height/2,z*img.Width,z*img.Height);
            }else{
                using(var outline=Round(33,15,29,22,5))
                using(var pen=new Pen(C(0xBEB2A7),1.4f){DashStyle=DashStyle.Dash})g.DrawPath(pen,outline);
                Box(g,42,25,11,2,1,C(0xBEB2A7));
            }
            Caption(g,b.AccessibleName,47.5f,59,14,fg,selected,true);
            if(selected){
                Box(g,72,6,16,16,8,teal);
                Glyph(g,"tick",80,14,white);
            }
        }
        void RenderButton(Graphics g,Tile b,bool hot){
            string id=b.Name,title=b.AccessibleName;
            int w=b.Logical.Width,h=b.Logical.Height;
            if(Array.IndexOf(keys,id)>=0){Choice(g,b,hot);return;}
            if(id=="report"){
                bool issue=error!=null||Warnings.Length>0;
                var fg=issue?C(0x8F551D):teal;
                var bg=issue?C(0xFFF0D6):C(0xEFF5ED);
                string text=loading?"正在读取角色…":error!=null?"导入未完成":
                    pack==null?"准备素材":Warnings.Length>0?"素材检查  ·  "+Warnings.Length+" 项提示":"素材检查";
                Box(g,1,1,w-2,h-2,13,bg,hot?fg:bg);
                Caption(g,text,16,24,15,fg,true);
                if(b.Enabled){Caption(g,"查看详情",313,24,13,fg);Glyph(g,"arrow",387,24,fg);}
                Caption(g,loading?"读取期间可直接取消。":Detail(),16,59,13.5f,ink,false,false,378,43);
                return;
            }
            if(id=="close"){
                if(hot)Box(g,1,1,w-2,h-2,12,sand);
                Glyph(g,"close",w/2,h/2,muted);return;
            }
            bool strong=id=="apply"||id=="file";
            bool chosen=id=="half"&&SelectedHalf||id=="full"&&!SelectedHalf;
            bool soft=id=="workshop"||id=="movie"||id=="actions"||id=="rig"||id=="guide"||id=="folder"||chosen&&pack!=null;
            var fill=!b.Enabled?C(0xF0EAE4):strong?hot?C(0x105649):teal:
                soft?hot?C(0xC2E6DA):mint:hot?sand:id=="sample"?C(0xFFEABF):paper;
            var color=!b.Enabled?C(0x94877F):strong?white:soft?teal:id=="sample"?C(0x734714):ink;
            string ico=id;
            if(id=="pause"){title=clock.IsRunning?"暂停":"继续";if(!clock.IsRunning)ico="play";}
            if(id=="dark")title=dark?"浅底":"深底";
            bool icon=id=="pause"||id=="dark"||id=="sample"||id=="file"||id=="folder"||id=="guide"||id=="restore";
            bool small=h<34;
            if(small&&(id=="pause"||id=="dark"))g.Clear(dark?C(0x38393D):C(0xF3EEE7));
            Box(g,1,1,w-2,h-2,small?14:12,fill,fill==paper?line:fill);
            if(icon){
                int dist=id=="file"?59:id=="folder"||id=="restore"?48:id=="guide"?43:id=="sample"?36:20;
                Glyph(g,ico,w/2-dist,h/2,color);
            }
            Caption(g,title,w/2f+(icon?12:0),h/2f,small?13:strong?15:14,color,strong||chosen||id=="guide",true);
        }

        void DrawStage(Graphics g){
            var saved=g.Save();
            Rectangle r=new Rectangle(24,74,362,431);
            var bg=dark?C(0x35373C):C(0xF5F0E9);
            var fg=dark?C(0x3C3E44):C(0xFCF9F3);
            using(var path=Round(r.X,r.Y,r.Width,r.Height,17)){
                g.SetClip(path,CombineMode.Intersect);
                using(var brush=new SolidBrush(bg))g.FillRectangle(brush,r);
                using(var brush=new SolidBrush(fg)){
                    for(int y=0;y<r.Height;y+=16)
                        for(int x=y%32==0?0:16;x<r.Width;x+=32)
                            g.FillRectangle(brush,x+r.Left,y+r.Top,16,16);
                }
                using(var p=new Pen(dark?bg:line))g.DrawPath(p,path);
            }
            if(dropZone||pack==null){
                Box(g,41,92,328,393,15,dropZone?mint:Color.FromArgb(153,white),dropZone?teal:line);
                Box(g,165,183,80,80,40,mint);
                using(var p=new Pen(teal,2.7f)){
                    using(var outline=Round(184,211,39,30,6))g.DrawPath(p,outline);
                    g.DrawEllipse(p,192,218,5,5);
                    g.DrawLines(p,new[]{new Point(186,237),new Point(197,228),new Point(202,232),new Point(211,224),new Point(222,235)});
                }
                Spark(g,222,208,13,teal);
                Spark(g,235,195,6,C(0xD48337));
                Caption(g,dropZone?"松开以预览":"把角色拖到这里",205,302,20,ink,true,true);
                Caption(g,"PNG 单图、ZIP 动作包或文件夹",205,338,14,muted,false,true);
                Caption(g,"建议使用透明背景",205,363,13,muted,false,true);
            }else{
                double seconds=clock.Elapsed.TotalSeconds;
                string displayed=SelectedPose;
                // Present a true pose rather than rotating the idle cutout.
                // The preview does not retain or dispose any of the borrowed bitmaps.
                var rect=new Rectangle(34,114,342,341);
                bool half=pack.Half;
                try{
                    pack.Half=SelectedHalf;
                    PoseRenderer.DrawPreview(g,rect,pack,displayed,seconds,SelectedHalf?null:draft);
                }finally{pack.Half=half;}
                Box(g,41,89,131,29,14,white);
                Box(g,53,100,7,7,3.5f,clock.IsRunning?teal:muted);
                string frame=PoseRenderer.Sample(pack,displayed,seconds).Split('-')[0];
                string name=frame=="left"||frame=="right"?"打字":frame=="happy"?"开心":frame=="feed"?"投喂":
                    frame=="blink"?"眨眼":frame=="walk1"||frame=="walk2"?"行走":names[Math.Max(0,Array.IndexOf(keys,frame))];
                if(draft!=null&&!SelectedHalf&&displayed=="auto")name=Rig.Names[draft.Motion==0?Rig.PreviewAction(seconds):draft.Motion];
                Caption(g,(SelectedPose=="auto"&&(draft==null||draft.Motion==0)?"自动 · ":"预览 · ")+name,67,103,13,ink,true);
                Caption(g,SelectedHalf?"半身比例":"全身比例",296,472,13,dark?white:muted);
            }
            g.Restore(saved);
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            Prepare(g);
            Box(g,.5f,.5f,W-1,H-1,20,paper,line);
            Box(g,24,16,40,40,13,teal);
            Spark(g,42,38,13,white);
            Spark(g,54,26,6,C(0xFFDB86));
            Caption(g,"形象与动作",77,36,22,ink,true);
            DrawStage(g);
            Caption(g,pack==null?"导入角色":pack.Name,406,96,19,ink,true,false,258);
            string summary=pack==null?"支持全身或半身形象":pack.Layers!=null?pack.Layers.Parts.Count+" 个分件   ·   "+(draft==null||SelectedHalf?"骨骼已关闭":"通用骨骼已绑定"):pack.Count+" 张素材   ·   "+poseCount+" 种可用姿势";
            Caption(g,summary,406,121,13.5f,muted);
            Caption(g,Quick?"常用动作":"选择姿势",406,212,16,ink,true);
            string hint=pack==null?"导入后可预览":Quick?"更多见骨骼工坊":pack.Layers!=null?"下方为独立姿势图":poseCount==7?"已解锁全部姿势":"灰色选项缺少图片";
            Caption(g,hint,686,212,13,muted,false,false,130);
            Box(g,24,522,W-48,1,.5f,line);
            if(Controls["actions"]==null)Caption(g,"保留原伙伴和成长记录",174,557,13.5f,muted);
        }
    }
}


