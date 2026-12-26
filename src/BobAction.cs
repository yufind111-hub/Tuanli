using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Tuanli {
    internal sealed partial class Brain {
        // Persistent activities are chosen by an explicit user request, never by generated text.
        double chatWorkUntil,chatStep;
        int danceBeats;
        internal void ClearChatMotion(){chatWorkUntil=0;danceBeats=0;}
        internal void StepChatMotion(){
            if(Time<chatStep)return;
            if(Holding||Party||Sleeping||Playing||State==Mood.Drag||State==Mood.Feed){ClearChatMotion();return;}
            if(Time<chatWorkUntil){Key();chatStep=Time+.14;}
            else if(danceBeats>0){
                var save=Interacted;
                try{
                    Interacted=null;
                    if(--danceBeats%2==0)Enter(Mood.Happy,.75);
                    else HighFive(danceBeats==3?-1:1);
                    chatStep=Time+.72;
                }finally{Interacted=save;}
            }
        }
        internal string ChatCommand(string text,string name="鲍勃"){
            string key=Regex.Replace(text.Trim(),@"[\s，。！、!,.？?]+","");
            var prefix=Regex.Replace(name,@"[\s，。！、!,.？?]+","");
            if(prefix.Length>0&&key.Length>prefix.Length&&key.StartsWith(prefix,StringComparison.Ordinal))key=key.Substring(prefix.Length);
            key=Regex.Replace(key,@"^(?:Bob)?(?:请你|请|我们|陪我|跟我|和我|来)?(?:一起)?","");
            key=Regex.Replace(key,@"(?:好吗|好不好|吧|呀|啦|哦)$","");
            string answer; Mood action;
            switch(key){
                case "接球":case "玩球":case "玩个球":case "玩玩球":
                    action=Mood.Play;answer="接住啦！拖住小球，再把它抛给我吧。";break;
                case "收球":case "别玩球了":case "把球收起来":
                    action=Mood.Idle;answer="球收好啦，给你留个位置。";break;
                case "击掌":case "击个掌":case "挥手":case "挥挥手":case "招手":case "打个招呼":
                    action=Mood.Five;answer="啪！接住我的好运气！";break;
                case "睡觉":case "去睡觉":case "晚安":case "休息一下":
                    action=Mood.Sleep;answer="晚安，愿你做个好梦。";break;
                case "起床":case "醒醒":case "醒来":
                    action=Mood.Wake;answer="我在！今天也一起加油。";break;
                case "跳舞":case "跳支舞":case "跳个舞":case "给我跳个舞":case "给我跳支舞":
                    action=Mood.Happy;answer="跟我打个拍子，一、二、三！";break;
                case "工作":case "打字":case "敲键盘":case "开始工作":
                    action=Mood.Idle;answer="我在这儿陪你，先从一小步开始。";break;
                case "我回来了":case "我回来啦":
                    action=Mood.Five;answer="欢迎回来，今天过得怎么样？";break;
                case "你真可爱":case "你好可爱":case "夸夸你":
                    action=Mood.Happy;answer="听你这么说，有点不好意思啦。";break;
                case "摸头":case "摸摸头":case "摸摸你的头":
                    action=Mood.Pet;answer="好舒服，再摸一下吧。";break;
                case "笑一个":case "开心一点":case "欢呼":case "庆祝一下":
                    action=Mood.Happy;answer="耶！这一刻值得庆祝！";break;
                case "抱抱":case "抱抱我":case "抱一下":
                    action=Mood.Pet;answer="抱紧你。先歇一小会儿，我陪着你。";break;
                default:return null;
            }
            if(Party||Holding||State==Mood.Drag)return "等我忙完手上的动作，再叫我一下吧。";
            var save=Interacted;
            try{
                Interacted=null;
                ClearChatMotion();
                if(action!=Mood.Sleep)Wake();
                if(key.EndsWith("舞",StringComparison.Ordinal)){danceBeats=4;chatStep=Time+.72;}
                switch(action){
                    case Mood.Play:Play(true);break;
                    case Mood.Idle:
                        Play(false);
                        if(key=="工作"||key=="打字"||key=="敲键盘"||key=="开始工作"){
                            Enter(Mood.Idle,0);chatWorkUntil=Time+4;chatStep=Time;StepChatMotion();
                        }
                        break;
                    case Mood.Sleep:Nap();break;
                    case Mood.Wake:Enter(Mood.Wake,1);break;
                    case Mood.Five:HighFive(1);break;
                    default:Enter(action,1.9);break;
                }
            }finally{Interacted=save;}
            return answer;
        }
        internal void Respond(string input,string reply,string expression){
            if(Holding||Playing||Party||State==Mood.Drag||Sleeping)return;
            var save=Interacted;
            try{
                Interacted=null;lastActivity=Time;
                if(expression=="sadness"||expression=="sad"||Regex.IsMatch(input,"难过|伤心|失落|好累|委屈|不开心|焦虑|失眠|紧张"))
                    Enter(Mood.Pet,1.8);
                else if(expression=="joy"||expression=="happy"||Regex.IsMatch(input+reply,"打打气|开心|加油|太棒|恭喜|祝贺|哈哈|真棒|喜欢你|好消息|成功了|可爱"))
                    Enter(Mood.Happy,1.9);
                else if(expression=="surprise"||Regex.IsMatch(input,"你好|嗨|早上好|再见|拜拜"))HighFive(-1);
                else Enter(Mood.Look,1.6);
            }finally{Interacted=save;}
        }
    }
}
