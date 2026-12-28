using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class ContinuityChecks {
    // Exercise WPF controls and the real failed-read path without using the
    // system clipboard, a screenshot file, or the user's collection store.
    static void CheckScanPreview(Window window) {
        var oldContext=SynchronizationContext.Current;
        var store=window.GetType().GetField("collectionStore",B);
        var marks=window.GetType().GetField("collected",B);
        object oldStore=store.GetValue(window), oldMarks=marks.GetValue(window);
        string folder=Path.Combine(Path.GetTempPath(),"MidwayScan-"+Guid.NewGuid().ToString("N"));
        try {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(window.Dispatcher));
            store.SetValue(window,New("CollectionStore",folder));
            Call(window,"OpenScan");
            var preview=(Image)Get(window,"scanPreview");
            var accept=(Button)Get(window,"scanAccept");
            var sync=(Button)Get(window,"scanReplace");
            var tiny=BitmapSource.Create(8,8,96,96,PixelFormats.Bgra32,null,new byte[256],32);
            tiny.Freeze();
            var ids=(string[])Get(Get(window,"db"),"achievementAntiques");
            Func<int,object> result=unresolved=>{
                var r=New("ShotScanner+Result");
                var type=r.GetType();
                type.GetField("Kind").SetValue(r,2);
                type.GetField("Candidates").SetValue(r,ids);
                type.GetField("Colored").SetValue(r,1);
                type.GetField("Unresolved").SetValue(r,unresolved);
                type.GetField("W").SetValue(r,8);
                type.GetField("H").SetValue(r,8);
                ((HashSet<string>)Get(r,"Found")).Add(ids[0]);
                ((HashSet<string>)Get(r,"Review")).Add(ids[1]);
                return r;
            };
            var first=result(0);
            Call(window,"ShowResult",first,tiny);
            var source=preview.Source;
            var selected=(HashSet<string>)Get(window,"checkedScan");
            Click(((Button[])Get(window,"scanFilters"))[2]);
            var items=(StackPanel)Get(window,"scanItems");
            Click((Button)((UniformGrid)items.Children[1]).Children[0]);
            Click(sync);
            Func<bool> kept=()=>Get(window,"pending")==first && preview.Source==source &&
                selected.SetEquals(new[]{ids[0],ids[1]}) && (int)Get(window,"scanFilter")==2 &&
                (bool)Get(window,"replaceCategory") && (string)accept.Content=="确认同步";
            Call(window,"OpenPartyPage");
            Check(kept() && !(bool)Get(window,"scanning") && !(bool)Get(window,"collecting") &&
                (string)((Button)Get(window,"scanButton")).Content=="返回预览",
                "party hotkey opens the catalog without discarding unsaved progress");
            Click((Button)Get(window,"scanButton"));
            Check(kept() && (bool)Get(window,"scanning"),"return from party to pending screenshot edits");
            Call(window,"PasteData",new DataObject());
            Check(kept() && (bool)Get(window,"ScanWarningOpen") &&
                ((TextBlock)Get(window,"scanWarningText")).Text.Contains("保留"),
                "invalid paste preserves the edited preview and explains recovery");
            Click((Button)Get(window,"shuffleButton"));
            Check((bool)Get(window,"shuffleOpen") && !(bool)Get(window,"ScanWarningOpen"),
                "shuffle opens directly from scan error without starting live capture");
            Click((Button)Get(window,"scanButton"));
            Check(kept() && (bool)Get(window,"scanning") && !(bool)Get(window,"shuffleOpen") &&
                ((Grid)Get(window,"scanPane")).IsEnabled,"scan returns from shuffle with editable preview");
            Call(window,"ReadShot",null,tiny);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            while((bool)Get(window,"readingShot") && timer.ElapsedMilliseconds<8000)
                window.Dispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));
            Check(!(bool)Get(window,"readingShot") && (bool)Get(window,"ScanWarningOpen") && kept(),
                "unreadable second image preserves review filter, edits and sync mode");
            Call(window,"DismissScanWarning");
            // Cancel an actual queued replacement, then drain its stale callback.
            Call(window,"ReadShot",null,tiny);
            Call(window,"CommitScan");
            Check(!accept.IsEnabled && !sync.IsEnabled && !Directory.Exists(folder),
                "cannot import during a replacement read");
            int request=(int)Get(window,"scanRequest");
            Call(window,"About");
            Call(window,"CloseAbout");
            window.Dispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));
            Check((int)Get(window,"scanRequest")>request && !(bool)Get(window,"ScanWarningOpen") && kept() && accept.IsEnabled && sync.IsEnabled && !(bool)Get(window,"readingShot"),
                "switching pages cancels only the new scan");
            var next=result(1);
            Call(window,"ShowResult",next,tiny);
            Call(window,"PasteData",new DataObject());
            Call(window,"DismissScanWarning");
            Check(Get(window,"pending")==next && preview.Source!=source && selected.SetEquals(new[]{ids[0]}) &&
                (int)Get(window,"scanFilter")==0 && !(bool)Get(window,"replaceCategory") &&
                !sync.IsEnabled && accept.IsEnabled,"new result replaces edits and keeps merge-only restrictions on failure");
            var retired=(Button)((UniformGrid)items.Children[1]).Children[0];
            var oldFilter=((Button[])Get(window,"scanFilters"))[3];
            Call(window,"CloseScan");
            Click(retired);Click(oldFilter);
            Check((int)Get(window,"scanFilter")==0&&selected.Count==0,"retired scan controls ignore late clicks");
            Check(Get(window,"pending")==null && preview.Source==null && selected.Count==0 &&
                ((HashSet<string>)marks.GetValue(window)).Count==0 && !Directory.Exists(folder),
                "explicit exit discards preview without saving progress");
        } finally {
            SynchronizationContext.SetSynchronizationContext(oldContext);
            store.SetValue(window,oldStore);
            marks.SetValue(window,oldMarks);
            if((bool)Get(window,"collecting") && !(bool)Get(window,"scanning"))Call(window,"ToggleCollection");
        }
    }
}
