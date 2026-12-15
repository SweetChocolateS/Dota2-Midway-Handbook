using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
namespace MidwayAtlas {
public class AugmentPool {
    public AugmentSkill[] skills {get;set;}
    public Augment[] augments {get;set;}
}
public class AugmentSkill {
    public string id {get;set;}
    public string name {get;set;}
    public string kind {get;set;}
    public string english {get;set;}
}
public class Augment {
    public string id {get;set;}
    public string[] skills {get;set;}
    public string pool {get;set;}
    public string note {get;set;}
    public AugmentRow[] rows {get;set;}
}
public class AugmentRow {
    public string label {get;set;}
    public string[] values {get;set;}
}
public partial class Atlas {
    bool showAugments,changingAugments,smallAugments,relicMode,allRelics;
    bool augmentView {get{return showAugments && heroesMode && hero!=null;}}
    AugmentPool activePool;
    Augment[] filteredAugments=new Augment[0];
    string skillFilter="",groupFilter="";
    int tierFilter=-1;
    Grid augmentPane,statHeading,statControls,skillRail,chartPane;
    ScrollViewer skillScroll,statScroll;
    StackPanel skillMenu,statList;
    TextBox statSearch;
    TextBlock statPrompt,statHeadingText,statLegend;
    Button augmentTab,clearStatSearch,skillButton,relicButton,scopeButton,startOver;
    readonly Dictionary<string,Button> skillOptions=new Dictionary<string,Button>();
    readonly Dictionary<string,Button> sourceOptions=new Dictionary<string,Button>();
    readonly Dictionary<string,AugmentSkill> skillIndex=new Dictionary<string,AugmentSkill>();
    readonly Button[] gradeButtons=new Button[5];
    static readonly string[] gradeNames={"普通","罕见","稀有","传说","远古"};
    static readonly string[] gradeColors={"#90DAB2","#87BDFF","#E9A1FA","#FFE46C","#FF9951"};
    static readonly string[] gradeShades={"#223C33","#223953","#422B46","#443C21","#4C301F"};
    static Grid ValueGrid(){
        return G(null,new[]{-2.6,-1,-1,-1,-1,-1});
    }
    void OpenAugments(){
        if(hero==null||augmentView)return;
        relicMode=false;allRelics=false;
        showSouvenirs=false;showAugments=true;
        RenderContext();MarkCurrent();RenderDetail();
    }
    void FocusRelic(Souvenir s){
        relicMode=true;allRelics=false;showSouvenirs=false;showAugments=true;
        RenderContext();MarkCurrent();RenderDetail();
        skillFilter=s.id;RenderAugments();
        skillOptions[s.id].BringIntoView();
    }
    void SwitchEncyclopedia(bool relics){
        relicMode=relics;allRelics=false;BeginAugments();
    }
    bool AugmentKeys(KeyEventArgs e){
        if(e.Key==Key.F && (Keyboard.Modifiers&ModifierKeys.Control)!=0){
            statSearch.Focus();statSearch.SelectAll();e.Handled=true;return true;
        }
        if(e.Key==Key.Back)return true;
        if(e.Key!=Key.Escape)return false;
        if(statSearch.Text.Length>0)statSearch.Clear();
        else if(skillFilter!=""||tierFilter>=0||groupFilter!="")ResetAugmentFilters();
        else if(relicMode&&allRelics)SwitchEncyclopedia(true);
        else ToggleSouvenirs(relicMode);
        e.Handled=true;return true;
    }
    void FitAugments(bool narrow,bool medium,bool shortWindow){
        if(augmentPane==null)return;
        smallAugments=narrow;
        augmentPane.Margin=M(0,shortWindow?9:14,0,0);
        augmentPane.ColumnDefinitions[0].Width=L(narrow?153:medium?176:201);
        augmentPane.ColumnDefinitions[1].Width=L(narrow?6:11);
        skillRail.RowDefinitions[0].Height=L(shortWindow?36:45);
        chartPane.RowDefinitions[0].Height=L(shortWindow?42:54);
        chartPane.RowDefinitions[1].Height=L(shortWindow?34:39);
        chartPane.RowDefinitions[3].Height=L(shortWindow?23:31);
        statControls.Margin=M(narrow?7:13,0,narrow?6:11,0);
        statControls.ColumnDefinitions[1].Width=GridLength.Auto;
        foreach(var b in sourceOptions.Values)b.Padding=narrow?M(6,3,6,3):M(10,4,10,4);
        statLegend.Text=narrow?"— 无加成    ≈ 远古推算值（传说加上稀有至传说的差值）":"同一编号的效果同时生效。— 表示无加成。≈ 为远古推算值，按稀有到传说的差值再增加一档。";
        statLegend.FontSize=narrow||medium?11:12;
        statLegend.ToolTip="普通至传说取自客户端。额外技能等级按同类实战结算列出。其他远古效果为推算，局内数值以实际显示为准。";
        if(augmentView)SearchHint();
    }
    void SearchHint(){
        statPrompt.Text=relicMode?(smallAugments?"搜索纪念品或效果":"搜索纪念品、强化效果或英雄"):(smallAugments?"搜索技能或效果":"搜索技能、强化效果");
    }
    void BuildAugmentPane(){
        augmentPane=G(null,new[]{192.0,11,-1});
        augmentPane.Visibility=Visibility.Collapsed;At(main,augmentPane,1);
        skillRail=G(new[]{43.0,-1});skillRail.Margin=M(5,0,3,5);
        At(augmentPane,B(skillRail,Side,Line,7));
        var mode=G(null,new[]{-1.0,4,-1});mode.Margin=M(1,3,3,3);At(skillRail,mode);
        skillButton=CompactButton("技能",()=>SwitchEncyclopedia(false));
        relicButton=CompactButton("纪念品",()=>SwitchEncyclopedia(true));
        foreach(var b in new[]{skillButton,relicButton}){b.Padding=M(1,2,1,2);b.FontSize=13;b.MinHeight=28;}
        Label(skillButton,"技能强化");Label(relicButton,"纪念品强化");
        skillButton.ToolTip="查看英雄技能强化";relicButton.ToolTip="查看专属和通用纪念品的强化";
        At(mode,skillButton);At(mode,relicButton,0,2);
        skillMenu=Stack();skillScroll=Scroll(skillMenu,"强化对象列表");At(skillRail,skillScroll,1);
        chartPane=G(new[]{54.0,39,-1,31});At(augmentPane,B(chartPane,Panel,Line,7),0,2);
        statControls=G(null,new[]{-1.0,220});At(chartPane,statControls);
        var queryLine=G(null,new[]{22.0,-1,20});queryLine.Margin=M(9,0,5,0);
        var glass=new System.Windows.Shapes.Path{Data=Geometry.Parse("M11 6 A5 5 0 1 1 1 6 A5 5 0 1 1 11 6 M10 10 L15 15"),Width=14,Height=14,Stretch=Stretch.Uniform,Stroke=C(Soft),StrokeThickness=1.8,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};At(queryLine,glass);
        statPrompt=T("搜索技能、强化效果",12,Soft);statPrompt.IsHitTestVisible=false;At(queryLine,statPrompt,0,1);
        statSearch=new TextBox{FontSize=13,VerticalContentAlignment=VerticalAlignment.Center,Background=Brushes.Transparent,
            Foreground=C(White),CaretBrush=C(Gold),SelectionBrush=C("#71654F"),BorderThickness=M(),Padding=M()};
        Label(statSearch,"强化搜索");At(queryLine,statSearch,0,1);
        clearStatSearch=CompactButton("×",()=>{statSearch.Clear();statSearch.Focus();});
        Label(clearStatSearch,"清空强化搜索");clearStatSearch.Padding=M();clearStatSearch.MinHeight=22;
        clearStatSearch.Background=Brushes.Transparent;clearStatSearch.BorderThickness=M();At(queryLine,clearStatSearch,0,2);
        var field=B(queryLine,"#121A20",Line,5);field.Height=31;At(statControls,field);
        statSearch.TextChanged+=(s,e)=>{if(augmentView&&!changingAugments)RenderAugments();};
        var buttons=Stack(true);buttons.VerticalAlignment=VerticalAlignment.Center;At(statControls,buttons,0,1);
        scopeButton=CompactButton("全图鉴",()=>{allRelics=!allRelics;BeginAugments();});
        Label(scopeButton,"全图鉴");scopeButton.MinHeight=30;scopeButton.Margin=M(5,0,0,0);
        buttons.Children.Add(scopeButton);
        foreach(var value in new[]{"常规","魔晶","神杖","增幅","专属","通用"}){
            string group=value;
            var b=CompactButton(group=="增幅"?"待核增幅":group,()=>{
                groupFilter=group==groupFilter?"":group;
                skillFilter="";
                RenderAugments();
            });
            Label(b,group+"强化");b.MinHeight=30;b.Margin=M(5,0,0,0);
            b.ToolTip=group=="专属"?"仅一位英雄可获取的纪念品":group=="通用"?"多位英雄共享的纪念品，仍有英雄池限制":
                group=="常规"?"常规技能强化":group=="增幅"?"仅在配置中发现，常规获取方式待核实":"游戏中标记为"+group+"的技能强化";
            sourceOptions.Add(group,b);buttons.Children.Add(b);
        }
        startOver=CompactButton("重置",ResetAugmentFilters);startOver.Margin=M(5,0,0,0);startOver.MinHeight=30;
        Label(startOver,"重置强化筛选");startOver.ToolTip="清空搜索、对象和品质筛选";buttons.Children.Add(startOver);
        statHeading=ValueGrid();statHeading.Margin=M(0,0,8,0);
        var titles=B(statHeading,"#151E26",Line);titles.BorderThickness=M(0,1,0,1);At(chartPane,titles,1);
        statHeadingText=T("强化效果",13,White,true);statHeadingText.Margin=M(13,0,0,0);At(statHeading,statHeadingText);
        for(int n=0;n<gradeButtons.Length;n++){
            int tier=n;
            var b=CompactButton(gradeNames[tier],()=>{tierFilter=tierFilter==tier?-1:tier;RenderAugments();});
            Label(b,"筛选"+gradeNames[tier]+"品质");b.Foreground=C(gradeColors[tier]);b.FontWeight=FontWeights.SemiBold;
            b.ToolTip="仅显示"+gradeNames[tier]+"档有加成的强化，再点一次取消筛选。"+(tier==4?"\n远古可由升阶等方式获得。≈ 表示推算，未逐项实测。":"");
            b.Margin=M(2,2,2,2);b.FontSize=13;b.Padding=M(1,2,1,2);b.VerticalAlignment=VerticalAlignment.Stretch;b.MinHeight=24;
            gradeButtons[n]=b;At(statHeading,b,0,n+1);
        }
        statList=Stack();statScroll=Scroll(statList,"强化数值表");
        statScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Visible;
        At(chartPane,statScroll,2);
        statLegend=T("",12,Muted);statLegend.Margin=M(12,0,4,0);
        var key=B(statLegend,"#171F26",Line);key.BorderThickness=M(0,1,0,0);At(chartPane,key,3);
    }
    void BeginAugments(){
        Chosen(skillButton,!relicMode);Chosen(relicButton,relicMode);SearchHint();
        scopeButton.Visibility=relicMode?Visibility.Visible:Visibility.Collapsed;
        Chosen(scopeButton,allRelics);scopeButton.Content=allRelics?"全图鉴 ✓":"全图鉴";
        scopeButton.ToolTip=allRelics?"返回"+hero.name+"的纪念品池":"跨英雄查看全部 184 件纪念品，再点一次返回";
        if(relicMode){
            IEnumerable<string> ids=allRelics?souvenirIndex.Keys.AsEnumerable():hero.Souvenirs;
            var targets=ids.Select(id=>souvenirIndex[id]).OrderBy(s=>souvenirOwners[s.id].Count()==1?0:1)
                .ThenBy(s=>s.name,StringComparer.Create(CN,false)).ToArray();
            activePool=new AugmentPool{
                skills=targets.Select(s=>new AugmentSkill{id=s.id,name=s.name,english=s.english,
                    kind=souvenirOwners[s.id].Count()==1?souvenirOwners[s.id].First().name+"专属":"通用"}).ToArray(),
                augments=targets.SelectMany(s=>db.souvenirAugments[s.id]).ToArray()
            };
        }else activePool=db.augmentPools[hero.id];
        skillIndex.Clear();skillMenu.Children.Clear();skillOptions.Clear();
        skillMenu.Children.Add(SkillChoice(null));
        foreach(var skill in activePool.skills){
            skillIndex.Add(skill.id,skill);
            skillMenu.Children.Add(SkillChoice(skill));
        }
        skillScroll.ScrollToTop();
        ResetAugmentFilters();
    }
    void ResetAugmentFilters(){
        changingAugments=true;statSearch.Clear();changingAugments=false;
        skillFilter=groupFilter="";tierFilter=-1;RenderAugments();
    }
    Button SkillChoice(AugmentSkill skill){
        string id=skill==null?"":skill.id;
        string name=skill==null?(relicMode?"全部纪念品":"全部技能"):skill.name;
        int count=activePool.augments.Count(a=>a.pool!="增幅"&&(id==""||a.skills.Contains(id)));
        var b=Btn("",()=>{
            skillFilter=id;groupFilter="";changingAugments=true;statSearch.Clear();changingAugments=false;RenderAugments();
        },name);
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=M(5,5,4,5);b.Margin=M(1,1,3,3);
        b.MinHeight=42;AutomationProperties.SetAutomationId(b,"skill."+id);
        var row=G(null,new[]{skill==null?25.0:34.0,-1,22});
        if(skill==null){
            var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse("M0 0 H8 V8 H0 Z M12 0 H20 V8 H12 Z M0 12 H8 V20 H0 Z M12 12 H20 V20 H12 Z"),Fill=C(Gold),
                Width=17,Height=17,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Margin=M(2,0)};
            At(row,icon);
        }else{
            var pic=Pic(skill.id,30,30);pic.HorizontalAlignment=HorizontalAlignment.Left;At(row,pic);
        }
        var title=Wrap(name,12,White);title.FontWeight=FontWeights.SemiBold;title.LineHeight=18;
        At(row,title,0,1);var amount=T(count.ToString(),12,Muted,true);amount.HorizontalAlignment=HorizontalAlignment.Center;At(row,amount,0,2);
        b.Tag=count;b.Content=row;skillOptions.Add(id,b);
        var info=skill==null?(relicMode?"查看范围内的全部纪念品强化":"按强化去重。双技能共用的强化，在单个技能下均可查看。"):skill.name+
            (String.IsNullOrEmpty(skill.english)?"":"  ·  "+skill.english)+(String.IsNullOrEmpty(skill.kind)?"":"  ·  "+skill.kind);
        if(skill!=null&&relicMode)info+="\n"+souvenirIndex[id].intro;
        b.ToolTip=info;AutomationProperties.SetHelpText(b,info+"，"+count+" 条强化");
        return b;
    }
    static bool Available(Augment a,int tier){
        return tier<0 || a.rows.Any(r=>r.values[tier]!="—");
    }
    bool MatchesAugment(Augment a,string q){
        if(skillFilter!=""&&!a.skills.Contains(skillFilter))return false;
        if((groupFilter!=""&&a.pool!=groupFilter)||(a.pool=="增幅"&&groupFilter!="增幅"))return false;
        if(!Available(a,tierFilter))return false;
        if(q.Length==0||Has(a.pool,q)||Has(a.id,q))return true;
        if(relicMode&&souvenirOwners[a.skills[0]].Any(h=>Has(h.name,q)||Has(h.english,q)))return true;
        if(a.skills.Any(k=>Has(skillIndex[k].name,q)||Has(skillIndex[k].english,q)||Has(skillIndex[k].kind,q)))return true;
        return a.rows.Any(r=>Has(r.label,q)||r.values.Any(v=>Has(v,q)));
    }
    void AugmentFooter(){
        if(groupFilter=="增幅"){footer.Text="森海飞霞   /   额外增幅    ·    游戏配置有定义，常规获取途径待核实，不计入技能强化总数。";return;}
        footer.Text=(allRelics?"全图鉴":hero.name)+(relicMode?"   /   纪念品强化    ":"   /   技能强化    ")+filteredAugments.Length+" / "+
            activePool.augments.Count(a=>a.pool!="增幅")+(tierFilter<0?"":"   ·   "+gradeNames[tierFilter])+
            (relicMode?"    ·    "+activePool.skills.Length+" 件纪念品":activePool.augments.Any(a=>a.skills.Length>1)?"    ·    双技能共用的强化只统计一次":"");
    }
    void RenderAugments(){
        string q=statSearch.Text.Trim();
        statPrompt.Visibility=statSearch.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        clearStatSearch.Visibility=statSearch.Text.Length>0?Visibility.Visible:Visibility.Hidden;
        filteredAugments=activePool.augments.Where(a=>MatchesAugment(a,q)).ToArray();
        var eligible=filteredAugments.SelectMany(a=>a.skills).ToLookup(id=>id);
        startOver.IsEnabled=statSearch.Text.Length>0||skillFilter!=""||groupFilter!=""||tierFilter>=0;
        startOver.Opacity=startOver.IsEnabled?1:0.55;
        foreach(var pair in skillOptions){
            var b=pair.Value;
            Chosen(b,pair.Key==skillFilter);
            b.Visibility=pair.Key==""||skillFilter!=""||eligible.Contains(pair.Key)?Visibility.Visible:Visibility.Collapsed;
            var g=(Grid)b.Content;
            ((TextBlock)g.Children[2]).Text=skillFilter!=""?b.Tag.ToString():(pair.Key==""?filteredAugments.Length:eligible[pair.Key].Count()).ToString();
            ((TextBlock)g.Children[1]).Foreground=C(pair.Key==skillFilter?Gold:White);
        }
        foreach(var pair in sourceOptions){
            var b=pair.Value;
            bool visible=activePool.augments.Any(a=>a.pool==pair.Key)&&
                (pair.Key!="常规"||activePool.augments.Any(a=>a.pool!="常规"&&a.pool!="增幅"));
            b.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
            Chosen(b,pair.Key==groupFilter);
        }
        for(int n=0;n<gradeButtons.Length;n++){
            var b=gradeButtons[n];var label=Stack(true);label.VerticalAlignment=VerticalAlignment.Center;
            var gem=new Image{Source=Picture("grade"+n),Width=18,Height=18,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
            label.Children.Add(gem);
            var t=T(gradeNames[n],12,gradeColors[n],true);t.Margin=M(2,0,0,0);label.Children.Add(t);b.Content=label;
            b.BorderBrush=tierFilter==n?C(gradeColors[n]):Brushes.Transparent;
            b.Background=tierFilter==n?C(gradeShades[n]):Brushes.Transparent;
        }
        statHeadingText.Text="强化效果   ·   "+filteredAugments.Length;
        statScroll.ScrollToTop();statList.Children.Clear();
        if(filteredAugments.Length==0){
            var empty=Stack();empty.Margin=M(17,20,0,8);empty.Children.Add(T("没有符合条件的强化",16,White,true));
            var b=CompactButton("显示全部强化",ResetAugmentFilters);b.Margin=M(0,13,0,0);
            b.HorizontalAlignment=HorizontalAlignment.Left;empty.Children.Add(b);statList.Children.Add(empty);
        }
        int seq=0;
        foreach(var group in filteredAugments.GroupBy(a=>String.Join("|",a.skills))){
            var first=group.First();
            var head=SkillGroupHeading(first,group.Count());statList.Children.Add(head);
            foreach(var a in group)statList.Children.Add(EffectBlock(a,++seq));
        }
        AugmentFooter();
    }
    Border SkillGroupHeading(Augment a,int length){
        var head=G(null,new[]{a.skills.Length*33.0+4,-1,relicMode?164:63});
        var art=Stack(true);
        foreach(var id in a.skills){
            var img=Pic(id,29,29);img.Margin=M(0,0,4,0);img.ToolTip=skillIndex[id].name;art.Children.Add(img);
        }
        At(head,art);
        var names=String.Join("  /  ",a.skills.Select(k=>skillIndex[k].name));
        var title=Wrap(names,14,White);title.LineHeight=19;title.FontWeight=FontWeights.SemiBold;At(head,title,0,1);
        var groupText=a.skills.Length>1?"共用 "+length+" 条":length+" 条";
        if(relicMode){
            var owners=souvenirOwners[a.skills[0]].Count();
            groupText=(owners==1?skillIndex[a.skills[0]].kind:owners+" 位英雄通用")+"  ·  "+groupText;
        }
        var label=T(groupText,11,Muted);
        label.HorizontalAlignment=HorizontalAlignment.Right;At(head,label,0,2);
        var bar=B(head,"#25323B",Line,0,M(12,6,12,6));bar.BorderThickness=M(0,1,0,1);
        bar.ToolTip=String.Join("\n",a.skills.Select(k=>skillIndex[k].name+"   "+skillIndex[k].english));
        if(relicMode){
            var id=a.skills[0];
            bar.ToolTip=CollectionTip(names+"\n"+souvenirIndex[id].intro+"\n可获得的英雄    "+String.Join("、",souvenirOwners[id].Select(h=>h.name))+
                (hero.Souvenirs.Contains(id)?"\n点击查看纪念品详情。":"\n当前英雄的纪念品池不含此项。"));
            if(hero.Souvenirs.Contains(id)){
                bar.Cursor=Cursors.Hand;bar.MouseLeftButtonUp+=(s,e)=>OpenRelicDetail(id);
            }
        }
        Label(bar,names);return bar;
    }
    void OpenRelicDetail(string id){
        if(!hero.Souvenirs.Contains(id))return;
        selectedSouvenir=souvenirIndex[id];
        if(Status(hero,selectedSouvenir)!=Availability.Opening)openingOnly=false;
        ToggleSouvenirs(true);
        tiles[selectedSouvenir].BringIntoView();
    }
    void SouvenirValues(Souvenir s){
        var set=db.souvenirAugments[s.id];
        var block=Stack();
        var bar=G(null,new[]{-1.0,91});bar.Margin=M(0,0,0,6);
        At(bar,T("纪念品强化  ·  "+set.Length,13,White,true));
        var go=CompactButton("强化百科  ›",()=>FocusRelic(s));
        Label(go,"查看纪念品强化");go.Padding=M(4,2,4,2);go.MinHeight=26;At(bar,go,0,1);block.Children.Add(bar);
        var cols=G(null,new[]{-1.0,-1,-1,-1,-1});
        for(int j=0;j<gradeNames.Length;j++){
            var text=T(gradeNames[j],12,gradeColors[j],true);text.HorizontalAlignment=HorizontalAlignment.Center;
            At(cols,text,0,j);
        }
        block.Children.Add(cols);
        int ix=0;
        foreach(var a in set){
            ix++;
            foreach(var row in a.rows){
                var label=Wrap((set.Length==1?"":ix+"   ")+row.label,12,Muted);
                label.Margin=M(2,7,0,2);block.Children.Add(label);
                var vals=G(null,new[]{-1.0,-1,-1,-1,-1});
                for(int j=0;j<gradeNames.Length;j++){
                    var val=row.values[j];
                    var text=T(val,12,val=="—"?Soft:gradeColors[j],true);
                    var view=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=text,HorizontalAlignment=HorizontalAlignment.Center};
                    view.Margin=M(1,0,1,0);At(vals,view,0,j);
                }
                block.Children.Add(vals);
            }
        }
        var note=Wrap("— 无加成     ≈ 远古推算值",11,Soft);
        note.Margin=M(1,7,0,0);note.ToolTip=set[0].note;block.Children.Add(note);
        var frame=B(block,"#16202A",Line,5,M(8,7,8,7));frame.Margin=M(0,0,0,10);detail.Children.Add(frame);
    }
    Border EffectBlock(Augment a,int ordinal){
        var outer=ValueGrid();
        var number=Stack();number.VerticalAlignment=VerticalAlignment.Center;
        var n=T(ordinal.ToString("00"),11,Soft,true);n.HorizontalAlignment=HorizontalAlignment.Center;number.Children.Add(n);
        if(!relicMode&&a.pool!="常规"){
            var tag=T(a.pool,10,a.pool=="神杖"?"#A9C4FF":a.pool=="魔晶"?Teal:Gold,true);
            tag.HorizontalAlignment=HorizontalAlignment.Center;number.Children.Add(tag);
        }
        number.Width=36;number.HorizontalAlignment=HorizontalAlignment.Left;At(outer,number);
        if(tierFilter>=0)At(outer,new Border{Background=C(gradeShades[tierFilter])},0,tierFilter+1);
        var rows=ValueGrid();
        for(int i=0;i<a.rows.Length;i++){
            var row=a.rows[i];
            rows.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            var caption=Wrap(row.label,13,"#E4E9ED");caption.LineHeight=18;
            caption.Margin=M(36,3,5,3);At(rows,caption,i);
            for(int j=0;j<gradeNames.Length;j++){
                var val=row.values[j];
                var value=T(val,13,val=="—"?"#637382":gradeColors[j],val!="—");
                value.HorizontalAlignment=HorizontalAlignment.Center;
                value.TextTrimming=TextTrimming.None;
                var view=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=value,Margin=M(2,2,2,2),HorizontalAlignment=HorizontalAlignment.Center};
                view.VerticalAlignment=VerticalAlignment.Center;
                At(rows,view,i,j+1);
                AutomationProperties.SetName(value,gradeNames[j]+" "+row.label+" "+val);
            }
        }
        rows.Margin=M(0,5,0,5);rows.MinHeight=25;
        At(outer,rows);Grid.SetColumnSpan(rows,gradeNames.Length+1);
        var box=B(outer,ordinal%2==0?"#1C252D":"#192129","#303C46");box.BorderThickness=M(0,0,0,1);
        string name=String.Join(" / ",a.skills.Select(k=>skillIndex[k].name));
        string tip=name+"  ·  "+a.pool+"强化";
        if(!String.IsNullOrWhiteSpace(a.note))tip+="\n"+a.note;
        if(a.skills.Length>1)tip+="\n这条强化会同时作用于以上技能。";
        if(a.rows.Length>1)tip+="\n以下效果同时生效。";
        tip+="\n普通   /   罕见   /   稀有   /   传说   /   远古\n"+String.Join("\n",a.rows.Select(r=>r.label+"     "+String.Join("   /   ",r.values)));
        box.ToolTip=CollectionTip(tip);
        box.Tag=a;AutomationProperties.SetAutomationId(box,"affix."+a.id);Label(box,tip);
        return box;
    }
}
}
