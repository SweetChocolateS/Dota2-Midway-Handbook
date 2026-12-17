using System;
using System.Collections.Generic;

namespace MidwayAtlas {
    // Coordinates are in the captured client area. The prize floats above the base.
    // Its projected centre differs from the centre of the lid after the box closes.
    internal sealed class ShuffleGrid {
        static readonly double[] CoinRows = {80,131,194,274};
        static readonly double[] CoinSteps = {70,78,88,99};
        static readonly double[] LidRows = {60,112,177,261};
        static readonly double[] LidSteps = {74,83,93,107};
        internal readonly double[] X=new double[24], Y=new double[24], Pitch=new double[24];
        internal readonly double[] PrizeX=new double[24], PrizeY=new double[24], PrizePitch=new double[24];
        internal readonly int Width,Height;
        internal readonly double ScaleX,ScaleY;
        internal ShuffleGrid(int width,int height,double boardWidth) {
            Width=width; Height=height;
            ScaleX=boardWidth/768; ScaleY=height/480.0;
            for(int i=0;i<24;i++) {
                int r=i/6;
                Pitch[i]=LidSteps[r]*ScaleX;
                X[i]=width*.5+(i%6-2.5)*Pitch[i]; Y[i]=LidRows[r]*ScaleY;
                PrizePitch[i]=CoinSteps[r]*ScaleX;
                PrizeX[i]=width*.5+(i%6-2.5)*PrizePitch[i]; PrizeY[i]=CoinRows[r]*ScaleY;
            }
        }
    }

    internal enum Prize { Unknown, Gold, Life, Other, Attribute }
    internal enum ShuffleStage { Waiting, Reveal, Tracking, Ready, Lost }

    // Keep the settled layout intact. A brief obstruction of the board must
    // not end a result, even when several players open boxes at once.
    internal sealed class ShuffleResultTimer {
        internal const int MinimumMs=10000, MaximumMs=45000, BoardGoneMs=1500;
        readonly long shownAt;
        long absentSince=-1;
        internal ShuffleResultTimer(long ms) { shownAt=ms; }
        internal bool Expired(long ms,double boardLevel) {
            long elapsed=ms-shownAt;
            if(elapsed>=MaximumMs)return true;
            if(boardLevel>=.13)absentSince=-1;
            else if(absentSince<0)absentSince=ms;
            return elapsed>=MinimumMs && absentSince>=0 && ms-absentSince>=BoardGoneMs;
        }
    }

    // One chest can stay put or exchange with a neighbour (including diagonally).
    // A bit in the frontier means a later square is already claimed by a pair.
    // Solve the whole board so that two crossing paths cannot claim the same box.
    internal sealed class PairCover {
        readonly double[,] values;
        readonly double[,] memo = new double[24,128];
        readonly int[,] seen = new int[24,128], pick = new int[24,128];
        int run, skipA, skipB;
        internal PairCover(double[,] weights) { values=weights; }
        double Best(int i,int mask) {
            if(i==24) return 0;
            if((mask&1)!=0) return Best(i+1,mask>>1);
            if(seen[i,mask]==run) return memo[i,mask];
            double high=-1e6;
            int which=i;
            for(int j=i;j<=Math.Min(23,i+7);j++) {
                int delta=j-i;
                if(Math.Abs(j%6-i%6)>1 || (mask & (1<<delta))!=0 || (i==skipA && j==skipB))continue;
                double v=values[i,j]+Best(i+1,(mask|(1<<delta))>>1);
                if(v>high) { high=v; which=j; }
            }
            seen[i,mask]=run; pick[i,mask]=which;
            return memo[i,mask]=high;
        }
        internal int[] Solve(out double[] margin) {
            run++;skipA=skipB=-1;
            double total=Best(0,0);
            var result=new int[24]; margin=new double[24];
            int mask=0;
            for(int i=0;i<24;i++,mask>>=1) {
                if((mask&1)!=0)continue;
                int j=pick[i,mask]; result[i]=j; result[j]=i;
                mask|=1<<(j-i);
            }
            // Test the best alternative for every chosen edge, including stationary cells.
            for(int i=0;i<24;i++) if(result[i]>=i) {
                run++;skipA=i;skipB=result[i];
                margin[i]=margin[result[i]]=total-Best(0,0);
            }
            return result;
        }
    }

    internal sealed class ShuffleEngine {
        internal const int Rounds=7;
        // Round holds the number of completed swaps. On a 60 Hz replay the
        // motion shortens from ~35 samples to ~11 after the third swap.
        bool LateSwap { get { return Round>=3 && Round<Rounds; } }
        internal int SampleInterval {
            get {
                if(Stage==ShuffleStage.Waiting)return 110;
                if(Stage==ShuffleStage.Ready)return 64;
                return Stage==ShuffleStage.Tracking && LateSwap?12:16;
            }
        }
        internal ShuffleStage Stage {get;private set;}
        internal int Round {get;private set;}
        internal string Status {get;private set;}
        internal ShuffleGrid Grid {get;private set;}
        internal Prize[] Prizes {get;private set;}
        // Kept out of Prizes so a guess can never corroborate a later swap.
        internal Prize[] TentativePrizes {get;private set;}
        ShuffleResultTimer resultTimer;
        internal int[] LastPairs {get;private set;}
        internal double[] Margins {get;private set;}
        internal string PathReport {get;private set;}
        internal string PathDetail {get;private set;}
        internal string PartialReport {get;private set;}
        internal string ResultSummary {get;private set;}
        readonly int[] samplesByRound=new int[Rounds], targetsByRound=new int[Rounds], pairsByRound=new int[Rounds];
        readonly int[] tentativeByRound=new int[Rounds];
        int paired,captured,repeats,confirmedCount;
        int verifiedCount;
        const int MinLocalPairs=3, MaxLocalGapMs=65;
        int weakPair,missedSeat,missedApproach,missedCentre,missedReturn;
        bool interruptedReview, fastReview;
        long longestGap,longestHold;
        double quality;
        double[,] pendingPaths;
        readonly double[] landingPeaks=new double[24];
        // Only the sampled colours, never the image. Keep these separate from
        // motion so that the end of one swap can't extend into the next one.
        readonly List<PathFrame> landing=new List<PathFrame>();
        long landed;
        readonly int[] integral;
        readonly int w,h,mapHeight,mapLeft,mapRight,mapTop,mapBottom;
        internal int Left {get{return mapLeft;}}
        internal int Right {get{return mapRight;}}
        internal int Top {get{return mapTop;}}
        internal int Bottom {get{return mapBottom;}}
        // At night gold is still saturated, but the lids turn grey-violet.
        // Use a separate, persistent reveal signal before selecting that palette.
        bool dim;
        long dimSince=-1;
        int normalFrames;
        readonly ShuffleGrid[] profiles;
        readonly double[] gold=new double[24], life=new double[24], seat=new double[24];
        readonly Dictionary<ShuffleGrid,List<double[]>> readings=new Dictionary<ShuffleGrid,List<double[]>>();
        readonly Dictionary<ShuffleGrid,Queue<BookFrame>> bookHistory=new Dictionary<ShuffleGrid,Queue<BookFrame>>();
        readonly List<PathFrame> motion=new List<PathFrame>();
        long last=-1, start, stable, moved, lastReveal, lastVote=-100;
        double seatedLevel;
        long seatedSince=-1;
        internal ShuffleEngine(int width,int height) {
            w=width; h=height;
            // The bottom row of lids is centred at y=261/480. All sampled
            // paths and their radii stay within the upper 60% of the frame.
            mapHeight=(int)Math.Ceiling(h*.60);
            integral=new int[(w+1)*(mapHeight+1)];
            var grids=new List<ShuffleGrid>();
            foreach(double widthHint in new[]{h*16.0/9,w*1.0,h*1.6,h*1.67,h*1.5}) {
                if(widthHint>w*1.33)continue;
                if(!grids.Exists(g=>Math.Abs(g.ScaleX*768-widthHint)<w*.012))grids.Add(new ShuffleGrid(w,h,widthHint));
            }
            profiles=grids.ToArray();
            // All path probes interpolate between lid centres and use a
            // smaller radius than a seat. Bound their union once, including
            // every projection tried while the board is being located.
            mapLeft=w;mapRight=0;mapTop=mapHeight;mapBottom=0;
            foreach(var profile in profiles) {
                for(int i=0;i<24;i++) {
                    double rx=profile.Pitch[i]*.092,ry=rx*.72*profile.ScaleY/profile.ScaleX;
                    mapLeft=Math.Min(mapLeft,Math.Max(0,(int)Math.Floor(profile.X[i]-rx)));
                    mapRight=Math.Max(mapRight,Math.Min(w,(int)Math.Ceiling(profile.X[i]+rx)));
                    mapTop=Math.Min(mapTop,Math.Max(0,(int)Math.Floor(profile.Y[i]-ry)));
                    mapBottom=Math.Max(mapBottom,Math.Min(mapHeight,(int)Math.Ceiling(profile.Y[i]+ry)));
                }
                readings[profile]=new List<double[]>();
                bookHistory[profile]=new Queue<BookFrame>();
            }
            Prizes=new Prize[24];
            TentativePrizes=new Prize[24];
            Status="等待奖励亮出";
        }

