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
        internal readonly string Text, PathReport;
        internal readonly Prize[] Marks;
        internal readonly bool Done, HasIssue;
        internal ShuffleUpdate(string text, bool done=false, bool issue=false, string pathReport=null) {
            Text=text; Done=done; HasIssue=issue; PathReport=pathReport;
        }
        internal ShuffleUpdate(ShuffleEngine e,ScreenRect client) {
            Client=client;Grid=e.Grid;Text=e.Status;PathReport=e.PathReport;
            if(e.Stage!=ShuffleStage.Ready)return;
            Marks=(Prize[])e.Prizes.Clone();
            for(int i=0;i<24;i++)if(e.Opened[i])Marks[i]=Prize.Unknown;
        }
    }

    // A successful screen copy can still be black. Sample the picture, ignoring
    // borders and alpha. Do not mistake a short fade for a persistent problem.
    internal sealed class ShuffleSignal {
        internal const string Fading="等待游戏画面亮起";
        internal const string Black="持续黑屏，请切换无边框窗口";
        long darkSince=-1;
        internal void Reset() { darkSince=-1; }
        internal string Inspect(byte[] pixels,int width,int height,long now) {
            int lit=0;
            for(int y=1;y<=18;y++)for(int x=1;x<=32;x++) {
                int p=4*((height*y/19)*width + width*x/33);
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
        void Post(ShuffleUpdate value) {
            if(stopped||ui.HasShutdownStarted)return;
            if(!value.Done && value.PathReport==null && Interlocked.Exchange(ref outstanding,1)!=0)return;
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
                    while(!stopped && timer.ElapsedMilliseconds<90000) {
                        long tick=timer.ElapsedMilliseconds;
                        ScreenRect area;string reason;
                        if(!capture.TryGrab(out area,out reason)) {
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
                        reason=signal.Inspect(capture.Pixels,capture.Width,capture.Height,timer.ElapsedMilliseconds);
                        if(reason!=null) {
                            if(engine.Stage!=ShuffleStage.Waiting) {
                                Post(new ShuffleUpdate("黑屏中断，本轮已停止标记",true,true));return;
                            }
                            Post(new ShuffleUpdate(reason,false,reason==ShuffleSignal.Black));Thread.Sleep(110);continue;
                        }
                        engine.Feed(capture.Pixels,timer.ElapsedMilliseconds);
                        if(engine.Stage==ShuffleStage.Lost) {
                            if(engine.PathReport!=null && capture.GameStillVisible()) {
                                Post(new ShuffleUpdate(engine,area));
                                long until=timer.ElapsedMilliseconds+2600;
                                while(!stopped && timer.ElapsedMilliseconds<until && capture.GameStillVisible())
                                    Thread.Sleep(50);
                            }
                            Post(new ShuffleUpdate(engine.Status,true,false,engine.PathReport));return;
                        }
                        if(tick-lastPost>=90) {
                            Post(new ShuffleUpdate(engine,area));lastPost=tick;
                        }
                        int delay=engine.Stage==ShuffleStage.Waiting?110:
                            engine.Stage==ShuffleStage.Ready?64:16;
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
            if(info.Marks!=null)DrawMarks(layer,info.Grid,info.Marks);
            return true;
        }
        internal static void DrawMarks(Canvas layer,ShuffleGrid g,Prize[] marks) {
            for(int i=0;i<24;i++) {
                var marker=Array.Find(Markers,m=>m.Kind==marks[i]);
                if(marker==null)continue;
                double s=g.ScaleY, r=g.Pitch[i]*.265;
                foreach(bool outline in new[]{true,false}) {
                    var ring=new Ellipse{Width=2*r,Height=2*r,Stroke=outline?Brushes.Black:marker.Tint,
                        StrokeThickness=(outline?3.5:2)*s,Opacity=outline ? .80 : 1};
                    Canvas.SetLeft(ring,g.X[i]-r);Canvas.SetTop(ring,g.Y[i]-r);
                    layer.Children.Add(ring);
                }
                var value=new TextBlock{Text=marker.Label,TextAlignment=TextAlignment.Center,
                    FontFamily=new FontFamily("Microsoft YaHei UI"),Foreground=Brushes.Black,
                    FontSize=10*s,FontWeight=FontWeights.Bold};
                var label=new Border{Child=value,Width=28*s,Background=marker.Tint,CornerRadius=new CornerRadius(3*s)};
                Canvas.SetLeft(label,g.X[i]-14*s);Canvas.SetTop(label,g.Y[i]+r-6*s);
                layer.Children.Add(label);
            }
        }
    }
}
