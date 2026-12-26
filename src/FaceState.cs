using System;
using System.Diagnostics;

namespace Tuanli {
    // Values are serialized in character profiles. Append new choices after Love.
    internal enum Affect { Neutral, Joy, Sulky, Shy, Angry, Plead, Proud, Sleepy, Hungry, Surprise, Sad, Deadpan, Love }

    internal struct FacePose {
        internal float Lid,Smile,Slant,Blush,Shine,Tear,Heart,Flat,Gap,Width,Curl,Round,Side,Drool,Heat,Wide;
        internal void Add(Affect a,float k){
            float width=29,gap=24,curl=7;
            switch(a){
                case Affect.Joy: Lid+=k;Smile+=k;Blush+=.7f*k;gap=29;width=38;curl=13;break;
                case Affect.Sulky: Lid+=.33f*k;Slant+=.78f*k;Side+=k;Blush+=.8f*k;gap=0;curl=-11;width=19;break;
                case Affect.Shy: Lid+=.16f*k;Slant-=.45f*k;Blush+=k;Side-=.5f*k;gap=1;curl=9;width=17;break;
                case Affect.Angry: Slant+=k;Heat+=k;gap=10;curl=-18;width=28;break;
                case Affect.Plead: Tear+=.72f*k;Slant-=k;Blush+=.6f*k;gap=0;curl=-10;width=18;break;
                case Affect.Proud: Lid+=.36f*k;Slant+=.65f*k;Shine+=k;gap=1;curl=18;width=32;break;
                case Affect.Sleepy: Lid+=.94f*k;Round+=k;gap=14;width=12;curl=0;break;
                case Affect.Hungry: Shine+=k;Drool+=k;gap=20;width=36;break;
                case Affect.Surprise: Wide+=k;Round+=k;gap=24;width=20;curl=0;break;
                case Affect.Sad: Tear+=k;Slant-=k;Lid+=.29f*k;gap=2;curl=-15;width=27;break;
                case Affect.Deadpan: Lid+=.54f*k;Flat+=k;gap=0;curl=0;width=22;break;
                case Affect.Love: Heart+=k;Blush+=k;gap=22;curl=12;width=33;break;
            }
            Width+=width*k;Gap+=gap*k;Curl+=curl*k;
        }
    }

