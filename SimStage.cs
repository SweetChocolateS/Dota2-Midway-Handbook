using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MidwayAtlas {
public partial class Atlas {
    Grid simStage;
    ScrollViewer stageDetail;
    string stageViewed;
    bool stageExtended;
    void SwitchTipDetail(){
        stageExtended=!stageExtended;stageViewed=null;RenderSimStage();
    }
    void BuildStage(){
        var theater=G();theater.IsHitTestVisible=false;theater.Background=HudTexture("loading_screen",Stretch.UniformToFill);
        Grid.SetRowSpan(theater,2);System.Windows.Controls.Panel.SetZIndex(theater,-2);At(simPane,theater,1);
        simStage=G();simStage.ClipToBounds=true;At(simPane,simStage,1);
    }
    SimBlock SelectedPower(){
        if(simTarget!=""&&simulation.Powers.ContainsKey(simTarget))return simulation.Powers[simTarget];
        if(simTarget=="hero")return simulation.Summary.First(s=>s.Id=="hero");
        var item=simulation.Slots.FirstOrDefault(x=>x.Item!=null&&SimItemKey(x.Item.Index)==simTarget);
        if(item!=null)return item.Item;
        if(CurrentResult.Item!=null&&simTarget=="")return CurrentResult.Item;
        return simulation.Skills.First();
    }
    void RenderSimStage(){
        if(simStage==null||simulation==null)return;
        var current=SelectedPower();bool item=current.Group==3;bool full=item&&plan.bag[current.Index].gems.Length>0;
        bool narrow=simSmall&&full;
        var grid=G(null,new[]{narrow?0.0:simTight?178:simSmall?216:simWide?272:229,-1,full?536:simTight?346:353});
        grid.MaxWidth=1500;grid.Margin=M(simSmall?9:25,simLow?5:simSmall?12:19,simSmall?9:25,simLow?2:6);
        if(!narrow)At(grid,HeroNumbers());
        At(grid,StagePortrait(narrow),0,1);
        var right=G(new[]{-1.0,simLow?29:37});
        var old=stageDetail!=null&&stageViewed==BlockKey(current)?stageDetail.VerticalOffset:0;
        stageViewed=BlockKey(current);
        stageDetail=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,Focusable=false};
        if(current.Group==0)stageDetail.Content=ExpandedVitals(current);
        else stageDetail.Content=TipPanel(current,stageExtended);
        Label(stageDetail,"属性详情 "+current.Title);
        stageDetail.HorizontalContentAlignment=HorizontalAlignment.Center;stageDetail.VerticalAlignment=VerticalAlignment.Center;
        if(old>0)stageDetail.ScrollToVerticalOffset(old);
        At(right,stageDetail);
        bool showGemTools=full&&simulation.Slots[current.Index].Count!=0;
        var actions=G(null,new[]{-1.0,126,showGemTools?101:0,showGemTools?101:0});actions.Margin=M(3,3,6,0);
        var compare=SimBtn("数值对比",OpenReport,false,"查看技能、纪念品和装备变化明细");
        var detail=current.Group==0?SimBtn("调整等级",ShowSimLevels):SimBtn(stageExtended?"收起详情   ALT":"更多详情   ALT",SwitchTipDetail,stageExtended,"切换完整数值列表    Alt");
        int i=0;foreach(var b in new[]{compare,detail}){
            b.Margin=M(2,0,2,0);b.Padding=M(2,1,2,1);b.MinHeight=simLow?22:27;At(actions,b,0,i++);
        }
        if(showGemTools){
            var gems=plan.bag[current.Index].gems;
            bool cursed=gems.Any(z=>z!=null&&(z.curse!=null||sim.Gems[z.id].pool=="邪异·负面"));
            for(int j=0;j<2;j++){
                bool cleanse=j==1;
                var clear=SimBtn(cleanse?"净化本件":"清空本件",()=>{
                    simItem=current.Index;simHole=0;simAuto=false;ClearGem(true,cleanse);
                },false,(cleanse?"只移除邪异效果":"取下本件全部强化")+"  ·  "+current.Title+"  ·  可撤销",11.5);
                clear.Margin=M(2,0,2,0);clear.Padding=M(2,1,2,1);clear.MinHeight=simLow?22:27;
                if(cleanse&&!cursed)SimState(clear,false);
                At(actions,clear,0,2+j);
            }
        }
        At(right,actions,1);
        At(grid,right,0,2);FillGrid(simStage,grid);
    }
    FrameworkElement StagePortrait(bool narrow){
        var hero=SimHero;var outer=G();outer.Margin=M(10,4,10,5);
        var portrait=G();portrait.Width=158;portrait.Height=209;portrait.Background=HudTexture("portrait_"+hero.id,Stretch.UniformToFill);
        var edge=B(null);edge.Background=new LinearGradientBrush(new GradientStopCollection{
            new GradientStop(C("#18080A0E").Color,0),new GradientStop(Colors.Transparent,.55),
            new GradientStop(C("#F207080B").Color,.99)},90);At(portrait,edge);
        var stamp=B(HudText(plan.level.ToString(),17,"#FAD895"),"#D2130E0A","#DBB675",22);
        stamp.Width=stamp.Height=37;stamp.BorderThickness=new Thickness(2);
        stamp.HorizontalAlignment=HorizontalAlignment.Left;stamp.VerticalAlignment=VerticalAlignment.Top;stamp.Margin=M(8,8,0,0);At(portrait,stamp);
        var info=Stack();info.VerticalAlignment=VerticalAlignment.Bottom;info.Margin=M(0,0,0,11);
        info.Children.Add(HudText(hero.name,20,"#FFE3AC"));
        var en=HudText(hero.english.ToUpperInvariant(),10.5,"#DBBE93",false);en.Margin=M(0,3,0,0);info.Children.Add(en);At(portrait,info);
        var body=B(portrait,"#121014","#A98A59",0,M(3,3,3,3));
        var contents=Stack();contents.Children.Add(B(body,null,"#100D10",0,M(2,2,2,2)));
        var chooser=HudControl("切换英雄 "+hero.name,HudFit(contents),SimChooseHero,"选择模拟英雄");
        chooser.HorizontalAlignment=HorizontalAlignment.Center;chooser.VerticalAlignment=VerticalAlignment.Center;chooser.MaxHeight=simLow?167:272;
        At(outer,chooser);return outer;
    }
    FrameworkElement HeroNumbers(){
        var h=SimHero;var hero=simulation.Summary.First(x=>x.Id=="hero");var stats=sim.Data.attrs[h.id];
        var stack=Stack();var title=G(null,new[]{-1.0,80});
        At(title,T(h.name,simTight?13:16,HudGold,true));At(title,SimRight(h.attr+"  ·  "+h.attack,12,TipBlue),0,1);
        stack.Children.Add(title);Separator(stack);
        for(int i=0;i<3;i++){
            int k=i;string icon=new[]{"strength","agility","intelligence"}[i];
            var val=hero.Get("stat"+i);var row=G(null,new[]{28.0,-1,simTight?51:71});
            At(row,HudImage(icon,21,21));At(row,T(" "+simStats[i],12,TipLight),0,1);
            At(row,SimRight(HudNumber(val.Value,1),13.5,val.Modified?SimMint:White,true),0,2);
            var btn=HudControl("设置"+simStats[i],row,ShowSimLevels,simStats[k]+"  ·  每级 +"+SimEngine.F(stats[k+3])+"\n"+val.Details);
            btn.Margin=M(0,1,0,2);stack.Children.Add(btn);
        }
        Separator(stack);
        foreach(string key in new[]{"damage","attack_speed","armor","resist","speed"}){
            var n=hero.Get("hud_"+key);string icon="icon_"+(key=="attack_speed"?"attack_speed3":key);
            var row=G(null,new[]{25.0,-1,simTight?48:73});
            At(row,HudImage(icon,16,16));At(row,T(n.Name,simTight?11:12,TipBlue),0,1);
            At(row,SimRight(HudNumber(n.Value,1)+n.Unit,12,n.Modified?SimMint:White,true),0,2);
            var button=HudControl("属性明细 "+n.Name,row,InspectVitals,n.Details);
            button.Margin=M(0,2,0,3);stack.Children.Add(button);
        }
        Separator(stack);
        var counts=G(null,new[]{-1.0,58});At(counts,T("技能强化",12,HudGold,true));
        At(counts,SimRight(sim.EligibleSkills(plan).Count()+" 项",12,TipLight),0,1);stack.Children.Add(counts);
        var summary=Wrap("被动 "+sim.EligibleSkills(plan).Count(a=>sim.IsPassive(a))+"    ·    神杖 "+sim.EligibleSkills(plan).Count(a=>a.pool=="神杖")+"    ·    魔晶 "+sim.EligibleSkills(plan).Count(a=>a.pool=="魔晶"),simTight?10:11.5,HudDim);
        summary.Margin=M(0,2,0,4);stack.Children.Add(summary);
        var all=SimBtn("查看英雄属性",InspectVitals,false,"查看生命、魔法和战斗属性的计算明细");
        all.Margin=M(0,3,0,0);stack.Children.Add(all);
        var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=stack};
        var frame=B(scroll,"#D40E141B","#6D583C",1,M(simTight?7:13,9,simTight?6:11,10));
        frame.VerticalAlignment=VerticalAlignment.Center;frame.MaxHeight=400;
        return frame;
    }
    FrameworkElement ExpandedVitals(SimBlock b){
        var stack=Stack();
        stack.Children.Add(T("英雄属性     /     "+SimHero.name,14,HudGold,true));
        foreach(var n in b.Lines){
            var row=G(null,new[]{-1.0,113});row.Margin=M(0,5,0,2);
            At(row,T(n.Name,12,TipBlue));At(row,SimRight(PrintSimValue(n,true),12.5,n.Modified?SimMint:White,true),0,1);stack.Children.Add(row);
            if(!String.IsNullOrWhiteSpace(n.Details))stack.Children.Add(Wrap(n.Details,11,HudDim));
        }
        var card=B(stack,TipBack,"#07070B",1,M(11,10,11,11));card.Width=315;return card;
    }
}
}
