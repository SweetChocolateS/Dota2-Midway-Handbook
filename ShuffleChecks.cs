using System;
using System.Linq;
using System.Windows;

namespace MidwayAtlas {
public partial class Atlas {
    void VerifyShuffle(string dir) {
        bool wasAlbum=collecting;
        if(scanning)CloseScan();
        Press(shuffleButton);
        Check(shuffleOpen && shuffleSession==null && !scanButton.IsEnabled && !pin.IsEnabled,"洗牌默认关闭采集");
        Snap(dir,"shuffle.png",1140,680);
        Snap(dir,"shuffle-small.png",790,470);
        var empty=new ShuffleEngine(852,480);
        byte[] blank=new byte[852*480*4];
        for(int i=0;i<12;i++)empty.Feed(blank,i*120);
        Check(empty.Stage==ShuffleStage.Waiting,"黑屏不标记");
        var broken=new ShuffleDemo(42);
        for(int i=0;i<56;i++)broken.Paint(i,true);
        broken.Engine.Feed(blank,2600);
        Check(broken.Engine.Stage==ShuffleStage.Lost,"中断清除");
        for(int n=0;n<6;n++) {
            var d=new ShuffleDemo(47+n*315);
            for(int t=0;t<=ShuffleDemo.End;t++)d.Paint(t,true);
            Check(d.Engine.Stage==ShuffleStage.Ready && d.Engine.Round==7,"模拟识别 "+n+"  "+d.Engine.Status);
            for(int i=0;i<24;i++)Check(d.Engine.Prizes[i]==d.Expected[i],"模拟目标 "+n+" 格 "+(i+1)+" "+
                d.Engine.Prizes[i]+" / "+d.Expected[i]);
        }
        Press(shuffleSimButton);Check(shuffleTimer.IsEnabled,"模拟启动");
        Press(shuffleSimButton);Check(!shuffleTimer.IsEnabled && shuffleSession==null,"模拟停止");
        CloseShuffle();
        Check(!shuffleOpen && collecting==wasAlbum && scanButton.IsEnabled && albumButton.IsEnabled && pin.IsEnabled,"洗牌返回");
        Passed("独立模拟 6 局七轮换位，共 144 格。已检查黑屏、掉帧中断、停止及手册返回。");
    }
}
}