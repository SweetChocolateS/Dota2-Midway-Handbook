using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace MidwayAtlas {
public partial class Atlas {
    const int PartyShortcut=0x5C47;
    HwndSource partySource;
    Border directorySearch;
    Grid partyActions,partyDirectory;
    Button partyButton,partyMore,partyAll,partyEdit;
    TextBlock partyTitle;
    ScrollViewer partyView;
    StackPanel partyCards;
    Popup partyPopup;
    readonly Hero[] squad=new Hero[4];
    readonly Border[] squadRows=new Border[4];
    int localSlot=-1;
    bool partyMode,partySmall,partyShort,partyLowered,partyClosed;
    bool PartyVisible { get {return heroesMode && partyMode;} }
    CancellationTokenSource partyJob;
    string partyMessage,partySourceNote;
    bool partyLive;

    static Button SideAction(string text, Action action, string label=null) {
        var b=Btn(text,action,label);
        b.FontSize=12;b.MinHeight=26;b.Padding=M(5,3,5,3);
        return b;
    }
    void BuildPartySidebar(Border search) {
        directorySearch=search;
        partyActions=G(null,new[]{-1.0,5,-1});
        partyActions.Margin=M(0,0,2,0);
        partyAll=SideAction("‹ 全部英雄",ReturnToAll,"返回全部英雄");
        partyEdit=SideAction("调整阵容",()=>EditParty(-1));
        foreach(var b in new[]{partyAll,partyEdit}) {b.MinHeight=32;b.Padding=M(1,3,1,3);}
        At(partyActions,partyAll);At(partyActions,partyEdit,0,2);At(left,partyActions,1);
        partyDirectory=G(null,new[]{-1.0,76,3,20});
        partyDirectory.Margin=M(0,0,2,0);
        dirCount=T("",11,Muted,true);
        At(partyDirectory,dirCount);
        partyButton=SideAction("",()=>{if(partyJob!=null)CancelParty();else StartParty(false);},"本局英雄");
        partyTitle=T("本局英雄",12,Teal,true);
        var scan=Stack(true);
        var mark=new System.Windows.Shapes.Path{
            Data=Geometry.Parse("M5 1 H2 Q1 1 1 2 V5 M9 1 H12 Q13 1 13 2 V5 M1 9 V12 Q1 13 2 13 H5 M13 9 V12 Q13 13 12 13 H9 M3.5 7 H10.5"),
            Stroke=C(Teal),StrokeThickness=1.35,Width=14,Height=14,Margin=M(0,0,5,0),VerticalAlignment=VerticalAlignment.Center};
        scan.Children.Add(mark);scan.Children.Add(partyTitle);partyButton.Content=scan;
        partyButton.Padding=M(2,2,2,2);
        partyMore=SideAction("",MoreParty,"本局英雄更多选项");
        partyMore.Content=new System.Windows.Shapes.Path{
            Data=Geometry.Parse("M1 2 L5 6 L9 2"),Stroke=C(Muted),StrokeThickness=1.45,Width=10,Height=8};
        partyMore.Padding=M();partyMore.ToolTip="导入或粘贴截图、手动选择英雄、查看上次阵容";
        At(partyDirectory,partyButton,0,1);At(partyDirectory,partyMore,0,3);At(left,partyDirectory,2);
        partyCards=Stack();
        partyView=new ScrollViewer{Content=partyCards,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=M(0,0,1,0)};
        Label(partyView,"本局英雄列表");At(left,partyView,3);
        UpdatePartyDirectory();
    }
    void FitParty(double width,double height) {
        if(partyDirectory==null)return;
        bool small=width>0 && width<1120,shortList=height>0 && height<590;
        bool changed=partySmall!=small || partyShort!=shortList;
        partySmall=small;partyShort=shortList;
        UpdatePartyDirectory();
        if(changed && partyMode)DrawParty();
    }
    void UpdatePartyDirectory() {
        bool on=PartyVisible, busy=partyJob!=null;
        var normal=on?Visibility.Collapsed:Visibility.Visible;
        var live=on?Visibility.Visible:Visibility.Collapsed;
        directorySearch.Visibility=nav.Visibility=normal;
        partyActions.Visibility=partyView.Visibility=live;
        // A 790 x 470 window still offers all twelve category shortcuts.
        left.RowDefinitions[0].Height=L(on && partyShort?49:67);
        left.RowDefinitions[1].Height=L(on && partyShort?36:40);
        left.RowDefinitions[2].Height=L(on && partyShort?34:40);
        partyButton.Visibility=partyMore.Visibility=heroesMode?Visibility.Visible:Visibility.Collapsed;
        partyDirectory.ColumnDefinitions[1].Width=L(!heroesMode?0:partySmall?56:78);
        partyDirectory.ColumnDefinitions[2].Width=L(heroesMode?3:0);
        partyDirectory.ColumnDefinitions[3].Width=L(!heroesMode?0:partySmall?18:20);
        ((StackPanel)partyButton.Content).Children[0].Visibility=partySmall?Visibility.Collapsed:Visibility.Visible;
        dirCount.Margin=M(partySmall?1:2,0,0,0);
        int count=on?squad.Count(x=>x!=null):nav.Items.Count;
        if(on) {
            bool previous=count>0 && (busy || !string.IsNullOrEmpty(partyMessage));
            dirCount.Text=(previous?(partySmall?"上次 ":"上次阵容  "):(partySmall?"本局 ":"本局英雄  "))+count+"/4";
        }
        else if(heroesMode)dirCount.Text=(partySmall?"英雄  ":"英雄目录 / ")+count;
        else dirCount.Text=(page==Page.Gear?"成装":"古董")+"目录    /    "+count.ToString("00");
        dirCount.Foreground=C(on?Teal:Muted);
        dirCount.ToolTip=on?partySourceNote:null;
        partyTitle.Text=busy?"取消识别":on?"重新识别":"本局英雄";
        Label(partyButton,partyTitle.Text);
        partyButton.ToolTip=busy?"停止本次识别":("自动切到 Dota 2，识别自己和队友的四个头像"+
            (partySource!=null?"\n游戏内也可按 Ctrl + Alt + F7":"\n游戏内快捷键不可用，可使用此按钮"));
        partyEdit.IsEnabled=partyMore.IsEnabled=!busy;
    }

    void HandlePartyNavigation(Page target,string preferred) {
        if(partyPopup!=null)partyPopup.IsOpen=false;
        if(partyJob!=null)CancelParty();
        if(target==Page.Hero && partyMode && preferred!=null && squad.Any(x=>x!=null) &&
                  !squad.Any(h=>h!=null && h.name==preferred)) {
            // Links in a recipe or a souvenir can point outside this match.
            partyMode=false;
        }
    }
    void ReturnToAll() {
        CancelParty();partyMode=false;partyMessage=null;
        Switch(Page.Hero,lastHero);
        if(nav.SelectedItem!=null)nav.ScrollIntoView(nav.SelectedItem);
    }
    void ShowSquad(int slot) {
        partyMode=true;partyMessage=null;
        var target=slot>=0?squad[slot]:null;
        if(target==null)target=squad.FirstOrDefault(x=>x!=null);
        if(target!=null)Switch(Page.Hero,target.name);
        UpdatePartyDirectory();DrawParty();partyView.ScrollToTop();
    }
    void HighlightParty() {
        for(int i=0;i<4;i++) {
            var row=squadRows[i];if(row==null)continue;
            bool selected=squad[i]!=null && squad[i]==hero;
            row.Background=C(selected?"#322F2B":"#1E2831");
            row.BorderBrush=C(selected?"#937747":"#303E49");
        }
    }
    void PickParty(int slot,int tab) {
        if(partyJob!=null)CancelParty();
        Hero h=squad[slot];
        if(h==null){EditParty(slot);return;}
        if(tab>=0){
            showAugments=false;showSouvenirs=tab==2;
            if(tab==2)openingOnly=false;
        }
        Switch(Page.Hero,h.name);
        if(tab==1 && gearPool.Items.Count>0) {
            gearPool.SelectedIndex=0;
            gearPool.ScrollIntoView(gearPool.SelectedItem);
        }
    }
    static string PartySummary(Hero h) {
        return h.antiques.Length+" 件古董  ·  "+h.gear.Length+" 件成装  ·  "+h.Souvenirs.Count()+" 件纪念品";
    }
    void DrawParty() {
        partyCards.Children.Clear();
        Array.Clear(squadRows,0,4);
        if(partyJob!=null || !string.IsNullOrEmpty(partyMessage)) {
            string note=partyJob!=null?(partyLive?"正在识别队伍…\n请让 Dota 2 保持在前台。":"正在识别对局截图…"):partyMessage;
            var text=Wrap(note,12,partyJob!=null?Teal:Gold);
            var msg=B(text,"#172028",Line,5,M(8,7,8,7));msg.Margin=M(0,0,2,7);
            partyCards.Children.Add(msg);
        }
        if(!squad.Any(h=>h!=null)) {
            if(partyJob==null) {
                foreach(var b in new[]{SideAction("导入对局截图",FileParty),SideAction("粘贴对局截图",PasteParty),SideAction("手动选择英雄",()=>EditParty(0))}) {
                    b.MinHeight=31;b.Margin=M(0,0,2,6);partyCards.Children.Add(b);
                }
            }
            return;
        }
        for(int i=0;i<4;i++) {
            int slot=i;Hero h=squad[i];
            var content=Stack();
            var card=B(content,"#1E2831",Line,6);card.Margin=M(0,0,2,partyShort?4:8);
            partyCards.Children.Add(card);squadRows[i]=card;
            if(h==null) {
                var add=SideAction("＋  补选第 "+(slot+1)+" 位",()=>EditParty(slot));
                add.MinHeight=partyShort?45:68;add.Foreground=C(Teal);
                content.Children.Add(add);continue;
            }
            bool compact=partySmall || partyShort;
            var head=G(null,new[]{compact?36.0:49,-1,slot==localSlot?(partySmall?12:35):0});
            var icon=Pic(h.name,compact?31:42,partyShort?20:partySmall?23:29);
            icon.HorizontalAlignment=HorizontalAlignment.Left;At(head,icon);
            var name=T(h.name,compact?12:14,White,true);
            name.TextWrapping=TextWrapping.Wrap;name.TextTrimming=TextTrimming.None;
            At(head,name,0,1);
            if(slot==localSlot) {
                var id=Pill(partySmall?"我":"自己",Teal,"#223D3D");
                id.Padding=partySmall?M():M(5,2,5,2);
                At(head,id,0,2);
            }
            string desc=h.name+(slot==localSlot?"  ·  自己":"");
            var open=SideAction("",()=>PickParty(slot,-1),desc);
            open.Content=head;open.MinHeight=partyShort?25:41;
            open.ToolTip=desc+"\n"+PartySummary(h);
            open.Background=Brushes.Transparent;open.BorderThickness=M();
            open.Padding=partyShort?M(4,1,3,1):partySmall?M(4,4,3,4):M(7,4,5,4);
            open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            content.Children.Add(open);
            {
                var links=G(null,new[]{-1.0,1,-1,1,-1.23});
                var counts=new[]{h.antiques.Length,h.gear.Length,h.Souvenirs.Count()};
                var kinds=new[]{"古董","成装","纪念品"};
                for(int j=0;j<3;j++) {
                    int tab=j;
                    string kind=kinds[j],full=h.name+" · "+kind+"候选 "+counts[j];
                    var b=SideAction(partySmall?kind:kind+" "+counts[j],()=>PickParty(slot,tab),full);
                    b.Padding=M();b.MinHeight=partyShort?19:26;b.BorderThickness=M();b.Background=Brushes.Transparent;
                    b.Foreground=C(j==0?Gold:j==1?Muted:Teal);b.ToolTip=full;b.FontSize=11;
                    At(links,b,0,j*2);
                    if(j!=0)At(links,B(null,Line),0,j*2-1);
                }
                var border=B(links,null,Line);border.BorderThickness=M(0,1,0,0);
                content.Children.Add(border);
            }
        }
        HighlightParty();
    }

    void PopParty(FrameworkElement anchor,UIElement child,PlacementMode place) {
        if(partyPopup!=null)partyPopup.IsOpen=false;
        var host=B(child,"#1A222B","#495A69",7,M(9,8,9,8));
        host.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){partyPopup.IsOpen=false;e.Handled=true;}};
        partyPopup=new Popup{PlacementTarget=anchor,Placement=place,Child=host,StaysOpen=false,AllowsTransparency=true,
            HorizontalOffset=place==PlacementMode.Right?5:0,VerticalOffset=place==PlacementMode.Bottom?4:0};
        partyPopup.IsOpen=true;
        host.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    void MoreParty() {
        if(partyJob!=null)return;
        var menu=Stack();menu.Width=178;
        Action<string,Action> option=(title,run)=>{
            var b=SideAction(title,()=>{partyPopup.IsOpen=false;run();});
            b.Margin=M(0,2,0,2);b.Padding=M(10,6,10,6);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;
            menu.Children.Add(b);
        };
        if(!PartyVisible && squad.Any(x=>x!=null))
            option("查看上次阵容",()=>ShowSquad(localSlot));
        option("导入对局截图…",FileParty);
        option("粘贴对局截图",PasteParty);
        option("手动选择英雄",()=>EditParty(0));
        PopParty(partyMore,menu,PlacementMode.Bottom);
    }
    void EditParty(int slot) {
        if(partyJob!=null)return;
        var draft=(Hero[])squad.Clone();
        int at=slot<0?Array.IndexOf(draft,null):slot;
        if(at<0)at=0;
        var ui=Stack();ui.Width=Math.Min(518,Math.Max(380,ActualWidth-248));
        var heading=T("调整阵容",16,White,true);heading.Margin=M(5,2,0,8);ui.Children.Add(heading);
        var tabs=new UniformGrid{Rows=1,Columns=4};
        ui.Children.Add(tabs);
        var editLine=G(null,new[]{-1.0,78});editLine.Margin=M(4,6,2,4);ui.Children.Add(editLine);
        var instruction=T("",12,Muted);At(editLine,instruction);
        var clearSlot=SideAction("清空此位",()=>{});
        At(editLine,clearSlot,0,1);
        var choices=new UniformGrid{Columns=6};
        var scroll=new ScrollViewer{Content=choices,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=Math.Max(136,Math.Min(360,SystemParameters.WorkArea.Height*.68-112))};
        ui.Children.Add(scroll);
        var controls=G(null,new[]{-1.0,80,6,80});controls.Margin=M(2,8,2,3);
        ui.Children.Add(controls);
        var cancel=SideAction("取消",()=>partyPopup.IsOpen=false);
        var apply=SideAction("应用阵容",()=>{
            partyPopup.IsOpen=false;
            Array.Copy(draft,squad,4);
            if(localSlot>=0 && squad[localSlot]==null)localSlot=-1;
            partySourceNote="手动调整的阵容";ShowSquad(slot>=0?slot:localSlot);
        });
        apply.Foreground=C(Teal);At(controls,cancel,0,1);At(controls,apply,0,3);
        var count=T("",12,Muted);At(controls,count);
        Action refresh=delegate {
            int n=draft.Count(x=>x!=null);
            apply.IsEnabled=n>0;
            clearSlot.IsEnabled=draft[at]!=null;
            count.Text="已选 "+n+" / 4";
            instruction.Text="为第 "+(at+1)+" 位选择英雄";
            tabs.Children.Clear();
            for(int i=0;i<4;i++) {
                int id=i;
                var h=draft[i];
                var b=SideAction(h!=null?h.name:"＋ 第 "+(i+1)+" 位",()=>{});
                b.Tag=id;b.Margin=M(2,0,2,0);b.MinHeight=32;
                b.Background=C(id==at?"#3F372D":"#202830");
                b.Foreground=C(id==at?Gold:Muted);
                b.BorderBrush=C(id==at?"#91774D":Line);
                tabs.Children.Add(b);
            }
            foreach(Button b in choices.Children) {
                bool picked=draft[at]==(Hero)b.Tag;
                b.Background=C(picked?"#34473F":"#202830");
                b.BorderBrush=C(picked?Teal:Line);
            }
        };
        clearSlot.Click+=delegate {draft[at]=null;refresh();};
        tabs.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{
            var button=e.Source as Button;
            if(button!=null && button.Tag is int){at=(int)button.Tag;refresh();}
        }));
        foreach(var h in db.heroes.OrderBy(q=>q.name,StringComparer.Create(CN,false))) {
            Hero choice=h;
            var b=SideAction("",()=>{
                draft[at]=choice;
                for(int offset=1;offset<4;offset++) {
                    int next=(at+offset)%4;
                    if(draft[next]==null){at=next;break;}
                }
                refresh();
            },h.name);
            var pair=Stack();pair.Children.Add(Pic(h.name,42,26));
            var text=T(h.name,11,White);text.HorizontalAlignment=HorizontalAlignment.Center;text.Margin=M(0,2,0,0);
            pair.Children.Add(text);b.Content=pair;b.Tag=choice;b.ToolTip=h.name;
            b.Padding=M(0,3,0,3);b.Margin=M(2,2,2,2);choices.Children.Add(b);
        }
        refresh();
        PopParty(PartyVisible?partyEdit:partyButton,ui,PlacementMode.Right);
    }
    void FileParty() {
        var dialog=new OpenFileDialog{Title="选择包含左上角队伍头像的对局截图",Filter="对局截图|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff",Multiselect=false};
        if(dialog.ShowDialog(this)==true)ReadParty(dialog.FileName,null,false,false);
    }
    void PasteParty() {
        try {PastePartyData(Clipboard.GetDataObject());}
        catch(Exception){FailParty("无法读取剪贴板，请从文件导入。");}
    }
    void PastePartyData(IDataObject data) {
        try {
            if(data!=null) {
                var image=PngFromClipboard(data,"PNG")??PngFromClipboard(data,"image/png");
                if(image==null && data.GetDataPresent(DataFormats.Bitmap,true))image=data.GetData(DataFormats.Bitmap,true) as BitmapSource;
                if(image!=null) {
                    if(!image.IsFrozen)image=(BitmapSource)image.GetAsFrozen();
                    ReadParty(null,image,false,false);return;
                }
                if(data.GetDataPresent(DataFormats.FileDrop,true)) {
                    var files=data.GetData(DataFormats.FileDrop,true) as string[];
                    if(files!=null && files.Length==1){ReadParty(files[0],null,false,false);return;}
                }
            }
            FailParty("剪贴板中没有单张对局截图。");
        } catch(Exception){FailParty("无法读取剪贴板，请从文件导入。");}
    }
    void FailParty(string message) {
        partyMode=true;
        partyMessage=message+(squad.Any(h=>h!=null)?"\n已保留上次阵容。":"");
        UpdatePartyDirectory();DrawParty();partyView.ScrollToTop();
    }
    void ApplyParty(PartyReader.Outcome result) {
        if(result.Team==null){FailParty(result.Message);return;}
        var team=result.Team;
        var fresh=team.Ids.Select(id=>db.heroes.FirstOrDefault(h=>h.id==id)).ToArray();
        if(!fresh.Any(h=>h!=null)){FailParty("没有找到匹配的英雄。");return;}
        Array.Copy(fresh,squad,4);
        localSlot=team.Local;
        partySourceNote=result.Source;
        showSouvenirs=showAugments=false;
        ShowSquad(localSlot);
    }
    void RestorePartyPin() {
        if(partyLowered && !partyClosed)Topmost=true;
        partyLowered=false;
    }
    void CancelParty() {
        if(partyJob==null)return;
        partyJob.Cancel();partyJob=null;RestorePartyPin();
        partyMessage=null;
        if(!squad.Any(h=>h!=null))partyMode=false;
        UpdatePartyDirectory();DrawParty();
    }
    void StartParty(bool fromGame) {
        if(partyJob!=null || partyClosed)return;
        OpenPartyPage();
        ReadParty(null,null,true,fromGame);
    }
    void OpenPartyPage() {
        LeaveTool();
        if(scanning) {
            // A game hotkey can arrive while a collection review is open.
            // Keep the preview and manual checks without applying them.
            if(pending!=null) {
                ++scanRequest;scanning=false;SetScanBusy(false);
                scanPane.Visibility=Visibility.Collapsed;
            } else CloseScan();
        }
        if(collecting)ToggleCollection();
        if(!heroesMode)Switch(Page.Hero,lastHero);
    }
    async void ReadParty(string path,BitmapSource image,bool live,bool fromGame) {
        if(partyJob!=null || partyClosed)return;
        if(partyPopup!=null)partyPopup.IsOpen=false;
        var request=partyJob=new CancellationTokenSource();
        var token=request.Token;
        partyMode=true;partyLive=live;partyMessage=null;
        UpdatePartyDirectory();DrawParty();partyView.ScrollToTop();
        PartyReader.Outcome response=null;
        try {
            if(live) {
                if(Topmost){partyLowered=true;Topmost=false;}
                if(!PartyReader.BringGameForward())
                    response=new PartyReader.Outcome{Message="没有找到 Dota 2 窗口。请进入对局后重试，或导入对局截图。"};
                else response=await Task.Run(()=>PartyReader.Live(token),token);
            } else response=await Task.Run(()=>PartyReader.Picture(path,image),token);
        } catch(OperationCanceledException) {return;}
          catch(InvalidDataException ex){response=new PartyReader.Outcome{Message=ex.Message};}
          catch(Exception) {
            response=new PartyReader.Outcome{Message=live?"无法读取游戏窗口。请试用无边框窗口或导入对局截图。":
                "无法读取这张图片，请使用 PNG、JPG 或 BMP 对局截图。"};
        } finally {
            if(partyJob==request){partyJob=null;RestorePartyPin();}
            request.Dispose();
        }
        if(token.IsCancellationRequested || partyClosed || !PartyVisible || response==null)return;
        ApplyParty(response);
        // Never steal focus after the user switched away. A hotkey started
        // inside the game leaves it in the foreground for uninterrupted play.
        if(live && !fromGame && PartyReader.IsGameFront())Activate();
    }
    bool PartyKey(KeyEventArgs e) {
        if(partySource==null && (e.Key==Key.F7 || e.SystemKey==Key.F7) &&
           Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Alt)) {
            e.Handled=true;
            if(!e.IsRepeat && !ScanWarningOpen)StartParty(false);
            return true;
        }
        if(PartyVisible && !ToolOpen && !collecting && partyJob!=null && e.Key==Key.Escape){
            e.Handled=true;CancelParty();return true;
        }
        return false;
    }
    void RegisterPartyShortcut() {
        var src=PresentationSource.FromVisual(this) as HwndSource;
        if(src!=null && RegisterHotKey(src.Handle,PartyShortcut,0x4003,0x76)) {
            partySource=src;src.AddHook(PartyHook);
        }
        UpdatePartyDirectory();
    }
    IntPtr PartyHook(IntPtr hwnd,int message,IntPtr key,IntPtr data,ref bool handled) {
        if(message==0x0312 && key.ToInt32()==PartyShortcut && IsEnabled && !ScanWarningOpen) {
            bool game=PartyReader.IsGameFront();
            if(game || PartyReader.IsFront(hwnd)) {
                handled=true;StartParty(game);
            }
        }
        return IntPtr.Zero;
    }
    void ShutdownParty() {
        partyClosed=true;
        if(partyJob!=null){partyJob.Cancel();partyJob=null;}
        if(partyPopup!=null)partyPopup.IsOpen=false;
        if(partySource!=null && !partySource.IsDisposed) {
            UnregisterHotKey(partySource.Handle,PartyShortcut);partySource.RemoveHook(PartyHook);
        }
        partySource=null;
    }
}
}
