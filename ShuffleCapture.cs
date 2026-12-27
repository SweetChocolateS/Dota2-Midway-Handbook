using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace MidwayAtlas {
    // One worker consumes Pixels before calling TryGrab again. No frame backlog.
    internal sealed class ShuffleCapture : IDisposable {
        internal byte[] Pixels { get; private set; }
        internal int Width { get; private set; }
        internal int Height { get; private set; }
        internal int Rows { get; private set; }

        readonly object gate = new object();
        IntPtr memoryDC, bitmap, previous, address;
        int surfaceWidth,surfaceHeight;
        BoardSample board;
        BoardSample desktopSample;
        ShuffleDuplication desktop;
        Rectangle fallbackArea;
        string fallbackName="GDI";
        internal string Method {get; private set;}
        bool useFallback;
        IntPtr checkedWindow;
        uint checkedPid;
        long checkedAt;
        bool disposed, haveImage, legacyDpi;
        internal const string NotInFront = "等待 Dota 2 回到前台";
        internal bool HasIssue { get; private set; }
        string windowIssue;

        // Only cut at an exact multiple of the original vertical scale.
        // A rounded source height could move every sampling point by a pixel.
        internal static int BoardRows(int sourceHeight,int height) {
            int a=sourceHeight,b=height;
            while(b!=0) { int r=a%b; a=b; b=r; }
            return (height/a)*((3*a+4)/5);
        }

        // Read only the native pixels spanning the selected board. All indices
        // are derived in full-frame coordinates so a rounded crop cannot shift
        // the nearest-neighbour grid. Scratch storage holds at most one row.
        internal sealed class BoardSample {
            internal readonly Rectangle Target,Source;
            internal readonly Size Full,Scaled;
            readonly int[] columns,offsets,input,output;

            static int Sample(int pos,int src,int dst) {
                // COLORONCOLOR drops the last pixel when shrinking by one.
                return src==dst+1?pos:(int)(((2L*pos+1)*src)/(2L*dst));
            }
            internal BoardSample(Size full,Size scaled,Rectangle target) {
                Full=full;Scaled=scaled;Target=target;
                Source=Rectangle.FromLTRB(Sample(target.Left,full.Width,scaled.Width),
                    Sample(target.Top,full.Height,scaled.Height),
                    1+Sample(target.Right-1,full.Width,scaled.Width),
                    1+Sample(target.Bottom-1,full.Height,scaled.Height));
                columns=new int[target.Width];offsets=new int[target.Height];
                for(int x=0;x<columns.Length;x++)
                    columns[x]=Sample(x+target.Left,full.Width,scaled.Width)-Source.Left;
                for(int y=0;y<offsets.Length;y++)
                    offsets[y]=(Sample(y+target.Top,full.Height,scaled.Height)-Source.Top)*Source.Width*4;
                if(Source.Width!=Target.Width) {
                    input=new int[Source.Width];output=new int[target.Width];
                }
            }
            internal void Copy(IntPtr address,byte[] pixels,int stride=0) {
                int dest=(Target.Top*Scaled.Width+Target.Left)*4;
                int bytes=Target.Width*4;
                for(int y=0;y<offsets.Length;y++,dest+=Scaled.Width*4) {
                    IntPtr row=IntPtr.Add(address,stride==0?offsets[y]:offsets[y]/(4*Source.Width)*stride);
                    if(input==null)Marshal.Copy(row,pixels,dest,bytes);
                    else {
                        Marshal.Copy(row,input,0,input.Length);
                        for(int x=0;x<output.Length;x++)output[x]=input[columns[x]];
                        Buffer.BlockCopy(output,0,pixels,dest,bytes);
                    }
                }
            }
            internal void Clear() {
                if(input==null)return;
                Array.Clear(input,0,input.Length);Array.Clear(output,0,output.Length);
            }
        }

        internal bool TryGrab(out Rectangle client, out string reason,bool boardOnly=false,
                              Rectangle region=default(Rectangle)) {
            return GrabCore(out client,out reason,boardOnly,region,false);
        }

        // A separate short-lived capture instance for party detection. Keep
        // full client coordinates for DPI/layout, copy only the upper strip.
        internal bool TryParty(out Rectangle client, out string reason) {
            return GrabCore(out client,out reason,false,Rectangle.Empty,true);
        }
        internal static int PartyRows(int h) { return (h*3+9)/10; }
        bool GrabCore(out Rectangle client,out string reason,bool boardOnly,Rectangle region,bool party) {
            lock (gate) {
                client = Rectangle.Empty;
                HasIssue = false;
                if (disposed) { reason = "采集已关闭"; return false; }
                IntPtr oldDpi = IntPtr.Zero;
                try {
                    // Match desktop pixels even when secondary screens use a different DPI.
                    if (!legacyDpi) {
                        try { oldDpi = SetThreadDpiAwarenessContext(new IntPtr(-3)); }
                        catch (EntryPointNotFoundException) { legacyDpi = true; }
                    }
                    IntPtr window = GetForegroundWindow();
                    if (!IsGame(window)) return Fail(windowIssue, out reason,windowIssue!=NotInFront);
                    Rectangle area;
                    if (!ReadBounds(window, out area))
                        return Fail("请将游戏窗口完整显示在桌面内", out reason);
                    if (area.Width < 420 || area.Height < 250)
                        return Fail("游戏画面太小，请切回游戏主窗口", out reason);

                    double scale = party ? Math.Min(1.0, Math.Min(4096.0 / area.Width, 1080.0 / area.Height))
                                         : Math.Min(1.0, Math.Min(1280.0 / area.Width, 800.0 / area.Height));
                    int width = Math.Max(1, (int)Math.Round(area.Width * scale));
                    int height = Math.Max(1, (int)Math.Round(area.Height * scale));
                    int rows = party ? PartyRows(height) : boardOnly ? BoardRows(area.Height,height) : height;
                    int sourceRows = (int)(((long)rows*area.Height+(party?height/2:0))/height);
                    bool crop=boardOnly && !useFallback && region.Width>0 && region.Height>0 &&
                        region.Left>=0 && region.Top>=0 && region.Left<=width-region.Width &&
                        region.Top<=rows-region.Height && (long)area.Width*area.Height<=4096L*2160;
                    // Desktop Duplication accepts an exact display match only.
                    // In a smaller window stay with the client-only GDI copy.
                    if(area!=fallbackArea && (long)area.Width*area.Height<=4096L*2160) {
                        if(desktop==null)desktop=new ShuffleDuplication();
                        Rectangle target=crop?region:new Rectangle(0,0,width,rows);
                        if(desktopSample==null || desktopSample.Target!=target || desktopSample.Full!=area.Size) {
                            if(desktopSample!=null)desktopSample.Clear();
                            desktopSample=new BoardSample(area.Size,new Size(width,height),target);
                            ReleaseSurface();
                            if(Pixels!=null)Array.Clear(Pixels,0,Pixels.Length);
                            if(Width!=width || Height!=height)Pixels=new byte[width*height*4];
                            Width=width;Height=height;Rows=rows;haveImage=false;
                        }
                        bool active=Method=="DXGI";
                        for(int attempt=0;attempt<4;attempt++) {
                            if(!StillInFront(window))return Fail("游戏已切出",out reason,false);
                            bool timeout;
                            bool ok=desktop.TryRead(area,desktopSample,Pixels,out timeout);
                            Rectangle bounds;
                            if(!StillInFront(window) || !ReadBounds(window,out bounds) || bounds!=area)
                                return Fail("等待游戏画面稳定",out reason,false);
                            if(ok) {
                                Method="DXGI";haveImage=true;client=area;reason=null;
                                return true;
                            }
                            if(!timeout)break;
                        }
                        fallbackName="GDI ("+desktop.State+")";
                        ReleaseDesktop();
                        fallbackArea=area;
                        // Do not combine frames from different sources mid-path.
                        if(active && boardOnly) {
                            // Leave the fallback selected for the next grab.
                            // Fail() resets fallbackArea and would retry DXGI forever.
                            Method=null;haveImage=false;
                            reason="全屏采集暂不可用，正在切换采集方式";
                            HasIssue=true;return false;
                        }
                    }
                    if(!crop && board!=null) {board.Clear();board=null;}
                    if(crop && (board==null || board.Target!=region || board.Full!=area.Size)) {
                        if(board!=null)board.Clear();
                        board=new BoardSample(area.Size,new Size(width,height),region);
                        if(haveImage)Array.Clear(Pixels,0,Pixels.Length);
                    }
                    IntPtr screen = GetDC(IntPtr.Zero);
                    if (screen == IntPtr.Zero) return Fail("暂时无法获取屏幕", out reason);
                    try {
                        // Retry with the previous full-width route if the driver
                        // rejects native capture. Recheck focus before each copy.
                        while(true) {
                            Rectangle src=board!=null?board.Source:new Rectangle(0,0,area.Width,sourceRows);
                            int dw=board!=null?src.Width:width,dh=board!=null?src.Height:rows;
                            bool prepared=Prepare(screen,width,height,dw,board!=null || party?dh:height);
                            if(prepared) {
                                if(!StillInFront(window))return Fail("游戏已切出",out reason,false);
                                // Plain SRCCOPY excludes layered overlay windows.
                                bool ok=dw==src.Width && dh==src.Height
                                    ? BitBlt(memoryDC,0,0,dw,dh,screen,area.X+src.X,area.Y+src.Y,SrcCopy)
                                    : StretchBlt(memoryDC,0,0,dw,dh,screen,area.X,area.Y,
                                                 area.Width,sourceRows,SrcCopy);
                                if(ok && GdiFlush())break;
                                ReleaseSurface();
                            }
                            if(board==null)return Fail(prepared?"采集失败，请尝试无边框窗口":"无法创建画面缓冲区",out reason);
                            board.Clear();board=null;useFallback=true;
                        }
                    } finally { ReleaseDC(IntPtr.Zero, screen); }

                    // Alt+Tab, minimization or resizing during BitBlt invalidates this frame.
                    Rectangle now;
                    if (!StillInFront(window) || !ReadBounds(window, out now) || now != area)
                        return Fail("等待游戏画面稳定", out reason,false);
                    int bytes=width*rows*4;
                    if(rows<Rows)Array.Clear(Pixels,bytes,Pixels.Length-bytes);
                    Rows=rows;
                    if(board==null)Marshal.Copy(address, Pixels, 0, bytes);
                    else board.Copy(address,Pixels);
                    haveImage = true;
                    Method=fallbackName;
                    client = area;
                    reason = null;
                    return true;
                } finally {
                    if (oldDpi != IntPtr.Zero) SetThreadDpiAwarenessContext(oldDpi);
                }
            }
        }

        // A driver can report success while returning entirely black frames.
        // Retry the other backend without releasing the recognition state.
        internal void SwitchSource(Rectangle area) {
            bool preferGdi=Method=="DXGI";
            ReleaseDesktop();
            fallbackArea=preferGdi?area:Rectangle.Empty;
            fallbackName="GDI";
            Method=null;
        }

        void ReleaseDesktop() {
            if(desktop!=null){desktop.Dispose();desktop=null;}
            if(desktopSample!=null) {
                desktopSample.Clear();desktopSample=null;
                if(Pixels!=null)Array.Clear(Pixels,0,Pixels.Length);
            }
        }

        bool Fail(string message, out string reason, bool issue=true) {
            ReleaseDesktop();
            fallbackArea=Rectangle.Empty;Method=null;
            HasIssue = issue;
            if(board!=null)board.Clear();
            if (haveImage) {
                Array.Clear(Pixels, 0, Pixels.Length);
                haveImage = false;
            }
            reason = message;
            return false;
        }

        bool StillInFront(IntPtr window) {
            uint pid;
            return GetForegroundWindow() == window &&
                   GetWindowThreadProcessId(window, out pid) != 0 && pid == checkedPid;
        }

        bool IsGame(IntPtr window) {
            windowIssue = NotInFront;
            uint pid;
            if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out pid) == 0 || pid == 0)
                return false;
            // MainWindowHandle is a heuristic. The foreground render window can be
            // a different top-level window, particularly during mode switches.
            // Recheck ownership every time. Cache only successful identity checks.
            if (GetAncestor(window, 2 /* GA_ROOT */) != window ||
                GetWindow(window, 4 /* GW_OWNER */) != IntPtr.Zero) return false;
            long now = Stopwatch.GetTimestamp();
            if (window == checkedWindow && pid == checkedPid && now - checkedAt < Stopwatch.Frequency)
                return true;
            checkedWindow = IntPtr.Zero;
            checkedPid = 0;
            try {
                using (Process app = Process.GetProcessById((int)pid)) {
                    if (!String.Equals(app.ProcessName, "dota2", StringComparison.OrdinalIgnoreCase))
                        return false;
                }
                checkedWindow = window;
                checkedPid = pid;
                checkedAt = now;
                return true;
            } catch (ArgumentException) { return false; }
              catch (InvalidOperationException) { return false; }
              catch (Win32Exception) { windowIssue = "无法核对前台进程，请重试"; return false; }
        }

        static bool ReadBounds(IntPtr window, out Rectangle rect) {
            rect = Rectangle.Empty;
            NativeRect r;
            Point origin = Point.Empty;
            if (!IsWindowVisible(window) || IsIconic(window) || !GetClientRect(window, out r)
                || !ClientToScreen(window, ref origin)) return false;
            rect = new Rectangle(origin.X, origin.Y, r.right - r.left, r.bottom - r.top);
            if (rect.Width <= 0 || rect.Height <= 0) return false;
            Rectangle desktop = new Rectangle(GetSystemMetrics(76), GetSystemMetrics(77),
                                              GetSystemMetrics(78), GetSystemMetrics(79));
            return desktop.Contains(rect);
        }

        bool Prepare(IntPtr screen, int width, int height,int dibWidth,int dibHeight) {
            if (bitmap != IntPtr.Zero && Width == width && Height == height &&
                surfaceWidth==dibWidth && surfaceHeight==dibHeight) return true;
            ReleaseSurface();
            memoryDC = CreateCompatibleDC(screen);
            if (memoryDC == IntPtr.Zero) return false;
            BitmapInfo info = new BitmapInfo {
                size = 40, width = dibWidth, height = -dibHeight, planes = 1, depth = 32
            }; // BI_RGB, top down. At 32 bits per pixel every row is already DWORD aligned.
            bitmap = CreateDIBSection(screen, ref info, 0, out address, IntPtr.Zero, 0);
            if (bitmap != IntPtr.Zero && address != IntPtr.Zero)
                previous = SelectObject(memoryDC, bitmap);
            if (previous == IntPtr.Zero || previous == new IntPtr(-1)
                || SetStretchBltMode(memoryDC, 3 /* COLORONCOLOR */) == 0) {
                ReleaseSurface();
                return false;
            }
            surfaceWidth=dibWidth;surfaceHeight=dibHeight;
            if(Width!=width || Height!=height) {
                if(haveImage)Array.Clear(Pixels,0,Pixels.Length);
                Pixels=new byte[width*height*4];
                Rows=0;haveImage=false;
            }
            Width = width;
            Height = height;
            return true;
        }

        void ReleaseSurface() {
            if (memoryDC != IntPtr.Zero) {
                if (previous != IntPtr.Zero && previous != new IntPtr(-1)) SelectObject(memoryDC, previous);
                DeleteDC(memoryDC);
            }
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            memoryDC = bitmap = previous = address = IntPtr.Zero;
        }

        public void Dispose() {
            lock (gate) {
                if (disposed) return;
                disposed = true;
                ReleaseDesktop();
                ReleaseSurface();
                if(board!=null){board.Clear();board=null;}
                if (haveImage) Array.Clear(Pixels, 0, Pixels.Length);
                Pixels = null;
                Width = Height = Rows = 0;
                GC.SuppressFinalize(this);
            }
        }

        ~ShuffleCapture() { ReleaseSurface(); }

        const int SrcCopy = 0x00CC0020;
        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct BitmapInfo {
            public int size, width, height;
            public ushort planes, depth;
            public int compression, sizeImage, xPpm, yPpm, used, important, color;
        }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint command);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window, out NativeRect rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr window, ref Point origin);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info,
            uint usage, out IntPtr address, IntPtr mapping, uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int mode);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dc, int x, int y, int w, int h,
            IntPtr source, int sx, int sy, int rasterOp);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr dc, int x, int y, int w, int h,
            IntPtr source, int sx, int sy, int sw, int sh, int rasterOp);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    }
}
