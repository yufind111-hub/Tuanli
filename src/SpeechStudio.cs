using System;
using System.Drawing;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed partial class CharacterEditor {
        void OpenSpeech(){
            var next=draft.Copy();next.Name=Value("name");
            using(var window=new SpeechStudio(next)){
                if(window.ShowDialog(this)!=DialogResult.OK)return;
                window.Apply(draft);
                Message("桌面气泡已修改，点「保存」后生效。",false);
            }
        }
        internal sealed class SpeechStudio:Form {
            readonly ComboBox sizeChoice,speed,rows;
            readonly CheckBox replies,actions,feelings,night;
            readonly Sample sample;
            readonly CharacterData card;
            const string Demo="今天的计划完成得怎么样？我们可以先歇一会儿，喝口水，看看窗外。\n我刚学会了一个新动作，想试试吗？\n你可以点下面的「击掌」，也可以点「接话」告诉我今天发生了什么。\n下次想看上一段，点左箭头就能翻回去。";
            internal SpeechStudio(CharacterData data){
                Name="speechStudio";Text="团栗 · 桌面气泡";card=data.Copy();
                Font=new Font("Microsoft YaHei UI",10);BackColor=Color.White;ForeColor=Ink;
                StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
                FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
                AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
                ClientSize=new Size(750,466);AutoScroll=true;
                var left=new Panel{BackColor=Paper};left.SetBounds(0,0,406,466);Controls.Add(left);
                LabelAt(left,"气泡预览",22,16,194,38,14,Ink,true);
                night=Check(left,"night","深色预览",false,19);night.SetBounds(283,20,105,30);
                sample=new Sample();sample.SetBounds(10,63,386,326);left.Controls.Add(sample);
                LabelAt(left,"可在这里试翻页。桌面上悬停会暂停计时，点「暂停」可在鼠标移开后继续停留。",23,394,362,57,9.4f,Muted);
                LabelAt(this,"桌面气泡",430,16,285,38,15,Ink,true);
                LabelAt(this,"只为当前角色保存",430,54,281,23,9.5f,Muted);
                LabelAt(this,"文字大小",430,91,92,32,10,Ink,true);
                sizeChoice=Choice(this,"speechSize","文字大小",525,94,202,"小号","标准","大号");sizeChoice.SelectedIndex=data.SpeechSize;
                LabelAt(this,"每页行数",430,138,92,32,10,Ink,true);
                rows=Choice(this,"speechRows","每页行数",525,141,202,"2 行","3 行","4 行","5 行","6 行");rows.SelectedIndex=data.SpeechRows-2;
                LabelAt(this,"阅读速度",430,185,92,32,10,Ink,true);
                speed=Choice(this,"speechSpeed","阅读速度",525,188,202,"慢一点","自然","快一点");speed.SelectedIndex=data.SpeechSpeed;
                replies=Option("desktopReplies","在桌面显示聊天回复",data.DesktopReplies,239);
                actions=Option("invitations","主动搭话时提供互动按钮",data.Invitations,276);
                feelings=Option("pageFeeling","翻页时根据回复内容变化表情",data.PageFeeling,313);
                LabelAt(this,"「接话」只打开聊天框，消息由你发送。",430,351,301,35,9,Muted);
                CancelButton=ButtonAt(this,"cancelBubble","取消",430,402,113,41,Soft,Ink,()=>DialogResult=DialogResult.Cancel);
                ButtonAt(this,"applyBubble","确认修改",555,402,172,41,Teal,Color.White,()=>DialogResult=DialogResult.OK);
                foreach(var choice in new[]{sizeChoice,rows,speed})choice.SelectedIndexChanged+=delegate{PreviewCard();};
                night.CheckedChanged+=delegate{PreviewCard();};
                actions.CheckedChanged+=delegate{PreviewCard();};
                PreviewCard();
            }
            CheckBox Option(string id,string title,bool value,int y){
                var option=Check(this,id,title,value,y);option.SetBounds(430,y,302,30);return option;
            }
            protected override void OnLoad(EventArgs e){
                base.OnLoad(e);var area=Screen.FromControl(this).WorkingArea;
                if(Height>area.Height||Width>area.Width){Size=new Size(Math.Min(Width+20,area.Width),Math.Min(Height,area.Height));CenterToScreen();}
            }
            internal void Apply(CharacterData d){
                d.SpeechSize=sizeChoice.SelectedIndex;d.SpeechSpeed=speed.SelectedIndex;
                d.SpeechRows=rows.SelectedIndex+2;d.DesktopReplies=replies.Checked;
                d.Invitations=actions.Checked;d.PageFeeling=feelings.Checked;
            }
            void PreviewCard(){
                Apply(card);
                sample.Reset(new SpeechCard(Demo,card,SpeechOrigin.Companion,card.Invitations?Invitation.Five:Invitation.None,night.Checked,sample.Now));
            }
            sealed class Sample : Panel {
                readonly Timer timer=new Timer{Interval=65};
                readonly System.Diagnostics.Stopwatch time=System.Diagnostics.Stopwatch.StartNew();
                internal double Now {get{return time.Elapsed.TotalSeconds;}}
                SpeechCard display;
                float scale,x,y;
                internal Sample(){
                    DoubleBuffered=true;
                    timer.Tick+=delegate{
                        if(display==null||!Visible)return;
                        if(!display.Reader.Step(Now,ClientRectangle.Contains(PointToClient(Cursor.Position))))display.Reader.Go(0,Now);
                        Invalidate();
                    };
                    timer.Start();
                }
                internal void Reset(SpeechCard next){
                    if(display!=null)display.Dispose();
                    display=next;BackColor=display.Dark?Color.FromArgb(30,32,45):Color.FromArgb(235,243,239);
                    Invalidate();
                }
                protected override void OnPaint(PaintEventArgs e){
                    if(display==null)return;
                    scale=Math.Min(Width/386f,Height/326f);
                    x=(Width-scale*display.Size.Width)/2;y=(Height-scale*display.Size.Height)/2;
                    var g=e.Graphics;g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);
                    display.Draw(g,TipSide.Bottom,display.Size.Width*.49f,SpeechButton.None);
                }
                protected override void OnMouseClick(MouseEventArgs e){
                    if(display==null||scale<=0)return;
                    var r=display.Reader;
                    switch(display.Hit(new PointF((e.X-x)/scale,(e.Y-y)/scale))){
                        case SpeechButton.Pause:r.Pinned=!r.Pinned;break;
                        case SpeechButton.Back:r.Go(r.Page-1,Now);break;
                        case SpeechButton.Forward:r.Go(r.Page+1,Now);break;
                    }
                    Invalidate();
                }
                protected override void Dispose(bool disposing){
                    if(disposing){timer.Dispose();if(display!=null)display.Dispose();display=null;}
                    base.Dispose(disposing);
                }
            }
        }
    }
}