        void Fail(string why) { Stage=ShuffleStage.Lost;Status=why; }
        void ResetReveal() {
            Stage=ShuffleStage.Waiting;Grid=null;dim=false;dimSince=-1;normalFrames=0;
            Status="等待奖励亮出";seatedSince=-1;lastVote=-100;
            ClearVotes();
        }
        void ClearVotes() {
            foreach(var q in readings.Values)q.Clear();
            foreach(var q in bookHistory.Values)q.Clear();
        }
        internal void Feed(byte[] pixels,long ms) {
            if(Stage==ShuffleStage.Lost)return;
            if(w<420||h<250||pixels==null||pixels.Length<w*h*4){Fail("画面太小，无法定位");return;}
            if(last>=0 && (ms<last || (Stage==ShuffleStage.Tracking && ms-last>155))) {
                Fail("画面中断，本轮不标记");return;
            }
            last=ms;
            if(Stage==ShuffleStage.Waiting || Stage==ShuffleStage.Reveal) {
                int best=0, bestDim=0, bestNormal=0;
                ShuffleGrid candidate=null;
                foreach(var g in profiles) {
                    int dimHits;
                    int normalHits=ReadPrizes(pixels,g,out dimHits);
                    bestNormal=Math.Max(bestNormal,normalHits);
                    bestDim=Math.Max(bestDim,dimHits);
                    int hits=dim?dimHits:normalHits;
                    if(hits>best){best=hits;candidate=g;}
                    if(hits>=6 && ms-lastVote>=38) {
                        var sample=new double[96];Array.Copy(gold,sample,24);Array.Copy(life,0,sample,24,24);
                        ReadBooks(pixels,g,ms,sample);
                        // Keep early, unobscured views even at high capture rates.
                        // The 11 s reveal timeout and 38 ms interval bound this list.
                        readings[g].Add(sample);
                    }
                }
                // A normal scene can begin with an orange fade. Give a sustained
                // bright reveal priority, never mixing votes from two palettes.
                if(dim && bestNormal>=7) {
                    if(++normalFrames>=2){ResetReveal();return;}
                } else normalFrames=0;
                if(best>=6) {
                    if(ms-lastVote>=38)lastVote=ms;
                    seatedSince=-1;lastReveal=ms;
                }
                if(Stage==ShuffleStage.Waiting) {
                    if(best<7) {
                        ClearVotes();
                        if(!dim && bestNormal<=3 && bestDim>=7) {
                            if(dimSince<0)dimSince=ms;
                            if(ms-dimSince>=110)dim=true;
                        } else { dim=false;dimSince=-1; }
                        return;
                    }
                    Grid=candidate;Stage=ShuffleStage.Reveal;start=ms;
                    Status="核对属性书、生命和金币";
                }
                if(ms-start>11000 || ms-lastReveal>1900) {
                    ResetReveal();
                    return;
                }
                if(best>=6)return;
            }
            BuildMap(pixels);
            double level=Seated(Grid);
            if(Stage==ShuffleStage.Reveal) {
                ShuffleGrid chosen=Grid;double max=level;
                foreach(var g in profiles) {
                    double s=Seated(g);if(s>max){chosen=g;max=s;}
                }
                if(max<.47){seatedSince=-1;return;}
                Grid=chosen;
                if(seatedSince<0)seatedSince=ms;
                if(ms-seatedSince<142)return;
                if(readings[Grid].Count<4 || !CommitPrizes(readings[Grid])){Fail("奖励被遮挡，本轮不标记");return;}
                Stage=ShuffleStage.Tracking;stable=ms;seatedLevel=max;
                Status="已合箱  ·  等待换位";return;
            }
            if(Stage==ShuffleStage.Ready) {
                if(resultTimer.Expired(ms,level))Fail("本轮已结束");
                return;
            }
            if(ms-start>35000 || (motion.Count==0 && ms-stable>4200)) {
                Fail("未能确认连续换位，本轮不标记");return;
            }
            // The first high board average can precede the last diagonal
            // landing. Check the seats and the background between them.
            if(pendingPaths!=null) {
                if(level<seatedLevel*.73){PathFailure();return;}
                for(int i=0;i<24;i++)landingPeaks[i]=Math.Max(landingPeaks[i],seat[i]);
                if(ms>landing[landing.Count-1].Time)landing.Add(Evidence(ms));
                // The longest diagonal can still be descending when most
                // of the board has settled. Never extend a fast swap.
                if(ms-landed<(DenseCandidate()?120:80))return;
                Array.Copy(landingPeaks,seat,24);
                if(!KeepCertain(pendingPaths)){PathFailure();return;}
                FinishRound(ms);return;
            }
            if(motion.Count==0) {
                if(level>seatedLevel*.73) {
                    seatedLevel=Math.Max(seatedLevel*.996,level);
                    if(Round==Rounds && ms-stable>490) {
                        Stage=ShuffleStage.Ready;resultTimer=new ShuffleResultTimer(ms);
                        string counts="实线确认 "+targetsByRound[Rounds-1]+"  ·  虚线推测 "+tentativeByRound[Rounds-1];
                        Status="换位结束  ·  "+counts;
                        ResultSummary="完成 7 / 7 轮  ·  "+counts+"\n"+
                            "逐轮有效采样  "+String.Join("   ",samplesByRound)+"\n"+
                            "逐轮候选对数  "+String.Join("   ",pairsByRound)+"\n"+
                            "逐轮实线确认  "+String.Join("   ",targetsByRound)+"\n"+
                            "逐轮虚线推测  "+String.Join("   ",tentativeByRound)+"\n"+
                            "末轮采样 "+captured+" 帧  ·  最长间隔 "+longestGap+" ms"+
                            (PartialReport==null?"":"\n"+PartialReport);
                    }
                    return;
                }
                if(Round==Rounds) { Fail("换位次数异常，本轮不标记");return; }
                moved=ms;
            }
            if(ms-moved>1820 || motion.Count>135){Fail("箱子未停稳，本轮不标记");return;}
            if(level<seatedLevel*.85) {
                motion.Add(Evidence(ms));return;
            }
            if(motion.Count<4 || ms-moved<72 || ms-moved>motion.Count*55) {
                if(ms-moved>=72)Fail("换位画面不足，本轮不标记");
                motion.Clear();return;
            }
            captured=motion.Count;
            if(!Resolve()){
                if(pendingPaths!=null){
                    landing.Add(Evidence(ms));
                    Array.Copy(seat,landingPeaks,24);landed=ms;return;
                }
                PathFailure();return;
            }
            FinishRound(ms);
        }
        void PathFailure() {
            PathReport="第 "+(Round+1)+" 轮 · "+paired+"/10 对 · "+captured+" 帧 · "+Math.Round(100*quality)+" 分";
            string why=pendingPaths==null?"换位轨迹不足":
                confirmedCount<0?"箱子还没停稳，画面再次变化":
                confirmedCount<6?"仅确认 "+confirmedCount+" 对，轨迹不足":
                interruptedReview && captured-repeats<(LateSwap?8:12)?"有效采样不足":
                interruptedReview?"采样不连续或换位时长异常":
                verifiedCount>=0 && verifiedCount<MinLocalPairs?"双向复核不足 "+MinLocalPairs+" 对":"没有可追踪的奖励";
            string counts="候选 "+paired+" 对"+(confirmedCount>=0?"  ·  确认 "+confirmedCount+" 对":"")+
                (verifiedCount>=0?"  ·  双向通过 "+verifiedCount+" 对":"");
            string rejected=verifiedCount<0?"":"\n未通过  ·  配对 "+weakPair+"  靠近 "+missedApproach+
                "  交叉 "+missedCentre+"  分开 "+missedReturn+"  落座 "+missedSeat;
            long span=motion.Count==0?0:motion[motion.Count-1].Time-motion[0].Time;
            PathDetail=counts+rejected+"\n"+
                "有效采样 "+(captured-repeats)+" 帧  ·  动作跨度 "+span+" ms\n"+
                "轨迹采样重复 "+repeats+" 次  ·  最长连续重复 "+longestHold+" ms\n"+
                "最长采样间隔 "+longestGap+" ms  ·  分析尺寸 "+w+" × "+h;
            Fail("第 "+(Round+1)+" 轮"+why+"，停止标记");
        }
        void FinishRound(long ms) {
            samplesByRound[Round]=captured-repeats;
            pairsByRound[Round]=paired;
            int solid=targetsByRound[Round]=Array.FindAll(Prizes,IsTarget).Length;
            int dashed=tentativeByRound[Round]=Array.FindAll(TentativePrizes,IsTarget).Length;
            motion.Clear();landing.Clear();pendingPaths=null;stable=ms;Round++;
            if(solid+dashed==0){Fail("已无可追踪的奖励，停止标记");return;}
            Status="已跟踪 "+Round+" / "+Rounds+" 轮  ·  确认 "+solid+"  ·  推测 "+dashed;
        }

