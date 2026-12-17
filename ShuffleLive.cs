using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ScreenRect=System.Drawing.Rectangle;

namespace MidwayAtlas {
    internal sealed class ShuffleUpdate {
        internal readonly ScreenRect Client;
        internal readonly ShuffleGrid Grid;
        internal readonly string Text, PathReport, PathDetail, PartialReport, ResultSummary, Method;
        internal readonly Prize[] Marks,TentativeMarks;
        internal readonly bool Done, HasIssue;
        internal ShuffleUpdate(string text, bool done=false, bool issue=false, string pathReport=null,string pathDetail=null,string summary=null) {
            Text=text; Done=done; HasIssue=issue; PathReport=pathReport;PathDetail=pathDetail;
            ResultSummary=summary;
        }
        internal ShuffleUpdate(ShuffleEngine e,ScreenRect client,string timing=null,string method=null) {
            Method=method;
            Client=client;Grid=e.Grid;Text=e.Status;PathReport=e.PathReport;PartialReport=e.PartialReport;
            if(e.Stage!=ShuffleStage.Ready)return;
            ResultSummary=e.ResultSummary==null?null:e.ResultSummary+timing;
            Marks=(Prize[])e.Prizes.Clone();
            TentativeMarks=(Prize[])e.TentativePrizes.Clone();
        }
    }

    // A successful screen copy can still be black. Sample the picture, ignoring
    // borders and alpha. Do not mistake a short fade for a persistent problem.
    internal sealed class ShuffleSignal {
        internal const string Fading="等待游戏画面亮起";
        internal const string Black="持续黑屏，请切换无边框窗口";
        long darkSince=-1;
        internal void Reset() { darkSince=-1; }
        internal string Inspect(byte[] pixels,int width,int height,long now,ScreenRect region=default(ScreenRect)) {
            if(region.IsEmpty)region=new ScreenRect(0,0,width,height);
            int lit=0;
            for(int y=1;y<=18;y++)for(int x=1;x<=32;x++) {
                int p=4*((region.Top+region.Height*y/19)*width + region.Left+region.Width*x/33);
                if((pixels[p]>12 || pixels[p+1]>12 || pixels[p+2]>12) && ++lit>=5) {
                    Reset();return null;
                }
            }
            if(darkSince<0)darkSince=now;
            return now-darkSince>=1500?Black:Fading;
        }
    }

