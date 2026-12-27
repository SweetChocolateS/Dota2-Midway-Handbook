using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RectI=System.Drawing.Rectangle;

namespace MidwayAtlas {
    // Each run owns a capture context. It shares neither frames nor state
    // with an ongoing shuffle session or the achievement scanner.
    internal static class PartyReader {
        internal sealed class Outcome {
            internal PartyResult Team;
            internal string Message;
            internal string Source;
            internal bool InGame;
        }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int command);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,uint command);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out Box rect);
        [StructLayout(LayoutKind.Sequential)] struct Box { public int Left,Top,Right,Bottom; }
        delegate bool Visit(IntPtr hwnd,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(Visit visit,IntPtr data);

        internal static bool IsFront(IntPtr window) {
            return window!=IntPtr.Zero && window==GetForegroundWindow();
        }
        internal static bool IsGameFront() {
            uint pid;
            if(GetWindowThreadProcessId(GetForegroundWindow(),out pid)==0 || pid==0)return false;
            try {
                using(var p=Process.GetProcessById((int)pid))
                    return string.Equals(p.ProcessName,"dota2",StringComparison.OrdinalIgnoreCase);
            } catch(ArgumentException) {} catch(InvalidOperationException) {}
              catch(System.ComponentModel.Win32Exception) {}
            return false;
        }
        // Only activate a visible, unowned top-level window owned by dota2.
        // ShuffleCapture verifies the foreground process again at every read.
        internal static bool BringGameForward() {
            if(IsGameFront())return true;
            var ids=new HashSet<uint>();
            foreach(var p in Process.GetProcessesByName("dota2"))
                using(p)ids.Add((uint)p.Id);
            if(ids.Count==0)return false;
            IntPtr best=IntPtr.Zero;
            long largest=-1;
            EnumWindows(delegate(IntPtr h,IntPtr unused) {
                uint id;
                Box box;
                if(GetWindowThreadProcessId(h,out id)==0 || !ids.Contains(id) ||
                   !IsWindowVisible(h) || GetWindow(h,4)!=IntPtr.Zero || !GetClientRect(h,out box))return true;
                long size=(long)(box.Right-box.Left)*(box.Bottom-box.Top);
                if(size>largest){largest=size;best=h;}
                return true;
            },IntPtr.Zero);
            if(best==IntPtr.Zero)return false;
            uint check;
            if(GetWindowThreadProcessId(best,out check)==0 || !ids.Contains(check))return false;
            if(IsIconic(best))ShowWindowAsync(best,9); // SW_RESTORE
            SetForegroundWindow(best);
            return true;
        }

        // Two independent frames normally settle the team. A partial reading
        // is used only when its slots are supported by other frames of this
        // same attempt. Do not splice a new team into an older match.
        internal sealed class Votes {
            readonly List<PartyResult> samples=new List<PartyResult>();
            internal PartyResult Add(PartyResult now) {
                if(now==null || now.Count<2)return null;
                samples.Add(now);
                if(now.Complete && samples.Count(x=>x.SameTeam(now))>=2)return Best();
                return null;
            }
            static bool Compatible(PartyResult first,PartyResult second) {
                int shared=0;
                for(int i=0;i<4;i++) {
                    if(first.Ids[i]==null || second.Ids[i]==null)continue;
                    if(first.Ids[i]!=second.Ids[i])return false;
                    ++shared;
                }
                return shared>=2;
            }
            internal PartyResult Best() {
                if(samples.Count<2)return null;
                // Start with the group with the most supporting frames. A
                // single, apparently complete but conflicting frame loses.
                var best=samples.OrderByDescending(s=>samples.Count(x=>Compatible(s,x)))
                    .ThenByDescending(s=>s.Count).ThenByDescending(s=>s.Scores.Sum()).First();
                var group=samples.Where(s=>Compatible(best,s)).ToArray();
                var result=new PartyResult{Fit=best.Fit};
                for(int i=0;i<4;i++) {
                    // Fill a gap only from overlapping, compatible evidence
                    // in this capture, e.g. after a floating tooltip moves.
                    var votes=group.Where(s=>s.Ids[i]!=null).GroupBy(s=>s.Ids[i])
                        .OrderByDescending(g=>g.Count()).FirstOrDefault();
                    if(votes==null || votes.Count()<2 ||
                       votes.Count()<=samples.Count(s=>s.Ids[i]!=null && s.Ids[i]!=votes.Key))continue;
                    result.Ids[i]=votes.Key;
                    result.Scores[i]=votes.Max(s=>s.Scores[i]);
                    if(votes.Count(s=>s.Local==i)>votes.Count()/2)result.Local=i;
                }
                return result.Count>=2?result:null;
            }
        }

        internal static Outcome Live(CancellationToken cancel) {
            var outcome=new Outcome();
            var timer=Stopwatch.StartNew();
            var votes=new Votes();
            int empty=0,frames=0;
            long since=-1,lastGood=-1;
            string issue=null;
            using(var grab=new ShuffleCapture()) {
                while(timer.ElapsedMilliseconds<7600 && !cancel.WaitHandle.WaitOne(80)) {
                    RectI area;
                    string reason;
                    if(!grab.TryParty(out area,out reason)) {
                        if(grab.HasIssue)issue=reason;
                        if(lastGood>=0 && timer.ElapsedMilliseconds-lastGood>500)break;
                        continue;
                    }
                    if(cancel.IsCancellationRequested)break;
                    outcome.InGame=true;
                    lastGood=timer.ElapsedMilliseconds;
                    if(since<0)since=lastGood;
                    ++frames;
                    var sample=PartyMatcher.Read(grab.Pixels,grab.Width,grab.Height,grab.Rows);
                    if(sample.Count==0)++empty;else empty=0;
                    outcome.Source=grab.Method+" · "+area.Width+" × "+area.Height;
                    outcome.Team=votes.Add(sample);
                    if(outcome.Team!=null)return outcome;
                    // Some drivers deliver only black frames during exclusive
                    // fullscreen transitions. Give both backends a chance.
                    if(empty==3 || empty==10)grab.SwitchSource(area);
                    if(lastGood-since>=2450 && frames>=5)break;
                }
            }
            cancel.ThrowIfCancellationRequested();
            outcome.Team=votes.Best();
            if(outcome.Team==null) {
                outcome.Message=outcome.InGame ? "没看清队伍头像。请让游戏左上角的四个头像完整显示后重试。" :
                    issue ?? "请切回 Dota 2 后按 Ctrl + Alt + F7，或导入对局截图。";
            }
            return outcome;
        }

        internal static Outcome Picture(string path,BitmapSource image) {
            if(image==null) {
                using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                    if(stream.Length>80000000)throw new InvalidDataException("请使用 80 MB 以内的对局截图。");
                    var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.None).Frames[0];
                    return Picture(null,frame);
                }
            }
            int w=image.PixelWidth,h=image.PixelHeight;
            if(w<320 || h<200)throw new InvalidDataException("图片太小，请导入完整的对局截图。");
            if(w>14000 || h>14000 || (long)w*h>48000000)throw new InvalidDataException("图片分辨率过高，请只保留游戏窗口。");
            double scale=Math.Min(1,Math.Min(4096.0/w,1080.0/h));
            BitmapSource source=image;
            if(scale<1)source=new TransformedBitmap(source,new ScaleTransform(scale,scale));
            w=source.PixelWidth;h=source.PixelHeight;
            if(source.Format!=PixelFormats.Bgr32 && source.Format!=PixelFormats.Bgra32)
                source=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
            int rows=ShuffleCapture.PartyRows(h);
            var pixels=new byte[4*w*rows];
            try {
                source.CopyPixels(new Int32Rect(0,0,w,rows),pixels,4*w,0);
                var team=PartyMatcher.Read(pixels,w,h,rows);
                return new Outcome {
                    Team=team.Count==0?null:team,
                    Message=team.Count>0?null:"未找到队伍头像。请导入包含左上角四个头像的完整游戏画面。",
                    Source="截图 · "+image.PixelWidth+" × "+image.PixelHeight
                };
            } finally {Array.Clear(pixels,0,pixels.Length);}
        }
    }
}