        int ReadPrizes(byte[] px,ShuffleGrid g,out int dimHits) {
            int count=0;dimHits=0;
            bool checkDim=dim || Stage==ShuffleStage.Waiting;
            for(int i=0;i<24;i++) {
                double cx=g.PrizeX[i],cy=g.PrizeY[i];
                int dx=(int)(g.PrizePitch[i]*.232),dy=(int)(15*g.ScaleY);
                int yellow=0,red=0,low=0;
                for(int y=Math.Max(0,(int)cy-dy);y<Math.Min(h,(int)cy+dy);y++) {
                    int end=(w*y+Math.Min(w,(int)cx+dx))*4;
                    for(int p=4*(y*w+Math.Max(0,(int)cx-dx));p<end;p+=4) {
                        int b=px[p],v=px[p+1],r=px[p+2];
                        if(r>182 && v>142 && r>v-7 && 100*v>129*b+800 && r-v<86)yellow++;
                        // The pale yellow trim on the books has more blue and
                        // a smaller red-green difference than the coins.
                        if(checkDim && r>=103 && v>=65 && r>v+8 && 100*v>164*b+300 && 2*v>r && r-v<112)low++;
                        if(r>125 && 10*r>19*v && 100*r>182*b && v<106 && b<113)red++;
                    }
                }
                double unit=10000*g.ScaleX/(g.PrizePitch[i]*g.PrizePitch[i]*g.ScaleY);
                double darkGold=low*unit*1.30,normalGold=yellow*unit;
                gold[i]=dim?darkGold:normalGold;life[i]=red*unit;
                if(darkGold>68 && darkGold<326 && life[i]<120)dimHits++;
                if(normalGold>68 && normalGold<326 && life[i]<120)count++;
            }
            return count;
        }
        // A book rotates. Its pages and blue cover alternately occupy the same
        // pixels. A small coin, the title bar and static scenery rarely do.
        sealed class BookFrame {
            internal long Time;
            internal readonly ushort[] Points=new ushort[24*12*12];
        }
        void ReadBooks(byte[] pixels,ShuffleGrid g,long ms,double[] sample) {
            var history=bookHistory[g];
            BookFrame frame=null;
            // Reuse a small per-projection buffer. Compare the nearest sample
            // at least 170 ms old, discarding gaps and never retaining RGB.
            while(history.Count>0 && ms-history.Peek().Time>=170)frame=history.Dequeue();
            bool compare=frame!=null && ms-frame.Time<=250;
            if(frame==null)frame=new BookFrame();
            frame.Time=ms;
            const int Page=256,Cover=512;
            int index=0;
            for(int i=0;i<24;i++) {
                int x=(int)g.PrizeX[i],y=(int)g.PrizeY[i];
                double step=g.PrizePitch[i]*.022;
                int changed=0,pages=0,turns=0;
                for(int row=0;row<12;row++) {
                    int yy=y+(int)Math.Floor((row-5.5)*step*g.ScaleY/g.ScaleX);
                    for(int col=0;col<12;col++,index++) {
                        int xx=x+(int)Math.Floor((col-5.5)*step);
                        if(xx<0 || xx>=w || yy<0 || yy>=h)continue;
                        int p=4*(yy*w+xx),b=pixels[p],v=pixels[p+1],r=pixels[p+2];
                        int light=(r+2*v+b)/4,point=light;
                        if(r>=100 && v>=96 && b>=43 && b<v+34 && Math.Abs(r-v)<28)point|=Page;
                        if(b>=43 && b>=r+14 && b>v+8 && v>r-17 && b<205)point|=Cover;
                        int old=frame.Points[index];
                        frame.Points[index]=(ushort)point;
                        if(!compare)continue;
                        int difference=Math.Abs(light-(old&255));
                        if(difference>=45)changed++;
                        if(difference<48 || ((old|point)&Page)==0)continue;
                        pages++;
                        if(((old&Cover)!=0 && (point&Page)!=0) || ((point&Cover)!=0 && (old&Page)!=0))turns++;
                    }
                }
                // Cap each contribution so a flash cannot outweigh quiet frames.
                double motion=Math.Min(18,pages)+2*Math.Min(6,turns)+.35*Math.Min(36,changed);
                sample[48+i]=compare?Math.Min(100,motion*100/38):-1;
                sample[72+i]=turns;
            }
            history.Enqueue(frame);
        }
        void CommitBooks(List<double[]> votes) {
            var scores=new double[24];
            var candidates=new List<int>();
            for(int i=0;i<24;i++) {
                if(Prizes[i]==Prize.Gold || Prizes[i]==Prize.Life)continue;
                int valid=0,strong=0,blue=0;
                double total=0;
                foreach(var v in votes) {
                    double score=v[48+i];if(score<0)continue;
                    valid++;total+=score;
                    if(score>=55)strong++;
                    if(v[72+i]>0)blue++;
                }
                // Even a sustained bright spell must show repeated transitions
                // between blue and pale pixels. The banner masks the top row.
                if(valid<12 || strong<5 || strong*5<valid || blue<3 || blue*20<valid)continue;
                scores[i]=total/valid;
                candidates.Add(i);
            }
            // Do not fill missing slots from the expected count. If too many
            // qualify, suppress any that are indistinguishable from the fifth.
            candidates.Sort((a,b)=>scores[b].CompareTo(scores[a]));
            double limit=candidates.Count>4?scores[candidates[4]]+7:0;
            foreach(int i in candidates)if(scores[i]>=Math.Max(limit,i<6?40:57))Prizes[i]=Prize.Attribute;
        }
        // In the top row the banner can hide a prize for most of the reveal.
        // Require a sustained visible interval as well as enough votes overall.
        static bool VisibleGold(List<double[]> votes,int i) {
            if(votes.Count<12)return false;
            int count=0,window=0,peak=0;
            for(int k=0;k<votes.Count;k++) {
                if(votes[k][i]>=65 && votes[k][i]<315){count++;window++;}
                if(k>=6 && votes[k-6][i]>=65 && votes[k-6][i]<315)window--;
                peak=Math.Max(peak,window);
            }
            return peak>=5 && count*8>=votes.Count && count>=6;
        }
        // The banner and a moving hero can obscure the same heart in turn.
        // Require two sustained, well separated views before using its upper
        // quartile instead of a low median. A single red effect is insufficient.
        static bool RepeatedHeart(List<double[]> votes,int i) {
            int first=-1,run=0;
            for(int t=0;t<votes.Count;t++) {
                run=votes[t][i+24]>=118?run+1:0;
                if(run<4)continue;
                if(first<0)first=t;
                if(t-first>=Math.Max(8,votes.Count/3))return true;
            }
            return false;
        }
        bool CommitPrizes(List<double[]> votes) {
            double best=0,runner=0;int heart=-1;
            double highRed=0,secondRed=0;int possibleLife=-1;
            var obscured=new List<int>();
            double[] column=new double[votes.Count];
            int count=0;
            for(int i=0;i<24;i++) {
                for(int k=0;k<column.Length;k++)column[k]=votes[k][i];
                Array.Sort(column);
                double med=column[column.Length/2],q1=column[column.Length/4];
                // A title strip covers the top row temporarily; use the upper
                // fifth there, but still require repeated, distinct votes.
                double upper=column[column.Length*4/5];
                double bright=column[column.Length*9/10];
                bool behindTitle=(i<6 || (dim && upper>125)) && upper>88 && upper<280 && bright>102;
                for(int k=0;k<column.Length;k++)column[k]=votes[k][i+24];
                Array.Sort(column);
                double red=column[column.Length/2];
                // A rotating heart appears edge-on in part of the sequence.
                // Combine its typical area with the consistently broad views.
                double broad=column[column.Length*3/4];
                double redSupport=(red+broad)*.5;
                if(i<6 && red>=30 && red<118 && broad>=118 && column[column.Length*9/10]>=155 &&
                   RepeatedHeart(votes,i))redSupport=broad;
                if(redSupport>highRed){secondRed=highRed;highRed=redSupport;possibleLife=i;}
                else if(redSupport>secondRed)secondRed=redSupport;
                if(red>best){runner=best;best=red;heart=i;}else if(red>runner)runner=red;
                if(((med>=72 && med<315 && (q1>=35 || upper>104)) || behindTitle) && red<85){Prizes[i]=Prize.Gold;count++;}
                else {
                    Prizes[i]=med<56?Prize.Other:Prize.Unknown;
                    if(i<6 && red<45 && bright>=78 && bright<280 && VisibleGold(votes,i))
                        obscured.Add(i);
                }
            }
            if(best>=118 && best<480 && best>runner*1.16)Prizes[heart]=Prize.Life;
            else if(votes.Count>=12 && best<118 && highRed>=118 && highRed<480 &&
                    highRed>secondRed*1.5 && Prizes[possibleLife]!=Prize.Gold)
                Prizes[possibleLife]=Prize.Life;
            // Never infer a prize from the expected number of coins alone.
            if(count>=8 && count+obscured.Count<=12)
                foreach(int cell in obscured)if(Prizes[cell]!=Prize.Life)Prizes[cell]=Prize.Gold;
            CommitBooks(votes);
            ClearVotes(); return count>=6 && count<=12;
        }

