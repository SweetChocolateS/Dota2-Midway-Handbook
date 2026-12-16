// Standalone regression test. Compile with ShuffleCapture.cs and System.Drawing.dll.
// Never link this test into the handbook. It substitutes the process name for
// this test process only. No game is started and TryGrab is never called.
using System;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using RealProcess = System.Diagnostics.Process;

namespace MidwayAtlas {
    // Same namespace as ShuffleCapture so its Process reference binds to this
    // test double. Window identity and ownership are handled by Windows.
    sealed class Process : IDisposable {
        readonly RealProcess self;
        internal static string Name = "dota2";
        internal static bool FailLookup;

        Process(RealProcess instance) { self = instance; }
        public static Process GetProcessById(int pid) {
            var instance = RealProcess.GetCurrentProcess();
            if (pid != instance.Id) {
                instance.Dispose();
                throw new Exception("Unexpected process ID in fixture");
            }
            if (FailLookup) {
                instance.Dispose();
                throw new Win32Exception(5);
            }
            return new Process(instance);
        }
        public string ProcessName { get { return Name; } }
        // Kept so this test can also run against the original capture source.
        public IntPtr MainWindowHandle { get { return self.MainWindowHandle; } }
        public void Dispose() { self.Dispose(); }
    }

    static class ForegroundChecks {
        const uint NoActivateToolWindow = 0x08000080;
        const uint VisiblePopup = 0x90000000;
        const uint GW_OWNER = 4;
        [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern IntPtr CreateWindowExW(uint ex, string cls, string title,
            uint style, int x, int y, int w, int h, IntPtr owner, IntPtr menu,
            IntPtr instance, IntPtr param);
        [DllImport("user32.dll", SetLastError=true)]
        static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint command);

        static readonly MethodInfo isGame = typeof(ShuffleCapture).GetMethod("IsGame",
            BindingFlags.NonPublic | BindingFlags.Instance, null, new[]{typeof(IntPtr)}, null);
        static int passed,failed;
        static void Check(bool ok,string label) {
            Console.WriteLine((ok?"PASS ":"FAIL ")+label);
            if(ok)passed++;else failed++;
        }
        static bool Accept(ShuffleCapture capture,IntPtr hwnd) {
            return (bool)isGame.Invoke(capture,new object[]{hwnd});
        }
        static IntPtr AddWindow(IntPtr owner) {
            var hwnd=CreateWindowExW(NoActivateToolWindow,"STATIC","Offscreen check",
                VisiblePopup,-30000,-30000,3,3,owner,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            if(hwnd==IntPtr.Zero)throw new Win32Exception();
            if(!IsWindowVisible(hwnd) || GetWindow(hwnd,GW_OWNER)!=owner) {
                DestroyWindow(hwnd);
                throw new Exception("Invalid window fixture");
            }
            return hwnd;
        }
        static void CloseWindow(ref IntPtr hwnd) {
            if(hwnd==IntPtr.Zero)return;
            if(!DestroyWindow(hwnd))throw new Win32Exception();
            hwnd=IntPtr.Zero;
        }

        static int Main() {
            IntPtr a=IntPtr.Zero,b=IntPtr.Zero,popup=IntPtr.Zero;
            try {
                a=AddWindow(IntPtr.Zero);
                b=AddWindow(IntPtr.Zero);
                using(var self=RealProcess.GetCurrentProcess()) {
                    // Put the .NET main HWND first to reproduce the original bug.
                    if(self.MainWindowHandle==b){var swap=a;a=b;b=swap;}
                    if(self.MainWindowHandle!=a)throw new Exception("Unexpected main window");
                }
                popup=AddWindow(a);
                using(var capture=new ShuffleCapture()) {
                    Check(!Accept(capture,IntPtr.Zero),"null HWND rejected");
                    Check(Accept(capture,a),"main game window accepted");
                    Check(!Accept(capture,popup),"owned popup in same process rejected");
                    Check(Accept(capture,b),"second unowned window accepted before main HWND changes");
                    CloseWindow(ref popup);
                    CloseWindow(ref a);
                    Check(Accept(capture,b),"unchanged second HWND still accepted after first closes");
                    Check(!Accept(capture,IntPtr.Zero),"null HWND rejected after a positive match");
                }
                using(var capture=new ShuffleCapture()) {
                    Process.Name="ForegroundChecks";
                    Check(!Accept(capture,b),"non-game process rejected");
                    Process.Name="DoTa2";
                    Check(Accept(capture,b),"negative result not cached for same HWND and PID");
                }
                using(var capture=new ShuffleCapture()) {
                    Check(Accept(capture,b),"case-insensitive process name accepted");
                    Process.Name="ForegroundChecks";
                    Thread.Sleep(1150);
                    Check(!Accept(capture,b),"positive result expires after one second");
                }
                using(var capture=new ShuffleCapture()) {
                    Process.Name="dota2";
                    Process.FailLookup=true;
                    Check(!Accept(capture,b),"failed process lookup rejected");
                    Process.FailLookup=false;
                    Check(Accept(capture,b),"temporary lookup failure recovers immediately");
                    var closed=b;
                    CloseWindow(ref b);
                    Check(!Accept(capture,closed),"destroyed window rejected even after positive match");
                }
                Console.WriteLine(passed+" foreground checks passed, "+failed+" failed");
                return failed==0?0:1;
            } finally {
                CloseWindow(ref popup);
                CloseWindow(ref b);
                CloseWindow(ref a);
            }
        }
    }
}
