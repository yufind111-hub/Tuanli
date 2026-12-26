using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using JsonObject=System.Collections.Generic.Dictionary<string,object>;

namespace Tuanli {
    // A pack never owns the source file. Frames are detached from their
    // streams at load time and borrowed by the renderer for the pack lifetime.
    internal sealed partial class PosePack : IDisposable {
        internal static readonly string[] Keys={
            "idle","sit","lie","prone","type","left","right","tap","wave","happy",
            "blink","feed","walk1","walk2","sit-left","sit-right","lie-left","lie-right","prone-left","prone-right"
        };
        // Optional full images aligned to idle. Preserve the original action list for guides and existing packs.
        internal static readonly string[] FaceKeys={"talk","face-joy","face-sulky","face-shy","face-angry","face-plead","face-proud",
            "face-sleepy","face-hungry","face-surprise","face-sad","face-deadpan","face-love"};
        static readonly string[] AllKeys=new List<string>(Keys).Concat(FaceKeys).ToArray();
        internal string SourcePath {get;private set;}
        internal string CharacterKey {get;set;}
        internal string Name {get;private set;}
        internal bool Half {get;set;}
        internal string[] Warnings {get;private set;}
        internal int Count {get{return frames.Count;}}
        internal Rig Skeleton {get;set;}
        internal Bitmap Preview {get{return Frame("idle");}}
        readonly Dictionary<string,Bitmap> frames=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase);
        internal bool Has(string key){return key!=null && frames.ContainsKey(key);}
        readonly HashSet<string> unstable=new HashSet<string>(StringComparer.Ordinal);
        internal bool Unstable(string group){return unstable.Contains(group);}
        internal Bitmap Frame(string key){
            Bitmap image;
            return key!=null && frames.TryGetValue(key,out image)?image:null;
        }
        public void Dispose(){
            if(Skeleton!=null)Skeleton.Dispose();
            if(Layers!=null)Layers.Dispose();
            foreach(Bitmap image in frames.Values)image.Dispose();
            frames.Clear();
        }

