using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MidwayAtlas {
public partial class Atlas {
    Grid simSelector,simSelectorHead,simSelectorFoot,simQuick;
    Border simSelectorFrame;
    int simPicker=-1;
    const int AllAugmentsPage=3;
    // Navigation holds view state only. It never replaces a saved loadout or
    // consumes undo history. Keep one return point per distinct page.
    sealed class SimReturnPage {
        public int Kind,Scope,Item,Hole,Tab,Tier,Filter;
        public string Skill,Search,Target;
        public bool Compact,OnlyChanged;
        public double Offset,Totals;
        public Augment Offer;
    }
    readonly List<SimReturnPage> simTrail=new List<SimReturnPage>();
    SimReturnPage PreviousSimPage {get{return simTrail.LastOrDefault();}}
    static double SimOffset(ScrollViewer view){return view==null?0:view.VerticalOffset;}
    SimReturnPage RememberSimPage(int destination){
        int current=overviewBody!=null?AllAugmentsPage:simPicker;
        if(current<0){simTrail.Clear();return null;}
        if(current==destination)return null;
        var source=new SimReturnPage{
            Kind=current,Item=simItem,Hole=simHole,Scope=simScope,Tab=simGemTab,
            Skill=simSkill,Search=gemFind.Text,Compact=simCompactSearch,
            Filter=simFilter,OnlyChanged=simOnlyChanged,Target=simTarget,
            Offset=SimOffset(current==AllAugmentsPage?overviewScroll:current==1?gemScroll:reportScroll),
            Totals=SimOffset(overviewTotalsScroll),Offer=pendingAugment,Tier=pendingTier
        };
        int old=simTrail.FindLastIndex(p=>p.Kind==destination);
        var previous=old<0?null:simTrail[old];
        if(old>=0)simTrail.RemoveRange(old,simTrail.Count-old);
        simTrail.Add(source);
        return previous;
    }
    void DismissSelectorView(){
        simSelector.Visibility=Visibility.Collapsed;simPicker=-1;
    }
    void HideSelector(){
        if(simSelector==null)return;
        simTrail.Clear();HideSimPopup();DismissSelectorView();simScope=0;
        if(SimOpen&&plan!=null){DrawHud();RenderSimStage();}
    }
    void BackSimPage(){
        var page=PreviousSimPage;
        if(page==null){HideSelector();return;}
        simTrail.RemoveAt(simTrail.Count-1);
        HideSimPopup();DismissSelectorView();
        if(page.Kind==AllAugmentsPage){
            if(plan.bag[page.Item].item!=null){
                simItem=page.Item;simHole=SimEngine.Clamp(page.Hole,0,Math.Max(0,CurrentSlot.gems.Length-1));
            }
            simScope=page.Scope;pendingAugment=page.Offer;pendingTier=page.Tier;
            RestoreOverview(page);return;
        }
        if(page.Kind==1){
            simGemTab=page.Tab;simScope=page.Scope;simSkill=page.Skill;simCompactSearch=page.Compact;
            if((sim.Skills.ContainsKey(simSkill)||sim.Relics.ContainsKey(simSkill))&&!simulation.Powers.ContainsKey(simSkill)
                ||simSkill=="神杖"&&!plan.HasScepter()||simSkill=="魔晶"&&!plan.shard)simSkill="";
            simIgnore=true;gemFind.Text=page.Search;simIgnore=false;
            SizeSimGems();SetSelector(1);RenderSimGems();gemScroll.ScrollToVerticalOffset(page.Offset);return;
        }
        if(page.Kind==2){
            simFilter=page.Filter;simOnlyChanged=page.OnlyChanged;simTarget=page.Target;
            SetSelector(2);RenderSimReport(false);reportScroll.ScrollToVerticalOffset(page.Offset);return;
        }
        HideSelector();
    }
    Button SimBackButton(){
        var back=SimBtn("返回上一页",BackSimPage,false,"返回上一页，保留已经完成的修改",12);
        back.Height=29;back.Padding=M(5,1,5,1);back.Width=94;
        back.VerticalAlignment=VerticalAlignment.Center;
        return back;
    }
    void BuildSelector(){
        simSelector=G();simSelector.Visibility=Visibility.Collapsed;simSelector.Background=C("#B7020107");
        Grid.SetRowSpan(simSelector,3);At(simPane,simSelector);
        KeyboardNavigation.SetTabNavigation(simSelector,KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetControlTabNavigation(simSelector,KeyboardNavigationMode.Cycle);
        simSelector.MouseLeftButtonDown+=(s,e)=>{if(e.OriginalSource==simSelector)HideSelector();};
        var card=G(new[]{42.0,-1,50});simSelectorHead=G();simSelectorFoot=G();
        At(card,simSelectorHead);At(card,simCols,1);At(card,simSelectorFoot,2);
        simSelectorFrame=B(card,null,"#8D7651",2,M(8,0,8,2));simSelectorFrame.Background=Blend("#12111C","#222139");
        simSelectorFrame.MaxHeight=795;At(simSelector,simSelectorFrame);
    }
    void SetSelector(int kind){
        HideSimPopup();simPicker=kind;
        simSelector.Visibility=Visibility.Visible;simSelectorFrame.MaxWidth=kind==0?936:kind==1?880:759;
        for(int i=0;i<5;i++)simCols.ColumnDefinitions[i].Width=L(i==kind*2?-1:0);
        foreach(UIElement el in simCols.Children)el.Visibility=Grid.GetColumn(el)==kind*2?Visibility.Visible:Visibility.Collapsed;
        simSelectorFrame.Margin=M(simSmall?9:22,simLow?5:15,simSmall?9:22,simLow?5:15);
        DrawSelectorBars();
    }
    void DrawSelectorBars(){
        if(simPicker<0)return;
        bool focusClose=!simSelector.IsKeyboardFocusWithin||simSelectorHead.IsKeyboardFocusWithin;
        bool showBack=simPicker==1||PreviousSimPage!=null;
        var head=G(null,new[]{-1.0,showBack?108:0,41});head.Margin=M(6,0,0,0);
        string title=simPicker==0?(simPool==2?"选择纪念品":"选装备"):simPicker==1?"选择强化":"数值对比";
        At(head,T(title+"    /    "+SimHero.name,15,HudGold,true));
        if(showBack)At(head,SimBackButton(),0,1);
        var exit=SimBtn("×",HideSelector,false,"回到强化模拟主页面  ·  Esc",18);exit.Padding=M(2,0,2,1);exit.MinHeight=27;
        At(head,exit,0,2);FillGrid(simSelectorHead,head);
        if(focusClose&&simSelector.IsVisible)exit.Focus();
        ((Grid)simSelectorFrame.Child).RowDefinitions[2].Height=L(simPicker==1?33:50);
        var foot=G(null,new[]{-1.0,simPicker==1?0:81,simPicker==1?0:91});foot.Margin=M(3,3,2,3);
        if(simPicker==0&&simPool!=2){
            var slots=G(null,new[]{72.0,-1,-1,-1,-1,-1,-1,-2.5});
            At(slots,T("物品栏",12,Muted,true));
            for(int i=0;i<6;i++){
                int pos=i;var item=plan.bag[i];var tile=G();
                if(item.item!=null)tile.Background=HudTexture(item.item,Stretch.UniformToFill);
                else {tile.Background=HudTexture("inventory_item_well");At(tile,HudText((i+1).ToString(),12,Muted));}
                var button=HudControl("指定物品栏 "+(i+1),B(tile,null,NextSimItem()==i?Gold:"#605461",1),()=>PickSimItem(pos),
                    "选中第 "+(i+1)+" 格，右击卸下"+(item.item==null?"":" "+index[item.item].name));
                button.MaxWidth=54;button.Margin=M(1,2,1,2);button.PreviewMouseRightButtonDown+=(o,e)=>{e.Handled=true;if(ActiveSimControl(button))RemoveSimItem(pos);};
                At(slots,button,0,i+1);
            }
            var next=T("  装入第 "+(NextSimItem()+1)+" 格",12,HudGold);At(slots,next,0,7);At(foot,slots);
        }else{
            string msg=simPicker==1?(simScope==0?"选好品级后进入「所有强化」，单孔模式可连续点孔。":simScope==1?"将按所选品级覆盖目标装备的全部孔。":"将覆盖所有装备的 "+simulation.Holes+" 个强化孔。"):
                simPicker==0?"已选 "+plan.relics.Count+" 件，点击已选纪念品可取消。":"点击数值查看计算来源，点击标题切换查看对象。";
            At(foot,T(msg,12,simPicker==1&&simScope!=0?SimWarning:Muted));
        }
        if(simPicker==1){FillGrid(simSelectorFoot,foot);return;}
        var undo=SimBtn("撤销",()=>UndoSim(),false,"撤销上一步  ·  Ctrl+Z");SimState(undo,SimPast.Undo.Count>0);
        undo.Margin=M(0,0,7,0);At(foot,undo,0,1);
        var source=PreviousSimPage;
        bool resume=simPicker==0&&source!=null&&source.Kind==AllAugmentsPage&&source.Offer!=null;
        var done=SimBtn(resume?"继续镶嵌":"完成",BackSimPage,true);At(foot,done,0,2);
        FillGrid(simSelectorFoot,foot);
    }
    void OpenPool(bool relic){
        RememberSimPage(0);SetSelector(0);ChangeSimPool(relic?2:simPool==2?0:simPool);
    }
    void OpenGemPicker(Augment from=null){
        RememberSimPage(1);simScope=0;
        if(from!=null&&sim.Gate(plan,from.id)==null){
            simGemTab=GemTab(from);simSkill=GemArt(from)??"";
        }
        SetSelector(1);
        simIgnore=true;gemFind.Clear();simIgnore=false;
        RenderSimGems();gemScroll.ScrollToTop();
    }
    void OpenReport(){
        RememberSimPage(2);SetSelector(2);RenderSimReport(true);
    }
    void ChooseSkillGems(string id){
        simGemTab=sim.Relics.ContainsKey(id)?2:0;simSkill=id;
        OpenGemPicker();
    }
    void DrawQuickFilters(){
        if(simQuick==null)return;
        if(simGemTab!=0){
            string info=simGemTab==1?"物品属性、主动技能、额外充能与同件强化增幅":simGemTab==2?"只显示已选纪念品对应的强化":"事件强化为固定品级，邪异可附加或独立镶嵌";
            var row=G(null,new[]{-1.0,130});At(row,T(info,12,HudDim));
            At(row,SimBtn(simGemTab==2?"选择纪念品":"查看所有强化",()=>{if(simGemTab==2)OpenPool(true);else ShowAllAugments();}),0,1);
            FillGrid(simQuick,row);return;
        }
        var pool=sim.EligibleSkills(plan).ToList();
        var labels=new List<string>{"","被动","先天","神杖","魔晶"};
        var keys=simulation.Skills.Select(s=>s.Id).ToArray();
        var tabs=G(null,new[]{simSmall?320.0:370,-1.0});var filters=G(null,new[]{-1.0,-1,-1,-1,-1});
        for(int i=0;i<labels.Count;i++){
            string key=labels[i];int count=pool.Count(a=>GemMatchesFilter(a,key));
            string label=key==""?"全部":key;
            var btn=SimBtn(label,()=>SetSkillFilter(key),simSkill==key,label+"强化  ·  "+count+" 项",12);
            btn.Margin=M(0,0,4,0);btn.Padding=M(1,2,1,2);
            if(count==0){
                bool canUnlock=(key=="神杖"||key=="魔晶")&&db.augmentPools[plan.hero].augments.Any(a=>a.pool==key);
                SimState(btn,false);ToolTipService.SetShowOnDisabled(btn,true);
                btn.ToolTip=canUnlock?"开启"+key+"后可用":"当前英雄没有此类强化";
            }
            At(filters,btn,0,i);
        }
        At(tabs,filters);
        var spells=G(null,Enumerable.Repeat(-1.0,keys.Length).ToArray());spells.Margin=M(6,0,0,0);
        for(int i=0;i<keys.Length;i++){
            string id=keys[i];var art=B(HudImage(id,Double.NaN,Double.NaN,Stretch.UniformToFill),null,simSkill==id?Gold:"#17151B");
            if(simSkill==id)art.BorderThickness=new Thickness(2);
            var b=HudControl("筛选 "+sim.Skills[id].name,art,()=>SetSkillFilter(simSkill==id?"":id),
                sim.Skills[id].name+"  ·  "+sim.SkillKind(id)+"  ·  "+pool.Count(a=>a.skills.Contains(id))+" 项");
            b.MaxWidth=b.MaxHeight=simLow?25:32;b.Margin=M(1,1,1,1);At(spells,b,0,i);
        }
        At(tabs,spells,0,1);FillGrid(simQuick,tabs);
    }
    bool GemMatchesFilter(Augment a,string key){
        return key==""||a.skills.Contains(key)||a.pool==key||key=="被动"&&sim.IsPassive(a)
            ||key=="先天"&&a.skills.Any(id=>sim.Skills.ContainsKey(id)&&sim.Skills[id].kind=="先天");
    }
    void SetSkillFilter(string key){
        simSkill=key;simIgnore=true;gemFind.Clear();simIgnore=false;
        RenderSimGems();gemScroll.ScrollToTop();
    }
}
}
