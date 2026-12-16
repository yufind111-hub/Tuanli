using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed partial class Pet {
        Studio hub;
        Life Book{get{return config.Book;}}
        readonly List<Guest> guests=new List<Guest>();
        readonly Trail route=new Trail();
        double talkAt=85,socialAt=12,saveAt=45,lastInput,remindElapsed,worldCheck;
        int reminderIndex;
        bool walking,checking;
        DateTime nextUpdate;
        void BeginWorld(){
            if(!config.Position.HasValue)config.Position=Location;
            brain.Say("你好，今天也一起加油");
            Gather();
            nextUpdate=DateTime.Now.AddSeconds(12);
        }
        void EndWorld(){
            Dismiss();if(hub!=null&&!hub.IsDisposed)hub.Close();
            FlushBook();Book.Dispose();
        }
        void FlushBook(){
            if(!Book.Dirty)return;
            try{config.Store(false);}catch(Exception e){Notice("成长存档保存失败。"+e.Message);}
        }
        void Feedback(string message){
            if(hub!=null&&!hub.IsDisposed)hub.Toast(message);
            else{brain.Say(message);Active();}
        }
        void Reward(Mood mood){
            if(Book.Reward(Book.Selected,mood,brain.Time)){
                brain.Say(mood==Mood.Feed?"好吃！  +2 金币":mood==Mood.Play?"抛给我吧！  +2 金币":"喜欢你！  +2 金币");
                saveAt=Math.Min(saveAt,brain.Time+1.8);
            }
        }
        void Dismiss(){
            foreach(var pet in guests)pet.Dispose();
            guests.Clear();
        }
        void Gather(){
            Dismiss();
            if(!Visible||!Book.Group||ending)return;
            Rectangle r=Screen.FromRectangle(Bounds).WorkingArea;
            int w=(int)(Width*.75),h=(int)(Height*.75);
            int x=Left-w-5,right=Right+5;
            for(int i=0;i<3&&guests.Count<2;i++){
                if(i==Book.Selected)continue;
                bool left=x>=r.Left&&(guests.Count==0||right+w>r.Right);
                var pos=InArea(r,new Point(left?x:right,Bottom-h),new Size(w,h));
                var friend=new Guest(i,new Rectangle(pos,new Size(w,h)),TopMost,id=>BeginInvoke(new Action(()=>Command("friend",id))));
                if(left)x-=w+5;else right+=w+5;
                guests.Add(friend);friend.Show();friend.Step(.02,brain,false,Center);
            }
        }
        void WorldTick(double dt,bool input){
            double now=brain.Time;
            bool usingHub=hub!=null&&!hub.IsDisposed&&hub.WindowState!=FormWindowState.Minimized;
            if(input||held||paused||usingHub||brain.State!=Mood.Idle)lastInput=now;
            bool travel=Book.Roam&&now-lastInput>3&&brain.State==Mood.Idle;
            if(travel){
                var r=Screen.FromRectangle(Bounds).WorkingArea;
                Location=route.Step(r,Size,Location,brain,dt);
            }else if(walking){
                route.Reset(brain);Active();
                if(input&&!held&&!Bounds.Contains(Cursor.Position)&&config.Position.HasValue)
                    LayoutPet(false,config.Position.Value,false);
            }
            walking=travel;
            foreach(var pet in guests)pet.Step(dt,brain,Book.Roam&&!usingHub,Center);
            if(guests.Count!=0&&now>=socialAt&&brain.State==Mood.Idle&&!held&&!paused&&!usingHub){
                socialAt=now+32;
                int id=(int)(now/32)%guests.Count;
                var other=guests[id];
                int side=other.Left<Left?-1:1;
                other.Greet(-side);
                foreach(var guest in guests)if(guest!=other)guest.Greet(-Math.Sign(guest.Left-Left));
                brain.Say(Life.Names[other.Id]+"，击个掌！");
                brain.Wave(side);Active();
            }
            if(now>=talkAt&&brain.State==Mood.Idle&&!paused&&!held&&!usingHub){
                talkAt=now+360;
                string line=Book.Current.Food<35?"有点饿，想吃点东西":Book.Current.Power<28?"困啦，想睡一会儿":
                    Book.Current.Joy<45?"可以陪我玩会儿吗？":brain.Hour<6||brain.Hour>=22?"夜深啦，早点休息":
                    Book.Weather==1?"滴答滴答，听雨吧":Book.Weather==2?"接住小雪花！":
                    new[]{"可以摸摸头吗？","今天也要甜甜的","想去海里转一圈"}[Book.Selected%3];
                brain.Say(line);Active();
            }
            if(now<worldCheck)return;
            double seconds=worldCheck==0?0:Math.Min(4,now-worldCheck+1);
            worldCheck=now+1;
            brain.Hour=DateTime.Now.Hour;Book.Elapse(DateTime.UtcNow,brain.Sleeping,false);
            if(now>=saveAt){FlushBook();saveAt=now+45;}
            if(Book.Reminder>0){
                remindElapsed+=seconds;
                if(remindElapsed>=new[]{0,1800,2700,3600}[Book.Reminder]){
                    remindElapsed=0;
                    string tip=new[]{"喝口水，休息一下吧","看看远处，让眼睛放松","坐久啦，起来走一走"}[reminderIndex++%3];
                    brain.Say(tip);
                }
            }
            if(Book.Updates&&DateTime.Now>=nextUpdate)CheckVersion(false);
        }
        void CenterWindow(){
            if(hub==null||hub.IsDisposed){
                hub=new Studio(config,brain,Command,Center){Icon=badge,TopMost=TopMost};
                hub.FormClosed+=delegate{FlushBook();};
                hub.Show();
            }else hub.WindowState=FormWindowState.Normal;
            hub.Activate();
        }
        bool StudioAction(string command,int value){
            try{
                switch(command){
                    case "center":CenterWindow();return true;
                    case "daily":
                        Feedback(Book.CheckIn(DateTime.Now)?"签到成功，获得 25 金币":"今天已签到");break;
                    case "buy":
                        if(Book.Buy(value)){Command("theme",value);Feedback("已解锁并佩戴「"+Life.Styles[value]+"」");}
                        else Feedback("金币不足，试试签到或陪伙伴玩吧");
                        break;
                    case "dark":Book.Dark=!Book.Dark;break;
                    case "group":Book.Group=!Book.Group;if(Book.Group&&!Visible)Reveal();else Gather();break;
                    case "roam":
                        Book.Roam=!Book.Roam;lastInput=brain.Time;
                        if(Book.Roam)Reveal();
                        if(!Book.Roam&&config.Position.HasValue)LayoutPet(false,config.Position.Value,false);
                        Gather();Feedback(Book.Roam?"关闭中心后，空闲时伙伴会自由散步":"已回到桌面位置");break;
                    case "weather":brain.Weather=Book.Weather=value;break;
                    case "remind":Book.Reminder=(Book.Reminder+1)%4;remindElapsed=0;break;
                    case "updates":Book.Updates=!Book.Updates;nextUpdate=DateTime.Now.AddSeconds(5);break;
                    case "check":CheckVersion(true);return true;
                    case "backup":
                        config.Store(true);Feedback("备份已保存到本机团栗数据文件夹");return true;
                    case "restore":
                        if(!File.Exists(config.Backup)){Feedback("还没有备份，先点「立即备份」");return true;}
                        if(MessageBox.Show(hub,"用本机上次备份恢复成长、图片和装扮？当前进度会被替换。","恢复存档",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return true;
                        config.RestoreBook();
                        brain.Friend=config.Friend;brain.Theme=config.Theme;brain.Picture=Book.Pictures[Book.Selected];
                        brain.Weather=Book.Weather;remindElapsed=0;Gather();Persist();Feedback("已恢复上次备份");break;
                    case "import":
                        if(value>Book.Count){Feedback("请先导入伙伴一");return true;}
                        using(var d=new OpenFileDialog{Title="选择伙伴图片",Filter="图片文件|*.png;*.jpg;*.jpeg",RestoreDirectory=true}){
                            if(d.ShowDialog(hub)!=DialogResult.OK)return true;
                            if(value<Book.Count&&MessageBox.Show(hub,"替换这个伙伴的图片，并保留成长记录？","更换图片",MessageBoxButtons.YesNo)!=DialogResult.Yes)return true;
                            Book.Import(value,d.FileName);Command("friend",value);Feedback("已更新伙伴形象");
                        }break;
                    default:return false;
                }
                Book.Dirty=true;FlushBook();Active();
            }catch(Exception e){Feedback("操作未完成，请检查图片或本地存档。");Trace.WriteLine(e);}
            return true;
        }
        const string Latest="https://github.com/yufind111-hub/Tuanli/releases/latest";
        internal static Version ParseRelease(string location){
            const string prefix="https://github.com/yufind111-hub/Tuanli/releases/tag/v";
            Version v;
            if(location==null||!location.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||
                !Version.TryParse(location.Substring(prefix.Length),out v))return null;
            return v;
        }
        async void CheckVersion(bool manual){
            if(checking)return;
            checking=true;nextUpdate=DateTime.Now.AddDays(1);
            if(manual)Feedback("正在检查 GitHub 版本…");
            try{
                var version=await Task.Run(delegate{
                    var req=(HttpWebRequest)WebRequest.Create(Latest);
                    req.UserAgent="Tuanli/2.0";req.AllowAutoRedirect=false;req.Method="HEAD";req.Timeout=8000;
                    using(var reply=(HttpWebResponse)req.GetResponse())return ParseRelease(reply.Headers["Location"]);
                });
                if(ending)return;
                if(version==null){if(manual)Feedback("暂时无法确认版本，请稍后重试");return;}
                if(version>typeof(Pet).Assembly.GetName().Version){
                    if(!manual){Notice("团栗有新版本 "+version+"，可在管理中心检查更新。");return;}
                    if(hub==null||hub.IsDisposed)return;
                    if(MessageBox.Show(hub,"发现版本 "+version+"，从项目的 GitHub 发布页下载安装包并检查 SHA-256？","团栗更新",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                    Feedback("正在下载并核对安装包…");
                    string path;
                    try{path=await Task.Run(()=>Updates.Download(version));}
                    catch{
                        if(!ending&&hub!=null&&!hub.IsDisposed&&MessageBox.Show(hub,"无法下载或校验安装包，未运行更新。打开发布页查看详情？","团栗更新",MessageBoxButtons.YesNo)==DialogResult.Yes)
                            Process.Start(new ProcessStartInfo(Latest){UseShellExecute=true});
                        return;
                    }
                    if(ending||hub==null||hub.IsDisposed)return;
                    if(MessageBox.Show(hub,"安装包与发布页校验值一致。安装包可能未签名。现在退出团栗并打开安装程序？","团栗更新",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
                        config.Store(false);
                        Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
                        Close();
                    }
                }else if(manual)Feedback("当前版本已是最新，或高于公开版");
            }catch{if(manual&&!ending)Feedback("无法连接 GitHub，请检查网络后重试");}
            finally{checking=false;}
        }
    }
}
