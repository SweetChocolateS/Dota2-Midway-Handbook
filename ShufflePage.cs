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
    const string ShuffleFullscreenNotice="独占全屏模式下，游戏内标记可能被遮挡，采集画面也可能全黑。建议使用无边框窗口。";
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr h,int id,uint flags,uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);

    Button shuffleButton,shuffleLiveButton,shuffleRecall;
    TextBlock shuffleMessage,shuffleShortcut,shufflePreviewTitle,shuffleDetail;
    TextBlock shuffleDiagnosis,shuffleReportTitle;
    string lastShuffleResult;
    Border shuffleReport;
    Grid shufflePane;
    Canvas shuffleMarkers;
    readonly ShuffleGrid previewGrid=new ShuffleGrid(852,480,768);
    // The page can be hidden independently of the live session.
    bool shuffleOpen,shuffleWasPinned;
    readonly System.Diagnostics.Stopwatch overlayRetry=new System.Diagnostics.Stopwatch();
    HwndSource shuffleSource;
    ShuffleSession shuffleSession;
    ShuffleOverlay shuffleOverlay;
    Prize[] previewMarks,previewTentative,settledMarks,settledTentative;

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
        var back=Btn("返回  Esc",CloseShuffle);back.HorizontalAlignment=HorizontalAlignment.Right;At(shufflePane,back);
        var panels=G(null,new[]{-1.0,12,290}); At(shufflePane,panels,1);
        var visual=G(new[]{50.0,-1,51});
        At(panels,B(visual,Side,Line,7,M(15,0,15,0)));
        shufflePreviewTitle=T("箱子位置",15,White,true);At(visual,shufflePreviewTitle);
        shuffleDetail=T("",12,Muted);
        shuffleDetail.HorizontalAlignment=HorizontalAlignment.Right;
        shuffleDetail.Margin=M(108,0,0,0);At(visual,shuffleDetail);
        var preview=new Viewbox{Child=ShuffleBoard(),Stretch=Stretch.Uniform};
        At(visual,B(preview,"#10171E","#293540",5,M(4,4,4,4)),1);
        var report=Stack();
        report.VerticalAlignment=VerticalAlignment.Center;
        report.HorizontalAlignment=HorizontalAlignment.Center;
        shuffleReportTitle=T("本局识别记录",16,Gold,true);
        report.Children.Add(shuffleReportTitle);
        shuffleDiagnosis=Wrap("",13,White);
        shuffleDiagnosis.Margin=M(0,7,0,0);
        report.Children.Add(shuffleDiagnosis);
        var reportScroll=new ScrollViewer{Content=report,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        shuffleReport=B(reportScroll,"#10171E","#665138",5,M(10,5,10,5));
        shuffleReport.Visibility=Visibility.Collapsed;
        At(visual,shuffleReport,1);
        var legend=Stack(true);legend.HorizontalAlignment=HorizontalAlignment.Center;
        foreach(var marker in ShuffleOverlay.Markers) {
            legend.Children.Add(new Ellipse{Width=13,Height=13,Stroke=marker.Tint,StrokeThickness=2,Margin=M(6,0,4,0)});
            var item=T(marker.Name,13,White,true);item.Foreground=marker.Tint;item.Margin=M(0,0,6,0);legend.Children.Add(item);
        }
        legend.Children.Add(new Border{Width=1,Height=15,Background=C(Line),Margin=M(6,0,6,0)});
        foreach(bool tentative in new[]{false,true}) {
            var ring=new Ellipse{Width=15,Height=15,Stroke=C(White),StrokeThickness=2,Margin=M(6,0,4,0)};
            if(tentative)ring.StrokeDashArray=new DoubleCollection{1.5,1};
            legend.Children.Add(ring);
            var label=T(tentative?"虚线推测":"实线确认",13,White);label.Margin=M(0,0,6,0);legend.Children.Add(label);
        }
        At(visual,new Viewbox{Child=legend,StretchDirection=StretchDirection.DownOnly},2);
        var help=Stack();help.Margin=M(16,12,16,12);
        help.Children.Add(T("游戏内使用",16,White,true));
        string[] steps={ShuffleFullscreenNotice,
            "亮奖前开始识别。切出游戏会保留进度，切回后自动继续。切换手册页面也能保持识别。",
            "切回游戏会恢复标记，直到洗牌结束。开箱后仍标出原位置。点「停止识别」可提前结束。"};
        for(int i=0;i<steps.Length;i++) {
            var line=G(null,new[]{26.0,-1});line.Margin=M(0,8,0,0);
            var n=T("0"+(i+1),12,Teal,true);n.VerticalAlignment=VerticalAlignment.Top;n.Margin=M(0,3,0,0);
            var step=Wrap(steps[i],13,i==0?Gold:White);step.LineHeight=19;
            At(line,n);At(line,step,0,1);help.Children.Add(line);
        }
        shuffleRecall=Btn("查看落定位置",RecallShuffle);
        shuffleRecall.Visibility=Visibility.Collapsed;
        shuffleRecall.Margin=M(0,12,0,0);help.Children.Add(shuffleRecall);
        var note=Wrap("错过换位可能导致误标或漏标。虚线圈和问号表示推测，无法判断的位置留空。实时提示存在账号风险。",12,Muted);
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
        if(shufflePane==null) {
            BuildShuffle();
            SetShuffleDetail("150 金币、奖励不明或去向不明时不标记",false);
            shuffleMessage.Text="未开启  ·  请在奖励亮出前开始识别";
        }
        EnterTool(shufflePane,"仅分析前台 Dota 2 画面  ·  不录制、不上传、不操作游戏");
        shuffleOpen=true;
        if(shuffleSession==null) {
            shuffleWasPinned=Topmost;
            if(shuffleWasPinned)SetPinned(false);
        }
        pin.ToolTip="手动置顶可能遮挡游戏画面";
        UpdateHeader();
        var source=PresentationSource.FromVisual(this) as HwndSource;
        if(shuffleSource==null && source!=null && RegisterHotKey(source.Handle,ShuffleKey,0x4003,0x77)) {
            shuffleSource=source;
            shuffleSource.AddHook(ShuffleHotkey);
        }
        shuffleShortcut.Text=shuffleSource!=null?"游戏内  ·  Ctrl + Alt + F8":
            source==null?"快捷键未就绪，请用按钮":"快捷键不可用，请用按钮";
        shuffleLiveButton.Focus();
    }
    IntPtr ShuffleHotkey(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled) {
        if(msg==0x0312 && w.ToInt32()==ShuffleKey && (shuffleSession!=null || (shuffleOpen && IsEnabled))) {
            handled=true;ToggleLive();
        }
        return IntPtr.Zero;
    }
    static bool SameShuffleMarks(Prize[] a,Prize[] b) {
        return a==b || (a!=null && b!=null && a.SequenceEqual(b));
    }
    void PreviewShuffle(Prize[] marks,Prize[] tentative=null) {
        if(SameShuffleMarks(marks,previewMarks) && SameShuffleMarks(tentative,previewTentative))return;
        previewMarks=marks;
        previewTentative=tentative;
        shuffleMarkers.Children.Clear();
        if(marks!=null)ShuffleOverlay.DrawMarks(shuffleMarkers,previewGrid,marks,tentative);
    }
    void ClearShuffleHistory() {
        settledMarks=null;
        settledTentative=null;
        lastShuffleResult=null;
        shuffleRecall.Visibility=Visibility.Collapsed;
        PreviewShuffle(null);
    }
    void RecallShuffle() {
        if(settledMarks==null || lastShuffleResult==null)return;
        ShowSettledResult(shuffleReport.Visibility==Visibility.Visible);
    }
    void ShowSettledResult(bool show) {
        PreviewShuffle(show?settledMarks:null,show?settledTentative:null);
        ShowPathDetail(show?null:lastShuffleResult,true);
        shufflePreviewTitle.Text=show?"开箱前位置":"逐轮结果";
        string caption=show?"查看逐轮结果":"查看落定位置";
        shuffleRecall.Content=caption;Label(shuffleRecall,caption);
    }
    void ToggleLive() {
        if(shuffleSession!=null){StopLive("已停止识别");return;}
        ClearShuffleHistory();
        ShowPathDetail(null);
        overlayRetry.Reset();
        SetShuffleDetail("尚未收到游戏画面",false);
        shufflePreviewTitle.Text="等待游戏画面";
        shuffleLiveButton.Content="停止识别";Label(shuffleLiveButton,"停止识别");shuffleLiveButton.Foreground=C("#FFA9A7");
        shuffleMessage.Text="已开启  ·  请切回 Dota 2";
        shuffleSession=new ShuffleSession(Dispatcher,ShowUpdate);
        UpdateHeader();
        shuffleSession.Start();
    }
    void SetShuffleDetail(string text,bool warn) {
        if(shuffleDetail.Text==text)return;
        shuffleDetail.Text=text;
        shuffleDetail.ToolTip=text;
        shuffleDetail.Foreground=C(warn?Gold:Muted);
    }
    void ShowPathDetail(string detail,bool complete=false) {
        shuffleReportTitle.Text=complete?"逐轮识别结果":"本局识别记录";
        shuffleReportTitle.Foreground=C(complete?Teal:Gold);
        shuffleDiagnosis.Text=detail??"";
        shuffleReport.Visibility=detail==null?Visibility.Collapsed:Visibility.Visible;
    }
    void ShowUpdate(ShuffleUpdate update) {
        // A repeated result refreshes the game overlay, not the user's choice
        // between the position diagram and the report in the handbook.
        if(update.Marks!=null && (!SameShuffleMarks(settledMarks,update.Marks) ||
                                !SameShuffleMarks(settledTentative,update.TentativeMarks))) {
            bool showDiagram=settledMarks==null || shuffleReport.Visibility!=Visibility.Visible;
            settledMarks=(Prize[])update.Marks.Clone();
            settledTentative=update.TentativeMarks==null?null:(Prize[])update.TentativeMarks.Clone();
            lastShuffleResult=update.ResultSummary;
            ShowSettledResult(showDiagram);
        }
        if(settledMarks!=null && update.ResultSummary!=null) {
            if(lastShuffleResult!=update.ResultSummary) {
                lastShuffleResult=update.ResultSummary;
                if(shuffleReport.Visibility==Visibility.Visible)ShowPathDetail(lastShuffleResult,true);
            }
            shuffleRecall.Visibility=Visibility.Visible;
        }
        if(update.PathReport!=null)SetShuffleDetail(update.PathReport,true);
        else if(update.HasIssue)SetShuffleDetail("上次检测 · "+update.Text,true);
        if(update.Done){
            StopLive(update.Text);
            if(settledMarks==null && update.PathDetail!=null) {
                ShowPathDetail(update.PathDetail);
                shufflePreviewTitle.Text="换位复核";
            }
            return;
        }
        shuffleMessage.Text=update.Text;
        if(settledMarks==null)shufflePreviewTitle.Text="等待换位结果";
        if(update.Client.IsEmpty) {
            // Never leave a game marker over another window. Preserve the
            // cached layout, the live session and the current report.
            if(shuffleOverlay!=null) {
                try { shuffleOverlay.Update(update); }
                catch(System.ComponentModel.Win32Exception) { CloseOverlay(); }
                catch(COMException) { CloseOverlay(); }
                catch(InvalidOperationException) { CloseOverlay(); }
            }
            overlayRetry.Reset();
            return;
        }
        if(overlayRetry.IsRunning && overlayRetry.ElapsedMilliseconds<750)return;
        overlayRetry.Reset();
        bool shown;
        try {
            if(shuffleOverlay==null)shuffleOverlay=new ShuffleOverlay();
            shown=shuffleOverlay.Update(update);
        } catch(System.ComponentModel.Win32Exception) { shown=false; }
          catch(COMException) { shown=false; }
          catch(InvalidOperationException) { shown=false; }
        if(!shown) {
            CloseOverlay();
            overlayRetry.Restart();
            SetShuffleDetail("正在重试显示标记，建议使用无边框窗口",true);
            return;
        }
        if(update.PathReport==null && update.PartialReport!=null)
            SetShuffleDetail(update.PartialReport,true);
        else if(update.PathReport==null)
            SetShuffleDetail("上次收到画面 · "+update.Client.Width+" × "+update.Client.Height+"  "+update.Method,false);
    }
    void CloseOverlay() {
        var overlay=shuffleOverlay;
        shuffleOverlay=null;
        if(overlay==null)return;
        try { overlay.Close(); }
        catch(System.ComponentModel.Win32Exception) {}
        catch(COMException) {}
        catch(InvalidOperationException) {}
    }
    void EndSession() {
        if(shuffleSession!=null){shuffleSession.Stop();shuffleSession=null;}
        CloseOverlay();
    }
    void StopLive(string message) {
        EndSession();
        shuffleLiveButton.Content="开始识别";Label(shuffleLiveButton,"开始识别");shuffleLiveButton.Foreground=C(Teal);
        if(settledMarks!=null)message+="  ·  可回看开箱前位置";
        else shufflePreviewTitle.Text="箱子位置";
        shuffleMessage.Text=message;
        if(!shuffleOpen)ReleaseShuffleControls();
        UpdateHeader();
    }
    void ReleaseShuffleControls() {
        if(shuffleSource!=null) {
            if(!shuffleSource.IsDisposed) {
                UnregisterHotKey(shuffleSource.Handle,ShuffleKey);
                shuffleSource.RemoveHook(ShuffleHotkey);
            }
            shuffleSource=null;
        }
        if(shuffleWasPinned)SetPinned(true);
        shuffleWasPinned=false;pin.ToolTip="在其他普通窗口上方显示";
    }
    void ShutdownShuffle() {
        shuffleOpen=false;
        shuffleWasPinned=false;
        EndSession();
        ReleaseShuffleControls();
    }
    void CloseShuffle() {
        if(!shuffleOpen)return;
        shuffleOpen=false;
        // While running, keep the shortcut and the temporary unpin active.
        if(shuffleSession==null)ReleaseShuffleControls();
        RestorePage(shufflePane);
        shuffleButton.Focus();
    }
}
}
