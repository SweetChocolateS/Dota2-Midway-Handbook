using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Automation;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Windows.Shapes;

[assembly: AssemblyTitle("迷乱奇境手册")]
[assembly: AssemblyDescription("本局英雄识别、装备池与配方、纪念品、强化百科、强化模拟和收集进度")]
[assembly: AssemblyProduct("迷乱奇境手册")]
[assembly: AssemblyVersion("1.1.12.0")]
[assembly: AssemblyInformationalVersion("1.1.12")]

namespace MidwayAtlas {
public class Part { public string id {get;set;} public int qty {get;set;} public int cost {get;set;} }
public class Route { public Part[] ingredients {get;set;} public int scroll {get;set;} public int total {get;set;} }
public class Item {
    public string[] aliases {get;set;}
    public string id {get;set;} public string name {get;set;} public string english {get;set;}
    public string kind {get;set;} public int cost {get;set;} public string intro {get;set;}
    public string[] stats {get;set;} public Route[] routes {get;set;} public string note {get;set;}
    public bool Final { get { return kind=="antique" || kind=="gear"; } }
}
public class Hero {
    public string id {get;set;} public string name {get;set;} public string english {get;set;}
    public string attr {get;set;} public string attack {get;set;} public string[] aliases {get;set;}
    public string[] antiques {get;set;} public string[] gear {get;set;}
    public string[] mainPool {get;set;} public string[] flexPool {get;set;}
    public IEnumerable<string> Souvenirs {get{return mainPool.Concat(flexPool);}}
    public bool Has(string id){return antiques.Contains(id)||gear.Contains(id);}
}
public class Catalog {
    public Dictionary<string,AugmentPool> augmentPools {get;set;}
    public Dictionary<string,Augment[]> souvenirAugments {get;set;}
    public string[] achievementAntiques {get;set;} public int antiqueGoal {get;set;}
    public Souvenir[] souvenirs {get;set;}
    public Hero[] heroes {get;set;} public Item[] items {get;set;}
    public Dictionary<string,string> icons {get;set;} public string commit {get;set;}
    public int build {get;set;} public string verified {get;set;}
}
internal enum Page { Hero, Antique, Gear }
public partial class Atlas : Window {
    static readonly string AppVersion=typeof(Atlas).Assembly.GetName().Version.ToString(3);
    internal Catalog db;
    Dictionary<string,Item> index;
    readonly Dictionary<string,List<Item>> parents=new Dictionary<string,List<Item>>();
    Dictionary<string,BitmapSource> images = new Dictionary<string,BitmapSource>();
    static readonly Dictionary<string,SolidColorBrush> colors=new Dictionary<string,SolidColorBrush>();
    const string BG="#13191F", Side="#192128", Panel="#1B232B", Line="#35404B", Gold="#E1BB79", Muted="#A9B3BE", Soft="#8495A5", White="#F5F2EB", Teal="#83CABB";
    static readonly CultureInfo CN=CultureInfo.GetCultureInfo("zh-CN");
    Grid root, body, left, main, columns, banner, poolPane, gearPane, detailPane;
    Border headerBar;
    TextBlock placeholder, dirCount, poolHeading, gearHeading, footer;
    TextBlock actionHint;
    readonly System.Windows.Threading.DispatcherTimer hintTimer=new System.Windows.Threading.DispatcherTimer();
    TextBox query;
    Button hTab,iTab,gTab,pin,clear,aboutButton;
    ListBox nav,pool,gearPool;
    ScrollViewer detailScroll;
    StackPanel detail;
    bool updating=false, compactEntries=false, windowClosed;
    Page page;
    bool heroesMode { get { return page==Page.Hero; } }
    Hero hero;
    Item current;
    string lastGear="item_black_king_bar";
    string lastHero="水晶室女", lastItem="item_dc_spell_prism";
    readonly Stack<Tuple<Item,double>> history=new Stack<Tuple<Item,double>>();
    static SolidColorBrush C(string s) { SolidColorBrush b; if(!colors.TryGetValue(s,out b)){ b=(SolidColorBrush)new BrushConverter().ConvertFromString(s);b.Freeze();colors[s]=b; }return b; }
    static TextBlock T(string s,double size,string color=White,bool bold=false) {return new TextBlock{Text=s, FontSize=size,Foreground=C(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};}
    static TextBlock Wrap(string s,double size,string color=Muted){var t=T(s,size,color);t.TextWrapping=TextWrapping.Wrap;t.TextTrimming=TextTrimming.None;t.LineHeight=size*1.65;return t;}
    static Thickness M(double l=0,double t=0,double r=0,double b=0){return new Thickness(l,t,r,b);}
    static GridLength L(double x){return x<0?new GridLength(-x,GridUnitType.Star):new GridLength(x);}
    static Grid G(double[] rows=null,double[] cols=null){var g=new Grid();if(rows!=null)foreach(var n in rows)g.RowDefinitions.Add(new RowDefinition{Height=L(n)});if(cols!=null)foreach(var n in cols)g.ColumnDefinitions.Add(new ColumnDefinition{Width=L(n)});return g;}
    static void At(Grid g,UIElement e,int row=0,int col=0){Grid.SetRow(e,row);Grid.SetColumn(e,col);g.Children.Add(e);}
    static Border B(UIElement child,string bg=null,string line=null,double radius=0,Thickness? padding=null){return new Border{Child=child,Background=bg==null?null:C(bg),BorderBrush=line==null?null:C(line),BorderThickness=new Thickness(line==null?0:1),CornerRadius=new CornerRadius(radius),Padding=padding??new Thickness(0)};}
    static StackPanel Stack(bool horizontal=false){return new StackPanel{Orientation=horizontal?Orientation.Horizontal:Orientation.Vertical};}
    // Queued input can arrive after a tab switch or a rebuild of a list.
    // Follow logical parents so this also works before templates are applied.
    static bool ActiveControl(FrameworkElement owner,DependencyObject layer=null){
        if(!owner.IsEnabled)return false;
        for(DependencyObject node=owner;node!=null;node=LogicalTreeHelper.GetParent(node)){
            var window=node as Atlas;
            if(window!=null)return layer==null&&!window.windowClosed;
            var popup=node as System.Windows.Controls.Primitives.Popup;
            if(popup!=null)return layer==null&&popup.IsOpen;
            var element=node as UIElement;
            if(element!=null&&element.Visibility!=Visibility.Visible)return false;
            if(node==layer)return true;
        }
        return false;
    }
    static Button Btn(string text,Action action,string label=null){
        var b=new Button{Content=text,FontSize=13,VerticalAlignment=VerticalAlignment.Center,MinHeight=30};
        AutomationProperties.SetName(b,label??text);
        b.Click+=(s,e)=>{
            // Mark it handled so secondary handlers cannot edit a hidden page.
            if(!ActiveControl(b)){e.Handled=true;return;}
            action();
        };
        return b;
    }
    static Border Pill(string s,string fg=Gold,string bg="#342F28"){var p=B(T(s,11,fg,true),bg,null,3,M(7,3,7,3));p.VerticalAlignment=VerticalAlignment.Center;p.HorizontalAlignment=HorizontalAlignment.Left;return p;}
    static void Label(object element,string name){AutomationProperties.SetName((DependencyObject)element,name);}
    static string N(int x){return x.ToString("N0",CultureInfo.InvariantCulture);}
    static Stream Resource(string s){return Assembly.GetExecutingAssembly().GetManifestResourceStream(s);}
    static TData Data<TData>(string s){using(var stream=Resource(s))using(var reader=new StreamReader(stream)){return new JavaScriptSerializer{MaxJsonLength=8000000}.Deserialize<TData>(reader.ReadToEnd());}}
    BitmapSource Picture(string key) {
        string file; if(key==null||!db.icons.TryGetValue(key,out file))return null;
        BitmapSource cached;if(images.TryGetValue(file,out cached))return cached;
        using(var stream=Resource("art."+file)){if(stream==null)return null;var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.StreamSource=stream;b.EndInit();b.Freeze();images[file]=b;return b;}
    }
    Border Pic(string key,double w,double h){var b=B(null,"#303740","#414953",3);b.Width=w;b.Height=h;b.ClipToBounds=true;var img=Picture(key);if(img!=null){b.Background=new ImageBrush(img){Stretch=Stretch.UniformToFill};}else{var t=T("◇",Math.Max(12,h*0.52),Gold);t.HorizontalAlignment=HorizontalAlignment.Center;b.Child=t;} return b;}
    public Atlas() : this(null) {}
    internal Atlas(string collectionDirectory){
        db=Data<Catalog>("catalog.json");index=db.items.ToDictionary(x=>x.id);
        souvenirIndex=db.souvenirs.ToDictionary(x=>x.id);
        souvenirOwners=db.heroes.SelectMany(h=>h.Souvenirs.Select(id=>new {id,h})).ToLookup(x=>x.id,x=>x.h);
        foreach(var i in db.items)parents[i.id]=new List<Item>();
        foreach(var i in db.items)foreach(var p in i.routes.SelectMany(r=>r.ingredients).Select(p=>p.id).Distinct()) parents[p].Add(i);
        using(var stream=Resource("theme.xaml")) Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
        Title="迷乱奇境手册"; MinWidth=790;MinHeight=470;
        Width=Math.Min(1260,SystemParameters.WorkArea.Width);Height=Math.Min(810,SystemParameters.WorkArea.Height);
        WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=C(BG);FontFamily=new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        using(var stream=Resource("app.ico")){if(stream!=null)Icon=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);}
        root=G(new[]{70.0,-1,31});root.Background=C(BG);Content=root;Header();
        body=G(null,new[]{228.0,-1});At(root,body,1);Sidebar();
        main=G(new[]{125.0,-1});main.Margin=M(20,17,20,15);At(body,main,0,1);
        banner=new Grid{ClipToBounds=true};At(main,banner);
        columns=G(null,new[]{174.0,10,185,10,-1});columns.Margin=M(0,14,0,0);At(main,columns,1);
        poolPane=G(new[]{49.0,-1});At(columns,B(poolPane,Side,Line,7));
        poolHeading=T("候选古董",15,White,true);poolHeading.Margin=M(14,0);At(poolPane,poolHeading);pool=new ListBox{Margin=M(5,0,3,6)};Label(pool,"古董候选");At(poolPane,pool,1);
        gearPane=G(new[]{49.0,-1});At(columns,B(gearPane,Side,Line,7),0,2);
        gearHeading=T("普通成装候选",15,White,true);gearHeading.Margin=M(12,0);At(gearPane,gearHeading);gearPool=new ListBox{Margin=M(5,0,3,6)};Label(gearPool,"普通成装候选");At(gearPane,gearPool,1);
        detailPane=G();At(columns,B(detailPane,Panel,Line,7),0,4);
        detailScroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};At(detailPane,detailScroll);
        detail=Stack();detail.Margin=M(19,17,15,17);detailScroll.Content=detail;
        BuildSouvenirPane();BuildAugmentPane();
        var bottom=G(null,new[]{-1.0,245});bottom.Margin=M(15,0,16,0);
        footer=T("",11,Muted);At(bottom,footer);var stamp=T("v"+AppVersion+"   /   Build "+db.build+"   /   "+db.verified.Replace('-','.'),11,Soft);stamp.HorizontalAlignment=HorizontalAlignment.Right;At(bottom,stamp,0,1);var foot=B(bottom,"#11171D");foot.BorderThickness=M(0,1);foot.BorderBrush=C(Line);At(root,foot,2);
        actionHint=T("",12,Gold);actionHint.Background=C("#11171D");
        actionHint.Visibility=Visibility.Collapsed;actionHint.IsHitTestVisible=false;At(bottom,actionHint);
        hintTimer.Interval=TimeSpan.FromSeconds(3);hintTimer.Tick+=delegate{ClearHint();};
        root.PreviewMouseLeftButtonDown+=(s,e)=>ShowActionHint(e.GetPosition(root));
        nav.SelectionChanged+=(s,e)=>{if(!updating){var r=nav.SelectedItem as ListBoxItem;if(r!=null)SelectNavigation(r.Tag);}};
        pool.SelectionChanged+=(s,e)=>PoolSelected(pool);
        gearPool.SelectionChanged+=(s,e)=>PoolSelected(gearPool);
        query.TextChanged+=(s,e)=>{if(!updating)RefreshNav(null);}; query.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Down&&nav.SelectedItem!=null){((ListBoxItem)nav.SelectedItem).Focus();e.Handled=true;}};
        root.SizeChanged+=(s,e)=>{FitLayout(e.NewSize.Width,e.NewSize.Height); FitCollection(e.NewSize.Width,e.NewSize.Height);};
        InitCollection(collectionDirectory);
        simDirectory=collectionDirectory==null?SimSave.DefaultDirectory():System.IO.Path.Combine(collectionDirectory,"simulations");
        AllowDrop=true;PreviewDragOver+=ScanDrag;PreviewDrop+=ScanDrop;
        SourceInitialized+=delegate {RegisterPartyShortcut();};
        Closed+=delegate {
            windowClosed=true;
            ClearHint();ShutdownParty();ShutdownShuffle();
        };
        PreviewKeyDown+=Keys; Switch(Page.Hero,lastHero);
    }
    void FitLayout(double w,double h){
        bool narrow=w>0 && w<940,medium=w>0 && w<1120,shortWindow=h>0 && h<610;
        body.ColumnDefinitions[0].Width=L(narrow?156:(medium?172:208));main.Margin=narrow?M(8,9,8,9):(medium?M(12,12,12,12):M(17,15,17,15));
        main.RowDefinitions[0].Height=L(shortWindow?94:117);root.RowDefinitions[0].Height=L(shortWindow?57:70);
        FitAugments(narrow,medium,shortWindow);
        columns.Margin=M(0,shortWindow?9:14,0,0);bool show=heroesMode && hero!=null;
        double available=w-body.ColumnDefinitions[0].Width.Value-main.Margin.Left-main.Margin.Right;
        columns.ColumnDefinitions[0].Width=L(souvenirView?Math.Max(305,available-Math.Max(275,Math.Min(395,available*.335))-10):(show?(narrow?140:(medium?150:174)):0));
        columns.ColumnDefinitions[2].Width=L(!souvenirView&&show?(narrow?156:(medium?163:185)):0);
        columns.ColumnDefinitions[1].Width=columns.ColumnDefinitions[3].Width=L(show?(narrow?6:10):0);
        if(souvenirView)columns.ColumnDefinitions[1].Width=L(0);
        if(equipTab!=null){
            equipTab.Content=narrow?"装备池":"装备池   "+hero.antiques.Length+" 古董 / "+hero.gear.Length+" 成装";
            souvenirTab.Content="纪念品池   "+hero.Souvenirs.Count();
            augmentTab.Content="强化百科";
            heroMeta.Visibility=shortWindow?Visibility.Collapsed:Visibility.Visible;
        }
        poolHeading.FontSize=gearHeading.FontSize=narrow?13:15;poolHeading.Margin=gearHeading.Margin=M(narrow?8:12,0);
        detail.Margin=narrow?M(11,12,10,12):M(18,16,15,16);
        if(compactEntries!=narrow){compactEntries=narrow;foreach(var list in new[]{nav,pool,gearPool})foreach(var row in list.Items.OfType<ListBoxItem>())SizeEntry(row);}
        FitParty(w,h);
        FitSimulation(w,h);
        placeholder.Text=heroesMode?(narrow?"搜索英雄":"英雄名、简称或拼音"):(narrow?"装备或散件":"装备名或所需散件");
    }
    void Header(){
        var header=G(null,new[]{-1.0,537});header.Margin=M(16,0,16,0);var brand=Stack(true);brand.VerticalAlignment=VerticalAlignment.Center;
        var emblem=new System.Windows.Shapes.Path{Data=Geometry.Parse("M22,2 L39,20 22,40 5,20 Z M22,8 L31,20 22,33 13,20 Z M8,20 L36,20 M22,2 L22,40"),Stroke=C(Gold),StrokeThickness=1.5,Width=40,Height=42,Stretch=Stretch.Uniform};brand.Children.Add(emblem);
        var type=Stack();type.Margin=M(13,0);type.Children.Add(T("迷乱奇境手册",21,White,true));type.Children.Add(T("M I D W A Y    O F    M A D N E S S",9,Gold,true));brand.Children.Add(type);At(header,brand);
        var actions=Stack(true);actions.HorizontalAlignment=HorizontalAlignment.Right;
        albumButton=Btn("收集进度",NavigateCollection);
        albumButton.Margin=M(0,0,8,0);
        scanButton=Btn("截图识别",ToggleScan);scanButton.Margin=M(0,0,8,0);
        scanButton.Template=albumButton.Template=(ControlTemplate)FindResource("PlainNavigation");
        shuffleButton=Btn("神秘洗牌",ShowShuffle,"神秘洗牌");
        shuffleButton.Margin=M(0,0,8,0);
        simButton=Btn("强化模拟",ToggleSimulation);
        simButton.Margin=M(0,0,8,0);
        actions.Children.Add(simButton);actions.Children.Add(shuffleButton);actions.Children.Add(scanButton);actions.Children.Add(albumButton);
        pin=Btn("窗口置顶",()=>{shuffleWasPinned=false;SetPinned(!Topmost);});
        pin.ToolTip="在其他普通窗口上方显示";actions.Children.Add(pin);
        aboutButton=Btn("资料说明",About);aboutButton.Margin=M(8,0);actions.Children.Add(aboutButton);
        foreach(var b in actions.Children.OfType<Button>())b.Padding=M(10,7,10,7);
        At(header,actions,0,1);UpdateHeader();
        headerBar=B(header,"#151D24");headerBar.BorderThickness=M(0,0,0,1);headerBar.BorderBrush=C(Line);At(root,headerBar);
    }
    void ClearHint(){
        hintTimer.Stop();actionHint.Visibility=Visibility.Collapsed;
    }
    // Visual hit testing includes retained drawings of collapsed pages unless
    // explicitly filtered. Keep disabled buttons so we can explain them.
    Button ButtonAt(Point point){
        DependencyObject child=null;
        VisualTreeHelper.HitTest(root,node=>{
            var element=node as UIElement;
            return element!=null && (element.Visibility!=Visibility.Visible||!element.IsHitTestVisible)
                ? HitTestFilterBehavior.ContinueSkipSelfAndChildren : HitTestFilterBehavior.Continue;
        },hit=>{child=hit.VisualHit;return HitTestResultBehavior.Stop;},new PointHitTestParameters(point));
        while(child!=null && !(child is Button))child=VisualTreeHelper.GetParent(child);
        return child as Button;
    }
    void ShowActionHint(Point point){
        ClearHint();
        var b=ButtonAt(point);
        if(b==null||b.IsEnabled||ScanWarningOpen)return;
        if(readingShot && scanning && !ToolOpen && (b==scanAccept || b==scanPaste || b==scanFile || b==scanReplace || b==scanMerge || scanLayout.IsAncestorOf(b)))
            actionHint.Text="正在识别图片，请稍候。";
        else if(b==scanAccept || b==scanPaste || b==scanFile)
            actionHint.Text="请先粘贴、拖入或选择一张成就截图。";
        else if(b==scanReplace)actionHint.Text="部分图标未识别，暂时只能补勾。请换清晰的截图再同步。";
        else if(b==undoButton)actionHint.Text="还没有可以撤销的收集操作。";
        else if(b==batchButton || b==invertButton)
            actionHint.Text=visibleMarks.Count==0?"当前没有符合筛选条件的项目。":"当前列表已全部勾选。";
        else if(b==startOver)actionHint.Text="强化筛选已是初始状态。";
        else return;
        actionHint.Visibility=Visibility.Visible;hintTimer.Start();
    }
    void SetPinned(bool value){
        Topmost=value;pin.Content=value?"✓  已置顶":"窗口置顶";
        Label(pin,value?"取消置顶":"窗口置顶");pin.Foreground=C(value?Gold:White);
    }
    static void HeaderAction(Button button,string text,string hint){
        button.Content=text;Label(button,text.TrimStart('‹',' '));button.ToolTip=hint;
    }
    bool ToolOpen { get { return shuffleOpen||AboutOpen||SimOpen; } }
    Grid CurrentPage { get { return scanning?scanPane:collecting?album:body; } }
    void UpdateHeader(){
        HeaderAction(simButton,SimOpen?"返回手册":"强化模拟",SimOpen?"返回之前的页面  ·  Esc":"搭配物品与纪念品，模拟五档强化  ·  Ctrl+M");
        bool onScan=scanning&&!ToolOpen, onAlbum=collecting&&!scanning&&!ToolOpen;
        bool resumeScan=!scanning && pending!=null;
        HeaderAction(scanButton,onScan?"退出识别":resumeScan?"返回预览":"截图识别",
            onScan?"关闭预览并返回收集进度，不导入截图":resumeScan?"继续核对上次的成就截图，尚未导入":"查看成就截图，确认后导入  ·  Ctrl+V");
        HeaderAction(albumButton,onAlbum?"‹  返回图鉴":"收集进度",
            onAlbum?"返回刚才查看的图鉴  ·  Esc":"查看和管理收集进度");
        bool live=shuffleSession!=null;
        HeaderAction(shuffleButton,shuffleOpen?"返回手册":live?"洗牌中":"神秘洗牌",
            shuffleOpen?(live?"返回之前的页面，识别继续  ·  Esc":"返回之前的页面  ·  Esc"):
            live?"查看神秘洗牌进度或停止识别":"跟踪箱子换位，标记属性书、额外生命和 500 金币");
        HeaderAction(aboutButton,AboutOpen?"关闭说明":"资料说明",AboutOpen?"返回之前的页面  ·  Esc":"查看数据来源和操作说明");
    }
    // Shuffle and help share a single layer. A completed screenshot preview
    // stays in memory below it. An unfinished read cannot repaint a new page.
    string previousFooter;
    Brush previousFooterBrush;
    void LeaveTool(){
        if(SimOpen)CloseSimulation();
        if(shuffleOpen)CloseShuffle();
        if(AboutOpen)CloseAbout();
    }
    void EnterTool(UIElement panel,string message){
        CancelParty();
        LeaveTool();
        DismissScanWarning();
        if(readingShot){
            scanRequest++;readingShot=false;
            ResetScan("已取消上次识别，可重新粘贴或选择图片。");
        }
        if(pendingBulk!=BulkAction.None){pendingBulk=BulkAction.None;UpdateBatch();}
        previousFooter=footer.Text;previousFooterBrush=footer.Foreground;
        CurrentPage.Visibility=Visibility.Collapsed;
        panel.Visibility=Visibility.Visible;
        footer.Text=message;footer.Foreground=C(Muted);
    }
    void RestorePage(UIElement panel){
        panel.Visibility=Visibility.Collapsed;
        CurrentPage.Visibility=Visibility.Visible;
        footer.Text=previousFooter;footer.Foreground=previousFooterBrush;
        UpdateHeader();
    }
    void NavigateCollection(){
        bool returning=ToolOpen;
        LeaveTool();
        if(scanning){CloseScan();return;}
        if(returning&&collecting){albumButton.Focus();return;}
        ToggleCollection();
    }
    void Sidebar(){
        left=G(new[]{67.0,40,40,-1});left.Margin=M(13,5,10,6);var frame=B(left,Side);frame.BorderThickness=M(0,0,1);frame.BorderBrush=C(Line);At(body,frame);
        var tabs=G(null,new[]{-1.0,3,-1,3,-1});tabs.VerticalAlignment=VerticalAlignment.Center;
        hTab=Btn("英雄",()=>Switch(Page.Hero,lastHero),"按英雄");
        iTab=Btn("古董",()=>Switch(Page.Antique,lastItem),"按古董");
        gTab=Btn("成装",()=>Switch(Page.Gear,lastGear),"按成装");
        foreach(var b in new[]{hTab,iTab,gTab})b.Padding=M(2,7,2,7);
        At(tabs,hTab);At(tabs,iTab,0,2);At(tabs,gTab,0,4);At(left,B(tabs,null,null,0,M(0,0,2,0)));
        var search=G(null,new[]{22.0,-1,22});search.Margin=M(8,0,3,0);var glass=new System.Windows.Shapes.Path{Data=Geometry.Parse("M11 6 A5 5 0 1 1 1 6 A5 5 0 1 1 11 6 M10 10 L15 15"),Width=15,Height=15,Stretch=Stretch.Uniform,Stroke=C(Soft),StrokeThickness=1.8,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};At(search,glass);
        placeholder=T("",12,Soft);placeholder.IsHitTestVisible=false;At(search,placeholder,0,1);
        query=new TextBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=C(White),CaretBrush=C(Gold),SelectionBrush=C("#71654F"),FontSize=13,Padding=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center};Label(query,"搜索");At(search,query,0,1);
        clear=Btn("×",()=>{query.Clear();query.Focus();},"清空搜索");clear.Background=Brushes.Transparent;clear.BorderThickness=new Thickness(0);clear.Padding=M();clear.MinHeight=22;At(search,clear,0,2);
        var sb=B(search,"#11181F",Line,5);sb.Margin=M(0,1,2,2);At(left,sb,1);
        nav=new ListBox();Label(nav,"查询目录");At(left,nav,3);
        BuildPartySidebar(sb);
    }
    void Keys(object sender,KeyEventArgs e){
        ClearHint();
        if(PartyKey(e))return;
        if(e.Key==Key.M&&Keyboard.Modifiers==ModifierKeys.Control){
            e.Handled=true;if(!e.IsRepeat)ToggleSimulation();return;
        }
        if(SimOpen&&SimKey(e))return;
        if((e.Key==Key.F8||e.SystemKey==Key.F8) &&
           Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Alt) && shuffleSource==null){
            e.Handled=true;
            if(!e.IsRepeat){if(!shuffleOpen && shuffleSession==null)ShowShuffle();ToggleLive();}
            return;
        }
        if(e.Key==Key.V&&(Keyboard.Modifiers&ModifierKeys.Control)!=0&&(!(Keyboard.FocusedElement is TextBox)||HasClipboardShot())){
            e.Handled=true;
            if(!e.IsRepeat)PasteShot();
            return;
        }
        if(ToolOpen){if(e.Key==Key.Escape){e.Handled=true;LeaveTool();}return;}
        if(ScanWarningOpen){
            if(e.Key==Key.Escape || (e.Key==Key.Enter && scanWarningOK.IsKeyboardFocused)){
                e.Handled=true;DismissScanWarning();
            }
            return;
        }
        if(scanning){if(e.Key==Key.Escape){CloseScan();e.Handled=true;}return;}
        if(collecting){CollectionKeys(e);return;}
        if(augmentView&&AugmentKeys(e))return;
        if(souvenirView && (e.SystemKey==Key.F || e.Key==Key.F) && (Keyboard.Modifiers&ModifierKeys.Control)!=0){
            souvenirSearch.Focus();souvenirSearch.SelectAll();e.Handled=true;return;
        }
        if(souvenirView && e.Key==Key.Escape && souvenirSearch.Text.Length!=0){souvenirSearch.Clear();e.Handled=true;return;}
        if(souvenirView && e.Key==Key.Back)return;
        if(souvenirView && e.Key==Key.Escape){ToggleSouvenirs(false);e.Handled=true;return;}
        if(e.Key==Key.F && (Keyboard.Modifiers&ModifierKeys.Control)!=0){if(PartyVisible)ReturnToAll();query.Focus();query.SelectAll();e.Handled=true;}
        if(e.Key==Key.Escape){if(query.Text.Length>0){query.Clear();}else if(history.Count>0){Back();}else if(PartyVisible){ReturnToAll();}e.Handled=true;}
        if(e.Key==Key.Back && !query.IsKeyboardFocused && history.Count>0){Back();e.Handled=true;}
    }
    void Switch(Page to,string preferred){
        HandlePartyNavigation(to,preferred);
        if(to!=Page.Hero){showSouvenirs=false;showAugments=false;}
        page=to;updating=true;query.Clear();updating=false;history.Clear();
        var tabs=new[]{hTab,iTab,gTab};
        for(int i=0;i<tabs.Length;i++){var b=tabs[i];bool active=i==(int)page;
            b.Background=C(active?"#3F372D":"#202830");b.Foreground=C(active?Gold:Muted);b.BorderBrush=C(active?"#786446":Line);b.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;}
        RefreshNav(preferred);
    }
    static bool Has(string s,string q){return s!=null && s.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;}
    ListBoxItem Entry(object obj,string title,string sub,string art,bool compact=false){
        var grid=G(null,new[]{compact?40.0:49.0,-1});grid.Tag=compact;var p=Pic(art,compact?34:43,compact?26:31);if(obj is Item)DrawCollectedIcon(p,art);p.HorizontalAlignment=HorizontalAlignment.Left;At(grid,p);
        var lines=Stack();lines.VerticalAlignment=VerticalAlignment.Center;var titleBlock=T(title,compact?13:14,White,true);titleBlock.TextWrapping=TextWrapping.Wrap;titleBlock.TextTrimming=TextTrimming.None;lines.Children.Add(titleBlock);if(!string.IsNullOrEmpty(sub))lines.Children.Add(T(sub,10,Soft));
        At(grid,lines,0,1);var row=new ListBoxItem{Tag=obj,Content=grid,ToolTip=string.IsNullOrEmpty(sub)?title:title+" · "+sub};Label(row,title);SizeEntry(row);return row;
    }
    void SizeEntry(ListBoxItem row){var g=row.Content as Grid;if(g==null||!(g.Tag is bool))return;bool small=(bool)g.Tag;
        var icon=(Border)g.Children[0];var text=(StackPanel)g.Children[1];
        g.ColumnDefinitions[0].Width=L(compactEntries?(small?31:34):(small?40:49));
        icon.Width=compactEntries?(small?27:30):(small?34:43);icon.Height=compactEntries?(small?21:23):(small?26:31);
        row.Padding=compactEntries?M(3,5,3,5):M(8,6,8,6);
        if(row.Tag is Hero && text.Children.Count>1)text.Children[1].Visibility=compactEntries?Visibility.Collapsed:Visibility.Visible;
    }
    string Identity(object o){return o is Hero?((Hero)o).name:((Item)o).id;}
    static bool ItemNameMatches(Item item,string q){
        return Has(item.name,q)||Has(item.english,q)||
            (item.aliases!=null && item.aliases.Any(alias=>Has(alias,q)));
    }
    // Search the ingredient tree, while keeping individual components out of the catalog.
    bool Matches(Item i,string q,HashSet<string> seen){
        if(!seen.Add(i.id))return false;
        if(ItemNameMatches(i,q))return true;
        return i.routes.SelectMany(r=>r.ingredients).Any(p=>Matches(index[p.id],q,seen));
    }
    void RefreshNav(string preferred){
        string q=query.Text.Trim();placeholder.Visibility=query.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        clear.Visibility=query.Text.Length==0?Visibility.Hidden:Visibility.Visible;
        var old=nav.SelectedItem as ListBoxItem;if(preferred==null&&old!=null)preferred=Identity(old.Tag);
        IEnumerable<object> records;
        if(heroesMode)records=db.heroes.Where(h=>Has(h.name,q)||Has(h.english,q)||h.aliases.Any(a=>Has(a,q)))
            .OrderBy(h=>h.name=="水晶室女"?0:1).ThenBy(h=>h.name,StringComparer.Create(CN,false)).Cast<object>();
        else records=db.items.Where(i=>i.kind==(page==Page.Gear?"gear":"antique")&&Matches(i,q,new HashSet<string>()))
            .OrderBy(i=>ItemNameMatches(i,q)?0:1).ThenBy(i=>i.name,StringComparer.Create(CN,false)).Cast<object>();
        updating=true;nav.Items.Clear();ListBoxItem match=null;
        foreach(var obj in records){var h=obj as Hero;var i=obj as Item;
            var row=Entry(obj,h!=null?h.name:i.name,h!=null?h.english:null,h!=null?h.name:i.id);
            nav.Items.Add(row);if(Identity(obj)==preferred)match=row;
        }
        UpdatePartyDirectory();
        if(match==null&&nav.Items.Count>0)match=(ListBoxItem)nav.Items[0];nav.SelectedItem=match;
        updating=false;history.Clear();
        if(match!=null){nav.ScrollIntoView(match);SelectNavigation(match.Tag);}
        else{hero=null;current=null;RenderContext();RenderDetail();}
    }
    void SelectNavigation(object obj){
        history.Clear();hero=obj as Hero;selectedSouvenir=null;allRelics=false;
        if(hero!=null){lastHero=hero.name;current=index[PoolIds().First()];}
        else{current=(Item)obj;if(page==Page.Gear)lastGear=current.id;else lastItem=current.id;}
        RenderContext();MarkCurrent();RenderDetail();
        HighlightParty();
    }
    IEnumerable<string> PoolIds(){
        return hero.antiques.OrderBy(id=>hero.name=="水晶室女"&&id=="item_dc_spell_prism"?0:1)
          .ThenBy(id=>db.heroes.Count(h=>h.antiques.Contains(id))).ThenBy(id=>index[id].name,StringComparer.Create(CN,false));
    }
    void PoolSelected(ListBox list){
        if(updating)return;
        var row=list.SelectedItem as ListBoxItem;if(row==null)return;
        history.Clear();current=(Item)row.Tag;MarkCurrent();RenderDetail();
    }
    void Populate(ListBox list,IEnumerable<string> ids){
        foreach(var id in ids){var item=index[id];list.Items.Add(Entry(item,item.name,null,item.id,true));}
        if(list.Items.Count>0)list.ScrollIntoView(list.Items[0]);
    }
    void RenderContext(){
        bool hasHero=heroesMode && hero!=null;var visible=hasHero && !souvenirView?Visibility.Visible:Visibility.Collapsed;
        equipTab=souvenirTab=augmentTab=null;
        columns.Visibility=augmentView?Visibility.Collapsed:Visibility.Visible;
        augmentPane.Visibility=augmentView?Visibility.Visible:Visibility.Collapsed;
        souvenirPane.Visibility=souvenirView?Visibility.Visible:Visibility.Collapsed;
        poolPane.Parent.SetValue(UIElement.VisibilityProperty,visible);gearPane.Parent.SetValue(UIElement.VisibilityProperty,visible);FitLayout(root.ActualWidth,root.ActualHeight);
        updating=true;pool.Items.Clear();gearPool.Items.Clear();
        if(augmentView){BeginAugments();}
        else if(souvenirView){
            souvenirSearch.Clear();souvenirScroll.ScrollToTop();
            FillSouvenirs();
        }else if(hasHero){
            poolHeading.Text="古董候选  ·  "+hero.antiques.Length;Populate(pool,PoolIds());
            gearHeading.Text="普通成装候选  ·  "+hero.gear.Length;Populate(gearPool,hero.gear);
        }
        updating=false;banner.Children.Clear();
        var stage=new Grid{ClipToBounds=true};var grad=new LinearGradientBrush(C("#202C32").Color,C("#292A31").Color,0);var box=B(stage,null,Line,7);box.Background=grad;At(banner,box);
        if(hasHero && Picture(hero.name)!=null){var image=new Image{Source=Picture(hero.name),Width=240,Stretch=Stretch.UniformToFill,HorizontalAlignment=HorizontalAlignment.Right,Opacity=.87};image.OpacityMask=new LinearGradientBrush(new GradientStopCollection{new GradientStop(Colors.Transparent,0),new GradientStop(Colors.Black,.44),new GradientStop(Colors.Black,1)},0);stage.Children.Add(image);}
        else {var geom=new System.Windows.Shapes.Path{Data=Geometry.Parse("M0 90 L110 -20 220 90 110 200 Z M25 90 L110 5 195 90 110 175 Z M52 90 L110 32 168 90 110 148 Z M78 90 L110 58 142 90 110 122 Z M0 90 L220 90 M110 -20 L110 200"),Stroke=C("#695A48"),StrokeThickness=1.1,Width=225,Height=200,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Opacity=.66};stage.Children.Add(geom);}
        var text=Stack();text.VerticalAlignment=VerticalAlignment.Center;text.Margin=M(19,0,10,0);
        if(hasHero){HeroHeader(text);stage.Children.Add(text);FitLayout(root.ActualWidth,root.ActualHeight);return;}
        text.Children.Add(T("R E C I P E   I N D E X    /    配方索引",10,Gold,true));
        var title=Stack(true);title.Margin=M(0,3,0,4);title.Children.Add(T(hasHero?hero.name:(heroesMode?"英雄查询":(page==Page.Gear?"普通成装":"全部古董")),29,White,true));
        text.Children.Add(title);
        text.Children.Add(T(heroesMode?"从左侧目录选择英雄":"按名称或散件搜索。点击配方里的材料，可查看它的全部合成去向。",12,Muted));stage.Children.Add(text);
    }
    void Highlight(ListBox list){
        var row=list.Items.OfType<ListBoxItem>().FirstOrDefault(x=>x.Tag==current);
        list.SelectedItem=row;if(row!=null)list.ScrollIntoView(row);
    }
    void MarkCurrent(){
        updating=true;
        if(heroesMode){Highlight(pool);Highlight(gearPool);}else Highlight(nav);
        updating=false;
    }
    void DetailJump(Item next){
        if(next==current)return;
        if(current!=null)history.Push(Tuple.Create(current,detailScroll.VerticalOffset));
        current=next;MarkCurrent();RenderDetail();
    }
    void Back(){
        if(history.Count==0)return;
        var prior=history.Pop();current=prior.Item1;MarkCurrent();RenderDetail();detailScroll.ScrollToVerticalOffset(prior.Item2);
    }
    void OpenHero(Hero h,Item i){
        if(!h.Has(i.id))return;
        if(!heroesMode || hero!=h)Switch(Page.Hero,h.name);
        current=i;history.Clear();MarkCurrent();RenderDetail();
    }
    void Portraits(string caption,IEnumerable<Hero> list,Action<Hero> open){
        var heroes=list.OrderBy(h=>h.name,StringComparer.Create(CN,false)).ToArray();
        var label=T(caption+"   ·   "+heroes.Length,14,White,true);label.Margin=M(0,16,0,7);detail.Children.Add(label);
        var faces=new WrapPanel();Label(faces,caption);
        foreach(var row in heroes){var h=row;var face=Btn("",()=>open(h),h.name);face.Padding=M(2,2,2,2);face.MinHeight=0;
            face.Content=Pic(h.name,52,30);face.Tag=h;face.Margin=M(0,0,5,5);face.ToolTip=h.name+"  ·  "+h.english;
            AutomationProperties.SetHelpText(face,"查看"+h.name+(souvenirView?"的纪念品池":"的候选装备"));
            if(heroesMode && hero==h){face.BorderBrush=C(Gold);face.Background=C("#493E2F");}
            faces.Children.Add(face);
        }
        detail.Children.Add(faces);
    }
    void OpenLink(string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{MessageBox.Show(this,"未能打开系统浏览器。资料地址为 "+url,"资料来源");}}
    [STAThread]
    public static int Main() {
        bool started=false;
        try {
            var app=new Application();
            var window=new Atlas();
            window.ContentRendered+=delegate {started=true;};
            return app.Run(window);
        } catch(Exception e) {
            var error=e.GetBaseException();
            var method=error.TargetSite;
            string reason=started?"手册运行时发生错误，请重新打开。":"无法启动迷乱奇境手册。";
            string detail=error.GetType().Name+(method==null?"":" · "+method.Name);
            MessageBox.Show(reason+"\n"+error.Message+"\n\nv"+AppVersion+" · "+detail,"迷乱奇境",MessageBoxButton.OK,MessageBoxImage.Error);
            return 1;
        }
    }
}
}

