using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

namespace Tuanli {
    internal enum SpeechOrigin { Notice, Reply, Companion, Reminder }
    internal enum Invitation { None, Five, Snack, Ball, Nap }
    internal sealed partial class Brain {
        internal int MessageId {get;private set;}
        internal bool ExternalSpeech=false,PageLips;
        internal double MessageStart;
        internal SpeechOrigin Source;
        internal Invitation Offer;
        internal bool ShowingWords {get{return Message!=null&&Time<MessageUntil;}}
        internal void ClearWords(){
            Message=null;MessageUntil=0;PageLips=false;Offer=Invitation.None;MessageId++;
        }
        internal void DisplayWords(string line,SpeechOrigin source,bool speak=false,Invitation action=Invitation.None){
            ClearWords();
            if(String.IsNullOrWhiteSpace(line))return;
            Source=source;Message=line;MessageStart=Time;PageLips=speak;Offer=action;
            // Desktop replaces this provisional lifetime after measuring the actual font.
            MessageUntil=Time+Math.Max(4.5,1.8+line.Length*.21);
        }
    }

    // Layout and drawing use the same typographic metrics. Never split a pair,
    // combining mark, emoji modifier, regional flag or a joined emoji sequence.
    internal sealed class SpeechPages {
        internal readonly List<string[]> Pages=new List<string[]>();
        internal readonly List<int> Offsets=new List<int>();
        internal float Widest;
        internal int Rows;
        internal static StringFormat Format(){
            var f=(StringFormat)StringFormat.GenericTypographic.Clone();
            f.FormatFlags|=StringFormatFlags.NoWrap|StringFormatFlags.MeasureTrailingSpaces;
            f.Trimming=StringTrimming.None;
            return f;
        }
        static int Code(string s,int at){
            return Char.IsSurrogatePair(s,at)?Char.ConvertToUtf32(s,at):s[at];
        }
        static bool Flag(int cp){return cp>=0x1f1e6&&cp<=0x1f1ff;}
        static List<int> Boundaries(string s){
            var points=new List<int>();
            int flags=0,prev=-1;
            var it=StringInfo.GetTextElementEnumerator(s);
            while(it.MoveNext()){
                int i=it.ElementIndex,cp=Code(s,i);
                if(i==0||!(cp==0x200d||prev==0x200d||cp>=0x1f3fb&&cp<=0x1f3ff||
                    cp==0xfe0f||cp==0xfe0e||Flag(cp)&&flags%2==1||cp>=0xe0020&&cp<=0xe007f))points.Add(i);
                flags=Flag(cp)?flags+1:0;prev=cp;
            }
            points.Add(s.Length);return points;
        }
        static bool Word(char c){return c<128&&(Char.IsLetterOrDigit(c)||c=='_'||c=='\'');}
        static int ChooseBreak(string s,List<int> p,int start,int end){
            if(end==p.Count-1)return end;
            int min=start+1;
            // Keep a short quoted label together. If only a syllable or two
            // would remain, move a final clause with it instead.
            int stop=end;
            if(end-start>=8&&p.Count-1-end<=2){
                stop-=2;
                for(int j=end-2;j>start+(end-start)/2;j--){
                    if("。，；！？、,.!?; ".IndexOf(s[p[j]-1])>=0){stop=j;break;}
                }
            }
            for(int j=stop-1;j>=Math.Max(start+1,stop-4);j--){
                if("」』】”’）".IndexOf(s[p[j]])>=0)break;
                if("「『【“‘（".IndexOf(s[p[j]])>=0){stop=j;break;}
            }
            for(int i=stop;i>min;i--){
                char first=s[p[i]],last=s[p[i]-1];
                if("，。、！？：；）》】”’」』,.;!?:%)]".IndexOf(first)>=0||"（《【“‘「『([".IndexOf(last)>=0)continue;
                if(Word(last)&&Word(first)){
                    if(end-i>=Math.Max(4,(end-start)/3))return end;
                    continue;
                }
                return i;
            }
            return end;
        }
        internal SpeechPages(Graphics g,Font font,string text,float width,int rows){
            var all=new List<string>();var starts=new List<int>();
            int offset=0;
            using(var fmt=Format()){
                string clean=(text??"").Replace("\r\n","\n").Replace('\r','\n').Replace("\t","    ").Trim();
                foreach(var para in clean.Split('\n')){
                    var p=Boundaries(para);
                    if(para.Length==0){starts.Add(offset);all.Add("");}
                    for(int i=0;i<p.Count-1;){
                        // A bounded prefix avoids measuring a multi-kilobyte suffix on every line.
                        int lo=i+1,hi=Math.Min(p.Count-1,i+160);
                        while(lo<hi){
                            int mid=(lo+hi+1)/2;
                            string part=para.Substring(p[i],p[mid]-p[i]);
                            if(g.MeasureString(part,font,PointF.Empty,fmt).Width<=width)lo=mid;
                            else hi=mid-1;
                        }
                        int end=ChooseBreak(para,p,i,lo);
                        string line=para.Substring(p[i],p[end]-p[i]);
                        starts.Add(offset+p[i]);all.Add(line);
                        Widest=Math.Max(Widest,g.MeasureString(line,font,PointF.Empty,fmt).Width);
                        i=end;
                    }
                    offset+=para.Length+1;
                }
            }
            int limit=Math.Max(1,rows);
            for(int start=0;start<all.Count;){
                if(String.IsNullOrWhiteSpace(all[start])){start++;continue;}
                int n=Math.Min(limit,all.Count-start);
                if(n>=3&&all.Count-start==n+1)n--; // avoid a lone last line
                int count=n;
                while(count>1&&String.IsNullOrWhiteSpace(all[start+count-1]))count--;
                Offsets.Add(starts[start]);Pages.Add(all.GetRange(start,count).ToArray());
                Rows=Math.Max(Rows,count);start+=n;
            }
            if(Pages.Count==0){Offsets.Add(0);Pages.Add(new[]{""});Rows=1;}
        }
        internal int AtOffset(int offset){
            int p=Offsets.BinarySearch(offset);
            return p<0?Math.Max(0,~p-1):p;
        }
        internal double Seconds(int index,int speed){
            double units=0;
            foreach(string line in Pages[index])foreach(char ch in line){
                if(Char.IsLowSurrogate(ch))continue;
                units+=Char.IsPunctuation(ch)?1.55:ch<128?.47:1;
            }
            return Math.Max(4.5,1.65+units*.218)*(speed==0?1.46:speed==2?.73:1);
        }
    }

    internal sealed class SpeechReader {
        internal readonly SpeechPages Text;
        internal int Page {get;private set;}
        internal bool Pinned=false,Hover;
        internal double Remaining {get;private set;}
        double last,duration;
        readonly int speed;
        internal double Fraction {get{return Math.Min(1,Math.Max(0,Remaining/duration));}}
        internal bool Paused {get{return Hover||Pinned;}}
        internal SpeechReader(SpeechPages text,int rate,double now,int page=0){
            Text=text;speed=rate;Go(page,now);
        }
        internal void Go(int page,double now){
            Page=Math.Max(0,Math.Min(Text.Pages.Count-1,page));
            Remaining=duration=Text.Seconds(Page,speed);last=now;
        }
        internal bool Step(double now,bool over){
            // No skipped pages after suspend, a window drag, or a busy UI thread.
            if(!over&&!Paused)Remaining-=Math.Max(0,Math.Min(.35,now-last));
            Hover=over;last=now;
            if(Remaining>0||Paused)return true;
            if(Page+1>=Text.Pages.Count)return false;
            Go(Page+1,now);return true;
        }
    }
}
