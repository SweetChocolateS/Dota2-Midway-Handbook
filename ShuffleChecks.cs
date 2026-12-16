using System;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MidwayAtlas {
public partial class Atlas {
    void VerifyShuffle(string dir) {
        bool wasAlbum=collecting;
        if(scanning)CloseScan();
        Press(shuffleButton);
        Check(shuffleOpen && shuffleSession==null && !scanButton.IsEnabled && !pin.IsEnabled,"洗牌默认关闭采集");
        Check(shuffleMarkers.Children.Count==0 && shuffleOverlay==null,"待机不显示奖励");
        Snap(dir,"shuffle.png",1140,680);
        Snap(dir,"shuffle-small.png",790,470);
        var empty=new ShuffleEngine(852,480);
        byte[] blank=new byte[852*480*4];
        for(int i=0;i<12;i++)empty.Feed(blank,i*120);
        var waiting=new ShuffleUpdate(empty,System.Drawing.Rectangle.Empty);
        Check(empty.Stage==ShuffleStage.Waiting && waiting.Marks==null,"黑屏不标记");

        // Rendering fixture only. Never starts screen capture or creates a game overlay.
        var marks=new[]{
            Prize.Gold,Prize.Attribute,Prize.Other,Prize.Gold,Prize.Gold,Prize.Unknown,
            Prize.Other,Prize.Gold,Prize.Life,Prize.Attribute,Prize.Other,Prize.Gold,
            Prize.Gold,Prize.Other,Prize.Gold,Prize.Gold,Prize.Other,Prize.Attribute,
            Prize.Attribute,Prize.Gold,Prize.Gold,Prize.Other,Prize.Gold,Prize.Gold
        };
        PreviewShuffle(marks);
        var rings=shuffleMarkers.Children.OfType<Ellipse>().Where(r=>r.Stroke!=Brushes.Black).ToArray();
        var badges=shuffleMarkers.Children.OfType<Border>().ToArray();
        Check(rings.Length==17 && badges.Length==17,"仅标记 500 金币、额外生命和属性书");
        int index=0;
        for(int i=0;i<marks.Length;i++) {
            if(marks[i]==Prize.Other || marks[i]==Prize.Unknown)continue;
            var ring=rings[index];var badge=badges[index++];
            var label=marks[i]==Prize.Gold?"500":marks[i]==Prize.Life?"+1":"属性";
            var color=marks[i]==Prize.Gold?Color.FromRgb(255,216,68):
                marks[i]==Prize.Life?Color.FromRgb(255,100,114):Color.FromRgb(69,213,255);
            Check(((TextBlock)badge.Child).Text==label && ((SolidColorBrush)ring.Stroke).Color==color &&
                badge.Background==ring.Stroke,"标记文字和颜色 "+label);
            Check(Math.Abs(Canvas.GetLeft(ring)+ring.Width/2-previewGrid.X[i])<.001 &&
                Math.Abs(Canvas.GetTop(ring)+ring.Height/2-previewGrid.Y[i])<.001,"标记位置 "+(i+1));
        }
        shufflePreviewTitle.Text="本轮奖励位置";
        shuffleMessage.Text="自检  ·  标记位置与颜色";
        Snap(dir,"shuffle-marks.png",1140,680);
        Snap(dir,"shuffle-marks-small.png",790,470);
        PreviewShuffle(waiting.Marks);
        Check(shuffleMarkers.Children.Count==0,"等待时清除上轮标记");
        PreviewShuffle(marks);
        ShowUpdate(new ShuffleUpdate("已停止识别",true));
        Check(shuffleMarkers.Children.Count==0 && previewMarks==null && shuffleOverlay==null,"停止时清除标记");
        Press(shuffleButton);
        Check(!shuffleOpen && collecting==wasAlbum && scanButton.IsEnabled && albumButton.IsEnabled && pin.IsEnabled,"洗牌返回");
        Passed("已检查洗牌三色标记和位置，150 金币及未知奖励不标记，黑屏、停止清除和手册返回。");
    }
}
}