        // Summed area of the selected lid colour. A lid is a broad patch, not a lone bright pixel.
        void BuildMap(byte[] px) {
            int k=w+1;
            for(int y=mapTop;y<mapBottom;y++) {
                int sum=0,at=(y+1)*k+1+mapLeft,p=4*(y*w+mapLeft);
                for(int x=mapLeft;x<mapRight;x++,at++,p+=4) {
                    int b=px[p],g=px[p+1],r=px[p+2];
                    if(dim ? r>51 && r<139 && g>=35 && b>=42 && r>g+1 && r<g+30 && b<g+22 && g<b+10
                           : r>65 && r<241 && r>g+6 && 100*r<165*g && g>b+5 && 10*g<21*b+40)sum++;
                    integral[at]=integral[at-k]+sum;
                }
            }
        }
        double Area(double x,double y,double rx,double ry) {
            int l=Math.Max(0,(int)Math.Round(x-rx)),r=Math.Min(w,(int)Math.Round(x+rx));
            int t=Math.Max(0,(int)Math.Round(y-ry)),b=Math.Min(mapHeight,(int)Math.Round(y+ry));
            if(l>=r||t>=b)return 0;
            int a=t*(w+1),z=b*(w+1);
            return (integral[z+r]-integral[z+l]-integral[a+r]+integral[a+l])/(double)((r-l)*(b-t));
        }
        double Seated(ShuffleGrid g) {
            double sum=0;
            for(int i=0;i<24;i++) {
                double rx=g.Pitch[i]*.092;
                seat[i]=Area(g.X[i],g.Y[i],rx,rx*.72*g.ScaleY/g.ScaleX);
                sum+=seat[i];
            }
            return sum/24;
        }
        sealed class PathFrame {
            internal long Time;
            internal readonly double[] Response=new double[24*8*5];
            // Keep the weaker of the two sides at 26% and 42% of each path.
            // An object on just one side can light up the average on its own.
            internal readonly double[] Both=new double[24*8*2];
        }
        PathFrame Evidence(long ms) {
            var f=new PathFrame{Time=ms};
            for(int i=0;i<24;i++) {
                f.Response[i*40]=seat[i];
                for(int j=i+1;j<=Math.Min(23,i+7);j++) {
                    if(Math.Abs(j%6-i%6)>1)continue;
                    int edge=i*8+(j-i);
                    for(int k=0;k<5;k++) {
                        double p=.18+.08*k;
                        double a=OnPath(i,j,p),b=OnPath(j,i,p);
                        f.Response[edge*5+k]=(a+b)*.5;
                        if(k==1 || k==3)f.Both[edge*2+k/2]=Math.Min(a,b);
                    }
                }
            }
            return f;
        }
        double OnPath(int a,int b,double p) {
            double x=Grid.X[a]+(Grid.X[b]-Grid.X[a])*p;
            double y=Grid.Y[a]+(Grid.Y[b]-Grid.Y[a])*p;
            double rx=(Grid.Pitch[a]+(Grid.Pitch[b]-Grid.Pitch[a])*p)*.088;
            return Area(x,y,rx,rx*.68*Grid.ScaleY/Grid.ScaleX);
        }
        // A covered stationary square is determined only when every possible
        // neighbour has a distinct, strongly supported exchange of its own.
        static bool Surrounded(int i,int[] pairs,double[] margin,double[,] costs) {
            for(int a=Math.Max(0,i-7);a<=Math.Min(23,i+7);a++) {
                if(i==a || Math.Abs(i%6-a%6)>1)continue;
                int b=pairs[a];
                if(b==a || margin[a]<.25 || costs[Math.Min(a,b),Math.Max(a,b)]<.64)return false;
            }
            return true;
        }
        // A health bar can hide most of a lid. Only revisit the six cells left
        // after nine clear swaps. The count alone is never proof of a tenth.
        bool RecoverPath(double[,] costs,int[] pairs,double[] margin) {
            int strong=0,swaps=0;
            bool[] locked=new bool[24];
            for(int i=0;i<24;i++) {
                int j=pairs[i];
                if(j<=i)continue;
                swaps++;
                if(costs[i,j]>.48 && margin[i]>.15) {
                    locked[i]=locked[j]=true;
                    strong++;
                }
            }
            if(strong!=9 || swaps>10)return false;
            int a=-1,b=-1;
            double bonus=0;
            for(int i=0;i<24;i++) {
                if(locked[i])continue;
                for(int j=i+1;j<=Math.Min(23,i+7);j++) {
                    if(locked[j] || Math.Abs(i%6-j%6)>1 || costs[i,j]<.08)continue;
                    // Both seats must clear together. Look for a transient lid
                    // between them, then for one or both to visibly reappear.
                    int offset=i*40+(j-i)*5+4,run=0,longest=0,approach=0;
                    var settled=motion[motion.Count-1].Response;
                    double peak=0,baseline=settled[offset];
                    foreach(var frame in motion) {
                        var r=frame.Response;
                        // A hero can leave a bronze patch on one empty seat.
                        // Trust a relative drop only if the other seat clears,
                        // both rebound, and the path and midpoint pulse agree.
                        double x=r[i*40],y=r[j*40];
                        bool partial=costs[i,j]>.48 && Math.Min(x,y)<.16 &&
                            Math.Min(seat[i]-x,seat[j]-y)>.26 && r[offset]-baseline>.12;
                        if(!partial && (x>.26 || y>.26)){run=0;continue;}
                        longest=Math.Max(longest,++run);
                        peak=Math.Max(peak,r[offset]-baseline);
                        // A narrow overlay can hide the exact crossing. Check
                        // both neighbouring probes while both seats are empty.
                        if(x<.2 && y<.2 && r[offset-2]-settled[offset-2]>.35 &&
                           r[offset-1]-settled[offset-1]>.12)approach++;
                    }
                    bool same=Prizes[i]==Prizes[j] && Prizes[i]!=Prize.Unknown;
                    // Only corroborate an already selected pair this way. Never
                    // introduce a new swap without a visible midpoint pulse.
                    bool covered=pairs[i]==j && costs[i,j]>.70 && margin[i]>.075 &&
                        Math.Min(seat[i],seat[j])>.65 && approach>=3 && approach*4>=motion.Count;
                    if(longest<2 || longest*5<motion.Count || (!covered && peak<(same?.035:.08)))continue;
                    double left=seat[i],right=seat[j];
                    if(Math.Max(left,right)<.55)continue;
                    if(a>=0)return false; // conflicting explanations
                    a=i;b=j;bonus=.5*(left+right+peak);
                }
            }
            if(a<0)return false;
            costs[a,b]+=bonus;
            return true;
        }