        // Save only the validated, decoded poses. Never copy a source archive,
        // arbitrary JSON or unrelated files into the local library.
        internal void SaveSnapshot(string zipPath){
            if(Preview==null)throw new ObjectDisposedException("PosePack");
            using(var output=new FileStream(zipPath,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var zip=new ZipArchive(output,ZipArchiveMode.Create)){
                if(Skeleton!=null)using(var rig=new StreamWriter(zip.CreateEntry("skeleton.rig.json").Open(),new UTF8Encoding(false)))rig.Write(Skeleton.Encode());
                string metadata=Layers!=null?Layers.Snapshot(zip,Name):new JavaScriptSerializer().Serialize(new{name=Name,body=Half?"half":"full"});
                using(var writer=new StreamWriter(zip.CreateEntry("pack.json").Open(),new UTF8Encoding(false)))writer.Write(metadata);
                foreach(string key in AllKeys){
                    var source=Frame(key);
                    if(source==null)continue;
                    using(var png=new MemoryStream()){
                        if(opaque.Contains(key)||Layers!=null&&key=="idle")source.Save(png,ImageFormat.Png);
                        else{
                            // A tight, trimmed crop needs a fresh transparent
                            // margin so a reloaded frame does not look cut off.
                            using(var padded=new Bitmap(source.Width+4,source.Height+4,PixelFormat.Format32bppPArgb)){
                                using(var g=Graphics.FromImage(padded)){
                                    g.CompositingMode=CompositingMode.SourceCopy;
                                    g.DrawImageUnscaled(source,2,2);
                                }
                                padded.Save(png,ImageFormat.Png);
                            }
                        }
                        using(var entry=zip.CreateEntry(key+".png",CompressionLevel.NoCompression).Open())png.WriteTo(entry);
                    }
                }
            }
        }

        const int MaxEntries=96, MaxPngBytes=24*1024*1024, MaxBytes=96*1024*1024, MaxJson=65536;
        const long MaxPixels=4096L*4096;
        const int MaxEdge=768;
        static readonly StringComparer Compare=StringComparer.OrdinalIgnoreCase;
        readonly List<string> opaque=new List<string>(), clipped=new List<string>(), small=new List<string>();
        long decodedPixels, croppedPixels;

        PosePack(string path,string label){
            SourcePath=path;
            Name=Title(label);
            Half=label.Contains("半身") || label.StartsWith("half",StringComparison.OrdinalIgnoreCase) ||
                label.EndsWith("-half",StringComparison.OrdinalIgnoreCase) || label.EndsWith("_half",StringComparison.OrdinalIgnoreCase);
        }
        static string Title(string label){
            var chars=new StringBuilder();
            foreach(char ch in label)if(!char.IsControl(ch))chars.Append(ch);
            string name=chars.ToString().Trim();
            if(name.Length==0)return "新伙伴";
            if(name.Length>24)name=name.Substring(0,char.IsHighSurrogate(name[23])?23:24);
            return name;
        }
        static InvalidDataException Error(string message){return new InvalidDataException(message);}

        internal static PosePack BuiltInWalk(){
            using(var stream=typeof(PosePack).Assembly.GetManifestResourceStream("bao-walk.zip")){
                if(stream==null)return null;
                var pack=new PosePack(null,"豆包");
                try{pack.ReadArchive(stream,new Sources());return pack;}
                catch{pack.Dispose();throw;}
            }
        }
        void ReadArchive(Stream input,Sources files){
            if(input.Length>MaxBytes)throw Error("动作 ZIP 不能超过 96 MB。");
            using(var archive=new ZipArchive(input,ZipArchiveMode.Read)){
                if(archive.Entries.Count>MaxEntries)throw Error("动作 ZIP 最多包含 96 个条目。");
                string prefix=null;
                foreach(ZipArchiveEntry item in archive.Entries){
                    string file=item.FullName.Replace('\\','/');
                    if(file.StartsWith("__MACOSX/",StringComparison.OrdinalIgnoreCase))continue;
                    string[] parts=file.Split('/');
                    for(int i=0;i<parts.Length;i++){
                        if(i==parts.Length-1 && parts[i].Length==0)continue;
                        if(!SimpleName(parts[i]))throw Error("动作 ZIP 包含无效的文件路径。");
                    }
                    string leaf=parts[parts.Length-1];
                    if(!Material(leaf)||leaf.StartsWith("._",StringComparison.Ordinal))continue;
                    string root=parts.Length==1?"":parts[0];
                    if(parts.Length>2 || (prefix!=null&&!Compare.Equals(root,prefix)))
                        throw Error("请把 pack.json 和所有 PNG 放在同一层目录，再压缩。");
                    prefix=root;
                    files.Add(leaf,item.Length,item.Open);
                }
                Build(files);
            }
        }
        internal static PosePack Load(string path){
            if(string.IsNullOrWhiteSpace(path))throw Error("请选择角色 PNG、动作 ZIP 或素材文件夹。");
            path=Path.GetFullPath(path);
            bool folder=Directory.Exists(path);
            if(!folder&&!File.Exists(path))throw Error("没有找到角色文件，请重新选择。");
            string ext=Path.GetExtension(path);
            if(!folder&&Compare.Equals(Path.GetFileName(path),"pack.json")){
                path=Path.GetDirectoryName(path);folder=true;
            }
            var pack=new PosePack(path,folder?new DirectoryInfo(path).Name:Path.GetFileNameWithoutExtension(path));
            try{
                var files=new Sources();
                if(folder){
                    foreach(string f in Directory.EnumerateFiles(path)){
                        string file=Path.GetFileName(f);
                        if(!Material(file))continue;
                        var info=new FileInfo(f);
                        if((info.Attributes&FileAttributes.ReparsePoint)!=0)throw Error("请使用本地素材文件，不要使用符号链接。");
                        files.Add(file,info.Length,()=>info.OpenRead());
                    }
                    pack.Build(files);
                }else if(Compare.Equals(ext,".png")){
                    files.Add("idle.png",new FileInfo(path).Length,()=>File.OpenRead(path));
                    pack.Build(files);
                }else if(Compare.Equals(ext,".zip")){
                    using(var input=File.OpenRead(path)){
                        pack.ReadArchive(input,files);
                    }
                }else throw Error("请使用 PNG、ZIP 或包含 idle.png 的文件夹。");
                return pack;
            }catch{
                pack.Dispose();throw;
            }
        }

        static bool SimpleName(string name){
            return !string.IsNullOrWhiteSpace(name) && name.Length<=255 && name.Trim()==name &&
                   !name.EndsWith(".",StringComparison.Ordinal) && name.IndexOfAny(Path.GetInvalidFileNameChars())<0;
        }
        static bool Material(string name){
            return Compare.Equals(name,"skeleton.rig.json")||Compare.Equals(name,"pack.json")||name.EndsWith(".png",StringComparison.OrdinalIgnoreCase);
        }
        // Only names in this index can be opened. No file name from JSON or
        // from inside a ZIP is used to create a path on the host.
        sealed class Sources {
            internal readonly Dictionary<string,Func<byte[]>> Items=new Dictionary<string,Func<byte[]>>(Compare);
            long total;
            internal void Add(string name,long length,Func<Stream> open){
                if(!SimpleName(name))throw Error("素材文件名无效。");
                if(Items.ContainsKey(name))throw Error("动作包内有重名素材「"+name+"」。");
                if(Compare.Equals(name,"skeleton.rig.json")&&length>8192)throw Error("骨架文件最大为 8 KB。");
                bool json=Compare.Equals(name,"pack.json");
                if(length<=0||length>(json?MaxJson:MaxPngBytes))
                    throw Error(json?"pack.json 不能为空，最大 64 KB。":"PNG 不能为空，单张最大 24 MB。");
                total+=length;
                if(total>MaxBytes||Items.Count>=MaxEntries)throw Error("动作素材最多 96 项，合计不超过 96 MB。");
                Items.Add(name,delegate{
                    var bytes=new byte[(int)length];
                    using(var stream=open()){
                        int read=0;
                        while(read<bytes.Length){
                            int n=stream.Read(bytes,read,bytes.Length-read);
                            if(n==0)throw Error("素材未完整读取，请重新导入。");
                            read+=n;
                        }
                        if(stream.ReadByte()!=-1)throw Error("素材长度已改变，请重新导入。");
                    }
                    return bytes;
                });
            }
        }
        sealed class Piece {
            internal string Key;
            internal Rectangle? Area;
            internal RigLayers.Piece Layer;
        }
        static int Number(JsonObject row,string field){
            object value;
            if(!row.TryGetValue(field,out value)||!(value is int))throw Error("图集坐标 x、y、w、h 必须是整数。");
            return (int)value;
        }
        // JavaScriptSerializer normally drops earlier duplicate properties.
        // Reject them to avoid silently replacing one action with another.
        static void RejectDuplicates(string text,JavaScriptSerializer json){
            var scope=new Stack<HashSet<string>>();
            for(int i=0;i<text.Length;i++){
                if(text[i]=='{'){
                    if(scope.Count>=10)throw Error("pack.json 层级过多。");
                    scope.Push(new HashSet<string>(Compare));
                }else if(text[i]=='}'){
                    if(scope.Count>0)scope.Pop();
                }else if(text[i]=='"'){
                    int begin=i;
                    while(++i<text.Length && text[i]!='"')if(text[i]=='\\')i++;
                    int next=i+1;
                    while(next<text.Length&&char.IsWhiteSpace(text[next]))next++;
                    if(next<text.Length&&text[next]==':'&&scope.Count>0){
                        string key=json.Deserialize<string>(text.Substring(begin,i-begin+1));
                        if(!scope.Peek().Add(key))throw Error("pack.json 有重复的动作或字段。");
                    }
                }
            }
        }
        JsonObject ReadManifest(byte[] data){
            try{
                int bom=data.Length>=3 && data[0]==239 && data[1]==187 && data[2]==191?3:0;
                string text=new UTF8Encoding(false,true).GetString(data,bom,data.Length-bom);
                var parser=new JavaScriptSerializer{MaxJsonLength=MaxJson,RecursionLimit=10};
                RejectDuplicates(text,parser);
                var info=parser.DeserializeObject(text) as JsonObject;
                if(info==null)throw Error("pack.json 须包含角色信息。");
                object obj;
                if(info.TryGetValue("name",out obj)){
                    if(!(obj is string))throw Error("角色名称 name 必须是文字。");
                    Name=Title((string)obj);
                }
                if(info.TryGetValue("body",out obj)){
                    string body=obj as string;
                    if(body!="full"&&body!="half")throw Error("body 请填 full（全身）或 half（半身）。");
                    Half=body=="half";
                }
                ReadLayers(info);
                if(!info.TryGetValue("frames",out obj))return new JsonObject();
                var mapping=obj as JsonObject;
                if(mapping==null)throw Error("frames 必须是动作名与素材位置的对应表。");
                foreach(var key in mapping.Keys)if(Array.IndexOf(AllKeys,key)<0)throw Error("未知动作名「"+Title(key)+"」，请检查拼写。");
                return mapping;
            }catch(InvalidDataException){throw;}
            catch(Exception e){throw new InvalidDataException("pack.json 格式有误，请检查 UTF-8 编码及 JSON 语法。",e);}
        }
        void Build(Sources files){
            var map=files.Items.ContainsKey("pack.json")?ReadManifest(files.Items["pack.json"]()):new JsonObject();
            var grouped=new Dictionary<string,List<Piece>>(Compare);
            foreach(string key in AllKeys){
                string file=key+".png";
                var piece=new Piece{Key=key};
                object entry;
                if(map.TryGetValue(key,out entry)){
                    var row=entry as JsonObject;
                    if(row==null)file=entry as string;
                    else{
                        object value;
                        file=row.TryGetValue("file",out value)?value as string:null;
                        if(row.ContainsKey("x")||row.ContainsKey("y")||row.ContainsKey("w")||row.ContainsKey("h"))
                            piece.Area=new Rectangle(Number(row,"x"),Number(row,"y"),Number(row,"w"),Number(row,"h"));
                    }
                    if(!SimpleName(file)||!file.EndsWith(".png",StringComparison.OrdinalIgnoreCase)||!files.Items.ContainsKey(file))
                        throw Error("动作「"+key+"」需要同目录下存在的 PNG。");
                }else if(!files.Items.ContainsKey(file)){
                    if(key=="idle"&&Layers==null)throw Error("缺少默认形象。请添加 idle.png，或在 pack.json 中指定 idle。");
                    continue;
                }
                List<Piece> pieces;
                if(!grouped.TryGetValue(file,out pieces))grouped.Add(file,pieces=new List<Piece>());
                pieces.Add(piece);
            }
            if(Layers!=null)GroupLayers(files,grouped);
            foreach(var group in grouped)Decode(files.Items[group.Key](),group.Value);
            FinishRig(files);
            Warnings=Diagnostics();
        }

        static uint Read32(byte[] d,int i){return ((uint)d[i]<<24)|((uint)d[i+1]<<16)|((uint)d[i+2]<<8)|d[i+3];}
        void Decode(byte[] data,List<Piece> pieces){
            if(data.Length<33||Read32(data,0)!=0x89504e47||Read32(data,4)!=0x0d0a1a0a||
               Read32(data,8)!=13||Read32(data,12)!=0x49484452)
                throw Error("素材不是有效的 PNG，请重新导出。");
            uint w=Read32(data,16),h=Read32(data,20);
            if(w<1||h<1||w>8192||h>8192||(long)w*h>MaxPixels)
                throw Error("PNG 单边最多 8192 像素，总像素不能超过 4096 × 4096。");
            decodedPixels+=(long)w*h;
            if(decodedPixels>MaxPixels*4)throw Error("素材总像素过多，请缩小单帧或图集。");
            try{
                using(var input=new MemoryStream(data,false))
                using(var png=new Bitmap(input)){
                    if(png.Width!=w||png.Height!=h)throw Error("PNG 尺寸与文件头不一致。");
                    foreach(Piece piece in pieces){
                        Rectangle window=piece.Area??new Rectangle(0,0,png.Width,png.Height);
                        if(window.X<0||window.Y<0||window.Width<1||window.Height<1||
                           window.Width>png.Width-window.X||window.Height>png.Height-window.Y)
                            throw Error("动作「"+piece.Key+"」的取图范围超出了 PNG 边界。");
                        croppedPixels+=(long)window.Width*window.Height;
                        if(croppedPixels>MaxPixels*6)throw Error("图集重复取图过多，请缩小帧尺寸。");
                        if(piece.Layer!=null){
                            var bounds=Measure(png,window,piece.Key,Layers.Turnable);
                            // Spare the live compositor from rotating full transparent canvases.
                            // Shift the destination by the same integer amount to preserve registration.
                            if(Layers.Turnable&&piece.Layer.bone<14&&window.Size==piece.Layer.dest.Size){
                                bounds.Inflate(2,2);bounds.Intersect(window);
                                piece.Layer.dest=new Rectangle(piece.Layer.dest.Left+bounds.Left-window.Left,
                                    piece.Layer.dest.Top+bounds.Top-window.Top,bounds.Width,bounds.Height);
                                window=bounds;
                            }
                            piece.Layer.texture=Copy(png,window);
                            continue;
                        }
                        if(Layers!=null&&piece.Key=="idle"){
                            if(window.Size!=Layers.Canvas)throw Error("默认图尺寸应与分层画布一致。");
                            frames.Add("idle",png.Clone(window,PixelFormat.Format32bppPArgb));
                            continue;
                        }
                        Rectangle body=Measure(png,window,piece.Key);
                        Bitmap frame=Copy(png,body);
                        if(Math.Max(frame.Width,frame.Height)<160)small.Add(piece.Key);
                        frames.Add(piece.Key,frame);
                    }
                }
            }catch(InvalidDataException){throw;}
            catch(Exception e){throw new InvalidDataException("PNG 解码失败，请检查文件是否损坏。",e);}
        }

        // Keep fine opaque tips attached to the silhouette. Ignore isolated
        // specks only if a transparent gap separates them from the rest.
        static int Edge(int[] counts,int total,bool reverse){
            int skip=Math.Min(64,total/2000),length=counts.Length,first=-1,seen=0,blank=0;
            for(int k=0;k<length;k++){
                int i=reverse?length-1-k:k;
                if(counts[i]==0){
                    if(++blank>=2)first=-1;
                    continue;
                }
                if(first<0)first=i;
                blank=0;
                seen+=counts[i];
                if(seen>skip)return first;
            }
            return 0;
        }
        Rectangle Measure(Bitmap src,Rectangle tile,string key,bool includeFaint=false){
            int w=tile.Width,h=tile.Height,total=0;
            bool strongEdge=false;
            var xs=new int[w];var ys=new int[h];var line=new byte[w*4];
            var bits=src.LockBits(tile,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try{
                for(int y=0;y<h;y++){
                    Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),line,0,line.Length);
                    for(int x=0;x<w;x++){
                        if(line[x*4+3]<(includeFaint?1:12))continue;
                        if((x==0||x==w-1||y==0||y==h-1)&&line[x*4+3]>=40)strongEdge=true;
                        xs[x]++;ys[y]++;total++;
                    }
                }
            }finally{src.UnlockBits(bits);}
            if(total==0)throw Error("动作「"+key+"」完全透明，请检查图集坐标。");
            if(total==w*h){opaque.Add(key);return tile;}
            if(includeFaint){
                int x0=Array.FindIndex(xs,n=>n>0),x1=Array.FindLastIndex(xs,n=>n>0);
                int y0=Array.FindIndex(ys,n=>n>0),y1=Array.FindLastIndex(ys,n=>n>0);
                if(strongEdge)clipped.Add(key);
                return new Rectangle(tile.X+x0,tile.Y+y0,x1-x0+1,y1-y0+1);
            }
            int left=Edge(xs,total,false),right=Edge(xs,total,true);
            int top=Edge(ys,total,false),bottom=Edge(ys,total,true);
            if(strongEdge&&(left==0||top==0||right==w-1||bottom==h-1))clipped.Add(key);
            return new Rectangle(tile.X+left,tile.Y+top,right-left+1,bottom-top+1);
        }
        static Bitmap Copy(Bitmap src,Rectangle area){
            double scale=Math.Min(1,MaxEdge/(double)Math.Max(area.Width,area.Height));
            var result=new Bitmap(Math.Max(1,(int)Math.Round(area.Width*scale)),Math.Max(1,(int)Math.Round(area.Height*scale)),PixelFormat.Format32bppPArgb);
            try{
                // Isolate the tile first so that bicubic sampling cannot pull
                // a neighboring pose into the edge of this one.
                using(var tile=src.Clone(area,PixelFormat.Format32bppArgb))
                using(var g=Graphics.FromImage(result))
                using(var attr=new ImageAttributes()){
                    g.CompositingMode=CompositingMode.SourceCopy;
                    g.InterpolationMode=scale<1?InterpolationMode.HighQualityBicubic:InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    attr.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(tile,new Rectangle(0,0,result.Width,result.Height),0,0,tile.Width,tile.Height,GraphicsUnit.Pixel,attr);
                }
                return result;
            }catch{result.Dispose();throw;}
        }

