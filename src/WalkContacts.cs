using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Tuanli {
    // Track the planted shoe along the lower silhouette of an in-place walk.
    // All sampling is done once per clip. No bitmap reads on the render thread
    // after the first analysis, even while scrubbing and editing the trim.
    internal sealed class WalkContacts {
        internal struct Sample {
            internal float Right,Left,Floor;
            internal byte[] Signature;
            internal static Sample Read(Bitmap frame) {
                int w=frame.Width,h=frame.Height;
                var pixels=new int[w*h];
                var data=frame.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                try {Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}
                finally {frame.UnlockBits(data);}
                var s=new Sample{Right=-1,Left=-1,Floor=h-1,Signature=new byte[32*64*2]};
                // Compare premultiplied colour and coverage. Chroma noise in
                // transparent padding must not turn a held frame into a new pose.
                for(int j=0;j<64;j++)for(int i=0;i<32;i++){
                    int p=pixels[((2*j+1)*h/128)*w+(2*i+1)*w/64],k=(j*32+i)*2;
                    int alpha=(int)((uint)p>>24);
                    s.Signature[k]=(byte)alpha;
                    s.Signature[k+1]=(byte)(((p>>8)&255)*alpha/255);
                }
                int min=Math.Max(3,h/25);
                for(int y=h-1;y>=h*9/10;y--){
                    int width=0;
                    for(int i=y*w;i<(y+1)*w;i++)if(pixels[i]<0)width++;
                    if(width<min/2)continue;
                    s.Floor=y+1;
                    // A heel and the toe can touch at different heights.
                    // Keep the line just above the sole, below crossing shins.
                    int row=Math.Max(0,Math.Min((int)Math.Round(.97*h),y-1));
                    int begin=-1;
                    for(int x=0;x<=w;x++){
                        if(x<w&&pixels[row*w+x]<0){if(begin<0)begin=x;continue;}
                        if(begin<0)continue;
                        if(x-begin>=min&&x-begin<h*.27){
                            s.Right=begin+.32f*(x-1-begin);
                            if(s.Left<0)s.Left=w-x+.32f*(x-1-begin);
                        }
                        begin=-1;
                    }
                    break;
                }
                return s;
            }
            internal double Difference(Sample other){
                int sum=0;
                for(int i=0;i<Signature.Length;i++)sum+=Math.Abs(Signature[i]-other.Signature[i]);
                return sum/(double)(Signature.Length/2);
            }
        }
        internal readonly int[] Frames;
        internal readonly double[] Times,Travel;
        internal readonly float[] Ground;
        internal int Steps {get;private set;}
        internal int SuggestedDistance {get;private set;}
        internal bool Reliable {get{return Steps>0;}}
        internal WalkContacts(Sample[] samples,int first,int last,bool left,int w,int h) {
            var keys=new List<int>();
            for(int i=first;i<=last;i++)
                if(keys.Count==0||samples[i].Difference(samples[keys[keys.Count-1]])>1.05)keys.Add(i);
            if(keys.Count>1&&samples[keys[0]].Difference(samples[keys[keys.Count-1]])<=1.05)keys.RemoveAt(keys.Count-1);
            Frames=keys.ToArray();
            int n=Frames.Length;
            Times=new double[n+1];Travel=new double[n+1];Ground=new float[samples.Length];
            if(n<8||w>h*1.2||h<50)return;
            var changeFoot=new bool[n];var pos=new double[n];var delta=new double[n];var motion=new double[n];
            double total=0,change=0;
            int steps=0,lastStep=-1,firstStep=-1;
            for(int i=0;i<n;i++){
                Sample s=samples[Frames[i]];
                pos[i]=left?s.Left:s.Right;
                if(pos[i]<0||s.Floor<h*.95)return;
            }
            for(int i=0;i<n;i++){
                int j=(i+1)%n;
                double d=pos[i]-pos[j];
                // A forward reset of the support point is a change of foot,
                // never an instruction to slide the character backwards.
                if(d<-.053*h){
                    if(lastStep>=0&&i-lastStep<3)return;
                    if(firstStep<0)firstStep=i;
                    lastStep=i;steps++;changeFoot[i]=true;
                }
                delta[i]=Math.Min(h*.05,Math.Max(0,d));
                total+=delta[i];
                change+=motion[i]=samples[Frames[i]].Difference(samples[Frames[j]]);
            }
            if(steps<2||steps%2!=0||steps>32||n+firstStep-lastStep<3||
                total<h*.05*steps||total>h*.29*steps||change<=0)return;
            Steps=steps;
            SuggestedDistance=Math.Max(24,Math.Min(180,(int)Math.Round(total*Math.Min(398.0/w,322.0/h)*2/steps)));
            // Smooth noisy heel locations over the two neighbouring poses.
            // A greater change in silhouette gets a little more display time.
            // Times and travel are independent, cyclic and each sum to one.
            for(int i=0;i<n;i++){
                int p=(i+n-1)%n,q=(i+1)%n;
                double step=delta[i];
                if(!changeFoot[i]){
                    if(!changeFoot[p])step+=.11*(delta[p]-delta[i]);
                    if(!changeFoot[q])step+=.11*(delta[q]-delta[i]);
                }
                step/=total;
                Travel[i+1]=Travel[i]+step;
                Times[i+1]=Times[i]+.68/n+.24*step+.08*motion[i]/change;
                float floor=samples[Frames[i]].Floor;
                Ground[Frames[i]]=(h-floor)*.86f;
            }
            Travel[n]=Times[n]=1;
        }
        internal int Slot(double fraction){
            int k=Array.BinarySearch(Times,fraction+1e-9);
            return Math.Max(0,Math.Min(Frames.Length-1,k>=0?k:~k-1));
        }
        internal double TimeOf(int frame){
            int i=Array.BinarySearch(Frames,frame);
            return Times[i>=0?i:Math.Max(0,~i-1)];
        }
    }

    internal sealed partial class VideoWalk {
        WalkContacts.Sample[] measurements;
        WalkContacts track;
        int startAt,endAt;
        bool facesLeft;
        internal bool Stabilize=true;
        void PrepareContacts(){
            var found=new WalkContacts.Sample[Count];
            for(int i=0;i<Count;i++)found[i]=WalkContacts.Sample.Read(pictures[i]);
            measurements=found;
        }
        internal WalkContacts Contacts {
            get {
                if(track!=null&&startAt==First&&endAt==Last&&facesLeft==Left)return track;
                if(measurements==null)PrepareContacts();
                startAt=First;endAt=Last;facesLeft=Left;
                track=new WalkContacts(measurements,First,Last,Left,pictures[0].Width,pictures[0].Height);
                return track;
            }
        }
        internal bool Tracked {get{return Stabilize&&Contacts.Reliable&&Contacts.Steps==Cycles*2;}}
        internal double TimeOf(int frame){
            return Tracked?Contacts.TimeOf(frame)*Duration:(frame-First)*Seconds/Count;
        }
        internal double TravelAt(double elapsed){
            if(!Tracked)return Tuanli.Gait.Progress(elapsed/Gait.Seconds)*Distance;
            double t=elapsed/Duration,loops=Math.Floor(t);
            int k=Contacts.Slot(t-loops);
            return (loops+Contacts.Travel[k])*Distance*Cycles;
        }
        internal double Advance(int width,ref double phase,double dt,double elapsed){
            if(!Tracked)return Gait.Advance(width,ref phase,dt);
            phase=WalkCycle.Wrap(phase+dt/Gait.Seconds);
            return (TravelAt(elapsed+dt)-TravelAt(elapsed))*width/440.0;
        }
    }
}
