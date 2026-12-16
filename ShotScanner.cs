using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MidwayAtlas {
// Detection runs on a background thread, on frozen WPF bitmap sources. No network or OCR dependency.
internal sealed class ShotScanner {
    public const int Relics=1, Antiques=2, Heroes=3;
    public class Result {
        public int Kind, Colored, Unresolved;
        public string[] Candidates;
        public HashSet<string> Found=new HashSet<string>();
        public HashSet<string> Review=new HashSet<string>();
        public double Weakest=1, Average;
        public int X,Y,W,H;
    }
    readonly Dictionary<int,Lazy<Templates>> templates=new Dictionary<int,Lazy<Templates>>();
    public ShotScanner(Catalog db, Func<string,BitmapSource> read){
        Register(Antiques,db.achievementAntiques,read);
        Register(Heroes,db.heroes.Select(h=>"map."+h.id).ToArray(),read);
        Register(Relics,db.souvenirs.Select(item=>item.id).OrderBy(id=>id.ToUpperInvariant(),StringComparer.Ordinal).ToArray(),read);
    }
    void Register(int kind,string[] keys,Func<string,BitmapSource> read){
        // Read frozen images on the UI thread. Compute descriptors once on
        // first use in the worker, sharing them across layout candidates.
        var icons=keys.Select(read).ToArray();
        templates[kind]=new Lazy<Templates>(()=>new Templates(kind,keys,icons));
    }
    sealed class Templates {
        public readonly string[] Keys;
        public readonly Patch Patch;
        public readonly float[][] Regular,Gray;
        public Templates(int kind,string[] keys,BitmapSource[] icons){
            Keys=keys;Patch=new Patch(kind);
            Regular=new float[keys.Length][];Gray=new float[keys.Length][];
            for(int i=0;i<keys.Length;i++){
                var t=new Frame(icons[i],true);
                double h=kind==Relics?t.W:t.H;
                Regular[i]=Feature(t,Patch,t.W*.5,t.H*.5,t.W,h,kind==Heroes?1:0,4);
                if(kind==Relics)Gray[i]=Feature(t,Patch,t.W*.5,t.H*.5,t.W,h,2,4);
            }
        }
    }
    public static BitmapSource Read(string path){
        using(var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            if(s.Length>80000000)throw new InvalidDataException("图片超过 80 MB，请裁出成就浮窗后导入。");
            var frame=BitmapDecoder.Create(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.None).Frames[0];
            CheckSize(frame);
            var copy=new WriteableBitmap(frame);copy.Freeze();return copy;
        }
    }
    static void CheckSize(BitmapSource source){
        if(source.PixelWidth<200||source.PixelHeight<22)throw new InvalidDataException("图片太小，请保留完整的成就图标区域。");
        if(source.PixelWidth>14000||source.PixelHeight>14000||(long)source.PixelWidth*source.PixelHeight>48000000)
            throw new InvalidDataException("图片分辨率过高，请裁出成就浮窗再导入。");
    }
    sealed class Frame {
        public int W,H;
        public byte[] P;
        public Frame(Frame source,Box area){
            W=area.Width;H=area.Height;
            P=new byte[W*H*4];
            for(int y=0;y<H;y++)
                Buffer.BlockCopy(source.P,4*((y+area.Top)*source.W+area.Left),P,4*y*W,4*W);
        }
        public Frame(BitmapSource src,bool icon=false){
            W=src.PixelWidth;H=src.PixelHeight;
            P=new byte[W*H*4];
            BitmapSource raw=src;
            if(src.Format!=PixelFormats.Bgra32&&src.Format!=PixelFormats.Bgr32)
                raw=new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0);
            raw.CopyPixels(P,W*4,0);
            if(icon&&raw.Format!=PixelFormats.Bgr32){
                for(int i=0;i<P.Length;i+=4){
                    int a=P[i+3];if(a==255)continue;
                    for(int k=0;k<3;k++)P[i+k]=(byte)((P[i+k]*a+29*(255-a)+127)/255);
                }
            }
        }
        // The three achievement tooltips have the same dark body and uninterrupted outer gutters.
        public int Pass;
        public bool Relax {get{return Pass==2;}}
        public bool Back(int x,int y){
            int i=(x+y*W)*4;
            // On a lossless screenshot, separate the flat panel from similarly
            // dark game backgrounds before allowing JPEG and resize artifacts.
            if(Pass==0)return Math.Abs(P[i]-33)<=2&&Math.Abs(P[i+1]-30)<=2&&Math.Abs(P[i+2]-25)<=2;
            if(Relax){
                int light=P[i+2]+2*P[i+1]+P[i];
                return light>=72&&light<=158&&Math.Abs(P[i]-P[i+2])<34;
            }
            return P[i+1]>=22&&P[i+1]<=38&&P[i+2]>=16&&P[i+2]<=33&&P[i]>=24&&P[i]<=42 &&
                   P[i+1]-P[i+2]>=0 && P[i]-P[i+1]>=-2;
        }
        // Estimate the panel bounds from its gutters if a JPEG broke the
        // continuous border or a capture included much of the surrounding UI.
        public Box GutterBounds(){
            int[] rows=new int[H],cols=new int[W];
            int left=W,top=H,right=0,bottom=0;
            for(int y=0,i=0;y<H;y++)for(int x=0;x<W;x++,i+=4){
                if(Math.Abs(P[i]-33)>4||Math.Abs(P[i+1]-30)>4||Math.Abs(P[i+2]-25)>4)continue;
                rows[y]++;cols[x]++;
            }
            int minRow=Math.Max(8,rows.Max()/20),minCol=Math.Max(3,cols.Max()/20);
            for(int y=0;y<H;y++)if(rows[y]>=minRow){top=Math.Min(top,y);bottom=y+1;}
            for(int x=0;x<W;x++)if(cols[x]>=minCol){left=Math.Min(left,x);right=x+1;}
            int width=right-left,height=bottom-top;
            if(width<180||height<18||width>4000||height>width*1.65||height<width*.06)return null;
            if(width>.94*W&&height>.94*H)return null;
            // Allow for antialiasing at the edges and a missing top band.
            int pad=Math.Max(3,width/70);
            left=Math.Max(0,left-pad);top=Math.Max(0,top-pad);
            right=Math.Min(W,right+pad);bottom=Math.Min(H,bottom+pad);
            return new Box{Left=left,Top=top,Width=right-left,Height=bottom-top};
        }
        // Relative to the tooltip background RGB(25,30,33). Dark silhouettes
        // matter as much as highlights for the short grids.
        public int Signal(int pos,bool compact){
            int peak=Math.Max(P[pos],Math.Max(P[pos+1],P[pos+2]));
            return compact?Math.Min(60,Math.Abs(peak-33)):Math.Max(0,Math.Min(70,peak-42));
        }
        public double Chroma(double cx,double cy,double radius){
            int n=0, sum=0;
            for(int y=Math.Max(0,(int)(cy-radius));y<Math.Min(H,cy+radius);y++)
            for(int x=Math.Max(0,(int)(cx-radius));x<Math.Min(W,cx+radius);x++){
                if((x+.5-cx)*(x+.5-cx)+(y+.5-cy)*(y+.5-cy)>radius*radius)continue;
                int p=(y*W+x)*4, b=P[p],g=P[p+1],r=P[p+2];n++;
                sum+=Math.Max(r,Math.Max(b,g))-Math.Min(r,Math.Min(b,g));
            }
            return n==0?0:sum/(double)n;
        }
        public void Sample(double x,double y,out double r,out double g,out double b){
            x=Math.Max(0,Math.Min(W-1.001,x-.5));y=Math.Max(0,Math.Min(H-1.001,y-.5));
            int ix=(int)x,iy=(int)y,i=(iy*W+ix)*4,j=i+W*4;
            x-=ix;y-=iy;
            double tl=(1-x)*(1-y),tr=x*(1-y),bl=(1-x)*y,br=x*y;
            r=tl*P[i+2]+tr*P[i+6]+bl*P[j+2]+br*P[j+6];
            g=tl*P[i+1]+tr*P[i+5]+bl*P[j+1]+br*P[j+5];
            b=tl*P[i]+tr*P[i+4]+bl*P[j]+br*P[j+4];
        }
    }
    sealed class Box {
        public int Kind,Left,Top,Width,Height,Columns;
        public Axis Horizontal,Vertical;
        public double Scale {get{return Width/579.0;}}
    }
    // A snip may contain the entire icon grid but neither edge of its tooltip.
    // Infer both pitches and origins from the repeating faces and dark gaps.
    sealed class Axis {
        public double First,Pitch,Score;
        public int Start,End;
    }
    static double[] Profile(Frame a,bool horizontal,int start,int end,bool compact=false){
        int length=horizontal?a.W:a.H;
        var v=new double[length+1];
        int y0=horizontal?start:0,y1=horizontal?end:a.H;
        int x0=horizontal?0:start,x1=horizontal?a.W:end;
        for(int y=y0;y<y1;y++){
            int pos=4*(y*a.W+x0);
            for(int x=x0;x<x1;x++,pos+=4)v[(horizontal?x:y)+1]+=a.Signal(pos,compact);
        }
        double sum=0;
        for(int i=1;i<=length;i++){sum+=v[i];v[i]=sum/(end-start);}
        return v;
    }
    static double Integral(double[] profile,double at){
        if(at<=0)return 0;
        int i=(int)at;
        if(i>=profile.Length-1)return profile[profile.Length-1];
        return profile[i]+(at-i)*(profile[i+1]-profile[i]);
    }
    // The title above a two-row grid can look like a bright third row.
    // Measure each line inside the columns relative to their vertical gutters
    // so text and uniform header backgrounds do not become candidates.
    static double[] RowProfile(Frame a,Axis x,int cols){
        var rows=new double[a.H+1];
        int inner=Math.Max(1,(int)(x.Pitch*.28));
        for(int y=0;y<a.H;y++){
            double face=0,gap=0;
            for(int i=0;i<cols;i++){
                double center=x.First+i*x.Pitch;
                int start=y*a.W+(int)Math.Round(center);
                for(int u=-inner;u<inner;u++)face+=a.Signal(4*(start+u),true);
                if(i<cols-1)gap+=a.Signal(4*(y*a.W+(int)(center+.5*x.Pitch)),true);
            }
            rows[y+1]=rows[y]+Math.Max(0,face/(2*inner*cols)-gap/(cols-1));
        }
        return rows;
    }
    static Axis FitAxis(double[] profile,int count,int full,double low,double high,bool compact=false){
        int size=profile.Length-1;
        var fit=new Axis();
        double faceRadius=compact?.28:.21, gapRadius=compact?.05:.13;
        // Coarse alignment followed by subpixel refinement to avoid accumulating
        // even a fraction of a pixel per column on resized or compressed snips.
        for(int pass=0;pass<2;pass++){
            double p0=pass==0?low:Math.Max(low,fit.Pitch-.65);
            double p1=pass==0?high:Math.Min(high,fit.Pitch+.65);
            double anchor=fit.First;
            for(double pitch=p0;pitch<=p1;pitch+=pass==0?.5:.05){
                double first=.28*pitch,last=size-(count-1+.28)*pitch;
                if(pass>0){first=Math.Max(first,anchor-5);last=Math.Min(last,anchor+5);}
                for(double x=first;x<=last;x+=pass==0?Math.Max(1,pitch/16):.25){
                    double face=0,gap=0;
                    for(int i=0;i<full;i++){
                        double center=x+i*pitch;
                        face+=Integral(profile,center+faceRadius*pitch)-Integral(profile,center-faceRadius*pitch);
                        if(i<full-1)gap+=Integral(profile,center+(.5+gapRadius)*pitch)-Integral(profile,center+(.5-gapRadius)*pitch);
                    }
                    double score=(face/(2*faceRadius*full)-gap/(2*gapRadius*(full-1)))/pitch;
                    if(score>fit.Score){fit.Score=score;fit.First=x;fit.Pitch=pitch;}
                }
            }
            if(fit.Score<1.5)return null;
        }
        fit.Start=Math.Max(0,(int)Math.Floor(fit.First-.49*fit.Pitch));
        fit.End=Math.Min(size,(int)Math.Ceiling(fit.First+(count-1+.49)*fit.Pitch));
        return fit;
    }
    // Estimate the pitch from occupied rows. A wrapped final row (one hero
    // or two antiques, for example) must fit, but need not fill the row.
    static double MinimumPitch(int kind){return kind==Heroes?12.5:kind==Antiques?13.5:15;}
    static Box IconGrid(Frame a,int kind,int cols,int count,bool resized){
        bool compact=kind!=Relics;
        int rows=(count+cols-1)/cols;
        double ratio=kind==Antiques?31.0/41:1;
        double low=MinimumPitch(kind);
        double upper=Math.Min(196,Math.Min(a.W/(cols-.44),a.H/((rows-.44)*ratio*(resized?.78:1))));
        if(upper<low||a.W>upper*32||a.H>upper*(compact?10:32))return null;
        var x=FitAxis(Profile(a,true,0,a.H,compact),cols,cols,Math.Max(low,upper*.58),upper,compact);
        if(x==null)return null;
        double pitch=x.Pitch*ratio;
        // On short grids use the more numerous horizontal gaps to infer
        // row spacing. Tall souvenir grids can be fitted independently.
        var y=compact?FitAxis(RowProfile(a,x,cols),rows,2,resized?pitch*.78:pitch,resized?pitch*1.22:pitch,true)
                     :FitAxis(Profile(a,false,x.Start,x.End),rows,rows-1,pitch*(resized?.78:.94),pitch*(resized?1.22:1.06));
        if(y==null)return null;
        int end=compact&&rows>2?Math.Min(a.H,(int)Math.Ceiling(y.First+1.5*y.Pitch)):y.End;
        pitch=x.Pitch;
        x=FitAxis(Profile(a,true,y.Start,end,compact),cols,cols,pitch*.94,pitch*1.06,compact);
        if(x==null)return null;
        return new Box{Kind=kind,Columns=cols,Horizontal=x,Vertical=y,Left=x.Start,Top=y.Start,
            Width=x.End-x.Start,Height=y.End-y.Start};
    }
    // A snip exactly bounded by the outside icons leaves no perimeter gutters.
    // Recover both axes separately, also covering moderate nonuniform resizes.
    static Box TightGrid(Frame a,int kind,int cols,int count){
        int rows=(count+cols-1)/cols;
        double gx=kind==Heroes?5.0/37:kind==Relics?18.0/44:4.0/41;
        double gy=kind==Antiques?4.0/31:gx;
        double dx=a.W/(cols-gx),dy=a.H/(rows-gy);
        double ratio=dy/dx*(kind==Antiques?41.0/31:1);
        if(dx<MinimumPitch(kind)||dx>196||ratio<.77||ratio>1.23)return null;
        return new Box{Kind=kind,Columns=cols,Width=a.W,Height=a.H,
            Horizontal=new Axis{First=.5*(1-gx)*dx,Pitch=dx},
            Vertical=new Axis{First=.5*(1-gy)*dy,Pitch=dy}};
    }
    static IEnumerable<Box> Panels(Frame a){
        var options=new List<Box>();
        for(int y=0;y<a.H-30;y++){
            for(int x=0;x<a.W-209;){
                if(!a.Back(x,y)){x++;continue;}
                int left=x++;
                while(x<a.W&&a.Back(x,y))x++;
                int w=x-left;
                if(w<210||w>4000)continue;
                double s=w/579.0;
                int clear=0;
                if(y>0)for(int i=1;i<=15;i++)if(a.Back(left+w*i/16,y-1))clear++;
                if(clear>=12&&y>1)continue;
                int inset=Math.Max(2,(int)Math.Round(5*s)),last=y,miss=0;
                for(int h=y;h<a.H&&h<y+w*1.4;h++){
                    if((a.Back(left+inset,h)&&a.Back(x-inset-1,h))||
                    (a.Relax&&(a.Back(left+inset+1,h)||a.Back(x-inset-2,h))&&(a.Back(left+inset,h)||a.Back(x-inset-1,h)))){last=h;miss=0;}
                    else if(++miss>Math.Max(2,3*s))break;
                }
                int height=last-y+1;
                double norm=height/s;
                int kind=norm>=635&&norm<=790?Relics:norm>=110&&norm<=150?Heroes:norm>=53&&norm<110?Antiques:0;
                if(kind==0)continue;
                // Recheck the entire top band to reject lines spanning unrelated graphics.
                int good=0;
                for(int i=0;i<36;i++)if(a.Back(left+w*(2*i+1)/72,Math.Min(a.H-1,y+Math.Max(1,(int)(2*s)))))good++;
                if(good<30)continue;
                if(!options.Any(o=>Math.Abs(o.Top-y)<4*s&&Math.Abs(o.Left-left)<6*s))
                    options.Add(new Box{Left=left,Top=y,Width=w,Height=height,Kind=kind});
            }
        }
        return options.OrderByDescending(o=>o.Width).Take(8);
    }
    // Samples are area-averaged before comparing their normalized, mean-centered vectors.
    internal sealed class Patch {
        public double[] X,Y;
        public Patch(int kind){
            int w=kind==Antiques?12:kind==Relics?15:20,h=kind==Antiques?9:w;
            var xs=new List<double>();var ys=new List<double>();
            for(int i=0;i<h;i++)for(int j=0;j<w;j++){
                double x=(j+.5)/w-.5,y=(i+.5)/h-.5;
                if(kind==Relics&&x*x+y*y>.45*.45)continue;
                xs.Add(x);ys.Add(y);
            }
            X=xs.ToArray();Y=ys.ToArray();
        }
    }
    static float[] Feature(Frame a,Patch p,double cx,double cy,double w,double h,int method,int taps){
        int size=p.X.Length;
        var f=new float[size*(method==0?3:1)];
        double sum=0,ss=0;
        int pos=0;double ox=w/Math.Sqrt(size),oy=h/Math.Sqrt(size);
        for(int i=0;i<size;i++){
            double bx=cx+w*p.X[i],by=cy+h*p.Y[i],r=0,g=0,b=0;
            for(int v=0;v<taps;v++)for(int u=0;u<taps;u++){
                double rr,gg,bb;
                a.Sample(bx+ox*((u+.5)/taps-.5),by+oy*((v+.5)/taps-.5),out rr,out gg,out bb);
                r+=rr;g+=gg;b+=bb;
            }
            if(method==0){
                f[pos++]=(float)r;f[pos++]=(float)g;f[pos++]=(float)b;
                sum+=r+g+b;ss+=r*r+g*g+b*b;
            }else{
                double y=method==1?.299*r+.587*g+.114*b:Math.Max(r,Math.Max(g,b));
                f[pos++]=(float)y;sum+=y;ss+=y*y;
            }
        }
        double mean=sum/f.Length,norm=Math.Sqrt(Math.Max(1,ss-sum*mean));
        for(int i=0;i<f.Length;i++)f[i]=(float)((f[i]-mean)/norm);
        return f;
    }
    static double Correlate(float[] a,float[] b){
        double v=0;
        for(int i=0;i<a.Length;i++)v+=a[i]*b[i];
        return v;
    }
    static int[] BestAssignments(double[,] scores,int rows,int cols){
        // Rectangular maximum-weight assignment, one icon per achievement target.
        var u=new double[rows+1];var v=new double[cols+1];
        var p=new int[cols+1];var way=new int[cols+1];
        for(int i=1;i<=rows;i++){
            p[0]=i;
            int col=0;
            var slack=Enumerable.Repeat(double.MaxValue,cols+1).ToArray();
            var used=new bool[cols+1];
            do {
                used[col]=true;
                double delta=double.MaxValue;
                int next=0,row=p[col];
                for(int j=1;j<=cols;j++)if(!used[j]){
                    double value=1.0-scores[row-1,j-1]-u[row]-v[j];
                    if(value<slack[j]){slack[j]=value;way[j]=col;}
                    if(slack[j]<delta){delta=slack[j];next=j;}
                }
                for(int j=0;j<=cols;j++){
                    if(used[j]){u[p[j]]+=delta;v[j]-=delta;}
                    else slack[j]-=delta;
                }
                col=next;
            }while(p[col]!=0);
            do{int prev=way[col];p[col]=p[prev];col=prev;}while(col!=0);
        }
        int[] match=new int[rows];
        for(int j=1;j<=cols;j++)if(p[j]!=0)match[p[j]-1]=j-1;
        return match;
    }
    static int[] SortedRelics(double[,] scores,int count,int done){
        // The completed and gray runs are both independently ordered by the game item key.
        int gray=count-done;
        var dp=new double[done+1,gray+1];var take=new bool[done+1,gray+1];
        for(int i=0;i<=done;i++)for(int j=0;j<=gray;j++){
            int k=i+j-1;if(k<0)continue;
            double left=i==0?double.NegativeInfinity:dp[i-1,j]+scores[i-1,k];
            double right=j==0?double.NegativeInfinity:dp[i,j-1]+scores[done+j-1,k];
            dp[i,j]=Math.Max(left,right);take[i,j]=left>right;
        }
        var result=new int[count];int a=done,b=gray;
        for(int k=count-1;k>=0;k--){
            if(take[a,b])result[--a]=k;
            else result[done+ --b]=k;
        }
        return result;
    }
    static readonly int[] AntiqueColumns={13,14,12,15};
    static readonly int[] HeroColumns={15},RelicColumns={12};
    static int[] Layouts(int kind){
        return kind==Antiques?AntiqueColumns:kind==Heroes?HeroColumns:RelicColumns;
    }
    Result MatchArea(Frame area,int kind){
        int count=templates[kind].Value.Keys.Length;
        Result best=null;
        for(int method=0;method<3;method++){
            foreach(int columns in Layouts(kind)){
                var box=method==1?TightGrid(area,kind,columns,count):IconGrid(area,kind,columns,count,method==2);
                if(box==null)continue;
                var r=TryGrid(area,box);
                if(r==null||r.Unresolved!=0)continue;
                if(best==null||r.Average>best.Average)best=r;
                if(best.Average>.89)return best;
            }
        }
        return best;
    }
    public Result Scan(BitmapSource bitmap){
        CheckSize(bitmap);
        var a=new Frame(bitmap);
        var tried=new List<Box>();
        Result best=null;
        // Separate panel discovery from grid fitting. In particular, the width
        // of an entire screenshot says nothing about the pitch inside a tooltip.
        for(int pass=0;pass<3;pass++){
            a.Pass=pass;
            foreach(var panel in Panels(a)){
                if(tried.Any(p=>p.Left==panel.Left&&p.Top==panel.Top&&p.Width==panel.Width&&p.Height==panel.Height))continue;
                tried.Add(panel);
                var area=new Frame(a,panel);
                var r=MatchArea(area,panel.Kind);
                // A 12-column antique layout has a short third row and
                // overlaps the range of normal hero tooltip aspect ratios.
                if(r==null&&panel.Kind==Heroes)r=MatchArea(area,Antiques);
                if(r!=null){r.X+=panel.Left;r.Y+=panel.Top;}
                if(r==null||r.Average<.87){
                    // Retain the original calibrated panel geometry as a
                    // fallback when compressed gutters cannot be measured.
                    panel.Columns=Layouts(panel.Kind)[0];
                    var fixedGrid=TryGrid(a,panel);
                    if(fixedGrid!=null&&fixedGrid.Unresolved==0&&(r==null||fixedGrid.Average>r.Average))r=fixedGrid;
                }
                if(r!=null&&(best==null||r.Average>best.Average))best=r;
                if(best!=null&&best.Average>.87)return best;
            }
        }
        var bounds=a.GutterBounds();
        if(bounds!=null){
            var area=new Frame(a,bounds);
            foreach(int kind in new[]{Relics,Antiques,Heroes}){
                var r=MatchArea(area,kind);
                if(r==null)continue;
                r.X+=bounds.Left;r.Y+=bounds.Top;
                if(best==null||r.Average>best.Average)best=r;
                if(best.Average>.87)return best;
            }
        }
        foreach(int kind in new[]{Relics,Antiques,Heroes}){
            var r=MatchArea(a,kind);
            if(r!=null&&(best==null||r.Average>best.Average))best=r;
            if(best!=null&&best.Average>.89)return best;
        }
        if(best!=null)return best;
        throw new InvalidDataException("未能核对全部图标。请用原图截全彩色和灰色图标，保留首尾列和最后一行，避免压缩或拉伸。");
    }
    Result TryGrid(Frame a,Box panel){
        int kind=panel.Kind;
        bool hero=kind==Heroes,relic=kind==Relics;
        var referenceSet=templates[kind].Value;
        var keys=referenceSet.Keys;
        int n=keys.Length,columns=panel.Columns;
        var patch=referenceSet.Patch;
        var regular=referenceSet.Regular;var gray=referenceSet.Gray;
        var confidence=new double[n,n];
        var ambiguous=new HashSet<int>();
        int colored=0,k=0;
        double s=panel.Scale,px=hero?37:relic?44:41,py=hero?37:relic?44:31,
            sx=hero?28:relic?32:30.5,sy=hero?25:relic?29:22.5,
            width=hero?32:relic?26:37,height=hero?32:relic?26:27;
        double yScale=panel.Height/(hero?125.0:relic?720.0:76.0);
        if(!relic||Math.Abs(yScale-s)<.005*s||Math.Abs(yScale-s)>.025*s)yScale=s;
        if(relic&&panel.Top+panel.Height>=a.H-1)yScale=s;
        double startX=panel.Left+s*sx,startY=panel.Top+yScale*sy;
        if(panel.Horizontal!=null){
            startX=panel.Horizontal.First;startY=panel.Vertical.First;
            s=panel.Horizontal.Pitch/px;yScale=panel.Vertical.Pitch/py;
        }
        double sampleHeight=yScale*height;
        if(s*px<MinimumPitch(kind))return null;
        float[] placeholder=null;
        for(int i=0;i<n;i++){
            double x=startX+s*px*(i%columns),y=startY+yScale*py*(i/columns);
            if(y+sampleHeight*.40>a.H||x+width*s*.40>a.W)return null;
            if(!relic&&(x<width*s*.40||y<height*yScale*.40))return null;
            double color=a.Chroma(x,y,Math.Min(s,yScale)*(hero?14:11));
            bool done=color>10;
            if(done){if(i!=colored)return null;colored++;}
            if(kind==Antiques&&!done){
                // Every gray slot must contain the same visible placeholder. A
                // blank crop or missing last row must not clear saved progress.
                var cell=Feature(a,patch,x,y,s*width,sampleHeight,1,2);
                // A repeated gray texture alone is not evidence of an empty
                // collection. The placeholder has a bright central anvil
                // against the darker upper corners of a 12 by 9 patch.
                if(!HasPlaceholderShape(cell))return null;
                if(placeholder==null)placeholder=cell;
                if(Correlate(placeholder,cell)<.72)return null;
                continue;
            }
            if(color>5&&color<16)ambiguous.Add(i);
            float[][] reference=done||hero?regular:gray;
            int radius=hero||relic?2:1;
            double gap=Math.Max(relic&&s<.7?1.05:.65,s*(hero?1:1.35));
            for(int v=-radius;v<=radius;v++)for(int u=-radius;u<=radius;u++){
                float[] f=Feature(a,patch,x+u*gap,y+v*gap,s*width,sampleHeight,hero||!done?1:0,2);
                for(int j=0;j<n;j++){
                    double c=Correlate(f,reference[j]);if(c>confidence[k,j])confidence[k,j]=c;
                }
            }
            k++;
        }
        if(k==0){
            // The all-gray antique case has no colored templates to assign.
            return new Result{Kind=kind,Candidates=keys,Colored=0,Average=1,X=panel.Left,Y=panel.Top,W=panel.Width,H=panel.Height};
        }
        int[] match=BestAssignments(confidence,k,n);
        double best=0;for(int i=0;i<k;i++)best+=confidence[i,match[i]];
        if(best/k<(hero?.68:relic?.55:.65))return null;
        if(relic){
            int[] ordered=SortedRelics(confidence,n,colored);
            double orderedScore=0;for(int i=0;i<n;i++)orderedScore+=confidence[i,ordered[i]];
            if(orderedScore>=best-.15)match=ordered;
        }
        var r=new Result{Kind=kind,Candidates=keys,Colored=colored,Average=best/k,X=panel.Left,Y=panel.Top,W=panel.Width,H=panel.Height};
        for(int i=0;i<k;i++){
            int j=match[i];double score=confidence[i,j];
            r.Weakest=Math.Min(r.Weakest,score);
            if(score<(hero?.38:relic?.48:.56)){r.Unresolved++;r.Review.Add(keys[j]);continue;}
            double alt=0;int other=-1;
            for(int t=0;t<n;t++)if(t!=j&&confidence[i,t]>alt){alt=confidence[i,t];other=t;}
            if(i<colored)r.Found.Add(keys[j]);
            if(ambiguous.Contains(i)||score<(hero?.52:relic?.67:.73))r.Review.Add(keys[j]);
            if(other>=0&&score-alt<.045){
                int second=Array.IndexOf(match,other);
                if(second<0||(i<colored)!=(second<colored)){
                    r.Review.Add(keys[j]);r.Review.Add(keys[other]);
                }
            }
        }
        // At thumbnail scale two heroes can swap places while the total is
        // still right. Avoid importing weak or ambiguous small portraits.
        if(hero&&s*px<20&&(r.Average<.82||r.Weakest<.55||r.Review.Count>2))return null;
        if(kind==Antiques&&s*px<19&&(r.Average<.81||r.Weakest<.68))return null;
        if(relic&&s*px<20&&(r.Average<.83||r.Weakest<.52))return null;
        if(r.Unresolved>Math.Max(1,k/20))return null;
        return r;
    }
    static bool HasPlaceholderShape(float[] cell){
        double contrast=0,sides=0;
        for(int row=3;row<=5;row++)for(int col=3;col<=8;col++){
            contrast+=cell[12*row+col]-cell[12*(row-3)+col];
            sides+=cell[12*row+col]-cell[12*row+(col<6?col-3:col+3)];
        }
        // The lower notch distinguishes the two feet from repeated circles,
        // squares or similar UI ornaments that are also brighter in the middle.
        double notch=0;
        for(int i=6*12;i<=7*12;i+=12)
            notch+=(cell[i+3]+cell[i+4]+cell[i+7]+cell[i+8])*.5-cell[i+5]-cell[i+6];
        return contrast>1.0&&sides>1.0&&notch>.04;
    }
}
}

