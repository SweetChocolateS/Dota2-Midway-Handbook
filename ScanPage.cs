using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using Microsoft.Win32;

namespace MidwayAtlas {
public partial class Atlas {
    ShotScanner scanner;
    ShotScanner.Result pending;
    readonly HashSet<string> checkedScan=new HashSet<string>();
    Button scanButton,scanAccept,scanCancel,scanFile,scanPaste,scanMerge,scanReplace;
    readonly Button[] scanFilters=new Button[4];
    bool scanning,readingShot,replaceCategory;
    int scanFilter,scanRequest;
    Grid scanPane,scanLayout;
    StackPanel scanEmpty,scanItems;
    ScrollViewer scanScroll;
    TextBlock scanTitle,scanStatus,scanNote,scanLabel,scanHelp,scanChange;
    Image scanPreview;
    Grid scanWarning;
    TextBlock scanWarningText;
    Button scanWarningOK;
    bool ScanWarningOpen {get{return scanWarning!=null&&scanWarning.Visibility==Visibility.Visible;}}
    void ToggleScan(){
        if(scanning&&!ToolOpen){CloseScan();return;}
        OpenScan();scanPaste.Focus();
    }
    void OpenScan(){
        LeaveTool();
        DismissScanWarning();
        if(scanning)return;
        if(!collecting)ToggleCollection();
        if(scanPane==null)BuildScan();
        scanning=true;readingShot=false;scanRequest++;
        album.Visibility=Visibility.Collapsed;scanPane.Visibility=Visibility.Visible;
        UpdateHeader();
        if(pending!=null){
            ScanSummary();
            footer.Text="截图识别    /    保留了上次预览与勾选    ·    尚未导入";
            scanPaste.Focus();return;
        }
        scanPreview.Source=null;
        ResetScan("可粘贴截图、拖入图片，或选择本机图片文件。");
        scanPaste.Focus();
    }
    void CloseScan(){
        if(!scanning)return;
        scanRequest++;scanning=false;readingShot=false;
        DismissScanWarning();
        scanPane.Visibility=Visibility.Collapsed;album.Visibility=Visibility.Visible;
        UpdateHeader();
        pending=null;checkedScan.Clear();scanItems.Children.Clear();scanPreview.Source=null;
        RefreshAlbum(false);scanButton.Focus();
    }
    static bool HasClipboardShot(){
        try{return Clipboard.ContainsImage()||Clipboard.ContainsData("PNG")||Clipboard.ContainsData("image/png")||Clipboard.ContainsFileDropList();}catch{return false;}
    }
    void ScanDrag(object sender,DragEventArgs e){
        if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
        e.Effects=readingShot?DragDropEffects.None:DragDropEffects.Copy;e.Handled=true;
    }
    void ScanDrop(object sender,DragEventArgs e){
        if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
        e.Handled=true;
        if(readingShot){e.Effects=DragDropEffects.None;return;}
        string[] paths;
        try{paths=e.Data.GetData(DataFormats.FileDrop) as string[];}
        catch(System.Runtime.InteropServices.ExternalException){
            RejectScan("无法读取拖入的文件。请点“选择图片”，重新打开截图。");return;
        }
        if(paths==null||paths.Length!=1){RejectScan("一次只能识别一张截图。请重新拖入一张完整的成就截图。");return;}
        ReadShot(paths[0],null);
    }
    void SelectShot(){
        if(readingShot)return;
        var dlg=new OpenFileDialog{Title="选择迷乱奇境成就截图",Filter="截图文件|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff",Multiselect=false};
        if(dlg.ShowDialog(this)==true)ReadShot(dlg.FileName,null);
    }
    void PasteShot(){
        if(readingShot){scanChange.Text="正在识别，请稍后再粘贴。";return;}
        try{PasteData(Clipboard.GetDataObject());}
        catch(System.Runtime.InteropServices.ExternalException){
            RejectScan("剪贴板正在使用中，请稍后再按 Ctrl + V。");
        }
    }
    static BitmapSource PngFromClipboard(IDataObject data,string format){
        try{
            if(!data.GetDataPresent(format,false))return null;
            object payload=data.GetData(format,false);
            var bytes=payload as byte[];
            var input=bytes==null?payload as Stream:new MemoryStream(bytes,false);
            if(input==null||!input.CanRead||!input.CanSeek||input.Length==0||input.Length>80000000)return null;
            long saved=input.Position;
            try{
                input.Position=0;
                var result=BitmapFrame.Create(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                if(!result.IsFrozen)result.Freeze();
                return result;
            }finally{input.Position=saved;}
        }catch(Exception){return null;} // Some snipping tools publish a second, valid bitmap.
    }
    void PasteData(IDataObject data){
        if(readingShot)return;
        OpenScan();
        try{
            if(data!=null){
                var image=PngFromClipboard(data,"PNG")??PngFromClipboard(data,"image/png");
                if(image==null&&data.GetDataPresent(DataFormats.Bitmap,true))
                    image=data.GetData(DataFormats.Bitmap,true) as BitmapSource;
                if(image!=null){
                    if(!image.IsFrozen)image=(BitmapSource)image.GetAsFrozen();
                    ReadShot(null,image);return;
                }
                if(data.GetDataPresent(DataFormats.FileDrop,true)){
                    var paths=data.GetData(DataFormats.FileDrop,true) as string[];
                    if(paths!=null&&paths.Length==1){ReadShot(paths[0],null);return;}
                }
            }
            RejectScan("剪贴板里没有可读取的单张截图。请用 Win + Shift + S 截取完整图标区，再按 Ctrl + V。");
        }catch(Exception){RejectScan("无法读取剪贴板，请稍后再试或从文件导入。");}
    }
    void SetScanBusy(bool busy){
        readingShot=busy;
        scanPaste.IsEnabled=scanFile.IsEnabled=scanLayout.IsEnabled=scanMerge.IsEnabled=!busy;
        scanReplace.IsEnabled=!busy&&pending!=null&&pending.Unresolved==0;
        scanAccept.IsEnabled=!busy&&pending!=null;
        scanAccept.Opacity=scanAccept.IsEnabled?1:.45;
    }
    async void ReadShot(string path,BitmapSource bitmap){
        if(readingShot)return;
        OpenScan();
        // Keep the last editable preview intact until a replacement is ready.
        SetScanBusy(true);
        scanChange.Foreground=C(Amber);
        scanChange.Text=pending==null?"正在本机识别图标和完成状态…":"正在识别新截图，成功后将替换当前预览。";
        int generation=++scanRequest;
        try{
            if(scanner==null)scanner=new ShotScanner(db,Picture);
            var engine=scanner;
            var result=await Task.Run(()=>{
                if(bitmap==null)bitmap=ShotScanner.Read(path);
                return engine.Scan(bitmap);
            });
            if(!scanning||generation!=scanRequest)return;
            ShowResult(result,bitmap);
        }catch(Exception ex){
            if(scanning&&generation==scanRequest)RejectScan(ex is InvalidDataException?ex.Message:
                "无法读取这张图片。请检查文件是否完整，或改用游戏原始 PNG 截图。");
        }finally{
            if(generation==scanRequest)SetScanBusy(false);
        }
    }
    // Keep the warning inside the app so an always-on-top window cannot
    // obscure it. Dismissal only returns to the scan page and never commits.
    void BuildScanWarning(){
        scanWarning=G();scanWarning.Visibility=Visibility.Collapsed;
        scanWarning.Background=C("#B3070C12");
        System.Windows.Controls.Panel.SetZIndex(scanWarning,100);
        At(root,scanWarning,1);
        var content=Stack();
        var heading=Stack(true);
        var mark=T("!",23,"#FFCF83",true);mark.HorizontalAlignment=HorizontalAlignment.Center;
        var icon=B(mark,"#453627","#E7AB59",20);
        icon.Width=icon.Height=36;icon.Margin=M(0,0,13,0);
        heading.Children.Add(icon);heading.Children.Add(T("截图识别失败",21,White,true));
        content.Children.Add(heading);
        scanWarningText=Wrap("",15,"#E2E8ED");scanWarningText.Margin=M(0,16,0,20);
        content.Children.Add(scanWarningText);
        var actions=G(null,new[]{-1.0,106});
        At(actions,T("本次未导入，收集进度未改变。",13,Teal));
        scanWarningOK=Btn("确定",DismissScanWarning,"确定，返回截图识别");
        scanWarningOK.MinHeight=38;scanWarningOK.FontSize=15;scanWarningOK.FontWeight=FontWeights.SemiBold;
        scanWarningOK.Background=C("#5B4026");scanWarningOK.Foreground=C("#FFE0A4");
        scanWarningOK.BorderBrush=C("#E7AB59");At(actions,scanWarningOK,0,1);
        content.Children.Add(actions);
        var card=B(content,"#1D2832","#DFA654",10,M(26,23,26,22));
        card.Width=456;card.VerticalAlignment=VerticalAlignment.Center;
        card.HorizontalAlignment=HorizontalAlignment.Center;
        Label(card,"截图识别失败");At(scanWarning,card);
    }
    void RejectScan(string reason){
        OpenScan();
        if(pending==null)ResetScan(reason);
        else{
            ScanSummary();
            reason+="\n\n已保留上一张截图和手动勾选，可继续核对。";
        }
        scanWarningText.Text=reason;
        AutomationProperties.SetHelpText(scanWarningOK,"截图识别失败。"+reason+" 收集进度未改变。");
        scanPane.IsEnabled=false;
        scanWarning.Visibility=Visibility.Visible;
        scanWarningOK.Focus();
    }
    void DismissScanWarning(){
        if(!ScanWarningOpen)return;
        scanWarning.Visibility=Visibility.Collapsed;
        scanPane.IsEnabled=true;
        if(scanning)scanPaste.Focus();
    }
    void BuildScan(){
        scanPane=G(new[]{61.0,-1,61});scanPane.Margin=M(17,5,17,5);At(root,scanPane,1);
        var line=G(null,new[]{-1.0,137,108,80});At(scanPane,line);
        scanTitle=T("识别成就截图",20,White,true);At(line,scanTitle);
        scanPaste=Btn("粘贴  Ctrl + V",PasteShot,"粘贴截图");scanPaste.Margin=M(0,0,8,0);At(line,scanPaste,0,1);
        scanFile=Btn("选择图片",SelectShot);scanFile.Margin=M(0,0,8,0);At(line,scanFile,0,2);
        scanCancel=Btn("返回",CloseScan,"取消截图识别");At(line,scanCancel,0,3);
        scanLayout=G(null,new[]{-.39,12,-.61});At(scanPane,scanLayout,1);
        var side=G(new[]{42.0,-1,90});side.Margin=M(12,2,12,8);At(scanLayout,B(side,Side,Line,7));
        scanLabel=T("",14,White,true);At(side,scanLabel);
        scanPreview=new Image{Stretch=Stretch.Uniform,Margin=M(5,5,5,5),MaxHeight=1800};
        RenderOptions.SetBitmapScalingMode(scanPreview,BitmapScalingMode.HighQuality);
        var stage=G();At(stage,scanPreview);At(side,B(stage,"#11191F",Line,6),1);
        scanEmpty=Stack();scanEmpty.VerticalAlignment=VerticalAlignment.Center;At(stage,scanEmpty);
        var img=Stack(true);img.HorizontalAlignment=HorizontalAlignment.Center;
        foreach(var id in new[]{"map.axe","item_dc_apex","item_dark_carnival_relic_arctic_coat"}){
            var art=Pic(id,47,40);art.Margin=M(4,3,4,3);img.Children.Add(art);
        }
        scanEmpty.Children.Add(img);
        var drop=T("拖入一张成就截图",15,Teal,true);drop.Margin=M(0,10,0,6);drop.HorizontalAlignment=HorizontalAlignment.Center;scanEmpty.Children.Add(drop);
        var types=T("PNG  /  JPG  /  BMP  /  TIFF",11,Muted);types.HorizontalAlignment=HorizontalAlignment.Center;scanEmpty.Children.Add(types);
        scanHelp=Wrap("",12,Muted);scanHelp.LineHeight=18;At(side,scanHelp,2);
        var area=G(new[]{50.0,35,-1,54});area.Margin=M(13,1,10,6);At(scanLayout,B(area,Panel,Line,7),0,2);
        scanStatus=Wrap("",15,White);scanStatus.LineHeight=21;scanStatus.FontWeight=FontWeights.SemiBold;At(area,scanStatus);
        var tabs=Stack(true);At(area,tabs,1);
        for(int i=0;i<4;i++){
            int n=i;
            var tab=CompactButton("",()=>{scanFilter=n;RenderScan();});
            tab.Padding=M(7,3,7,3);tab.Margin=M(0,0,5,0);
            scanFilters[i]=tab;tabs.Children.Add(tab);
        }
        scanItems=Stack();scanItems.SizeChanged+=(sender,e)=>ResizeScan();
        scanScroll=Scroll(scanItems,"截图识别清单");scanScroll.Margin=M(0,6,0,2);At(area,scanScroll,2);
        scanNote=Wrap("",12,Muted);scanNote.LineHeight=17;At(area,scanNote,3);
        var bottom=G(null,new[]{94.0,108,-1,132});At(scanPane,bottom,2);
        scanMerge=CompactButton("只补勾",()=>{replaceCategory=false;ScanSummary();});scanMerge.Margin=M(0,0,6,0);At(bottom,scanMerge);
        scanReplace=CompactButton("按截图同步",()=>{replaceCategory=true;ScanSummary();});At(bottom,scanReplace,0,1);
        scanChange=Wrap("",12,Muted);scanChange.Margin=M(12,0,8,0);scanChange.LineHeight=18;At(bottom,scanChange,0,2);
        scanAccept=Btn("确认导入",CommitScan);scanAccept.MinHeight=35;Chosen(scanAccept,true);At(bottom,scanAccept,0,3);
        BuildScanWarning();
    }
    void ResizeScan(){
        foreach(var g in scanItems.Children.OfType<UniformGrid>()){
            int n=Math.Max(2,(int)(scanItems.ActualWidth/165));
            if(g.Columns!=n)g.Columns=n;
        }
    }
    void ResetScan(string info){
        SetScanBusy(false);
        // Switching to another tool cancels only the in-flight read.
        if(pending!=null){
            ScanSummary();
            footer.Text="新截图识别已取消    /    保留上次预览与勾选    ·    尚未导入";
            return;
        }
        scanPreview.Source=null;replaceCategory=false;checkedScan.Clear();
        scanTitle.Text="识别成就截图";scanLabel.Text="英雄通关   /   古董   /   纪念品";
        scanEmpty.Visibility=Visibility.Visible;
        scanHelp.Text="用 Win + Shift + S 截取完整浮窗或全部彩色和灰色图标。请用原图，避免缩小或拉伸。";
        scanStatus.Text="如何识别还差哪些？";scanItems.Children.Clear();
        foreach(var t in scanFilters)t.Visibility=Visibility.Collapsed;
        var guide=new[]{
            new[]{"01    英雄通关","木偶王或更高难度。前两行各 15 位，第三行还有 1 位。彩色头像表示已通关。"},
            new[]{"02    打造古董","自动识别 12 至 15 列。请截全 26 格，含灰色占位。打造任意 22 件即可达标。"},
            new[]{"03    收集纪念品","截全 16 行图标，含最后一行的 4 个。可裁掉标题和外框。共用图标的项目会提示复核。"}
        };
        foreach(var part in guide){
            var box=Stack();box.Children.Add(T(part[0],14,Teal,true));var body=Wrap(part[1],13,Muted);body.Margin=M(0,4,0,2);box.Children.Add(body);
            var b=B(box,"#202B34",Line,5,M(12,10,12,10));b.Margin=M(0,0,5,9);scanItems.Children.Add(b);
        }
        scanNote.Text="只在本机处理，截图不会上传或另存。识别结果可在导入前修改。";
        scanMerge.Visibility=scanReplace.Visibility=Visibility.Hidden;
        scanChange.Text=info;Grid.SetColumn(scanChange,0);Grid.SetColumnSpan(scanChange,3);
        scanChange.Foreground=C(Amber);
        scanAccept.Content="确认导入";
        footer.Foreground=C(Muted);footer.Text="截图识别    /    尚未更改任何记录";scanScroll.ScrollToTop();
    }
    Collectible ScanObject(string id){return pending.Kind==ShotScanner.Heroes?victories[id]:collectionIndex[id];}
    void ShowResult(ShotScanner.Result result,BitmapSource src){
        var preview=new CroppedBitmap(src,new Int32Rect(result.X,result.Y,result.W,Math.Min(result.H,src.PixelHeight-result.Y)));
        pending=result;
        scanEmpty.Visibility=Visibility.Collapsed;
        scanPreview.Source=preview;
        checkedScan.Clear();checkedScan.UnionWith(result.Found);
        scanFilter=result.Colored==result.Candidates.Length?1:0;replaceCategory=false;
        bool hero=result.Kind==ShotScanner.Heroes;
        scanTitle.Text="核对识别结果   /   "+(hero?"英雄通关":result.Kind==1?"纪念品":"古董成就");
        scanLabel.Text="原图  ·  彩色图标 "+result.Colored+" 个";
        scanHelp.Text=result.Kind==2?"灰色图标是统一占位。缺项由 26 件成就候选扣除彩色古董得出。成就之外的 5 件中间件不受影响。":
            hero?"彩色头像表示已通关。只有木偶王或更高难度下的胜利计入这项记录。":
            "通用纪念品可由两位或更多英雄获得。英雄专属纪念品只会出现在一位英雄的池中。";
        scanNote.Text=result.Review.Count>0?"请在“待核”页核对金边项目，点击即可更正。共用图标的项目按排列顺序推断。确认后才保存。":
            "请与游戏进度对照。点击项目可切换勾选状态，导入后仍可撤销。";
        if(result.Unresolved>0)scanNote.Text="部分图标不够清晰，缺项可能不完整。请核对金色项目，或重新截图。";
        scanNote.Foreground=C(result.Review.Count>0?Gold:Muted);
        scanMerge.Visibility=scanReplace.Visibility=Visibility.Visible;
        Grid.SetColumn(scanChange,2);Grid.SetColumnSpan(scanChange,1);
        SetScanBusy(false);
        footer.Text="识别预览    /    尚未写入进度    ·    返回或按 Esc 放弃";
        RenderScan();
    }
    void ScanSummary(){
        if(pending==null)return;
        int have=checkedScan.Count,need=pending.Candidates.Length,remaining=need-have;
        string unit=pending.Kind==3?" 位":" 件";
        int add=checkedScan.Count(id=>!collected.Contains(id));
        int remove=pending.Candidates.Count(id=>collected.Contains(id)&&!checkedScan.Contains(id));
        Chosen(scanMerge,!replaceCategory);Chosen(scanReplace,replaceCategory);
        scanChange.Foreground=C(replaceCategory&&remove>0?Gold:Muted);
        scanChange.Text="新增 "+add+unit+(replaceCategory?"，取消 "+remove+unit+"。仅同步当前类别。":"，保留已有勾选。");
        scanAccept.Content=replaceCategory?"确认同步":"确认导入";
        scanStatus.Text=pending.Kind==2?"已打造 "+have+" 件  ·  "+(have>=db.antiqueGoal?"成就已达标":"还需从 "+remaining+" 件中任选 "+(db.antiqueGoal-have)+" 件"):
            (pending.Kind==3?"已通关 ":"已收集 ")+have+" / "+need+"   ·   还差 "+remaining+unit;
        var names=new[]{(pending.Kind==3?"未通关 ":"未收集 ")+remaining,(pending.Kind==3?"已通关 ":"已收集 ")+have,"待核 "+pending.Review.Count,"全部 "+need};
        for(int i=0;i<4;i++){
            var b=scanFilters[i];b.Content=names[i];Label(b,names[i]);
            b.Visibility=i==2&&pending.Review.Count==0?Visibility.Collapsed:Visibility.Visible;Chosen(b,scanFilter==i);
        }
    }
    void RenderScan(){
        if(pending==null)return;
        ScanSummary();scanItems.Children.Clear();scanScroll.ScrollToTop();
        var list=pending.Candidates.Where(id=>scanFilter==3||(scanFilter==2?pending.Review.Contains(id):checkedScan.Contains(id)==(scanFilter==1)))
            .Select(ScanObject).OrderBy(c=>c.Souvenir&&c.Owners.Count==1?1:0).ThenBy(c=>c.Name,alphabet);
        foreach(var group in list.GroupBy(c=>c.Souvenir?(c.Owners.Count==1?"英雄专属纪念品":"通用纪念品"):c.Character!=null?"英雄":"古董")){
            var title=T(group.Key+"  ·  "+group.Count(),13,Muted,true);title.Margin=M(1,6,0,6);scanItems.Children.Add(title);
            var tiles=new UniformGrid{Columns=3,Margin=M(0,0,4,5)};scanItems.Children.Add(tiles);
            foreach(var c in group){
                var b=CompactButton("",()=>{});b.Padding=M(6,3,5,3);b.Margin=M(1,1,4,4);b.MinHeight=42;
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                var g=G(null,new[]{22.0,38,-1});var check=T("",12,Teal,true);
                var tick=B(check,"#121921",Soft,3);tick.Width=16;tick.Height=16;
                check.HorizontalAlignment=HorizontalAlignment.Center;tick.HorizontalAlignment=HorizontalAlignment.Left;At(g,tick);
                var picture=Pic(c.Id,32,27);picture.HorizontalAlignment=HorizontalAlignment.Left;At(g,picture,0,1);
                var name=Wrap(c.Name,12,White);name.LineHeight=16;At(g,name,0,2);
                b.Content=g;Label(b,"核对 "+c.Name);b.ToolTip=c.Name+(c.Souvenir&&c.Owners.Count==1?"  ·  "+c.Owners.First().name+"专属":"");
                Action paint=()=>{
                    bool yes=checkedScan.Contains(c.Id);check.Text=yes?"✓":"";
                    b.Background=C(yes?"#233F3B":"#202B34");tick.BorderBrush=C(yes?Teal:Soft);
                    b.BorderBrush=C(pending.Review.Contains(c.Id)?Gold:yes?"#3E6359":Line);
                    AutomationProperties.SetHelpText(b,yes?"已勾选":"未勾选");
                };
                paint();b.Click+=(sender,e)=>{
                    if(!checkedScan.Add(c.Id))checkedScan.Remove(c.Id);
                    if(scanFilter<2){
                        var offset=scanScroll.VerticalOffset;RenderScan();scanScroll.ScrollToVerticalOffset(offset);
                    }else{paint();ScanSummary();}
                };
                tiles.Children.Add(b);
            }
        }
        if(scanItems.Children.Count==0)scanItems.Children.Add(T("当前筛选下没有项目。",14,Muted));
        ResizeScan();
    }
    void CommitScan(){
        if(!scanning||ToolOpen||ScanWarningOpen||pending==null||readingShot)return;
        var next=new HashSet<string>(collected);
        if(replaceCategory&&pending.Unresolved==0)next.ExceptWith(pending.Candidates);
        next.UnionWith(checkedScan);
        bool changed=!next.SetEquals(collected);
        if(changed&&!StoreMarks(next,false)){scanChange.Text=collectionStore.Error;scanChange.Foreground=C(Amber);return;}
        int kind=pending.Kind;
        filterKind=kind;filterState=1;filterHero=null;focusId=null;subtype=0;fullAlbum=false;
        suspendSearch=true;albumSearch.Clear();suspendSearch=false;
        CloseScan();RefreshAlbum(true);
        footer.Text=changed?"已导入截图    ·    当前显示剩余项目    ·    按 Ctrl + Z 可撤销本次导入":"进度没有变化    ·    当前显示剩余项目";
        undoButton.Focus();
    }
}
}

