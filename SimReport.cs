using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MidwayAtlas {
public partial class Atlas {
    Grid reportHead,reportTab,reportLegend;
    StackPanel reportList;
    ScrollViewer reportScroll;
    void BuildSimReport(){
        simRight=G(new[]{38.0,33,29,-1});simRight.Margin=M(10,3,7,5);At(simCols,SimSurface(simRight),0,4);
        reportHead=G();At(simRight,reportHead);
        reportTab=G();At(simRight,reportTab,1);
        reportLegend=G();At(simRight,reportLegend,2);
        reportScroll=SimScroll(out reportList,"模拟结果");At(simRight,reportScroll,3);
    }
    void SizeSimReport(){
        simRight.Margin=M(simSmall?5:10,simLow?1:3,simSmall?4:7,5);
        simRight.RowDefinitions[0].Height=L(simLow?29:38);
        simRight.RowDefinitions[1].Height=L(simLow?28:33);
        simRight.RowDefinitions[2].Height=L(simLow?23:29);
    }
    static string BlockKey(SimBlock b){return b.Group==3?SimItemKey(b.Index):b.Id;}
    Grid ReportCols(){
        return G(null,new[]{simTight?-1.36:simSmall?-1.55:-1.85,-.9,simSmall?13:19,-1.15});
    }
    void RenderSimReport(bool top){
        var r=simulation;
        var heading=G(null,new[]{-1.0,simSmall?77:86});
        var title=Stack(true);title.Children.Add(T("模拟数值",simTight?13:15,White,true));
        int changes=r.Skills.Concat(r.Relics).Concat(r.Slots.Where(x=>x.Item!=null).Select(x=>x.Item)).Concat(r.Summary)
            .Sum(b=>b.Lines.Count(v=>v.Modified||v.Source));
        if(!simTight){
            var total=T("   "+changes+" 项变化",11,changes>0?SimMint:Muted);title.Children.Add(total);
        }
        At(heading,title);
        var only=SimBtn((simOnlyChanged?"✓ ":"")+"仅变化",()=>{simOnlyChanged=!simOnlyChanged;RenderSimReport(true);},simOnlyChanged,"只显示有数值变化或被强化影响的字段",11);
        only.Margin=M(0,0,3,0);only.MinHeight=23;only.Padding=M(2,2,2,2);At(heading,only,0,1);FillGrid(reportHead,heading);
        var tabs=SimTabs(simFilterNames,simFilter,i=>{simFilter=i;simTarget="";RenderSimReport(true);},simTight?11:12);
        tabs.Margin=M(0,0,3,0);FillGrid(reportTab,tabs);
        var legend=ReportCols();legend.Margin=M(7,0,19,0);At(legend,T("属性 / 效果",11,Soft));
        At(legend,SimRight("基础",11,Soft),0,1);At(legend,SimRight("模拟值",11,SimMint,true),0,3);FillGrid(reportLegend,legend);
        reportList.Children.Clear();
        if(r.Alerts.Count>0){
            string first=r.Alerts[0]+(r.Alerts.Count>1?"  等 "+r.Alerts.Count+" 条":"");
            var warning=T(first,11,SimWarning);warning.ToolTip=String.Join("\n",r.Alerts);
            var cell=B(warning,"#382B26","#664537",4,M(6,5,6,5));cell.Margin=M(0,0,3,5);reportList.Children.Add(cell);
        }
        var blocks=r.Summary.Concat(r.Skills).Concat(r.Relics).Concat(r.Slots.Where(s=>s.Item!=null).Select(s=>s.Item));
        if(simFilter!=0)blocks=blocks.Where(b=>b.Group==simFilter);
        var view=blocks.Where(b=>!simOnlyChanged||b.Lines.Any(z=>z.Modified||z.Source)||b.Group==3&&simulation.Slots[b.Index].Count!=0)
            .OrderBy(b=>BlockKey(b)==simTarget?0:simFilter==0&&b.Affected?1:2).ToArray();
        if(view.Length==0){
            var empty=Wrap(simOnlyChanged?"没有变化的数值。镶嵌强化后会显示对比结果。":simFilter==2?"还没有选择纪念品。":"点击物品栏中的空格即可选择装备。",12);
            empty.Margin=M(6,9,6,9);reportList.Children.Add(empty);
            var fix=SimBtn(simOnlyChanged?"显示全部数值":simFilter==2?"去选纪念品":"去选装备",()=>{
                if(simOnlyChanged){simOnlyChanged=false;RenderSimReport(true);}else OpenPool(simFilter==2);
            },true);
            fix.HorizontalAlignment=HorizontalAlignment.Left;fix.Margin=M(5,0);reportList.Children.Add(fix);
        }
        for(int i=0;i<view.Length;i++){
            var b=view[i];bool focus=i==0;
            bool open=focus||simFilter!=0||simOnlyChanged||b.Affected;
            reportList.Children.Add(ReportBlock(b,focus,open));
        }
        if(top)reportScroll.ScrollToTop();
    }
    Border ReportBlock(SimBlock b,bool focus,bool open){
        var panel=Stack();var card=B(panel,SimInset,focus?"#846C52":"#393846",2);
        card.Margin=M(0,0,4,7);
        string art=b.Id=="hero"?SimHero.name:b.Icon;
        int col=art==null?0:b.Id=="hero"?simSmall?36:47:simSmall?28:35;
        double badge=b.Group==1&&b.Rank>0?simTight?60:76:b.Group==3?61:b.Group==2?54:simSmall?58:76;
        var title=G(null,new[]{(double)col,-1,badge});
        if(art!=null){
            var pic=Pic(art,col-6,b.Id=="hero"?simSmall?20:25:simSmall?21:25);
            pic.HorizontalAlignment=HorizontalAlignment.Left;At(title,pic);
        }
        string name=b.Group==3?(b.Index+1)+"  "+b.Title:b.Title;
        var heading=T(name,simTight?11.5:simSmall?12:13,focus?Gold:White,true);At(title,heading,0,1);
        string info=b.Group==1?"等级 "+(b.Rank+b.Bonus):b.Group==2?"纪念品":b.Group==3?simulation.Slots[b.Index].Count+" / "+plan.bag[b.Index].gems.Length+" 孔":b.Id=="hero"?"等级 "+plan.level:"额外";
        if(b.Group==1&&b.Bonus>0)info=b.Rank+" + "+b.Bonus+" 级";
        At(title,SimRight(!open?"查看 ›":info,simTight?10.5:11.5,b.Bonus>0?Gold:Muted),0,2);
        var head=SimRow("查看模拟 "+name,title,()=>{
            if(b.Group==3){simItem=b.Index;simHole=FirstSocket(CurrentSlot);simAuto=false;RenderSimCenter();RenderSimPool();}
            if(b.Id=="hero"&&focus){ShowSimLevels();return;}
            if(b.Group==1&&focus){ShowSimLevels();return;}
            simTarget=BlockKey(b);RenderSimReport(true);
        },false);
        head.Background=C(focus?"#373040":"#292734");head.BorderThickness=M();head.Padding=M(6,5,6,5);head.Margin=M();
        string hint=name+"  ·  "+info;
        if(!String.IsNullOrEmpty(b.Note))hint+="\n"+b.Note;
        if(b.Group==1||b.Id=="hero")hint+=focus?"\n点击调整等级":"\n点击置顶并查看所有数值";
        var tool=Wrap(hint,12,White);tool.MaxWidth=300;head.ToolTip=tool;SimTip(head);
        panel.Children.Add(head);
        if(!open)return card;
        if(focus&&b.Group==2&&!String.IsNullOrWhiteSpace(b.Note)){
            var note=Wrap("基础效果 · "+b.Note,simSmall?11:12,Muted);note.Margin=M(8,6,8,7);
            note.ToolTip="说明文字为原始效果，下表按已选强化重算";panel.Children.Add(note);
        }
        if(focus&&b.Group==3){
            var result=simulation.Slots[b.Index];
            var effects=new List<string>();
            if(result.Stats>0)effects.Add("属性 +"+SimEngine.F(result.Stats)+"%");
            if(result.Use>0)effects.Add("主动 +"+SimEngine.F(result.Use)+"%");
            if(result.Support>0)effects.Add("增幅 +"+SimEngine.F(result.Support)+"%");
            if(result.Acorn>0)effects.Add("爆栗增幅 +"+SimEngine.F(result.Acorn)+"%");
            if(result.Charges>0)effects.Add("充能 +"+SimEngine.F(result.Charges));
            if(effects.Count>0){
                var boosts=Wrap(String.Join("    ",effects),11.5,Gold);boosts.Margin=M(8,5,8,5);panel.Children.Add(boosts);
            }
            if(result.Count>0){
                int n=0;
                foreach(var s in result.Stones){
                    int j=n++;if(s==null)continue;var stone=plan.bag[b.Index].gems[j];
                    var label=T((j+1)+"   "+GemCaption(stone,s,true),11,s.Locked==null?GemInk(stone.id,stone.tier):SimWarning);
                    label.Margin=M(8,3,6,3);label.ToolTip=GemDetail(stone,s);panel.Children.Add(label);
                }
            }
        }
        var lines=b.Lines.Where(z=>!simOnlyChanged&&(focus||simFilter!=0)||z.Modified||z.Source)
            .OrderByDescending(z=>z.Source).ThenByDescending(z=>z.Modified).ToList();
        if(lines.Count==0&&focus&&b.Group==3&&simulation.Slots[b.Index].Count==0){
            var t=Wrap("该物品只提供说明中的特殊效果。",11);t.Margin=M(8,5,8,5);panel.Children.Add(t);
        }
        foreach(var line in lines)panel.Children.Add(ReportLine(line));
        return card;
    }
    static string PrintSimValue(SimNumber v,bool after){
        double x=after?v.Value:v.Base;
        if(x==99999&&(v.Key=="abilitycastrange"||v.Key=="global_cast_range"))return "全图";
        return SimEngine.F(x)+v.Unit;
    }
    UIElement ReportLine(SimNumber line){
        var g=ReportCols();g.Margin=M(7,3,7,3);
        bool changed=line.Modified||line.Source;
        var name=Wrap(line.Name,simSmall?11:12,changed?White:Muted);name.Margin=M(0,0,4,0);name.LineHeight=simSmall?15:17;At(g,name);
        string left=PrintSimValue(line,false),right=PrintSimValue(line,true);
        string extra=String.IsNullOrWhiteSpace(line.Details)?"":"\n"+line.Details;
        string title=line.Derived?line.Name+"   "+right:line.Name+"   "+left+" → "+right+(line.Modified?"   ("+SimEngine.Signed(line.Value-line.Base)+line.Unit+")":"");
        var hint=Wrap(title+extra,12,White);
        hint.MaxWidth=340;
        string origin=left;
        bool derived=line.Derived;
        if(derived)origin="—";
        for(int i=0;i<2;i++){
            var text=T(i==0?origin:right,simSmall?11.5:12.5,i==0?Soft:changed?SimMint:White,i==1);
            text.TextTrimming=TextTrimming.None;
            var fit=new Viewbox{Child=text,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Height=simSmall?17:19,HorizontalAlignment=HorizontalAlignment.Right};
            At(g,fit,0,i==0?1:3);
        }
        var arrow=T(changed?"→":"·",11,changed?"#598B83":"#435363");arrow.HorizontalAlignment=HorizontalAlignment.Center;At(g,arrow,0,2);
        var row=B(g,changed?"#1D332F":SimInset);row.Margin=M(0,0,0,1);
        row.ToolTip=new ToolTip{Content=hint,Background=C("#212B35"),BorderBrush=C("#50606C"),Padding=M(10,7,10,7)};
        ToolTipService.SetInitialShowDelay(row,220);ToolTipService.SetShowDuration(row,30000);
        return row;
    }
}
}
