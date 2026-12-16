using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MidwayAtlas {
public partial class Atlas {
    const int ShuffleKey=0x5424;
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr h,int id,uint flags,uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);

    Button shuffleButton,shuffleLiveButton;
    TextBlock shuffleMessage,shuffleShortcut,shufflePreviewTitle,shuffleDetail;
    Grid shufflePane;
    Canvas shuffleMarkers;
    readonly ShuffleGrid previewGrid=new ShuffleGrid(852,480,768);
    bool shuffleOpen,shuffleWasPinned,shuffleOverlayFailed;
    HwndSource shuffleSource;
    ShuffleSession shuffleSession;
    ShuffleOverlay shuffleOverlay;
    Prize[] previewMarks;

    Canvas ShuffleBoard() {
        // Neutral slots use the same projected centres as the result rings.
        var drawing=new Canvas{Width=662,Height=304,ClipToBounds=true};
        var plane=new Canvas{Width=previewGrid.Width,Height=previewGrid.Height};
        Canvas.SetLeft(plane,-95);Canvas.SetTop(plane,-16);drawing.Children.Add(plane);
        var chest=Geometry.Parse("M 0,8 Q 0,0 6,0 H 22 Q 28,0 28,8 H 17 V 6 H 11 V 8 Z "+
            "M 1,11 H 11 V 15 H 17 V 11 H 27 V 19 Q 27,21 25,21 H 3 Q 1,21 1,19 Z M 13,8 H 15 V 13 H 13 Z");
        chest.Freeze();
        for(int i=0;i<24;i++) {
            double width=previewGrid.Pitch[i]*.32;
            var slot=new Path{Data=chest,Stretch=Stretch.Fill,Width=width,Height=width*.75,Fill=C("#506275")};
            Canvas.SetLeft(slot,previewGrid.X[i]-width*.5);Canvas.SetTop(slot,previewGrid.Y[i]-width*.375);
            plane.Children.Add(slot);
        }
        shuffleMarkers=new Canvas{Width=plane.Width,Height=plane.Height};plane.Children.Add(shuffleMarkers);
        return drawing;
    }

    void BuildShuffle() {
        shufflePane=G(new[]{60.0,-1,62});shufflePane.Background=C(BG);
        shufflePane.Margin=M(17,0,17,0);
        var title=Stack(true);title.Children.Add(T("神秘洗牌",21,White,true));
        var beta=Pill("实验功能");beta.Margin=M(12,0);title.Children.Add(beta);At(shufflePane,title);
        var back=Btn("关闭  Esc",CloseShuffle);back.HorizontalAlignment=HorizontalAlignment.Right;At(shufflePane,back);
        var panels=G(null,new[]{-1.0,12,290}); At(shufflePane,panels,1);
        var visual=G(new[]{50.0,-1,51});
        At(panels,B(visual,Side,Line,7,M(15,0,15,0)));
        shufflePreviewTitle=T("箱子位置",15,White,true);At(visual,shufflePreviewTitle);
        shuffleDetail=T("",12,Muted);
        shuffleDetail.HorizontalAlignment=HorizontalAlignment.Right;
        shuffleDetail.Margin=M(108,0,0,0);At(visual,shuffleDetail);
        var preview=new Viewbox{Child=ShuffleBoard(),Stretch=Stretch.Uniform};
        At(visual,B(preview,"#10171E","#293540",5,M(4,4,4,4)),1);
        var legend=Stack(true);legend.HorizontalAlignment=HorizontalAlignment.Center;
        foreach(var marker in ShuffleOverlay.Markers) {
            legend.Children.Add(new Ellipse{Width=13,Height=13,Stroke=marker.Tint,StrokeThickness=2,Margin=M(12,0,6,0)});
            var item=T(marker.Name,13,White,true);item.Foreground=marker.Tint;item.Margin=M(0,0,12,0);legend.Children.Add(item);
        }
        At(visual,legend,2);
        var help=Stack();help.Margin=M(16,12,16,12);
        help.Children.Add(T("游戏内使用",16,White,true));
        string[] steps={"请用无边框窗口。独占全屏可能黑屏或看不到标记。",
            "奖励亮出前开始识别，保持游戏在前台。洗牌后按圈选箱。",
            "路径不清的箱子会留空。若跟踪中断，切回手册可查看停止原因。"};
        for(int i=0;i<steps.Length;i++) {
            var line=G(null,new[]{26.0,-1});line.Margin=M(0,8,0,0);
            var n=T("0"+(i+1),12,Teal,true);n.VerticalAlignment=VerticalAlignment.Top;n.Margin=M(0,3,0,0);
            var step=Wrap(steps[i],13,White);step.LineHeight=19;
            At(line,n);At(line,step,0,1);help.Children.Add(line);
        }
        var note=Wrap("神秘洗牌测试量不足，可能无法稳定识别。实时提示存在账号风险。打开此页会暂停手册置顶。",12,Muted);
        note.LineHeight=18;
        var tip=B(note,"#151D24",null,4,M(10,6,10,6));tip.Margin=M(0,10,0,0);help.Children.Add(tip);
        At(panels,B(new ScrollViewer{Content=help,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Panel,Line,7),0,2);
        shufflePane.SizeChanged+=(s,e)=>{
            bool compact=e.NewSize.Height<400;
            shufflePane.RowDefinitions[0].Height=L(compact?48:60);
            shufflePane.RowDefinitions[2].Height=L(compact?48:62);
            visual.RowDefinitions[0].Height=L(compact?40:50);
            visual.RowDefinitions[2].Height=L(compact?40:51);
        };
        var bottom=G(null,new[]{-1.0,222,132});
        shuffleMessage=T("",13,Teal,true);At(bottom,shuffleMessage);
        shuffleShortcut=T("",12,Muted);shuffleShortcut.HorizontalAlignment=HorizontalAlignment.Right;
        shuffleShortcut.Margin=M(0,0,13,0);At(bottom,shuffleShortcut,0,1);
        shuffleLiveButton=Btn("开始识别",ToggleLive);
        shuffleLiveButton.Foreground=C(Teal);shuffleLiveButton.Background=C("#213736");shuffleLiveButton.BorderBrush=C("#436960");
        At(bottom,shuffleLiveButton,0,2);At(shufflePane,bottom,2);
        At(root,shufflePane,1);
    }
    void ShowShuffle() {
        if(shuffleOpen){CloseShuffle();return;}
        if(shufflePane==null)BuildShuffle();
        EnterTool(shufflePane,"仅分析前台 Dota 2 画面  ·  不录制、不上传、不操作游戏");
        shuffleOpen=true;
        shuffleWasPinned=Topmost;
        if(shuffleWasPinned)SetPinned(false);
        pin.ToolTip="手动置顶可能遮挡游戏画面";
        UpdateHeader();
        var source=PresentationSource.FromVisual(this) as HwndSource;
        if(source!=null && RegisterHotKey(source.Handle,ShuffleKey,0x4003,0x77)) {
            shuffleSource=source;
            shuffleSource.AddHook(ShuffleHotkey);
        }
        shuffleShortcut.Text=shuffleSource!=null?"游戏内  ·  Ctrl + Alt + F8":
            source==null?"快捷键未就绪，请用按钮":"快捷键不可用，请用按钮";
        SetShuffleDetail("150 金币及未确认的奖励不标记",false);
        shuffleMessage.Text="未开启  ·  请在奖励亮出前开始识别";
        shuffleLiveButton.Focus();
    }
    IntPtr ShuffleHotkey(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled) {
        if(msg==0x0312 && w.ToInt32()==ShuffleKey && shuffleOpen && IsEnabled) {
            handled=true;ToggleLive();
        }
        return IntPtr.Zero;
    }
    void PreviewShuffle(Prize[] marks) {
        if(marks==previewMarks || (marks!=null && previewMarks!=null && previewMarks.SequenceEqual(marks)))return;
        previewMarks=marks;
        shuffleMarkers.Children.Clear();
        if(marks!=null)ShuffleOverlay.DrawMarks(shuffleMarkers,previewGrid,marks);
    }
    void ToggleLive() {
        if(shuffleSession!=null){StopLive("已停止识别");return;}
        shuffleOverlayFailed=false;
        SetShuffleDetail("尚未收到游戏画面",false);
        shufflePreviewTitle.Text="等待游戏画面";
        shuffleLiveButton.Content="停止识别";Label(shuffleLiveButton,"停止识别");shuffleLiveButton.Foreground=C("#FFA9A7");
        shuffleMessage.Text="已开启  ·  请切回 Dota 2";
        shuffleSession=new ShuffleSession(Dispatcher,ShowUpdate);
        shuffleSession.Start();
    }
    void SetShuffleDetail(string text,bool warn) {
        if(shuffleDetail.Text==text)return;
        shuffleDetail.Text=text;
        shuffleDetail.ToolTip=text;
        shuffleDetail.Foreground=C(warn?Gold:Muted);
    }
    void ShowUpdate(ShuffleUpdate update) {
        // Keep the last useful finding visible when Alt+Tab changes focus.
        if(update.PathReport!=null)SetShuffleDetail(update.PathReport,true);
        else if(update.HasIssue)SetShuffleDetail("上次检测 · "+update.Text,true);
        if(update.Done){StopLive(update.Text);return;}
        shuffleMessage.Text=update.Text;
        shufflePreviewTitle.Text=update.Marks==null?"等待换位结果":"本轮奖励位置";
        if(update.Client.IsEmpty) {
            if(shuffleOverlay!=null)shuffleOverlay.Update(update);
            PreviewShuffle(null);
            return;
        }
        PreviewShuffle(update.Marks);
        if(shuffleOverlayFailed) {
            SetShuffleDetail("浮层显示失败，请切换无边框窗口",true);
            return;
        }
        bool shown;
        try {
            if(shuffleOverlay==null)shuffleOverlay=new ShuffleOverlay();
            shown=shuffleOverlay.Update(update);
        } catch(System.ComponentModel.Win32Exception) { shown=false; }
          catch(InvalidOperationException) { shown=false; }
        if(!shown) {
            shuffleOverlayFailed=true;
            if(shuffleOverlay!=null){shuffleOverlay.Close();shuffleOverlay=null;}
            SetShuffleDetail("浮层显示失败，请切换无边框窗口",true);
            return;
        }
        if(update.PathReport==null)
            SetShuffleDetail("上次收到画面 · "+update.Client.Width+" × "+update.Client.Height,false);
    }
    void StopLive(string message) {
        if(shuffleSession!=null){shuffleSession.Stop();shuffleSession=null;}
        if(shuffleOverlay!=null){shuffleOverlay.Close();shuffleOverlay=null;}
        shuffleLiveButton.Content="开始识别";Label(shuffleLiveButton,"开始识别");shuffleLiveButton.Foreground=C(Teal);
        shufflePreviewTitle.Text="箱子位置";
        PreviewShuffle(null);
        shuffleMessage.Text=message;
    }
    void CloseShuffle() {
        if(!shuffleOpen)return;
        shuffleOpen=false;
        StopLive("");
        if(shuffleSource!=null) {
            if(!shuffleSource.IsDisposed) {
                UnregisterHotKey(shuffleSource.Handle,ShuffleKey);
                shuffleSource.RemoveHook(ShuffleHotkey);
            }
            shuffleSource=null;
        }
        if(shuffleWasPinned)SetPinned(true);
        shuffleWasPinned=false;pin.ToolTip="在其他普通窗口上方显示";
        RestorePage(shufflePane);
        shuffleButton.Focus();
    }
}
}
