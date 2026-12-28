using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MidwayAtlas {
public partial class Atlas {
    const string SimInset="#171720",SimOn="#49382B",SimEdge="#BB9557",SimAdded="#203B38",SimMint="#92DCCA",SimWarning="#F5AE88";
    Grid simPane,simBanner,simCols,simLeft,simMiddle,simRight,simPopup;
    Button simButton;
    string simDirectory,simHeroAtOpen,simMessage;
    SimEngine sim;
    SimPlan plan;
    SimResult simulation;
    bool SimOpen {get{return simPane!=null&&simPane.Visibility==Visibility.Visible;}}
    Hero SimHero {get{return sim.Heroes[plan.hero];}}
    SimSlot CurrentSlot {get{return plan.bag[simItem];}}
    SimSlotResult CurrentResult {get{return simulation.Slots[simItem];}}
    sealed class SimHistory {
        public SimPlan Plan;
        public string Saved,SaveWarning;
        public readonly List<SimPlan> Undo=new List<SimPlan>(), Redo=new List<SimPlan>();
    }
    readonly Dictionary<string,SimHistory> simHistories=new Dictionary<string,SimHistory>();
    SimHistory SimPast {get{return simHistories[plan.hero];}}
    string simTarget="",simSkill="";
    int simItem,simHole,simPool,simGemTab,simScope,simFilter;
    bool simOnlyChanged,simPicked,simAuto,simSmall,simLow,simTight,simIgnore,simWide,simCompactSearch;
    static readonly string[] simPoolNames={"成装","古董","纪念品","散件"};
    static readonly string[] simGemNames={"技能","装备","纪念品","特殊"};
    static readonly string[] simFilterNames={"全部","技能","纪念品","装备"};
    static readonly string[] simStats={"力量","敏捷","智力"};
    bool ActiveSimControl(FrameworkElement owner){
        if(!SimOpen||simulation==null||windowClosed)return false;
        var layer=simPopup.Visibility==Visibility.Visible?simPopup:simPicker>=0?simSelector:simPane;
        return ActiveControl(owner,layer);
    }
    Button SimBtn(string title,Action click,bool on=false,string tip=null,double size=12){
        Button b=null;
        b=Btn(title,()=>{if(ActiveSimControl(b))click();});
        b.SetResourceReference(Control.TemplateProperty,"SimControl");
        b.HorizontalContentAlignment=HorizontalAlignment.Center;b.VerticalContentAlignment=VerticalAlignment.Center;
        b.MinHeight=25;b.FontSize=size;b.Padding=M(6,4,6,4);
        b.FontWeight=on?FontWeights.SemiBold:FontWeights.Normal;
        b.Foreground=C(on?HudGold:"#C4BECD");b.Background=C(on?SimOn:"#23222F");
        b.BorderBrush=C(on?SimEdge:"#46414E");b.ToolTip=tip;
        return b;
    }
    Button SimRow(string name,UIElement content,Action click,bool active,string tip=null){
        var b=SimBtn(name,click,active,tip);b.Content=content;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.Background=C(active?SimOn:"#24242F");b.Padding=M(6,5,6,5);b.Margin=M(0,0,3,4);
        b.BorderBrush=C(active?SimEdge:"#393746");b.VerticalContentAlignment=VerticalAlignment.Center;
        return b;
    }
    static void SimState(Button b,bool enabled){
        b.IsEnabled=enabled;b.Opacity=enabled?1:.42;
    }
    static TextBlock SimRight(string text,double size=12,string ink=Muted,bool bold=false) {
        var t=T(text,size,ink,bold);t.HorizontalAlignment=HorizontalAlignment.Right;return t;
    }
    static ScrollViewer SimScroll(out StackPanel content,string label) {
        var s=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,Focusable=false};
        Label(s,label);content=Stack();s.Content=content;return s;
    }
    Grid SimTabs(string[] names,int selected,Action<int> change,double font=12){
        var g=G(null,Enumerable.Repeat(-1.0,names.Length).ToArray());
        for(int i=0;i<names.Length;i++){
            int n=i;var b=SimBtn(names[i],()=>change(n),i==selected,null,font);
            b.Margin=M(0,0,i+1<names.Length?3:0,0);b.Padding=M(0,4,0,4);At(g,b,0,i);
        }return g;
    }
    Border SimSearch(string text,out TextBox box,Action change){
        var g=G(null,new[]{-1.0,23});
        var hint=T(text,12,Soft);hint.IsHitTestVisible=false;At(g,hint);
        var input=new TextBox{Foreground=C(White),Background=Brushes.Transparent,CaretBrush=C(Gold),SelectionBrush=C("#77664A"),BorderThickness=M(),Padding=M(),FontSize=12,VerticalContentAlignment=VerticalAlignment.Center};
        Label(input,text);At(g,input);box=input;
        var x=SimBtn("×",()=>{input.Clear();input.Focus();},false,"清空搜索",14);
        x.Padding=M();x.MinHeight=19;x.BorderThickness=M();x.Background=Brushes.Transparent;At(g,x,0,1);
        input.TextChanged+=delegate{hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;change();};
        var frame=B(g,"#11121B","#463F4C",2,M(8,0,1,0));frame.Height=29;frame.VerticalAlignment=VerticalAlignment.Center;
        return frame;
    }
    static void FillGrid(Grid g,UIElement child){g.Children.Clear();At(g,child);}
    static void SimQuiet(Button b){b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;}
    static string SimItemKey(int i){return "@"+i;}
    void ToggleSimulation(){
        if(SimOpen){CloseSimulation();return;}
        string desired=hero!=null?hero.id:null;
        if(sim==null)sim=new SimEngine(db);
        if(simPane==null)BuildSimulation();
        EnterTool(simPane,"强化模拟  ·  选装备和强化，再在「所有强化」中选择孔位");
        UpdateHeader();
        FitSimulation(root.ActualWidth,root.ActualHeight);
        if(plan==null||desired!=null&&desired!=simHeroAtOpen)LoadSimHero(desired??"crystal_maiden");
        else PaintSimulation(true);
        simHeroAtOpen=desired;
        simButton.Focus();
    }
    void CloseSimulation(){
        if(!SimOpen)return;
        HideSelector();
        RestorePage(simPane);simButton.Focus();
    }
    void BuildSimulation(){
        simPane=G(new[]{52.0,-1,150});simPane.Visibility=Visibility.Collapsed;At(root,simPane,1);
        simBanner=G();At(simPane,SimSurface(simBanner,true));
        simCols=G(null,new[]{-1.0,0,0,0,0});
        BuildSimPool();BuildSimCenter();BuildSimReport();BuildHud();BuildStage();BuildSelector();
        simPopup=new Grid{Visibility=Visibility.Collapsed,Background=C("#CE10181F")};
        Grid.SetRowSpan(simPopup,3);At(simPane,simPopup);
        KeyboardNavigation.SetTabNavigation(simPopup,KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetControlTabNavigation(simPopup,KeyboardNavigationMode.Cycle);
        simPopup.PreviewMouseDown+=OverviewRightDown;
        simPopup.MouseLeftButtonDown+=(s,e)=>{if(e.OriginalSource==simPopup)CloseSimLayer();};
    }
    void FitSimulation(double w,double h){
        if(!SimOpen||w<100||h<100)return;
        bool small=w<1060,tight=w<920,low=h<605,wide=w>=1150;
        int mode=w<880?3:w<1050?4:w<1190?5:6;
        double targetHeight=h<480?96:h<550?108:tight?115:small||h<640?125:h<730?142:w<1200?148:w<1480?160:175;
        bool rebuild=overviewColumns!=mode||hudHeight!=targetHeight||small!=simSmall||tight!=simTight||low!=simLow||wide!=simWide;
        simSmall=small;simTight=tight;simLow=low;simWide=wide;
        hudHeight=targetHeight;overviewColumns=mode;
        simPane.Margin=M(0,0,0,0);simCols.Margin=M();
        simPane.RowDefinitions[0].Height=L(low?39:49);simPane.RowDefinitions[2].Height=L(targetHeight+(low?30:37));
        if(simSelectorFrame!=null)simSelectorFrame.Margin=M(small?9:22,low?5:15,small?9:22,low?5:15);
        SizeSimCenter();SizeSimPool();SizeSimReport();
        if(rebuild&&plan!=null){
            PaintSimulation(false);
            if(overviewBody!=null&&simPopup.Visibility==Visibility.Visible)OpenOverview();
        }
    }
    void LoadSimHero(string id){
        string warning=null;
        SimHistory history;
        if(!simHistories.TryGetValue(id,out history)){
            history=simHistories[id]=new SimHistory{Plan=SimSave.Load(simDirectory,sim,id,out warning)};
            history.Saved=SimSave.Json().Serialize(history.Plan);
        }
        plan=history.Plan;
        simItem=simHole=simPool=simGemTab=simScope=simFilter=0;
        simSkill=simTarget="";simPicked=simAuto=simOnlyChanged=false;
        int first=Array.FindIndex(plan.bag,s=>s.item!=null&&s.gems.Any(x=>x==null));
        if(first<0)first=Array.FindIndex(plan.bag,s=>s.item!=null);
        simItem=Math.Max(0,first);simHole=FirstSocket(CurrentSlot);
        simIgnore=true;simFind.Clear();gemFind.Clear();simIgnore=false;
        simMessage=warning;simTrail.Clear();HideSimPopup();DismissSelectorView();
        Recalculate(true,true);simPoolScroll.ScrollToTop();
    }
    void SimEdit(Action action,string message,bool top=true){
        var track=SimPast;track.Undo.Add(plan.Clone());if(track.Undo.Count>64)track.Undo.RemoveAt(0);
        bool wand=plan.HasScepter(),crystal=plan.shard;
        track.Redo.Clear();action();simMessage=message;
        if(!wand&&plan.HasScepter())RevealUpgrade("神杖");
        if(!crystal&&plan.shard)RevealUpgrade("魔晶");
        SaveSim(top);
    }
    void RevealUpgrade(string label){
        var newGems=sim.EligibleSkills(plan).Where(a=>a.pool==label).ToList();
        if(newGems.Count==0)return;
        simSkill=label;simGemTab=0;simIgnore=true;gemFind.Clear();simIgnore=false;
        SimFocus(newGems[0].skills[0]);gemScroll.ScrollToTop();
        simMessage=(simMessage??"")+"  ·  "+label+"新增 "+newGems.Count+" 项强化，点击「技能」查看全部";
    }
    void SaveSim(bool top){
        var history=SimPast;history.Plan=plan;
        SimSave.StoreCurrent(simDirectory,sim,plan,ref history.Saved,out history.SaveWarning);
        Recalculate(top,false);
    }
    void UndoSim(bool redo=false){
        var t=SimPast;
        var from=redo?t.Redo:t.Undo;var dest=redo?t.Undo:t.Redo;
        if(from.Count==0){SimNotice(redo?"没有可重做的操作":"没有可撤销的操作");return;}
        dest.Add(plan);plan=from[from.Count-1];from.RemoveAt(from.Count-1);
        simMessage=redo?"已重做":"已撤销";simAuto=false;simScope=simFilter=0;simTarget=simSkill="";
        simHole=FirstSocket(CurrentSlot);SaveSim(true);
    }
    void Recalculate(bool resultsTop,bool gemsTop){
        simulation=sim.Calculate(plan);
        if((simSkill=="神杖"&&!plan.HasScepter())||(simSkill=="魔晶"&&!plan.shard)
            ||(sim.Skills.ContainsKey(simSkill)||sim.Relics.ContainsKey(simSkill))&&!simulation.Powers.ContainsKey(simSkill))simSkill="";
        if((sim.Skills.ContainsKey(simTarget)||sim.Relics.ContainsKey(simTarget))&&!simulation.Powers.ContainsKey(simTarget))simTarget="";
        simHole=SimEngine.Clamp(simHole,0,Math.Max(0,CurrentSlot.gems.Length-1));
        PaintSimulation(resultsTop);
        if(gemsTop)gemScroll.ScrollToTop();
    }
    void PaintSimulation(bool resultsTop){
        if(plan==null||simulation==null||!SimOpen)return;
        RenderSimBanner();RenderSimCenter();RenderSimStage();
        if(simPicker==0)RenderSimPool();
        if(simPicker==1)RenderSimGems();
        if(simPicker==2)RenderSimReport(resultsTop);
        DrawSelectorBars();
        SimNotice(simMessage);
    }
    void SimNotice(string msg){
        if(!SimOpen)return;
        string warning=plan==null?null:SimPast.SaveWarning;
        if(warning==null&&simulation!=null&&simulation.Locked>0)warning=simulation.Alerts.FirstOrDefault();
        footer.Foreground=C(warning==null?Muted:SimWarning);
        footer.Text=warning??msg??"先选装备和纪念品，再选择强化并点击目标孔位  ·  悬停查看属性  ·  Ctrl+Z 撤销  ·  每位英雄自动保存";
    }
    void SimFocus(string key,bool clearFilter=true){
        simTarget=key;
        if(clearFilter){simFilter=0;simOnlyChanged=false;return;}
        if(simFilter!=0){
            int kind=key.StartsWith("@",StringComparison.Ordinal)?3:sim.Relics.ContainsKey(key)?2:sim.Skills.ContainsKey(key)?1:0;
            if(simFilter!=kind)simFilter=0;
        }
    }
    bool SimKey(KeyEventArgs e){
        if(simPopup.Visibility==Visibility.Visible){
            if(overviewBody!=null&&Keyboard.Modifiers==ModifierKeys.Control&&(e.Key==Key.Z||e.Key==Key.Y)){
                UndoOverview(e.Key==Key.Y);e.Handled=true;return true;
            }
            if(e.Key==Key.Escape){CloseSimLayer();e.Handled=true;return true;}
            return false;
        }
        if(simPicker<0&&e.Key==Key.System&&(e.SystemKey==Key.LeftAlt||e.SystemKey==Key.RightAlt)&&!e.IsRepeat){
            SwitchTipDetail();e.Handled=true;return true;
        }
        bool ctrl=Keyboard.Modifiers==ModifierKeys.Control;
        if(e.Key==Key.Escape&&simPicker>=0&&!(Keyboard.FocusedElement is TextBox&&((TextBox)Keyboard.FocusedElement).Text!="")){
            HideSelector();e.Handled=true;return true;
        }
        if(ctrl&&e.Key==Key.F){
            if(simPicker==0){simFind.Focus();simFind.SelectAll();e.Handled=true;return true;}
            if(simPicker!=1)OpenGemPicker();
            RevealGemSearch();gemFind.Focus();gemFind.SelectAll();e.Handled=true;return true;}
        if(ctrl&&(e.Key==Key.Z||e.Key==Key.Y)&&!(Keyboard.FocusedElement is TextBox)){
            UndoSim(e.Key==Key.Y);e.Handled=true;return true;
        }
        if(e.Key==Key.Escape&&simPicker==1&&simLow&&simCompactSearch){ToggleGemSearch();e.Handled=true;return true;}
        if(e.Key==Key.Escape&&Keyboard.FocusedElement is TextBox){
            var box=(TextBox)Keyboard.FocusedElement;
            if(box.Text!=""){box.Clear();e.Handled=true;return true;}
        }
        if(!(Keyboard.FocusedElement is TextBox)&&Keyboard.Modifiers==ModifierKeys.None){
            int n=(int)e.Key-(int)Key.D1;
            if(n>=0&&n<6){PickSimItem(n);e.Handled=true;return true;}
            if(e.Key==Key.Delete&&simPicker<0&&simTarget==SimItemKey(simItem)){ClearGem(false);e.Handled=true;return true;}
        }
        return false;
    }
    void RenderSimBanner(){
        var h=SimHero;
        var row=G(null,new[]{simTight?150.0:simSmall?169:202,-1,simTight?197:simSmall?230:278});row.Margin=M(simSmall?6:10,0,simSmall?6:10,0);
        var heroRow=G(null,new[]{simSmall?40.0:55,-1,14});var portrait=Pic(h.name,simSmall?34:47,simSmall?23:29);
        portrait.HorizontalAlignment=HorizontalAlignment.Left;At(heroRow,portrait);
        var heroLabel=T(h.name,simSmall?13:15,White,true);At(heroRow,heroLabel,0,1);At(heroRow,T("▾",14,Gold),0,2);
        var choose=SimRow("选择英雄",heroRow,SimChooseHero,false,h.name+"  ·  点击切换英雄");choose.Margin=M(0,0,7,0);
        choose.Background=C(SimInset);choose.Padding=M(6,simLow?3:5,6,simLow?3:5);At(row,choose);
        var options=Stack(true);
        var levels=SimBtn((simTight?"等级 ":"英雄等级 ")+plan.level+"  ▾",ShowSimLevels,false,"设置英雄等级、技能等级和附加属性");
        levels.Margin=M(0,0,simSmall?5:9,0);levels.MinHeight=30;options.Children.Add(levels);
        foreach(var type in new[]{SimEngine.Scepter,SimEngine.Shard}){
            bool staff=type==SimEngine.Scepter;
            bool on=staff?plan.HasScepter():plan.shard;
            string label=staff?"神杖":"魔晶";
            var group=Stack(true);var pic=Pic(type,23,17);pic.Margin=M(0,0,5,0);group.Children.Add(pic);
            group.Children.Add(T((on?"✓ ":"")+label,12,on?SimMint:Muted,on));
            var b=SimBtn(label,()=>ToggleUpgrade(staff),false);
            HudHint(b,Art(type),label,UpgradeTip(staff));
            b.Content=group;b.Margin=M(0,0,simSmall?4:8,0);b.MinHeight=30;
            if(on){b.Background=C(SimAdded);b.BorderBrush=C("#467A6C");}
            options.Children.Add(b);
        }
        int used=sim.Conditions(plan).Count(x=>SimEngine.Input(plan,x.Id,x.Initial)!=x.Initial);
        var cond=SimBtn((simSmall?"条件":"模拟条件")+(used>0?" "+used:"")+" ▾",ShowSimConditions,used>0,"设置叠层数、击杀数和实际命中次数等条件");
        cond.MinHeight=30;cond.Padding=M(6,4,6,4);options.Children.Add(cond);
        if(simWide){
            var total=T("强化孔   "+simulation.Used+" / "+simulation.Holes,12,HudGold);total.Margin=M(12,0,0,0);
            total.ToolTip="已镶嵌 / 当前六格的强化孔总数";options.Children.Add(total);
        }
        At(row,options,0,1);
        var tools=G(null,new[]{-1.0,-1,-1,simTight?31:simSmall?41:67});
        var undo=SimBtn("撤销",()=>UndoSim(),false,"撤销上一步  ·  Ctrl+Z");
        var redo=SimBtn("重做",()=>UndoSim(true),false,"重做  ·  Ctrl+Y");
        var clear=SimBtn("重置",ResetSimulation,false,"清空当前英雄的整个方案，可撤销");
        var help=SimBtn(simSmall?"?":"说明",SimHelp,false,"强化模拟使用说明");
        SimState(undo,SimPast.Undo.Count>0);SimState(redo,SimPast.Redo.Count>0);
        int n=0;foreach(var b in new[]{undo,redo,clear,help}){
            b.Margin=M(simSmall?3:6,0,0,0);b.MinHeight=29;b.Padding=M(2,4,2,4);At(tools,b,0,n++);
        }
        At(row,tools,0,2);FillGrid(simBanner,row);
    }
    void ResetSimulation(){
        SimEdit(()=>{
            plan=new SimPlan{hero=plan.hero};simItem=simHole=simScope=simGemTab=simPool=0;simSkill="";
            simAuto=simPicked=false;SimFocus("");simIgnore=true;gemFind.Clear();simFind.Clear();simIgnore=false;
        },"已重置当前英雄，可撤销");
        gemScroll.ScrollToTop();simPoolScroll.ScrollToTop();
    }
}
}