    internal sealed partial class Brain {
        internal static readonly string[] Faces={"自动","开心","傲娇","害羞","生气","委屈","得意","困倦","贪吃","惊讶","难过","无语","喜欢"};
        internal bool ExpressionsOn=true,SpeechOn=true,FollowEyes=true;
        readonly float[] origin=new float[Faces.Length];
        double faceStart,faceHold;
        Affect target;
        bool directed;
        float[] levels;
        double voiceStart,step;
        Stopwatch clockVoice;
        int voiceId;
        internal bool Talking {get{return levels!=null&&VoicePosition<levels.Length;}}
        double VoicePosition {get{return levels==null?0:(clockVoice==null?Time-voiceStart:clockVoice.Elapsed.TotalSeconds)/step;}}
        internal float Lip {
            get{
                if(!SpeechOn||Sleeping||levels==null)return 0;
                double t=VoicePosition;
                if(t<0||t>=levels.Length)return 0;
                int i=(int)t;
                float next=i+1==levels.Length?0:levels[i+1];
                return levels[i]+(float)(t-i)*(next-levels[i]);
            }
        }
        internal void StopSpeaking(){levels=null;clockVoice=null;voiceId++;}
        internal void EndClip(int ticket){if(ticket==voiceId)StopSpeaking();}
        internal void SpeakText(string text){SpeakPage(text,8.12);}
        internal void SpeakPage(string text,double seconds){
            StopSpeaking();
            if(!SpeechOn||String.IsNullOrWhiteSpace(text))return;
            // Store only the envelope. Punctuation contributes a silent beat.
            int count=text.Length;
            levels=new float[count*3+1];
            step=Math.Min(.052,Math.Max(.012,(seconds-.2)/levels.Length));voiceStart=Time;
            for(int i=0;i<count;i++){
                char c=text[i];
                if(Char.IsPunctuation(c)||Char.IsWhiteSpace(c))continue;
                levels[3*i+1]=.57f+(c%8)*.06f;
                levels[3*i+2]=.25f+(c%5)*.08f;
            }
        }
        // Canonical PCM emitted by BobVoice and validated by VtChannel.
        internal static float[] Envelope(byte[] wav){
            if(wav==null||wav.Length<45||BitConverter.ToInt16(wav,20)!=1)return null;
            int channels=BitConverter.ToUInt16(wav,22),hz=BitConverter.ToInt32(wav,24);
            int bits=BitConverter.ToUInt16(wav,34),bytes=bits/8,stride=channels*bytes;
            if(channels<1||channels>2||bits%8!=0||bytes<1||bytes>4||hz<8000||hz>192000||
                BitConverter.ToUInt16(wav,32)!=stride||BitConverter.ToInt32(wav,28)!=hz*stride||(wav.Length-44)%stride!=0)return null;
            int block=hz/40*stride;
            float[] data=new float[1+(wav.Length-45)/block];
            for(int i=0,start=44;i<data.Length;i++,start+=block){
                int end=Math.Min(wav.Length,start+block);
                double energy=0;
                for(int p=start;p<end;p+=bytes){
                    int raw=bytes==1?wav[p]-128:(sbyte)wav[p+bytes-1];
                    for(int j=bytes-2;j>=0;j--)raw=(raw<<8)|wav[p+j];
                    double value=(raw<<(32-bits))/2147483648.0;
                    energy+=value*value;
                }
                double rms=Math.Sqrt(energy*bytes/(end-start));
                data[i]=(float)Math.Min(1,Math.Sqrt(Math.Max(0,rms-.009)*4.8));
            }
            return data;
        }
        internal int BeginClip(float[] envelope,int sampleRate){
            StopSpeaking();
            if(SpeechOn&&envelope!=null&&sampleRate>=8000){
                levels=envelope;step=(sampleRate/40)/(double)sampleRate;
                clockVoice=Stopwatch.StartNew();
            }
            return voiceId;
        }
        float Weight(int index){
            float mix=(float)Ease((Time-faceStart)/.17);
            return origin[index]*(1-mix)+(index==(int)target?mix*(float)(1-Ease((Time-faceHold)/.34)):0);
        }
        internal FacePose Expression {
            get{
                FacePose p=new FacePose();
                float rest=1;
                if(ExpressionsOn&&!Sleeping)for(int i=1;i<origin.Length;i++){
                    float k=Weight(i);
                    if(k>0){p.Add((Affect)i,k);rest-=k;}
                }
                p.Add(Affect.Neutral,Math.Max(0,rest));
                return p;
            }
        }
        internal Affect CurrentFace {get{return ExpressionsOn&&!Sleeping&&Time<faceHold+.34?target:Affect.Neutral;}}
        internal void ResetFace(){
            StopSpeaking();Array.Clear(origin,0,origin.Length);target=Affect.Neutral;directed=false;faceHold=0;
        }
        internal void ShowFace(Affect face,double seconds=3.2,bool custom=true){
            if(!ExpressionsOn||(!custom&&directed&&Time<faceHold))return;
            if(face!=Affect.Neutral&&face==target&&Time<faceHold){
                faceHold=Math.Max(faceHold,Time+seconds);directed=custom||directed;return;
            }
            for(int i=1;i<origin.Length;i++)origin[i]=Weight(i);
            directed=custom;target=face;faceStart=Time;faceHold=Time+seconds;
        }
        void MoodFace(Mood mood,double duration){
            Affect face;
            switch(mood){
                case Mood.Pet:face=Affect.Shy;break;
                case Mood.Happy:case Mood.Five:case Mood.Bounce:case Mood.Midnight:case Mood.Spring:face=Affect.Joy;break;
                case Mood.Angry:face=Affect.Angry;break;
                case Mood.Poke:case Mood.Drag:case Mood.Wake:face=Affect.Surprise;break;
                case Mood.Sad:face=Affect.Sad;break;
                case Mood.Feed:case Mood.Lick:face=Affect.Hungry;break;
                case Mood.Yawn:face=Affect.Sleepy;break;
                case Mood.Sleep:ResetFace();return;
                default:return;
            }
            ShowFace(face,Math.Max(.25,Math.Min(2,duration)),false);
        }
    }
}
