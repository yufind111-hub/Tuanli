using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using Tuanli;
class WalkContactsTests {
    static void Check(bool ok,string label){
        if(!ok)throw new Exception(label);
        Console.WriteLine("Contact OK "+label);
    }
    // Old-format in-place clip with two contacts and repeated exposure.
    static void Clip(string home,bool flip){
        var walks=Directory.CreateDirectory(Path.Combine(home,"Walks"));
        using(var f=File.Create(Path.Combine(walks.FullName,"sample.walk")))
        using(var z=new DeflateStream(f,CompressionLevel.Fastest))
        using(var writer=new BinaryWriter(z)){
            const int w=80,h=160,n=24;
            writer.Write(0x314B5754);writer.Write(w);writer.Write(h);writer.Write(n);
            writer.Write(1.0);writer.Write(0);writer.Write(n-1);writer.Write(flip);writer.Write(80);writer.Write(1);
            for(int frame=0;frame<n;frame++){
                int key=frame/2,x0=45-4*(key%6);
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    int u=flip?w-1-x:x;
                    bool leg=y>=90&&y<159&&u>=x0&&u<x0+12;
                    bool arm=y>40&&y<80&&u>key+8&&u<key+22;
                    writer.Write(leg||arm?unchecked((int)0xff448822):0);
                }
            }
            writer.Write(0x314B5754);
        }
    }
    [STAThread] static int Main(){
        try{
            string home=Path.GetFullPath(Path.Combine("build","contacts-"+Guid.NewGuid().ToString("N")));
            foreach(bool flip in new[]{false,true}){
                Clip(home,flip);
                using(var b=new Brain{Friend=Companion.Bee,Sound=false}){
                    b.SetMovie(VideoWalk.Load(home,"sample"));
                    var clip=b.WalkMovie;
                    Check(clip.Tracked&&clip.Contacts.Steps==2&&clip.Contacts.Frames.Length==12,"legacy file, two steps, duplicates, left="+flip);
                    double phase=0,total=0,previous=0;
                    for(int i=0;i<1000;i++){
                        double t=i*.005;
                        int index=clip.Index(t);
                        if(index%2!=0||clip.TravelAt(t)<previous)throw new Exception("pose order");
                        if(i>0&&clip.Index(t-.005)==index&&Math.Abs(clip.TravelAt(t)-previous)>1e-5)throw new Exception("slide during held pose");
                        previous=clip.TravelAt(t);
                        total+=clip.Advance(440,ref phase,.005,t);
                    }
                    Check(Math.Abs(total-400)<.001&&clip.Index(1)==0,"five loops travel exactly, no held-frame slip");
                    double worst=0;
                    foreach(int k in clip.Contacts.Frames){
                        if(clip.Index(clip.TimeOf(k))!=k)throw new Exception("seek");
                        double local=clip.TravelAt(clip.TimeOf(k))-(k/12)*40-(k%12/2)*8;
                        worst=Math.Max(worst,Math.Abs(local));
                    }
                    Check(worst<1.5,"planted shoe drift "+worst);
                    clip.Cycles=2;Check(!clip.Tracked,"inconsistent cycle count falls back");
                    clip.Cycles=1;clip.Last=10;Check(!clip.Tracked,"incomplete trim falls back");
                    clip.Last=23;Check(clip.Tracked,"restore full trim");
                    foreach(double dt in new[]{.01,1.0/30,.1}){
                        var route=new Trail();var area=new Rectangle(0,0,2200,800);var size=new Size(440,374);
                        var pt=new Point(200,426);
                        for(int i=0;i<(int)Math.Round(4/dt);i++)pt=route.Step(area,size,pt,b,dt);
                        Check(Math.Abs(pt.X-520)<=1&&Math.Abs(b.MovieTime-4)<.001&&b.Airborne==0,"desktop follows clip dt="+dt);
                    }
                    clip.Stabilize=false;VideoWalk.Store(home,"sample",clip);
                    using(var saved=VideoWalk.Load(home,"sample"))
                        Check(!saved.Stabilize&&!saved.Tracked&&saved.Index(.05)==1,"original playback opt-out persists");
                }
            }
            return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
