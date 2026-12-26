using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Tuanli {
    internal sealed partial class Rig {
        // Work in a bounded alpha mask. Convert back to the supplied image's
        // coordinate system once, so a padded PNG and a trimmed PNG both fit.
        internal static Rig Fit(Bitmap source){
            if(source==null||source.Width<12||source.Height<24)return Template(false);
            float ratio=source.Width/(float)source.Height;
            if(ratio<.12f||ratio>1.8f)return Template(false);
            float scale=Math.Min(1,320f/Math.Max(source.Width,source.Height));
            int w=(int)Math.Round(source.Width*scale),h=(int)Math.Round(source.Height*scale);
            var mask=new int[w*h];
            using(var sample=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
                using(var g=Graphics.FromImage(sample)){
                    g.CompositingMode=CompositingMode.SourceCopy;
                    g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                    g.DrawImage(source,new Rectangle(0,0,w,h),0,0,source.Width,source.Height,GraphicsUnit.Pixel);
                }
                var data=sample.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,sample.PixelFormat);
                try{Marshal.Copy(data.Scan0,mask,0,mask.Length);}finally{sample.UnlockBits(data);}
            }
            int[] rows=new int[h],cols=new int[w];int count=0;
            for(int i=0;i<mask.Length;i++)if((uint)mask[i]>>24>=88){cols[i%w]++;rows[i/w]++;count++;}
            if(count<96||count>w*h*.95f)return Template(false);
            int l=Array.FindIndex(cols,n=>n>=2),r=Array.FindLastIndex(cols,n=>n>=2);
            int t=Array.FindIndex(rows,n=>n>=2),b=Array.FindLastIndex(rows,n=>n>=2);
            int width=r-l+1,height=b-t+1;
            if(width<12||height<24||width<height*.14f||width>height*1.5f||
                count>width*height*.94f||count<width*height*.06f)return Template(false);
            var body=new FitBody(mask,w,l,t,width,height);
            var result=body.Place();
            for(int i=0;i<26;i+=2){
                result.Points[i]=(l+width*result.Points[i])/w;
                result.Points[i+1]=(t+height*result.Points[i+1])/h;
            }
            return result;
        }

        sealed class FitBody {
            struct Span {
                internal float left,right;
                internal float Mid {get{return (left+right)*.5f;}}
                internal float Size {get{return right-left;}}
            }
            readonly List<Span>[] bands;
            readonly float[] widths,cores;
            readonly int h;
            readonly float aspect,axis;
            float neck,torso;
            bool skirt;
            Rig model;
            static float Limit(float v,float lo,float hi){return Math.Max(lo,Math.Min(hi,v));}
            int Row(float y){return (int)Math.Round(Limit(y,0,1)*(h-1));}
            float Average(float[] values,float y,float radius){
                int a=Row(y-radius),b=Row(y+radius);float sum=0;
                for(int i=a;i<=b;i++)sum+=values[i];
                return sum/(b-a+1);
            }
            internal FitBody(int[] mask,int stride,int x0,int y0,int w,int height){
                h=height;aspect=w/(float)h;
                bands=new List<Span>[h];widths=new float[h];cores=new float[h];
                float sum=0,total=0;
                for(int y=0;y<h;y++){
                    var row=bands[y]=new List<Span>();int offset=(y+y0)*stride+x0;
                    for(int x=0;x<w;){
                        if((uint)mask[offset+x]>>24<88){x++;continue;}
                        int start=x++;
                        while(x<w&&(uint)mask[offset+x]>>24>=88)x++;
                        if(x-start>=Math.Max(1,w/95))row.Add(new Span{left=start/(float)w,right=x/(float)w});
                    }
                    if(row.Count==0)continue;
                    float a=row[0].left,b=row[row.Count-1].right;
                    widths[y]=b-a;
                    if(y>h*.13f&&y<h*.91f){sum+=(a+b)*.5f;total++;}
                }
                float middle=Limit(total>0?sum/total:.5f,.36f,.64f);
                var centres=new List<float>();
                for(int y=0;y<h;y++)foreach(var s in bands[y]){
                    if(s.left>middle+.025f||s.right<middle-.025f)continue;
                    cores[y]=Math.Max(cores[y],s.Size);
                    if(y<h*.7f&&s.Size>.085f&&Math.Abs(s.Mid-middle)<.1f)centres.Add(s.Mid);
                }
                centres.Sort();
                axis=centres.Count>h*.13f?centres[centres.Count/2]:middle;
            }
            float Neck(){
                // A short constriction between the head and shoulders. Compare
                // both edges of the silhouette and the connected centre span.
                float head=0;
                for(int y=Row(.07f);y<=Row(.205f);y++)head=Math.Max(head,cores[y]);
                float prior=Limit(head*aspect*1.02f,.22f,.51f);
                float best=.045f,at=prior;
                for(int i=Row(.13f);i<=Row(.59f);i++){
                    float y=i/(float)h,core=Average(cores,y,.012f);
                    if(core<.035f||Math.Abs(y-prior)>.22f)continue;
                    float headDrop=Average(cores,y-.066f,.027f)-core;
                    float rise=Average(cores,y+.048f,.018f)-core;
                    float taper=Average(widths,y-.07f,.03f)-Average(widths,y,.013f);
                    float score=Math.Min(headDrop,rise)+.24f*taper-.32f*Math.Abs(y-prior);
                    if(score>best){best=score;at=y;}
                }
                return Limit(at,.135f,.58f);
            }
            void Set(int id,float x,float y){
                model.Points[2*id]=Limit(x,.015f,.985f);
                model.Points[2*id+1]=Limit(y,.015f,.985f);
            }
            internal Rig Place(){
                neck=Neck();torso=1-neck;model=Template(neck>.39f);
                Set(0,axis,neck);
                float shoulderY=neck+.082f*torso;
                float baseWidth=Limit(.159f*torso/aspect,.095f,.275f);
                float peak=0,peakY=shoulderY;
                for(int y=Row(neck+.022f*torso);y<=Row(neck+.18f*torso);y++){
                    float span=Average(cores,y/(float)h,.01f);
                    if(span>peak){peak=span;peakY=y/(float)h;}
                }
                // Horizontally stretched arms create one wide, short band.
                bool spread=peak>.83f&&peak>1.85f*Average(widths,neck+.31f*torso,.045f);
                if(spread)shoulderY=peakY;
                float shoulder=spread?baseWidth:Limit(.37f*Average(cores,shoulderY,.02f),.82f*baseWidth,1.24f*baseWidth);
                skirt=Average(cores,neck+.694f*torso,.055f)>.62f;
                if(skirt&&!spread)shoulder=Math.Min(shoulder,.66f*baseWidth);
                float hipY=Pelvis();
                for(int side=-1;side<=1;side+=2){
                    int i=side<0?1:4;
                    Set(i,axis+side*shoulder,shoulderY);
                    if(spread){
                        float end=side<0?.04f:.96f;
                        Set(i+1,(axis+side*shoulder+end)*.5f,shoulderY);Set(i+2,end,shoulderY);
                    }else Arm(i,side,shoulder,shoulderY);
                    Leg(i+6,side,hipY);
                }
                return model;
            }
            bool AboveShoulder(Span candidate){
                // A thin island continuing above the shoulder is normally hair.
                foreach(var s in bands[Row(neck-.025f)]){
                    if(s.Size<.27f&&Math.Abs(s.Mid-axis)>.14f&&
                        Math.Abs(candidate.Mid-s.Mid)<Math.Min(.08f,s.Size*.42f))return true;
                }
                return false;
            }
            void Arm(int id,int side,float shoulder,float sy){
                float reach=Limit(.255f*torso/aspect,shoulder+.03f,.42f);
                float end=neck+.445f*torso,elbow=(sy+end)*.5f;
                float last=0,handX=0,elbowX=0,weight=0;
                int hits=0;
                for(int y=Row(sy+.035f*torso);y<=Row(neck+.61f*torso);y++){
                    float at=y/(float)h;
                    if(cores[y]<.08f&&(hits==0||bands[y].Count<3))continue;
                    // Prefer a detached limb near the shoulder line over the
                    // outermost island, which may be a lock of hair.
                    float best=.17f,pick=0;
                    foreach(var s in bands[y]){
                        float dx=(s.Mid-axis)*side;
                        if(dx<shoulder*.76f||s.Size>.26f||s.Size<.023f||AboveShoulder(s)||
                            s.left<axis+.025f&&s.right>axis-.025f)continue;
                        float cost=Math.Abs(dx-reach)+Math.Abs(s.Size-.105f)*.35f;
                        if(hits>0)cost+=.65f*Math.Abs(dx-handX);
                        if(cost<best){best=cost;pick=dx;}
                    }
                    if(pick<=0)continue;
                    if(last>0&&at-last>.065f*torso)break;
                    if(hits==0&&pick>shoulder+.19f&&at<sy+.085f*torso)continue;
                    hits++;last=at;handX=hits==1?pick:handX*.55f+pick*.45f;
                    if(Math.Abs(at-elbow)<.075f*torso){elbowX+=pick;weight++;}
                }
                float ex=(reach+shoulder)*.5f;
                if(hits>=Math.Max(3,h*torso*.08f)&&last>neck+.30f*torso){
                    end=Limit(last-.018f*torso,neck+.33f*torso,neck+.565f*torso);
                    reach=handX;ex=weight>=2?elbowX/weight:(shoulder+reach)*.5f;
                }else{
                    // A joined sleeve may have no inner gap. Follow the edge
                    // only within a conservative anatomical reach.
                    float edge=Average(widths,end-.03f*torso,.03f)*.5f;
                    if(edge>shoulder&&edge<reach+.13f)reach=Limit(edge-.045f,shoulder*.85f,reach+.06f);
                    if(skirt){end=neck+.37f*torso;reach=Math.Min(reach,.25f*torso/aspect);}
                    ex=(reach+shoulder)*.5f;
                }
                Set(id+1,axis+side*ex,(sy+end)*.5f);Set(id+2,axis+side*reach,end);
            }
            bool Feet(int y,out float left,out float right){
                left=right=0;
                foreach(var s in bands[y]){
                    if(s.Size<.03f||s.Size>.38f||Math.Abs(s.Mid-axis)>.275f)continue;
                    if(s.right<=axis+.015f)left=s.Mid;
                    else if(s.left>=axis-.015f&&right==0)right=s.Mid;
                }
                return left>0&&right>0&&right-left>.065f;
            }
            float Pelvis(){
                int top=-1,n=0;
                for(int y=Row(.95f);y>=Row(neck+.28f*torso);y--){
                    float a,b;
                    if(Feet(y,out a,out b)){top=y;n++;}
                    else if(top>=0&&top-y>Math.Max(2,h/45))break;
                }
                float guess=neck+(skirt?.385f:.425f)*torso;
                if(n<.12f*h*torso)return guess;
                float gap=top/(float)h;
                if(gap>neck+.59f*torso)return guess;
                return Limit(gap-.055f*torso,neck+.315f*torso,neck+.475f*torso);
            }
            void Leg(int id,int side,float hip){
                float step=Limit((skirt?.055f:.088f)*torso/aspect,.055f,.175f);
                float knee=(hip+.96f)*.5f;
                for(int k=0;k<3;k++){
                    float at=k==0?hip:k==1?knee:.96f;
                    float sample=k==0?hip+.10f*torso:at;
                    float sum=0,n=0;
                    for(int y=Row(sample-.035f);y<=Row(sample+.025f);y++){
                        float a,b;
                        if(Feet(y,out a,out b)){sum+=side<0?a:b;n++;}
                    }
                    float x=axis+side*step*(k==0?.87f:1);
                    if(n>=2)x=Limit(sum/n,x-.08f,x+.08f);
                    Set(id+k,x,at);
                }
            }
        }
    }
}
