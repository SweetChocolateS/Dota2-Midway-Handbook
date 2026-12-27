using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace MidwayAtlas {
    // Slots follow the on-screen order. A null is deliberately kept as a gap.
    internal sealed class PartyResult {
        internal readonly string[] Ids = new string[4];
        internal readonly double[] Scores = new double[4];
        internal int Local = -1;
        internal double Fit;
        internal int Count { get { return Ids.Count(id => id != null); } }
        internal bool Complete { get { return Count == 4; } }
        internal bool SameTeam(PartyResult other) {
            return other != null && Ids.SequenceEqual(other.Ids);
        }
    }

    // The carnival HUD uses a 1080-unit reference height, a 96x54 image
    // and -2 spacing. The local portrait (108%) is wider than allies (80%).
    // Replay footage can have four equal portraits. Always solve all four
    // slots as one layout before accepting individual matches.
    internal sealed class PartyMatcher {
        const int N = 60;
        const double Small = 96 * .80, Large = 96 * 1.08;
        sealed class Feature {
            internal readonly double[] Light = new double[N], Color = new double[N*3];
            internal double Contrast, Chroma;
            readonly double[] vertical=new double[N];
            static bool Skip(int mask,int i) {
                if(mask==1)return i%12>=4 && i%12<=7;
                if(mask==2)return i/12>0 && i%12>=2 && i%12<=9;
                if(mask==3)return i%12>=8;
                if(mask==4)return i%12<4;
                return false;
            }

            internal void Build(double[] pixels, int mask) {
                double mean = 0, l2 = 0, c2 = 0;
                int count = 0;
                for(int i=0; i<N; ++i) {
                    if(Skip(mask,i))continue;
                    int j=i*3;
                    double r=pixels[j], g=pixels[j+1], b=pixels[j+2];
                    double y=.299*r + .587*g + .114*b;
                    Light[i]=y; mean+=y; count++;
                    r-=y;g-=y;b-=y;
                    Color[j]=r;Color[j+1]=g;Color[j+2]=b;
                    c2+=r*r + g*g + b*b;
                }
                mean/=count;
                for(int i=0;i<N;++i) {
                    if(Skip(mask,i))continue;
                    double l=Light[i]-mean;
                    Light[i]=l; l2+=l*l;
                }
                Contrast=Math.Sqrt(l2/count);Chroma=Math.Sqrt(c2/(3*count));
                double ls=1/Math.Sqrt(Math.Max(1,l2)), cs=1/Math.Sqrt(Math.Max(1,c2));
                // Vertical differences preserve facial structure and reject
                // the nearly one-dimensional gradients of terrain and menus.
                double energy=0;
                for(int i=12;i<N;i++) {
                    if(Skip(mask,i))continue;
                    double d=Light[i]-Light[i-12];
                    vertical[i]=d;energy+=d*d;
                }
                double vs=1/Math.Sqrt(Math.Max(1,energy));
                for(int i=12;i<N;i++)vertical[i]*=vs;
                for(int i=0;i<N;++i)Light[i]*=ls;
                for(int j=0;j<N*3;++j)Color[j]*=cs;
            }

            internal double Compare(Feature other, double colorWeight) {
                double l=0,c=0;
                for(int i=0;i<N;++i)l+=Light[i]*other.Light[i];
                if(colorWeight>0)
                    for(int i=0;i<3*N;++i)c+=Color[i]*other.Color[i];
                // Night filters and HDR can rotate hue without changing details.
                double score=Math.Max(l+(c-l)*colorWeight,l*.93);
                if(score>.70) {
                    double fine=0;
                    for(int i=12;i<N;i++)fine+=vertical[i]*other.vertical[i];
                    score-=Math.Max(0,.62-fine)*.16;
                }
                return score;
            }
        }
        sealed class Profile {
            internal int Index;
            internal readonly Feature Face = new Feature(), Sides = new Feature(), Rim = new Feature();
            internal readonly Feature Left = new Feature(), Right = new Feature();
        }
        sealed class Gallery {
            internal readonly List<string> Heroes = new List<string>();
            internal readonly List<Profile> Looks = new List<Profile>();
            internal Gallery() {
                using(var stream=typeof(PartyMatcher).Assembly.GetManifestResourceStream("partylooks.txt"))
                using(var reader=new StreamReader(stream)) {
                    string line;
                    while((line=reader.ReadLine())!=null) {
                        if(line.Length==0 || line[0]=='#')continue;
                        var parts=line.Split(' ');
                        if(!Heroes.Contains(parts[0]))Heroes.Add(parts[0]);
                        var profile=new Profile { Index=Heroes.IndexOf(parts[0]) };
                        double[] values=Convert.FromBase64String(parts[2]).Select(b=>(double)b).ToArray();
                        if(values.Length!=N*3)throw new InvalidDataException("头像数据长度无效");
                        profile.Face.Build(values,0);
                        profile.Sides.Build(values,1);
                        profile.Rim.Build(values,2);
                        profile.Left.Build(values,3);
                        profile.Right.Build(values,4);
                        Looks.Add(profile);
                    }
                }
            }
        }
        static readonly Gallery Art = new Gallery();
        internal static string[] HeroIds { get { return Art.Heroes.ToArray(); } }

        // Scratch space is local to one invocation. No pixels survive a scan.
        readonly byte[] bgra;
        readonly int width, height, rows;
        readonly double unit;
        readonly Feature face = new Feature(), sides = new Feature(), rim = new Feature();
        readonly Feature left = new Feature(), right = new Feature();
        readonly double[] patch = new double[N*3], scores = new double[Art.Heroes.Count];
        PartyMatcher(byte[] data,int w,int h,int availableRows) {
            bgra=data;width=w;height=h;rows=availableRows;unit=h/1080.0;
        }
        internal static PartyResult Read(byte[] data,int w,int h,int availableRows) {
            if(data==null || w<320 || h<200 || w>16384 || h>16384 || availableRows<12 ||
               availableRows>h || data.Length<4L*w*availableRows)return new PartyResult();
            return new PartyMatcher(data,w,h,availableRows).Search();
        }

        // Integrate an interior grid in continuous client coordinates. The
        // samples exclude the HP strip, slanted corners and lower life hearts.
        bool Sample(double x, double y, double w, double h) {
            if(x<0 || y<-.10*h || x+w>width || y+h>rows || w<12 || h<7)return false;
            double dx=w/14.0,dy=h/8.0;
            int k=0;
            for(int j=1;j<=5;++j) {
                for(int i=1;i<=12;++i) {
                    double red=0,green=0,blue=0;
                    for(int v=0;v<3;++v) {
                        double py=y+(j+(v+.5)/3)*dy-.5;
                        int sy=(int)py;
                        double b=py-sy;
                        int row=sy*width;
                        for(int u=0;u<3;++u) {
                            double px=x+(i+(u+.5)/3)*dx-.5;
                            int sx=(int)px;
                            double a=px-sx;
                            int t=4*(row+sx),d=t+4*width;
                            double tl=(1-a)*(1-b),tr=a*(1-b),bl=(1-a)*b,br=a*b;
                            blue+=bgra[t]*tl+bgra[t+4]*tr+bgra[d]*bl+bgra[d+4]*br;
                            green+=bgra[t+1]*tl+bgra[t+5]*tr+bgra[d+1]*bl+bgra[d+5]*br;
                            red+=bgra[t+2]*tl+bgra[t+6]*tr+bgra[d+2]*bl+bgra[d+6]*br;
                        }
                    }
                    patch[k++]=red/9;patch[k++]=green/9;patch[k++]=blue/9;
                }
            }
            return true;
        }

        struct Hit {
            internal int Hero;
            internal double Score, Gap;
            internal bool Desaturated;
            internal bool Valid {
                get {
                    // A respawn timer obscures more of a monochrome portrait.
                    double minimum=Desaturated ? .815 : .85;
                    return Hero>=0 && Score>=minimum && Gap>=(Score>=.90 ? .046 : .085);
                }
            }
        }
        Hit Classify(bool robust, bool outer=false) {
            // Menus often leave a thin strip of genuine portrait at the top.
            // Check for detail further down before matching the whole slot.
            int detail=0, leftDetail=0, rightDetail=0;
            for(int y=2;y<5;++y)for(int x=1;x<12;++x) {
                int k=(y*12+x)*3;
                if(Math.Abs(patch[k]-patch[k-3])<=3 &&
                   Math.Abs(patch[k+1]-patch[k-2])<=3 &&
                   Math.Abs(patch[k+2]-patch[k-1])<=3)continue;
                ++detail;
                if(x<=3)++leftDetail;
                if(x>=9)++rightDetail;
            }
            if(detail<12)return new Hit{Hero=-1};
            face.Build(patch,0);
            if(face.Contrast<6)return new Hit{Hero=-1};
            // Desaturated dead portraits still carry the same light pattern.
            double cw=.36*Math.Max(0,Math.Min(1,(face.Chroma-3)/9));
            bool masked=cw<.20 || (robust && face.Contrast>12);
            if(masked)sides.Build(patch,1);
            if(outer)rim.Build(patch,2);
            // The edge of a settings panel may cross just one portrait.
            // If its pixels are not flat, require exceptionally strong
            // agreement on the unobstructed part.
            bool useLeft=leftDetail>=5;
            bool useRight=rightDetail>=5;
            if(useLeft)left.Build(patch,3);
            if(useRight)right.Build(patch,4);
            Array.Clear(scores,0,scores.Length);
            foreach(Profile p in Art.Looks) {
                double v=face.Compare(p.Face,cw);
                // Ignore the central respawn timer or disconnect indicator.
                if(masked && v<.89) {
                    double c=.36*Math.Max(0,Math.Min(1,(sides.Chroma-3)/9));
                    v=Math.Max(v,sides.Compare(p.Sides,c)-.035);
                }
                if(outer && rim.Contrast>6 && v>.28) {
                    // The wider disconnect strip covers the central band.
                    double c=.36*Math.Max(0,Math.Min(1,(rim.Chroma-3)/9));
                    v=Math.Max(v,rim.Compare(p.Rim,c)-.08);
                }
                if(v>.20 && v<.94) {
                    if(useLeft && left.Contrast>8) {
                        double a=left.Compare(p.Left,cw);
                        if(a>.935 || (a>.90 && rightDetail<=6 && cw>.18))v=Math.Max(v,a-.037);
                    }
                    if(useRight && right.Contrast>8) {
                        double a=right.Compare(p.Right,cw);
                        if(a>.935 || (a>.90 && leftDetail<=6 && cw>.18))v=Math.Max(v,a-.037);
                    }
                }
                if(v>scores[p.Index])scores[p.Index]=v;
            }
            double best=0,second=0;
            int hero=-1;
            for(int k=0;k<scores.Length;++k) {
                double s=scores[k];
                if(s>best){second=best;best=s;hero=k;}
                else if(s>second)second=s;
            }
            return new Hit {Hero=hero,Score=best,Gap=best-second,Desaturated=face.Chroma<4 && face.Contrast>23};
        }

        struct Layout {
            internal double X,Y,Scale,Fit;
            internal int Local,Gray;
        }
        Layout winner;
        readonly Hit[] found=new Hit[4];
        void Evaluate(double x,double y,double scale,int local,bool refine) {
            var proposal=new Layout{X=x,Y=y,Scale=scale,Local=local};
            double quality=0;
            for(int i=0;i<4;i++) {
                double w=(local==i?Large:Small)*scale, h=w*9/16;
                if(!Sample(x,y,w,h))return;
                var hit=Classify(refine);
                found[i]=hit;
                if(hit.Desaturated)++proposal.Gray;
                // A distant texture cannot outweigh a high-confidence face.
                double weight=hit.Score<.78 ? .32 : 1.0;
                quality+=weight*(Math.Max(0,hit.Score-.48)*1.13+Math.Min(.15,hit.Gap)*.24);
                if(hit.Score>.86)quality+=.04;
                x+=w-2*scale;
            }
            // The final slot is often covered by an overlay. A spurious
            // enlarged fourth slot must not displace a valid replay row.
            if(local>0) {
                if(found[local].Score<.81 || found[local].Gap<.055) {
                    // A hidden middle slot can still account for the spacing
                    // between two visible teammates on either side.
                    if(local==3)return;
                    quality-=.10;
                }
                quality-=.035;
            }
            proposal.Fit=quality;
            if(quality>winner.Fit)winner=proposal;
        }
        void All(double left,double top,double scale) {
            if(scale<.165 || scale>unit*1.6 || left+458*scale>width || top+65*scale>rows)return;
            Evaluate(left+160*scale,top+7*scale,scale,0,false);
            Evaluate(left+160*scale,top+7*scale,scale,-1,false);
            // Custom HUDs can place the enlarged portrait in another slot.
            if(winner.Fit<2.38)
                for(int i=1;i<4;++i)Evaluate(left+160*scale,top+7*scale,scale,i,false);
        }

        // Recover letterboxing, custom HUD scale and padded screenshots from
        // the two light horizontal strokes in the dashboard and menu icons.
        // Their centers are 92 reference pixels apart. No fixed screen origin,
        // desktop resolution, UI language or Windows scale factor is assumed.
        int Luma(int x,int y) {
            int p=(y*width+x)*4;
            return (bgra[p]+2*bgra[p+1]+bgra[p+2])>>2;
        }
        struct Dash {internal double Center;internal int Length;}
        struct Anchor {
            internal double X,Y,Scale,Score;
        }
        int Probe(double x,double y) {
            if(x<0 || y<0 || x>=width || y>=rows)return 0;
            return Luma((int)x,(int)y);
        }
        double MenuQuality(double mx,double my,double scale) {
            // Three pale strokes alternating with two dark gaps. A simple
            // bright-run test alone also matches combat text and health bars.
            double bright=0,dark=0;
            for(int i=-1;i<=1;i++) {
                double x=mx+i*6*scale;
                bright+=Probe(x,my)+Probe(x,my-8.3*scale)+Probe(x,my-16.5*scale);
                dark+=Probe(x,my-4*scale)+Probe(x,my-12.5*scale);
                dark+=Probe(x,my-21*scale)+Probe(x,my+5*scale);
            }
            return bright/9-dark/12;
        }
        void Anchors() {
            int right=Math.Min(width,(int)(width*.62));
            int bottom=Math.Min(rows,(int)(height*.277));
            int min=Math.Max(3,(int)(8*unit)),max=(int)(36*unit+3);
            var lines=new List<Dash>[bottom];
            var anchors=new List<Anchor>();
            for(int y=0;y<bottom;++y) {
                var runs=lines[y]=new List<Dash>();
                int x=0;
                while(x<right) {
                    while(x<right && Luma(x,y)<82)x++;
                    int start=x;
                    while(x<right && Luma(x,y)>=82)x++;
                    int length=x-start;
                    if(length>=min && length<=max)runs.Add(new Dash{Center=(x+start)*.5,Length=length});
                    if(x>=right)break;
                }
                foreach(var first in runs) {
                    for(int z=y;z>=Math.Max(0,y-(int)(5*unit+2));z--) {
                        foreach(var last in lines[z]) {
                            double scale=(last.Center-first.Center)/92.0;
                            if(scale<.47*unit)continue;
                            if(scale>1.5*unit)break;
                            if(Math.Abs(first.Length-22*scale)>4*scale+1.6 ||
                               Math.Abs(last.Length-22*scale)>4*scale+1.6)continue;
                            double top=(y+z+1)*.5-36.5*scale,left=first.Center-31*scale;
                            if(top < -5*scale-1 || left < -6*scale-1)continue;
                            double merit=MenuQuality(last.Center,z+.5,scale);
                            if(merit<32)continue;
                            merit-=Math.Abs(y-z-2*scale)*3;
                            var a=new Anchor{X=left,Y=top,Scale=scale,Score=merit};
                            int k=0;
                            while(k<anchors.Count && anchors[k].Score>merit)k++;
                            if(k>=24)continue;
                            anchors.Insert(k,a);
                            if(anchors.Count>24)anchors.RemoveAt(24);
                        }
                    }
                }
            }
            int tries=0;
            foreach(var a in anchors) {
                All(a.X,a.Y,a.Scale);
                if(winner.Fit>2.38)return;
                // The anchor centers are rounded to half a pixel. At 360p
                // the resulting drift can exceed two pixels at the last slot.
                if(++tries<=7 && a.Scale<.72) {
                    const double delta=.50/92;
                    All(a.X-31*delta,a.Y,a.Scale+delta);
                    All(a.X+31*delta,a.Y,a.Scale-delta);
                    if(winner.Fit>2.38)return;
                }
            }
        }
        void Refine() {
            var seed=winner;
            // Shift the row coherently before adjusting tiny rasterization
            // differences per slot. Never mix portraits from unrelated grids.
            double step=Math.Max(.64,seed.Scale*1.85);
            for(int dy=-2;dy<=2;dy++)
                for(int dx=-1;dx<=1;dx++)
                    Evaluate(seed.X+dx*step,seed.Y+dy*step,seed.Scale,seed.Local,true);
            seed=winner;
            for(int i=-3;i<=3;i++) {
                double k=seed.Scale*(1+i*.008);
                Evaluate(seed.X+(seed.Scale-k)*145,seed.Y,k,seed.Local,true);
            }
        }
        PartyResult Search() {
            All(0,0,unit);
            if(winner.Fit<2.17) {
                // Capture and streaming can round width and height independently.
                // Recover a small horizontal drift before testing inset viewports.
                All(0,0,unit*.988);
                All(0,0,unit*1.012);
            }
            if(winner.Fit<2.38) {
                foreach(double ratio in new[]{16.0/9,16.0/10,4.0/3,21.0/9,32.0/9,2.1}) {
                    double h=Math.Min(height,width/ratio);
                    All(Math.Max(0,(width-h*ratio)*.5),Math.Max(0,(height-h)*.5),h/1080);
                    if(winner.Fit>2.38)break;
                }
            }
            if(winner.Fit<2.38)Anchors();
            if(winner.Fit<2.15) {
                // A few screen recorders crop the first row or rescale the HUD.
                foreach(double m in new[]{.98,1.02,.96,1.04,.94,1.06,.90,.85,.80,.75,1.10,1.15,1.20}) {
                    All(0,0,unit*m);
                    if(winner.Fit>2.38)break;
                }
                All(0,-3*unit,unit);
                All(0,3*unit,unit);
            }
            if(winner.Fit<.74)return new PartyResult();
            if(winner.Fit<2.38)Refine();
            var result=new PartyResult{Fit=winner.Fit};
            double x=winner.X;
            for(int i=0;i<4;++i) {
                double w=(winner.Local==i?Large:Small)*winner.Scale,h=w*9/16;
                Hit best=new Hit{Hero=-1};
                double step=Math.Max(.58,winner.Scale*1.35);
                for(int shift=0;shift<9;++shift) {
                    int dx=(shift+1)%3-1,dy=(shift/3+1)%3-1;
                    if(!Sample(x+dx*step,winner.Y+dy*step,w,h))continue;
                    var hit=Classify(true,winner.Fit>1.75 || winner.Gray>=2);
                    if(hit.Score>best.Score)best=hit;
                    if(best.Score>.935 && best.Valid)break;
                }
                if(best.Valid) {
                    result.Ids[i]=Art.Heroes[best.Hero];
                    result.Scores[i]=best.Score;
                }
                x+=w-2*winner.Scale;
            }
            // Do not infer a team from one portrait and an accidental
            // match on a menu. Require two independently strong matches.
            if(result.Scores.Count(s=>s>=.885)<2)return new PartyResult();
            if(winner.Local>=0 && result.Scores[winner.Local]>.81)
                result.Local=winner.Local;
            return result;
        }
    }
}
