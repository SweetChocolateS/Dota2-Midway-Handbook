// Off-screen WPF regression. All file access is scoped to a disposable directory.
using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Reflection;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using MidwayAtlas;

class SimWindow {
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static Window win;
    static int checks;
    static object Get(string field){return win.GetType().GetField(field,Flags).GetValue(win);}
    static object Call(string method,params object[] args){return win.GetType().GetMethod(method,Flags).Invoke(win,args);}
    static SimResult Result {get{return (SimResult)Get("simulation");}}
    static SimPlan Plan {get{return (SimPlan)Get("plan");}}
    static void Check(bool ok,string msg){if(!ok)throw new Exception("SimWindow: "+msg);checks++;}
    static void Update(int w=1230,int h=730) {
        var g=(Grid)Get("root");
        for(int pass=0;pass<2;pass++){
            g.Measure(new Size(w,h));g.Arrange(new Rect(0,0,w,h));g.UpdateLayout();
            var fr=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>fr.Continue=false));
            Dispatcher.PushFrame(fr);
        }
    }
    static IEnumerable<T> Under<T>(DependencyObject item) where T:DependencyObject{
        if(item is UIElement&&((UIElement)item).Visibility!=Visibility.Visible)yield break;
        if(item is T)yield return (T)item;
        foreach(var x in LogicalTreeHelper.GetChildren(item).OfType<DependencyObject>())
            foreach(var y in Under<T>(x))yield return y;
    }
    static void Act(Button b){Check(b!=null&&b.IsEnabled,"button enabled");b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    static void Header(string key){Act((Button)Get(key));}
    static void CloseSelection(){
        if((int)Get("simPicker")>=0)Call("HideSelector");
    }
    static void ShopFromSlot(){
        int pos=(int)Call("NextSimItem");
        if(Plan.bag[pos].item==null)Step("simBagView","物品栏 "+(pos+1)+" 空");
        else Call("OpenEquipmentSlot",pos);
    }
    static void Press(string container,string name,bool starts=false){
        bool gems=container=="gemTabs"||container=="gemList"||container=="gemLegend"||container=="simQuick";
        bool shop=container=="simPoolList"||container=="simPoolTabs";
        int need=gems?1:shop?0:container=="reportHead"?2:-1;
        if(need!=(int)Get("simPicker")&&container!="simPopup"&&container!="overviewBody"){
            CloseSelection();
            if(need==0){if(name.StartsWith("纪念品 "))Step("simRelicBar","选择纪念品");else ShopFromSlot();}
            if(need==1)Step("simHud","选择强化");
            if(need==2)Step("simStage","数值对比");
        }
        bool install=container=="gemList";
        var before=Plan;int used=Result.Used;
        int pos=(int)Get("simItem"),hole=(int)Get("simHole");
        Step(container,name,starts);
        if(install){
            Check(Get("pendingAugment")!=null&&Result.Used==used&&Plan==before,"no writes before socket selection");
            bool single=(int)Get("simScope")==0;object offer=Get("pendingAugment");int tier=(int)Get("pendingTier");
            Step("overviewBody","装备 "+(pos+1)+" 第 "+(hole+1)+" 孔");
            Check(single?Get("pendingAugment")==offer&&(int)Get("pendingTier")==tier:Get("pendingAugment")==null,"keep a single choice, release a batch");
            Step("simPopup","关闭所有强化");
            Check(Get("pendingAugment")==null,"closing clears selection");
        }
    }
    static void Step(string container,string name,bool starts=false){
        var box=(DependencyObject)Get(container);
        var buttons=Under<Button>(box).ToArray();
        var found=buttons.FirstOrDefault(b=>starts?AutomationProperties.GetName(b).StartsWith(name,StringComparison.Ordinal):AutomationProperties.GetName(b)==name);
        if(found==null)throw new Exception("Missing "+name+" in "+container+"\n"+String.Join("|",buttons.Select(b=>AutomationProperties.GetName(b)).Take(22)));
        Act(found);
    }
    static Button FindButton(string container,string name){
        return Under<Button>((DependencyObject)Get(container)).First(b=>AutomationProperties.GetName(b)==name);
    }
    static Rect Area(FrameworkElement el){
        var point=el.TranslatePoint(new Point(),(Grid)Get("root"));
        return new Rect(point,new Size(el.ActualWidth,el.ActualHeight));
    }
    static void CheckButton(string container,string name,int w,int h){
        var b=FindButton(container,name);var r=Area(b);
        Check(b.IsEnabled&&r.Width>=22&&r.Height>=18&&r.Left>=0&&r.Right<=w+1&&r.Bottom<=h+1&&r.Top>=0,"button bounds "+name+" "+w+" "+r);
        DependencyObject node=null;
        VisualTreeHelper.HitTest((Grid)Get("root"),d=>{
            var el=d as UIElement;
            if(el!=null&&(el.Visibility!=Visibility.Visible||!el.IsHitTestVisible))
                return HitTestFilterBehavior.ContinueSkipSelfAndChildren;
            return HitTestFilterBehavior.Continue;
        },hit=>{node=hit.VisualHit;return HitTestResultBehavior.Stop;},new PointHitTestParameters(new Point(r.Left+r.Width/2,r.Top+r.Height/2)));
        string path="";
        while(node!=null&&node!=b){
            path+=" "+node.GetType().Name+"("+AutomationProperties.GetName(node)+")";
            node=VisualTreeHelper.GetParent(node);
        }
        Check(node==b,"button centre blocked "+name+" "+w+" "+r+path);
    }
    static void FormWidth(int width,int height){
        Update(width,height);
        CloseSelection();Update(width,height);
        foreach(var key in new[]{"simBanner","simPortrait","simStage","simSkillBar","simRelicBar","simBagView","stageDetail"}){
            var box=(FrameworkElement)Get(key);Check(box.ActualWidth>110&&box.ActualHeight>=20,"positive viewport "+key+" "+width);
        }
        CheckButton("simHud","选择强化",width,height);
        CheckButton("simBagView","卸下（右键）",width,height);
        Check(!Under<Button>((Grid)Get("simBagView")).Any(b=>new[]{"选装备","复制六格","卸下"}.Contains(AutomationProperties.GetName(b))),"old bag controls gone");
        CheckButton("simBagView","所有强化",width,height);
        CheckButton("simRelicBar","选择纪念品",width,height);
        var pick=Area(FindButton("simBagView","所有强化"));
        var gate=Area(FindButton("simHud","选择强化"));
        var relic=Area(FindButton("simRelicBar","选择纪念品"));
        var label=Area(Under<TextBlock>((Grid)Get("simRelicBar")).First(t=>t.Text=="纪念品"));
        var bag=Area((Grid)Get("simBagView"));
        var tile=Area(Under<Button>((Grid)Get("simBagView")).First(b=>AutomationProperties.GetName(b).StartsWith("物品栏 1 ")));
        Check(label.Right<=relic.Left+1&&gate.Left>=bag.Right-1&&gate.Right<=label.Left+1&&pick.Bottom<=tile.Top+1,"HUD button positions "+width);
        Step("simBagView","所有强化");Update(width,height);
        CheckButton("overviewBody","选择强化",width,height);
        CheckButton("overviewBody","清空所有强化",width,height);
        CheckButton("overviewBody","撤销",width,height);
        Step("overviewBody","撤销");Update(width,height);
        CheckButton("overviewBody","重做",width,height);
        Step("overviewBody","重做");Update(width,height);
        CheckButton("simPopup","关闭所有强化",width,height);
        Check(Under<Button>((Grid)Get("overviewBody")).Count(b=>AutomationProperties.GetName(b).StartsWith("装备 ")&&AutomationProperties.GetName(b).EndsWith(" 孔"))==48,"all 48 selectable "+width);
        var viewport=(ScrollViewer)Get("overviewScroll");
        viewport.ScrollToBottom();Update(width,height);
        CheckButton("overviewBody","装备 6 第 8 孔",width,height);
        double previous=viewport.VerticalOffset;
        Step("overviewBody","装备 6 第 8 孔");Update(width,height);
        CheckPickerNavigation();
        CheckButton("simSelectorHead","返回上一页",width,height);
        CheckButton("simSelectorHead","×",width,height);
        Step("simSelectorHead","返回上一页");Update(width,height);
        Check(Math.Abs(previous-((ScrollViewer)Get("overviewScroll")).VerticalOffset)<2,"preserve overview position "+width);
        CheckButton("overviewBody","装备 6 第 8 孔",width,height);
        Step("simPopup","关闭所有强化");
        foreach(var section in new[]{"simPoolScroll","reportScroll","gemScroll"}){
            if(section=="simPoolScroll")ShopFromSlot();
            else if(section=="reportScroll")Step("simStage","数值对比");
            else Step("simHud","选择强化");
            Update(width,height);
            var view=(ScrollViewer)Get(section);
            Check(view.ActualWidth>110&&view.ActualHeight>=20,"selector "+section+" "+width);
            if(section!="gemScroll")CloseSelection();
        }
        var grid=(Grid)Get("simCols");
        Check(grid.ColumnDefinitions.Sum(col=>col.ActualWidth)<=grid.ActualWidth+2,"fit columns "+width);
        foreach(var b in Under<Button>((DependencyObject)Get("simBanner"))){
            var where=b.TranslatePoint(new Point(),(Grid)Get("simBanner"));
            Check(where.X>=-1&&where.X+b.ActualWidth<=((Grid)Get("simBanner")).ActualWidth+1,"button outside banner "+width);
        }
    }
    static void CheckSingle(object selected,int tier,int used,string note){
        Check(Get("pendingAugment")==selected&&(int)Get("pendingTier")==tier&&(int)Get("simScope")==0
            &&Get("overviewBody")!=null&&(int)Get("simPicker")==-1&&Result.Used==used,note);
    }
    static void ContinuousSockets(){
        const string nova="crystal_maiden_crystal_nova";
        Call("LoadSimHero","crystal_maiden");Call("ResetSimulation");
        Call("EquipSim","item_shivas_guard");Call("EquipSim","item_wind_waker");
        Step("simHud","选择强化");Step("gemList","冰霜新星 伤害 远古");
        object ancient=Get("pendingAugment");
        Step("overviewBody","装备 1 第 1 孔");CheckSingle(ancient,4,1,"first stone stays selected");
        Step("overviewBody","装备 1 第 2 孔");CheckSingle(ancient,4,2,"second slot without another picker");
        Step("overviewBody","装备 2 第 3 孔");CheckSingle(ancient,4,3,"same choice on another item");
        Check(Result.Value(nova,"nova_damage")==1160,"three separate additions");
        Step("overviewBody","装备 2 第 3 孔");CheckSingle(ancient,4,3,"same slot does not consume history");
        Step("overviewBody","撤销");CheckSingle(ancient,4,2,"undo only the most recent real change");
        Check(Plan.bag[1].gems[2]==null&&Result.Value(nova,"nova_damage")==860,"undo only the cross-item placement");
        Step("overviewBody","重做");CheckSingle(ancient,4,3,"redo while selected");
        Step("overviewBody","撤销");Step("overviewBody","装备 1 第 3 孔");
        CheckSingle(ancient,4,3,"replace the undone action with another");
        Check(!FindButton("overviewBody","重做").IsEnabled&&Plan.bag[0].gems.All(x=>x!=null),"clear redo after a new edit");
        Step("overviewBody","重选强化");Step("gemList","冰霜新星 伤害 普通");
        Step("overviewBody","装备 1 第 1 孔");Step("overviewBody","装备 1 第 2 孔");
        CheckSingle(ancient,0,3,"replacement follows reselected tier");
        Call("UndoOverview",false);CheckSingle(ancient,0,3,"undo shortcut route preserves new tier");
        Check(Plan.bag[0].gems[0].tier==0&&Plan.bag[0].gems[1].tier==4,"only second replacement undone");
        Call("UndoOverview",true);Check(Plan.bag[0].gems[1].tier==0,"redo replacement");
        Step("overviewBody","取消选择");
        Check(Result.Used==3&&Get("pendingAugment")==null&&Get("overviewBody")!=null,"stop placing, keep edits");
        Step("overviewBody","撤销");Check(Plan.bag[0].gems[1].tier==4&&Get("pendingAugment")==null,"can undo after cancelling");
        Step("overviewBody","选择强化");Step("gemTabs","特殊");Step("gemList","邪异·负面 最大生命值 Ⅳ");
        object curse=Get("pendingAugment");
        Step("overviewBody","装备 1 第 1 孔");Step("overviewBody","装备 2 第 2 孔");CheckSingle(curse,3,4,"continuous attached and standalone curse");
        Step("overviewBody","装备 2 第 2 孔");CheckSingle(curse,3,3,"second click toggles a standalone curse off");
        Step("overviewBody","撤销");CheckSingle(curse,3,4,"undo restores standalone curse");
        Step("overviewBody","装备 1 第 1 孔");Check(Plan.bag[0].gems[0].curse==null,"remove attached curse without removing base");
        Step("overviewBody","撤销");Check(Plan.bag[0].gems[0].curse!=null,"undo restores attached curse");
        Step("simPopup","关闭所有强化");Step("simBagView","所有强化");
        Check(Get("pendingAugment")==null,"no stale selection after reopen");
        Step("simPopup","关闭所有强化");
        Call("LoadSimHero","arc_warden");Call("ResetSimulation");for(int i=0;i<6;i++)Call("EquipSim","item_dc_princes_knife");
        Step("simHud","选择强化");Step("gemList","乱流 每秒伤害/治疗 远古");
        object flux=Get("pendingAugment");
        Update(774,433);
        for(int i=0;i<48;i++){
            Step("overviewBody","装备 "+(i/8+1)+" 第 "+(i%8+1)+" 孔");
            CheckSingle(flux,4,i+1,"single fill "+i);
        }
        Check(Result.Value("arc_warden_flux_dc","damage_per_second")==2950,"manual 48 matches full-body mode");
        Update(774,433);CheckButton("overviewBody","撤销",774,433);
        var scroll=(ScrollViewer)Get("overviewScroll");scroll.ScrollToBottom();Update(774,433);
        Step("overviewBody","撤销");Update(774,433);
        CheckSingle(flux,4,47,"last hole undo in short view");
        Check(((ScrollViewer)Get("overviewScroll")).VerticalOffset>0,"stay scrolled on undo");
        CheckButton("overviewBody","重做",774,433);
        Step("overviewBody","重做");Update(1230,730);CheckSingle(flux,4,48,"resize preserves selection");
        for(int i=47;i>=0;i--){
            Step("overviewBody","撤销");CheckSingle(flux,4,i,"undo single placement "+i);
        }
        Check(Result.Holes==48&&Result.Used==0,"undo all 48 without losing the gear");
        for(int i=0;i<48;i++){
            Step("overviewBody","重做");CheckSingle(flux,4,i+1,"redo single placement "+i);
        }
        Check(Result.Value("arc_warden_flux_dc","damage_per_second")==2950,"redo all 48");
        CheckClearAll();CheckSingle(flux,4,48,"restore full after clear, retain choice");
        foreach(bool whole in new[]{false,true}){
            Step("overviewBody",Get("pendingAugment")!=null?"重选强化":"选择强化");
            Step("gemTabs",whole?"全身":"本件");Step("gemList","乱流 持续时间 普通");
            Step("overviewBody","装备 4 第 6 孔");
            Check(Get("pendingAugment")==null&&(int)Get("simScope")==0,"batch exits placement");
            Check(Result.Value("arc_warden_flux_dc","damage_per_second")== (whole?70:2470),"batch scope");
            Step("overviewBody","撤销");
            Check(Result.Value("arc_warden_flux_dc","damage_per_second")==2950&&Get("pendingAugment")==null,"one undo restores the entire batch");
            Step("overviewBody","重做");
            Check(Result.Value("arc_warden_flux_dc","damage_per_second")== (whole?70:2470),"one redo restores the entire batch");
            Step("overviewBody","撤销");
        }
        Step("simPopup","关闭所有强化");
        Console.WriteLine("Continuous sockets: 48 single placements, 48 undos, 48 redos, replacement, curse toggles and single-step batch history OK");
    }
    static void CheckPickerNavigation(){
        Check((int)Get("simPicker")==1&&Get("overviewBody")==null,"in gem picker");
        Check(!Under<Button>((Grid)Get("simSelector")).Any(x=>AutomationProperties.GetName(x)=="撤销"),"gem picker has no undo button");
        Check(!Under<Button>((Grid)Get("simSelectorFoot")).Any(),"no old footer actions");
        var back=FindButton("simSelectorHead","返回上一页");var close=FindButton("simSelectorHead","×");
        Check(Area(back).Right<=Area(close).Left+1&&Math.Abs(Area(back).Top-Area(close).Top)<6,"back beside and left of close");
    }
    static void BasicNavigation(){
        Step("simSelectorFoot","完成");
        Step("simBagView","所有强化");Step("overviewBody","装备 1 第 2 孔");Update();
        var before=Plan;CheckPickerNavigation();
        Step("simSelectorHead","返回上一页");
        Check(Get("overviewBody")!=null&&(int)Get("simPicker")==-1&&Plan==before&&Result.Used==0,"empty socket returns to overview");
        Step("overviewBody","装备 1 第 2 孔");Step("simSelectorHead","×");
        Check(Get("overviewBody")==null&&(int)Get("simPicker")==-1&&Plan==before,"X goes to main");
    }
    static void CheckClearAll(){
        string before=SimSave.Json().Serialize(Plan);
        var clean=Plan.Clone();
        foreach(var slot in clean.bag)Array.Clear(slot.gems,0,slot.gems.Length);
        string after=SimSave.Json().Serialize(clean);
        Check(before!=after&&Result.Used>0,"clear test starts with at least one gem");
        Step("overviewBody","清空所有强化");
        Check(Result.Used==0&&Result.Locked==0&&SimSave.Json().Serialize(Plan)==after,"all and only gems cleared");
        Check(!FindButton("overviewBody","清空所有强化").IsEnabled,"disabled when all empty");
        Step("overviewBody","撤销");
        Check(SimSave.Json().Serialize(Plan)==before,"one-step restore all gems and attached curses");
        Step("overviewBody","重做");
        Check(SimSave.Json().Serialize(Plan)==after,"one-step re-clear");
        Step("overviewBody","撤销");
        Check(SimSave.Json().Serialize(Plan)==before,"second restore includes equipment, hero and relics");
    }
    static void BagMouse(int pos,bool right){
        var b=Under<Button>((Grid)Get("simBagView")).First(x=>AutomationProperties.GetName(x).StartsWith("物品栏 "+(pos+1)+" "));
        var evt=new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,
            right?System.Windows.Input.MouseButton.Right:System.Windows.Input.MouseButton.Left);
        evt.RoutedEvent=right?UIElement.PreviewMouseRightButtonDownEvent:UIElement.PreviewMouseLeftButtonDownEvent;
        if(!right)evt.GetType().GetProperty("ClickCount").GetSetMethod(true).Invoke(evt,new object[]{2});
        b.RaiseEvent(evt);
        Check(evt.Handled,right?"right click caught by slot":"double click caught by slot");
    }
    static void InventoryNavigation(){
        Call("LoadSimHero","crystal_maiden");Call("ResetSimulation");Update();
        Check(!FindButton("simBagView","卸下（右键）").IsEnabled,"unload disabled for empty selection");
        for(int i=5;i>=0;i--){
            string empty="物品栏 "+(i+1)+" 空";
            CheckButton("simBagView",empty,1230,730);Step("simBagView",empty);
            Check((int)Get("simPicker")==0&&(int)Call("NextSimItem")==i,"empty slot opens shop at correct position "+i);
            Step("simPoolList","装备 希瓦的守护");Step("simSelectorFoot","完成");
            Check(Plan.bag[i].item=="item_shivas_guard"&&(int)Get("simPicker")==-1,"equip via empty slot "+i);
            Update();
        }
        Step("simBagView","物品栏 3 希瓦的守护");
        Check((int)Get("simItem")==2&&(int)Get("simPicker")==-1,"click item once only selects it");
        BagMouse(2,false);
        Check((int)Get("simPicker")==0&&(int)Call("NextSimItem")==2,"double click replaces the correct slot in full bag");
        Step("simPoolList","装备 风之杖");Step("simSelectorFoot","完成");
        Check(Plan.bag[2].item=="item_wind_waker"&&Plan.bag.Count(s=>s.item=="item_shivas_guard")==5,"other five items unchanged");
        Step("simBagView","卸下（右键）");
        Check(Plan.bag[2].item==null&&Plan.bag.Count(s=>s.item!=null)==5,"visible button unloads chosen item");
        Step("simBanner","撤销");Check(Plan.bag[2].item=="item_wind_waker","restore via one undo");
        Step("simBagView","物品栏 1 希瓦的守护");BagMouse(2,true);
        Check(Plan.bag[2].item==null&&Plan.bag.Count(s=>s.item=="item_shivas_guard")==5,"right click unloads clicked slot even when another is selected");
        Step("simBagView","物品栏 4 希瓦的守护");BagMouse(3,false);
        Check((int)Call("NextSimItem")==3,"explicit replacement overrides auto advance to a free slot");
        Step("simSelectorHead","×");
        Check(Plan.bag[3].item=="item_shivas_guard"&&Plan.bag[2].item==null,"close without replacement");
        Call("ResetSimulation");Step("simHud","选择强化");Step("gemList","冰霜新星 伤害 远古");
        Step("overviewBody","选择装备");Step("simSelectorHead","×");
        Check(Get("pendingAugment")==null&&Get("overviewBody")==null&&(int)Get("simPicker")==-1,"close nested shop to main");
        Call("EquipSim","item_octarine_core");Call("EquipSim","item_wind_waker");
        Step("simBagView","所有强化");Step("overviewBody","装备 1 第 2 孔");Step("gemTabs","纪念品");
        Step("gemList","选择纪念品");Step("simPoolList","纪念品 微型冰屋");Step("simSelectorHead","返回上一页");Update();
        CheckPickerNavigation();
        Check((int)Get("simGemTab")==2&&Result.Relics.Count==1,"back from shop keeps new relic and tab");
        Check(FindButton("gemList","微型冰屋 额外持续时间 远古").IsEnabled,"relic choice refreshed");
        Step("simSelectorHead","返回上一页");
        Check(Get("overviewBody")!=null&&Result.Relics.Count==1&&(int)Get("simItem")==0&&(int)Get("simHole")==1,"second back to the original empty socket");
        Step("overviewBody","撤销");Check(Result.Relics.Count==0,"navigation does not use edit history");
        Step("overviewBody","重做");Check(Result.Relics.Count==1,"relic restored");
        Step("simPopup","关闭所有强化");
        Step("simHud","选择强化");Step("gemTabs","技能");((TextBox)Get("gemFind")).Text="冰霜新星";
        Step("gemList","冰霜新星 伤害 远古");Update(774,433);
        CheckButton("simPopup","返回上一页",774,433);CheckButton("simPopup","关闭所有强化",774,433);
        Check(Area(FindButton("simPopup","返回上一页")).Right<Area(FindButton("simPopup","关闭所有强化")).Left,"overview back is left of X");
        Step("simPopup","返回上一页");Update();
        CheckPickerNavigation();
        Check(((TextBox)Get("gemFind")).Text=="冰霜新星"&&Result.Used==0,"back to filtered selection without writing");
        Step("gemList","冰霜新星 伤害 远古");
        object offer=Get("pendingAugment");
        Step("overviewBody","装备 2 第 1 孔");Step("overviewBody","重选强化");Step("gemTabs","全身");
        Step("simSelectorHead","返回上一页");CheckSingle(offer,4,1,"back restores single pending selection after change of mind");
        Step("overviewBody","重选强化");Step("gemTabs","装备");Step("gemList","通用装备 物品额外充能 远古");
        Step("overviewBody","装备 1 第 1 孔");
        Step("overviewBody","重选强化");Step("gemTabs","纪念品");Step("gemList","微型冰屋 额外持续时间 远古");Step("overviewBody","装备 1 第 2 孔");
        Step("overviewBody","重选强化");Step("gemTabs","特殊");Step("gemList","邪异·负面 最大生命值 Ⅳ");
        Step("overviewBody","装备 2 第 1 孔");Step("overviewBody","装备 2 第 2 孔");
        Check(Result.Used==4&&Result.Locked==1&&Plan.bag[1].gems[0].curse!=null&&Plan.relics.Count==1,"clear mixed active, inactive, attached and free curse");
        CheckClearAll();
        Step("simPopup","关闭所有强化");
        Step("simBagView","物品栏 2 风之杖");
        string saved=SimSave.Json().Serialize(Plan);
        Step("simBagView","卸下（右键）");Check(Result.Used==2&&Plan.bag[1].item==null,"button removes item with stones");
        Step("simBanner","撤销");Check(SimSave.Json().Serialize(Plan)==saved,"undo restores unloaded item with all stones");
        BagMouse(1,true);Check(Result.Used==2&&Plan.bag[1].item==null,"right click on same item has same effect");
        Step("simBanner","撤销");Check(SimSave.Json().Serialize(Plan)==saved,"undo restores right-click with stones");
        Call("LoadSimHero","arc_warden");Check(Result.Used==48,"other hero unchanged after clear and unload");
        Console.WriteLine("Inventory: all six empty cells, double click, unload button and right click, nested Back/X, filter, clear all, restore/redo OK");
    }
    static bool TipEvent(Button button,bool open){
        var ev=(ToolTipEventArgs)Activator.CreateInstance(typeof(ToolTipEventArgs),Flags,null,new object[]{open},null);
        ev.RoutedEvent=open?FrameworkElement.ToolTipOpeningEvent:FrameworkElement.ToolTipClosingEvent;
        button.RaiseEvent(ev);return ev.Handled;
    }
    static void DelayedSimulationEvents(){
        Call("LoadSimHero","kunkka");Call("ResetSimulation");
        Call("EquipSim","item_greater_crit");Call("EquipSim","item_harpoon");Update();
        const string slot="物品栏 2 鱼叉";
        string full=SimSave.Json().Serialize(Plan);
        var old=FindButton("simBagView",slot);
        Check(ReadTip(old).Contains("鱼叉"),"current item tooltip");
        BagMouse(1,true);
        Check(Plan.bag[1].item==null&&TipEvent(old,true)&&((ToolTip)old.ToolTip).Content==null,
            "tooltip arriving after right-click removal must be canceled");
        Step("simBanner","撤销");
        Check(SimSave.Json().Serialize(Plan)==full&&TipEvent(old,true),"undo must not revive old button");
        old=FindButton("simBagView",slot);
        Check(ReadTip(old).Contains("鱼叉"),"new tooltip works after undo");
        var remove=FindButton("simBagView","卸下（右键）");
        Act(old); // Rebuilds the bag without changing the model.
        Act(remove);
        Check(TipEvent(old,true)&&SimSave.Json().Serialize(Plan)==full,"detached controls ignore hover and click");
        var covered=FindButton("simBagView",slot);
        Step("simBagView","所有强化");
        Check(TipEvent(covered,true),"overview covers inventory");
        var socket=FindButton("overviewBody","装备 2 第 1 孔");
        var header=FindButton("overviewBody","查看装备 2 鱼叉");
        Step("simPopup","关闭所有强化");Step("simBagView","卸下（右键）");
        Act(socket);
        Check((int)Get("simPicker")==-1&&Plan.bag[1].item==null&&TipEvent(header,true),"old socket and header ignored");
        Step("simBanner","撤销");Step("simHud","选择强化");Step("gemTabs","装备");
        var gem=FindButton("gemList","通用装备 强化增幅 远古");
        Check(ReadTip(gem).Contains("预览"),"active gem preview");
        Step("simSelectorHead","×");
        Check(TipEvent(gem,true),"closed selector must not preview a gem");
        Call("OpenEquipmentSlot",1);
        var candidate=FindButton("simPoolList","装备 鱼叉");
        Call("LoadSimHero","crystal_maiden");
        string other=SimSave.Json().Serialize(Plan);
        Act(candidate);
        Check(TipEvent(candidate,true)&&SimSave.Json().Serialize(Plan)==other,"stale candidate cannot change another hero");
        Call("LoadSimHero","kunkka");
        Check(SimSave.Json().Serialize(Plan)==full,"original equipment retained");
        Console.WriteLine("Delayed UI: unload, undo, redraw, overlay, closed sockets, retired candidates and hero changes OK");
    }
    static string ReadTip(Button button){
        var tip=button.ToolTip as ToolTip;
        Check(tip!=null,"hover card on "+AutomationProperties.GetName(button));
        string result="";
        foreach(bool open in new[]{true,false}){
            Check(!TipEvent(button,open),"active hover was not canceled");
            if(!open)continue;
            var content=(FrameworkElement)tip.Content;
            Check(content!=null,"tooltip built on hover");
            content.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            content.Arrange(new Rect(new Point(),content.DesiredSize));content.UpdateLayout();
            result=String.Join("|",Under<TextBlock>(content).Select(x=>new System.Windows.Documents.TextRange(x.ContentStart,x.ContentEnd).Text));
        }
        return result;
    }
    static void RightDown(UIElement target){
        var args=new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,
            System.Windows.Input.MouseButton.Right){RoutedEvent=UIElement.PreviewMouseDownEvent};
        target.RaiseEvent(args);
        Check(args.Handled,"right button handled");
    }
    static void CheckChoiceCatalog(){
        var e=(SimEngine)Get("sim");int count=0;
        Update(774,433);
        var template=(ControlTemplate)win.FindResource("SimControl");
        foreach(var a in e.Gems.Values){
            for(int tier=0;tier<5;tier++){
                if(!SimEngine.Available(a,tier))continue;
                var b=(Button)Call("CurrentAugmentButton",a,tier);
                b.Template=template;b.FontFamily=win.FontFamily;b.ApplyTemplate();
                b.Measure(new Size(210,42));b.Arrange(new Rect(0,0,210,42));b.UpdateLayout();
                string grade=(string)Call("GemGrade",a.id,tier);
                string value=a.rows.Where(r=>tier<r.values.Length).Select(r=>r.values[tier]).First(v=>!String.IsNullOrWhiteSpace(v)&&v!="—");
                var text=Under<TextBlock>(b).ToArray();
                var ico=Under<Image>(b).SingleOrDefault();
                Check(ico!=null&&ico.Source!=null&&ico.ActualWidth>=27&&ico.ActualHeight>=27,"current icon "+a.id+" #"+tier+" "+(ico==null?"missing":ico.RenderSize.ToString()));
                foreach(var field in new[]{"当前所选",grade,value}){
                    var t=text.FirstOrDefault(x=>x.Text==field);
                    if(t==null)throw new Exception("Current selection missing "+field+" for "+a.id);
                    var p=t.TranslatePoint(new Point(),b);
                    Check(t.ActualHeight>10&&t.ActualWidth>0&&p.X>=-0.5&&p.X+t.ActualWidth<=210.5&&p.Y>=-0.5&&p.Y+t.ActualHeight<=42.5,
                        "cropped selection marker/grade/value "+a.id+" #"+tier+" "+field+" "+p);
                }
                count++;
            }
        }
        Check(count==3277,"current selection catalog coverage");
        Update();
        Console.WriteLine("Current-choice card: all "+count+" available affix/tier pairs rendered at compact width with icon, label, grade and value");
    }
    static void SelectedAugmentFlow(){
        Call("LoadSimHero","crystal_maiden");Call("ResetSimulation");
        Call("EquipSim","item_shivas_guard");Call("EquipSim","item_octarine_core");
        const string one="装备 1 第 1 孔",two="装备 1 第 2 孔";
        Step("simHud","选择强化");Step("gemList","冰霜新星 伤害 普通");
        Step("overviewBody",one);
        Step("overviewBody","重选强化");Step("gemList","冰霜新星 额外技能等级 远古");Update();
        var saved=SimSave.Json().Serialize(Plan);
        var occupied=ReadTip(FindButton("overviewBody",one));
        var empty=ReadTip(FindButton("overviewBody",two));
        Check(occupied.Contains("普通")&&occupied.Contains("伤害")&&occupied.Contains("+100")&&!occupied.Contains("额外技能等级")&&!occupied.Contains("预览"),"occupied socket must show its own gem: "+occupied);
        Check(empty.Contains("远古")&&empty.Contains("额外技能等级")&&empty.Contains("+3级")&&empty.Contains("预览"),"empty socket should show pending preview: "+empty);
        Check(SimSave.Json().Serialize(Plan)==saved,"hover is read only");
        RightDown(FindButton("overviewBody",one));
        Check(Get("pendingAugment")==null&&Get("overviewBody")!=null&&SimSave.Json().Serialize(Plan)==saved,"right click cancels selection without removing installed stone");
        Check(!Under<Button>((Grid)Get("overviewBody")).Any(x=>AutomationProperties.GetName(x)=="当前所选"),"selection controls disappear after right click");
        Check(ReadTip(FindButton("overviewBody",one)).Contains("+100"),"installed tip survives cancellation");
        Check(FindButton("overviewBody",two).ToolTip is string,"empty hole without a selection gives a simple prompt");
        Step("overviewBody","撤销");Check(Result.Used==0,"right click cancellation did not consume an undo entry");
        Step("overviewBody","重做");Check(SimSave.Json().Serialize(Plan)==saved,"redo after cancellation");
        RightDown(FindButton("overviewBody",one));
        Check(Result.Used==0&&Get("overviewBody")!=null,"with no selection, right click still removes an installed stone");
        Step("overviewBody","撤销");
        Step("overviewBody",two);Step("gemTabs","技能");Step("gemList","冰霜新星 额外技能等级 远古");
        var selected=Get("pendingAugment");
        foreach(int width in new[]{774,854,918,920,958,1058,1060,1149,1150,1230,1408,1664,775}){
            int height=width==775?430:width<920?433:663;
            Update(width,height);
            CheckButton("overviewBody","当前所选",width,height);
            CheckButton("overviewBody","取消选择",width,height);
            CheckButton("overviewBody","重选强化",width,height);
            var active=FindButton("overviewBody","当前所选");
            var cancel=FindButton("overviewBody","取消选择");
            var badge=Under<TextBlock>(active).First(x=>x.Text=="当前所选");
            Check(Area(active).Right<Area(cancel).Left&&Area(cancel).Right<Area(FindButton("overviewBody","撤销")).Left,"choice and cancel stay separate "+width);
            Check(Area(badge).Width>=40&&Area(badge).Height>=12&&Area(active).Contains(Area(badge)),"current marker visible "+width);
            Check(active.Background is LinearGradientBrush&&active.BorderThickness.Left>=1&&active.BorderBrush!=Brushes.Transparent,"highlighted choice "+width);
            Check((string)cancel.Content=="取消选择"&&cancel.ActualWidth>cancel.FontSize*4+4,"cancel button text fits "+width);
            CheckSingle(selected,4,1,"layout preserves selection");
        }
        Check(ReadTip(FindButton("overviewBody","当前所选")).Contains("额外技能等级"),"selection card has full tooltip");
        Step("overviewBody","当前所选");Update();
        CheckPickerNavigation();
        Check(FindButton("gemList","冰霜新星 伤害 罕见").IsEnabled,"current choice opens matching skill");
        Step("simSelectorHead","返回上一页");
        CheckSingle(selected,4,1,"back from current card restores the original pending tier");
        Step("overviewBody","当前所选");Step("gemList","冰霜新星 伤害 罕见");
        CheckSingle(((SimEngine)Get("sim")).Gems[Plan.bag[0].gems[0].id],1,1,"change tier via current button");
        Check(ReadTip(FindButton("overviewBody",one)).Contains("普通")&&!ReadTip(FindButton("overviewBody",one)).Contains("罕见"),"same affix at two different levels");
        RightDown(FindButton("overviewBody",two));Check(Get("pendingAugment")==null&&SimSave.Json().Serialize(Plan)==saved,"right click empty cancels only");
        foreach(string mode in new[]{"单孔","本件","全身"}){
            Step("overviewBody","选择强化");Step("gemTabs","技能");Step("gemTabs",mode);
            Step("gemList","冰霜新星 作用范围 传说");Update();
            string held=ReadTip(FindButton("overviewBody",one)),blank=ReadTip(FindButton("overviewBody",two));
            Check(held.Contains("普通")&&!held.Contains("传说")&&!held.Contains("预览"),"occupied in "+mode);
            Check(blank.Contains("传说")&&blank.Contains("+125")&&blank.Contains("受减速敌人的移动速度"),"multi-effect preview in "+mode);
            if(mode=="单孔")RightDown(FindButton("overviewBody","当前所选"));
            else if(mode=="本件")RightDown((Grid)Get("overviewBody"));
            else RightDown((Grid)Get("simPopup"));
            Check(Get("pendingAugment")==null&&(int)Get("simScope")==0&&SimSave.Json().Serialize(Plan)==saved,"cancel mode without applying "+mode);
        }
        Step("overviewBody","选择强化");Step("gemTabs","装备");Step("gemList","通用装备 强化增幅 远古");Step("overviewBody",two);
        Step("overviewBody","当前所选");Step("gemList","通用装备 物品额外充能 远古");
        Step("overviewBody","装备 2 第 1 孔");Check(Result.Locked==1,"locked case prepared");
        Step("overviewBody","当前所选");Step("gemTabs","特殊");Step("gemList","邪异·负面 最大生命值 Ⅳ");Step("overviewBody",one);
        Step("overviewBody","装备 2 第 2 孔");Step("overviewBody","当前所选");Step("gemTabs","技能");Step("gemList","冰霜新星 额外技能等级 远古");
        var boosted=ReadTip(FindButton("overviewBody",one));
        Check(boosted.Contains("+145")&&boosted.Contains("+100")&&boosted.Contains("45%")&&boosted.Contains("-120")&&!boosted.Contains("额外技能等级"),"boost and attached curse: "+boosted);
        var paused=ReadTip(FindButton("overviewBody","装备 2 第 1 孔"));
        Check(paused.Contains("已停用")&&paused.Contains("物品额外充能")&&paused.Contains("远古")&&!paused.Contains("额外技能等级"),"locked socket shows installed item: "+paused);
        var bad=ReadTip(FindButton("overviewBody","装备 2 第 2 孔"));
        Check(bad.Contains("最大生命值")&&bad.Contains("Ⅳ")&&!bad.Contains("额外技能等级"),"standalone curse: "+bad);
        saved=SimSave.Json().Serialize(Plan);
        Step("overviewBody","取消选择");
        Check(Get("pendingAugment")==null&&Get("overviewBody")!=null&&SimSave.Json().Serialize(Plan)==saved,"button cancel keeps placements");
        Step("simPopup","关闭所有强化");
        Call("ResetSimulation");
        Step("simHud","选择强化");Step("gemList","冰霜新星 伤害 普通");
        RightDown(FindButton("overviewBody","选择装备"));
        Check(Get("pendingAugment")==null&&Get("overviewBody")!=null&&Result.Holes==0,"cancel before equipping");
        Step("simPopup","关闭所有强化");
        CheckChoiceCatalog();
        Console.WriteLine("Selection card: reselect, return, right-click priority, clean undo, occupied/empty, boost, curses, locked and scope coverage OK");
    }
    static void HudActions(){
        var e=(SimEngine)Get("sim");
        const string punch="dark_seer_normal_punch_dc",grenade="sniper_concussive_grenade";
        Call("LoadSimHero","dark_seer");Update();
        Check(!Result.Powers.ContainsKey(punch)&&Result.Holes==0,"no upgrade no punch");
        Step("simSkillBar","切换神杖");
        Check(Result.Powers.ContainsKey(punch)&&(string)Get("simSkill")=="神杖","auto reveal scepter");
        Step("simHud","选择强化");Step("simQuick","被动");
        Step("gemList","普通一拳 伤害上限 远古");
        Check(Get("pendingAugment")!=null&&Result.Holes==0,"hold stone before shop");
        Step("overviewBody","选择装备");Step("simPoolList","装备 卫士胫甲");Step("simSelectorFoot","继续镶嵌");
        Check(Get("pendingAugment")!=null&&Result.Used==0&&(int)Get("simPicker")==-1,"return to unequipped pending stone");
        var gem=e.Gems[SimEngine.Affix+punch+"_max_damage"];
        string text=(string)Call("GemPreviewAt",gem,4,0,0);
        Check(text.Contains("400 → 800")&&Result.Used==0,"read only socket preview "+text);
        Step("overviewBody","装备 1 第 1 孔");CheckSingle(gem,4,1,"resume from shop keeps single selection");
        Step("overviewBody","撤销");Step("overviewBody","撤销");CheckSingle(gem,4,0,"undo gear after last stone");
        Check(Result.Holes==0,"empty gear after undo");
        Step("overviewBody","撤销");Check(!Result.Powers.ContainsKey(punch),"undo staff after gear");
        Step("overviewBody","重做");Step("overviewBody","重做");Step("overviewBody","重做");
        CheckSingle(gem,4,1,"redo after restoring prerequisites keeps tier");
        Step("simPopup","关闭所有强化");
        Check(Result.Value(punch,"max_damage")==800,"scepter passive installed");
        Step("simSkillBar","切换神杖");
        Check(!Result.Powers.ContainsKey(punch)&&Result.Locked==1&&Result.Used==1,"pause and preserve after removing scepter");
        Step("simBanner","神杖");Check(Result.Value(punch,"max_damage")==800&&Result.Locked==0,"reapply on scepter");
        Step("simBanner","魔晶");Check((string)Get("simSkill")=="魔晶","filter shard extension");
        Step("simBagView","所有强化");Step("overviewBody","强化复制工具");
        Step("overviewBody","装备 1 第 1 孔");Step("overviewBody","装备 1 第 2 孔");
        Check(Result.Value(punch,"max_damage")==1200&&Result.Used==2,"copy gem");
        Step("overviewBody","强化提取工具");Step("overviewBody","装备 1 第 2 孔");Step("overviewBody","装备 1 第 3 孔");
        Check(Plan.bag[0].gems[1]==null&&Result.Used==2&&Plan.bag[0].gems[2].id==gem.id,"extract gem");
        Step("overviewBody","装备 1 第 1 孔");Step("gemList","普通一拳 伤害上限 普通");
        Step("overviewBody","取消选择");
        Check(Result.Value(punch,"max_damage")==1200&&Get("pendingAugment")==null,"cancel pending preserves target");
        Step("overviewBody","装备 1 第 1 孔");Step("gemList","普通一拳 伤害上限 普通");Step("overviewBody","装备 1 第 1 孔");
        Check(Result.Value(punch,"max_damage")==900,"replace gem at slot");
        Step("overviewBody","取消选择");Step("overviewBody","强化升级工具");Step("overviewBody","装备 1 第 1 孔");
        Check(Result.Value(punch,"max_damage")==975&&Plan.bag[0].gems[0].tier==1,"upgrade in place");
        Call("MoveSocket",0,0,0,2,false);
        Check(Plan.bag[0].gems[0].tier==4&&Plan.bag[0].gems[2].tier==1,"swap in one edit");
        Step("overviewBody","选择强化");Step("gemTabs","特殊");Step("gemList","邪异·负面 最大生命值 Ⅳ");Step("overviewBody","装备 1 第 1 孔");
        Check(Plan.bag[0].gems[0].curse!=null&&Result.Used==2,"curse attached");
        Step("overviewBody","取消选择");Step("overviewBody","强化净化工具");Step("overviewBody","装备 1 第 1 孔");
        Check(Plan.bag[0].gems[0].curse==null&&Result.Value(punch,"max_damage")==975,"cleanse keeps base stone");
        Step("simPopup","关闭所有强化");
        Step("simBagView","物品栏 1",true);Step("simStage","清空本件");
        Check(Result.Used==0&&Result.Value(punch,"max_damage")==400,"clear the item on the visible detail card");
        Step("simBanner","撤销");Check(Result.Used==2,"undo gem removal");
        Step("simHud","选择强化");Step("gemOptions","所有强化");
        Check(Get("overviewBody")!=null&&Get("pendingAugment")==null&&Result.Used==2,"overview shortcut does not modify any socket");
        Step("overviewBody","选择强化");Step("gemTabs","特殊");
        Step("gemList","邪异·负面 最大生命值 Ⅳ");Step("overviewBody","装备 1 第 1 孔");Step("simPopup","关闭所有强化");
        Step("simBagView","物品栏 1",true);Step("simStage","净化本件");
        Check(Plan.bag[0].gems[0].curse==null&&Result.Used==2,"cleanse in detail card");
        Call("LoadSimHero","sniper");
        Check(!Result.Powers.ContainsKey(grenade),"no grenade until shard");
        Step("simSkillBar","切换魔晶");
        Check(Result.Powers.ContainsKey(grenade)&&(string)Get("simSkill")=="魔晶","show grenade on shard");
        Step("simHud","选择强化");Step("simQuick","魔晶");
        Check(Under<Button>((Grid)Get("gemPanel")).Count(b=>AutomationProperties.GetName(b).StartsWith("震荡手雷 "))==10,"two five-tier grenade rows");
        Step("gemList","震荡手雷 伤害 远古");Step("simPopup","关闭所有强化");
        Check(Result.Used==0&&Get("pendingAugment")==null,"close without changes");
        Step("simSkillBar","切换魔晶");
        Check(!Result.Powers.ContainsKey(grenade)&&(string)Get("simSkill")=="","drop hidden shard filter");
        Step("simStage","数值对比");Step("reportTab","纪念品");Step("reportList","去选纪念品");
        Check((int)Get("simPicker")==0&&(int)Get("simPool")==2,"open souvenir selector from empty report");
        CloseSelection();Step("simStage","数值对比");Step("reportTab","装备");Step("reportList","去选装备");
        Check((int)Get("simPicker")==0&&(int)Get("simPool")!=2,"open gear selector from empty report");
        CloseSelection();
    }
    static void CheckCard(SimBlock b,bool detailed,HashSet<string> missing){
        var engine=(SimEngine)Get("sim");var tip=engine.Hud.tips[b.Id];
        var frame=(FrameworkElement)Call("TipPanel",b,detailed,false);
        frame.Measure(new Size(580,Double.PositiveInfinity));
        Check(frame.DesiredSize.Width>200&&frame.DesiredSize.Width<575&&frame.DesiredSize.Height>=42&&frame.DesiredSize.Height<5000,"card extent "+b.Id);
        Check(Under<Image>(frame).All(x=>x.Source!=null),"card art "+b.Id);
        var hover=(FrameworkElement)Call("HoverCard",b);
        hover.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
        Check(hover.DesiredSize.Width<575&&hover.DesiredSize.Height>60&&hover.DesiredSize.Height<=5000,"hover extent "+b.Id);
        Check(Under<TextBlock>(frame).All(x=>!System.Text.RegularExpressions.Regex.IsMatch(x.Text,@"%[a-zA-Z0-9_]+%|<[^><]{1,60}>|%%")),"unresolved text "+b.Id);
        var fn=typeof(Atlas).GetMethod("TipValueOf",BindingFlags.Static|BindingFlags.NonPublic);
        foreach(var desc in new[]{tip.body,tip.UpgradeText(Plan,true),tip.UpgradeText(Plan,false)}){
            if(String.IsNullOrEmpty(desc))continue;
            foreach(System.Text.RegularExpressions.Match t in System.Text.RegularExpressions.Regex.Matches(desc,@"%([a-zA-Z0-9_]+)%")){
                string answer=(string)fn.Invoke(null,new object[]{tip,b,t.Groups[1].Value});
                if(String.IsNullOrEmpty(answer))missing.Add(b.Id+"."+t.Groups[1].Value);
            }
        }
    }
    static void AllCards(){
        var e=(SimEngine)Get("sim");var skills=new HashSet<string>();var souvenirs=new HashSet<string>();
        var equipment=new HashSet<string>();var missing=new HashSet<string>();int cards=0,cogs=0;
        foreach(var h in e.Heroes.Values){
            Call("LoadSimHero",h.id);
            var p=new SimPlan{hero=h.id};
            win.GetType().GetField("plan",Flags).SetValue(win,p);Call("Recalculate",true,true);
            foreach(var b in Result.Skills){CheckCard(b,false,missing);cards++;}
            p.shard=p.scepter=true;p.relics=h.Souvenirs.ToList();
            Call("Recalculate",true,true);
            Check(Under<Image>((DependencyObject)Get("simSkillBar")).All(x=>x.Source!=null),"skill bar art "+h.id);
            foreach(var b in Result.Skills.Concat(Result.Relics)){
                if(b.Group==1)skills.Add(b.Id);else if(!souvenirs.Add(b.Id))continue;
                CheckCard(b,true,missing);cards++;
            }
            if(h.id=="invoker"){
                var staves=new[]{"invoker_ice_wall","invoker_tornado_dc","invoker_sun_strike_dc"};
                var crystals=new[]{"invoker_ghost_walk","invoker_emp_dc","invoker_sun_strike_dc"};
                for(int i=1;i<=3;i++)for(int j=1;j<=3;j++){
                    p.scepterOrb=i;p.shardOrb=j;Call("Recalculate",true,true);
                    foreach(var b in Result.Skills){
                        var t=e.Hud.tips[b.Id];
                        Check((t.UpgradeText(p,true)!=null)==(b.Id==staves[i-1]||SimEngine.Orb(b.Id)==i),"staff element "+i+" "+b.Id);
                        Check((t.UpgradeText(p,false)!=null)==(b.Id==crystals[j-1]),"shard element "+j+" "+b.Id);
                        CheckCard(b,false,missing);cards++;
                    }
                }
            }
            foreach(string k in e.Gear[h.id]){
                if(k==SimEngine.Shard||!equipment.Add(k))continue;
                e.Equip(p,0,k);var result=e.Calculate(p);
                win.GetType().GetField("simulation",Flags).SetValue(win,result);
                CheckCard(result.Slots[0].Item,true,missing);cards++;
            }
        }
        foreach(var a in e.Gems.Values){
            var special=a.pool=="邪异·负面"?"cog_bad":(string)Call("SpecialGemArt",a);
            foreach(var key in special==null?a.skills:new[]{special})Check(Call("Art",key)!=null,"stone graphic "+key);
            for(int tier=0;tier<5;tier++){
                if(!SimEngine.Available(a,tier))continue;
                var icon=(ImageSource)Call("CogArt",a,tier,false);
                Check(icon!=null&&icon.Width>0&&icon.Height>0&&icon.IsFrozen,"gear icon "+a.id+" #"+tier);cogs++;
            }
        }
        Check(skills.Count==183&&souvenirs.Count==184&&equipment.Count==181&&cogs==3277,"HUD coverage");
        Check(missing.Count==0,"missing numbers "+String.Join(" ",missing.Take(65))+" / "+missing.Count);
        Console.WriteLine("HUD: "+cards+" cards, "+skills.Count+" skills, "+souvenirs.Count+" souvenirs, "+equipment.Count+" gear, "+cogs+" grade icons");
    }
    static Window Make(string path){
        return (Window)Activator.CreateInstance(typeof(Atlas),Flags,null,new object[]{path},null);
    }
    public static void Run(){
        string path=Path.Combine(Path.GetTempPath(),"AtlasSimUI-"+Guid.NewGuid().ToString("N"));
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        try{
            win=Make(path);Update();Header("simButton");Update();
            Check(Plan.hero=="crystal_maiden","opens selected hero");
            Press("simPoolList","装备 希瓦的守护");Press("simPoolList","装备 风之杖");
            Check(Result.Holes==7&&Plan.bag[1].item=="item_wind_waker","auto advance");
            BasicNavigation();
            Press("simBagView","物品栏 1",true);Press("gemList","冰霜新星 伤害 远古");
            Check(Result.Value("crystal_maiden_crystal_nova","nova_damage")==560,"ancient");
            var beforeHover=Plan;
            string preview=(string)Call("GemPreview",((SimEngine)Get("sim")).Gems[SimEngine.Support],4);
            Check(preview.Contains("560 → 695"),"preview local increase: "+preview);
            Check(Plan==beforeHover&&Result.Used==1&&Result.Value("crystal_maiden_crystal_nova","nova_damage")==560,"preview read only");
            Press("gemTabs","装备");Press("gemList","通用装备 强化增幅 远古");Press("gemList","通用装备 强化增幅 远古");
            Check(Result.Value("crystal_maiden_crystal_nova","nova_damage")==830,"local support x2");
            Call("PickGem",0);
            preview=(string)Call("GemPreview",((SimEngine)Get("sim")).Gems[SimEngine.Support],4);
            Check(preview.Contains("830 → 260")&&Result.Value("crystal_maiden_crystal_nova","nova_damage")==830,"preview replacing original damage: "+preview);
            Press("simPoolTabs","纪念品");Press("simPoolList","纪念品 微型冰屋");
            Check((int)Get("simGemTab")==2&&Result.Relics.Count==1,"dynamic relic table");
            Press("simBagView","物品栏 2",true);Press("gemList","微型冰屋 额外持续时间 远古");
            Check(Result.Value("crystal_maiden_frostbite_dc","duration")==5.5,"relic chain");
            Press("simPoolList","纪念品 微型冰屋");Check(Result.Locked==1,"relic restore");
            Press("simBanner","撤销");Check(Result.Locked==0&&Result.Relics.Count==1,"undo");
            Press("simBanner","重做");Check(Result.Locked==1,"redo");Press("simBanner","撤销");
            Press("simBanner","模拟条件",true);Update();
            var input=Under<TextBox>((DependencyObject)Get("simPopup")).First(b=>AutomationProperties.GetName(b).Contains("爆炸命中"));
            input.Text="8";Press("simPopup","应用条件");
            Check(Result.Value("crystal_maiden_freezing_field_dc","calc_damage")==1800,"scenario controls");
            Press("simBanner","英雄等级",true);Update();Press("simPopup","冰霜新星 减一级");Press("simPopup","应用");
            Check(Result.Powers["crystal_maiden_crystal_nova"].Rank==3,"ranks");
            Press("simBanner","选择英雄");Update();
            var search=Under<TextBox>((DependencyObject)Get("simPopup")).First();search.Text="电狗";Press("simPopup","选择 天穹守望者");
            Check(Plan.hero=="arc_warden"&&Result.Holes==0,"alias and per-hero record");
            Press("simPoolTabs","古董");for(int i=0;i<6;i++)Press("simPoolList","装备 亲王短刀");
            Press("gemTabs","全身");Press("gemList","乱流 每秒伤害/治疗 远古");
            Check(Result.Holes==48&&Result.Used==48&&Result.Value("arc_warden_flux_dc","damage_per_second")==2950,"UI fills all 48");
            Check((int)Get("simScope")==0,"batch reset");
            Press("simBanner","模拟条件",true);Update();
            input=Under<TextBox>((DependencyObject)Get("simPopup")).First(b=>AutomationProperties.GetName(b).Contains("持续作用"));
            input.Text="99999";Press("simPopup","应用条件");
            Check(Result.Value("arc_warden_flux_dc","calc_damage_per_second")==17700,"maximum number of ticks after 48 damage gems");
            Press("gemTabs","特殊");Press("gemList","邪异·负面 最大生命值 Ⅳ");
            Check(Result.Summary.Any(b=>b.Id=="extra"),"curse attached");
            Press("gemTabs","技能");Press("gemTabs","本件");Press("gemList","乱流 持续时间 普通");
            Check(Result.Value("arc_warden_flux_dc","damage_per_second")==2470&&Result.Value("arc_warden_flux_dc","duration")==18,"item only");
            Press("reportHead","仅变化");
            foreach(int w in new[]{774,854,918,920,958,1058,1060,1149,1150,1230,1408,1664})FormWidth(w,w<900?433:663);
            FormWidth(775,430);Press("gemLegend","搜索 / 筛选 ▾");
            Check(((Grid)Get("gemOptions")).Visibility==Visibility.Visible,"short window search");
            ((TextBox)Get("gemFind")).Text="乱流";Check(Under<Button>((Grid)Get("gemPanel")).Any(b=>AutomationProperties.GetName(b).StartsWith("乱流 ")), "short search results");
            Press("gemLegend","收起筛选 ▴");Update();
            Press("simBanner","重置");Check(Result.Holes==0,"reset");Press("simBanner","撤销");Check(Result.Used==48,"undo reset");
            Header("albumButton");Check((bool)Get("collecting"),"simulation to collection");
            Header("simButton");Check(Plan.hero=="arc_warden"&&Result.Used==48,"return simulation");
            Header("scanButton");Check((bool)Get("scanning"),"simulation to screenshot");
            Header("simButton");Header("shuffleButton");Check((bool)Get("shuffleOpen"),"simulation to shuffle");
            Header("simButton");Header("aboutButton");Check(((Grid)Get("aboutPane")).Visibility==Visibility.Visible,"simulation to help");
            Header("simButton");Header("simButton");Check((bool)Get("scanning")&&((Grid)Get("scanPane")).Visibility==Visibility.Visible,"restore previous page");
            win.Close();win=Make(path);Update();Header("simButton");
            Check(Plan.hero=="crystal_maiden"&&Result.Relics.Count==1&&Result.Used==4&&Plan.conditions["bursts"]==8,"persistence after restart");
            Check((int)Get("simItem")==1&&(int)Get("simHole")==1,"resume at a free socket");
            Press("reportHead","仅变化");Press("gemList","冰霜新星 伤害 普通");
            Check((bool)Get("simOnlyChanged")&&Result.Used==5&&Result.Value("crystal_maiden_crystal_nova","nova_damage")==880,"keep filter and original gems on first edit");
            Call("LoadSimHero","invoker");Press("simBanner","模拟条件",true);Update();
            var orbs=Under<TextBox>((DependencyObject)Get("simPopup")).Where(b=>AutomationProperties.GetName(b).Contains("环绕")).ToList();
            Check(orbs.Count==3,"all three elements");foreach(var meter in orbs)meter.Text="2";
            Press("simPopup","应用条件");Check(((Grid)Get("simPopup")).Visibility==Visibility.Visible&&Plan.conditions.Count==0,"reject excess orbs");
            foreach(var meter in orbs)meter.Text="1";Press("simPopup","应用条件");
            Check(((Grid)Get("simPopup")).Visibility!=Visibility.Visible&&Plan.conditions.Count==3,"apply valid elements");
            Call("LoadSimHero","arc_warden");Check(Result.Used==48,"restore second hero");
            Call("LoadSimHero","crystal_maiden");Press("simBanner","重置");
            Call("EquipSim","item_octarine_core");Call("EquipSim","item_wind_waker");
            Press("gemTabs","特殊");Press("gemList","邪异·负面 最大生命值 Ⅳ");
            Check(Result.Used==1&&Plan.bag[1].gems[0].curse==null&&Result.Summary.First(s=>s.Id=="extra").Value("最大生命值")==-120,"curse can occupy one free socket");
            Press("gemList","邪异·负面 最大生命值 Ⅳ");Check(Result.Used==0,"toggle standalone curse");
            Press("gemTabs","装备");Press("gemTabs","全身");
            var charge=((SimEngine)Get("sim")).Gems[SimEngine.Charge];
            preview=(string)Call("GemPreview",charge,4);
            Check(preview.Contains("4 孔缺少对应效果")&&Result.Used==0,"preview retains inactive item sockets");
            Press("gemList","通用装备 物品额外充能 远古");
            Check(Result.Holes==8&&Result.Used==8&&Result.Locked==4&&Result.Slots[0].Charges==0&&Result.Slots[1].Charges==8,"all on mixed gear");
            Call("PickSimItem",0);Call("EquipSim","item_wind_waker");
            Check(Result.Locked==0&&Result.Used==8&&Result.Slots[0].Charges==8,"reactivation when item changes");
            Press("simBanner","撤销");Check(Result.Locked==4,"restore inactive slots");
            HudActions();ContinuousSockets();InventoryNavigation();DelayedSimulationEvents();SelectedAugmentFlow();AllCards();
            Check(!File.Exists(Path.Combine(path,"collection.json")),"no collection data changed");
            Console.WriteLine("SimWindow PASSED: "+checks+" UI checks across 13 layouts");
        }finally{
            if(win!=null)win.Close();app.Shutdown();
            var dir=Path.Combine(path,"simulations");
            if(Directory.Exists(dir)){foreach(string f in Directory.GetFiles(dir))File.Delete(f);Directory.Delete(dir);}
            if(Directory.Exists(path)&&Directory.GetFileSystemEntries(path).Length==0)Directory.Delete(path);
        }
    }
}
