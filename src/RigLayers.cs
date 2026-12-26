using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Web.Script.Serialization;
using JsonObject=System.Collections.Generic.Dictionary<string,object>;

namespace Tuanli {
    // The canvas is the registration space for every joint and every piece.
    // Stack order is supplied by the artist. Multiple pieces can share a bone.
    internal sealed class RigLayers:IDisposable {
        internal static readonly string[] Bones={"body","head","leftUpperArm","leftForearm","rightUpperArm","rightForearm",
            "leftThigh","leftShin","rightThigh","rightShin","leftHand","rightHand","leftFoot","rightFoot","keyboard","mouse"};
        internal sealed class Piece {
            internal int bone,view;
            internal bool hideAtDesk;
            internal Rectangle dest;
            internal Bitmap texture;
        }
        internal readonly Size Canvas;
        internal readonly List<Piece> Parts=new List<Piece>();
        internal Rectangle Board,Mouse;
        internal int GroundY;
        internal int DeskForeshortening;
        internal bool DeskHandBacks;
        Bitmap hands;
        internal static readonly string[] Views={"front","mid","side","midRight","sideRight"};
        internal readonly int[] Masks=new int[5];
        internal bool Directional {get{return Masks[4]!=0;}}
        internal bool Turnable {get{return Masks[2]!=0;}}
        internal int SelectView(int bone,int target){
            return (Masks[target]&(1<<bone))!=0?target:0;
        }
        internal bool Seated;
        internal RigLayers(int w,int h){Canvas=new Size(w,h);GroundY=h;}
        public void Dispose(){
            foreach(var part in Parts)if(part.texture!=null)part.texture.Dispose();
            Parts.Clear();
            if(hands!=null){hands.Dispose();hands=null;}
        }
        internal void Paint(Graphics g,RectangleF area,RigMotion pose,int hiddenBones=0){
            var root=g.Save();
            try{
                g.TranslateTransform(area.Left,area.Top);
                g.ScaleTransform(area.Width/Canvas.Width,area.Height/Canvas.Height);
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                var walk=pose==null?null:pose.Turn;
                if(walk!=null&&walk.Mirror){g.TranslateTransform(Canvas.Width,0);g.ScaleTransform(-1,1);}
                bool dorsal=pose!=null&&pose.UseHandBacks;
                if(dorsal&&hands==null)hands=DeskHandArt.Sheet();
                foreach(var p in Parts){
                    if((hiddenBones&(1<<p.bone))!=0)continue;
                    if(p.view!=(walk==null?0:walk.Layer(this,p.bone)))continue;
                    if(p.hideAtDesk&&pose!=null&&pose.Desk)continue;
                    if(p.bone>=14&&(pose==null||!pose.Desk))continue;
                    if(dorsal){
                        if(p.bone==10||p.bone==11)continue;
                        // Tuck each wrist under its own cuff, even during the mouse reach.
                        if(p.bone==3||p.bone==5){
                            var handState=g.Save();
                            DeskHandArt.Draw(g,hands,pose.HandBacks[(p.bone-3)/2]);
                            g.Restore(handState);
                        }
                    }
                    var saved=g.Save();
                    if(walk!=null)walk.Bones[p.bone].ApplyTo(g);
                    else if(pose!=null&&pose.DeskBones!=null)pose.DeskTexture(p.bone).ApplyTo(g);
                    else if(pose!=null){
                        var transform=pose.Bone[p.bone];
                        g.TranslateTransform(transform.X,transform.Y);
                        if(transform.Angle!=0)g.RotateTransform(transform.Angle*57.29578f);
                    }
                    var texture=p.texture;
                    g.DrawImage(texture,p.dest,0,0,texture.Width,texture.Height,GraphicsUnit.Pixel);
                    g.Restore(saved);
                }
            }finally{g.Restore(root);}
        }
        // Some packs paint the whole boot onto the shin, with no ankle
        // joint. In that case aim near the sole, not the painted ankle.
        internal float BootBottom(bool right){
            int shin=right?9:7,shoe=right?13:12;
            int bottom=0;
            foreach(var part in Parts){
                if(part.bone==shoe)return 0;
                if(part.bone==shin)bottom=Math.Max(bottom,part.dest.Bottom);
            }
            return Math.Min(bottom,Canvas.Height);
        }
        internal Bitmap Idle(){
            var bitmap=new Bitmap(Canvas.Width,Canvas.Height,PixelFormat.Format32bppPArgb);
            try{using(var g=Graphics.FromImage(bitmap))Paint(g,new Rectangle(Point.Empty,Canvas),null);return bitmap;}
            catch{bitmap.Dispose();throw;}
        }
        internal string Snapshot(ZipArchive zip,string name){
            var layers=new List<object>();
            foreach(var p in Parts){
                string file="layer-"+layers.Count.ToString("D2")+".png";
                using(var png=new MemoryStream()){
                    p.texture.Save(png,ImageFormat.Png);
                    using(var entry=zip.CreateEntry(file,CompressionLevel.NoCompression).Open())png.WriteTo(entry);
                }
                var d=p.dest;
                layers.Add(new{bone=Bones[p.bone],view=Views[p.view],file=file,hideAtDesk=p.hideAtDesk,left=d.Left,top=d.Top,width=d.Width,height=d.Height});
            }
            return new JavaScriptSerializer().Serialize(new{name=name,body="full",deskForeshortening=DeskForeshortening,deskHandBacks=DeskHandBacks,groundY=GroundY,canvas=new[]{Canvas.Width,Canvas.Height},layers=layers});
        }
    }

