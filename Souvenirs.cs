using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;

namespace MidwayAtlas {
public class Souvenir {
    public string id {get;set;}
    public string name {get;set;}
    public string english {get;set;}
    public string intro {get;set;}
    public bool excluded {get;set;}
    public string restriction {get;set;}
    public Dictionary<string,string> openingNotes {get;set;}
}
public partial class Atlas {
    Dictionary<string,Souvenir> souvenirIndex;
    ILookup<string,Hero> souvenirOwners;
    bool showSouvenirs,openingOnly;
    bool souvenirView {get{return heroesMode && hero!=null && showSouvenirs;}}
    enum Availability { Opening, Later, Unverified }
    Souvenir selectedSouvenir;
    Button equipTab,souvenirTab,onlyButton,resetFilter;
    TextBox souvenirSearch;
    TextBlock heroMeta,filterHint;
    Border souvenirPane;
    ScrollViewer souvenirScroll;
    StackPanel souvenirList;
    readonly Dictionary<Souvenir,Button> tiles=new Dictionary<Souvenir,Button>();
    const string Amber="#E6BB81";
    static string OpeningNote(Hero h,Souvenir s){
        string note;
        return !s.excluded&&s.openingNotes!=null&&s.openingNotes.TryGetValue(h.id,out note)&&!String.IsNullOrWhiteSpace(note)?note:null;
    }
    static Availability Status(Hero h,Souvenir s) {
        if(s.excluded)return Availability.Later;
        if(OpeningNote(h,s)!=null)return Availability.Opening;
        if(!String.IsNullOrEmpty(s.restriction)&&s.restriction!=h.attack)return Availability.Unverified;
        return Availability.Opening;
    }
    static string StatusText(Availability a){
        return a==Availability.Opening?"开局可刷":a==Availability.Later?"开局不出":"其他候选";
    }
    static string OpeningLabel(Hero h,Souvenir s){
        return StatusText(Status(h,s));
    }
    static string Tone(Availability a){
        return a==Availability.Opening?Teal:a==Availability.Later?Amber:"#BDB7F1";
    }
    string PoolName(Hero h,Souvenir s) {
        if(souvenirOwners[s.id].Count()==1)return "英雄专属";
        return h.mainPool.Contains(s.id)?"共享主池":"补充池";
    }
    static void TabStyle(Button b,bool on) {
        b.Background=C(on?"#40372C":"#182128");
        b.BorderBrush=C(on?"#927446":"#415059");
        b.Foreground=C(on?Gold:Muted);
        b.FontWeight=on?FontWeights.SemiBold:FontWeights.Normal;
        b.Padding=M(12,5,12,5);
    }
    // An exclusion is shared only if the item exists in every hero's pool.
    bool LaterForEveryone(Souvenir s) {
        return s.excluded && souvenirOwners[s.id].Count()==db.heroes.Length;
    }
    string LaterRule() {
        var shared=db.souvenirs.Where(LaterForEveryone).Select(s=>s.name).ToArray();
        return shared.Length==0?"":"全部 "+db.heroes.Length+" 位英雄开局都刷不到「"+String.Join("」和「",shared)+"」，后续关卡可刷。";
    }
    void HeroHeader(StackPanel target) {
        var title=Stack(true);
        title.Children.Add(T(hero.name,26,White,true));
        var trait=Pill(hero.attr+"  ·  "+hero.attack,"#BFDADE","#34454C");trait.Margin=M(12,2,0,0);title.Children.Add(trait);
        heroMeta=T(hero.english,12,Muted);heroMeta.Margin=M(11,2,0,0);title.Children.Add(heroMeta);
        target.Children.Add(title);
        var choices=Stack(true);choices.Margin=M(0,9,0,0);
        equipTab=Btn("装备池",()=>ToggleSouvenirs(false),"装备池");
        souvenirTab=Btn("纪念品池",()=>ToggleSouvenirs(true),"纪念品池");
        augmentTab=Btn("强化百科",OpenAugments,"强化百科");
        TabStyle(equipTab,!souvenirView&&!augmentView);TabStyle(souvenirTab,souvenirView);TabStyle(augmentTab,augmentView);
        augmentTab.Margin=M(7,0,0,0);
        augmentTab.ToolTip="查询技能、纪念品与其他强化。其他类包含通用装备、邪异·负面和事件 NPC。";
        souvenirTab.Margin=M(7,0,0,0);
        choices.Children.Add(equipTab);choices.Children.Add(souvenirTab);choices.Children.Add(augmentTab);target.Children.Add(choices);
    }
    void ToggleSouvenirs(bool state) {
        if(hero==null||(!showAugments&&showSouvenirs==state))return;
        if(state&&augmentView&&relicMode&&hero.Souvenirs.Contains(skillFilter)){
            selectedSouvenir=souvenirIndex[skillFilter];
            if(Status(hero,selectedSouvenir)!=Availability.Opening)openingOnly=false;
        }
        showAugments=false;relicMode=false;allRelics=false;
        showSouvenirs=state;
        RenderContext();MarkCurrent();RenderDetail();
        if(state&&selectedSouvenir!=null&&tiles.ContainsKey(selectedSouvenir))tiles[selectedSouvenir].BringIntoView();
    }
    void BuildSouvenirPane() {
        var area=G(new[]{49.0,-1});area.Margin=M(9,0,6,5);
        souvenirPane=B(area,Side,Line,7);souvenirPane.Visibility=Visibility.Collapsed;
        At(columns,souvenirPane);
        var controls=G(null,new[]{-1.0,9,114});controls.Margin=M(3,1,6,0);At(area,controls);
        var search=G(null,new[]{-1.0,22});search.Margin=M(9,0,3,0);
        filterHint=T("搜索纪念品或效果",12,Soft);filterHint.IsHitTestVisible=false;At(search,filterHint);
        souvenirSearch=new TextBox{FontSize=13,Background=Brushes.Transparent,Foreground=C(White),
            BorderThickness=M(),CaretBrush=C(Gold),Padding=M(),VerticalContentAlignment=VerticalAlignment.Center};
        Label(souvenirSearch,"池内搜索");At(search,souvenirSearch);
        resetFilter=Btn("×",()=>{souvenirSearch.Clear();souvenirSearch.Focus();},"清空池内搜索");
        resetFilter.Background=Brushes.Transparent;resetFilter.BorderThickness=M();resetFilter.Padding=M();resetFilter.MinHeight=22;
        At(search,resetFilter,0,1);
        var field=B(search,"#11181F",Line,5);field.Height=31;At(controls,field);
        onlyButton=Btn("只看开局",()=>{openingOnly=!openingOnly;RefreshSouvenirs();},"只看开局");
        onlyButton.ToolTip="只显示开局三选一的候选，再次点击恢复全部。\n"+LaterRule();
        At(controls,onlyButton,0,2);
        souvenirSearch.TextChanged+=(s,e)=>{if(!updating && souvenirView)RefreshSouvenirs();};
        souvenirList=Stack();Label(souvenirList,"纪念品候选");
        souvenirScroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
           HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=souvenirList};
        Label(souvenirScroll,"纪念品网格");
        souvenirList.SizeChanged+=(s,e)=>ResizeTiles();
        At(area,souvenirScroll,1);
    }
    void ResizeTiles(){
        int count=Math.Min(8,Math.Max(2,(int)(souvenirList.ActualWidth/145)));
        foreach(var grid in souvenirList.Children.OfType<UniformGrid>())
            if(grid.Columns!=count)grid.Columns=count;
    }
    void RefreshSouvenirs(){
        souvenirScroll.ScrollToTop();FillSouvenirs();RenderDetail();
    }
    void FillSouvenirs() {
        tiles.Clear();souvenirList.Children.Clear();
        var q=souvenirSearch.Text.Trim();
        filterHint.Visibility=souvenirSearch.Text.Length==0?Visibility.Visible:Visibility.Hidden;
        resetFilter.Visibility=souvenirSearch.Text.Length==0?Visibility.Hidden:Visibility.Visible;
        var all=hero.Souvenirs.Select(k=>souvenirIndex[k]).ToList();
        int opening=all.Count(s=>Status(hero,s)==Availability.Opening);
        onlyButton.Content=(openingOnly?"✓ ":"")+"只看开局  "+opening;
        TabStyle(onlyButton,openingOnly);onlyButton.FontSize=12;onlyButton.Padding=M(3,5,3,5);
        var matches=all.Where(s=>Has(s.name,q)||Has(s.english,q)||Has(s.intro,q)||
            Has(PoolName(hero,s),q)||Has(OpeningLabel(hero,s),q)).ToList();
        var visible=matches.Where(s=>!openingOnly||Status(hero,s)==Availability.Opening)
            .OrderBy(s=>Status(hero,s)).ThenBy(s=>souvenirOwners[s.id].Count()==1?0:1)
            .ThenBy(s=>s.name,StringComparer.Create(CN,false)).ToList();
        if(!visible.Contains(selectedSouvenir))selectedSouvenir=visible.FirstOrDefault();
        foreach(var group in visible.GroupBy(s=>Status(hero,s))){
            var status=group.Key;
            var head=G(null,new[]{132.0,-1});head.Margin=M(4,3,6,5);
            var tag=T(StatusText(status)+"  ·  "+group.Count(),13,Tone(status),true);
            At(head,tag);
            string hint=status==Availability.Opening?"金色边框图标为英雄专属":status==Availability.Later?
                (group.All(LaterForEveryone)?"所有英雄开局均不出":"可在后续关卡获得"):"与英雄攻击类型不符";
            var description=T(hint,11,Muted);description.HorizontalAlignment=HorizontalAlignment.Right;At(head,description,0,1);
            souvenirList.Children.Add(head);
            var grid=new UniformGrid{Columns=4,Margin=M(0,0,2,4)};
            foreach(var entry in group){
                var s=entry;
                var b=Btn("",()=>PickSouvenir(s),s.name);b.Tag=s;
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                b.Margin=M(2,1,2,2);b.Padding=M(4,3,3,3);b.MinHeight=36;
                var inner=G(null,new[]{36.0,-1});
                var icon=Pic(s.id,32,27);icon.HorizontalAlignment=HorizontalAlignment.Left;
                if(souvenirOwners[s.id].Count()==1){icon.BorderBrush=C(Gold);icon.BorderThickness=M(1.5,1.5,1.5,1.5);}
                DrawCollectedIcon(icon,s.id);At(inner,icon);
                var name=Wrap(s.name,12,White);name.LineHeight=15;At(inner,name,0,1);b.Content=inner;
                var info=StatusText(status)+"  ·  "+PoolName(hero,s)+"\n"+s.intro;
                b.ToolTip=new ToolTip{Content=Wrap(s.name+"    "+info,13,White),MaxWidth=335,Background=C(Panel),BorderBrush=C(Line),Padding=M(10,7,10,7)};
                AutomationProperties.SetAutomationId(b,"souvenir."+s.id);
                AutomationProperties.SetHelpText(b,info);
                grid.Children.Add(b);tiles[s]=b;StyleTile(s);
            }
            souvenirList.Children.Add(grid);
        }
        if(tiles.Count==0){
            bool filtered=openingOnly&&matches.Count>0;
            string info=filtered?"有 "+matches.Count+" 件符合搜索条件，已被「只看开局」隐藏。":"没有匹配的纪念品。可修改关键词或恢复全部候选。";
            if(filtered&&matches.All(LaterForEveryone))info+="\n"+LaterRule();
            var empty=Wrap(info,13);empty.Margin=M(8,18,6,12);souvenirList.Children.Add(empty);
            var b=Btn(filtered?"保留搜索，显示匹配项":"恢复全部候选",()=>{
                openingOnly=false;
                if(!filtered&&souvenirSearch.Text.Length!=0)souvenirSearch.Clear();
                else RefreshSouvenirs();
            });
            b.HorizontalAlignment=HorizontalAlignment.Left;b.Margin=M(8,0);souvenirList.Children.Add(b);
        }
        ResizeTiles();
    }
    void StyleTile(Souvenir s){
        Button b;if(s==null||!tiles.TryGetValue(s,out b))return;
        bool active=selectedSouvenir==s;
        b.Background=C(active?"#243B3D":"#202931");
        b.BorderBrush=C(active?Tone(Status(hero,s)):"#2C3741");
    }
    void PickSouvenir(Souvenir s){
        var prior=selectedSouvenir;selectedSouvenir=s;StyleTile(prior);StyleTile(s);RenderDetail();
    }
    void OpenSouvenirHero(Hero h,Souvenir s){
        if(hero==h)return;
        if(Status(h,s)!=Availability.Opening)openingOnly=false;
        Switch(Page.Hero,h.name);PickSouvenir(s);tiles[s].BringIntoView();
    }
    void SouvenirDetail(){
        var s=selectedSouvenir;
        var groups=hero.Souvenirs.Select(k=>Status(hero,souvenirIndex[k])).GroupBy(a=>a).OrderBy(g=>g.Key);
        footer.Text=hero.name+"   /   "+hero.Souvenirs.Count()+" 件纪念品     ·     "+String.Join("     ",groups.Select(g=>StatusText(g.Key)+" "+g.Count()));
        if(s==null){
            detail.Children.Add(T(hero.name+"的纪念品池",16,White,true));
            var scope=Wrap("当前只搜索"+hero.name+"可获得的 "+hero.Souvenirs.Count()+" 件纪念品。可按中英文名或效果查找。",13);
            scope.Margin=M(0,8,0,0);detail.Children.Add(scope);
            if(openingOnly){
                detail.Children.Add(Section("开局三选一"));
                detail.Children.Add(Wrap("开局提供 1 个英雄专属选项和 2 个非专属选项。主池与补充池均参与抽取。",13));
            }
            return;
        }
        var status=Status(hero,s);
        var header=G(null,new[]{62.0,-1});
        var icon=Pic(s.id,54,46);icon.HorizontalAlignment=HorizontalAlignment.Left;At(header,icon);
        var titles=Stack();
        var name=Wrap(s.name,s.name.Length>=9?16:18,White);name.FontWeight=FontWeights.SemiBold;name.LineHeight=24;titles.Children.Add(name);
        var en=Wrap(s.english,11,Muted);titles.Children.Add(en);At(header,titles,0,1);detail.Children.Add(header);
        var badges=new WrapPanel{Margin=M(0,12,0,3)};
        var badge=Pill(StatusText(status),Tone(status),status==Availability.Opening?"#223E3A":status==Availability.Later?"#403326":"#343249");
        badge.Margin=M(0,0,6,4);badges.Children.Add(badge);
        var poolBadge=Pill(PoolName(hero,s),Gold);poolBadge.Margin=M(0,0,6,4);badges.Children.Add(poolBadge);
        if(!String.IsNullOrEmpty(s.restriction))badges.Children.Add(Pill(s.restriction+"标签",Muted,"#293641"));
        detail.Children.Add(badges);
        AddCollectionMark(s.id);
        var desc=Wrap(s.intro,14,White);desc.Margin=M(0,2,0,12);detail.Children.Add(desc);
        string why;
        if(status==Availability.Later)why=LaterForEveryone(s)?
            "全部 "+db.heroes.Length+" 位英雄的开局三选一都不会出现这件纪念品，后续关卡均可获得。":
            "这件纪念品不参与开局三选一，后续仍有机会获得。";
        else if(status==Availability.Unverified)why=hero.name+"的初始攻击类型为"+hero.attack+"，这件纪念品带有"+s.restriction+"标签。";
        else if(!String.IsNullOrEmpty(s.restriction)&&s.restriction!=hero.attack)why=hero.name+"的初始攻击类型为"+hero.attack+"，开局三选一仍有机会抽到"+s.name+"。";
        else if(souvenirOwners[s.id].Count()==1)why="开局三选一有一个英雄专属选项，"+hero.name+"的 "+hero.mainPool.Count(k=>souvenirOwners[k].Count()==1)+" 件专属纪念品都有机会入选。";
        else why="这件纪念品可以出现在开局三选一的非专属选项中。主池与补充池都会参与抽取。";
        SouvenirValues(s);
        detail.Children.Add(B(Wrap(why,12,Muted),"#141D24","#303E49",5,M(10,7,10,7)));
        Portraits("可获得这件纪念品的英雄",souvenirOwners[s.id],h=>OpenSouvenirHero(h,s));
    }
    void SouvenirNotes(StackPanel p){
        p.Children.Add(Section("纪念品与开局三选一"));
        var counts=db.heroes.SelectMany(h=>h.Souvenirs.Select(k=>Status(h,souvenirIndex[k]))).ToArray();
        var excluded=String.Join("、",db.souvenirs.Where(s=>s.excluded&&!LaterForEveryone(s)).Select(s=>s.name));
        foreach(string s in new[]{db.heroes.Length+" 位英雄的主池与补充池共收录 "+db.souvenirs.Length+" 件纪念品。选中英雄，点击纪念品池可查看分组，输入名称或效果可搜索。点头像可对比其他英雄。",
            "在纪念品详情中查看五档强化数值。点击「强化百科」可按品质筛选。",
            "开局会提供一个英雄专属选项，其余为非专属。两种池子都能参与抽取。"+LaterRule()+(excluded.Length==0?"":excluded+"不参与开局。"),
            "共 "+counts.Length+" 组英雄与纪念品搭配。"+String.Join("，",counts.GroupBy(a=>a).OrderBy(g=>g.Key).Select(g=>StatusText(g.Key)+" "+g.Count()+" 组"))+"。",
            "近战和远程标签不决定能否在开局抽到。查看某位英雄的候选时，请点「只看开局」。限时特卖和特殊事件另计。"}){
            var t=Wrap(s,13);t.Margin=M(0,0,0,6);p.Children.Add(t);
        }
        var prefix="https://github.com/SteamTracking/GameTracking-Dota2/blob/"+db.commit+"/";
        var urls=new WrapPanel();
        urls.Children.Add(Chip("纪念品配置 ↗",()=>OpenLink(prefix+"game/dota_addons/dark_carnival/scripts/npc/npc_items_relics.txt#L645")));
        urls.Children.Add(Chip("候选规则 ↗",()=>OpenLink(prefix+"DumpSource2/schemas/client/CDOTADarkCarnivalHeroItemPoolDefinition.h#L11-L14")));
        urls.Children.Add(Chip("专属选项 ↗",()=>OpenLink(prefix+"DumpSource2/convars.txt#L3643-L3644")));
        p.Children.Add(urls);
    }
}
}
