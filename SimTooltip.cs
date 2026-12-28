using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MidwayAtlas {
public partial class Atlas {
    const string TipBlue="#8CA5BD",TipLight="#CDDAE8",TipBack="#101820",TipLine="#303C45",TipValue="#F5F7FB";
    SimResult tipSource;
    readonly Dictionary<string,SimBlock[]> tipRanks=new Dictionary<string,SimBlock[]>();
    static readonly Regex tipToken=new Regex(@"%([a-zA-Z0-9_]+)%",RegexOptions.Compiled);
    SimBlock[] TipRanks(SimBlock block){
        if(tipSource!=simulation){tipRanks.Clear();tipSource=simulation;}
        if(block.Group!=1||block.Cap<2)return new[]{block};
        SimBlock[] data;
        if(tipRanks.TryGetValue(block.Id,out data))return data;
        var copy=plan.Clone();var id=sim.RankKey(block.Id);
        data=new SimBlock[block.Cap];
        for(int i=1;i<=data.Length;i++){
            copy.ranks[id]=i;
            data[i-1]=i==block.Rank?block:sim.Calculate(copy).Powers[block.Id];
        }
        tipRanks[block.Id]=data;return data;
    }
    static string TipValueOf(SimHudTip meta,SimBlock block,string token){
        string key=token.ToLowerInvariant();
        var n=block.Get("final_"+key)??block.Get(key);
        if(n!=null)return SimEngine.F(n.Value);
        double[] extra;
        if(meta.extra!=null&&meta.extra.TryGetValue(key,out extra)&&extra.Length>0)
            return SimEngine.F(extra[SimEngine.Clamp(block.Rank+block.Bonus-1,0,extra.Length-1)]);
        return "";
    }
    static TextBlock TipParagraph(SimHudTip meta,SimBlock block,string desc,double size=12){
        var line=Wrap("",size,TipLight);line.LineHeight=size*1.48;
        int offset=0;
        foreach(Match m in tipToken.Matches(desc)){
            string value=TipValueOf(meta,block,m.Groups[1].Value);
            bool pct=desc.Length>=m.Index+m.Length+2&&desc.Substring(m.Index+m.Length,2)=="%%";
            AddInline(line,desc.Substring(offset,m.Index-offset).Replace("%%","%"),TipLight);
            if(value!="")AddInline(line,value+(pct?"%":""),TipValue,true);
            offset=m.Index+m.Length+(pct?2:0);
        }
        AddInline(line,desc.Substring(offset).Replace("%%","%"),TipLight);
        return line;
    }
    static TextBlock TipPair(string key,string value,string ink=TipBlue){
        var line=Wrap("",12,TipBlue);line.LineHeight=16.5;
        AddInline(line,key+"  ",TipBlue);AddInline(line,value,ink,true);return line;
    }
    static void Separator(StackPanel stack){
        var hr=B(null,TipLine);hr.Height=1;hr.Margin=M(0,7,0,7);stack.Children.Add(hr);
    }
    string TipLabel(SimHudTip tip,SimNumber n){
        string v;if(tip.labels!=null&&tip.labels.TryGetValue(n.Key,out v))return v;
        switch(n.Key){
            case "abilitycharges":return "最大能量点数";
            case "abilitychargerestoretime":return "基础充能时间";
        }
        return n.Name;
    }
    static string ResourceKey(SimBlock b,string key){
        if(key=="abilitymanacost"){
            if(b.Get("health_cost")!=null)return "health_cost";
            if(b.Get("final_mana")!=null)return "final_mana";
        }
        return b.Get("final_"+key)!=null?"final_"+key:key;
    }
    FrameworkElement ResourceIcon(string key){
        if(key=="abilitycooldown"||key=="abilitychargerestoretime")return HudImage("cooldown",14,14);
        var marker=B(null,null,"#080A10",2);marker.Height=marker.Width=14;
        marker.Background=key=="abilitymanacost"?Blend("#16C8EA","#03709D"):key=="health_cost"?Blend("#ED8661","#A8251A"):Blend("#92D348","#386B19");
        if(key=="abilitycastrange"){
            var side=B(null,"#171D23",null,5);side.Margin=M(0,0,5,0);marker.Child=side;
        }
        return marker;
    }
    static string ResourceText(string key,double value){
        if(key=="abilitycastrange"&&value>=99999)return "全图";
        if(value>0&&value<.05)return SimEngine.F(value);
        return HudNumber(value,key=="abilitycooldown"?1:2);
    }
    FrameworkElement TipResource(string key,double value){
        var box=Stack(true);box.VerticalAlignment=VerticalAlignment.Center;
        box.Children.Add(ResourceIcon(key));
        var label=T(ResourceText(key,value),12,TipLight,true);
        label.Margin=M(4,0,0,0);box.Children.Add(label);box.Margin=M(8,0,0,0);return box;
    }
    void RankResourceStrip(StackPanel body,SimBlock b,SimBlock[] ranks){
        var row=new WrapPanel{Margin=M(0,3,0,0)};
        string time=b.Value("abilitychargerestoretime")>0?"abilitychargerestoretime":"abilitycooldown";
        foreach(string baseKey in new[]{time,"abilitymanacost","abilitycastrange"}){
            string key=ResourceKey(b,baseKey),display=key=="health_cost"?key:baseKey;
            var vals=ranks.Select(r=>r.Value(ResourceKey(r,baseKey),r.Value(baseKey))).ToArray();
            if(vals.All(v=>v<=0))continue;
            var group=Stack(true);group.Margin=M(0,1,11,1);
            group.Children.Add(ResourceIcon(display));
            var text=Wrap("",11.5,TipBlue);text.MaxWidth=253;text.LineHeight=16;text.Margin=M(4,0,0,0);
            bool same=vals.Distinct().Count()==1;
            for(int i=0;i<(same?1:vals.Length);i++){
                bool on=same||i==b.Rank-1;
                if(i!=0)AddInline(text," / ","#67717E");
                AddInline(text,ResourceText(display,vals[i]),on?TipValue:"#798895",on);
            }
            group.Children.Add(text);row.Children.Add(group);
            var stat=b.Get(key)??b.Get(baseKey);if(stat!=null)group.ToolTip=stat.Name+"  "+PrintSimValue(stat,true);
        }
        if(row.Children.Count>0)body.Children.Add(row);
    }
    StackPanel TipCosts(SimBlock b,bool inline){
        var group=Stack(true);var cols=inline?new[]{"abilitycastrange","abilitymanacost","abilitycooldown"}:new[]{"abilitymanacost","abilitycooldown"};
        foreach(string baseKey in cols){
            string key=ResourceKey(b,baseKey);double v=b.Value(key);
            if(v>0)group.Children.Add(TipResource(key=="health_cost"?key:baseKey,v));
        }
        return group;
    }
    void TipFacts(StackPanel body,SimBlock b,SimHudTip tip,bool item){
        var head=G(null,new[]{-1.0,126});var facts=Stack();
        if(tip.kind!=null)facts.Children.Add(TipPair("技能",tip.kind));
        if(tip.damage!=null)facts.Children.Add(TipPair("伤害类型",tip.damage,tip.damage=="魔法"?"#4EACF2":tip.damage=="物理"?"#F68B6A":"#FFDFA0"));
        if(tip.pierce!=null)facts.Children.Add(TipPair("无视减益免疫",tip.pierce));
        if(tip.dispel!=null)facts.Children.Add(TipPair("能否驱散",tip.dispel));
        At(head,facts);
        if(!item){
            var costs=Stack();costs.HorizontalAlignment=HorizontalAlignment.Right;costs.VerticalAlignment=VerticalAlignment.Top;
            costs.Children.Add(TipCosts(b,false));var dist=b.Value(ResourceKey(b,"abilitycastrange"));
            if(dist>0){var box=TipResource("abilitycastrange",dist);box.HorizontalAlignment=HorizontalAlignment.Right;costs.Children.Add(box);}
            var fit=HudFit(costs);fit.HorizontalAlignment=HorizontalAlignment.Right;fit.VerticalAlignment=VerticalAlignment.Top;At(head,fit,0,1);
        }else Grid.SetColumnSpan(facts,2);
        if(facts.Children.Count>0||!item){body.Children.Add(head);Separator(body);}
    }
    void TipLevelRow(StackPanel body,SimBlock b,SimHudTip meta,SimNumber n,SimBlock[] ranks){
        var t=Wrap("",12,TipBlue);t.LineHeight=17;
        string key=ResourceKey(b,n.Key);
        var values=ranks.Select(a=>a.Value(key,a.Value(n.Key))).ToArray();
        AddInline(t,TipLabel(meta,n)+"   ",TipBlue);
        bool showRanks=values.Distinct().Count()>1;
        string unit=n.Unit=="%"?"%":"";
        for(int i=0;i<(showRanks?values.Length:1);i++){
            bool active=!showRanks||i==b.Rank-1;
            if(i!=0)AddInline(t," / ","#6A7988");
            AddInline(t,SimEngine.F(values[i])+unit,active?TipValue:"#6E7D8D",active);
        }
        t.ToolTip=n.Name+"  "+PrintSimValue(n,true)+"\n"+n.Details;body.Children.Add(t);
    }
    void TipSources(StackPanel body,SimBlock power){
        var contributors=new List<string>();var totals=new BonusGroup();
        for(int p=0;p<6;p++){
            var item=plan.bag[p];if(item.item==null)continue;bool found=false;
            foreach(var fx in simulation.Slots[p].Stones){
                if(fx==null||fx.Locked!=null)continue;
                var a=sim.Gems[fx.Id];if(!a.skills.Contains(power.Id))continue;
                found=true;totals.Add(a,fx.Values);
            }
            if(found)contributors.Add(item.item);
        }
        if(contributors.Count==0)return;
        var row=G(null,new[]{contributors.Count>3?63.0:34,-1});var icons=new WrapPanel();
        foreach(string key in contributors){
            var image=HudImage(key,27,20,Stretch.UniformToFill);image.Margin=M(0,0,2,2);icons.Children.Add(image);
        }
        At(row,icons);var fields=Stack();
        foreach(var pair in totals.Values)fields.Children.Add(TipPair(pair.Key.Split('|')[0],SimEngine.Signed(pair.Value)+totals.Units[pair.Key],White));
        At(row,fields,0,1);
        var frame=B(row,null,"#030507",0,M(5,5,6,3));frame.Background=Blend("#303941","#1C2228",158);frame.Margin=M(0,6,0,7);
        body.Children.Add(frame);
    }
    void PowerBody(StackPanel body,SimBlock b,SimHudTip tip,bool detailed){
        var ranks=TipRanks(b);
        var text=TipParagraph(tip,b,tip.body??b.Note??"");
        body.Children.Add(text);
        foreach(bool wand in new[]{true,false}){
            string add=tip.UpgradeText(plan,wand);
            if(String.IsNullOrWhiteSpace(add))continue;
            var extra=TipParagraph(tip,b,(wand?"神杖  ·  ":"魔晶  ·  ")+add,11.5);
            extra.Margin=M(0,4,0,0);body.Children.Add(extra);
        }
        foreach(string key in new[]{"abilitycharges","abilitychargerestoretime"}){
            var line=b.Get(key);if(line!=null)TipLevelRow(body,b,tip,line,ranks);
        }
        TipSources(body,b);
        var fields=b.Lines.Where(n=>n.Key!="abilitycharges"&&n.Key!="abilitychargerestoretime"&&!n.Key.StartsWith("final_")&&n.Key!="health_cost").ToList();
        var show=fields.Where(n=>n.Modified||n.Source||tip.labels!=null&&tip.labels.ContainsKey(n.Key)||n.Key=="additional_levels"||b.Group==2).ToList();
        if(detailed||show.Count==0)show=fields;
        else show=show.Where(n=>(!n.Derived||n.Modified&&n.Source||b.Group==2)
            &&n.Key!="abilitycooldown"&&n.Key!="abilitymanacost"&&n.Key!="abilitycastrange").Take(12).ToList();
        if(show.Count>0){var space=B(null);space.Height=5;body.Children.Add(space);}
        foreach(var n in show)TipLevelRow(body,b,tip,n,ranks);
        if(b.Group==1)RankResourceStrip(body,b,ranks);
    }
    void TipItemBody(StackPanel body,SimBlock b,SimHudTip tip,bool detailed){
        var item=index[b.Id];var gear=sim.Data.gear[b.Id];
        foreach(string stat in item.stats??new string[0]){
            var line=Wrap("",12.5,TipBlue);line.LineHeight=18;
            var hit=b.Lines.Where(x=>!String.IsNullOrEmpty(x.Name)&&stat.Contains(x.Name)).OrderByDescending(x=>x.Name.Length).FirstOrDefault();
            var parts=Regex.Match(stat,@"^(\+?[−\-]?[0-9.]+[%％]?)\s*(.+)$");
            if(parts.Success){
                string val=parts.Groups[1].Value;
                if(hit!=null&&hit.Modified)val=SimEngine.Signed(hit.Value)+hit.Unit;
                AddInline(line,val+"  ",hit!=null&&hit.Modified?SimMint:TipValue,true);AddInline(line,parts.Groups[2].Value,TipBlue);
            }else AddInline(line,stat,TipLight);
            body.Children.Add(line);
        }
        var paths=db.items.Where(i=>i.routes!=null&&i.routes.Any(r=>r.ingredients.Any(part=>part.id==item.id))).ToList();
        if(paths.Count>0){
            var routes=new WrapPanel{Margin=M(0,7,0,3)};routes.Children.Add(T("可合成   ",12,TipBlue));
            foreach(var it in paths){
                var icon=B(HudImage(it.id,28,21,Stretch.UniformToFill),null,"#06080C");icon.ToolTip=it.name;icon.Margin=M(0,0,3,2);
                routes.Children.Add(icon);
            }
            body.Children.Add(routes);
        }
        var bodyText=tip.body??item.intro??"";bool hasHeading=bodyText.Contains("【");
        if(!hasHeading&&bodyText!="")bodyText="【"+(gear.use?"主动":"被动")+"】\n"+bodyText;
        foreach(string part in Regex.Split(bodyText,@"(【[^】]+】)")){
            string clean=part.Trim();if(clean=="")continue;
            if(clean.StartsWith("【")&&clean.EndsWith("】")){
                string caption=clean.Trim('【','】');bool active=caption.StartsWith("主动")||caption.StartsWith("使用")||caption.StartsWith("切换");
                var title=G(null,new[]{-1.0,active?-1.08:0});
                var label=HudFit(HudText(caption,12.5,active?"#D6C6FF":"#B4DAF4",false));label.HorizontalAlignment=HorizontalAlignment.Left;At(title,label);
                if(active){var costs=HudFit(TipCosts(b,true));costs.HorizontalAlignment=HorizontalAlignment.Right;At(title,costs,0,1);}
                var band=B(title,null,null,0,M(5,2,5,2));band.Background=Blend(active?"#403778":"#244467","#17202C",0);band.Margin=M(0,7,0,3);body.Children.Add(band);
            }else body.Children.Add(TipParagraph(tip,b,clean));
        }
        if(detailed){
            var changes=b.Lines.Where(n=>n.Modified||n.Source||n.Derived||n.Key=="abilitycharges").ToList();
            if(changes.Count>0)Separator(body);
            foreach(var n in changes)body.Children.Add(TipPair(n.Name,PrintSimValue(n,true),n.Modified?SimMint:White));
        }
    }
    Border TipPanel(SimBlock block,bool detailed=false,bool preview=false){
        var tip=sim.Hud.tips[block.Id];bool item=block.Group==3,relic=block.Group==2;
        bool withGems=item&&!preview&&block.Index>=0&&plan.bag[block.Index].gems.Length>0;
        var frame=G(new[]{item?54.0:39,-1});var head=G(null,new[]{item?65.0:relic?38:0,-1,76});
        if(item||relic)At(head,HudImage(block.Id,item?55:31,item?40:31,Stretch.UniformToFill));
        At(head,T(block.Title,14,White,true),0,1);
        if(!item)At(head,SimRight(relic?"纪念品":"等级 "+(block.Rank+block.Bonus),12,White,true),0,2);
        var title=B(head,null,"#06080B",0,M(9,1,10,1));title.Background=Blend("#353D47","#1C232A",160);At(frame,title);
        var panel=G(null,new[]{item?300.0:323,withGems?212.0:0});var content=Stack();
        TipFacts(content,block,tip,item);
        if(item)TipItemBody(content,block,tip,detailed);else PowerBody(content,block,tip,detailed);
        var left=B(content,null,null,0,M(11,8,11,12));left.Background=Blend("#171F26","#0F1519");At(panel,left);
        if(withGems){
            var gems=Stack();gems.Margin=M(8,7,8,7);gems.Children.Add(T("强化",11.5,"#A6B0BD"));
            int i=0;
            foreach(var z in plan.bag[block.Index].gems){
                int n=i++;if(z==null&&!detailed)continue;
                var card=AugmentCard(z,simulation.Slots[block.Index].Stones[n],true);card.Margin=M(0,3,0,1);gems.Children.Add(card);
            }
            if(gems.Children.Count==1)gems.Children.Add(T("空",12,HudDim));
            At(panel,gems,0,1);
        }
        At(frame,panel,1);frame.Width=panel.ColumnDefinitions.Sum(x=>x.Width.Value);
        return B(frame,TipBack,"#010307",0);
    }
    void BindSimHint(Button owner,Action populate){
        var source=simulation;
        owner.ToolTipOpening+=(s,e)=>{
            if(source!=simulation||!ActiveSimControl(owner)){e.Handled=true;return;}
            populate();
        };
        owner.IsVisibleChanged+=(s,e)=>{
            var tip=owner.ToolTip as ToolTip;
            if(!(bool)e.NewValue&&tip!=null&&tip.IsOpen)tip.IsOpen=false;
        };
    }
    void DynamicHint(Button b,Func<FrameworkElement> build){
        var tip=new ToolTip{Padding=M(),BorderThickness=M(),Background=Brushes.Transparent,HasDropShadow=true};
        b.ToolTip=tip;ToolTipService.SetInitialShowDelay(b,210);ToolTipService.SetShowDuration(b,45000);
        BindSimHint(b,()=>{
            var card=build();
            tip.Content=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,MaxHeight=Math.Max(280,SystemParameters.WorkArea.Height*.88),Child=card};
        });
        b.ToolTipClosing+=(o,e)=>{tip.Content=null;};
    }
    FrameworkElement HoverCard(SimBlock block){
        var panel=Stack();panel.Children.Add(TipPanel(block));
        var help=Stack(true);help.HorizontalAlignment=HorizontalAlignment.Right;
        help.Children.Add(T("点击固定    ·    更多详情  ",11,"#A6B4BF"));
        help.Children.Add(B(HudText("ALT",10,White,true),"#252D34","#606D78",2,M(3,0,3,1)));
        panel.Children.Add(B(help,"#0E1418","#151E26",0,M(5,5,10,5)));
        return B(panel,"#07070B","#030405");
    }
    void PowerHint(Button b,SimBlock power){DynamicHint(b,()=>HoverCard(power));}
    void ItemHint(Button b,int pos){
        var item=simulation.Slots[pos].Item;
        if(item!=null)PowerHint(b,item);
    }
    void AttachCandidate(Button b,string key,bool relic,string fallback){
        if(!relic&&key==SimEngine.Shard){HudHint(b,Art(key),index[key].name,UpgradeTip(false));return;}
        DynamicHint(b,()=>{
            var copy=plan.Clone();int i=NextSimItem();
            if(relic){if(!copy.relics.Contains(key))copy.relics.Add(key);}
            else sim.Equip(copy,i,key);
            var result=sim.Calculate(copy);
            var data=relic?result.Powers[key]:result.Slots[i].Item;
            if(data==null)return (FrameworkElement)Wrap(fallback,12);
            return TipPanel(data,false,true);
        });
    }
}
}