    internal sealed partial class PosePack {
        internal RigLayers Layers {get;private set;}
        void ReadLayers(JsonObject info){
            object value;
            if(!info.TryGetValue("layers",out value))return;
            var rows=value as IList;
            var canvas=info.TryGetValue("canvas",out value)?value as IList:null;
            if(Half||canvas==null||canvas.Count!=2||!(canvas[0] is int)||!(canvas[1] is int))
                throw Error("分层角色需要全身画布，请在 canvas 中填写宽和高。");
            int w=(int)canvas[0],h=(int)canvas[1];
            if(w<64||h<64||w>2048||h>2048||rows==null||rows.Count<1||rows.Count>48)
                throw Error("画布边长为 64–2048 像素，图层数量为 1–48。");
            Layers=new RigLayers(w,h);
            if(info.TryGetValue("deskForeshortening",out value)){
                if(!(value is int)||(int)value<0||(int)value>40)throw Error("键鼠透视缩短比例应是 0–40 之间的整数。");
                Layers.DeskForeshortening=(int)value;
            }
            if(info.TryGetValue("deskHandBacks",out value)){
                if(!(value is bool))throw Error("deskHandBacks 应填写 true 或 false。");
                Layers.DeskHandBacks=(bool)value;
            }
            if(info.ContainsKey("groundY")){
                int y=Number(info,"groundY");
                if(y<h*.75||y>h)throw Error("脚底基线 groundY 应在画布底部四分之一内。");
                Layers.GroundY=y;
            }
            layerRows=rows;
        }
        IList layerRows;
        void GroupLayers(Sources files,Dictionary<string,List<Piece>> groups){
            bool torso=false;
            foreach(object row in layerRows){
                var item=row as JsonObject;
                object data;
                if(item==null||!item.TryGetValue("bone",out data)||!(data is string))throw Error("分件缺少骨骼名。");
                int index=Array.IndexOf(RigLayers.Bones,(string)data);
                if(index<0)throw Error("不支持的骨骼名「"+Title((string)data)+"」。");
                int view=item.TryGetValue("view",out data)?Array.IndexOf(RigLayers.Views,data as string):0;
                if(view<0||view>0&&(index>=14||(view==1||view==3)&&index>1))throw Error("无效的视角。mid 仅适用于头身，键鼠仅可用 front。");
                Layers.Masks[view]|=1<<index;
                if(index==0&&view==0)torso=true;
                string file=item.TryGetValue("file",out data)?data as string:null;
                if(!SimpleName(file)||!file.EndsWith(".png",StringComparison.OrdinalIgnoreCase)||!files.Items.ContainsKey(file))
                    throw Error("图层需要同目录下的 PNG 文件。");
                var dest=new Rectangle(Point.Empty,Layers.Canvas);
                if(item.ContainsKey("left")||item.ContainsKey("top")||item.ContainsKey("width")||item.ContainsKey("height"))
                    dest=new Rectangle(Number(item,"left"),Number(item,"top"),Number(item,"width"),Number(item,"height"));
                if(dest.X<0||dest.Y<0||dest.Width<=0||dest.Height<=0||dest.Width>Layers.Canvas.Width-dest.X||dest.Height>Layers.Canvas.Height-dest.Y)
                    throw Error("分件超出角色画布，请检查 left、top、width、height。");
                var part=new RigLayers.Piece{bone=index,view=view,dest=dest};
                if(item.TryGetValue("hideAtDesk",out data)){
                    if(!(data is bool)||index>=14&&(bool)data)throw Error("hideAtDesk 用于角色分件，请填写 true 或 false。");
                    part.hideAtDesk=(bool)data;
                    Layers.Seated|=part.hideAtDesk&&index>=6&&index<=9;
                }
                if(index==14)Layers.Board=dest;
                if(index==15)Layers.Mouse=dest;
                Layers.Parts.Add(part);
                var piece=new Piece{Key=RigLayers.Bones[index],Layer=part};
                if(item.ContainsKey("x")||item.ContainsKey("y")||item.ContainsKey("w")||item.ContainsKey("h"))
                    piece.Area=new Rectangle(Number(item,"x"),Number(item,"y"),Number(item,"w"),Number(item,"h"));
                List<Piece> batch;
                if(!groups.TryGetValue(file,out batch))groups.Add(file,batch=new List<Piece>());
                batch.Add(piece);
            }
            if(!torso)throw Error("至少需要一个 body 躯干图层。");
            if((Layers.Masks[1]|Layers.Masks[2])!=0){
                if((Layers.Masks[2]&1)==0||(Layers.Masks[0]&16383)!=((Layers.Masks[0]|Layers.Masks[1]|Layers.Masks[2])&16383))
                    throw Error("侧身行走需要 side 躯干，并为侧身分件提供对应的正面图层。");
                if((Layers.Masks[0]&2)!=0&&(Layers.Masks[2]&2)==0)
                    throw Error("独立头部需要提供 side 视角的头部。");
            }
            if((Layers.Masks[3]|Layers.Masks[4])!=0){
                if(Layers.Masks[3]!=3||Layers.Masks[4]!=16383||Layers.Masks[1]!=3||Layers.Masks[2]!=16383)
                    throw Error("双向角色需包含左右两套完整侧身与转身头身图层。");
            }else if(layerRows.Count>32)throw Error("单向角色最多 32 个图层。");
            layerRows=null;
        }
        void FinishRig(Sources files){
            Func<byte[]> read;
            if(files.Items.TryGetValue("skeleton.rig.json",out read)){
                var bytes=read();
                string json=new UTF8Encoding(false,true).GetString(bytes).TrimStart('\ufeff');
                Skeleton=Rig.Decode(json);
                if(Skeleton==null)throw Error("skeleton.rig.json 中的关节或动作无效。");
            }
            if(Layers==null)return;
            if(!Has("idle"))frames.Add("idle",Layers.Idle());
            if(Preview.Size!=Layers.Canvas)throw Error("分层角色的 idle.png 应与 canvas 一样大，也可不提供。");
            if(Skeleton==null)Skeleton=Rig.Fit(Preview);
        }
    }
}
