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
        readonly DesktopWorld world=new DesktopWorld();
        readonly Rectangle[] neighbors=new Rectangle[2];
        double talkAt=85,socialAt=12,saveAt=45,lastInput,remindElapsed,worldCheck;
        int reminderIndex;
        bool walking,checking;
        DateTime nextUpdate;
        void BeginWorld(){
            if(!config.Position.HasValue)config.Position=Location;
            var local=FestivalDates.Clock();
            RefreshFestival(local,false);
            if(!brain.QuietTime&&!brain.ShowHat&&(!Book.Surprises||Book.Birthday!=local.Month*100+local.Day))brain.Say("你好，今天也一起加油");
            Gather();
            nextUpdate=DateTime.Now.AddSeconds(12);
        }
        void EndWorld(){
            CancelWriting();CancelOpening();
            CloseChat();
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
        double nextPersonalTouch;
        void Reward(Mood mood){
            TouchFeeling(mood);
            var cue=mood==Mood.Feed?Cue.Feed:mood==Mood.Pet?Cue.Pat:mood==Mood.Poke?Cue.Poke:Cue.None;
            string reaction=null;
            if(role!=null&&!paused&&!brain.Party&&cue!=Cue.None){
                reaction=Persona.Line(role.Data,cue);
                if(role.Data.Actions){
                    // Keep the actual touch and its single growth reward. An
                    // optional personal gesture cannot grant another reward.
                    brain.ShowFace(Persona.Face(role.Data,cue));
                    int pose=Persona.Move(role.Data,cue);
                    if(mood==Mood.Pet&&(pose==1||pose==2))brain.PersonalPose=pose;
                    else if(pose!=9)brain.AfterTouch=pose;
                }
                if(!brain.QuietTime&&brain.Time>=nextPersonalTouch&&!ReadingReply){
                    brain.DisplayWords(reaction,SpeechOrigin.Companion,true);nextPersonalTouch=brain.Time+2.5;
                }
            }
            if(Book.Reward(Book.Selected,mood,brain.Time)){
                if(role!=null&&role.Data.Feel&&!paused){
                    var update=role.Data.Copy();update.Experience(mood==Mood.Pet?3:1,DateTime.Now,false);
                    role.TryUpdate(update);
                }
                if(!ReadingReply)brain.DisplayWords(reaction!=null?reaction+"  +2 金币":mood==Mood.Play?"抛给我吧！  +2 金币":"喜欢你！  +2 金币",SpeechOrigin.Companion,reaction!=null);
                UpdateActors();saveAt=Math.Min(saveAt,brain.Time+1.8);
            }
        }
        void Dismiss(){
            foreach(var pet in guests)pet.Dispose();
            guests.Clear();
        }
        void Describe(Brain actor,int id,DateTime now){
            actor.Picture=Book.Pictures[id];
            actor.SetDay(Book.Today(now),now.Year,Book.Available(now));
            actor.Extras=Book.Surprises;
            actor.Context(now,Book.Pets[id].Level,Book.Pets[id].Joy,Book.Birthday==now.Month*100+now.Day);
        }
        void UpdateActors(){UpdateActors(FestivalDates.Clock());}
        void UpdateActors(DateTime now){
            Describe(brain,Book.Selected,now);
            foreach(var guest in guests)Describe(guest.Actor,guest.Id,now);
        }
        void AtDesk(bool comeBack){
            bool displaced=walking||route.InFlight;
            route.Reset(brain);walking=false;lastInput=brain.Time;
            if(displaced&&comeBack&&config.Position.HasValue&&!held)
                LayoutPet(false,config.Position.Value,false);
            if(displaced)Active();
        }
        void Gather(){
            Dismiss();
            if(!Visible||!Book.Group||ending)return;
            Rectangle r=Screen.FromRectangle(Bounds).WorkingArea;
            int w=(int)(Width*.75),h=(int)(Height*.75);
            int x=Left-w-5,right=Right+5;
            for(int n=1;n<Book.Count&&guests.Count<2;n++){
                int i=(Book.Selected+n)%Book.Count;
                bool left=x>=r.Left&&(guests.Count==0||right+w>r.Right);
                var pos=InArea(r,new Point(left?x:right,Bottom-h),new Size(w,h));
                var friend=new Guest(i,new Rectangle(pos,new Size(w,h)),TopMost,id=>BeginInvoke(new Action(()=>Command("friend",id))));
                if(left)x-=w+5;else right+=w+5;
                friend.Actor.QuietGuest=true;Describe(friend.Actor,i,DateTime.Now);
                try{friend.Actor.SetActions(new MotionLibrary(config.AiFolder,Character.RoleId(Book,i)));}
                catch(Exception){friend.Actor.SetActions(null);}
                guests.Add(friend);friend.Show();friend.Step(.02,brain,false,Center);
            }
        }
        Rectangle[] Obstacles(Guest self){
            if(guests.Count==0)return null;
            int n=0;
            if(self!=null)neighbors[n++]=Bounds;
            foreach(var g in guests)if(g!=self)neighbors[n++]=g.Bounds;
            if(n<neighbors.Length)neighbors[n]=Rectangle.Empty;
            return neighbors;
        }
        void WorldTick(double dt,bool click){
            double now=brain.Time;
            bool usingHub=hub!=null&&!hub.IsDisposed&&hub.WindowState!=FormWindowState.Minimized;
            bool blocked=paused||usingHub||held||brain.Party||Chatting||editingSkin;
            bool fixedPose=brain.Skin!=null&&brain.SkinPose!="auto"&&brain.SkinPose!="idle";
            if(now>=worldCheck)RefreshRhythm(DateTime.Now,blocked||fixedPose||pendingOpening!=null||brain.PastimeNow!=Pastime.None);
            // Explicit roaming still gets its turn, even during a quiet window.
            bool resting=(brain.ScheduleMode==2||brain.ScheduleMode==6)&&brain.IdleSeconds>=45;
            bool pauseRoam=!blocked&&!fixedPose&&brain.State==Mood.Idle&&!brain.QuietTime&&!route.InFlight&&!route.Attached&&
                brain.IdleSeconds>=14&&(now>=memoryAt||now>=lifeAt&&role.Data.OwnLife&&role.Data.LinkMotion&&
                brain.ScheduleMode!=2&&brain.ScheduleMode!=3&&brain.ScheduleMode!=6);
            bool canRoam=Book.Roam&&pendingOpening==null&&!pauseRoam&&!blocked&&!fixedPose&&!resting&&(!ReadingBubble||route.InFlight||route.Attached);
            // Pointer movement and dragging a supporting window must not break a perch.
            if(click&&!route.Attached&&!route.InFlight&&!blocked)AtDesk(!Bounds.Contains(Cursor.Position));
            bool usingMouse=brain.UsesDeskPointer&&brain.SeaUsingPointer;
            if(blocked||brain.State!=Mood.Idle||(brain.WhaleTyping&&brain.SeaDeskBusy)||
               (usingMouse&&!route.Attached&&!route.InFlight))lastInput=now;
            bool motion=brain.Actions!=null&&brain.Actions.Holds(now);
            bool travel=canRoam&&brain.State==Mood.Idle&&(route.InFlight||!motion&&now-lastInput>3);
            if(canRoam&&(travel||guests.Count>0))world.Update(now,Book.Ledges,true);
            if(travel)Location=route.Step(world,Size,Location,brain,dt,Obstacles(null));
            else if(walking)AtDesk(false);
            walking=travel;
            foreach(var pet in guests)pet.Step(dt,brain,canRoam,Center,world,Obstacles(pet));
            if(pendingOpening==null&&!brain.ShowingWords&&!brain.QuietTime&&guests.Count!=0&&now>=socialAt&&!route.Attached&&!route.InFlight&&brain.State==Mood.Idle&&!blocked){
                socialAt=now+32;
                int id=(int)(now/32)%guests.Count;
                var other=guests[id];
                int side=other.Left<Left?-1:1;
                other.Greet(-side);
                foreach(var guest in guests)if(guest!=other)guest.Greet(-Math.Sign(guest.Left-Left));
                brain.Say(Book.Name(other.Id)+"，击个掌！");
                brain.Wave(side);Active();
            }
            if(now<worldCheck)return;
            var localNow=DateTime.Now;
            if(!paused&&!editingSkin)DiaryTick(localNow);
            if(!blocked&&pendingOpening==null&&brain.State==Mood.Idle&&!brain.ShowingWords&&!brain.QuietTime&&!travel&&
                !brain.SeaDeskBusy&&brain.IdleSeconds>=6&&now>=memoryAt){
                memoryAt=now+45;
                var reminder=CharacterMemory.Due(role,localNow)??role.FollowUp(localNow);
                if(reminder!=null){
                    brain.DisplayWords(reminder,SpeechOrigin.Reminder);
                    talkAt=Math.Max(talkAt,now+role.Data.TalkDelay());Active();
                }
            }
            if(!brain.QuietTime&&now>=talkAt&&!brain.ShowingWords&&brain.State==Mood.Idle&&!blocked&&role.Data.Interval>0&&
                pendingOpening==null&&brain.IdleSeconds>=6&&!brain.SeaDeskBusy&&!route.InFlight)
                CompanionLine(localNow,fixedPose);
            LivingTick(localNow,blocked,fixedPose,travel);
            double seconds=worldCheck==0?0:Math.Min(4,now-worldCheck+1);
            worldCheck=now+1;
            Book.Elapse(DateTime.UtcNow,brain.Sleeping,false);
            RefreshFestival(FestivalDates.Clock(),blocked);
            if(now>=saveAt){FlushBook();saveAt=now+45;}
            if(Book.Reminder>0&&!brain.QuietTime){
                remindElapsed+=seconds;
                if(!brain.Party&&pendingOpening==null&&!ReadingBubble&&remindElapsed>=new[]{0,1800,2700,3600}[Book.Reminder]){
                    remindElapsed=0;
                    string tip=new[]{"喝口水，休息一下吧","看看远处，让眼睛放松","坐久啦，起来走一走"}[reminderIndex++%3];
                    brain.DisplayWords(tip,SpeechOrigin.Reminder);
                }
            }
            if(Book.Updates&&DateTime.Now>=nextUpdate)CheckVersion(false);
        }
        void CenterWindow(){
            if(hub==null||hub.IsDisposed){
                hub=new Studio(config,brain,Command,Center){Icon=badge,TopMost=TopMost};
                RefreshIdentity();
                hub.FormClosed+=delegate{FlushBook();};
                hub.Show();
            }else hub.WindowState=FormWindowState.Normal;
            Native.Present(hub,true);
        }
        bool StudioAction(string command,int value){
            try{
                switch(command){
                    case "center":CenterWindow();return true;
                    case "daily":
                        Feedback(Book.CheckIn(DateTime.Now)?Book.CheckInMessage:"今天已签到");break;
                    case "buy":
                        if(Book.Buy(value)){Command("theme",value);Feedback("已解锁并佩戴「"+Life.Styles[value]+"」");}
                        else Feedback("金币不足，试试签到或陪伙伴玩吧");
                        break;
                    case "dark":Book.Dark=!Book.Dark;break;
                    case "group":Book.Group=!Book.Group;if(Book.Group&&!Visible)Reveal();else Gather();break;
                    case "ledges":Book.Ledges=value==1;AtDesk(false);Gather();break;
                    case "birthday":if(!Life.ValidBirthday(value))return true;Book.Birthday=value;UpdateActors();break;
                    case "surprises":Book.Surprises=value==1;UpdateActors();break;
                    case "originals":
                        if(!config.HasBundledPets)return true;
                        if(MessageBox.Show(hub,"将两个图片伙伴恢复为海绵宝宝和鲍勃？成长记录会保留，当前存档会另存一份。","恢复内置形象",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return true;
                        config.ArchivePortraits();
                        Book.RestoreOriginals();UpdateActors();ChooseCharacter();Gather();Feedback("已恢复内置形象，原存档已单独备份");break;
                    case "roam":
                        brain.CancelParty();
                        AtDesk(false);Book.Roam=!Book.Roam;
                        if(Book.Roam){Reveal();brain.Wake();if(brain.Playing)brain.Play(false);config.Position=Location;Persist();}
                        if(!Book.Roam&&config.Position.HasValue)LayoutPet(false,config.Position.Value,false);
                        Gather();Feedback(!Book.Roam?"已回到桌面位置":
                            hub!=null&&!hub.IsDisposed?"收起管理中心，空闲 3 秒后开始漫游":"空闲 3 秒后开始漫游");break;
                    case "weather":brain.Weather=Book.Weather=value;break;
                    case "remind":Book.Reminder=(Book.Reminder+1)%4;remindElapsed=0;break;
                    case "updates":Book.Updates=!Book.Updates;nextUpdate=DateTime.Now.AddSeconds(5);break;
                    case "check":CheckVersion(true);return true;
                    case "backup":
                        config.Store(true);Feedback("备份已保存到本机团栗数据文件夹");return true;
                    case "restore":
                        if(!File.Exists(config.Backup)){Feedback("还没有备份，先点「立即备份」");return true;}
                        if(MessageBox.Show(hub,"用本机上次备份恢复成长、图片和装扮？当前进度会被替换。","恢复存档",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return true;
                        AtDesk(false);config.RestoreBook();
                        brain.Friend=config.Friend;brain.Theme=config.Theme;brain.Picture=Book.Pictures[Book.Selected];
                        brain.Weather=Book.Weather;remindElapsed=0;UpdateActors();ChooseCharacter();Gather();Persist();Feedback("已恢复上次备份");break;
                    case "import":
                        if(value>Book.Count){Feedback("请先导入伙伴一");return true;}
                        using(var d=new OpenFileDialog{Title="选择伙伴图片",Filter="图片文件|*.png;*.jpg;*.jpeg",RestoreDirectory=true}){
                            if(d.ShowDialog(hub)!=DialogResult.OK)return true;
                            if(value<Book.Count&&MessageBox.Show(hub,"替换这个伙伴的图片，并保留成长记录？","更换图片",MessageBoxButtons.YesNo)!=DialogResult.Yes)return true;
                            Book.Import(value,d.FileName);Command("friend",value);UpdateActors();ChooseCharacter();Feedback("已更新伙伴形象");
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
                    req.UserAgent="Tuanli/4.1";req.AllowAutoRedirect=false;req.Method="HEAD";req.Timeout=8000;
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
            }catch(Exception ex){if(manual&&!ending)Feedback(BobEngine.ConnectionHint(ex)??"无法连接 GitHub，请检查网络后重试");}
            finally{checking=false;}
        }
    }
}
