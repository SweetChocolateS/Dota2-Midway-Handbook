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
    static void Press(string container,string name,bool starts=false){
        var box=(DependencyObject)Get(container);
        var buttons=Under<Button>(box).ToArray();
        var found=buttons.FirstOrDefault(b=>starts?AutomationProperties.GetName(b).StartsWith(name,StringComparison.Ordinal):AutomationProperties.GetName(b)==name);
        if(found==null)throw new Exception("Missing "+name+" in "+container+"\n"+String.Join("|",buttons.Select(b=>AutomationProperties.GetName(b)).Take(22)));
        Act(found);
    }
    static void FormWidth(int width,int height){
        Update(width,height);
        foreach(var key in new[]{"simBanner","simPoolScroll","gemScroll","reportScroll","simBagView","simSockets"}){
            var box=(FrameworkElement)Get(key);Check(box.ActualWidth>110&&box.ActualHeight>=20,"positive viewport "+key+" "+width);
        }
        var grid=(Grid)Get("simCols");
        Check(grid.ColumnDefinitions.Sum(col=>col.ActualWidth)<=grid.ActualWidth+2,"fit columns "+width);
        foreach(var b in Under<Button>((DependencyObject)Get("simBanner"))){
            var where=b.TranslatePoint(new Point(),(Grid)Get("simBanner"));
            Check(where.X>=-1&&where.X+b.ActualWidth<=((Grid)Get("simBanner")).ActualWidth+1,"button outside banner "+width);
        }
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
            Press("simPoolTabs","古董");Press("simPoolList","装备 亲王短刀");Press("simBagView","复制六格");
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