        // Look for two empty seats, the lid moving from an approach probe to
        // the midpoint (or back), and both seats filling again. A still patch
        // or a one-frame flash is not evidence of a particular exchange.
        bool Crossing(int i,int j) {
            if(Math.Min(seat[i],seat[j])<.46)return false;
            int p=i*40+(j-i)*5, vacant=0,high=0;
            double peak=0,approach=0,nearMin=1,nearMax=0;
            long firstHigh=-1,lastHigh=-1;
            foreach(var f in motion) {
                var r=f.Response;
                if(Math.Max(r[i*40],r[j*40])>.50 || r[i*40]+r[j*40]>.69)continue;
                vacant++;
                double near=Math.Max(r[p],r[p+1]);
                nearMin=Math.Min(nearMin,near);nearMax=Math.Max(nearMax,near);
                if(r[p+4]>=.36) {
                    if(firstHigh<0)firstHigh=f.Time;
                    lastHigh=f.Time;high++;
                }
                peak=Math.Max(peak,r[p+4]);
                approach=Math.Max(approach,near-r[p+4]);
            }
            // Two glimpses either side of a brief occlusion can be enough
            // when the approach probes also moved. Reject isolated flashes.
            bool sustained=high>=3 || (high==2 && lastHigh-firstHigh>=30 && nearMax-nearMin>=.18);
            return vacant>=2 && sustained && peak>=.42 && approach>=.18 &&
                   peak-motion[motion.Count-1].Response[p+4]>=.24;
        }