        static string ListNames(List<string> ids){
            if(ids.Count<=3)return String.Join("、",ids);
            return String.Join("、",ids.GetRange(0,2))+" 等 "+ids.Count+" 帧";
        }
        string[] Diagnostics(){
            var issues=new List<string>();
            if(opaque.Count>0)issues.Add(ListNames(opaque)+" 无透明背景，会显示整块底色。");
            if(clipped.Count>0)issues.Add(ListNames(clipped)+" 贴边，请检查耳尖、发梢和袖口。");
            if(small.Count>0)issues.Add(ListNames(small)+" 分辨率偏低，放大可能模糊。");
            foreach(string key in FaceKeys){
                if(!Has(key))continue;
                var frame=Frame(key);
                double ratio=(double)frame.Width*Preview.Height/(frame.Height*Preview.Width);
                if(Math.Max(ratio,1/ratio)>1.04){
                    unstable.Add(key);issues.Add(key+" 与 idle 比例不一致，已暂停此表情。");
                }
            }
            if(Layers!=null&&Count==1)return issues.ToArray();
            if(Count==1)issues.Add("仅有默认图。可在骨骼工坊自动定位关节，或补充独立姿势。");
            else{
                var missing=new List<string>();
                foreach(string id in new[]{"sit","lie","prone"})if(!Has(id))missing.Add(id);
                if(missing.Count>0)issues.Add("未提供 "+ListNames(missing)+"，仅使用已有姿势。");
                var mismatch=new List<string>();var partial=new List<string>();
                bool typing=false;
                foreach(string prefix in new[]{"","sit-","lie-","prone-"}){
                    string a=prefix+"left",b=prefix+"right";
                    if(Has(a)||Has(b))typing=true;
                    if(Has(a)!=Has(b)){partial.Add(Has(a)?b:a);continue;}
                    if(!Has(a))continue;
                    var left=Frame(a);var right=Frame(b);
                    double ratio=(double)left.Width*right.Height/(left.Height*right.Width);
                    if(Math.Max(ratio,1/ratio)>1.09){
                        mismatch.Add(a+"/"+b);unstable.Add(prefix);
                    }
                }
                if(partial.Count>0)issues.Add("缺少配对按键帧 "+ListNames(partial)+"。");
                if(mismatch.Count>0)issues.Add(ListNames(mismatch)+" 宽高比差异较大，已暂停这组帧的交替，建议重新对齐。");
                if(!typing&&Layers==null)issues.Add("未提供左右按键帧，无法交替敲键。");
                if(Has("walk1")!=Has("walk2"))issues.Add("行走帧需要 walk1 和 walk2 配对。");
            }
            return issues.ToArray();
        }
    }
}


