using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MidwayAtlas {
public partial class Atlas {
    Grid simHud,simPortrait,simSkillBar,simRelicBar;
    double hudHeight;
    bool HudShort {get{return hudHeight<130;}}
    void BuildHud(){
        LoadHudArt();
        simHud=G(new[]{-1.0},new[]{-.216,-.354,-.19,-.044,-.196});
        simHud.ClipToBounds=true;
        var section=G(new[]{-1.0,1.0});
        var dark=G();dark.Background=Blend("#0004030B","#FA090811");At(section,dark);
        var mat=B(null);mat.Background=HudTexture("ability_bg");mat.Margin=M(0,30,0,0);At(section,mat);
        At(section,simHud);At(simPane,section,2);
        simPortrait=G();simSkillBar=G();simBagView=G();simRelicBar=G();
        At(simHud,simPortrait);At(simHud,simSkillBar,0,1);At(simHud,simBagView,0,2);At(simHud,simRelicBar,0,4);
        var enchant=G();
        var column=Stack();column.HorizontalAlignment=HorizontalAlignment.Center;column.VerticalAlignment=VerticalAlignment.Center;
        column.Children.Add(HudImage("dark_carnival_socket_tool_upgrade",30,29));
        var letters=HudText("选\n择\n强\n化",15,HudGold);letters.LineHeight=19;column.Children.Add(letters);
        var icon=HudControl("选择强化",HudFit(column),()=>OpenGemPicker(),"选择强化与品级，随后进入所有强化选择目标孔位");
        icon.Background=Blend("#403041","#201B28");icon.BorderBrush=C("#AE8958");icon.BorderThickness=new Thickness(1);
        icon.Padding=M(2,3,2,4);icon.Margin=M(2,1,1,4);At(enchant,icon);
        At(simHud,enchant,0,3);
        Label(simHud,"英雄状态、技能、物品栏和纪念品");
        Label(simSkillBar,"本局技能与强化");Label(simBagView,"六格物品栏");Label(simRelicBar,"纪念品和所有强化");
    }
    void DrawHud(){
        foreach(var part in new[]{simPortrait,simSkillBar,simRelicBar})part.Margin=M(0,simLow?30:37,0,0);
        DrawStats();DrawSkills();DrawBag();DrawRelics();
    }
    static string HudNumber(double v,int places=0){
        return SimEngine.F(Math.Round(v,places,MidpointRounding.AwayFromZero));
    }
    void InspectVitals(){SimFocus("hero");RenderSimStage();}
    void DrawStats(){
        var values=simulation.Summary.First(s=>s.Id=="hero");
        var h=SimHero;bool small=HudShort;
        var main=G(null,new[]{-1.6,-1.0});main.Margin=M(0,3,0,0);
        var photo=G();photo.ClipToBounds=true;photo.Background=HudTexture("portrait_"+h.id,Stretch.UniformToFill);
        var shade=B(null);shade.Background=new LinearGradientBrush(new GradientStopCollection{
            new GradientStop(C("#ED09090E").Color,0),new GradientStop(C("#2509090E").Color,.24),
            new GradientStop(C("#0509090E").Color,.58),new GradientStop(C("#F509090F").Color,1)},90);At(photo,shade);
        var head=HudFit(HudText(h.name,small?12:15,"#FFE3B1"));head.VerticalAlignment=VerticalAlignment.Top;
        head.Margin=M(5,small?2:4,5,0);At(photo,head);
        var pick=HudControl("更换模拟英雄",photo,SimChooseHero,h.name+"  ·  点击更换英雄");
        At(main,pick);
        double diameter=small?25:32;
        var level=B(HudText(plan.level.ToString(),small?13:16,"#FFE1A0"),"#EF111019","#CBA268",diameter);
        level.Height=level.Width=diameter;level.BorderThickness=new Thickness(2);
        var adjust=HudControl("调整等级",level,ShowSimLevels,"英雄等级 "+plan.level+"  ·  调整等级和额外属性");
        adjust.HorizontalAlignment=HorizontalAlignment.Left;adjust.VerticalAlignment=VerticalAlignment.Bottom;adjust.Margin=M(3,0,0,small?22:29);At(main,adjust);
        var stats=G(new[]{-1.0,-1,-1,-1,-1});
        stats.Background=Blend("#EA110F17","#A717161F",0);stats.Margin=M(0,1,1,small?21:28);
        string[] fields={"damage","attack_speed","armor","resist","speed"};
        string[] icons={"damage","attack_speed3","armor","magic_resist","speed"};
        for(int i=0;i<fields.Length;i++){
            var n=values.Get("hud_"+fields[i]);var icon="icon_"+icons[i];double sz=small?12:17;
            var row=G(null,new[]{-1.0,sz+4});row.Margin=M(2,0,small?2:4,0);
            string label=HudNumber(n.Value,i==2||i==3?1:0)+n.Unit;
            var number=HudFit(HudText(label,small?11.5:14.5,n.Value>n.Base?"#BFEF86":n.Value<n.Base?"#FFB197":White));
            number.HorizontalAlignment=HorizontalAlignment.Right;number.Margin=M(1,0,3,0);At(row,number);
            At(row,HudImage(icon,sz,sz),0,1);
            var stat=HudControl("查看"+n.Name,row,InspectVitals,n.Name+"  "+PrintSimValue(n,true)+"\n"+n.Details);
            At(stats,stat,i);
        }
        At(main,stats,0,1);
        var attrs=G(null,new[]{-1.0,-1,-1});attrs.Height=small?21:28;attrs.VerticalAlignment=VerticalAlignment.Bottom;
        attrs.Background=Blend("#CD1C1920","#FE0A0A0D");
        for(int i=0;i<3;i++){
            var v=values.Get("stat"+i);string key=new[]{"strength","agility","intelligence"}[i];
            var pair=Stack(true);pair.Children.Add(HudImage(key,small?15:21,small?15:21));
            var amount=HudText(HudNumber(v.Value,1),small?11.5:14);amount.Margin=M(2,0);pair.Children.Add(amount);
            var button=HudControl("查看"+simStats[i],HudFit(pair),InspectVitals,simStats[i]+"  "+SimEngine.F(v.Value)+"\n"+v.Details);
            button.Margin=M(2,0,2,0);At(attrs,button,0,i);
        }
        Grid.SetColumnSpan(attrs,2);At(main,attrs);
        FillGrid(simPortrait,main);
    }
    Button ResourceBar(SimBlock block,bool health){
        var line=block.Get(health?"hud_health":"hud_mana");
        var regen=block.Get(health?"hud_hp_regen":"hud_mp_regen");
        string cap=HudNumber(line.Value);
        var g=G();g.ClipToBounds=true;
        string[] stops=health?new[]{"#A6D268","#6EAF39","#4B922A","#367819"}:new[]{"#7FC1FD","#498BD6","#2F6AB9","#2A5AA6"};
        g.Background=new LinearGradientBrush(new GradientStopCollection{
            new GradientStop(C(stops[0]).Color,0),new GradientStop(C(stops[1]).Color,.14),
            new GradientStop(C(stops[2]).Color,.55),new GradientStop(C(stops[3]).Color,1)},90);
        var shine=B(null);shine.Background=Blend("#3FFFFFFF","#00000000",0);At(g,shine);
        var text=HudFit(HudText(cap+" / "+cap,HudShort?12:15.5,"#FFFCFA"));
        text.Margin=M(4,0,4,0);At(g,text);
        var right=HudFit(HudText(SimEngine.Signed(Math.Round(regen.Value,1)),HudShort?10:12,health?"#CFFFA2":"#C5E5FF"));
        right.HorizontalAlignment=HorizontalAlignment.Right;right.Margin=M(0,0,8,0);right.MaxWidth=simSmall?59:86;At(g,right);
        var edge=B(g,null,"#100F16",1);edge.Margin=M(0,0,0,1);
        return HudControl("查看"+line.Name,edge,InspectVitals,line.Name+"  "+cap+"  ·  按满状态显示\n"+line.Details+"\n"+regen.Name+"  "+SimEngine.F(regen.Value)+"\n"+regen.Details);
    }
    void ShowSkill(string id){
        if(!simulation.Powers.ContainsKey(id))return;
        simGemTab=sim.Relics.ContainsKey(id)?2:0;simSkill=id;
        simIgnore=true;gemFind.Clear();simIgnore=false;SimFocus(id);DrawHud();RenderSimStage();
        SimNotice(simulation.Powers[id].Title+"  ·  点击「选择强化」可查看对应强化，右击技能直接挑选");
    }
    void ToggleUpgrade(bool staff){
        bool on=staff?plan.HasScepter():plan.shard;
        string name=staff?"神杖":"魔晶";
        if(staff&&plan.bag.Any(x=>x.item==SimEngine.Scepter)){
            SimNotice("物品栏已装备神杖，卸下后可切换独立神杖效果");return;
        }
        SimEdit(()=>{if(staff)plan.scepter=!plan.scepter;else plan.shard=!plan.shard;SimFocus("");},
            name+(on?"效果已关闭":"效果已开启"));
    }
    string UpgradeTip(bool staff){
        string name=staff?"神杖":"魔晶";bool on=staff?plan.HasScepter():plan.shard;
        var pool=db.augmentPools[plan.hero];
        var offered=pool.augments.Where(a=>a.pool==name).ToArray();
        var spells=pool.skills.Where(s=>sim.Data.powers[s.id].gate==name).Select(s=>s.name).ToArray();
        var lines=new List<string>();
        lines.Add((on?"已开启":"未开启")+"  ·  "+(staff&&plan.bag.Any(x=>x.item==SimEngine.Scepter)?"由物品栏提供":"点击切换"+name+"效果，不占格"));
        if(spells.Length>0)lines.Add("新增技能   "+String.Join("、",spells));
        lines.Add("专属强化   "+offered.Length+" 项");
        foreach(var a in offered)lines.Add(GemOwner(a)+"  ·  "+String.Join(" / ",a.rows.Select(z=>z.label)));
        if(plan.hero=="invoker")lines.Add("在等级设置中可选择对应的元素。");
        return String.Join("\n",lines);
    }
    void DrawSkills(){
        bool small=HudShort;
        int barHeight=small?19:hudHeight>=155?26:22;
        var main=G(new[]{-1.0,barHeight,barHeight});main.Margin=M(simSmall?4:9,small?5:9,simSmall?4:9,small?3:6);
        var body=G(null,new[]{-1.0,small?34:simSmall?40:48});body.Margin=M(0,0,0,small?2:4);
        var spells=simulation.Skills.OrderBy(x=>sim.Skills[x.Id].kind=="先天"?0:1).ToList();
        bool many=spells.Count>7;
        int rows=many?2:1,cols=(spells.Count+rows-1)/rows;
        var rail=G(Enumerable.Repeat(-1.0,rows).ToArray(),Enumerable.Repeat(-1.0,cols).ToArray());
        var available=sim.EligibleSkills(plan).ToList();
        for(int i=0;i<spells.Count;i++){
            var s=spells[i];var choices=available.Where(a=>a.skills.Contains(s.Id)).ToList();
            var btn=SkillSquare(s,choices,many);
            At(rail,btn,i/cols,i%cols);
        }
        At(body,rail);
        var upgrades=G(new[]{-1.6,-1.0});
        for(int i=0;i<2;i++){
            bool staff=i==0,active=staff?plan.HasScepter():plan.shard;
            string label=staff?"神杖":"魔晶",id="aghsstatus_"+(staff?"scepter":"shard")+(active?"_on":"");
            var icon=HudImage(id);var cap=HudControl("切换"+label,icon,()=>ToggleUpgrade(staff));
            HudHint(cap,Art(staff?SimEngine.Scepter:SimEngine.Shard),label,UpgradeTip(staff));
            cap.Margin=M(2,0,2,0);At(upgrades,cap,i);
        }
        At(body,upgrades,0,1);At(main,body);
        var heroStats=simulation.Summary.First(s=>s.Id=="hero");
        At(main,ResourceBar(heroStats,true),1);At(main,ResourceBar(heroStats,false),2);
        FillGrid(simSkillBar,main);
    }
    Button SkillSquare(SimBlock s,List<Augment> choices,bool many){
        string id=s.Id;var meta=sim.Hud.skills[id];var skill=sim.Skills[id];
        bool innate=skill.kind=="先天",passive=meta.passive,selected=simTarget==id;
        bool tiny=many||HudShort;
        int rank=s.Rank+s.Bonus;
        string need=sim.Data.powers[id].gate;
        double size=many?42:66;
        var column=G(new[]{size,tiny?8.0:11});column.Width=size;column.Height=size+(tiny?8:11);
        var panel=G();var art=B(null,null,selected?"#FFDF8D":passive?"#B3A58F":"#17151D",innate?size*.5:1);
        art.Background=HudTexture(id,Stretch.UniformToFill);art.BorderThickness=new Thickness(selected?3:2);At(panel,art);
        if(innate){
            var plate=HudTag("先天",11.5,"#F5D6A1");plate.VerticalAlignment=VerticalAlignment.Bottom;plate.HorizontalAlignment=HorizontalAlignment.Center;At(panel,plate);
        }else{
            string hotkey=meta.slot>=1&&meta.slot<=6?"QWEDFR".Substring(meta.slot-1,1):"";
            string marker=passive?"被动":skill.kind=="祈唤法术"||skill.kind=="乐曲"?"":hotkey;
            if(marker!=""){
                var tag=HudTag(marker,many?10:passive?12:14,passive?"#E8CE9C":White);
                tag.VerticalAlignment=VerticalAlignment.Top;tag.HorizontalAlignment=HorizontalAlignment.Left;At(panel,tag);
            }
            ShowMana(panel,s,tiny?12:14);
            double capacity=s.Value("abilitycharges");
            if(capacity>0&&String.IsNullOrEmpty(need)){
                var charge=B(HudFit(HudText(HudNumber(capacity),13,White)),"#EF141315","#8D7851",12,M(2,1,2,1));
                charge.Width=charge.Height=23;charge.HorizontalAlignment=HorizontalAlignment.Left;
                charge.VerticalAlignment=VerticalAlignment.Bottom;At(panel,charge);
            }
        }
        int owned=plan.bag.Sum(b=>b.gems.Count(z=>z!=null&&sim.Gems[z.id].skills.Contains(id)&&sim.Gate(plan,z.id)==null));
        if(owned>0){
            var count=HudTag("×"+owned,many?10:12,"#FFDF99");
            count.HorizontalAlignment=HorizontalAlignment.Right;count.VerticalAlignment=VerticalAlignment.Top;At(panel,count);
        }
        if(!String.IsNullOrEmpty(need)&&!innate){
            var badge=HudImage("aghsstatus_"+(need=="神杖"?"scepter":"shard")+"_on",19,19);
            badge.HorizontalAlignment=HorizontalAlignment.Left;badge.VerticalAlignment=VerticalAlignment.Bottom;At(panel,badge);
        }
        At(column,panel);
        var pips=Stack(true);pips.VerticalAlignment=VerticalAlignment.Center;pips.HorizontalAlignment=HorizontalAlignment.Center;
        if(s.Cap<=6&&s.Bonus==0){
            for(int i=0;i<Math.Max(1,s.Cap);i++){
                var pip=B(null,null,i<rank?"#DDBE74":"#645A53",1);
                pip.Background=i<rank?Blend("#FFEBB0","#BC831C"):Brushes.Black as Brush;
                pip.Width=many?5:8;pip.Height=many?3:5;pip.Margin=M(1,0,1,0);pips.Children.Add(pip);
            }
        }else pips.Children.Add(HudText(s.Rank+(s.Bonus>0?" + "+s.Bonus:" 级"),many?8:10,Gold));
        At(column,pips,1);
        var content=new Viewbox{Child=column,Stretch=Stretch.Uniform,MaxWidth=many?58:86};
        var frame=B(content,selected?"#52412C":null,selected?"#C8A069":null,2,M(1,0,1,0));
        var button=HudControl("技能强化 "+s.Title,frame,()=>ShowSkill(id));button.Margin=M(simSmall?0:1,many?0:1,simSmall?0:1,0);
        PowerHint(button,s);
        button.PreviewMouseRightButtonDown+=(sender,e)=>{e.Handled=true;if(ActiveSimControl(button))ChooseSkillGems(id);};
        return button;
    }
    static void ShowMana(Grid g,SimBlock b,double size){
        bool blood=b.Get("health_cost")!=null;
        var amount=b.Value(blood?"health_cost":"final_mana",b.Value("abilitymanacost"));
        if(amount<=0)return;
        var cost=HudTag(HudNumber(amount),size,blood?"#FF9D8F":"#A2D8FF",blood?"#E9671F24":"#EF133358");
        cost.HorizontalAlignment=HorizontalAlignment.Right;cost.VerticalAlignment=VerticalAlignment.Bottom;At(g,cost);
    }
}
}