        // A faint lid may not reach the usual absolute peak. Require an
        // ordered sweep across the probes, not just a flash at the midpoint.
        // Evaluate only pairs already chosen by the board-wide solver.
        bool SweptPath(int i,int j) {
            if(motion.Count<10 || longestHold>=120 || longestGap>=120 ||
                Math.Min(seat[i],seat[j])<.50)return false;
            int p=i*40+(j-i)*5;
            double background=motion[motion.Count-1].Response[p+4];
            if(landing.Count!=0) {
                int settled=0;
                background=0;
                foreach(var f in landing) {
                    var a=f.Response;
                    if(Math.Min(a[i*40],a[j*40])<.50)continue;
                    settled++;
                    background=Math.Max(background,a[p+4]);
                }
                if(settled<2)return false;
            }
            int before=0,centre=0,after=0;
            long first=-1,lastCentre=-1;
            double maxOuter=0;
            foreach(var f in motion) {
                var r=f.Response;
                if(Math.Max(r[i*40],r[j*40])>.30)continue;
                double outer=Math.Max(r[p],r[p+1]),middle=r[p+4];
                if(outer>=.27 && outer-middle>=.18) {
                    if(centre==0) {
                        before++;maxOuter=Math.Max(maxOuter,outer);
                    } else if(centre>=3 && f.Time-lastCentre>=25)after++;
                } else if(before>=2 && middle>=.32 && middle-background>=.24 &&
                          middle-outer>=.13 && maxOuter-outer>=.13 && r[p+3]>=.14) {
                    if(first<0)first=f.Time;
                    centre++;lastCentre=f.Time;after=0;
                }
            }
            return centre>=3 && lastCentre-first>=30 && after>=2;
        }

        // Retry an incomplete fit using the first observation of each distinct
        // position. A long series of identical reads must not outweigh motion.
        List<PathFrame> DistinctMotion() {
            var kept=new List<PathFrame>();
            longestGap=longestHold=0;
            long previous=moved;
            foreach(var sample in motion) {
                longestGap=Math.Max(longestGap,sample.Time-previous);
                previous=sample.Time;
                if(kept.Count>0) {
                    double[] a=kept[kept.Count-1].Response,b=sample.Response;
                    int k=0;
                    while(k<a.Length && a[k]==b[k])k++;
                    if(k==a.Length) {
                        longestHold=Math.Max(longestHold,sample.Time-kept[kept.Count-1].Time);
                        continue;
                    }
                }
                kept.Add(sample);
            }
            repeats=motion.Count-kept.Count;
            return kept;
        }

        bool Resolve() {
            paired=0;quality=0;confirmedCount=verifiedCount=-1;
            weakPair=missedSeat=missedApproach=missedCentre=missedReturn=0;
            interruptedReview=fastReview=false;
            var kept=DistinctMotion();
            double[,] costs;
            if(Fit(out costs))return true;
            if((repeats>=2 || (LateSwap && repeats>0)) && kept.Count>=6 && kept.Count*2>=motion.Count) {
                // Repeated frames must not get to vote for the same crossing.
                motion.Clear();motion.AddRange(kept);
                if(Fit(out costs))return true;
            }
            if(paired>=8 && paired<10 && quality>=.45 && motion.Count>=6)
                pendingPaths=costs;
            return false;
        }

        static bool IsTarget(Prize prize) {
            return prize==Prize.Gold || prize==Prize.Life || prize==Prize.Attribute;
        }

        // Commit both layers once per accepted round. A clear path can carry a
        // previous estimate forward, but cannot restore its lost provenance.
        bool CommitPaths(Prize[] next,int[] routes,bool partial) {
            var estimates=new Prize[24];
            for(int to=0;to<24;to++) {
                int from=routes[to];
                if(from<0 || routes[from]!=to || next[to]!=Prize.Unknown)continue;
                Prize reward=Prizes[from]==Prize.Unknown?TentativePrizes[from]:Prizes[from];
                if(IsTarget(reward))estimates[to]=reward;
            }
            if(partial && !Array.Exists(next,IsTarget) && !Array.Exists(estimates,IsTarget))return false;
            Prizes=next;TentativePrizes=estimates;
            return true;
        }

        // For an incomplete fit the solver leaves 6 or 8 self-links, including
        // the obscured exchange(s). Never carry them all forward as stationary.
        // Look only at unclaimed neighbours that visibly vacated together.
        bool PossibleExchange(int i,int j) {
            if(Math.Abs(i%6-j%6)>1 || Math.Abs(i/6-j/6)>1)return false;
            int vacant=0;
            foreach(var f in motion)if(Math.Max(f.Response[40*i],f.Response[40*j])<.27)vacant++;
            return vacant>=Math.Max(2,motion.Count/5);
        }
        int[] ProjectPartial(int[] confirmed,double[,] costs) {
            var routes=(int[])LastPairs.Clone();
            var left=new List<int>();
            for(int i=0;i<24;i++)if(routes[i]==i && confirmed[i]<0) {
                routes[i]=-1;
                int absent=0;
                foreach(var f in motion)if(f.Response[40*i]<.27)absent++;
                if(absent>=Math.Max(2,motion.Count/5))left.Add(i);
            }
            if(left.Count!=2*(10-paired))return routes;
            // At most four departures. Compare all disjoint pairings. A tie
            // without any directional evidence gives no preferred location.
            int a=left[0],winner=-1;
            double best=-1,second=-1;
            for(int k=1;k<left.Count;k++) {
                int b=left[k];
                if(!PossibleExchange(a,b))continue;
                double score=costs[a,b];
                if(left.Count==4) {
                    int c=left[k==1?2:1],d=left[k==3?2:3];
                    if(!PossibleExchange(c,d))continue;
                    score+=costs[c,d];
                }
                if(score>best){second=best;best=score;winner=k;}
                else second=Math.Max(second,score);
            }
            if(winner<0 || best-second<.02)return routes;
            int partner=left[winner];
            routes[a]=partner;routes[partner]=a;
            left.RemoveAt(winner);left.RemoveAt(0);
            if(left.Count==2){routes[left[0]]=left[1];routes[left[1]]=left[0];}
            // Only after accounting for every departure can a remaining
            // continuously occupied seat supply a tentative stationary path.
            for(int i=0;i<24;i++)if(routes[i]<0 && costs[i,i]>=.34 && seat[i]>=.30 &&
                !motion.Exists(f=>f.Response[i*40]<.27))routes[i]=i;
            return routes;
        }

