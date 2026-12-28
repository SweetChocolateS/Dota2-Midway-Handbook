using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MidwayAtlas {
public partial class Atlas {
    Grid simPoolHead,simPoolTabs,simBagView,simPoolBottom;
    ScrollViewer simPoolScroll;
    StackPanel simPoolList;
    TextBox simFind;
    void BuildSimPool(){
        simLeft=G(new[]{36.0,33,41,-1,35});simLeft.Margin=M(9,3,7,5);At(simCols,SimSurface(simLeft));
        simPoolHead=G();At(simLeft,simPoolHead);
        simPoolTabs=G();At(simLeft,simPoolTabs,1);
        var find=SimSearch("搜索物品",out simFind,()=>{if(!simIgnore){RenderSimPool();simPoolScroll.ScrollToTop();}});
        find.Margin=M(0,0,1,0);At(simLeft,find,2);
        simPoolScroll=SimScroll(out simPoolList,"可选物品");At(simLeft,simPoolScroll,3);
        simPoolBottom=G();At(simLeft,simPoolBottom,4);
    }
    void SizeSimPool(){
        simLeft.Margin=M(simSmall?5:9,2,simSmall?4:7,4);
        simLeft.RowDefinitions[0].Height=L(simLow?27:36);
        simLeft.RowDefinitions[1].Height=L(simLow?29:33);
        simLeft.RowDefinitions[2].Height=L(simLow?35:41);
        simLeft.RowDefinitions[4].Height=L(simLow?29:35);
    }
    void ChangeSimPool(int tab){
        simPool=tab;simPicked=false;simIgnore=true;simFind.Clear();simIgnore=false;
        RenderSimPool();simPoolScroll.ScrollToTop();
    }
    void RenderSimPool(){
        var h=SimHero;string query=simFind.Text.Trim();bool relic=simPool==2;
        IEnumerable<string> pool=simPool==0?h.gear:simPool==1?h.antiques:relic?h.Souvenirs:
            sim.Gear[h.id].Where(k=>!index[k].Final).OrderBy(k=>index[k].cost);
        if(relic){
            if(simPicked)pool=pool.Where(k=>plan.relics.Contains(k));
            else pool=pool.OrderBy(k=>sim.Relics[k].name,StringComparer.Create(CN,false));
        }
        var keys=pool.Where(k=>query==""||(relic?Has(sim.Relics[k].name,query)||Has(sim.Relics[k].english,query):ItemNameMatches(index[k],query))).ToArray();
        var top=G(null,new[]{-1.0,50});
        At(top,T(relic?"纪念品候选":"装备候选",simSmall?13:14,White,true));
        var count=SimRight(keys.Length+" 件");count.Margin=M(0,0,4,0);At(top,count,0,1);FillGrid(simPoolHead,top);
        var tabs=G(null,new[]{-1.0,-1,-1.34,-1});
        for(int i=0;i<4;i++){int tab=i;
            var b=SimBtn(simPoolNames[i],()=>ChangeSimPool(tab),i==simPool,null,simTight?11:12);
            b.Margin=M(0,0,i==3?0:3,0);b.Padding=M(0,3,0,3);At(tabs,b,0,i);
        }
        FillGrid(simPoolTabs,tabs);
        simPoolList.Children.Clear();
        var choices=new System.Windows.Controls.Primitives.UniformGrid{Columns=simSmall?3:4};
        if(keys.Length>0)simPoolList.Children.Add(choices);
        foreach(var k in keys){
            var it=relic?null:index[k];var mem=relic?sim.Relics[k]:null;
            bool shard=k==SimEngine.Shard;
            string name=relic?mem.name:it.name;
            bool chosen=relic?plan.relics.Contains(k):shard?plan.shard:CurrentSlot.item==k;
            
            var holder=G(null,new[]{46.0,-1,36});
            FrameworkElement pic=relic?(FrameworkElement)RelicMedal(k,34,chosen):Pic(k,39,29);
            pic.HorizontalAlignment=HorizontalAlignment.Left;At(holder,pic);
            var label=T(name,simSmall?11.5:12.5,chosen?(relic?SimMint:Gold):White,chosen);
            label.TextWrapping=TextWrapping.Wrap;label.TextTrimming=TextTrimming.None;
            At(holder,label,0,1);
            string badge=relic?(chosen?"✓":"＋"):shard?(chosen?"✓":"用"):sim.Data.gear[k].holes+(simSmall?"孔":" 孔");
            At(holder,SimRight(badge,relic?14:11,chosen?SimMint:relic?Soft:Muted,chosen),0,2);
            string extra=relic?(chosen?"点击取消纪念品，已镶嵌的关联强化暂停生效":"点击选择并显示对应强化"):shard?"使用后不占格":N(it.cost)+" 金   ·   "+badge+"   ·   点击装备至第 "+(NextSimItem()+1)+" 格";
            var b=SimRow((relic?"纪念品 ":"装备 ")+name,holder,()=>{if(relic)PickSimRelic(k);else EquipSim(k);},chosen);
            AttachCandidate(b,k,relic,extra);
            b.Margin=M(0,0,3,simLow?3:4);b.Padding=M(simTight?3:6,simLow?4:6,simTight?3:6,simLow?4:6);
            if(chosen&&(relic||shard)){b.Background=C(SimAdded);b.BorderBrush=C("#477B70");}
            choices.Children.Add(b);
        }
        if(keys.Length==0)simPoolList.Children.Add(Wrap(simPicked?"还没有符合条件的已选纪念品。":"没有匹配的物品。",12));
        var foot=SimBtn((relic&&simPicked?"显示全部":"已选纪念品")+"   "+plan.relics.Count+"  ›",()=>{
            if(!relic)ChangeSimPool(2);
            else {simPicked=!simPicked;RenderSimPool();simPoolScroll.ScrollToTop();}
        },relic&&simPicked,"查看本英雄已选择的纪念品");
        foot.Foreground=C(plan.relics.Count>0?SimMint:Muted);
        FillGrid(simPoolBottom,foot);DrawSelectorBars();
    }
    static void SimTip(Button b){
        var content=b.ToolTip as UIElement;
        if(content!=null)b.ToolTip=new ToolTip{Content=content,Background=C("#F41B1822"),BorderBrush=C("#917C57"),Padding=M(11,7,11,7),HasDropShadow=true};
        ToolTipService.SetShowDuration(b,30000);ToolTipService.SetInitialShowDelay(b,300);
    }
    void PickSimRelic(string id){
        bool was=plan.relics.Contains(id);
        SimEdit(()=>{
            if(was)plan.relics.Remove(id);else plan.relics.Add(id);
            simGemTab=2;simSkill="";simIgnore=true;gemFind.Clear();simIgnore=false;
            SimFocus(was?(plan.relics.LastOrDefault()??""):id);
        },(was?"已取消 ":"已选择 ")+sim.Relics[id].name+(was?"":"  ·  可在「选择强化」中选择它的强化"));
        gemScroll.ScrollToTop();
    }
    int NextSimItem(){
        if(simAuto&&CurrentSlot.item!=null)for(int n=1;n<6;n++)if(plan.bag[(simItem+n)%6].item==null)return (simItem+n)%6;
        return simItem;
    }
    void EquipSim(string id){
        int pos=NextSimItem();bool shard=id==SimEngine.Shard;
        int lost=shard?0:plan.bag[pos].gems.Skip(sim.Data.gear[id].holes).Count(x=>x!=null);
        SimEdit(()=>{
            if(shard){plan.shard=!plan.shard;SimFocus("");return;}
            sim.Equip(plan,pos,id);
            simItem=pos;simAuto=true;simHole=FirstSocket(CurrentSlot);
            SimFocus(SimItemKey(pos));
        },shard?(plan.shard?"魔晶已取消":"魔晶已生效，不占物品栏"):
            "第 "+(pos+1)+" 格  ·  "+index[id].name+"  ·  "+sim.Data.gear[id].holes+" 孔"+(lost>0?"  ·  已移除溢出的 "+lost+" 颗强化，可撤销":"  ·  点击「选择强化」挑选品级"));
    }
    static int FirstSocket(SimSlot s){return Math.Max(0,Array.FindIndex(s.gems,g=>g==null));}
    void PickSimItem(int pos){
        simItem=pos;simHole=FirstSocket(CurrentSlot);simAuto=false;SimFocus(SimItemKey(pos));
        simMessage=CurrentSlot.item==null?"选择装备放入第 "+(pos+1)+" 格":"当前第 "+(pos+1)+" 格  ·  双击换装，右击卸下";
        PaintSimulation(true);
    }
    void RemoveSimItem(int pos){
        if(plan.bag[pos].item==null){SimNotice("这一格是空的");return;}
        SimEdit(()=>{
            sim.Equip(plan,pos,null);simItem=pos;simAuto=false;simHole=0;SimFocus("");
        },"已卸下第 "+(pos+1)+" 格的装备与强化，可撤销");
    }
    void OpenEquipmentSlot(int pos){
        PickSimItem(pos);OpenPool(false);
    }
    void SimStatType(){
        if(!SimEngine.ToggleStat(CurrentSlot.item))return;
        int next=(CurrentSlot.stat+1)%3;
        SimEdit(()=>{CurrentSlot.stat=next;SimFocus(SimItemKey(simItem));},"当前形态  ·  "+simStats[next]);
    }
    void BuildSimCenter(){
        simMiddle=G(new[]{42.0,4,-1});At(simCols,simMiddle,0,2);
        simQuick=G();simQuick.Margin=M(7,1,7,0);At(simMiddle,simQuick);
        BuildSimGems();
    }
    void SizeSimCenter(){
        simMiddle.RowDefinitions[0].Height=L(simLow?30:40);
        SizeSimGems();
    }
    void RenderSimCenter(){DrawHud();}
    Grid InventoryPips(SimSlot s,SimSlotResult r){
        var pips=new Canvas{Width=22,Height=46,ClipToBounds=false};
        for(int i=0;i<s.gems.Length;i++){
            var stone=s.gems[i];bool locked=stone!=null&&r.Stones[i].Locked!=null;
            string key=stone==null?"item_affix_socket":locked||sim.Gems[stone.id].pool=="邪异·负面"?"cog_bad_small":"grade"+stone.tier;
            var pip=HudImage(key,12.5,11.5);
            Canvas.SetLeft(pip,(i%2)*8.8);Canvas.SetBottom(pip,i*4.85);pips.Children.Add(pip);
            if(stone!=null&&stone.curse!=null){
                var curse=HudImage("cog_bad_small",6,6);Canvas.SetLeft(curse,(i%2)*8.8+6);Canvas.SetBottom(curse,i*4.85+5);pips.Children.Add(curse);
            }
        }
        var fit=new Viewbox{Child=pips,Height=HudShort?26:simSmall?33:39,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom};
        fit.Margin=M(2,0,0,1);var g=G();At(g,fit);return g;
    }
    Button BagSlot(int pos){
        var s=plan.bag[pos];var r=simulation.Slots[pos];bool empty=s.item==null,on=simItem==pos;
        var art=G();art.ClipToBounds=true;
        if(!empty){
            art.Background=HudTexture(s.item,Stretch.UniformToFill);
            At(art,HudImage("inventory_item_bevel",Double.NaN,Double.NaN,Stretch.Fill));
            ShowMana(art,r.Item,HudShort?9:11);
            At(art,InventoryPips(s,r));
        }else if(on)At(art,HudText("+",HudShort?16:23,HudGold));
        var number=HudTag((pos+1).ToString(),HudShort?9:11,on?Gold:White);
        number.HorizontalAlignment=HorizontalAlignment.Right;number.VerticalAlignment=VerticalAlignment.Top;At(art,number);
        var frame=B(art,on&&empty?"#4B9D7432":null,on?"#FFDB82":"#690B0A0B",1);
        if(on)frame.BorderThickness=new Thickness(2);
        var title="物品栏 "+(pos+1)+" "+(empty?"空":index[s.item].name);
        var slot=HudControl(title,frame,()=>{if(empty)OpenEquipmentSlot(pos);else PickSimItem(pos);});slot.Margin=M(2,2,2,2);
        slot.PreviewMouseLeftButtonDown+=(o,e)=>{
            if(empty||e.ClickCount!=2||simItem!=pos||!ActiveSimControl(slot))return;
            e.Handled=true;OpenEquipmentSlot(pos);
        };
        if(empty)slot.ToolTip="第 "+(pos+1)+" 格  ·  点击选择装备";
        else ItemHint(slot,pos);
        slot.PreviewMouseRightButtonDown+=(o,e)=>{e.Handled=true;if(ActiveSimControl(slot))RemoveSimItem(pos);};return slot;
    }
    void DrawBag(){
        var area=G(new[]{-.72,-.28});area.Background=HudTexture("inventory_bg");
        var bag=G(new[]{-1.0,-1},new[]{-1.0,-1,-1});bag.Margin=M(3,HudShort?4:6,3,1);
        for(int i=0;i<6;i++)At(bag,BagSlot(i),i/3,i%3);
        At(area,bag);
        bool hasShape=SimEngine.ToggleStat(CurrentSlot.item);
        var actions=G(null,new[]{hasShape?-.73:0.0,-1.7});actions.Margin=M(4,1,4,3);
        if(hasShape)At(actions,SimBtn(simStats[CurrentSlot.stat],SimStatType,true,"切换当前装备的属性形态",11));
        var remove=SimBtn("卸下（右键）",()=>RemoveSimItem(simItem),false,"卸下当前格的装备和强化，也可以右击物品卸下",11.5);
        At(actions,remove,0,1);SimState(remove,CurrentSlot.item!=null);
        foreach(var b in actions.Children.OfType<Button>()){
            b.Margin=M(1,0,1,0);b.Padding=M(1,0,1,0);b.MinHeight=HudShort?19:24;b.MaxHeight=30;
            b.FontSize=simTight?10.5:12;
        }
        At(area,actions,1);var bagSection=G(new[]{simLow?30.0:37,-1});
        var all=SimBtn("所有强化",ShowAllAugments,false,"查看与编辑已装强化   "+simulation.Used+" / "+simulation.Holes+" 孔",simTight?11:12);
        all.Margin=M(1,1,1,2);all.Padding=M(0,2,0,2);all.MinHeight=24;all.VerticalAlignment=VerticalAlignment.Stretch;
        At(bagSection,all);At(bagSection,area,1);
        FillGrid(simBagView,bagSection);
    }
    void DrawRelics(){
        var view=G(new[]{HudShort?26.0:33,-1,HudShort?22:29});view.Margin=M(simSmall?4:9,4,simSmall?5:10,3);
        var title=G(null,new[]{-1.0,simTight?78:simSmall?86:100});
        At(title,HudFit(HudText("纪念品",HudShort?12:14,HudGold)));
        var choose=SimBtn("选择纪念品",()=>OpenPool(true),false,"选择或移除纪念品",simTight?10.5:12);
        choose.Padding=M(1,1,1,1);choose.MinHeight=22;At(title,choose,0,1);At(view,title);
        int limit=simSmall?3:4;
        int n=Math.Min(limit,Math.Max(1,plan.relics.Count));
        var row=G(null,Enumerable.Repeat(-1.0,n).ToArray());
        if(plan.relics.Count==0){
            var blank=HudControl("添加纪念品",HudFit(RelicMedal(null,HudShort?38:55)),()=>OpenPool(true),"选择纪念品");At(row,blank);
        }else{
            int cap=plan.relics.Count>limit?limit-1:limit;
            var shown=plan.relics.AsEnumerable().Reverse().Take(cap).Reverse().ToArray();
            for(int i=0;i<shown.Length;i++){
                string id=shown[i];var badge=HudFit(RelicMedal(id,HudShort?41:simSmall?48:60,simTarget==id));
                var b=HudControl("纪念品强化 "+sim.Relics[id].name,badge,()=>ShowSkill(id));PowerHint(b,simulation.Powers[id]);
                b.PreviewMouseRightButtonDown+=(sender,e)=>{e.Handled=true;if(ActiveSimControl(b))ChooseSkillGems(id);};At(row,b,0,i);
            }
            if(shown.Length<plan.relics.Count){
                var more=HudControl("查看已选纪念品",HudText("+"+(plan.relics.Count-cap),15,HudGold),()=>{
                    OpenPool(true);simPicked=true;RenderSimPool();
                },"查看全部已选纪念品");At(row,more,0,n-1);
            }
        }
        At(view,row,1);
        var value=G(null,new[]{-1.0,-1.1});value.Margin=M(0,1,0,1);
        var used=HudControl("查看强化孔",HudFit(HudText(simulation.Used+" / "+simulation.Holes+" 孔",HudShort?10:12,Muted)),ShowAllAugments,"查看所有强化");
        At(value,used);
        var price=Stack(true);price.Children.Add(HudImage("gold_small",HudShort?13:18,HudShort?13:18));
        price.Children.Add(HudText(" "+N(simulation.Price),HudShort?11:13,"#FFDA76"));
        var bg=B(HudFit(price));bg.Background=HudTexture("gold_bg");bg.ToolTip="六格物品总标价";At(value,bg,0,1);
        At(view,value,2);FillGrid(simRelicBar,view);
    }
}
}