    // A single bounded capture session. Only the compact result crosses to WPF.
    internal sealed class ShuffleSession {
        readonly Dispatcher ui;
        readonly Action<ShuffleUpdate> deliver;
        volatile bool stopped;
        int outstanding;
        internal ShuffleSession(Dispatcher dispatcher,Action<ShuffleUpdate> report) {
            ui=dispatcher;deliver=report;
        }
        internal void Start() {
            new Thread(Work){IsBackground=true,Name="Shuffle"}.Start();
        }
        internal void Stop(){stopped=true;}
        // After recognition the result has its own bounded display interval.
        internal static bool CanContinue(long ms,ShuffleStage stage) {
            return ms<90000 || stage==ShuffleStage.Ready;
        }
        void Post(ShuffleUpdate value,bool priority=false) {
            if(stopped||ui.HasShutdownStarted)return;
            if(!priority && !value.Done && value.PathReport==null && Interlocked.Exchange(ref outstanding,1)!=0)return;
            ui.BeginInvoke(new Action(delegate {
                Interlocked.Exchange(ref outstanding,0);
                if(!stopped)deliver(value);
            }));
        }
        void Work() {
            try {
                using(var capture=new ShuffleCapture()) {
                    var timer=Stopwatch.StartNew();
                    ShuffleEngine engine=null;
                    var signal=new ShuffleSignal();
                    ScreenRect previous=ScreenRect.Empty;
                    long lastPost=-1000;
                    long grabMs=0,analysisMs=0,frames=0;
                    string timing=null;
                    while(!stopped && CanContinue(timer.ElapsedMilliseconds,engine==null?ShuffleStage.Waiting:engine.Stage)) {
                        long tick=timer.ElapsedMilliseconds;
                        ScreenRect area;string reason;
                        bool tracking=engine!=null && engine.Stage==ShuffleStage.Tracking;
                        var region=tracking?ScreenRect.FromLTRB(engine.Left,engine.Top,engine.Right,engine.Bottom):ScreenRect.Empty;
                        if(!capture.TryGrab(out area,out reason,tracking,region)) {
                            signal.Reset();
                            if(engine!=null && engine.Stage!=ShuffleStage.Waiting) {
                                Post(new ShuffleUpdate("已停止  ·  "+reason,true,capture.HasIssue));return;
                            }
                            Post(new ShuffleUpdate(reason,false,capture.HasIssue));Thread.Sleep(240);continue;
                        }
                        if(engine==null || area!=previous) {
                            if(engine!=null && engine.Stage!=ShuffleStage.Waiting) {
                                Post(new ShuffleUpdate("窗口位置或大小改变，请重新开始",true));return;
                            }
                            previous=area;
                            signal.Reset();
                            engine=new ShuffleEngine(capture.Width,capture.Height);
                        }
                        long received=timer.ElapsedMilliseconds;
                        reason=signal.Inspect(capture.Pixels,capture.Width,capture.Rows,received,region);
                        if(reason!=null) {
                            if(engine.Stage!=ShuffleStage.Waiting) {
                                Post(new ShuffleUpdate("黑屏中断，本轮已停止标记",true,true));return;
                            }
                            Post(new ShuffleUpdate(reason,false,reason==ShuffleSignal.Black));Thread.Sleep(110);continue;
                        }
                        bool wasReady=engine.Stage==ShuffleStage.Ready;
                        engine.Feed(capture.Pixels,received);
                        if(tracking) {
                            frames++;grabMs+=received-tick;analysisMs+=timer.ElapsedMilliseconds-received;
                            if(engine.Stage==ShuffleStage.Lost || engine.Stage==ShuffleStage.Ready)
                                timing=String.Format("\n{2} {3}×{4}  ·  采集 {0:F1} ms  ·  分析 {1:F1} ms",
                                    (double)grabMs/frames,(double)analysisMs/frames,capture.Method,area.Width,area.Height);
                        }
                        if(engine.Stage==ShuffleStage.Lost) {
                            if(engine.PathReport!=null && capture.GameStillVisible()) {
                                Post(new ShuffleUpdate(engine,area));
                                long until=timer.ElapsedMilliseconds+2600;
                                while(!stopped && timer.ElapsedMilliseconds<until && capture.GameStillVisible())
                                    Thread.Sleep(50);
                            }
                            string detail=engine.PathDetail==null?null:engine.PathDetail+
                                "\n游戏窗口 "+area.Width+" × "+area.Height+timing;
                            string report=engine.ResultSummary==null?null:engine.ResultSummary+timing;
                            Post(new ShuffleUpdate(engine.Status,true,false,engine.PathReport,detail,report));return;
                        }
                        bool firstResult=!wasReady && engine.Stage==ShuffleStage.Ready;
                        // Send one snapshot, then only check for the end of the board or session.
                        if(firstResult || (!wasReady && tick-lastPost>=90)) {
                            Post(new ShuffleUpdate(engine,area,timing,capture.Method),firstResult);lastPost=tick;
                        }
                        int delay=engine.SampleInterval;
                        int left=delay-(int)(timer.ElapsedMilliseconds-tick);
                        if(left>0)Thread.Sleep(left);
                    }
                    Post(new ShuffleUpdate("本次识别已超时，请在亮出奖励前重启",true));
                }
            } catch(Exception) {
                if(!stopped && !ui.HasShutdownStarted)Post(new ShuffleUpdate("识别中断，请切换无边框窗口后重试",true));
            }
        }
    }

