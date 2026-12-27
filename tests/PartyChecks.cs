// Feed known off-screen HUDs through the shipped executable. No desktop,
// clipboard, network, game installation, or player records are required.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class ContinuityChecks {
    const BindingFlags PartyStatic=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    static BitmapSource PartyImage(Window window,object[] team,int w,int h,int local,int mask,int dpi) {
        var canvas=new DrawingVisual();
        double scale=h/1080.0, x=160;
        using(var dc=canvas.RenderOpen()) {
            dc.DrawRectangle(Brushes.Black,null,new Rect(0,0,w,h));
            for(int i=0;i<4;i++) {
                double width=i==local?103.68:76.8;
                if((mask&(1<<i))!=0) {
                    var image=(BitmapSource)Call(window,"Picture",Get(team[i],"name"));
                    dc.DrawImage(image,new Rect(Math.Round(x*scale),Math.Round(7*scale),
                        Math.Round(scale*width),Math.Round(scale*width*9/16)));
                }
                x+=width-2;
            }
        }
        var rendered=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        rendered.Render(canvas);
        if(dpi==96)return rendered;
        byte[] raw=new byte[4*w*h];rendered.CopyPixels(raw,4*w,0);
        return BitmapSource.Create(w,h,dpi,dpi,PixelFormats.Bgra32,null,raw,4*w);
    }
    static object PartyImageResult(BitmapSource src) {
        return app.GetType("MidwayAtlas.PartyReader",true).GetMethod("Picture",PartyStatic)
            .Invoke(null,new object[]{null,src});
    }
    static string[] PartyIds(object result) {return (string[])Get(result,"Ids");}
    static object PartySample(string a,string b,string c,string d) {
        object item=New("PartyResult");string[] ids=PartyIds(item);
        new[]{a,b,c,d}.CopyTo(ids,0);
        for(int i=0;i<4;i++)if(ids[i]!=null)((double[])Get(item,"Scores"))[i]=.96;
        return item;
    }
    static void CheckVotes() {
        var votes=New("PartyReader+Votes");
        var first=PartySample("a","b","c","d");
        Check(Call(votes,"Add",first)==null && Call(votes,"Best")==null,
            "one live frame cannot settle a roster");
        var confirmed=Call(votes,"Add",first);
        Check(confirmed!=null && PartyIds(confirmed).SequenceEqual(PartyIds(first)),
            "two matching live frames settle immediately");
        votes=New("PartyReader+Votes");
        for(int i=0;i<2;++i){
            Call(votes,"Add",PartySample("a",null,"c","d"));
            Call(votes,"Add",PartySample("a","b",null,"d"));
        }
        Check(PartyIds(Call(votes,"Best")).SequenceEqual(PartyIds(first)),
            "a moving tooltip can reveal complementary twice-supported slots");
        votes=New("PartyReader+Votes");
        for(int i=0;i<2;++i){
            Call(votes,"Add",PartySample("a","b",null,null));
            Call(votes,"Add",PartySample(null,null,"c","d"));
        }
        Check(PartyIds(Call(votes,"Best")).Count(id=>id!=null)==2,
            "disjoint frame fragments cannot manufacture a complete party");
        votes=New("PartyReader+Votes");
        for(int i=0;i<2;++i){
            Call(votes,"Add",PartySample("a","b","c",null));
            Call(votes,"Add",PartySample("a","b","x",null));
        }
        Check(PartyIds(Call(votes,"Best")).SequenceEqual(new[]{"a","b",null,null}),
            "split votes leave the contested slot empty");
    }
    static void CheckPartyCaptureGeometry(Window window,object[] team,MethodInfo read) {
        var dxgi=app.GetType("MidwayAtlas.ShuffleDuplication",true);
        var descriptor=Activator.CreateInstance(dxgi.GetNestedType("OutputDesc",BindingFlags.NonPublic));
        var monitor=new IntPtr(33);
        var area=new System.Drawing.Rectangle(-3840,-488,3840,2160);
        var names=new[]{"Left","Top","Right","Bottom","Attached","Rotation","Monitor"};
        var values=new object[]{area.Left,area.Top,area.Right,area.Bottom,1,1,monitor};
        for(int i=0;i<names.Length;i++)
            descriptor.GetType().GetField(names[i],B).SetValue(descriptor,values[i]);
        var matches=dxgi.GetMethod("Matches",PartyStatic);
        Check((bool)matches.Invoke(null,new object[]{descriptor,area,monitor}) &&
              !(bool)matches.Invoke(null,new object[]{descriptor,area,new IntPtr(99)}) &&
              !(bool)matches.Invoke(null,new object[]{descriptor,new System.Drawing.Rectangle(0,0,3840,2160),monitor}),
            "negative screen coordinates work and other outputs are rejected");
        var crop=app.GetType("MidwayAtlas.ShuffleCapture",true).GetMethod("PartyRows",PartyStatic);
        foreach(var dims in new[]{new[]{1366,768,1366,768},new[]{3840,2160,1920,1080},new[]{3440,1440,2580,1080}}) {
            var full=new System.Drawing.Size(dims[0],dims[1]);
            var small=new System.Drawing.Size(dims[2],dims[3]);
            var top=new System.Drawing.Rectangle(0,0,small.Width,(int)crop.Invoke(null,new object[]{small.Height}));
            var copy=New("ShuffleCapture+BoardSample",full,small,top);
            var src=(System.Drawing.Rectangle)Get(copy,"Source");
            int pitch=(src.Width*4+255)/256*256+64;
            byte[] staging=new byte[pitch*src.Height];
            var image=PartyImage(window,team,full.Width,full.Height,0,15,96);
            image.CopyPixels(new Int32Rect(src.X,src.Y,src.Width,src.Height),staging,pitch,0);
            byte[] imageData=new byte[4*top.Width*top.Height];
            var handle=System.Runtime.InteropServices.GCHandle.Alloc(staging,System.Runtime.InteropServices.GCHandleType.Pinned);
            try{Call(copy,"Copy",handle.AddrOfPinnedObject(),imageData,pitch);}
            finally{handle.Free();Call(copy,"Clear");}
            var party=read.Invoke(null,new object[]{imageData,small.Width,small.Height,top.Height});
            if(!PartyIds(party).SequenceEqual(team.Select(h=>(string)Get(h,"id"))) || (int)Get(party,"Local")!=0)
                throw new Exception("Strided screen transfer "+full);
        }
        Check(true,"padded graphics rows and top-strip resampling at 1366x768, 3840x2160 and 3440x1440");
    }
    static void CheckPartyPaste(Window window,object[] group) {
        var old=System.Threading.SynchronizationContext.Current;
        try {
            System.Threading.SynchronizationContext.SetSynchronizationContext(
                new System.Windows.Threading.DispatcherSynchronizationContext(window.Dispatcher));
            var image=PartyImage(window,group,1280,720,0,15,144);
            var encoded=new PngBitmapEncoder();
            encoded.Frames.Add(BitmapFrame.Create(image));
            var stream=new System.IO.MemoryStream();
            encoded.Save(stream);
            var png=new DataObject();png.SetData("PNG",stream,false);
            var fallback=new DataObject();fallback.SetData("PNG",new byte[]{0,0,0},false);
            fallback.SetData(DataFormats.Bitmap,image);
            foreach(var input in new[]{png,fallback}) {
                Call(window,"PastePartyData",input);
                var timer=System.Diagnostics.Stopwatch.StartNew();
                while(Get(window,"partyJob")!=null && timer.ElapsedMilliseconds<8000)
                    window.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{}));
                if(Get(window,"partyJob")!=null || Get(window,"partyMessage")!=null ||
                   !((Array)Get(window,"squad")).Cast<object>().SequenceEqual(group))
                    throw new Exception("Async party paste: "+Get(window,"partyMessage"));
                Call(window,"ReturnToAll");
            }
            Check(stream.Position==stream.Length,"clipboard PNG stream position restored and broken PNG falls back to bitmap");
            stream.Dispose();
            Call(window,"PastePartyData",new DataObject());
            Check(((string)Get(window,"partyMessage")).Contains("剪贴板") &&
                  ((Array)Get(window,"squad")).Cast<object>().SequenceEqual(group),
                  "invalid pasted data keeps the last team with a reason");
            Call(window,"ReturnToAll");
            Call(window,"PastePartyData",fallback);
            Call(window,"CancelParty");
            Click((Button)Get(window,"gTab"));
            window.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{}));
            Check(Get(window,"partyJob")==null && Get(window,"page").ToString()=="Gear",
                "canceling an image load releases the job and respects page navigation");
            Click((Button)Get(window,"hTab"));
            Call(window,"ReturnToAll");
        } finally {System.Threading.SynchronizationContext.SetSynchronizationContext(old);}
    }
    static void CheckParty(Window window) {
        var heroes=((Array)Get(Get(window,"db"),"heroes")).Cast<object>().ToArray();
        var match=app.GetType("MidwayAtlas.PartyMatcher",true);
        var available=(string[])match.GetProperty("HeroIds",PartyStatic).GetValue(null,null);
        Check(available.Length==31 && new HashSet<string>(available).SetEquals(heroes.Select(h=>(string)Get(h,"id"))),
            "all 31 catalog heroes have portrait signatures");
        var read=match.GetMethod("Read",PartyStatic);
        Check((int)Get(read.Invoke(null,new object[]{new byte[128],1920,1080,324}),"Count")==0,
            "incomplete frame data is rejected before sampling");
        CheckVotes();
        // Width and height in pixels, local slot, and metadata DPI.
        int[,] dims={{640,360,0,96},{1280,960,-1,120},{1366,768,0,144},{1920,1080,2,96},
            {2560,1080,1,96},{3840,2160,-1,96},{3840,1080,0,96},{1280,800,3,192}};
        for(int n=0;n<dims.GetLength(0);n++) {
            object[] four=Enumerable.Range(0,4).Select(k=>heroes[(n*4+k)%heroes.Length]).ToArray();
            var img=PartyImage(window,four,dims[n,0],dims[n,1],dims[n,2],15,dims[n,3]);
            var roster=Get(PartyImageResult(img),"Team");
            if(roster==null || !PartyIds(roster).SequenceEqual(four.Select(h=>(string)Get(h,"id"))) ||
               (int)Get(roster,"Local")!=dims[n,2])
                throw new Exception("Party HUD "+n+" got "+(roster==null?"null":string.Join(",",PartyIds(roster))));
        }
        Check(true,"embedded portraits in 8 layouts from 360p to 4K, 4:3 to 32:9, 96 to 192 image DPI");
        object[] group=new[]{heroes[12],heroes[5],heroes[25],heroes[22]};
        // The settings pane in 1600x900 covers the right edge of slot 2
        // and leaves only a thin top strip of the following two portraits.
        var overlay=new DrawingVisual();
        var replay=PartyImage(window,group,1600,900,-1,15,96);
        using(var dc=overlay.RenderOpen()) {
            dc.DrawImage(replay,new Rect(0,0,1600,900));
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(25,29,33)),null,new Rect(245,20,1100,860));
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(44,47,52)),new Pen(Brushes.Gray,1),new Rect(258,33,248,33));
        }
        var covered=new RenderTargetBitmap(1600,900,96,96,PixelFormats.Pbgra32);
        covered.Render(overlay);
        var edge=Get(PartyImageResult(covered),"Team");
        Check(edge!=null && PartyIds(edge).SequenceEqual(new[]{"kunkka","dawnbreaker",null,null}) &&
              (int)Get(edge,"Local")==-1,"a panel crossing the second portrait leaves exactly two visible allies");
        CheckPartyCaptureGeometry(window,group,read);
        CheckPartyPaste(window,group);
        foreach(int mask in new[]{0,1,2,4,8}) {
            if(Get(PartyImageResult(PartyImage(window,group,1280,720,0,mask,96)),"Team")!=null)
                throw new Exception("A lone portrait should not imply a party");
        }
        Check(true,"blank screens and every lone-portrait position are rejected");
        Click((Button)Get(window,"hTab"));
        var nav=(ListBox)Get(window,"nav");
        var title=(TextBlock)Get(window,"partyTitle");
        var list=(StackPanel)Get(window,"partyCards");
        var complete=PartyImageResult(PartyImage(window,group,1600,900,0,15,96));
        var missing=PartyImageResult(PartyImage(window,group,1600,900,0,5,96));
        Check(title.Text=="本局英雄" && nav.Items.Count==31 && nav.Visibility==Visibility.Visible,
            "entry is next to the full hero catalog");
        ((TextBox)Get(window,"query")).Text="莉娜";
        Call(window,"ApplyParty",complete);
        Check((bool)Get(window,"PartyVisible") && title.Text=="重新识别" && list.Children.Count==4 &&
            nav.Visibility==Visibility.Collapsed && Get(window,"hero")==group[0] &&
            ((Array)Get(window,"squad")).Cast<object>().SequenceEqual(group),
            "a previous catalog search cannot hide the four new heroes or change their order");
        Func<ListBox,IEnumerable<string>> ids=box=>box.Items.Cast<ListBoxItem>().Select(row=>(string)Get(row.Tag,"id"));
        foreach(int width in new[]{1220,780}) {
            var root=(Grid)Get(window,"root");
            int height=width==780?430:715;
            root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
            for(int i=0;i<4;i++) {
                var h=group[i];
                var stack=(StackPanel)((Border)list.Children[i]).Child;
                Click((Button)stack.Children[0]);
                var links=(Grid)((Border)stack.Children[1]).Child;
                Button[] buttons=links.Children.OfType<Button>().ToArray();
                if(Get(window,"hero")!=h || buttons.Length!=3)throw new Exception("Card navigation "+i);
                Click(buttons[0]);
                var antiques=(string[])Get(h,"antiques");
                if((string)Get(Get(window,"current"),"kind")!="antique" ||
                    !new HashSet<string>(antiques).SetEquals(ids((ListBox)Get(window,"pool"))))
                    throw new Exception("Antique shortcut "+i);
                Click(buttons[1]);
                if((string)Get(Get(window,"current"),"kind")!="gear" ||
                    !((string[])Get(h,"gear")).SequenceEqual(ids((ListBox)Get(window,"gearPool"))))
                    throw new Exception("Gear shortcut "+i);
                Click(buttons[2]);
                var shown=((IDictionary)Get(window,"tiles")).Keys.Cast<object>().Select(s=>(string)Get(s,"id"));
                if(!(bool)Get(window,"souvenirView") || (bool)Get(window,"openingOnly") ||
                    !new HashSet<string>((IEnumerable<string>)Get(h,"Souvenirs")).SetEquals(shown))
                    throw new Exception("Souvenir shortcut "+i);
                Click((Button)Get(window,"onlyButton"));
                ((TextBox)Get(window,"souvenirSearch")).Text="测试筛选";
            }
            root.UpdateLayout();
            var view=(ScrollViewer)Get(window,"partyView");
            Check(view.ScrollableHeight<1 && list.Children.Count==4,
                "four cards and all twelve category shortcuts usable at "+width+" x "+height);
        }
        Call(window,"FailParty","未找到队伍头像。");
        Check(((TextBlock)Get(window,"dirCount")).Text.Contains("上次") &&
              ((Array)Get(window,"squad")).Cast<object>().SequenceEqual(group),
            "failed retry labels the previous roster and retains it");
        Call(window,"ApplyParty",missing);
        var partial=((Array)Get(window,"squad")).Cast<object>().ToArray();
        Check(partial.SequenceEqual(new[]{group[0],null,group[2],null}) &&
              TextOf(list).Contains("补选第 2 位") && TextOf(list).Contains("补选第 4 位"),
            "partial read never fills gaps with old teammates");
        Click((Button)Get(window,"iTab"));
        Check(((Button)Get(window,"partyButton")).Visibility==Visibility.Collapsed && nav.Visibility==Visibility.Visible,
            "antique index returns to its normal navigation");
        Click((Button)Get(window,"hTab"));
        Check((bool)Get(window,"PartyVisible") && list.Children.Count==4,"return to a retained team");
        Click((Button)Get(window,"partyAll"));
        Check(!(bool)Get(window,"PartyVisible") && title.Text=="本局英雄" && nav.Items.Count==31 &&
              nav.Visibility==Visibility.Visible,"return to the full hero list");
        Call(window,"ShowSquad",0);
        Call(window,"Switch",Get(window,"page"),Get(heroes[0],"name"));
        Check(!(bool)Get(window,"PartyVisible") && Get(window,"hero")==heroes[0],
            "a cross-link to a non-party hero leaves squad navigation");
        Call(window,"Switch",Get(window,"page"),"水晶室女");
    }
}