        // A late swap can last only ~0.2 s. Count distinct samples and check
        // the time between them, including the transition to settled seats.
        // A repeated sample followed by a gap must not hide a long pause.
        bool ContinuousShortSwap() {
            if(!LateSwap || motion.Count<8 || motion.Count>16 ||
               motion.Count!=captured-repeats || longestGap>55 || longestHold>55)return false;
            long previous=motion[0].Time;
            long span=motion[motion.Count-1].Time-previous;
            if(span<100 || span>360)return false;
            for(int k=1;k<motion.Count;k++) {
                long now=motion[k].Time;
                if(now<=previous || now-previous>55)return false;
                previous=now;
            }
            foreach(var frame in landing) {
                if(frame.Time<=previous || frame.Time-previous>55)return false;
                previous=frame.Time;
            }
            return true;
        }

        // For a sparse board, recheck each *already confirmed* exchange.
        // A pair has to move in from both ends, cross, move out again and
        // settle together. Maxima from different landing frames are unsafe.
        bool BilateralPath(int i,int j,bool relative=false) {
            int edge=i*8+(j-i),mid=edge*5+4,near=edge*2;
            long firstSeat=-1,lastSeat=-1;
            double floor=0;
            // A far-side lid at night may fill only a third of its seat.
            // Require both to be present together, through the final frame.
            double left=.50,right=.50;
            if(relative) {
                var end=landing[landing.Count-1].Response;
                if(end[i*40]<Math.Max(.29,seat[i]*.75) || end[j*40]<Math.Max(.29,seat[j]*.75))return false;
                left=Math.Max(.23,seat[i]*.40);
                right=Math.Max(.23,seat[j]*.40);
            }
            foreach(var f in landing) {
                var r=f.Response;
                if(r[i*40]<left || r[j*40]<right){firstSeat=lastSeat=-1;continue;}
                if(firstSeat<0)firstSeat=f.Time;
                lastSeat=f.Time;
                floor=Math.Max(floor,r[mid]);
            }
            if(firstSeat<0 || lastSeat-firstSeat<30){missedSeat++;return false;}
            int before=0,centre=0,after=0;
            double approach=0,lowest=1,departure=0,highest=0;
            long first=-1,lastCentre=-1,previous=-1;
            int minimumCentre=fastReview?2:3;
            foreach(var f in motion) {
                if(previous>=0 && f.Time-previous>155){interruptedReview=true;return false;}
                previous=f.Time;
                var r=f.Response;
                if(Math.Max(r[i*40],r[j*40])>.30)continue;
                double outer=f.Both[near],inner=f.Both[near+1],peak=r[mid];
                // Even the brighter side has to dim at the crossing. Static
                // clutter at both ends plus a central flash is not a swap.
                double brighter=2*r[edge*5+1]-outer;
                if(outer>=.32 && outer-peak>=.18 && outer-inner>=.12) {
                    if(centre==0){before++;approach=Math.Max(approach,outer);}
                    else if(centre>=minimumCentre && f.Time-lastCentre>=(fastReview?14:25) && outer-lowest>=.18) {
                        after++;departure=Math.Max(departure,outer);
                    }
                } else if(before>=(fastReview?1:2) && peak>=.40 && peak-floor>=.24 &&
                          inner>=.26 && peak-brighter>=.15 && approach-brighter>=.18) {
                    if(first<0)first=f.Time;
                    lowest=Math.Min(lowest,brighter);
                    highest=Math.Max(highest,peak);
                    centre++;lastCentre=f.Time;after=0;departure=0;
                }
            }
            // Allow one brief outer phase only with a strong, sustained
            // crossing and a second observation on the opposite phase.
            bool strong=fastReview && centre>=3 && lastCentre-first>=28 && highest>=.56 &&
                approach>=.50 && departure>=.50 && before+after>=3;
            if(before<(strong?1:2)){missedApproach++;return false;}
            if(centre<minimumCentre || lastCentre-first<(fastReview?14:30)){missedCentre++;return false;}
            if(after<(strong?1:2)){missedReturn++;return false;}
            return true;
        }

        bool DenseCandidate() {
            return dim && paired==9 && captured-repeats>=20 && longestGap<=65 && longestHold<=65 &&
                   motion.Count>=20 && motion[motion.Count-1].Time-motion[0].Time>=400;
        }

        // Recover evidence lost to a fixed landing threshold on dim boards.
        // A pair count never supplies a missing path. All nine selected pairs
        // must pass the two-sided sweep, and the other six seats must split
        // into four continuously visible lids and two definite departures.
        bool ReviewDimBoard(double[,] costs) {
            if(!DenseCandidate() || landing.Count<2)return false;
            long previous=motion[motion.Count-1].Time;
            foreach(var f in landing) {
                if(f.Time<=previous || f.Time-previous>65)return false;
                previous=f.Time;
            }
            var confirmed=(int[])LastPairs.Clone();
            int stationary=0,departed=0;
            for(int i=0;i<24;i++) {
                int j=confirmed[i];
                if(j<i)continue;
                if(i!=j) {
                    if(costs[i,j]<.66 || Margins[i]<.32 || !BilateralPath(i,j,true))return false;
                } else {
                    int clear=0;
                    double low=1;
                    foreach(var f in motion) {
                        double v=f.Response[i*40];
                        low=Math.Min(low,v);
                        if(v<.18)clear++;
                    }
                    if(clear>=motion.Count/5) {
                        departed++;confirmed[i]=-1;
                    } else if(Margins[i]>=.50 && costs[i,i]>=.38 && seat[i]>=.38 &&
                              low>=Math.Max(.34,seat[i]*.70))stationary++;
                    else return false;
                }
            }
            if(stationary!=4 || departed!=2)return false;
            var next=new Prize[24];
            for(int i=0;i<24;i++)if(confirmed[i]>=0)next[i]=Prizes[confirmed[i]];
            if(!CommitPaths(next,ProjectPartial(confirmed,costs),true))return false;
            PartialReport="第 "+(Round+1)+" 轮 · 暗色箱盖双向通过 "+paired+" 对";
            LastPairs=confirmed;
            return true;
        }

