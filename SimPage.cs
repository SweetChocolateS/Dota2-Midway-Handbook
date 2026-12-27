using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MidwayAtlas {
public partial class Atlas {
    const string SimInset="#131B22",SimOn="#3A3328",SimEdge="#957A4A",SimAdded="#203B38",SimMint="#92DCCA",SimWarning="#F5AE88";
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
        public readonly List<SimPlan> Undo=new List<SimPlan>(), Redo=new List<SimPlan>();
    }
    readonly Dictionary<string,SimHistory> simHistories=new Dictionary<string,SimHistory>();
    SimHistory SimPast {get{return simHistories[plan.hero];}}
    string simTarget="",simSkill="";
    int simItem,simHole,simPool,simGemTab,simScope,simFilter;
    bool simOnlyChanged,simPicked,simAuto,simSmall,simLow,simTight,simIgnore,simNotSaved,simWide,simCompactSearch;
    static readonly string[] simPoolNames={"成装","古董","纪念品","散件"};
    static readonly string[] simGemNames={"技能","装备","纪念品","特殊"};
    static readonly string[] simFilterNames={"全部","技能","纪念品","装备"};
    static readonly string[] simStats={"力量","敏捷","智力"};
    static Button SimBtn(string title,Action click,bool on=false,string tip=null,double size=12){
        var b=Btn(title,click);
        b.MinHeight=25;b.FontSize=size;b.Padding=M(6,4,6,4);
        b.FontWeight=on?FontWeights.SemiBold:FontWeights.Normal;
        b.Foreground=C(on?Gold:Muted);b.Background=C(on?SimOn:"#202B35");
        b.BorderBrush=C(on?SimEdge:Line);b.ToolTip=tip;
        return b;
    }
    static Button SimRow(string name,UIElement content,Action click,bool active,string tip=null){
        var b=SimBtn(name,click,active,tip);b.Content=content;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.Background=C(active?SimOn:"#202A33");b.Padding=M(6,5,6,5);b.Margin=M(0,0,3,4);
        b.BorderBrush=C(active?SimEdge:"#2D3A45");b.VerticalContentAlignment=VerticalAlignment.Center;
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
    static Grid SimTabs(string[] names,int selected,Action<int> change,double font=12){
        var g=G(null,Enumerable.Repeat(-1.0,names.Length).ToArray());
        for(int i=0;i<names.Length;i++){
            int n=i;var b=SimBtn(names[i],()=>change(n),i==selected,null,font);
            b.Margin=M(0,0,i+1<names.Length?3:0,0);b.Padding=M(0,4,0,4);At(g,b,0,i);
        }return g;
    }
    static Border SimSearch(string text,out TextBox box,Action change){
        var g=G(null,new[]{-1.0,23});
        var hint=T(text,12,Soft);hint.IsHitTestVisible=false;At(g,hint);
        var input=new TextBox{Foreground=C(White),Background=Brushes.Transparent,CaretBrush=C(Gold),SelectionBrush=C("#77664A"),BorderThickness=M(),Padding=M(),FontSize=12,VerticalContentAlignment=VerticalAlignment.Center};
        Label(input,text);At(g,input);box=input;
        var x=SimBtn("×",()=>{input.Clear();input.Focus();},false,"清空搜索",14);
        x.Padding=M();x.MinHeight=19;x.BorderThickness=M();x.Background=Brushes.Transparent;At(g,x,0,1);
        input.TextChanged+=delegate{hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;change();};
        var frame=B(g,"#11181E",Line,5,M(8,0,1,0));frame.Height=29;frame.VerticalAlignment=VerticalAlignment.Center;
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
        EnterTool(simPane,"强化模拟  ·  选择装备，再点击强化品级填入当前孔");
        UpdateHeader();
        FitSimulation(root.ActualWidth,root.ActualHeight);
        if(plan==null||desired!=null&&desired!=simHeroAtOpen)LoadSimHero(desired??"crystal_maiden");
        else PaintSimulation(true);
        simHeroAtOpen=desired;
        simButton.Focus();
    }
    void CloseSimulation(){
        if(!SimOpen)return;
        HideSimPopup();
        RestorePage(simPane);simButton.Focus();
    }
    void BuildSimulation(){
        simPane=G(new[]{63.0,-1});simPane.Visibility=Visibility.Collapsed;At(root,simPane,1);
        simBanner=G();At(simPane,B(simBanner,"#1C262F",Line,7));
        simCols=G(null,new[]{234.0,11,-1.24,11,-1});At(simPane,simCols,1);
        BuildSimPool();BuildSimCenter();BuildSimReport();
        simPopup=new Grid{Visibility=Visibility.Collapsed,Background=C("#CE10181F")};
        Grid.SetRowSpan(simPopup,2);At(simPane,simPopup);
        simPopup.MouseLeftButtonDown+=(s,e)=>{if(e.OriginalSource==simPopup)HideSimPopup();};
    }
    void FitSimulation(double w,double h){
        if(!SimOpen||w<100||h<100)return;
        bool small=w<1060,tight=w<920,low=h<605,wide=w>=1150;
        bool rebuild=small!=simSmall||tight!=simTight||low!=simLow||wide!=simWide;
        simSmall=small;simTight=tight;simLow=low;simWide=wide;
        int pad=tight?6:small?9:14,gap=tight?6:small?8:11;
        simPane.Margin=M(pad,low?5:10,pad,low?6:10);simCols.Margin=M(0,low?5:10);
        simPane.RowDefinitions[0].Height=L(low?44:57);
        simCols.ColumnDefinitions[0].Width=L(tight?Math.Max(166,w*.205):small?193:Math.Min(286,w*.194));
        simCols.ColumnDefinitions[1].Width=simCols.ColumnDefinitions[3].Width=L(gap);
        double rest=w-2*pad-2*gap-simCols.ColumnDefinitions[0].Width.Value;
        simCols.ColumnDefinitions[2].Width=L(Math.Min(735,Math.Max(326,rest*(tight?.565:small?.54:.53))));
        simCols.ColumnDefinitions[4].Width=L(-1);
        SizeSimCenter();SizeSimPool();SizeSimReport();
        if(rebuild&&plan!=null)PaintSimulation(false);
    }
    void LoadSimHero(string id){
        string warning=null;
        SimHistory history;
        if(!simHistories.TryGetValue(id,out history)){
            history=simHistories[id]=new SimHistory{Plan=SimSave.Load(simDirectory,sim,id,out warning)};
        }
        plan=history.Plan;
        simItem=simHole=simPool=simGemTab=simScope=simFilter=0;
        simSkill=simTarget="";simPicked=simAuto=simOnlyChanged=simNotSaved=false;
        int first=Array.FindIndex(plan.bag,s=>s.item!=null&&s.gems.Any(x=>x==null));
        if(first<0)first=Array.FindIndex(plan.bag,s=>s.item!=null);
        simItem=Math.Max(0,first);simHole=FirstSocket(CurrentSlot);
        simIgnore=true;simFind.Clear();gemFind.Clear();simIgnore=false;
        simMessage=warning;HideSimPopup();
        Recalculate(true,true);simPoolScroll.ScrollToTop();
    }
    void SimEdit(Action action,string message,bool top=true){
        var track=SimPast;track.Undo.Add(plan.Clone());if(track.Undo.Count>64)track.Undo.RemoveAt(0);
        track.Redo.Clear();action();simMessage=message;
        SaveSim(top);
    }
    void SaveSim(bool top){
        SimPast.Plan=plan;
        simNotSaved=!SimSave.Store(simDirectory,sim,plan);Recalculate(top,false);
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
        simHole=SimEngine.Clamp(simHole,0,Math.Max(0,CurrentSlot.gems.Length-1));
        PaintSimulation(resultsTop);
        if(gemsTop)gemScroll.ScrollToTop();
    }
    void PaintSimulation(bool resultsTop){
        if(plan==null||simulation==null||!SimOpen)return;
        RenderSimBanner();RenderSimPool();RenderSimCenter();RenderSimReport(resultsTop);
        SimNotice(simMessage);
    }
    void SimNotice(string msg){
        if(!SimOpen)return;
        string warning=simNotSaved?"文件夹不可写，修改暂存于本次打开的手册":simulation!=null&&simulation.Locked>0?simulation.Alerts.FirstOrDefault():null;
        footer.Foreground=C(warning==null?Muted:SimWarning);
        footer.Text=warning??msg??"先选装备  ·  悬停数值预览，点击镶嵌，右击取下  ·  Ctrl+Z 撤销  ·  每位英雄自动保存";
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
            if(e.Key==Key.Escape){HideSimPopup();e.Handled=true;return true;}
            return false;
        }
        bool ctrl=Keyboard.Modifiers==ModifierKeys.Control;
        if(ctrl&&e.Key==Key.F){RevealGemSearch();gemFind.Focus();gemFind.SelectAll();e.Handled=true;return true;}
        if(ctrl&&(e.Key==Key.Z||e.Key==Key.Y)&&!(Keyboard.FocusedElement is TextBox)){
            UndoSim(e.Key==Key.Y);e.Handled=true;return true;
        }
        if(e.Key==Key.Escape&&simLow&&simCompactSearch){ToggleGemSearch();e.Handled=true;return true;}
        if(e.Key==Key.Escape&&Keyboard.FocusedElement is TextBox){
            var box=(TextBox)Keyboard.FocusedElement;
            if(box.Text!=""){box.Clear();e.Handled=true;return true;}
        }
        if(!(Keyboard.FocusedElement is TextBox)&&Keyboard.Modifiers==ModifierKeys.None){
            int n=(int)e.Key-(int)Key.D1;
            if(n>=0&&n<6){PickSimItem(n);e.Handled=true;return true;}
            if(e.Key==Key.Delete){ClearGem(false);e.Handled=true;return true;}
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
            bool on=staff?plan.HasScepter():plan.shard,owned=staff&&plan.bag.Any(x=>x.item==type);
            string label=staff?"神杖":"魔晶";
            var group=Stack(true);var pic=Pic(type,23,17);pic.Margin=M(0,0,5,0);group.Children.Add(pic);
            group.Children.Add(T((on?"✓ ":"")+label,12,on?SimMint:Muted,on));
            var b=SimBtn(label,()=>{
                if(owned){SimNotice("已装备神杖，卸下后可切换独立神杖效果");return;}
                SimEdit(()=>{if(staff)plan.scepter=!plan.scepter;else plan.shard=!plan.shard;SimFocus("");},label+(on?"效果已关闭":"效果已开启"));
            },false,owned?"物品栏的神杖已提供技能升级":"切换"+label+"技能升级，不占用物品栏");
            b.Content=group;b.Margin=M(0,0,simSmall?4:8,0);b.MinHeight=30;
            if(on){b.Background=C(SimAdded);b.BorderBrush=C("#467A6C");}
            options.Children.Add(b);
        }
        int used=sim.Conditions(plan).Count(x=>SimEngine.Input(plan,x.Id,x.Initial)!=x.Initial);
        var cond=SimBtn((simSmall?"条件":"模拟条件")+(used>0?" "+used:"")+" ▾",ShowSimConditions,used>0,"设置叠层数、击杀数和实际命中次数等条件");
        cond.MinHeight=30;cond.Padding=M(6,4,6,4);options.Children.Add(cond);
        if(simWide){
            var progress=T("已装 "+plan.bag.Count(x=>x.item!=null)+"/6   ·   "+N(simulation.Price)+" 金",12,Gold);
            progress.Margin=M(10,0);progress.ToolTip="六个物品栏的标价总和";options.Children.Add(progress);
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
