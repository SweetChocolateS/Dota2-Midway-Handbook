using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MidwayAtlas {
public partial class Atlas {
    const int ShuffleKey=0x5424;
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr h,int id,uint flags,uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);

    Button shuffleButton,shuffleLiveButton,shuffleSimButton;
    TextBlock shuffleMessage,shuffleShortcut,shufflePreviewTitle;
    Grid shufflePane;
    Canvas shuffleMarkers;
    Image shuffleDiagram;
    bool shuffleOpen,shuffleWasPinned;
    string previousFooter;
    HwndSource shuffleSource;
    ShuffleSession shuffleSession;
    ShuffleOverlay shuffleOverlay;
    ShuffleDemo shuffleDemo;
    Prize[] previewMarks;
    DispatcherTimer shuffleTimer;
    int demoFrame;

    void BuildShuffle() {
        shufflePane=G(new[]{60.0,-1,62});shufflePane.Background=C(BG);
        shufflePane.Margin=M(17,0,17,0);
        var title=Stack(true);title.Children.Add(T("神秘洗牌",21,White,true));
        var beta=Pill("实验功能");beta.Margin=M(12,0);title.Children.Add(beta);At(shufflePane,title);
        var back=Btn("关闭  Esc",CloseShuffle);back.HorizontalAlignment=HorizontalAlignment.Right;At(shufflePane,back);
        var panels=G(null,new[]{-1.0,12,290}); At(shufflePane,panels,1);
        var visual=G(new[]{50.0,-1,51});
        At(panels,B(visual,Side,Line,7,M(15,0,15,0)));
        shufflePreviewTitle=T("标记示意",15,White,true);At(visual,shufflePreviewTitle);
        shuffleSimButton=Btn("模拟一次",ToggleDemo);shuffleSimButton.HorizontalAlignment=HorizontalAlignment.Right;
        At(visual,shuffleSimButton);
        var drawing=new Canvas{Width=692,Height=318,ClipToBounds=true};
        var plane=new Grid{Width=852,Height=480};Canvas.SetLeft(plane,-80);Canvas.SetTop(plane,-6);
        drawing.Children.Add(plane);
        shuffleDiagram=new Image{Stretch=Stretch.Fill};plane.Children.Add(shuffleDiagram);
        shuffleMarkers=new Canvas();plane.Children.Add(shuffleMarkers);
        var preview=new Viewbox{Child=drawing,Stretch=Stretch.Uniform};
        At(visual,B(preview,"#10171E","#293540",5,M(4,4,4,4)),1);
        var legend=Stack(true);legend.HorizontalAlignment=HorizontalAlignment.Center;
        foreach(var entry in new[]{new[]{"#FFD844","500 金币"},new[]{"#FF6472","额外生命"},new[]{Soft,"其余不标记"}}) {
            var item=T("○  "+entry[1],13,entry[0],true);item.Margin=M(10,0,10,0);legend.Children.Add(item);
        }
        At(visual,legend,2);
        var help=Stack();help.Margin=M(16,15,16,13);
        help.Children.Add(T("游戏内使用",16,White,true));
        string[] steps={"将 Dota 2 设为无边框窗口。进入神秘洗牌后，在奖励亮出前开始识别。",
            "保持游戏在前台，等箱子换位结束。根据标记自行选择箱子。",
            "切出游戏或画面中断会清除标记。可用下方快捷键随时停止。"};
        for(int i=0;i<steps.Length;i++) {
            var line=G(null,new[]{28.0,-1});line.Margin=M(0,12,0,0);
            var n=T("0"+(i+1),12,Teal,true);n.VerticalAlignment=VerticalAlignment.Top;n.Margin=M(0,3,0,0);
            At(line,n);At(line,Wrap(steps[i],13,White),0,1);help.Children.Add(line);
        }
        var note=Wrap("打开此页会暂停手册置顶。遮挡或低帧率可能导致漏标或误标。实时提示存在账号风险，请自行判断是否使用。",12,Muted);
        var tip=B(note,"#151D24",null,4,M(10,8,10,8));tip.Margin=M(0,14,0,0);help.Children.Add(tip);
        At(panels,B(new ScrollViewer{Content=help,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Panel,Line,7),0,2);
        var bottom=G(null,new[]{-1.0,222,132});
        shuffleMessage=T("",13,Teal,true);At(bottom,shuffleMessage);
        shuffleShortcut=T("",12,Muted);shuffleShortcut.HorizontalAlignment=HorizontalAlignment.Right;
        shuffleShortcut.Margin=M(0,0,13,0);At(bottom,shuffleShortcut,0,1);
        shuffleLiveButton=Btn("开始识别",ToggleLive);
        shuffleLiveButton.Foreground=C(Teal);shuffleLiveButton.Background=C("#213736");shuffleLiveButton.BorderBrush=C("#436960");
        At(bottom,shuffleLiveButton,0,2);At(shufflePane,bottom,2);
        At(root,shufflePane,1);
        shuffleTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
        shuffleTimer.Tick+=delegate {RenderDemoFrame();};
    }
    void ShowShuffle() {
        if(shuffleOpen){CloseShuffle();return;}
        if(scanning || ScanWarningOpen)return;
        if(shufflePane==null)BuildShuffle();
        shuffleOpen=true;
        previousFooter=footer.Text;
        shuffleWasPinned=Topmost;
        if(shuffleWasPinned) {
            Topmost=false;pin.Content="暂停置顶";pin.Foreground=C(Muted);
        }
        pin.IsEnabled=false;
        footer.Text="仅分析前台 Dota 2 画面  ·  不录制、不上传、不操作游戏";
        shufflePane.Visibility=Visibility.Visible;
        (collecting?album:body).Visibility=Visibility.Collapsed;
        scanButton.IsEnabled=albumButton.IsEnabled=false;
        shuffleButton.Content="返回手册";Label(shuffleButton,"返回手册");
        var source=PresentationSource.FromVisual(this) as HwndSource;
        if(source!=null && RegisterHotKey(source.Handle,ShuffleKey,0x4003,0x77)) {
            shuffleSource=source;
            shuffleSource.AddHook(ShuffleHotkey);
        }
        shuffleShortcut.Text=source==null||shuffleSource!=null?"仅本页  ·  Ctrl + Alt + F8":"快捷键占用，请用右侧按钮";
        shuffleMessage.Text="未开启  ·  可先模拟一次，熟悉提示";
        DemoPreview();
        shuffleSimButton.Focus();
    }
    IntPtr ShuffleHotkey(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled) {
        if(msg==0x0312 && w.ToInt32()==ShuffleKey && shuffleOpen && IsEnabled) {
            handled=true;ToggleLive();
        }
        return IntPtr.Zero;
    }
    void DemoPreview() {
        shuffleDemo=new ShuffleDemo(132);
        shuffleDemo.Paint(ShuffleDemo.End,false);
        shuffleDiagram.Source=shuffleDemo.Bitmap;
        shuffleMarkers.Children.Clear();
        ShuffleOverlay.DrawMarks(shuffleMarkers,new ShuffleGrid(852,480,768),shuffleDemo.Expected);
        shufflePreviewTitle.Text="标记示意";
    }
    void ToggleDemo() {
        if(shuffleTimer.IsEnabled) {
            shuffleTimer.Stop();shuffleSimButton.Content="模拟一次";
            shuffleMessage.Text="模拟已停止";DemoPreview();return;
        }
        shuffleDemo=new ShuffleDemo(Environment.TickCount);
        shuffleDiagram.Source=shuffleDemo.Bitmap;
        shufflePreviewTitle.Text="离线模拟";shuffleSimButton.Content="停止模拟";
        shuffleMarkers.Children.Clear();demoFrame=0;RenderDemoFrame();shuffleTimer.Start();
    }
    void RenderDemoFrame() {
        var d=shuffleDemo;d.Paint(demoFrame++,true);
        shuffleMessage.Text="模拟  ·  "+d.Engine.Status;
        if(demoFrame<=ShuffleDemo.End)return;
        shuffleTimer.Stop();shuffleSimButton.Content="再模拟一次";
        if(d.Engine.Stage!=ShuffleStage.Ready)return;
        ShuffleOverlay.DrawMarks(shuffleMarkers,d.Engine.Grid,d.Engine.Prizes);
        int n=0;
        for(int i=0;i<24;i++)if((d.Expected[i]==Prize.Gold||d.Expected[i]==Prize.Life)&&d.Engine.Prizes[i]==d.Expected[i])n++;
        shuffleMessage.Text="模拟完成  ·  正确标记 "+n+" / 13 个目标";
    }
    void ToggleLive() {
        if(shuffleSession!=null){StopLive("已停止识别");return;}
        shuffleTimer.Stop();shuffleSimButton.IsEnabled=false;
        previewMarks=null;shuffleMarkers.Children.Clear();shuffleDemo.Paint(ShuffleDemo.End,false);
        shufflePreviewTitle.Text="等待游戏画面";
        shuffleLiveButton.Content="停止识别";Label(shuffleLiveButton,"停止识别");shuffleLiveButton.Foreground=C("#FFA9A7");
        shuffleMessage.Text="已开启  ·  请切回 Dota 2";
        shuffleSession=new ShuffleSession(Dispatcher,ShowUpdate);
        shuffleSession.Start();
    }
    void ShowUpdate(ShuffleUpdate update) {
        if(update.Done){StopLive(update.Text);return;}
        shuffleMessage.Text=update.Text;
        shufflePreviewTitle.Text=update.Marks==null?"等待换位结果":"本轮位置示意";
        if(shuffleOverlay==null)shuffleOverlay=new ShuffleOverlay();
        shuffleOverlay.Update(update);
        if(update.Marks==null || (previewMarks!=null && previewMarks.SequenceEqual(update.Marks)))return;
        previewMarks=update.Marks;
        shuffleMarkers.Children.Clear();
        ShuffleOverlay.DrawMarks(shuffleMarkers,new ShuffleGrid(852,480,768),update.Marks);
    }
    void StopLive(string message) {
        if(shuffleSession!=null){shuffleSession.Stop();shuffleSession=null;}
        if(shuffleOverlay!=null){shuffleOverlay.Close();shuffleOverlay=null;}
        shuffleLiveButton.Content="开始识别";Label(shuffleLiveButton,"开始识别");shuffleLiveButton.Foreground=C(Teal);
        shuffleSimButton.IsEnabled=true;shuffleSimButton.Content="模拟一次";
        shuffleMessage.Text=message;
        if(shuffleOpen)DemoPreview();
    }
    void CloseShuffle() {
        if(!shuffleOpen)return;
        shuffleOpen=false;footer.Text=previousFooter;
        pin.IsEnabled=true;
        if(shuffleWasPinned && IsVisible) {
            Topmost=true;pin.Content="✓  已置顶";pin.Foreground=C(Gold);
        }
        shuffleTimer.Stop();StopLive("");
        if(shuffleSource!=null) {
            if(!shuffleSource.IsDisposed) {
                UnregisterHotKey(shuffleSource.Handle,ShuffleKey);
                shuffleSource.RemoveHook(ShuffleHotkey);
            }
            shuffleSource=null;
        }
        shuffleDiagram.Source=null;shuffleDemo=null;
        shufflePane.Visibility=Visibility.Collapsed;
        (collecting?album:body).Visibility=Visibility.Visible;
        scanButton.IsEnabled=albumButton.IsEnabled=true;
        shuffleButton.Content="神秘洗牌";Label(shuffleButton,"神秘洗牌");
    }
}
}
