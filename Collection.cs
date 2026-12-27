using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;

namespace MidwayAtlas {
public partial class Atlas {
    sealed class Collectible {
        public string Id,Name,English,Intro;
        public bool Souvenir,Counts,Component;
        public Hero Character;
        public HashSet<Hero> Owners;
    }
    sealed class HeroScore {
        public Hero Hero;
        public Collectible[] Missing;
        public int Souvenirs {get{return Missing.Count(c=>c.Souvenir);}}
        public int Antiques {get{return Missing.Length-Souvenirs;}}
    }
    sealed class Counter {
        public TextBlock Caption,Value,Note;
        public Grid Meter,Box,Lines,Head;
        public Border Frame,Icon;
        public void Set(string title,int have,int need,string hint) {
            Caption.Text=title;Value.Text=have+" / "+need;
            Note.Text=hint;
            Meter.ColumnDefinitions[0].Width=new GridLength(Math.Min(need,have),GridUnitType.Star);
            Meter.ColumnDefinitions[1].Width=new GridLength(Math.Max(0,need-have),GridUnitType.Star);
        }
    }
    readonly Dictionary<string,Collectible> collectionIndex=new Dictionary<string,Collectible>();
    readonly Stack<HashSet<string>> undoMarks=new Stack<HashSet<string>>();
    readonly Dictionary<string,Button> markButtons=new Dictionary<string,Button>();
    readonly Dictionary<string,Button> focusButtons=new Dictionary<string,Button>();
    readonly Dictionary<string,Button> rankButtons=new Dictionary<string,Button>();
    readonly Dictionary<string,Collectible> victories=new Dictionary<string,Collectible>();
    readonly Counter victoryProgress=new Counter(),souvenirProgress=new Counter(),antiqueProgress=new Counter();
    readonly StringComparer alphabet=StringComparer.Create(CN,false);
    readonly Button[] filterKinds=new Button[4],filterStates=new Button[3],relicKinds=new Button[3];
    HashSet<string> collected;
    CollectionStore collectionStore;
    string storePath,storedFooter,focusId;
    enum BulkAction { None, Mark, Invert }
    BulkAction pendingBulk;
    bool collecting,fullAlbum,suspendSearch;
    int filterKind,filterState,subtype;
    StackPanel relicFilters;
    Grid albumBar;
    bool heroPage {get{return filterKind==3;}}
    int previewSlots;
    Hero filterHero;
    Grid album,albumBody,albumTop,rankPane,filterBar;
    Button albumButton,achievementButton,fullButton,undoButton,batchButton,invertButton,heroFilter,focusReset;
    TextBlock searchHint,rankTitle,rankHint,shownTotal,albumHint;
    TextBox albumSearch;
    ScrollViewer albumScroll,rankScroll;
    StackPanel marks,ranks;
    List<Collectible> visibleMarks=new List<Collectible>();
    List<HeroScore> scores=new List<HeroScore>();