        // Local occlusion needn't erase the other positions.
        // Only paths with direct evidence enter the confirmed layer.
        bool KeepCertain(double[,] costs) {
            if(ReviewDimBoard(costs))return true;
            missedSeat=missedApproach=missedCentre=missedReturn=0;
            var next=new Prize[24];
            var confirmed=new int[24];
            for(int i=0;i<24;i++)confirmed[i]=-1;
            int exchanges=0,idle=0;
            for(int i=0;i<24;i++) {
                int j=LastPairs[i];
                if(j<i || Margins[i]<.28)continue;
                if(i==j) {
                    if(costs[i,i]<.58 || seat[i]<.5 || motion.Exists(f=>f.Response[i*40]<.30))continue;
                    idle++;
                } else {
                    if(!(costs[i,j]>=.66 && Crossing(i,j)) &&
                       !(costs[i,j]>=.56 && Margins[i]>=.32 && SweptPath(i,j)))continue;
                    exchanges++;
                }
                confirmed[i]=j;confirmed[j]=i;
                next[i]=Prizes[j];next[j]=Prizes[i];
            }
            if(idle>4)for(int i=0;i<24;i++)if(confirmed[i]==i) {
                confirmed[i]=-1;next[i]=Prize.Unknown;
            }
            confirmedCount=exchanges;
            if(exchanges<6)return false;
            if(exchanges<8) {
                fastReview=ContinuousShortSwap();
                if((!fastReview && captured-repeats<12) || longestGap>=120 || longestHold>155) {
                    interruptedReview=true;return false;
                }
                verifiedCount=0;
                for(int i=0;i<24;i++) {
                    int j=confirmed[i];
                    if(j<=i)continue;
                    if(costs[i,j]<.66 || Margins[i]<.32)weakPair++;
                    else if(BilateralPath(i,j)){verifiedCount++;continue;}
                    confirmed[i]=confirmed[j]=-1;
                    next[i]=next[j]=Prize.Unknown;
                }
                if(verifiedCount<MinLocalPairs)return false;
                if(verifiedCount<6 || fastReview) {
                    // With few corroborated exchanges, a persistent patch over
                    // a vacated seat can look stationary. Carry only the closed
                    // pairs whose two trajectories were actually observed.
                    if(longestGap>MaxLocalGapMs || longestHold>MaxLocalGapMs ||
                       interruptedReview) {
                        interruptedReview=true;return false;
                    }
                    for(int i=0;i<24;i++)if(confirmed[i]==i) {
                        confirmed[i]=-1;next[i]=Prize.Unknown;
                    }
                }
                exchanges=verifiedCount;
            }
            if(!CommitPaths(next,ProjectPartial(confirmed,costs),true))return false;
            PartialReport="第 "+(Round+1)+" 轮 · 候选 "+paired+" 对 · "+
                (verifiedCount>=0?(fastReview?"快速双向通过 ":"双向通过 "):"保留 ")+exchanges+" 对";
            LastPairs=confirmed;
            return true;
        }

        bool Fit(out double[,] costs) {
            costs=new double[24,24];
            if(motion[motion.Count-1].Time<=moved)return false;
            // A diagonal takes longer than a short exchange. For each possible
            // pair use the interval when both of its seats are actually vacant.
            for(int i=0;i<24;i++) {
                double idle=0;
                foreach(var f in motion)idle+=Math.Min(.85,f.Response[i*40]);
                costs[i,i]=idle/motion.Count;
                for(int j=i+1;j<=Math.Min(23,i+7);j++) {
                    if(Math.Abs(j%6-i%6)>1)continue;
                    double sum=0,weight=0;
                    int start=-1,end=-1,vacant=0,lit=0,localized=0;
                    double low=1,high=-1;
                    int edge=i*8+(j-i);
                    for(int a=0;a<motion.Count;a++) {
                        var r=motion[a].Response;
                        if(r[i*40]+r[j*40]<.74) {
                            if(start<0)start=a;
                            end=a;
                        }
                        if(Math.Max(r[i*40],r[j*40])<.27) {
                            double side=r[edge*5+1];
                            if(side>.18) {
                                lit++;
                                // A lid can still move across the outer probe
                                // even when the next probe stays saturated.
                                double slope=side-r[edge*5];
                                low=Math.Min(low,slope);high=Math.Max(high,slope);
                                if(Math.Abs(side-r[edge*5+3])>.10)localized++;
                            }
                            vacant++;
                        }
                    }
                    if(end<=start)continue;
                    // A localized patch at a quarter of the path must move.
                    // Allow brief flicker: a few empty frames do not turn
                    // stationary clutter into a real approach and return.
                    if(vacant>=5 && lit*5>=vacant*4 && localized*2>=vacant && high-low<.18)continue;
                    // Diagonals share their midpoint. Without any approach
                    // there is no evidence for a second, hidden diagonal.
                    if(vacant>=5 && (j-i==5 || j-i==7) && lit==0)continue;
                    long first=motion[start].Time;
                    double interval=Math.Max(1,motion[end].Time-first);
                    for(int a=start;a<=end;a++) {
                        var f=motion[a];
                        double t=(f.Time-first)/interval;
                        int k=Math.Min(4,(int)Math.Round(1+6*Math.Min(t,1-t)));
                        double v=f.Response[edge*5+k];
                        double wgt=Math.Max(.08,1-.65*(f.Response[i*40]+f.Response[j*40]));
                        sum+=wgt*v;
                        weight+=wgt;
                    }
                    costs[i,j]=2*sum/weight*Math.Min(1,(end-start+1)*2.5/motion.Count);
                }
            }
            var cover=new PairCover(costs);double[] margin;
            int[] pairs=cover.Solve(out margin);
            // With sparse samples the peak may fall one frame after the
            // predicted crossing. Recheck a single weak, already selected
            // exchange before looking for the one remaining missing pair.
            if(motion.Count<=12) {
                int strong=0,weak=-1,swaps=0;
                for(int i=0;i<24;i++) {
                    int j=pairs[i];if(j<=i)continue;
                    swaps++;
                    if(costs[i,j]>.48 && margin[i]>.15)strong++;
                    else weak=i;
                }
                if(swaps==9 && strong==8 && weak>=0 && costs[weak,pairs[weak]]>.65 &&
                   Crossing(weak,pairs[weak])) {
                    costs[weak,pairs[weak]]+=.32;
                    pairs=cover.Solve(out margin);
                }
            }
            if(RecoverPath(costs,pairs,margin))pairs=cover.Solve(out margin);
            LastPairs=pairs; Margins=margin;
            int movedCount=0;double total=0;
            var next=new Prize[24];
            for(int i=0;i<24;i++) {
                int j=pairs[i];if(i!=j)movedCount++;
                double score=costs[Math.Min(i,j),Math.Max(i,j)]/(i==j?1:2);
                total+=score;
                bool trusted=margin[i]>.15 && score>.24;
                // Dim lids occupy fewer pixels. Keep the path margin strict and
                // require support relative to the observed closed lids as well.
                if(dim && !trusted) {
                    if(i==j)trusted=margin[i]>.50 && Surrounded(i,pairs,margin,costs);
                    else trusted=margin[i]>.18 && score>.16 && score>.25*seatedLevel;
                }
                next[j]=trusted?Prizes[i]:Prize.Unknown;
            }
            paired=movedCount/2;quality=total/24;
            if(movedCount!=20 || total/24<.45)return false;
            return CommitPaths(next,pairs,false);
        }
    }
}
