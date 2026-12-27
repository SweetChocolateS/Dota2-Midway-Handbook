using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MidwayAtlas {
public partial class Atlas {
    Grid gemPanel,gemTabs,gemOptions,gemLegend,gemSearch;
    ScrollViewer gemScroll;
    StackPanel gemList;
    TextBox gemFind;
    static readonly string[] scopeNames={"单孔","本件","全身"};
    string GemInk(string key,int grade){
        return sim.Gems[key].pool=="事件 NPC"?"#87DED2":gradeColors[grade];
    }
    string GemGrade(string key,int grade){
        var g=sim.Gems[key];if(g.pool=="事件 NPC")return "固定";
        if(g.pool=="邪异·负面")return new[]{"Ⅰ","Ⅱ","Ⅲ","Ⅳ"}[grade];
        return gradeNames[grade];
    }
    string GemSymbol(string key){
        return key==SimEngine.Stat?"属":key==SimEngine.Active?"技":key==SimEngine.Charge?"充":key==SimEngine.Support?"增":"事";
    }
    string GemTag(SimStone stone,int cells){
        string id=stone.id;
        if(id==SimEngine.Stat)return "属性";
        if(id==SimEngine.Active)return "主动";
        if(id==SimEngine.Charge)return "充能";
        if(id==SimEngine.Support||id==SimEngine.Acorn)return "增幅";
        var a=sim.Gems[id];string first=a.rows[0].label;
        if(first.Contains("冷却")||first.Contains("恢复时间"))return "冷却";
        if(first.Contains("技能等级"))return "等级";
        if(first.Contains("伤害")&&first.Length>4)return "伤害";
        if(first.Contains("持续时间"))return "时长";
        if(first.Contains("范围"))return "范围";
        if(first.Contains("攻击速度"))return "攻速";
        if(first.Contains("充能"))return "充能";
        if(first.Contains("距离"))return "距离";
        int max=cells<=3?4:2;
        return first.Substring(0,Math.Min(max,first.Length));
    }
    string GemArt(Augment g){
        if(sim.Owners[g.id]=="_special")return null;
        return g.skills.FirstOrDefault();
    }
    string GemOwner(Augment g){
        string key=sim.Owners[g.id];
        if(key=="_special")return g.pool;
        if(sim.Relics.ContainsKey(key))return sim.Relics[key].name;
        return String.Join(" / ",g.skills.Where(k=>sim.Skills.ContainsKey(k)).Select(k=>sim.Skills[k].name));
    }
    string GemCaption(SimStone stone,SimGemResult m,bool details){
        var g=sim.Gems[stone.id];
        string name=GemOwner(g);
        if(g.pool=="通用装备"||g.pool=="事件 NPC")name="";
        else name+=" · ";
        string text=GemGrade(stone.id,stone.tier)+"  "+name+g.rows[0].label;
        if(details&&m!=null){
            if(m.Locked!=null)return "已停用  ·  "+m.Locked;
            text+=" "+SimEngine.Signed(m.Values[0])+SimEngine.TierUnit(g.rows[0]);
            if(m.Boost>0)text+="  ·  增幅 "+SimEngine.F(m.Boost)+"%";
            if(stone.curse!=null)text+="  ·  邪异 "+GemGrade(stone.curse,stone.curseTier);
        }return text;
    }
    string GemDetail(SimStone stone,SimGemResult result){
        var g=sim.Gems[stone.id];var list=new List<string>();
        for(int i=0;i<g.rows.Length;i++){
            string v=TierValue(g.rows[i],stone.tier);
            if(v=="—")continue;
            list.Add(g.rows[i].label+"   "+v+(result.Boost>0?" → "+SimEngine.Signed(result.Values[i])+SimEngine.TierUnit(g.rows[i]):""));
        }
        if(stone.curse!=null){
            var curse=sim.Gems[stone.curse];list.Add("邪异 "+GemGrade(stone.curse,stone.curseTier)+"  "+curse.rows[0].label+" "+TierValue(curse.rows[0],stone.curseTier));
        }return String.Join("\n",list);
    }
    void BuildSimGems(){
        gemPanel=G(new[]{39.0,35,27,-1});gemPanel.Margin=M(9,3,7,5);At(simMiddle,B(gemPanel,Side,Line,7),2);
        gemTabs=G();At(gemPanel,gemTabs);gemOptions=G(null,new[]{-1.0,117,65});At(gemPanel,gemOptions,1);
        gemSearch=G();At(gemOptions,gemSearch);At(gemSearch,SimSearch("搜索强化",out gemFind,()=>{if(!simIgnore){RenderGemList();gemScroll.ScrollToTop();}}));
        gemLegend=G();At(gemPanel,gemLegend,2);
        gemScroll=SimScroll(out gemList,"五档强化数值");At(gemPanel,gemScroll,3);
    }
    void SizeSimGems(){
        gemPanel.RowDefinitions[0].Height=L(simLow?30:37);
        gemPanel.RowDefinitions[1].Height=L(simLow?(simCompactSearch?33:0):35);
        gemPanel.RowDefinitions[2].Height=L(simLow?22:27);
        gemOptions.Visibility=simLow&&!simCompactSearch?Visibility.Collapsed:Visibility.Visible;
        gemOptions.ColumnDefinitions[1].Width=L(simTight?84:simSmall?100:122);
        gemOptions.ColumnDefinitions[2].Width=L(simSmall?57:70);
        gemPanel.Margin=M(simSmall?5:9,simLow?1:3,simSmall?4:7,5);
    }
    void RevealGemSearch(){
        if(!simLow)return;
        simCompactSearch=true;SizeSimGems();RenderSimGems();
    }
    void ToggleGemSearch(){
        simCompactSearch=!simCompactSearch;
        if(!simCompactSearch){simSkill="";simIgnore=true;gemFind.Clear();simIgnore=false;}
        SizeSimGems();RenderSimGems();if(simCompactSearch)gemFind.Focus();
    }
    void SetSimTab(int n){
        simGemTab=n;simSkill="";simIgnore=true;gemFind.Clear();simIgnore=false;
        RenderSimGems();gemScroll.ScrollToTop();
    }
    int GemTab(Augment a){
        string who=sim.Owners[a.id];
        return who=="_special"?a.pool=="通用装备"?1:3:who.StartsWith(SimEngine.Relic)?2:0;
    }
    void RenderSimGems(){
        var strip=G(null,new[]{-1.0,simSmall?6:14,simTight?119:simSmall?137:159});
        var types=G(null,new[]{-1.0,-1,-1.38,-1});
        for(int i=0;i<4;i++){
            int t=i;string name=simGemNames[i];
            var tab=SimBtn(name,()=>SetSimTab(t),simGemTab==i,name+"强化",simTight?11:12);
            if(!simSmall)tab.Content=name+"强化";
            tab.Padding=M(0,3,0,3);tab.Margin=M(0,0,i==3?0:3,0);At(types,tab,0,i);
        }
        At(strip,types);var modes=SimTabs(scopeNames,simScope,i=>{
            simScope=i;RenderSimGems();
            SimNotice(i==0?"点击一个品级数值打入当前孔":i==1?"下一次选择将填满当前装备，随后回到单孔":"下一次选择将覆盖已装备的全部孔，随后回到单孔");
        },simTight?11:12);
        modes.ToolTip="单孔更换选中孔，本件或全身可用同一种强化覆盖全部孔。邪异可独占空孔或附在已有强化上";
        At(strip,modes,0,2);FillGrid(gemTabs,strip);
        foreach(var b in gemOptions.Children.OfType<Button>().ToArray())gemOptions.Children.Remove(b);
        string filter=simSkill==""?(simGemTab==0?"全部技能":simGemTab==2?"已选纪念品":simGemTab==1?"装备说明":"事件 / 邪异"):
            sim.Skills.ContainsKey(simSkill)?sim.Skills[simSkill].name:sim.Relics.ContainsKey(simSkill)?sim.Relics[simSkill].name:simSkill;
        var choose=SimBtn(filter,PickGemFilter,simSkill!="",filter,simSmall?11:12);
        choose.Content=T(filter+(simGemTab==1?"":" ▾"),simSmall?11:12,simSkill==""?Muted:Gold);
        choose.Padding=M(2,3,2,3);choose.Margin=M(5,0,1,0);At(gemOptions,choose,0,1);
        bool hasCurse=simGemTab==3&&CurrentSlot.gems.Any(z=>z!=null&&(z.curse!=null||sim.Gems[z.id].pool=="邪异·负面"));
        var erase=SimBtn(hasCurse?"去邪异":"清强化",()=>ClearGem(true),false,"只清除当前装备的"+(hasCurse?"邪异效果":"所有强化")+"，可撤销",11);
        erase.Padding=M(2,3,2,3);erase.Margin=M(4,0,1,0);At(gemOptions,erase,0,2);
        var legend=GemColumns();legend.Margin=M(3,0,10,0);
        if(simLow){
            var btn=SimBtn(simCompactSearch?"收起筛选 ▴":"搜索 / 筛选 ▾",ToggleGemSearch,false,"展开搜索、筛选和清除强化",10.5);
            btn.MinHeight=18;btn.Padding=M();btn.Foreground=C(simCompactSearch?Gold:Muted);SimQuiet(btn);At(legend,btn);
        }else At(legend,T(simGemTab==3?"特殊效果":simScope==0?"点击数值镶嵌":simScope==1?"填满本件":"填满全身",simTight?10:11,simScope==0?Soft:Gold));
        for(int i=0;i<5;i++){
            var text=T(simGemTab==3?new[]{"Ⅰ","Ⅱ","Ⅲ","Ⅳ","固定"}[i]:gradeNames[i],simSmall?11:12,simGemTab==3&&i==4?SimMint:gradeColors[i],true);
            text.HorizontalAlignment=HorizontalAlignment.Center;At(legend,text,0,i+1);
        }
        FillGrid(gemLegend,legend);RenderGemList();
    }
    Grid GemColumns(){return G(null,new[]{simTight?-2.25:simSmall?-2.36:-2.7,-1,-1,-1,-1,-1});}
    IEnumerable<Augment> SimChoices(){
        if(simGemTab==0)return db.augmentPools[plan.hero].augments;
        if(simGemTab==2){
            var ids=plan.relics.ToList();ids.Reverse();
            return ids.SelectMany(k=>db.souvenirAugments[k]);
        }
        return db.augmentPools["_special"].augments.Where(a=>simGemTab==1?a.pool=="通用装备":a.pool!="通用装备");
    }
    void GemEmpty(string reason,string action,Action choose){
        var text=Wrap(reason,12,Muted);text.Margin=M(5,10,6,9);gemList.Children.Add(text);
        if(choose!=null){var b=SimBtn(action,choose,true);b.HorizontalAlignment=HorizontalAlignment.Left;b.Margin=M(5,0);gemList.Children.Add(b);}
    }
    void RenderGemList(){
        gemList.Children.Clear();string q=gemFind.Text.Trim();
        if(simGemTab==2&&plan.relics.Count==0){
            GemEmpty("先在左侧选中纪念品，这里会出现它对应的强化。","选择纪念品",()=>ChangeSimPool(2));return;
        }
        if(simGemTab==3&&simSkill=="")GemEmpty("邪异可独占空孔，也可附在已有强化上。事件强化使用固定值。",null,null);
        var options=SimChoices().Where(a=>(simSkill==""||a.skills.Contains(simSkill)||a.pool==simSkill)
            &&(q==""||Has(GemOwner(a),q)||Has(a.pool,q)||a.rows.Any(r=>Has(r.label,q)))).ToArray();
        if(options.Length==0){GemEmpty("当前筛选没有可用强化。","清空筛选",()=>SetSimTab(simGemTab));return;}
        string last=null;
        foreach(var a in options){
            string owner=GemOwner(a),gate=sim.Gate(plan,a.id);
            string id=GemArt(a);
            if(owner!=last){
                var section=G(null,new[]{id==null?0.0:simLow?24:29,-1,simLow?0:95});
                if(id!=null){
                    var pic=Pic(id,simLow?19:23,simLow?19:23);pic.HorizontalAlignment=HorizontalAlignment.Left;At(section,pic);
                }
                var head=T(owner,simSmall?11.5:12.5,a.pool=="邪异·负面"?SimWarning:SimMint,true);
                head.ToolTip=owner;At(section,head,0,1);
                string chip=gate??(a.pool=="通用装备"?"仅本件":a.pool=="邪异·负面"?"独立或附加":a.pool=="事件 NPC"?"固定品级":"");
                if(chip==""&&id!=null&&simulation.Powers.ContainsKey(id)){
                    var block=simulation.Powers[id];if(block.Rank>0)chip="等级 "+(block.Rank+block.Bonus);
                }
                At(section,SimRight(chip,11,gate==null?Soft:Gold),0,2);
                if(id!=null){
                    var b=SimRow("查看 "+owner,section,()=>{SimFocus(id);RenderSimReport(true);},false,"查看"+owner+"的全部模拟数值");
                    SimQuiet(b);b.Padding=M(2,1,5,1);b.Margin=M(0,simLow?0:3,3,2);b.MinHeight=20;gemList.Children.Add(b);
                }else{section.Margin=M(4,5,7,5);gemList.Children.Add(section);}
                last=owner;
            }
            gemList.Children.Add(GemRow(a,gate));
        }
    }
    Border GemRow(Augment a,string gate){
        bool special=a.pool=="事件 NPC",curse=a.pool=="邪异·负面";
        var g=GemColumns();var labels=Stack();labels.VerticalAlignment=VerticalAlignment.Center;
        if((a.pool=="神杖"||a.pool=="魔晶"||a.pool=="增幅")&&gate!=null)labels.Children.Add(T("需"+a.pool,10,Gold));
        foreach(var row in a.rows){
            var t=Wrap(row.label,simTight?10.5:simSmall?11:12,gate==null?White:Muted);
            t.LineHeight=simTight?14:simSmall?15.5:17;t.Margin=M(0,0,2,0);labels.Children.Add(t);
        }
        labels.Margin=M(4,3,0,3);At(g,labels);
        var picked=CurrentSlot.gems.Length==0?null:CurrentSlot.gems[simHole];
        for(int i=0;i<5;i++){
            int slot=i,tier=special?0:i;
            if((special&&i!=4)||!SimEngine.Available(a,tier)){
                var dash=T("—",10,"#495866");dash.HorizontalAlignment=HorizontalAlignment.Center;At(g,dash,0,i+1);continue;
            }
            var values=Stack();var grade=GemGrade(a.id,tier);
            string color=GemInk(a.id,tier);
            bool on=picked!=null&&((picked.id==a.id&&picked.tier==tier)||(curse&&picked.curse==a.id&&picked.curseTier==tier));
            foreach(var row in a.rows){
                string s=TierValue(row,tier);double font=simTight?10:simSmall?11:12;
                var t=T(s,font,s=="—"?Soft:color,on);
                t.TextTrimming=TextTrimming.None;t.TextAlignment=TextAlignment.Center;
                var vb=new Viewbox{Stretch=System.Windows.Media.Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=t,Height=simTight?14:simSmall?15.5:17};
                values.Children.Add(vb);
            }
            string title=GemOwner(a)+" "+a.rows[0].label+" "+grade;
            var b=SimBtn(title,()=>PlaceGem(a,tier),false);
            b.Content=values;b.VerticalAlignment=VerticalAlignment.Stretch;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.MinHeight=simLow?22:27;b.Padding=M(1,2,1,2);b.Margin=M(1,2,1,2);
            b.Background=C(special?SimAdded:gradeShades[tier]);b.BorderBrush=C(on?color:special?SimAdded:gradeShades[tier]);
            b.Opacity=gate!=null?.6:1;
            string info=grade+"  ·  "+GemOwner(a)+"\n"+String.Join("\n",a.rows.Select(r=>r.label+"   "+TierValue(r,tier)));
            if(!String.IsNullOrEmpty(a.note))info+="\n"+a.note;
            if(gate!=null)info+="\n"+gate+"后生效，点击可开启";
            if(curse)info+="\n空孔单独镶嵌，有强化时附加。单孔再次点同档可移除";
            if(a.id==SimEngine.Support||a.id==SimEngine.Acorn)info+="\n只放大同一件装备的适用强化，多个增幅相加";
            if(a.id==SimEngine.Charge)info+="\n额外充能独立相加，不受强化增幅影响";
            var previewText=Wrap(info,12,White);previewText.MaxWidth=365;
            b.ToolTip=previewText;SimTip(b);
            b.ToolTipOpening+=(sender,ev)=>{previewText.Text=info+"\n\n"+GemPreview(a,tier);};
            At(g,b,0,slot+1);
        }
        var border=B(g,"#202B34",null,4,M(1,0,2,0));border.Margin=M(0,0,3,3);return border;
    }
    void PickGem(int n){
        simHole=n;simAuto=false;var z=CurrentSlot.gems[n];
        if(z==null){simMessage="已选择第 "+(n+1)+" 孔";RenderSimCenter();SimNotice(simMessage);return;}
        var a=sim.Gems[z.id];int tab=GemTab(a);
        bool changed=tab!=simGemTab;
        simGemTab=tab;simSkill="";simIgnore=true;gemFind.Clear();simIgnore=false;
        SimFocus(GemArt(a)??(tab==3?"extra":SimItemKey(simItem)),false);
        simMessage=GemCaption(z,CurrentResult.Stones[n],true)+"  ·  可改品级或换其他强化";
        PaintSimulation(true);
        if(changed)gemScroll.ScrollToTop();
    }
    sealed class SimPlacement {
        public SimPlan Next;
        public string Error,Message,Destination;
        public int Item,Scope,Count;
    }
    SimPlacement ProposeGem(Augment a,int tier){
        if(!SimEngine.Available(a,tier))return new SimPlacement{Error="这一档没有可用值"};
        string gate=sim.Gate(plan,a.id);
        bool curse=a.pool=="邪异·负面";
        int scope=simScope,first=-1,count=0,removed=0;
        var pending=plan.Clone();
        if(gate!=null){
            if(a.pool=="神杖")pending.scepter=true;
            else if(a.pool=="魔晶")pending.shard=true;
            else return new SimPlacement{Error=gate};
        }
        for(int i=0;i<6;i++){
            var s=pending.bag[i];
            if((scope!=2&&i!=simItem)||s.item==null)continue;
            // A socket can hold a gem even if this particular item lacks the corresponding
            // active or stat. Keep it in place so changing equipment can activate it.
            for(int j=0;j<s.gems.Length;j++){
                if(scope==0&&j!=simHole)continue;
                var g=s.gems[j];
                if(curse){
                    if(g==null||sim.Gems[g.id].pool=="邪异·负面"){
                        if(scope==0&&g!=null&&g.id==a.id&&g.tier==tier){s.gems[j]=null;removed++;}
                        else s.gems[j]=new SimStone{id=a.id,tier=tier};
                    }else if(scope==0&&g.curse==a.id&&g.curseTier==tier){
                        g.curse=null;g.curseTier=0;removed++;
                    }else {g.curse=a.id;g.curseTier=tier;}
                }else{
                    s.gems[j]=new SimStone{id=a.id,tier=tier,curse=g==null?null:g.curse,curseTier=g==null?0:g.curseTier};
                }
                if(first<0)first=i;count++;
            }
        }
        if(count==0){
            string issue=CurrentSlot.item==null?"请先从左侧选择装备":sim.Blocked(pending,pending.bag[simItem],a.id);
            return new SimPlacement{Error=issue??"没有适用的强化孔"};
        }
        int used=scope==2&&pending.bag[simItem].item==null?first:simItem;
        string destination=GemArt(a)??(a.pool=="事件 NPC"||curse?"extra":SimItemKey(used));
        string msg=(gate!=null?"已开启"+a.pool+"  ·  ":"")+(removed>0?"已移除邪异效果":GemGrade(a.id,tier)+"  "+a.rows[0].label+"  ·  已应用 "+count+" 孔");
        return new SimPlacement{Next=pending,Item=used,Scope=scope,Message=msg,Count=count,Destination=destination};
    }
    static IEnumerable<SimBlock> PreviewBlocks(SimResult result){
        return result.Skills.Concat(result.Relics).Concat(result.Slots.Where(q=>q.Item!=null).Select(q=>q.Item)).Concat(result.Summary);
    }
    string GemPreview(Augment a,int tier){
        SimPlacement draft=ProposeGem(a,tier);
        if(draft.Error!=null)return draft.Error;
        var after=sim.Calculate(draft.Next);
        var left=PreviewBlocks(simulation).ToDictionary(b=>BlockKey(b));
        var right=PreviewBlocks(after).ToDictionary(b=>BlockKey(b));
        var lines=new List<string>();
        foreach(string key in right.Keys.Union(left.Keys).OrderBy(k=>k==draft.Destination?0:k.StartsWith("@")?2:1)){
            SimBlock prev,next;
            left.TryGetValue(key,out prev);right.TryGetValue(key,out next);
            var title=(next??prev).Title;
            if(key.StartsWith("@"))title="第 "+((next??prev).Index+1)+" 格";
            var old=prev==null?new List<SimNumber>():prev.Lines;
            var current=next==null?new List<SimNumber>():next.Lines;
            foreach(var field in current.Select(x=>x.Key).Union(old.Select(x=>x.Key))){
                var x=old.FirstOrDefault(z=>z.Key==field);var y=current.FirstOrDefault(z=>z.Key==field);
                if(x!=null&&y!=null&&Math.Abs(x.Value-y.Value)<=Math.Max(Math.Abs(x.Value),Math.Abs(y.Value))*1e-10)continue;
                string l=x==null?"—":PrintSimValue(x,true),r=y==null?"—":PrintSimValue(y,true);
                if(l==r)continue;
                lines.Add(title+" · "+(y??x).Name+"   "+l+" → "+r);
            }
        }
        string scope=draft.Scope==0?"第 "+(draft.Item+1)+" 格 · 第 "+(simHole+1)+" 孔":scopeNames[draft.Scope]+" · "+draft.Count+" 孔";
        string head="装入预览   /   "+scope;
        int paused=after.Slots.Where(x=>x!=null).Sum(x=>x.Stones.Count(stone=>stone!=null&&stone.Id==a.id&&stone.Locked!=null));
        if(paused>0)head+="\n此强化有 "+paused+" 孔缺少对应效果，保留在孔内";
        if(lines.Count==0)return head+"\n"+(a.id==SimEngine.Acorn||a.id==SimEngine.Support?"没有可放大的同件强化，当前数值不变":"当前面板数值不变");
        return head+"\n"+String.Join("\n",lines.Take(7))+(lines.Count>7?"\n另有 "+(lines.Count-7)+" 项变化":"");
    }
    void PlaceGem(Augment a,int tier){
        var choice=ProposeGem(a,tier);
        if(choice.Error!=null){SimNotice(choice.Error);return;}
        SimEdit(()=>{
            plan=choice.Next;simScope=0;simAuto=false;simItem=choice.Item;SimFocus(choice.Destination,false);
            if(choice.Scope==0&&a.pool!="邪异·负面"){
                int before=simHole;var sockets=CurrentSlot.gems;
                for(int step=1;step<sockets.Length;step++){
                    int next=(before+step)%sockets.Length;
                    if(sockets[next]==null){simHole=next;break;}
                }
            }
        },choice.Message);
    }
    void ClearGem(bool all){
        bool removeCurse=all&&simGemTab==3&&CurrentSlot.gems.Any(z=>z!=null&&(z.curse!=null||sim.Gems[z.id].pool=="邪异·负面"));
        if(CurrentSlot.item==null||CurrentSlot.gems.All(x=>x==null)||!all&&CurrentSlot.gems[simHole]==null){SimNotice("所选位置没有强化");return;}
        SimEdit(()=>{
            for(int j=0;j<CurrentSlot.gems.Length;j++){
                var gem=CurrentSlot.gems[j];if(gem==null)continue;
                if(removeCurse&&sim.Gems[gem.id].pool!="邪异·负面"){gem.curse=null;gem.curseTier=0;}else if(all||j==simHole)CurrentSlot.gems[j]=null;
            }
            if(all)simHole=0;
        },removeCurse?"已清除本件的邪异效果":all?"已清空本件强化":"已取下当前孔的强化");
    }
}
}
