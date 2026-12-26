using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using Tuanli;
class VideoWalkTests {
    static void Require(bool ok,string text){
        if(!ok)throw new Exception(text);
        Console.WriteLine("Walk movie OK "+text);
    }
    static int Center(Bitmap image){
        long x=0,n=0;
        for(int j=0;j<image.Height;j+=2)for(int i=0;i<image.Width;i+=2){
            var c=image.GetPixel(i,j);
            if(c.A<150)continue;
            if(c.G>c.R+60&&c.G>c.B+60)throw new Exception("green leak");
            x+=i;n++;
        }
        if(n<400)throw new Exception("no silhouette");
        return (int)(x/n);
    }
    static void Capture(Form view,string file){
        using(var img=new Bitmap(view.Width,view.Height)){
            view.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));
            img.Save("build/"+file+".png",System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    [STAThread]static int Main(){
        try{
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string home=Path.GetFullPath(Path.Combine("build","walk-"+Guid.NewGuid().ToString("N")));
            string path="tests/WalkTest.mp4";
            using(var ui=new WalkStudio(home,"bee","豆包",false)){
                ui.Opacity=0;ui.Show();Application.DoEvents();
                foreach(Control child in ui.Controls)
                    if(!ui.ClientRectangle.Contains(child.Bounds))throw new Exception("outside panel "+child.Name);
                Capture(ui,"walk-empty");
                string demo="build/Doubao-Walk-Green.mp4";
                var import=ui.Import(File.Exists(demo)?demo:path);
                while(!import.IsCompleted){Application.DoEvents();Thread.Sleep(8);}
                import.GetAwaiter().GetResult();
                Require(ui.Controls["apply"].Enabled,"native decoder and green screen");
                ((Button)ui.Controls["play"]).PerformClick();
                Capture(ui,"walk-preview");
                ((CheckBox)ui.Controls["dark"]).Checked=true;
                ((CheckBox)ui.Controls["reverse"]).Checked=true;
                ((NumericUpDown)ui.Controls["first"]).Value=3;
                Capture(ui,"walk-reverse");
                ((Button)ui.Controls["apply"]).PerformClick();
                using(var result=ui.TakeResult())Require(result!=null&&result.First==2,"commit");
            }
            using(var saved=VideoWalk.Load(home,"bee"))Require(saved.First==2&&VideoWalk.Load(home,"cat")==null,"selection persisted per character");
            using(var b=new Brain{Friend=Companion.Bee,Sound=false})
            using(var art=new CatArt())
            using(var canvas=new Bitmap(440,374))
            using(var g=Graphics.FromImage(canvas)){
                b.SetMovie(VideoWalk.Import(path,26,CancellationToken.None,null));
                try{
                    var movie=b.WalkMovie;
                    Require(movie.Count==24&&Math.Abs(movie.Duration-1)<.01&&movie.Index(1.25)==6,"24 frames, one-second loop");
                    b.Stride=1;b.MovieTime=.25;
                    art.Frame(g,440,374,b,0,0);int x=Center(canvas);
                    Require(canvas.GetPixel(5,5).A==0&&canvas.GetPixel(x,338).A>120&&canvas.GetPixel(x,350).A==0,"transparent fixed ground line");
                    b.Stride=-1;g.Clear(Color.Transparent);art.Frame(g,440,374,b,0,0);
                    Require(x>235&&Math.Abs(Center(canvas)+x-430)<4,"mirrored second heading");
                    movie.First=4;movie.Last=15;movie.Distance=84;movie.Cycles=1;
                    VideoWalk.Store(home,"bee",movie);
                    b.SetMovie(VideoWalk.Load(home,"bee"));
                    Require(b.WalkMovie.Index(.51)==4&&b.WalkMovie.Gait.Distance==84,"trim and stride restored");
                    var trail=new Trail();var area=new Rectangle(0,0,2600,1000);var p=new Point(250,626);
                    for(int i=0;i<50;i++)p=trail.Step(area,canvas.Size,p,b,.01);
                    Require(Math.Abs(p.X-334)<=1&&Math.Abs(b.MovieTime-.5)<.005,"motion advances with travel");
                    trail=new Trail();area=new Rectangle(0,0,500,400);p=new Point(1,26);
                    for(int i=0;i<43;i++)p=trail.Step(area,canvas.Size,p,b,.01);
                    Require(b.Stride<0&&Math.Abs(b.TravelPhase.Value-b.MovieTime/b.WalkMovie.Gait.Seconds)<.001,"turn stays in sync with footage");
                    b.HighFive(1);g.Clear(Color.Transparent);art.Frame(g,440,374,b,0,0);
                    Require(canvas.GetPixel(205,265).R>160,"interaction takes priority");
                }finally{b.SetMovie(null);}
            }
            using(var edge=new Bitmap(32,32)){
                using(var g=Graphics.FromImage(edge)){
                    g.Clear(Color.Lime);
                    using(var skin=new SolidBrush(Color.FromArgb(240,231,160)))g.FillRectangle(skin,5,5,18,18);
                }
                VideoWalk.Key(edge,26);
                Require(edge.GetPixel(5,10).G<215&&edge.GetPixel(10,10).G==231,"remove edge spill without recoloring interior");
            }
            using(var bad=new Bitmap(100,100)){
                bool caught=false;
                try{VideoWalk.Key(bad,25);}catch(InvalidDataException){caught=true;}
                Require(caught,"reject absent green screen");
            }
            VideoWalk.Store(home,"bee",null);
            Require(VideoWalk.Load(home,"bee")==null,"restore native gait");
            using(var studio=new PoseStudio(null,"auto",null,f=>true)){
                studio.Opacity=0;studio.Show();Application.DoEvents();Capture(studio,"walk-entry");
                ((Button)studio.Controls["movie"]).PerformClick();
                Require(studio.DialogResult==DialogResult.Cancel,"video button bypasses PNG selection");
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
    }
}