    void InitCollection(string collectionDirectory){
        storePath=collectionDirectory??System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MidwayAtlas");
        collectionStore=new CollectionStore(storePath);
        collected=collectionStore.Load();
        foreach(var h in db.heroes){
            string id="map."+h.id;
            victories.Add(id,new Collectible{Id=id,Name=h.name,English=h.english,Character=h,Owners=new HashSet<Hero>{h}});
        }
        foreach(var s in db.souvenirs){
            collectionIndex.Add(s.id,new Collectible {Id=s.id,Name=s.name,English=s.english,Intro=s.intro,
                Souvenir=true,Counts=true,Owners=new HashSet<Hero>(souvenirOwners[s.id])});
        }
        foreach(var i in db.items.Where(x=>x.kind=="antique"||x.kind=="relicPart")){
            // Secondary antique pieces are discoverable via the recipes of an eligible final antique.
            var roots=i.Final?new[]{i.id}:UpgradePaths(i).Keys.Where(x=>x.kind=="antique").Select(x=>x.id).ToArray();
            collectionIndex.Add(i.id,new Collectible{Id=i.id,Name=i.name,English=i.english,Intro=i.intro,
                Component=!i.Final,Counts=db.achievementAntiques.Contains(i.id),
                Owners=new HashSet<Hero>(db.heroes.Where(h=>h.antiques.Any(roots.Contains)))});
        }
        if(collectionStore.Error!=null)albumButton.ToolTip=collectionStore.Error;
    }
    bool ChangeMarks(IEnumerable<string> ids,bool include,bool undo=false){
        var next=undo?undoMarks.Peek():new HashSet<string>(collected);
        if(!undo){if(include)next.UnionWith(ids);else next.ExceptWith(ids);}
        return StoreMarks(next,undo);
    }
    bool StoreMarks(HashSet<string> next,bool undo){
        if(!collectionStore.Save(next)){
            if(collecting){footer.Text=collectionStore.Error+"  本次修改未生效。";footer.Foreground=C(Amber);}
            else MessageBox.Show(this,collectionStore.Error+" 本次修改未生效。","收集进度");
            return false;
        }
        if(undo)undoMarks.Pop();else undoMarks.Push(collected);
        collected=next;
        if(collecting)RefreshAlbum(false);
        return true;
    }
    void AddCollectionMark(string id){
        var c=collectionIndex[id];
        var line=Stack(true);line.Margin=M(0,c.Souvenir?4:9,0,3);
        var b=Btn("",()=>{},"收集标记 "+c.Name);
        AutomationProperties.SetAutomationId(b,"mark."+id);
        b.Padding=M(10,3,10,3);b.MinHeight=26;b.FontSize=12;
        Action paint=()=>{
            bool has=collected.Contains(id);
            b.Content=has?"✓  已收集":"＋  标为已收集";
            b.Foreground=C(has?Teal:Gold);b.BorderBrush=C(has?"#436960":"#746145");
            b.Background=C(has?"#243B38":"#332F28");
            b.ToolTip=has?"点击取消收集标记":(c.Souvenir?"击败第一个首领后才计入成就":"点击记录已打造");
            AutomationProperties.SetHelpText(b,(string)b.Content);
        };
        b.Click+=(sender,e)=>{if(ChangeMarks(new[]{id},!collected.Contains(id))){paint();RefreshCollectedIcons();}};paint();
        line.Children.Add(b);
        var note=T(c.Souvenir?"击败首个首领后计入":c.Counts?"计入古董成就":"仅计入图鉴",11,Muted);
        note.Margin=M(8,0,0,0);line.Children.Add(note);detail.Children.Add(line);
    }
    void DrawCollectedIcon(Border art,string id){
        if(collected==null||!collectionIndex.ContainsKey(id))return;
        if(!collected.Contains(id)){art.Child=null;return;}
        var t=T("✓",10,"#102524",true);t.HorizontalAlignment=HorizontalAlignment.Center;
        var badge=B(t,"#9CE0C8",null,2);badge.Width=13;badge.Height=13;
        badge.HorizontalAlignment=HorizontalAlignment.Right;badge.VerticalAlignment=VerticalAlignment.Bottom;
        art.Child=badge;
    }
    void RefreshCollectedIcons(){
        foreach(var list in new[]{nav,pool}){
            foreach(var row in list.Items.OfType<ListBoxItem>()){
                var i=row.Tag as Item;
                if(i!=null)DrawCollectedIcon((Border)((Grid)row.Content).Children[0],i.id);
            }
        }
        foreach(var pair in tiles)DrawCollectedIcon((Border)((Grid)pair.Value.Content).Children[0],pair.Key.id);
    }
    void ToggleCollection(){
        CancelParty();
        if(scanning){CloseScan();return;}
        if(collecting){
            collecting=false;album.Visibility=Visibility.Collapsed;body.Visibility=Visibility.Visible;
            UpdateHeader();
            footer.Text=storedFooter;footer.Foreground=C(Muted);
            double scroll=detailScroll.VerticalOffset;RenderDetail();detailScroll.ScrollToVerticalOffset(scroll);
            RefreshCollectedIcons();albumButton.Focus();return;
        }
        var fromDisk=collectionStore.Load();
        if(collectionStore.Error==null){
            if(!fromDisk.SetEquals(collected))undoMarks.Clear();
            collected=fromDisk;
        }
        storedFooter=footer.Text;collecting=true;
        if(album==null)BuildCollection();
        body.Visibility=Visibility.Collapsed;album.Visibility=Visibility.Visible;
        UpdateHeader();
        FitCollection(root.ActualWidth,root.ActualHeight);
        RefreshAlbum(false);
    }
    void CollectionKeys(KeyEventArgs e){
        if((Keyboard.Modifiers&ModifierKeys.Control)!=0){
            if(e.Key==Key.F){albumSearch.Focus();albumSearch.SelectAll();e.Handled=true;}
            if(e.Key==Key.Z&&!albumSearch.IsKeyboardFocused&&undoMarks.Count>0){UndoCollection();e.Handled=true;}
        }
        if(e.Key==Key.Escape){
            if(pendingBulk!=BulkAction.None){pendingBulk=BulkAction.None;UpdateBatch();}
            else if(focusId!=null||filterHero!=null){ClearFocus();}
            else if(albumSearch.Text.Length>0)albumSearch.Clear();
            else ToggleCollection();
            e.Handled=true;
        }
    }
    static Grid Meter(string tint){
        var grid=G(null,new[]{0.0,-1});
        var track=B(null,"#37414B",null,2);Grid.SetColumnSpan(track,2);At(grid,track);
        At(grid,B(null,tint,null,2));return grid;
    }
    Border BuildCounter(Counter info,string icon,string tint){
        var box=info.Box=G(null,new[]{56.0,-1});
        var art=info.Icon=Pic(icon,45,39);art.HorizontalAlignment=HorizontalAlignment.Left;At(box,art);
        var lines=info.Lines=G(new[]{25.0,5,5,5,19});lines.VerticalAlignment=VerticalAlignment.Center;At(box,lines,0,1);
        var top=info.Head=G(null,new[]{-1.0,100});
        info.Caption=T("",16,White,true);At(top,info.Caption);
        info.Value=T("",16,tint,true);info.Value.HorizontalAlignment=HorizontalAlignment.Right;At(top,info.Value,0,1);At(lines,top);
        info.Meter=Meter(tint);At(lines,info.Meter,2);
        info.Note=T("",12,Muted);At(lines,info.Note,4);
        return info.Frame=B(box,"#1D2830",Line,7,M(14,4,14,4));
    }
    Button CompactButton(string caption,Action a){
        var b=Btn(caption,a);b.FontSize=12;b.Padding=M(8,4,8,4);b.MinHeight=28;return b;
    }
    static void Chosen(Button b,bool selected){
        b.Background=C(selected?"#40372B":"#202931");b.BorderBrush=C(selected?"#917444":Line);
        b.Foreground=C(selected?Gold:Muted);b.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
    }
    void BuildCollection(){
        album=G(new[]{88.0,12,-1});At(root,album,1);
        albumTop=G(null,new[]{128.0,12,-1,12,-1,12,-.83});At(album,albumTop);
        var modes=G(new[]{-1.0,5,-1});
        achievementButton=CompactButton("成就目标",()=>Mode(false));fullButton=CompactButton("全部图鉴",()=>Mode(true));
        achievementButton.ToolTip="按游戏成就计算。古董只需打造指定清单中的任意 22 件。";
        fullButton.ToolTip="继续补齐全部 31 件古董，包含 6 件合成中间件。";
        foreach(var b in new[]{achievementButton,fullButton}){b.VerticalAlignment=VerticalAlignment.Stretch;b.FontSize=13;}
        At(modes,achievementButton);At(modes,fullButton,2);At(albumTop,modes);
        At(albumTop,BuildCounter(souvenirProgress,"item_dark_carnival_relic_arctic_coat",Teal),0,2);
        At(albumTop,BuildCounter(antiqueProgress,"item_dc_apex",Gold),0,4);
        var heroes=BuildCounter(victoryProgress,"map.axe","#A5C7FA");
        heroes.ToolTip="点击查看木偶王或更高难度下的英雄通关进度";heroes.Cursor=Cursors.Hand;
        heroes.MouseLeftButtonUp+=(s,e)=>OpenKind(3);At(albumTop,heroes,0,6);
        albumBody=G(null,new[]{-1.0,12,392});At(album,albumBody,2);
        filterBar=G(new[]{49.0,0,37,-1,36});filterBar.Margin=M(12,3,10,4);
        At(albumBody,B(filterBar,Side,Line,7));
        var top=albumBar=G(null,new[]{-1.0,184});top.Margin=M(1,0,4,0);At(filterBar,top);
        var kinds=Stack(true);kinds.VerticalAlignment=VerticalAlignment.Center;
        var tabNames=new[]{"全部物品","纪念品","古董","英雄"};
        var states=new[]{"全部状态","未收集","已收集"};
        var statusLine=G(null,new[]{-1.0,157});statusLine.Margin=M(1,0,4,0);At(filterBar,statusLine,2);
        var state=Stack(true);state.VerticalAlignment=VerticalAlignment.Center;
        relicFilters=Stack(true);relicFilters.VerticalAlignment=VerticalAlignment.Center;relicFilters.Margin=M(1,0,0,3);At(filterBar,relicFilters,1);
        for(int i=0;i<4;i++){
            int n=i;
            var k=CompactButton(tabNames[i],()=>OpenKind(n));
            k.Margin=M(0,0,5,0);k.FontSize=13;k.MinHeight=31;k.Padding=M(10,3,10,3);
            filterKinds[i]=k;kinds.Children.Add(k);
            if(i==3)break;
            var rf=CompactButton(new[]{"全部纪念品","通用","英雄专属"}[n],()=>{subtype=n;focusId=null;RefreshAlbum(true);});
            rf.Margin=M(0,0,5,0);rf.ToolTip=n==0?"当前模式下的两类纪念品":n==1?"出现在至少两位英雄的池中":"只有一位英雄可以获得";
            relicKinds[i]=rf;relicFilters.Children.Add(rf);
            var s=CompactButton(states[i],()=>{filterState=n;focusId=null;RefreshAlbum(true);});
            s.Margin=M(0,0,4,0);filterStates[i]=s;state.Children.Add(s);
        }
        At(top,kinds);At(statusLine,state);
        var field=G(null,new[]{-1.0,21});field.Margin=M(8,0,3,0);
        searchHint=T("搜索物品名称",12,Soft);searchHint.IsHitTestVisible=false;At(field,searchHint);
        albumSearch=new TextBox{Background=Brushes.Transparent,CaretBrush=C(Gold),Foreground=C(White),FontSize=13,VerticalContentAlignment=VerticalAlignment.Center,Padding=M(),BorderThickness=M()};
        Label(albumSearch,"搜索收集物品");At(field,albumSearch);
        var reset=CompactButton("×",()=>{albumSearch.Clear();albumSearch.Focus();});reset.Padding=M();reset.MinHeight=22;reset.BorderThickness=M();reset.Background=Brushes.Transparent;Label(reset,"清空物品搜索");At(field,reset,0,1);
        albumSearch.TextChanged+=(s,e)=>{if(!suspendSearch){focusId=null;RefreshAlbum(true);}};
        var search=B(field,"#121A20",Line,5);search.Height=31;At(top,search,0,1);
        shownTotal=T("",12,Muted);shownTotal.HorizontalAlignment=HorizontalAlignment.Right;At(statusLine,shownTotal,0,1);
        heroFilter=CompactButton("",ClearFocus);heroFilter.Foreground=C(Teal);heroFilter.HorizontalAlignment=HorizontalAlignment.Right;At(statusLine,heroFilter,0,1);
        marks=Stack();marks.SizeChanged+=(s,e)=>ResizeMarks();
        albumScroll=Scroll(marks,"收集物品清单");albumScroll.Margin=M(0,4,0,0);At(filterBar,albumScroll,3);
        var controls=G(null,new[]{-1.0,126,132,57});controls.Margin=M(2,3,4,0);
        albumHint=T("勾选已收集的物品，点击 › 查看可选英雄",11,Muted);albumHint.ToolTip=albumHint.Text;At(controls,albumHint);
        batchButton=CompactButton("",()=>Batch(BulkAction.Mark));At(controls,batchButton,0,1);
        invertButton=CompactButton("",()=>Batch(BulkAction.Invert));invertButton.Margin=M(6,0,0,0);
        AutomationProperties.SetAutomationId(invertButton,"collection.invert");At(controls,invertButton,0,2);
        undoButton=CompactButton("撤销",UndoCollection);undoButton.Margin=M(6,0,0,0);undoButton.ToolTip="撤销上一次标记  ·  Ctrl+Z";At(controls,undoButton,0,3);At(filterBar,controls,4);
        rankPane=G(new[]{36.0,34,-1});rankPane.Margin=M(12,6,8,8);At(albumBody,B(rankPane,Panel,Line,7),0,2);
        rankTitle=T("",16,White,true);rankTitle.Margin=M(4,0);At(rankPane,rankTitle);
        rankHint=T("",12,Muted);rankHint.Margin=M(4,0,2,6);At(rankPane,rankHint,1);
        focusReset=CompactButton("",ClearFocus);focusReset.HorizontalAlignment=HorizontalAlignment.Left;focusReset.Foreground=C(Teal);focusReset.Margin=M(3,0,0,3);At(rankPane,focusReset,1);
        ranks=Stack();rankScroll=Scroll(ranks,"可补收英雄列表");At(rankPane,rankScroll,2);
    }
    static ScrollViewer Scroll(UIElement content,string name){
        var s=new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Label(s,name);return s;
    }
    void FitCollection(double w,double h){
        if(album==null||!collecting)return;
        bool small=w<990;
        album.Margin=small?M(9,8,9,8):M(18,15,18,13);
        album.RowDefinitions[0].Height=L(h<600?72:86);album.RowDefinitions[1].Height=L(h<600?7:12);
        albumBody.ColumnDefinitions[2].Width=L(Math.Min(478,Math.Max(296,w*.315)));
        albumBody.ColumnDefinitions[1].Width=L(small?8:12);
        albumTop.ColumnDefinitions[0].Width=L(small?95:118);
        albumBar.ColumnDefinitions[1].Width=L(small?153:184);
        foreach(var b in filterKinds)b.Padding=small?M(6,3,6,3):M(11,3,11,3);
        foreach(var c in new[]{antiqueProgress,souvenirProgress,victoryProgress}){
            bool tight=w<1140;
            c.Box.ColumnDefinitions[0].Width=L(tight?0:54);
            c.Icon.Visibility=tight?Visibility.Collapsed:Visibility.Visible;
            c.Head.ColumnDefinitions[1].Width=L(small?75:92);
            c.Caption.FontSize=c.Value.FontSize=small?14:16;
            c.Note.FontSize=small?11:12;
            c.Frame.Padding=small?M(9,3,9,3):M(13,4,13,4);
        }
        albumTop.ColumnDefinitions[5].Width=albumTop.ColumnDefinitions[1].Width=albumTop.ColumnDefinitions[3].Width=L(small?8:12);
        if(pendingBulk==BulkAction.None)ShowAlbumHint(small);
        int slots=w>=1360?4:w>=1140?3:w>=1040?2:0;
        if(slots!=previewSlots){
            previewSlots=slots;
            foreach(var b in rankButtons.Values)UpdatePreview(b);
        }
        filterBar.Margin=small?M(7,0,5,3):M(12,3,10,4);
        ResizeMarks();
    }
    void ResizeMarks(){
        int cols=Math.Max(2,(int)(marks.ActualWidth/176));
        foreach(var grid in marks.Children.OfType<UniformGrid>())if(grid.Columns!=cols)grid.Columns=cols;
    }
    void OpenKind(int n){
        if((n==3)!=heroPage){suspendSearch=true;albumSearch.Clear();suspendSearch=false;filterHero=null;}
        if(n!=1)subtype=0;
        filterKind=n;focusId=null;RefreshAlbum(true);
    }
    void Mode(bool full){
        fullAlbum=full;focusId=null;filterHero=null;
        RefreshAlbum(true);
    }
    void ClearFocus(){
        focusId=null;filterHero=null;RefreshAlbum(true);
    }
    void SelectRank(Hero h){
        if(filterHero==h){ClearFocus();return;}
        if(focusId!=null && !collectionIndex[focusId].Souvenir && AchievementCount()>=db.antiqueGoal)fullAlbum=true;
        if(heroPage){filterKind=0;suspendSearch=true;albumSearch.Clear();suspendSearch=false;}
        filterHero=h;focusId=null;filterState=1;RefreshAlbum(true);
    }
    void ShowOwners(string id){
        filterHero=null;focusId=focusId==id?null:id;
        RefreshAlbum(false);rankScroll.ScrollToTop();
    }
    void UndoCollection(){
        if(undoMarks.Count>0)ChangeMarks(null,false,true);
    }
    void ShowAlbumHint(bool small){
        albumHint.Foreground=C(Muted);
        albumHint.Text=heroPage?"勾选已通关的英雄":small?"点 › 查看可选英雄":"勾选已收集的物品，点击 › 查看可选英雄";
        albumHint.ToolTip=albumHint.Text;
    }
    void UpdateBatch(){
        bool remove=filterState==2,mark=pendingBulk==BulkAction.Mark,invert=pendingBulk==BulkAction.Invert;
        int total=visibleMarks.Count,have=visibleMarks.Count(c=>collected.Contains(c.Id));
        int missing=total-have,n=remove?have:missing;
        string unit=heroPage?" 位":" 件";
        string label=remove?"取消标记":"批量勾选";
        batchButton.Content=(mark?(remove?"确认取消":"确认勾选"):label)+" "+n+unit;
        Label(batchButton,(string)batchButton.Content);
        batchButton.ToolTip="对左侧筛选结果"+(remove?"取消标记":"全部勾选")+"，再次点击确认。Esc 取消。";
        batchButton.IsEnabled=n!=0;batchButton.Opacity=n==0?.45:1;Chosen(batchButton,mark);
        invertButton.Content=(invert?"确认反选":"批量反选")+" "+total+unit;
        Label(invertButton,(string)invertButton.Content);
        invertButton.IsEnabled=total!=0;invertButton.Opacity=total==0?.45:1;Chosen(invertButton,invert);
        string preview="将勾选 "+missing+unit+"，取消勾选 "+have+unit+"。";
        string tip="反选左侧当前筛选出的全部项目，包含下方未滚动到的项目。"+preview+"再次点击确认，按 Esc 取消。";
        invertButton.ToolTip=CollectionTip(tip);AutomationProperties.SetHelpText(invertButton,tip);
        if(invert){
            albumHint.Text="勾选 "+missing+"  ·  取消 "+have;
            albumHint.Foreground=C(Gold);albumHint.ToolTip=tip;
        }else ShowAlbumHint(root.ActualWidth<990);
        undoButton.IsEnabled=undoMarks.Count>0;undoButton.Opacity=undoButton.IsEnabled?1:.45;
    }
    void Batch(BulkAction action){
        if(visibleMarks.Count==0)return;
        if(pendingBulk!=action){pendingBulk=action;UpdateBatch();return;}
        pendingBulk=BulkAction.None;
        var ids=visibleMarks.Select(c=>c.Id);
        if(action==BulkAction.Invert){
            var next=new HashSet<string>(collected);
            next.SymmetricExceptWith(ids);
            if(!StoreMarks(next,false))UpdateBatch();
        }else if(!ChangeMarks(ids,filterState!=2))UpdateBatch();
    }
    int AchievementCount(){return db.achievementAntiques.Count(collected.Contains);}
    List<HeroScore> Rank(List<Collectible> todo){
        return db.heroes.Select(h=>new HeroScore{Hero=h,Missing=todo.Where(c=>c.Owners.Contains(h)).ToArray()})
            .Where(r=>r.Missing.Length>0).OrderByDescending(r=>r.Missing.Length)
            .ThenByDescending(r=>r.Missing.Count(c=>c.Owners.Count==1)).ThenBy(r=>r.Hero.name,alphabet).ToList();
    }
    void RefreshAlbum(bool reset){
        pendingBulk=BulkAction.None;
        int earned=AchievementCount();
        int antiques=collectionIndex.Values.Count(c=>!c.Souvenir&&collected.Contains(c.Id));
        int souvenirs=db.souvenirs.Count(s=>collected.Contains(s.id));
        bool done=earned>=db.antiqueGoal;
        Chosen(achievementButton,!fullAlbum);Chosen(fullButton,fullAlbum);
        souvenirProgress.Set("纪念品",souvenirs,db.souvenirs.Length,souvenirs==db.souvenirs.Length?"已全部收集":"还差 "+(db.souvenirs.Length-souvenirs)+" 件  ·  击败首个首领后计入");
        if(fullAlbum)antiqueProgress.Set("古董图鉴",antiques,31,antiques==31?"已全部收集":"还差 "+(31-antiques)+" 件  ·  含 6 件中间件");
        else antiqueProgress.Set("古董成就",Math.Min(earned,db.antiqueGoal),db.antiqueGoal,done?"已达目标  ·  图鉴 "+antiques+" / 31":"还差 "+(db.antiqueGoal-earned)+" 件  ·  指定 26 件任选 22 件");
        int cleared=victories.Keys.Count(collected.Contains);
        victoryProgress.Set("英雄通关",cleared,victories.Count,cleared==victories.Count?"已全部通关":"还差 "+(victories.Count-cleared)+" 位  ·  木偶王及以上");
        relicFilters.Visibility=filterKind==1?Visibility.Visible:Visibility.Collapsed;
        filterBar.RowDefinitions[1].Height=L(filterKind==1?36:0);
        searchHint.Text=heroPage?"搜索英雄名称":"搜索物品名称";
        for(int i=0;i<4;i++)Chosen(filterKinds[i],filterKind==i);
        for(int i=0;i<3;i++){
            var state=(heroPage?new[]{"全部状态","未通关","已通关"}:new[]{"全部状态","未收集","已收集"})[i];
            filterStates[i].Content=state;Label(filterStates[i],state);
            Chosen(filterStates[i],filterState==i);Chosen(relicKinds[i],subtype==i);
        }
        string q=albumSearch.Text.Trim();searchHint.Visibility=albumSearch.Text.Length==0?Visibility.Visible:Visibility.Hidden;
        if(heroPage){
            var scopeHeroes=victories.Values.Where(c=>Has(c.Name,q)||Has(c.English,q)||c.Character.aliases.Any(a=>Has(a,q)));
            visibleMarks=scopeHeroes.Where(c=>filterState==0||(filterState==2)==collected.Contains(c.Id))
                .OrderBy(c=>c.Name,alphabet).ToList();
            var remaining=collectionIndex.Values.Where(c=>!collected.Contains(c.Id)&&(fullAlbum||c.Counts&&(c.Souvenir||!done))).ToList();
            scores=Rank(remaining).Where(score=>visibleMarks.Any(c=>c.Character==score.Hero)).ToList();
            heroFilter.Visibility=Visibility.Collapsed;shownTotal.Visibility=Visibility.Visible;shownTotal.Text="当前 "+visibleMarks.Count+" 位";
            RenderMarks();RenderRanks(remaining,false);UpdateBatch();
            if(reset){albumScroll.ScrollToTop();rankScroll.ScrollToTop();}
            footer.Foreground=C(collectionStore.Error==null?Muted:Amber);
            footer.Text=collectionStore.Error??"英雄通关  ·  木偶王或更高难度    /    已通关 "+cleared+" 位，未通关 "+(victories.Count-cleared)+" 位";
            return;
        }
        var scope=collectionIndex.Values.Where(c=>(fullAlbum||c.Counts)&&(filterKind==0||(filterKind==1)==c.Souvenir)
            &&(filterKind!=1||subtype==0||(subtype==1?c.Owners.Count>1:c.Owners.Count==1))
            &&(c.Souvenir?(Has(c.Name,q)||Has(c.English,q)):ItemNameMatches(index[c.Id],q))).OrderBy(c=>c.Souvenir?1:0)
            .ThenBy(c=>c.Component||c.Souvenir&&c.Owners.Count==1?1:0).ThenBy(c=>c.Name,alphabet).ToList();
        // Rank distinct unmarked items across both types, independent of the left-side editing filter.
        var unmarked=scope.Where(c=>!collected.Contains(c.Id)).ToList();
        if(focusId!=null&&!unmarked.Any(c=>c.Id==focusId))focusId=null;
        var todo=unmarked.Where(c=>focusId!=null?c.Id==focusId:fullAlbum||!done||c.Souvenir).ToList();
        scores=Rank(todo);
        if(filterHero!=null&&!scores.Any(x=>x.Hero==filterHero))filterHero=null;
        visibleMarks=scope.Where(c=>(filterHero==null||c.Owners.Contains(filterHero))
            &&(filterState==0||(filterState==2)==collected.Contains(c.Id))).ToList();
        if(filterHero!=null&&filterState==1&&!fullAlbum&&done)visibleMarks.RemoveAll(c=>!c.Souvenir);
        heroFilter.Visibility=filterHero==null?Visibility.Collapsed:Visibility.Visible;
        shownTotal.Visibility=filterHero==null?Visibility.Visible:Visibility.Collapsed;
        if(filterHero!=null){heroFilter.Content=filterHero.name+"  "+visibleMarks.Count+"  ×";Label(heroFilter,"取消英雄筛选");}
        shownTotal.Text="当前 "+visibleMarks.Count+" 件";
        RenderMarks();
        RenderRanks(todo,unmarked.Count>todo.Count&&done&&!fullAlbum&&focusId==null);
        UpdateBatch();
        if(reset){albumScroll.ScrollToTop();rankScroll.ScrollToTop();}
        footer.Foreground=C(collectionStore.Error==null?Muted:Amber);
        footer.Text=collectionStore.Error??("本机自动保存     /     纪念品 "+souvenirs+" / 184     ·     古董 "+antiques+" / 31");
        footer.ToolTip=storePath;
    }
    void RenderMarks(){
        bool same=visibleMarks.Count>0 && visibleMarks.Count==markButtons.Count && visibleMarks.All(c=>markButtons.ContainsKey(c.Id));
        if(!same){
            marks.Children.Clear();markButtons.Clear();focusButtons.Clear();
            foreach(var group in visibleMarks.GroupBy(c=>heroPage?"英雄通关":c.Souvenir?(c.Owners.Count==1?"英雄专属纪念品":"通用纪念品"):c.Component?"古董中间件":"古董")){
                var label=T(group.Key+"   ·   "+group.Count(),13,group.First().Souvenir?Teal:Gold,true);
                label.Margin=M(3,5,0,6);marks.Children.Add(label);
                var grid=new UniformGrid{Columns=4,Margin=M(0,0,2,4)};
                foreach(var c in group)grid.Children.Add(BuildTile(c));
                marks.Children.Add(grid);
            }
            ResizeMarks();
        }
        if(visibleMarks.Count==0){
            var empty=Wrap(heroPage?"没有符合当前筛选的英雄。":"没有符合当前筛选的物品。",14);empty.Margin=M(6,14,0,12);marks.Children.Add(empty);
            var reset=CompactButton("重置筛选",ResetFilters);reset.Margin=M(6,0);reset.HorizontalAlignment=HorizontalAlignment.Left;marks.Children.Add(reset);
        }
        foreach(var c in visibleMarks){
            bool has=collected.Contains(c.Id);
            var b=markButtons[c.Id];var box=(Border)b.Tag;var check=(TextBlock)box.Child;
            check.Text=has?"✓":"";box.Background=C(has?Teal:"#131C23");box.BorderBrush=C(has?Teal:"#607181");
            b.Background=C(has?"#213938":"#212B34");b.BorderBrush=C(has?"#375A55":"#303D47");
            AutomationProperties.SetHelpText(b,(has?"已收集，可取消":"未收集，点击勾选")+" · "+c.Name);
            if(heroPage){AutomationProperties.SetHelpText(b,(has?"已通关":"未通关")+" · "+c.Name);continue;}
            var more=focusButtons[c.Id];
            more.Visibility=has?Visibility.Hidden:Visibility.Visible;
            more.Foreground=C(focusId==c.Id?Gold:Teal);more.Background=C(focusId==c.Id?"#41372B":"#27333D");
            more.BorderBrush=C(focusId==c.Id?"#947044":"#33414B");
        }
    }
    void ResetFilters(){
        subtype=filterState=filterKind=0;filterHero=null;focusId=null;
        suspendSearch=true;albumSearch.Clear();suspendSearch=false;RefreshAlbum(true);
    }
    static ToolTip CollectionTip(string content){
        return new ToolTip{Content=Wrap(content,13,White),MaxWidth=365,Background=C(Panel),BorderBrush=C(Line),Padding=M(10,7,10,7)};
    }
    Grid BuildTile(Collectible c){
        var row=G(null,new[]{-1.0,heroPage?0:22});row.Margin=M(2,2,3,3);
        var b=Btn("",()=>ChangeMarks(new[]{c.Id},!collected.Contains(c.Id)),"勾选 "+c.Name);
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=M(6,5,3,5);b.MinHeight=42;
        var g=G(null,new[]{21.0,heroPage?49:36,-1});
        var tick=T("",12,"#0E2424",true);tick.HorizontalAlignment=HorizontalAlignment.Center;
        var box=B(tick,null,Muted,3);box.Width=15;box.Height=15;box.HorizontalAlignment=HorizontalAlignment.Left;
        b.Tag=box;At(g,box);
        var icon=heroPage?Pic(c.Name,43,26):Pic(c.Id,31,26);icon.HorizontalAlignment=HorizontalAlignment.Left;At(g,icon,0,1);
        var text=Wrap(c.Name,12,White);text.LineHeight=15;At(g,text,0,2);
        b.Content=g;At(row,b);markButtons[c.Id]=b;
        string type=c.Souvenir?(c.Owners.Count==1?c.Owners.First().name+"专属":"纪念品"):c.Counts?"计入古董成就":"仅计入全部图鉴";
        b.ToolTip=CollectionTip(c.Name+"  ·  "+type+"\n"+c.Intro+(c.Component?"\n列出可合成对应古董的英雄。":""));
        AutomationProperties.SetAutomationId(b,"collect."+c.Id);
        if(heroPage){b.ToolTip=c.Name+"  ·  木偶王或更高难度通关";return row;}
        var owners=CompactButton("›",()=>ShowOwners(c.Id));owners.FontSize=18;owners.Padding=M();
        owners.VerticalAlignment=VerticalAlignment.Stretch;owners.Margin=M(1,0,0,0);
        owners.ToolTip="查看"+c.Name+"可选的 "+c.Owners.Count+" 位英雄";
        Label(owners,"查看可选英雄 "+c.Name);AutomationProperties.SetAutomationId(owners,"owners."+c.Id);
        At(row,owners,0,1);focusButtons[c.Id]=owners;
        return row;
    }
    void RenderRanks(List<Collectible> todo,bool finished){
        ranks.Children.Clear();rankButtons.Clear();
        rankTitle.Text=(heroPage?"可顺带补收的英雄":"可选英雄")+"   ·   "+scores.Count;
        focusReset.Visibility=focusId!=null?Visibility.Visible:Visibility.Collapsed;
        rankHint.Visibility=focusId==null?Visibility.Visible:Visibility.Collapsed;
        if(focusId!=null){
            var chip=Stack(true);var icon=Pic(focusId,26,21);icon.Margin=M(0,0,7,0);chip.Children.Add(icon);
            chip.Children.Add(T(collectionIndex[focusId].Name,13,Teal,true));chip.Children.Add(T("   ×",13,Muted));
            focusReset.Content=chip;focusReset.Padding=M(5,3,9,3);Label(focusReset,"取消物品筛选");
        }
        rankHint.Text=finished?"古董成就已达标，切到全部图鉴可继续":"未收集 "+todo.Count+" 件  ·  点击英雄查看缺项";
        if(heroPage)rankHint.Text="按可补收的物品数排序，点击查看清单";
        rankHint.ToolTip="点击英雄查看对应缺项。实际获得取决于当局的刷新和合成材料。";
        if(scores.Count==0){
            if(heroPage){ranks.Children.Add(Wrap("当前所列英雄没有可补收的物品。",14));return;}
            bool allDone=fullAlbum?collectionIndex.Keys.All(collected.Contains):
                    AchievementCount()>=db.antiqueGoal&&db.souvenirs.All(s=>collected.Contains(s.id));
            var done=Wrap(allDone?(fullAlbum?"图鉴已全部收集":"两项成就均已达标"):finished?"古董成就已达标":"当前范围内没有未收集的物品",17,Teal);
            done.Margin=M(5,21,5,13);ranks.Children.Add(done);
            if(!fullAlbum&&(finished||allDone)){
                var full=CompactButton("查看全部图鉴",()=>{fullAlbum=true;ResetFilters();});full.HorizontalAlignment=HorizontalAlignment.Left;ranks.Children.Add(full);
            }
            return;
        }
        foreach(var score in scores){
            bool concise=focusId!=null||(score.Missing.Length==1&&!score.Missing[0].Souvenir);
            var h=score.Hero;var row=G(null,new[]{57.0,-1,0,concise?0:50});
            var pic=Pic(h.name,49,31);pic.HorizontalAlignment=HorizontalAlignment.Left;At(row,pic);
            var main=Stack();main.VerticalAlignment=VerticalAlignment.Center;
            main.Children.Add(T(h.name,14,White,true));
            string note;
            if(focusId!=null){
                var c=collectionIndex[focusId];
                note=c.Souvenir?OpeningLabel(h,souvenirIndex[c.Id])+"  ·  "+PoolName(h,souvenirIndex[c.Id]):c.Component?"对应成品英雄池":"古董候选池";
            }else{
                var parts=new List<string>();
                if(score.Souvenirs!=0)parts.Add("纪念品 "+score.Souvenirs);
                if(score.Antiques!=0)parts.Add("古董 "+score.Antiques);
                note=String.Join("   /   ",parts);
                if(score.Missing.Length==1)note=score.Missing[0].Name;
            }
            var detail=T(note,11,Muted);detail.Margin=M(0,3,0,0);main.Children.Add(detail);
            At(row,main,0,1);
            if(!concise){
            var previews=Stack(true);previews.VerticalAlignment=VerticalAlignment.Center;At(row,previews,0,2);
            var value=T(score.Missing.Length+" 件",14,Teal,true);value.HorizontalAlignment=HorizontalAlignment.Right;At(row,value,0,3);
            }
            var b=Btn("",()=>SelectRank(h),"查看缺项 "+h.name);b.Content=row;b.Tag=score;b.Padding=M(8,7,9,7);b.Margin=M(2,1,5,4);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;Chosen(b,filterHero==h);
            var names=String.Join("、",score.Missing.Select(c=>c.Name));
            bool showOpening=focusId!=null&&collectionIndex[focusId].Souvenir;
            b.ToolTip=concise?CollectionTip(h.name+"  ·  "+names+(showOpening?"\n"+note:"")):CollectionTip(h.name+"  ·  可补收 "+score.Missing.Length+" 件\n"+names);
            AutomationProperties.SetAutomationId(b,"missing."+h.id);
            AutomationProperties.SetHelpText(b,score.Missing.Length+" 件，"+names+(showOpening?"。"+note:""));
            UpdatePreview(b);ranks.Children.Add(b);rankButtons[h.id]=b;
        }
    }
    void UpdatePreview(Button b){
        var row=(Grid)b.Content;var score=(HeroScore)b.Tag;
        if(row.Children.Count<3)return;
        var images=(StackPanel)row.Children[2];images.Children.Clear();
        var examples=score.Missing.OrderBy(c=>c.Owners.Count).Take(previewSlots);
        foreach(var c in examples){
            var pic=Pic(c.Id,27,22);pic.Margin=M(2,0);pic.ToolTip=c.Name;images.Children.Add(pic);
        }
        row.ColumnDefinitions[2].Width=L(images.Children.Count*31);
    }
}
}
