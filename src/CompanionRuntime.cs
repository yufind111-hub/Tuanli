using System;
namespace Tuanli {
    internal sealed partial class Pet {
        double lifeAt,expressionAt;
        int lifeTurn;
        string lastOpening;
        void ResetDaily(){
            CancelOpening();brain.EndActivity();brain.FinishedActivity=CompletedActivity;
            lifeTurn=0;lastOpening=null;generatedBubble=-1;
            var c=role.Data;
            double delay=Math.Min(55,c.LifeDelay);
            if(c.ActivityTimes.Length!=0){
                lifeTurn=c.ActivityIds.Length;
                double age=CharacterData.MinutesSince(DateTime.Now,c.ActivityTimes[0])*60;
                delay=Math.Max(delay,c.LifeDelay-age);
            }
            lifeAt=brain.Time+delay;expressionAt=brain.Time+8;
        }
        void CompletedActivity(Pastime activity){
            var next=role.Data.Copy();
            next.RecordActivity(activity,DateTime.Now);
            if(!role.TryUpdate(next))return;
            SelfCare(Book.Current,activity);
            Book.Dirty=true;saveAt=Math.Min(saveAt,brain.Time+2);
            UpdateActors();Active();
        }
        internal static void SelfCare(Care care,Pastime activity){
            // No simulated user input, coins, achievements or interaction counts.
            if(activity==Pastime.Snack)care.Food=Math.Min(100,care.Food+16);
            if(activity==Pastime.Nap)care.Power=Math.Min(100,care.Power+14);
            if(activity==Pastime.Ball){
                care.Joy=Math.Min(100,care.Joy+10);
                care.Power=Math.Max(0,care.Power-3);
            }
        }
        void TouchFeeling(Mood mood){
            if(role==null||role.Unreadable||paused||brain.Party||!role.Data.Feel&&!role.Data.Tracking)return;
            int friction=mood==Mood.Angry?52:mood==Mood.Sad?25:mood==Mood.Poke?11:0;
            int warmth=mood==Mood.Pet?48:mood==Mood.Feed?36:mood==Mood.Five?21:0;
            if(friction+warmth==0&&mood!=Mood.Play)return;
            var c=role.Data.Copy();
            int prior=c.TemperAt(DateTime.Now);
            if(friction+warmth>0)c.ChangeEmotion(DateTime.Now,friction,warmth);
            c.MarkMoment(mood==Mood.Pet?Moment.Pat:mood==Mood.Feed?Moment.Feed:mood==Mood.Five?Moment.Five:
                mood==Mood.Play?Moment.Play:Moment.Joke,DateTime.Now);
            if(!role.TryUpdate(c))return;
            if(prior>=20&&warmth>0&&c.Actions&&c.TemperAt(DateTime.Now)<20){
                brain.ShowFace(Affect.Love,3.4);
            }
        }
        void LivingTick(DateTime now,bool blocked,bool fixedPose,bool travel){
            var c=role.Data;
            if(pendingOpening!=null&&(blocked||writing!=null||brain.QuietTime||!Visible||brain.IdleSeconds<1||brain.Sleeping||brain.ShowingWords))
                CancelOpening();
            if(brain.PastimeNow!=Pastime.None){
                if((blocked&&!brain.Holding)||fixedPose||brain.QuietTime||!c.OwnLife||brain.Party)brain.EndActivity();
                return;
            }
            if(blocked||brain.QuietTime||brain.State!=Mood.Idle||brain.ShowingWords||brain.Event!=Surprise.None||
               brain.SeaDeskBusy||brain.IdleSeconds<6||pendingOpening!=null||travel||route.InFlight||route.Attached)return;
            if(c.Feel&&c.Actions&&brain.Time>=expressionAt){
                expressionAt=brain.Time+24;
                int anger=c.TemperAt(now);
                Affect a=c.MoodAt(now)==2?Affect.Plead:anger>=65?Affect.Angry:anger>=25?Affect.Sulky:
                    anger>=7?Affect.Deadpan:c.WarmthAt(now)>=52?Affect.Love:c.Missing(now)?Affect.Shy:
                    c.MoodAt(now)==1?Affect.Joy:c.MoodAt(now)==3?Affect.Shy:Affect.Neutral;
                if(a==Affect.Neutral)a=c.LivingFace(now);
                if(a!=Affect.Neutral&&brain.CurrentFace==Affect.Neutral)brain.ShowFace(a,1.9,false);
            }
            if(!c.OwnLife||!c.LinkMotion||fixedPose||role.Unreadable||brain.Time<lifeAt||
               brain.IdleSeconds<14||brain.ScheduleMode==2||brain.ScheduleMode==6||brain.ScheduleMode==3||
               (c.Interval>0&&talkAt-brain.Time<12))return;
            Pastime kind=c.ChooseActivity(now,lifeTurn);
            if(brain.BeginActivity(kind)){
                lifeTurn++;lifeAt=brain.Time+c.LifeDelay;Active();
            }
        }
        void CompanionLine(DateTime when,bool fixedPose){
            var draft=role.Data.Copy();
            talkAt=brain.Time+draft.TalkDelay();
            if(draft.Silent(when)||draft.Interval==0)return;
            bool late=when.Hour>=22||when.Hour<6;
            Cue cue=late?Cue.Late:Cue.Idle;
            bool need=Book.Current.Food<35||Book.Current.Power<28||Book.Current.Joy<45;
            string fallback=Book.Current.Food<35?"有点饿，想吃点东西":Book.Current.Power<28?"困啦，想睡一会儿":
                Book.Current.Joy<45?"可以陪我玩会儿吗？":late?"夜深啦，早点休息":
                Book.Weather==1?"滴答滴答，听雨吧":Book.Weather==2?"接住小雪花！":
                draft.Phrase!=""?draft.Phrase:draft.Welcome!=""?draft.Welcome:"今天过得怎么样？";
            if(!need&&!late&&!fixedPose&&draft.CueLines[(int)cue]==""&&draft.Diary.Goals){
                string wish=draft.WishLine(when);
                if(wish!=null&&wish!=lastOpening&&role.TryUpdate(draft)){
                    lastOpening=wish;brain.DisplayWords(wish,SpeechOrigin.Companion,true,SuggestActivity(wish));
                    if(draft.Actions&&draft.ExpressionsOn)brain.ShowFace(Affect.Joy);
                    Active();return;
                }
            }
            string prior=draft.LastStory;
            int sequence=storyIndex++;
            string line=draft.LifeLine(when,sequence,fallback);
            if(line==null)return;
            bool story=prior!=draft.LastStory;
            if(story&&!role.TryUpdate(draft))return;
            bool personal=false;
            if(!story){
                if(draft.MoodAt(when)==2)line=sequence%2==0?"我在呢，慢慢来就好。":"要不要一起安静地看会儿云？";
                else if(draft.TemperAt(when)>=25)line=draft.TemperAt(when)>64?"让我自己安静一小会儿吧。":"气已经消了一半啦。";
                else if(need)line=fallback;
                else if(draft.Missing(when)&&sequence%3==0)line="有点想你啦，想聊的时候我就在这儿。";
                else if(writing==null&&!late&&!fixedPose&&draft.CueLines[(int)cue]==""&&StartOpening(draft.Style(line)))return;
                else if((late||brain.IdleSeconds>=60)&&draft.MoodAt(when)==0&&(draft.CueLines[(int)cue]!=""||sequence%2==0)){
                    personal=true;line=Persona.Line(draft,cue);
                }
            }
            if(!story&&!need&&!late&&draft.Feel&&draft.Bond>=100&&sequence%3==1&&draft.MoodAt(when)==0&&
                draft.CueLines[(int)cue]==""&&draft.TemperAt(when)<7&&!draft.Missing(when)){
                personal=false;
                line=draft.Bond>=450?"老搭档，今天要不要再来一局接球？":draft.Bond>=200?"我们的默契还在吗？来击个掌吧。":"留了一会儿空闲，想一起玩球吗？";
            }
            if(!personal&&!story&&draft.Feel&&draft.Bond>=25&&draft.AddressNow(when)!=""&&!line.StartsWith(draft.AddressNow(when),StringComparison.Ordinal))
                line=draft.AddressNow(when)+"，"+line;
            line=draft.Style(line);
            if(line==lastOpening&&draft.CueLines[(int)cue]=="")return;
            lastOpening=line;
            bool gentle=draft.MoodAt(when)==2||draft.TemperAt(when)>=25;
            var action=draft.Invitations&&!gentle?SuggestActivity(line):Invitation.None;
            brain.DisplayWords(line,SpeechOrigin.Companion,true,action);
            if(personal&&draft.Actions)brain.ShowFace(Persona.Face(draft,cue));
            if(personal&&draft.LinkMotion&&!fixedPose&&!walking&&!brain.SeaDeskBusy&&brain.IdleSeconds>=6)
                brain.Perform(Persona.Move(draft,cue));
            else if(draft.LinkMotion&&!fixedPose&&draft.MoodAt(when)==1)brain.RhythmGesture(4,true);
            Active();
        }
    }
}
