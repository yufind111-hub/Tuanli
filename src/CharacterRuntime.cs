using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed partial class Pet {
        Character role;
        double memoryAt,nextGesture;
        int storyIndex,previousMode=-1;
        bool clockNap;
        void RefreshRhythm(DateTime local,bool blocked){
            var c=role.Data;
            var slot=c.At(local);
            brain.QuietTime=slot!=null&&slot.Quiet;
            int mode=slot!=null&&c.LinkMotion?slot.Mode:-1;
            brain.ScheduleMode=mode;
            if(blocked)return;
            if(clockNap&&mode!=2&&mode!=6){
                clockNap=false;
                if(brain.Sleeping)brain.Wake();
            }
            if(!brain.Sleeping)clockNap=false;
            if(previousMode!=mode){previousMode=mode;nextGesture=brain.Time+6;}
            if(mode<0||brain.State!=Mood.Idle||brain.Time<nextGesture||brain.IdleSeconds<6||brain.Time<brain.MessageUntil)return;
            bool rest=mode==2||mode==6;
            if(rest&&brain.IdleSeconds<45)return;
            brain.RhythmGesture(mode,!rest&&!brain.QuietTime&&c.MoodAt(local)==1);
            clockNap=rest&&brain.Sleeping;
            nextGesture=brain.Time+(rest?55:240);
        }
        void ChooseCharacter(){
            CancelWriting();diaryCheck=0;
            role=Character.Active(config.AiFolder,Book,brain.Skin);
            LoadWalkMovie();
            LoadActions();
            role.Data.Live=Book.Current;
            if(role.Data.Concern>0&&(DateTime.Today-new DateTime(role.Data.ConcernAt).Date).Days>1)role.ClearCare();
            role.Data.OwnBond=role.Id.StartsWith("pose-")||role.Id.StartsWith("image-");
            ResetDaily();storyIndex=0;previousMode=-1;nextPersonalTouch=0;
            RefreshRhythm(DateTime.Now,true);
            memoryAt=brain.Time+5;
            talkAt=brain.Time+Math.Min(85,role.Data.Interval);
            brain.ClearChatMotion();brain.ResetFace();brain.ClearWords();
            RefreshIdentity();
        }
        void RefreshIdentity(){
            brain.ExpressionsOn=role.Data.ExpressionsOn;
            brain.SpeechOn=role.Data.SpeechOn;
            brain.FollowEyes=role.Data.FollowEyes;
            if(hub!=null&&!hub.IsDisposed){
                hub.CharacterName=role.Data.Name;
                hub.CharacterTraits=role.Data.Traits;
                hub.Invalidate();
            }
            if(Chatting)chat.Identity(role.Data.Name,role.Data.Greeting);
        }
        Bitmap CharacterAvatar(){
            var image=new Bitmap(256,256);
            using(var g=Graphics.FromImage(image)){
                var picture=brain.Skin==null?Book.Pictures[Book.Selected]:brain.Skin.Preview;
                if(picture==null){
                    using(var art=new CatArt())art.Profile(g,(Companion)Book.Selected,Book.Outfit,128,130,248);
                }else{
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    float scale=256f/picture.Width;
                    float h=picture.Height*scale;
                    g.DrawImage(picture,0,Math.Max(0,(256-h)/2),256,h);
                }
            }
            return image;
        }
        void EditCharacter(){
            if(ending)return;
            CancelWriting();CancelOpening();brain.EndActivity();
            bool before=paused;paused=true;ApplySync();
            if(Chatting)conversation.Stop();
            try{
                var library=new OfflineLibrary(Path.Combine(config.AiFolder,"engines","4.0.0","ai","runtime"));
                using(var portrait=CharacterAvatar())
                using(var dialog=new CharacterEditor(role,options,library,portrait,brain.Skin,role.Id.StartsWith("image-")?brain.Picture:null){Icon=badge,TopMost=TopMost,PreviewFriend=brain.Friend,PreviewPicture=brain.Picture,PreviewTheme=brain.Theme}){
                    Form owner=Chatting?(Form)chat:hub!=null&&!hub.IsDisposed?(Form)hub:this;
                    if(dialog.ShowDialog(owner)!=DialogResult.OK||ending)return;
                }
                RefreshRhythm(DateTime.Now,true);
                RefreshIdentity();
                if(Chatting)conversation.Reload();
                ResetDaily();talkAt=brain.Time+role.Data.TalkDelay();memoryAt=brain.Time+4;
                Feedback("人设和记忆已保存");
            }finally{
                paused=before;
                if(!ending){previous=Cursor.Position;previousButtons=MouseButtons;ApplySync();Active();}
            }
        }
    }
}
