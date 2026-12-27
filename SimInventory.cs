using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MidwayAtlas {
public partial class Atlas {
    Grid simPoolHead,simPoolTabs,simBagView,simPoolBottom,simSockets;
    ScrollViewer simPoolScroll;
    StackPanel simPoolList;
    TextBox simFind;
    void BuildSimPool(){
        simLeft=G(new[]{36.0,33,41,-1,35});simLeft.Margin=M(9,3,7,5);At(simCols,B(simLeft,Side,Line,7));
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
        foreach(var k in keys){
            var it=relic?null:index[k];var mem=relic?sim.Relics[k]:null;
            bool shard=k==SimEngine.Shard;
            string name=relic?mem.name:it.name;
            bool chosen=relic?plan.relics.Contains(k):shard?plan.shard:CurrentSlot.item==k;
            string desc=relic?mem.intro:it.intro;
            var holder=G(null,new[]{simTight?29.0:simSmall?34:42,-1,simTight?22:simSmall?25:34});
            var pic=Pic(k,simTight?24:simSmall?28:34,simTight?19:simSmall?21:26);
            pic.HorizontalAlignment=HorizontalAlignment.Left;At(holder,pic);
            var label=T(name,simSmall?11.5:12.5,chosen?(relic?SimMint:Gold):White,chosen);
            label.TextWrapping=TextWrapping.Wrap;label.TextTrimming=TextTrimming.None;
            At(holder,label,0,1);
            string badge=relic?(chosen?"✓":"＋"):shard?(chosen?"✓":"用"):sim.Data.gear[k].holes+(simSmall?"孔":" 孔");
            At(holder,SimRight(badge,relic?14:11,chosen?SimMint:relic?Soft:Muted,chosen),0,2);
            string extra=relic?(chosen?"点击取消纪念品，已镶嵌的关联强化暂停生效":"点击选择并显示对应强化"):shard?"使用后不占格":N(it.cost)+" 金   ·   "+badge+"   ·   点击装备至第 "+(NextSimItem()+1)+" 格";
            var b=SimRow((relic?"纪念品 ":"装备 ")+name,holder,()=>{if(relic)PickSimRelic(k);else EquipSim(k);},chosen);
            b.ToolTip=Wrap(name+"   ·   "+extra+"\n"+desc+(relic?"":"\n"+String.Join("   ",it.stats??new string[0])),12,White);
            ((TextBlock)b.ToolTip).MaxWidth=340;SimTip(b);
            b.Margin=M(0,0,3,simLow?3:4);b.Padding=M(simTight?3:6,simLow?4:6,simTight?3:6,simLow?4:6);
            if(chosen&&(relic||shard)){b.Background=C(SimAdded);b.BorderBrush=C("#477B70");}
            simPoolList.Children.Add(b);
        }
        if(keys.Length==0)simPoolList.Children.Add(Wrap(simPicked?"还没有符合条件的已选纪念品。":"没有匹配的物品。",12));
        var foot=SimBtn((relic&&simPicked?"显示全部":"已选纪念品")+"   "+plan.relics.Count+"  ›",()=>{
            if(!relic)ChangeSimPool(2);
            else {simPicked=!simPicked;RenderSimPool();simPoolScroll.ScrollToTop();}
        },relic&&simPicked,"查看本英雄已选择的纪念品");
        foot.Foreground=C(plan.relics.Count>0?SimMint:Muted);
        FillGrid(simPoolBottom,foot);
    }
    static void SimTip(Button b){
        var content=b.ToolTip as UIElement;
        if(content!=null)b.ToolTip=new ToolTip{Content=content,Background=C("#212B35"),BorderBrush=C("#4A5C69"),Padding=M(11,7,11,7),HasDropShadow=true};
        ToolTipService.SetShowDuration(b,30000);ToolTipService.SetInitialShowDelay(b,300);
    }
    void PickSimRelic(string id){
        bool was=plan.relics.Contains(id);
        SimEdit(()=>{
            if(was)plan.relics.Remove(id);else plan.relics.Add(id);
            simGemTab=2;simSkill="";simIgnore=true;gemFind.Clear();simIgnore=false;
            SimFocus(was?(plan.relics.LastOrDefault()??""):id);
        },(was?"已取消 ":"已选择 ")+sim.Relics[id].name+(was?"":"  ·  可在中间的纪念品栏为它打强化"));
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
            "第 "+(pos+1)+" 格  ·  "+index[id].name+"  ·  "+sim.Data.gear[id].holes+" 孔"+(lost>0?"  ·  已移除溢出的 "+lost+" 颗强化，可撤销":"  ·  点击品级数值打入强化"));
    }
    static int FirstSocket(SimSlot s){return Math.Max(0,Array.FindIndex(s.gems,g=>g==null));}
    void PickSimItem(int pos){
        simItem=pos;simHole=FirstSocket(CurrentSlot);simAuto=false;SimFocus(SimItemKey(pos));
        simMessage=CurrentSlot.item==null?"选择左侧装备放入第 "+(pos+1)+" 格":"当前操作第 "+(pos+1)+" 格，选择左侧装备会替换这一格";
        PaintSimulation(true);
    }
    void RemoveSimItem(int pos){
        if(plan.bag[pos].item==null){SimNotice("这一格是空的");return;}
        SimEdit(()=>{
            sim.Equip(plan,pos,null);simItem=pos;simAuto=false;simHole=0;SimFocus("");
        },"已卸下第 "+(pos+1)+" 格的装备与强化，可撤销");
    }
    void CloneSimItem(){
        if(CurrentSlot.item==null){SimNotice("请先选择一件装备");return;}
        SimEdit(()=>{
            var origin="@"+simItem+".";
            var copy=plan.conditions.Where(x=>x.Key.StartsWith(origin,StringComparison.Ordinal)).ToArray();
            for(int i=0;i<6;i++)if(i!=simItem){
                plan.bag[i]=CurrentSlot.Clone();
                foreach(string key in plan.conditions.Keys.Where(x=>x.StartsWith("@"+i+".",StringComparison.Ordinal)).ToArray())plan.conditions.Remove(key);
                foreach(var field in copy)plan.conditions["@"+i+"."+field.Key.Substring(origin.Length)]=field.Value;
            }
            SimFocus(SimItemKey(simItem));simAuto=false;
        },"已将当前装备连同强化复制到六格，可撤销");
    }
    void SimStatType(){
        if(!SimEngine.ToggleStat(CurrentSlot.item))return;
        int next=(CurrentSlot.stat+1)%3;
        SimEdit(()=>{CurrentSlot.stat=next;SimFocus(SimItemKey(simItem));},"当前形态  ·  "+simStats[next]);
    }
    void BuildSimCenter(){
        simMiddle=G(new[]{221.0,10,-1});At(simCols,simMiddle,0,2);
        simBagView=G(new[]{36.0,-1,44,31});simBagView.Margin=M(9,3,8,6);
        At(simMiddle,B(simBagView,Side,Line,7));
        BuildSimGems();
    }
    void SizeSimCenter(){
        simMiddle.RowDefinitions[0].Height=L(simLow?149:simTight?193:217);
        simMiddle.RowDefinitions[1].Height=L(simLow?5:simSmall?7:10);
        simBagView.Margin=M(simSmall?5:9,simLow?1:3,simSmall?4:8,simLow?2:6);
        simBagView.RowDefinitions[0].Height=L(simLow?26:simSmall?31:36);
        simBagView.RowDefinitions[2].Height=L(simLow?31:simTight?36:43);
        simBagView.RowDefinitions[3].Height=L(simLow?0:simTight?25:28);
        SizeSimGems();
    }
    void RenderSimCenter(){
        simBagView.Children.Clear();
        var top=G(null,new[]{-1.0,simSmall?170:190});
        string head="物品栏   "+simulation.Used+" / "+simulation.Holes+" 孔";
        At(top,T(head,simSmall?12:14,White,true));
        var actions=Stack(true);actions.HorizontalAlignment=HorizontalAlignment.Right;
        if(SimEngine.ToggleStat(CurrentSlot.item)){
            var shape=SimBtn(simStats[CurrentSlot.stat],SimStatType,true,"切换当前装备的属性形态",11);
            shape.Margin=M(0,0,3,0);actions.Children.Add(shape);
        }
        var clone=SimBtn("复制六格",CloneSimItem,false,"用当前装备和强化覆盖全部六格，可撤销",11);
        var drop=SimBtn("卸下",()=>RemoveSimItem(simItem),false,"卸下当前格及强化，右击物品也可卸下",11);
        foreach(var b in new[]{clone,drop}){
            b.Margin=M(0,0,3,0);b.Padding=M(5,2,5,2);b.MinHeight=21;SimState(b,CurrentSlot.item!=null);actions.Children.Add(b);
        }
        At(top,actions,0,1);At(simBagView,top);
        var bag=G(new[]{-1.0,-1},new[]{-1.0,-1,-1});
        for(int i=0;i<6;i++){
            int pos=i;var item=plan.bag[i];var r=simulation.Slots[i];bool on=i==simItem;
            bool empty=item.item==null;
            var grid=G(null,new[]{simLow?23.0:simSmall?29:40,-1});
            if(empty){
                var number=T("＋",simSmall?15:19,on?Gold:Soft);number.HorizontalAlignment=HorizontalAlignment.Center;At(grid,number);
                At(grid,T("物品 "+(i+1),12,on?Gold:Soft),0,1);
            }else{
                var icon=Pic(item.item,simLow?20:simSmall?25:35,simLow?16:simSmall?21:27);icon.HorizontalAlignment=HorizontalAlignment.Left;
                At(grid,icon);
                var text=G(new[]{-1.0,simLow?5:9});text.VerticalAlignment=VerticalAlignment.Center;
                At(text,T(index[item.item].name,simSmall||simLow?11:12,on?Gold:White,true));
                var dots=G(null,Enumerable.Repeat(-1.0,item.gems.Length).ToArray());dots.Margin=M(0,simLow?1:3,0,0);
                for(int j=0;j<item.gems.Length;j++){
                    var gem=item.gems[j];var effect=r.Stones[j];
                    string ink=gem==null?"#475664":effect.Locked!=null?"#97574B":GemInk(gem.id,gem.tier);
                    var dot=B(null,ink,null,2);dot.Margin=M(0,0,2,0);At(dots,dot,0,j);
                }
                At(text,dots,1);At(grid,text,0,1);
            }
            string title="物品栏 "+(i+1)+(empty?" 空": " "+index[item.item].name);
            var slot=SimRow(title,grid,()=>PickSimItem(pos),on);
            slot.VerticalAlignment=VerticalAlignment.Stretch;slot.MinHeight=0;slot.Padding=M(simSmall?3:6,0,simSmall?3:6,0);
            slot.Margin=M(0,0,simSmall?3:5,simLow?2:5);
            if(!on&&empty){slot.Background=C(SimInset);slot.BorderBrush=C("#35414C");}
            slot.ToolTip=empty?"点击后把左侧候选装入这里":index[item.item].name+"  ·  "+r.Count+"/"+item.gems.Length+" 孔   ·   右击卸下\n"+
                String.Join("\n",item.gems.Select((z,n)=>z==null?"孔 "+(n+1)+"   空":GemCaption(z,r.Stones[n],false)));
            slot.PreviewMouseRightButtonDown+=(s,e)=>{e.Handled=true;RemoveSimItem(pos);};At(bag,slot,i/3,i%3);
        }
        At(simBagView,bag,1);
        simSockets=G();At(simBagView,simSockets,2);DrawSockets();
        if(!simLow){
            var detailRow=G(null,new[]{-1.0,71});
            var gem=CurrentSlot.gems.Length>0?CurrentSlot.gems[simHole]:null;
            string detailText=gem==null?(CurrentSlot.item==null?"选一件装备，或先搭配纪念品":"第 "+(simHole+1)+" 孔  ·  请从下方选择强化品级"):GemCaption(gem,CurrentResult.Stones[simHole],true);
            var focus=T(detailText,11.5,gem==null?Muted:CurrentResult.Stones[simHole].Locked!=null?SimWarning:GemInk(gem.id,gem.tier));
            focus.ToolTip=detailText;At(detailRow,focus);
            if(gem!=null){
                var remove=SimBtn("取下强化",()=>ClearGem(false),false,"取下选中的强化  ·  Delete",11);
                remove.Padding=M(3,2,3,2);remove.MinHeight=21;At(detailRow,remove,0,1);
            }else if(CurrentSlot.item!=null){
                var price=SimRight(N(index[CurrentSlot.item].cost)+" 金",11,Gold);price.Margin=M(0,0,4,0);At(detailRow,price,0,1);
            }
            At(simBagView,detailRow,3);
        }
        RenderSimGems();
    }
    void DrawSockets(){
        var s=CurrentSlot;
        if(s.item==null){
            var instruction=T("从左侧选择装备，为第 "+(simItem+1)+" 格开启强化孔",simSmall?11:12,Gold);
            instruction.HorizontalAlignment=HorizontalAlignment.Center;
            var card=B(instruction,SimInset,"#3B4953",5);card.Margin=M(0,1,3,1);FillGrid(simSockets,card);return;
        }
        var inner=G(null,Enumerable.Repeat(-1.0,s.gems.Length).ToArray());
        for(int j=0;j<s.gems.Length;j++){
            int n=j;var gem=s.gems[j];bool picked=simHole==j;
            var result=CurrentResult.Stones[j];
            string text="第 "+(n+1)+" 孔",label=gem==null?"空":GemCaption(gem,result,false);
            var art=Stack(true);art.HorizontalAlignment=HorizontalAlignment.Center;
            if(gem!=null){
                string id=GemArt(sim.Gems[gem.id]);
                double cellWidth=(simCols.ColumnDefinitions[2].Width.Value-23)/s.gems.Length-10;
                double iconSize=simLow?15:simSmall||cellWidth<55?17:22;
                if(id!=null){var pic=Pic(id,iconSize,iconSize);art.Children.Add(pic);}
                string textTag=GemTag(gem,s.gems.Length);
                if(result.Locked!=null)textTag="!";
                else if(gem.curse!=null)textTag="邪";
                else if(cellWidth>112&&id!=null)textTag=GemGrade(gem.id,gem.tier)+" · "+textTag;
                else if(id!=null&&cellWidth-iconSize<26)textTag=textTag.Substring(0,1);
                if(id==null||cellWidth-iconSize>=14){
                    var tag=T(textTag,simLow?10.5:11,result.Locked!=null?SimWarning:GemInk(gem.id,gem.tier),true);
                    tag.Margin=M(id==null?0:3,0);art.Children.Add(tag);
                }
            }else art.Children.Add(T((j+1).ToString(),12,picked?Gold:Soft,true));
            var fit=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=System.Windows.Controls.StretchDirection.DownOnly,Child=art,Height=simLow?21:27};
            var cell=SimRow(text+" "+label,fit,()=>PickGem(n),picked);
            cell.ToolTip=gem==null?text+" · 点击选中":text+"  ·  "+GemCaption(gem,result,true)+"\n"+GemDetail(gem,result)+"\n单击查看或替换，右击取下";
            cell.Padding=M(1,1,1,1);cell.MinHeight=0;cell.VerticalAlignment=VerticalAlignment.Stretch;cell.Margin=M(0,1,simSmall?3:5,1);
            if(gem!=null){
                cell.Background=C(result.Locked!=null?"#3B2827":gradeShades[gem.tier]);cell.BorderBrush=C(picked?"#FFF0CB":GemInk(gem.id,gem.tier));
            }else if(!picked)cell.Background=C(SimInset);
            if(picked)cell.BorderThickness=M(2,2,2,2);
            cell.PreviewMouseRightButtonDown+=(o,e)=>{e.Handled=true;simHole=n;ClearGem(false);};
            At(inner,cell,0,j);
        }
        FillGrid(simSockets,inner);
    }
}
}
