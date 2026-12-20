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
            int lit=0,min=765,max=0;
            for(int y=1;y<=18;y++)for(int x=1;x<=32;x++) {
                int p=4*((region.Top+region.Height*y/19)*width + region.Left+region.Width*x/33);
                int intensity=pixels[p]+pixels[p+1]+pixels[p+2];
                if(intensity>36)lit++;
                min=Math.Min(min,intensity);max=Math.Max(max,intensity);
                if(max-min>35 && lit>=8) {
                    Reset();return null;
                }
            }
            if(lit>=8){Reset();return "等待游戏画面恢复";}
            if(darkSince<0)darkSince=now;
            return now-darkSince>=1500?Black:Fading;
        }
    }

    // The session outlives individual captures, including graphics-device
    // recreation. State is private to the capture thread, never the WPF page.
    internal sealed class ShuffleFlow {
        internal ShuffleEngine Engine {get;private set;}
        internal bool Hidden {get;private set;}
        internal bool Ready {get{return Engine!=null && Engine.Stage==ShuffleStage.Ready;}}
        internal bool Tracking {get{return Engine!=null && Engine.Stage==ShuffleStage.Tracking;}}
        readonly ShuffleSignal signal=new ShuffleSignal();
        ScreenRect previous;
        long lastPost=-1000;
        string timing,waiting;
        long grabMs,analysisMs,frames;
        int width,height;
        internal ScreenRect Region {
            get {
                if(!Tracking || Hidden)return ScreenRect.Empty;
                return ScreenRect.FromLTRB(Engine.Left,Engine.Top,Engine.Right,Engine.Bottom);
            }
        }
        internal ShuffleUpdate Suspend(string reason,bool issue=false,bool dark=false) {
            if(!dark)signal.Reset();
            if(Engine!=null)Engine.Unavailable();
            Hidden=true;
            string text=reason+(Ready?"  ·  位置已保留":Tracking?"  ·  切回后继续跟踪":"");
            if(waiting==text)return null;
            waiting=text;
            return new ShuffleUpdate(text,false,issue);
        }
        internal ShuffleUpdate Accept(byte[] pixels,int w,int h,int rows,ScreenRect area,
            ScreenRect region,long ms,string method,long grab=0) {
            if(w<420 || h<250 || rows<=0 || rows>h || pixels==null || pixels.Length<w*h*4)
                return Suspend("等待完整游戏画面",true);
            if(!region.IsEmpty && (width!=w || height!=h || region.Right>w || region.Bottom>rows))
                return Suspend("正在对齐新的游戏画面");
            string issue=signal.Inspect(pixels,w,rows,ms,region);
            if(issue!=null)return Suspend(issue,issue==ShuffleSignal.Black,true);
            bool redraw=Hidden || previous!=area || width!=w || height!=h;
            if(Engine==null)Engine=new ShuffleEngine(w,h);
            else if(width!=w || height!=h)Engine.Resize(w,h);
            width=w;height=h;
            bool moving=Tracking,ready=Ready;
            long before=Stopwatch.GetTimestamp();
            Engine.Feed(pixels,ms);
            if(moving) {
                frames++;grabMs+=grab;
                analysisMs+=(Stopwatch.GetTimestamp()-before)*1000/Stopwatch.Frequency;
                if(Ready)timing=String.Format("\n{2} {3}×{4}  ·  采集 {0:F1} ms  ·  分析 {1:F1} ms",
                    (double)grabMs/frames,(double)analysisMs/frames,method,area.Width,area.Height);
            }
            if(Engine.Stage==ShuffleStage.Ended)return new ShuffleUpdate(Engine.Status,true);
            previous=area;Hidden=false;waiting=null;
            if(!redraw && ready==Ready && ms-lastPost<(Ready?400:90))return null;
            lastPost=ms;
            return new ShuffleUpdate(Engine,area,timing,method);
        }
    }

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
        void Post(ShuffleUpdate value,bool priority=false) {
            if(value==null || stopped || ui.HasShutdownStarted)return;
            if(!priority && !value.Done && Interlocked.Exchange(ref outstanding,1)!=0)return;
            ui.BeginInvoke(new Action(delegate {
                if(!priority)Interlocked.Exchange(ref outstanding,0);
                if(!stopped)deliver(value);
            }));
        }
        void Work() {
            var timer=Stopwatch.StartNew();
            var flow=new ShuffleFlow();
            while(!stopped && !ui.HasShutdownStarted) {
                try {
                    using(var capture=new ShuffleCapture()) {
                        long switchAfter=0;
                        while(!stopped && !ui.HasShutdownStarted) {
                            long tick=timer.ElapsedMilliseconds;
                            ScreenRect area;string reason;
                            var region=flow.Region;
                            if(!capture.TryGrab(out area,out reason,!region.IsEmpty,region)) {
                                Post(flow.Suspend(reason,capture.HasIssue),true);
                                Thread.Sleep(flow.Tracking?55:140);continue;
                            }
                            bool wasHidden=flow.Hidden,ready=flow.Ready;
                            long received=timer.ElapsedMilliseconds;
                            var update=flow.Accept(capture.Pixels,capture.Width,capture.Height,capture.Rows,
                                area,region,received,capture.Method,received-tick);
                            Post(update,flow.Hidden || wasHidden || ready!=flow.Ready);
                            if(update!=null && update.Done)return;
                            if(flow.Hidden) {
                                if(!wasHidden)switchAfter=received+1500;
                                if(received>=switchAfter) {
                                    capture.SwitchSource(area);
                                    switchAfter=received+2000;
                                }
                                Thread.Sleep(80);continue;
                            }
                            int left=flow.Engine.SampleInterval-(int)(timer.ElapsedMilliseconds-tick);
                            if(left>0)Thread.Sleep(left);
                        }
                    }
                } catch(Exception ex) {
                    if(stopped || ui.HasShutdownStarted)return;
                    Debug.WriteLine(ex);
                    Post(flow.Suspend("正在重新连接游戏画面",true),true);
                    Thread.Sleep(300);
                }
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
