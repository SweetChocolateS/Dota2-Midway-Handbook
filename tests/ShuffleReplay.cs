// Optional test runner. Never linked into the handbook.
// Standard input is raw, top-down BGRA with no row padding.
using System;
using System.IO;
using System.Linq;
using MidwayAtlas;

class ShuffleReplay {
    static int Main(string[] args) {
        bool paced=args.Length>0 && args[args.Length-1]=="--paced";
        int count=args.Length-(paced?1:0);
        if(count<3 || count>4) {
            Console.Error.WriteLine("Usage: ShuffleReplay WIDTH HEIGHT FPS [truth.txt] [--paced]");
            return 2;
        }
        int width=int.Parse(args[0]),height=int.Parse(args[1]);
        double fps=double.Parse(args[2],System.Globalization.CultureInfo.InvariantCulture);
        if(width<420 || height<250 || width>4096 || height>2160 || !(fps>=1 && fps<=240))return 2;
        var truth=count==4?File.ReadAllLines(args[3]):null;
        if(truth!=null && truth.Length!=ShuffleEngine.Rounds+1)return 2;
        var engine=new ShuffleEngine(width,height);
        var frame=new byte[width*height*4];
        int index=0,round=0,wrong=0;
        bool ready=false;
        long next=0;
        using(var input=Console.OpenStandardInput()) {
            for(;;) {
                int read=0;
                while(read<frame.Length) {
                    int n=input.Read(frame,read,frame.Length-read);
                    if(n==0) {
                        if(!ready)Console.Error.WriteLine(engine.Status);
                        return ready && wrong==0 && read==0?0:1;
                    }
                    read+=n;
                }
                if(ready)continue;
                long now=(long)(1000*index++/fps);
                if(paced && now<next)continue;
                engine.Feed(frame,now);
                next=now+(engine.Stage==ShuffleStage.Waiting?110:16);
                if(engine.Round>round) {
                    var pairs=engine.LastPairs;
                    string line=string.Join(" ",Enumerable.Range(0,24).Where(i=>i<pairs[i])
                        .Select(i=>(i+1)+"-"+(pairs[i]+1)));
                    if(truth!=null && line!=truth[round])wrong++;
                    Console.WriteLine("Round {0}   {1}",++round,line);
                }
                if(engine.Stage==ShuffleStage.Ready) {
                    string board=string.Join("/",Enumerable.Range(0,4)
                        .Select(r=>string.Concat(engine.Prizes.Skip(r*6).Take(6).Select(p=>"?GH.T"[(int)p]))));
                    // Only gold, life and attributes draw a marker. An unknown is a miss
                    // when it covers a target, and a correct blank elsewhere.
                    if(truth!=null && board.Replace('?','.')!=truth[round])wrong++;
                    Console.WriteLine("Board  {0}    mismatches {1}",board,wrong);
                    ready=true;
                }
            }
        }
    }
}
