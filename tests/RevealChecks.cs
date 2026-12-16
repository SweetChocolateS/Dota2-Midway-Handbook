using System;
using System.Collections.Generic;
using System.Reflection;
using MidwayAtlas;

// Purely synthetic frame and vote tests. The release does not depend on this file.
static class RevealChecks {
    const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Instance;
    static int passed;
    static void Check(bool ok,string name) {
        if(!ok)throw new Exception(name);
        Console.WriteLine("PASS "+name);
        passed++;
    }
    static Prize[] Classify(int strong,Action<int,double[]> draw) {
        var e=new ShuffleEngine(768,480);
        var observations=new List<double[]>();
        for(int t=0;t<48;t++) {
            var v=new double[96];
            for(int i=6;i<6+strong;i++)v[i]=150;
            draw(t,v);
            observations.Add(v);
        }
        var commit=typeof(ShuffleEngine).GetMethod("CommitPrizes",Hidden);
        bool ok=(bool)commit.Invoke(e,new object[]{observations});
        if(!ok)throw new Exception("Invalid synthetic board");
        return e.Prizes;
    }
    static byte[] Scene(int r,int g,int b) {
        var grid=new ShuffleGrid(768,480,768);
        byte[] pixels=new byte[768*480*4];
        for(int i=0;i<12;i++) {
            int x=(int)grid.PrizeX[i],y=(int)grid.PrizeY[i];
            for(int dy=-4;dy<4;dy++)for(int dx=-4;dx<4;dx++) {
                int p=4*((y+dy)*768+x+dx);
                pixels[p]=(byte)b; pixels[p+1]=(byte)g; pixels[p+2]=(byte)r;
            }
        }
        return pixels;
    }
    static Prize[] RotatingScene(bool turn,bool blue) {
        var e=new ShuffleEngine(768,480);
        var read=typeof(ShuffleEngine).GetMethod("ReadBooks",Hidden);
        var field=typeof(ShuffleEngine).GetField("profiles",Hidden);
        var grid=Array.Find((ShuffleGrid[])field.GetValue(e),g=>g.ScaleX==1);
        var a=Scene(blue?34:40,44,blue?105:40);
        var b=Scene(198,190,168);
        // Keep just the second book in the top row.
        for(int y=76;y<84;y++)for(int x=0;x<768;x++)
            if(Math.Abs(x-grid.PrizeX[1])>5)Array.Clear(b,4*(y*768+x),4);
        return Classify(12,(t,v)=>read.Invoke(e,new object[]{turn && t%8>=4?b:a,grid,50L*t,v}));
    }
    public static void Main() {
        Check(Classify(11,(t,v)=>{if(t<7)v[1]=98;})[1]==Prize.Gold,"short visible interval");
        Check(Classify(11,(t,v)=>{if(t%7==0)v[1]=98;})[1]!=Prize.Gold,"isolated glints");
        Check(Classify(11,(t,v)=>{if(t<7)v[1]=41;})[1]!=Prize.Gold,"small coin");
        Check(Classify(11,(t,v)=>{if(t<7)v[20]=98;})[20]!=Prize.Gold,"no banner outside top row");
        Check(Classify(12,(t,v)=>{if(t<7)v[1]=98;})[1]!=Prize.Gold,"no excess gold");
        var tie=Classify(11,(t,v)=>{if(t<7)v[1]=v[2]=98;});
        Check(tie[1]!=Prize.Gold && tie[2]!=Prize.Gold,"conflicting evidence");
        Check(Classify(11,(t,v)=>{})[1]!=Prize.Gold,"never fill by count");
        Check(Classify(12,(t,v)=>{v[44]=t<16?270:47;})[20]==Prize.Life,"partly occluded heart");
        Check(Classify(12,(t,v)=>{v[44]=t<2?280:0;})[20]!=Prize.Life,"red flash");
        Check(Classify(12,(t,v)=>{v[25]=t<7 || t>=28 && t<35?170:48;})[1]==Prize.Life,"two views behind banner");
        Check(Classify(12,(t,v)=>{v[25]=t<14?170:48;})[1]!=Prize.Life,"single passing red effect");
        var redTie=Classify(12,(t,v)=>{v[44]=v[45]=t<16?270:47;});
        Check(redTie[20]!=Prize.Life && redTie[21]!=Prize.Life,"ambiguous hearts");
        Check(Classify(12,(t,v)=>{v[48]=85;v[72]=5;})[0]==Prize.Attribute,"book at top");
        Check(Classify(12,(t,v)=>{v[70]=85;v[94]=6;})[22]==Prize.Attribute,"book at bottom");
        Check(Classify(12,(t,v)=>{if(t<3){v[48]=96;v[72]=6;}})[0]!=Prize.Attribute,"brief glint");
        Check(Classify(12,(t,v)=>{v[48]=85;})[0]!=Prize.Attribute,"changing light without blue");
        Check(Classify(12,(t,v)=>{v[48]=t<11?95:-1;v[72]=8;})[0]!=Prize.Attribute,"short history");
        Check(Classify(12,(t,v)=>{v[48+7]=92;v[72+7]=8;})[7]==Prize.Gold,"do not replace gold");
        Check(Classify(12,(t,v)=>{v[24]=220;v[48]=92;v[72]=8;})[0]==Prize.Life,"do not replace heart");
        var many=Classify(12,(t,v)=>{for(int i=0;i<5;i++){v[48+i]=i<3?95:74;v[72+i]=5;}});
        Check(Array.FindAll(many,p=>p==Prize.Attribute).Length==3 && many[3]!=Prize.Attribute &&
            many[4]!=Prize.Attribute,"leave tied fourth and fifth unmarked");
        Check(RotatingScene(false,true)[1]!=Prize.Attribute,"static cover");
        Check(RotatingScene(true,false)[1]!=Prize.Attribute,"neutral flicker");
        Check(RotatingScene(true,true)[1]==Prize.Attribute,"alternating cover and paper");
        Check(Classify(12,(t,v)=>{})[1]!=Prize.Attribute,"never fill book by count");
        var books=Scene(173,160,100);
        var gold=Scene(160,120,30);
        var normal=Scene(247,192,40);
        var e=new ShuffleEngine(768,480);
        for(int i=0;i<6;i++)e.Feed(books,i*120);
        Check(e.Stage==ShuffleStage.Waiting,"pale book trim");
        e.Feed(gold,720);e.Feed(books,840);e.Feed(gold,960);
        Check(e.Stage==ShuffleStage.Waiting,"one dark flash");
        e.Feed(gold,1080);e.Feed(gold,1200);
        Check(e.Stage==ShuffleStage.Reveal,"stable dark reveal");
        e.Feed(normal,1240);e.Feed(normal,1280);e.Feed(normal,1400);
        Check(e.Stage==ShuffleStage.Reveal && !(bool)typeof(ShuffleEngine).GetField("dim",Hidden).GetValue(e),
              "normal reveal after fade");
        Console.WriteLine(passed+" reveal checks passed");
    }
}
