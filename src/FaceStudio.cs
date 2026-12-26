using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed partial class CharacterEditor {
        void OpenFaces(){
            using(var window=new FaceStudio(draft,PreviewFriend,PreviewPicture??currentPicture,currentSkin,PreviewTheme)){
                if(window.ShowDialog(this)!=DialogResult.OK)return;
                window.Apply(draft);
                Message("已修改本角色的表情设置。点「保存」后生效。",false);
            }
        }
        // Preview owns only the test actor, not the borrowed character textures.
        internal sealed class FaceStudio : Form {
            readonly Button[] tiles=new Button[Brain.Faces.Length];
            readonly CheckBox gestures,gaze,voice;
            readonly Label nameLabel,tip;
            readonly TextBox words;
            readonly LiveFace live;
            readonly bool custom;
            int selected=3;
            internal FaceStudio(CharacterData c,Companion who,Bitmap picture,PosePack skin,int theme){
                Name="faceStudioWindow";Text="团栗 · 表情与口型";
                Font=new Font("Microsoft YaHei UI",10);BackColor=Color.White;ForeColor=Ink;
                StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
                FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
                AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
                ClientSize=new Size(818,558);AutoScroll=true;
                var left=new Panel{BackColor=Paper};left.SetBounds(0,0,328,558);Controls.Add(left);
                nameLabel=LabelAt(left,CharacterData.Short(c.Name,10),21,18,293,38,15,Ink,true);
                live=new LiveFace(who,picture,skin,theme);live.SetBounds(3,91,322,274);left.Controls.Add(live);
                custom=live.Actor.ImageBody;
                bool whale=!custom&&who==Companion.Whale;
                if(whale){
                    var posture=Choice(left,"posture","预览姿势",21,58,140,"全身站姿","坐姿打字");
                    posture.SelectedIndexChanged+=delegate{live.Actor.SeaDeskRest=posture.SelectedIndex==1;live.Invalidate();};
                }else LabelAt(left,custom?"自定义形象":"当前角色",22,56,145,30,10,Teal,true);
                ButtonAt(left,"neutral","自然表情",183,55,121,33,Soft,Teal,()=>SelectFace(0));
                tip=LabelAt(left,"",21,363,288,62,9.4f,Muted);
                LabelAt(left,"试说一句",21,438,130,26,10,Ink,true);
                LabelAt(left,"无声预览",199,438,105,26,9,Muted).TextAlign=ContentAlignment.MiddleRight;
                words=new TextBox{Name="lipText",AccessibleName="试说一句",MaxLength=52,Text="今天也一起加油，好吗？",ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};
                words.SetBounds(22,478,187,31);left.Controls.Add(words);
                var play=ButtonAt(left,"lipTest","试说",216,472,88,37,Teal,Color.White,()=>{
                    if(!String.IsNullOrWhiteSpace(words.Text)){voice.Checked=true;live.Actor.SpeakText(words.Text);}
                });
                words.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;play.PerformClick();}};
                LabelAt(this,"表情与口型",350,17,320,38,15,Ink,true);
                LabelAt(this,"点选预览。要指定何时做出表情，请去「性格卡与分享 → 试聊与动作」。",351,53,454,34,9,Muted);
                for(int i=1;i<tiles.Length;i++){
                    int id=i,row=(i-1)/4,col=(i-1)%4;
                    var tile=tiles[i]=ButtonAt(this,"face"+i,Brain.Faces[i],351+col*112,99+row*101,104,93,Soft,Ink,()=>SelectFace(id));
                    tile.FlatAppearance.MouseOverBackColor=Mint;tile.FlatAppearance.BorderColor=Teal;
                    tile.TextAlign=ContentAlignment.BottomCenter;tile.ImageAlign=ContentAlignment.TopCenter;
                    tile.Image=Tile(who,picture,skin,theme,id);
                    tile.Padding=new Padding(0,4,0,3);
                }
                gestures=Check(this,"expressions","动态表情",c.ExpressionsOn,404);gestures.SetBounds(353,404,132,30);
                gaze=Check(this,"followEyes","视线跟随",c.FollowEyes,404);gaze.SetBounds(505,404,137,30);
                voice=Check(this,"speechMouth","说话口型",c.SpeechOn,404);voice.SetBounds(656,404,138,30);
                gestures.CheckedChanged+=delegate{SelectFace(selected);};
                gaze.CheckedChanged+=delegate{live.Actor.FollowEyes=gaze.Checked;};
                voice.CheckedChanged+=delegate{live.Actor.SpeechOn=voice.Checked;if(!voice.Checked)live.Actor.StopSpeaking();};
                live.Actor.FollowEyes=gaze.Checked;live.Actor.SpeechOn=voice.Checked;
                LabelAt(this,custom?"动作包可选配 face-* 和 talk 帧，单张立绘保留原样。":"在桌面使用视线跟随时，请同时开启键鼠同步。",352,441,437,33,9,Muted);
                CancelButton=ButtonAt(this,"faceCancel","取消",526,493,110,41,Soft,Ink,()=>DialogResult=DialogResult.Cancel);
                ButtonAt(this,"faceOK","确认修改",648,493,144,41,Teal,Color.White,()=>DialogResult=DialogResult.OK);
                SelectFace(selected);
            }
            Bitmap Tile(Companion who,Bitmap picture,PosePack skin,int theme,int id){
                using(var b=new Brain(new Random(18)){Sound=false,Friend=who,Picture=picture,Skin=skin,Theme=theme,SleepAfter=0})
                using(var art=new CatArt())
                using(var img=new Bitmap(440,374))
                using(var g=Graphics.FromImage(img)){
                    b.ShowFace((Affect)id);b.Tick(.25);
                    art.Frame(g,440,374,b,0,0);
                    var source=custom?new Rectangle(18,2,404,365):who==Companion.Whale?
                        new Rectangle(122,69,134,106):new Rectangle(105,78,210,166);
                    var result=new Bitmap(77,60);
                    using(var dc=Graphics.FromImage(result)){
                        dc.InterpolationMode=InterpolationMode.HighQualityBicubic;
                        dc.DrawImage(img,custom?new Rectangle(6,0,66,60):new Rectangle(0,0,77,60),source,GraphicsUnit.Pixel);
                    }
                    return result;
                }
            }
            void SelectFace(int i){
                selected=i;
                var b=live.Actor;
                b.ExpressionsOn=gestures.Checked;
                if(b.ExpressionsOn)b.ShowFace((Affect)i,3600);
                else b.ResetFace();
                for(int j=1;j<tiles.Length;j++){
                    bool pick=gestures.Checked&&j==selected;
                    tiles[j].FlatAppearance.BorderSize=pick?2:0;
                    tiles[j].BackColor=pick?Mint:Color.FromArgb(246,246,249);
                    tiles[j].ForeColor=pick?Teal:Ink;
                }
                tip.Text=!gestures.Checked?"动态表情已关闭。勾选后可继续预览。":
                    i==0?"自然表情 · 移动鼠标，看看角色的视线。":
                    custom?(b.Skin==null||!b.Skin.Has(PosePack.FaceKeys[i])||b.Skin.Unstable(PosePack.FaceKeys[i])?
                    "未匹配到 "+PosePack.FaceKeys[i]+".png，保留原来的姿势。":"已匹配「"+Brain.Faces[i]+"」表情帧。"):
                    "聊天时发送「做个"+Brain.Faces[i]+"的表情」\n无需模型，也可以用「表情 "+Brain.Faces[i]+"」。";
                live.Invalidate();
            }
            internal void Apply(CharacterData c){
                c.ExpressionsOn=gestures.Checked;c.FollowEyes=gaze.Checked;c.SpeechOn=voice.Checked;
            }
            protected override void OnLoad(EventArgs e){
                base.OnLoad(e);
                Rectangle area=Screen.FromControl(this).WorkingArea;
                if(Height>area.Height||Width>area.Width){Size=new Size(Math.Min(Width+20,area.Width),Math.Min(Height,area.Height));CenterToScreen();}
            }
            protected override void Dispose(bool disposing){
                if(disposing)foreach(var tile in tiles)if(tile!=null&&tile.Image!=null){var img=tile.Image;tile.Image=null;img.Dispose();}
                base.Dispose(disposing);
            }
            sealed class LiveFace:Panel {
                internal readonly Brain Actor=new Brain(new Random(18));
                readonly CatArt art=new CatArt();
                readonly Timer clock=new Timer{Interval=32};
                readonly System.Diagnostics.Stopwatch elapsed=System.Diagnostics.Stopwatch.StartNew();
                float x,y;
                internal LiveFace(Companion who,Bitmap picture,PosePack skin,int theme){
                    DoubleBuffered=true;BackColor=Paper;
                    Actor.Sound=false;Actor.Friend=who;Actor.Picture=picture;Actor.Skin=skin;
                    Actor.Theme=theme;Actor.SleepAfter=0;
                    clock.Tick+=delegate{
                        if(!Visible||!IsHandleCreated)return;
                        Actor.Tick(Math.Min(.095,elapsed.Elapsed.TotalSeconds));elapsed.Restart();
                        var p=PointToClient(Cursor.Position);
                        x+=.29f*(Math.Max(-1,Math.Min(1,p.X*2f/Width-1))-x);
                        y+=.29f*(Math.Max(-1,Math.Min(1,p.Y*2f/Height-.78f))-y);
                        Invalidate();
                    };
                    clock.Start();
                }
                protected override void OnPaint(PaintEventArgs e){art.Frame(e.Graphics,Width,Height,Actor,x,y);}
                protected override void Dispose(bool disposing){
                    if(disposing){clock.Dispose();art.Dispose();Actor.Dispose();}
                    base.Dispose(disposing);
                }
            }
        }
    }
}
