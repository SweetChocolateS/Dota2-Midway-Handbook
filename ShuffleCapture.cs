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

        readonly object gate = new object();
        IntPtr memoryDC, bitmap, previous, address;
        IntPtr checkedWindow;
        uint checkedPid;
        bool gameWindow, disposed, haveImage, legacyDpi;

        internal bool TryGrab(out Rectangle client, out string reason) {
            lock (gate) {
                client = Rectangle.Empty;
                if (disposed) { reason = "采集已关闭"; return false; }
                IntPtr oldDpi = IntPtr.Zero;
                try {
                    // Match desktop pixels even when secondary screens use a different DPI.
                    if (!legacyDpi) {
                        try { oldDpi = SetThreadDpiAwarenessContext(new IntPtr(-3)); }
                        catch (EntryPointNotFoundException) { legacyDpi = true; }
                    }
                    IntPtr window = GetForegroundWindow();
                    if (!IsGame(window)) return Fail("等待 Dota 2 回到前台", out reason);
                    Rectangle area;
                    if (!ReadBounds(window, out area))
                        return Fail("请将游戏窗口完整显示在桌面内", out reason);

                    double scale = Math.Min(1.0, Math.Min(1280.0 / area.Width, 800.0 / area.Height));
                    int width = Math.Max(1, (int)Math.Round(area.Width * scale));
                    int height = Math.Max(1, (int)Math.Round(area.Height * scale));
                    IntPtr screen = GetDC(IntPtr.Zero);
                    if (screen == IntPtr.Zero) return Fail("暂时无法获取屏幕", out reason);
                    try {
                        if (!Prepare(screen, width, height))
                            return Fail("无法创建画面缓冲区", out reason);
                        if (GetForegroundWindow() != window)
                            return Fail("游戏已切出", out reason);
                        // Plain SRCCOPY. We don't request capture of layered overlay windows.
                        bool ok = width == area.Width && height == area.Height
                            ? BitBlt(memoryDC, 0, 0, width, height, screen, area.X, area.Y, SrcCopy)
                            : StretchBlt(memoryDC, 0, 0, width, height, screen, area.X, area.Y,
                                         area.Width, area.Height, SrcCopy);
                        if (!ok || !GdiFlush()) {
                            ReleaseSurface();
                            return Fail("采集失败，请尝试无边框窗口", out reason);
                        }
                    } finally { ReleaseDC(IntPtr.Zero, screen); }

                    // Alt+Tab, minimization or resizing during BitBlt invalidates this frame.
                    Rectangle now;
                    if (GetForegroundWindow() != window || !ReadBounds(window, out now) || now != area)
                        return Fail("等待游戏画面稳定", out reason);
                    Marshal.Copy(address, Pixels, 0, Pixels.Length);
                    haveImage = true;
                    client = area;
                    reason = null;
                    return true;
                } finally {
                    if (oldDpi != IntPtr.Zero) SetThreadDpiAwarenessContext(oldDpi);
                }
            }
        }

        bool Fail(string message, out string reason) {
            if (haveImage) {
                Array.Clear(Pixels, 0, Pixels.Length);
                haveImage = false;
            }
            reason = message;
            return false;
        }

        bool IsGame(IntPtr window) {
            uint pid;
            if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out pid) == 0 || pid == 0)
                return false;
            if (window == checkedWindow && pid == checkedPid) return gameWindow;
            try {
                using (Process app = Process.GetProcessById((int)pid)) {
                    gameWindow = String.Equals(app.ProcessName, "dota2", StringComparison.OrdinalIgnoreCase)
                        && app.MainWindowHandle == window;
                }
                checkedWindow = window;
                checkedPid = pid;
                return gameWindow;
            } catch (ArgumentException) { return false; }
              catch (InvalidOperationException) { return false; }
              catch (Win32Exception) { return false; }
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

        bool Prepare(IntPtr screen, int width, int height) {
            if (bitmap != IntPtr.Zero && Width == width && Height == height) return true;
            ReleaseSurface();
            byte[] buffer = new byte[width * height * 4];
            memoryDC = CreateCompatibleDC(screen);
            if (memoryDC == IntPtr.Zero) return false;
            BitmapInfo info = new BitmapInfo {
                size = 40, width = width, height = -height, planes = 1, depth = 32
            }; // BI_RGB, top down. At 32 bits per pixel every row is already DWORD aligned.
            bitmap = CreateDIBSection(screen, ref info, 0, out address, IntPtr.Zero, 0);
            if (bitmap != IntPtr.Zero && address != IntPtr.Zero)
                previous = SelectObject(memoryDC, bitmap);
            if (previous == IntPtr.Zero || previous == new IntPtr(-1)
                || SetStretchBltMode(memoryDC, 3 /* COLORONCOLOR */) == 0) {
                ReleaseSurface();
                return false;
            }
            Width = width;
            Height = height;
            Pixels = buffer;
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
                ReleaseSurface();
                if (haveImage) Array.Clear(Pixels, 0, Pixels.Length);
                Pixels = null;
                Width = Height = 0;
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
