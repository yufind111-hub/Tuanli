using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Tuanli;

class FaceTests {
    static void Check(bool test,string why){if(!test)throw new Exception(why);}
    static Brain Whale(bool desk){
        return new Brain(new Random(18)){Friend=Companion.Whale,Sound=false,SleepAfter=0,SeaDeskRest=desk};
    }
    static void Gallery(bool desk){
        using(var sheet=new Bitmap(1136,774))
        using(var page=Graphics.FromImage(sheet))
        using(var font=new Font("Microsoft YaHei UI",13,FontStyle.Bold))
        using(var ink=new SolidBrush(Color.FromArgb(42,52,88)))
        using(var art=new CatArt()){
            page.Clear(Color.FromArgb(226,234,246));
            var seen=new System.Collections.Generic.HashSet<int>();
            for(int i=0;i<12;i++){
                using(var b=Whale(desk))
                using(var img=new Bitmap(1320,1122))
                using(var g=Graphics.FromImage(img)){
                    b.ShowFace((Affect)(i+1));b.Tick(.28);
                    Check(b.WhaleTyping==desk,"posture");
                    art.Frame(g,img.Width,img.Height,b,0,0);
                    int x=10+i%4*282,y=10+i/4*254;
                    page.FillRectangle(Brushes.White,x,y,270,242);
                    var src=desk?new Rectangle(382,282,460,330):new Rectangle(388,261,364,264);
                    page.DrawImage(img,new Rectangle(x,y,270,196),src,GraphicsUnit.Pixel);
                    var name=Brain.Faces[i+1];
                    page.DrawString(name,font,ink,x+135-page.MeasureString(name,font).Width/2,y+203);
                    int hash=1;
                    for(int yy=src.Top;yy<src.Bottom;yy+=4)for(int xx=src.Left;xx<src.Right;xx+=4)
                        hash=unchecked(hash*31+img.GetPixel(xx,yy).ToArgb());
                    Check(seen.Add(hash),"duplicate "+name);
                }
            }
            sheet.Save(desk?"build/faces-desk.png":"build/faces.png",ImageFormat.Png);
        }
    }
    static void State(){
        using(var b=Whale(false)){
            b.ShowFace(Affect.Angry);b.Tick(.2);Check(b.Expression.Heat>.99f,"rise");
            b.ShowFace(Affect.Love);Check(b.Expression.Heat>.99f,"transition continuous");
            b.Tick(.085);Check(b.Expression.Heat>.41&&b.Expression.Heart>.41,"cross-fade");
            b.Tick(4);Check(b.Expression.Heat==0&&b.Expression.Heart==0&&b.CurrentFace==Affect.Neutral,"release");
            for(int i=1;i<Brain.Faces.Length;i++)Check(Persona.FaceRequest("做个"+Brain.Faces[i]+"的表情","")== (Affect)i,"expression command");
            Check(Persona.FaceRequest("我有点难过","")==Affect.Neutral,"ordinary speech not a command");
            b.SpeakText("好，呀");b.Tick(.052);Check(b.Lip>.5f,"syllable");
            b.Tick(.156);Check(b.Lip==0,"pause");b.StopSpeaking();Check(!b.Talking,"manual stop");
            b.SpeechOn=false;b.SpeakText("测试");Check(!b.Talking,"mute lips");
            b.SpeechOn=true;
            foreach(int bits in new[]{8,16,24,32})foreach(int channels in new[]{1,2}){
                int stride=bits/8*channels;
                byte[] wav=new byte[44+600*stride];
                using(var writer=new BinaryWriter(new MemoryStream(wav))){
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(wav.Length-8);
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);
                    writer.Write((short)1);writer.Write((short)channels);writer.Write(8000);writer.Write(8000*stride);
                    writer.Write((short)stride);writer.Write((short)bits);
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(wav.Length-44);
                }
                for(int i=44;i<wav.Length;i+=bits/8){
                    int t=(i-44)/stride;
                    wav[i+bits/8-1]=(byte)((bits==8?128:0)+(t>=200&&t<400?40:0));
                }
                var envelope=Brain.Envelope(wav);
                Check(envelope.Length==3&&envelope[0]==0&&envelope[1]>.9&&envelope[2]==0,"PCM levels");
                var old=b.BeginClip(envelope,8000);
                b.SpeakText("新的一句");b.EndClip(old);Check(b.Talking,"stale clip");
                wav[32]=0;Check(Brain.Envelope(wav)==null,"bad stride");
            }
            b.Nap();b.Tick(3);Check(!b.Talking&&b.Lip==0,"sleep");
        }
        var card=new CharacterData{Name="海盐鲸",VoiceStyle=2};
        Check(Persona.Face(card,Cue.Praise)==Affect.Proud,"praise style");
        card.CueFaces[1]=(int)Affect.Love;card.FollowEyes=false;
        var stored=CharacterShare.Snapshot(card);
        var copy=new CharacterData();stored.Apply(copy);card.CueFaces[1]=0;
        Check(Persona.Face(copy,Cue.Praise)==Affect.Love&&copy.FollowEyes,"snapshot and local switches");
        stored.CueFaces[0]=99;bool rejected=false;
        try{stored.Apply(copy);}catch(InvalidDataException){rejected=true;}
        Check(rejected,"invalid face");
    }
    static void Custom(){
        var folder=Directory.CreateDirectory("build/face-pack").FullName;
        using(var image=new Bitmap(210,250))
        using(var g=Graphics.FromImage(image)){
            g.FillEllipse(Brushes.Gold,20,20,170,210);
            foreach(var key in new[]{"idle","face-shy","talk","feed"})image.Save(Path.Combine(folder,key+".png"),ImageFormat.Png);
            g.Clear(Color.Transparent);g.FillRectangle(Brushes.Red,10,50,189,72);
            image.Save(Path.Combine(folder,"face-sad.png"),ImageFormat.Png);
        }
        using(var pack=PosePack.Load(folder))
        using(var b=Whale(false)){
            b.Skin=pack;b.ShowFace(Affect.Sad);
            Check(PoseRenderer.Select(b)=="idle","mismatched ratio");
            b.ShowFace(Affect.Shy);Check(PoseRenderer.Select(b)=="face-shy","custom frame");
            b.SpeakText("来");b.Tick(.05);Check(PoseRenderer.Select(b)=="talk","custom lip");
            b.Feed();Check(PoseRenderer.Select(b)=="feed","keep full-body action");
        }
    }
    static Control Find(Control p,string name){return p.Controls.Find(name,true).Single();}
    static void Studio(){
        var c=new CharacterData{Name="海盐鲸"};
        using(var f=new CharacterEditor.FaceStudio(c,Companion.Whale,null,null,0)){
            f.Show();Application.DoEvents();
            ((Button)Find(f,"face12")).PerformClick();
            ((ComboBox)Find(f,"posture")).SelectedIndex=1;
            for(int i=0;i<11;i++){System.Threading.Thread.Sleep(35);Application.DoEvents();}
            using(var shot=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(shot,new Rectangle(Point.Empty,f.Size));shot.Save("build/face-studio.png",ImageFormat.Png);}
            ((Button)Find(f,"lipTest")).PerformClick();
            ((CheckBox)Find(f,"followEyes")).Checked=false;
            Check(c.FollowEyes,"isolated draft");
            f.Apply(c);Check(!c.FollowEyes,"applied draft");
            f.Close();
        }
    }
    [STAThread] static int Main(){
        try{
            Application.EnableVisualStyles();State();Custom();Gallery(false);Gallery(true);Studio();
            Console.WriteLine("12 expressions x 2 whale postures, 8 PCM formats, pose cards and studio OK");
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