    // The transparent window never activates, takes mouse input or sends input.
    internal sealed class ShuffleOverlay : Window {
        // The board, legend and live overlay share the same three prize styles.
        internal sealed class Marker {
            internal readonly Prize Kind;
            internal readonly string Name, Label;
            internal readonly SolidColorBrush Tint;
            internal Marker(Prize kind,string name,string label,Color tint) {
                Kind=kind;Name=name;Label=label;
                Tint=new SolidColorBrush(tint);Tint.Freeze();
            }
        }
        internal static readonly Marker[] Markers={
            new Marker(Prize.Gold,"500 金币","500",Color.FromRgb(255,216,68)),
            new Marker(Prize.Life,"额外生命","+1",Color.FromRgb(255,100,114)),
            new Marker(Prize.Attribute,"属性书","属性",Color.FromRgb(69,213,255))
        };
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr window,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr window,int index,int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr order,int x,int y,int w,int h,uint flags);
        readonly Canvas layer=new Canvas{IsHitTestVisible=false};
        ScreenRect previous;
        IntPtr handle;
        string signature;
        internal ShuffleOverlay() {
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            ShowInTaskbar=false;ShowActivated=false;Focusable=false;IsHitTestVisible=false;
            AllowsTransparency=true;Background=Brushes.Transparent;Topmost=true;Width=1;Height=1;
            Content=new Viewbox{Child=layer,Stretch=Stretch.Fill};
            SourceInitialized+=delegate {
                handle=new WindowInteropHelper(this).Handle;
                SetStyle(handle,-20,GetStyle(handle,-20)|0x20|0x80|0x08000000);
            };
        }
        internal bool Update(ShuffleUpdate info) {
            if(info.Client.IsEmpty){if(IsVisible)Hide();signature=null;previous=ScreenRect.Empty;return true;}
            string key=info.Text;
            if(info.Marks!=null)foreach(var m in info.Marks)key+=(int)m;
            if(info.TentativeMarks!=null)foreach(var m in info.TentativeMarks)key+=(int)m;
            if(signature==key && previous==info.Client && IsVisible)return true;
            if(!IsVisible)Show();
            if(previous!=info.Client) {
                var area=info.Client;
                if(!SetWindowPos(handle,new IntPtr(-1),area.X,area.Y,area.Width,area.Height,0x10)) {
                    Hide();return false;
                }
                previous=area;
            }
            signature=key;
            layer.Children.Clear();layer.Width=info.Grid==null?852:info.Grid.Width;
            layer.Height=info.Grid==null?480:info.Grid.Height;
            double ratio=layer.Height/480.0;
            var note=new TextBlock{Text=info.Text,FontSize=10*ratio,Foreground=Brushes.White,
                FontFamily=new FontFamily("Microsoft YaHei UI"),Padding=new Thickness(7*ratio,3*ratio,7*ratio,3*ratio)};
            var plate=new Border{Child=note,CornerRadius=new CornerRadius(3*ratio),
                Background=new SolidColorBrush(Color.FromArgb(202,16,25,32))};
            Canvas.SetLeft(plate,12*ratio);Canvas.SetTop(plate,layer.Height*.70);
            layer.Children.Add(plate);
            if(info.Marks!=null)DrawMarks(layer,info.Grid,info.Marks,info.TentativeMarks);
            return true;
        }
        internal static void DrawMarks(Canvas layer,ShuffleGrid g,Prize[] marks,Prize[] tentative=null) {
            for(int i=0;i<24;i++) {
                bool dashed=marks[i]==Prize.Unknown && tentative!=null;
                Prize prize=dashed?tentative[i]:marks[i];
                var marker=Array.Find(Markers,m=>m.Kind==prize);
                if(marker==null)continue;
                double s=g.ScaleY, r=g.Pitch[i]*.265;
                foreach(bool outline in new[]{true,false}) {
                    var ring=new Ellipse{Width=2*r,Height=2*r,Stroke=outline?Brushes.Black:marker.Tint,
                        StrokeThickness=(outline?3.5:2)*s,Opacity=outline ? .80 : 1};
                    if(dashed) {
                        // WPF measures dashes in stroke widths. Match the same
                        // twelve arcs on both circumferences so the gaps stay open.
                        double unit=Math.PI*(ring.Width-ring.StrokeThickness)/(12*ring.StrokeThickness);
                        ring.StrokeDashArray=new DoubleCollection{unit*.59,unit*.41};
                    }
                    Canvas.SetLeft(ring,g.X[i]-r);Canvas.SetTop(ring,g.Y[i]-r);
                    layer.Children.Add(ring);
                }
                var value=new TextBlock{Text=marker.Label+(dashed?"?":""),TextAlignment=TextAlignment.Center,
                    FontFamily=new FontFamily("Microsoft YaHei UI"),Foreground=Brushes.Black,
                    FontSize=10*s,FontWeight=FontWeights.Bold};
                var label=new Border{Child=value,Width=(dashed?34:28)*s,Background=marker.Tint,CornerRadius=new CornerRadius(3*s)};
                Canvas.SetLeft(label,g.X[i]-label.Width*.5);Canvas.SetTop(label,g.Y[i]+r-6*s);
                layer.Children.Add(label);
            }
        }
    }
}
