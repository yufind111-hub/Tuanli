using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Text;
using Tuanli;

internal static class PosePackTests {
    static void Check(bool ok,string name){
        if(!ok)throw new Exception("Failed "+name);
        Console.WriteLine("Pose pack OK "+name);
    }
    static bool Warning(PosePack p,string phrase){
        return string.Join(" ",p.Warnings).Contains(phrase);
    }
    static byte[] Picture(int w,int h,Action<Graphics> draw){
        using(var bitmap=new Bitmap(w,h,PixelFormat.Format32bppArgb))
        using(var output=new MemoryStream()){
            using(var g=Graphics.FromImage(bitmap))draw(g);
            bitmap.Save(output,ImageFormat.Png);
            return output.ToArray();
        }
    }
    static byte[] Indexed(){
        using(var bitmap=new Bitmap(32,32,PixelFormat.Format8bppIndexed))
        using(var output=new MemoryStream()){
            bitmap.Save(output,ImageFormat.Png);
            return output.ToArray();
        }
    }
    static void Zip(string path,params object[] files){
        using(var file=File.Create(path))
        using(var zip=new ZipArchive(file,ZipArchiveMode.Create)){
            for(int i=0;i<files.Length;i+=2){
                var bytes=files[i+1] as byte[] ?? Encoding.UTF8.GetBytes((string)files[i+1]);
                using(var stream=zip.CreateEntry((string)files[i]).Open())stream.Write(bytes,0,bytes.Length);
            }
        }
    }
    static void Reject(string path,string name){
        try{using(PosePack.Load(path)){}}
        catch(InvalidDataException){Console.WriteLine("Pose pack OK rejected "+name);return;}
        throw new Exception("Accepted "+name);
    }
    static void Fake(string file,byte[] png,string json,string name){
        Zip(file,"idle.png",png,"pack.json",json);
        Reject(file,name);
    }
    static void Run(string root){
        var full=Picture(400,400,g=>{
            g.FillRectangle(Brushes.Magenta,105,25,190,350);
            g.FillRectangle(Brushes.Pink,0,5,1,1);
            g.FillRectangle(Brushes.Pink,397,397,1,1);
        });
        string single=Path.Combine(root,"蔷薇半身.png");
        File.WriteAllBytes(single,full);
        using(var p=PosePack.Load(single)){
            Check(p.Name=="蔷薇半身"&&p.Count==1&&p.Half&&p.Has("idle")&&p.Preview==p.Frame("Idle"),"single PNG and half name");
            Check(p.Preview.Size==new Size(190,350)&&p.Preview.GetPixel(0,0).ToArgb()==Color.Magenta.ToArgb(),"transparent trim ignores isolated noise");
            Check(p.Frame("lie")==null&&!p.Has("lie")&&Warning(p,"默认图"),"no fake frames");
            using(File.Open(single,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
            Check(p.Preview.GetPixel(22,22).A==255,"PNG source released and preview detached");
            p.Dispose();
            Check(p.Count==0&&p.Preview==null,"dispose clears borrowed frames");
        }
        string file=Path.Combine(root,"poses.zip");
        string dir=Path.Combine(root,"directory");
        Directory.CreateDirectory(dir);
        var idle=Path.Combine(dir,"idle.png");
        File.WriteAllBytes(idle,full);
        string manifest=Path.Combine(dir,"pack.json");
        File.WriteAllText(manifest,"{\"name\":\"花语\",\"body\":\"full\"}",Encoding.UTF8);
        File.WriteAllBytes(Path.Combine(dir,"Sit.PNG"),Picture(1024,1536,g=>g.Clear(Color.White)));
        File.WriteAllBytes(Path.Combine(dir,"left.png"),Picture(300,300,g=>g.FillRectangle(Brushes.Green,0,34,150,200)));
        File.WriteAllBytes(Path.Combine(dir,"right.png"),Picture(300,300,g=>g.FillRectangle(Brushes.Green,50,34,240,200)));
        File.WriteAllBytes(Path.Combine(dir,"walk1.png"),full);
        using(var p=PosePack.Load(manifest)){
            Check(p.Count==5&&p.Has("sit")&&!p.Half&&p.Name=="花语","metadata and automatic frame names");
            Check(p.Frame("sit").Size==new Size(512,768)&&Warning(p,"透明背景"),"opaque padding and proportional resize");
            Check(Warning(p,"贴边")&&Warning(p,"宽高比")&&Warning(p,"walk2"),"edge, drift and missing pair warnings");
            Check(p.Unstable(""),"prevent mismatched typing frames alternating");
            string export=Path.Combine(root,"opaque.zip");
            p.SaveSnapshot(export);
            using(var reopened=PosePack.Load(export))
                Check(reopened.Frame("sit").Size==p.Frame("sit").Size&&Warning(reopened,"透明背景"),"opaque warning survives export");
        }
        using(var p=PosePack.Load(dir))Check(p.Preview.Height==350,"folder path");
        var sheet=Picture(601,500,g=>{
            g.FillRectangle(Brushes.Red,40,50,220,410);
            g.FillRectangle(Brushes.Blue,340,140,200,240);
        });
        string map="{\"name\":\"海棠\",\"body\":\"half\",\"frames\":{\"idle\":{\"file\":\"sheet.png\",\"x\":0,\"y\":0,\"w\":300,\"h\":500},"+
            "\"sit\":{\"file\":\"sheet.png\",\"x\":300,\"y\":80,\"w\":301,\"h\":400},\"prone\":\"extra.png\"}}";
        Zip(file,"新伙伴/pack.json",map,"新伙伴/sheet.png",sheet,"新伙伴/extra.png",full,
            "新伙伴/lie-left.png",full,"新伙伴/lie-right.png",full,"新伙伴/prone-right.png",full,
            "新伙伴/prone-left.png",full,"新伙伴/sit-left.png",full,"新伙伴/sit-right.png",full,
            "新伙伴/readme.txt","abc");
        using(var p=PosePack.Load(file)){
            Check(p.Count==9&&p.Name=="海棠"&&p.Half&&p.Has("lie-left")&&p.Has("prone-right"),"single wrapper, atlas, aliases, posture-specific typing");
            Check(p.Preview.Size==new Size(220,410)&&p.Frame("sit").Size==new Size(200,240),"each atlas region cropped separately");
            Check(p.Preview.GetPixel(0,0).R==255&&p.Frame("sit").GetPixel(0,0).B==255,"no bleed between cells");
            using(File.Open(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
            string saved=Path.Combine(root,"export.zip");
            p.Half=false;
            p.SaveSnapshot(saved);
            using(var zip=ZipFile.OpenRead(saved))
                Check(zip.Entries.Count==1+p.Count&&zip.GetEntry("idle.png")!=null&&zip.GetEntry("pack.json")!=null&&zip.GetEntry("sheet.png")==null&&zip.GetEntry("readme.txt")==null,"snapshot includes only accepted poses");
            bool refused=false;
            try{p.SaveSnapshot(saved);}catch(IOException){refused=true;}
            Check(refused,"snapshot never overwrites");
            using(var copy=PosePack.Load(saved)){
                Check(copy.Count==p.Count&&copy.Name==p.Name&&!copy.Half&&copy.Preview.Size==p.Preview.Size,"snapshot preserves name, edited body and dimensions");
                Check(!Warning(copy,"贴边")&&copy.Frame("sit").GetPixel(0,0).B==255&&copy.Frame("prone").Size==p.Frame("prone").Size,"snapshot margin avoids false clipping");
            }
        }
        Zip(file,"idle.png",Indexed());
        using(var p=PosePack.Load(file))Check(p.Count==1&&p.Preview.Width==32,"indexed PNG");
        Zip(file,"idle.png",full,"../other.png",full);
        Reject(file,"parent path");
        Zip(file,"idle.png",full,"IDLE.png",full);
        Reject(file,"duplicate zip member");
        Zip(file,"nested/idle.png",full,"other/sit.png",full);
        Reject(file,"different roots");
        Zip(file,"left.png",full);
        Reject(file,"no idle");
        Zip(file,"idle.png",Picture(180,200,g=>g.Clear(Color.Transparent)));
        Reject(file,"invisible image");
        Zip(file,"idle.png",new byte[32]);
        Reject(file,"non-PNG");
        var huge=(byte[])full.Clone();huge[16]=1;
        Zip(file,"idle.png",huge);
        Reject(file,"excessive dimensions before decode");
        Zip(file,"idle.png",full,"pack.json",new byte[65537]);
        Reject(file,"oversized JSON");
        Fake(file,full,"{\"body\":\"head\"}","invalid body");
        Fake(file,full,"{\"frames\":{\"idle\":\"../idle.png\"}}","path in manifest");
        Fake(file,full,"{\"frames\":{\"idle\":\"idle.png\",\"idle\":\"idle.png\"}}","duplicate JSON key");
        Fake(file,full,"{\"frames\":{\"idle\":\"idle.png\",\"idl\\u0065\":\"idle.png\"}}","escaped duplicate key");
        Fake(file,full,"{\"frames\":{\"idle\":{\"file\":\"idle.png\",\"x\":2147483647,\"y\":0,\"w\":1,\"h\":1}}}","overflowing region");
        Fake(file,full,"{\"frames\":{\"sit\":{\"file\":\"idle.png\",\"x\":0,\"y\":0,\"w\":200}}}","incomplete region");
        Fake(file,full,"{\"frames\":{\"idle\":{\"file\":\"idle.png\",\"x\":6,\"y\":5,\"w\":10,\"h\":10}}}","empty cell");
        Fake(file,full,"{\"frames\":{\"sit\":\"not-in-pack.png\"}}","missing declared file");
        Fake(file,full,"{\"frames\":{\"stii\":\"idle.png\"}}","unknown key");
    }
    static int Main(string[] args){
        try{
            string dir=Path.GetFullPath("build/pose-tests-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            Run(dir);
            foreach(var path in args){
                using(var p=PosePack.Load(path)){
                    Console.WriteLine(p.Name+" "+p.Count+" poses ("+p.Preview.Width+"x"+p.Preview.Height+")");
                    foreach(var key in PosePack.Keys)if(p.Has(key))Console.WriteLine(key+" "+p.Frame(key).Size);
                    foreach(var w in p.Warnings)Console.WriteLine("Warning: "+w);
                }
            }
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
