using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;

namespace MidwayAtlas {
public partial class Atlas {
    string Category(Item i) {
        switch (i.kind) {
            case "antique": return "古董";
            case "gear": return "普通成装";
            case "relicPart": return "古董中间件";
            default: return i.routes.Length==0?"基础散件":"合成散件";
        }
    }
    static TextBlock Section(string title) {
        var t=T(title,15,White,true);t.Margin=M(0,15,0,7);return t;
    }
    Button Chip(string text, Action action){
        var b=Btn(text,action);b.MinHeight=27;b.FontSize=12;b.Padding=M(8,4,8,4);b.Margin=M(0,0,6,6);return b;
    }
    // All transitive products are discoverable, even when a hero's shop omits one.
    // Keep only the shortest path to each final product to avoid duplicate tiles.
    Dictionary<Item,string> UpgradePaths(Item part){
        var seen=new HashSet<string>{part.id};
        var paths=new Dictionary<Item,string>();var queue=new Queue<Item>();
        queue.Enqueue(part);
        while(queue.Count!=0){
            var s=queue.Dequeue();
            foreach(var dest in parents[s.id]){
                if(!seen.Add(dest.id))continue;
                paths[dest]=(s==part?part.name:paths[s])+" → "+dest.name;
                queue.Enqueue(dest);
            }
        }
        return paths;
    }
    bool InPool(Item i){return hero!=null && hero.Has(i.id);}
    void RenderTargets(string title, IEnumerable<Item> targets,Dictionary<Item,string> paths){
        var items=targets.OrderBy(i=>InPool(i)?0:1).ThenBy(i=>i.Final?0:1).ThenBy(i=>i.name,StringComparer.Create(CN,false)).ToArray();
        if(items.Length==0)return;
        detail.Children.Add(Section(title+"   ·   "+items.Length));
        var list=new WrapPanel();Label(list,title);
        foreach(var item in items){
            var dest=item;var b=Btn("",()=>DetailJump(dest),"合成"+dest.name);
            var line=Stack(true);line.Children.Add(Pic(dest.id,31,23));
            var t=T(dest.name,13,InPool(dest)?Teal:White,true);t.Margin=M(6,0,2,0);line.Children.Add(t);
            if(InPool(dest)){var m=T("✓",12,Teal,true);m.Margin=M(3,0,1,0);line.Children.Add(m);}
            b.Padding=M(5,4,6,4);b.Content=line;b.Tag=dest;b.Margin=M(0,0,6,6);b.ToolTip=paths[dest];
            AutomationProperties.SetHelpText(b,paths[dest]);list.Children.Add(b);
        }
        detail.Children.Add(list);
    }
    void Upgrades(Item i) {
        if(parents[i.id].Count==0)return;
        var paths=UpgradePaths(i);
        RenderTargets("可直接合成",parents[i.id],paths);
        RenderTargets("经其他散件可合成",paths.Keys.Where(p=>p.Final && !parents[i.id].Contains(p)),paths);
        if(hero!=null&&paths.Keys.Any(InPool)){
            detail.Children.Add(Wrap("✓ 表示在"+hero.name+"的候选池中。悬停可查看合成路径。",12,Teal));
        }else if(paths.Keys.Any(p=>p.Final && !parents[i.id].Contains(p))){
            detail.Children.Add(Wrap("悬停查看合成路径，点击装备查看完整配方。",12,Muted));
        }
    }
    void Describe(Item i){
        if(history.Count!=0){
            var bar=Stack(true);var back=Chip("‹  返回"+history.Peek().Item1.name,Back);back.ToolTip="返回上一件装备  ·  Backspace";
            bar.Children.Add(back);
            if(history.Count>1){var home=Chip("回到起点",()=>{if(history.Count==0)return;var first=history.Last();history.Clear();current=first.Item1;MarkCurrent();RenderDetail();detailScroll.ScrollToVerticalOffset(first.Item2);});bar.Children.Add(home);}
            bar.Margin=M(0,0,0,3);detail.Children.Add(bar);
        }
        var top=G(null,new[]{70.0,-1,85});
        var icon=Pic(i.id,58,44);icon.HorizontalAlignment=HorizontalAlignment.Left;At(top,icon);
        var heading=Stack();
        heading.Children.Add(T(Category(i),11,i.kind=="antique"?Gold:Teal,true));
        var name=Wrap(i.name,21,White);name.FontWeight=FontWeights.SemiBold;name.LineHeight=28;heading.Children.Add(name);heading.Children.Add(T(i.english,11,Muted));At(top,heading,0,1);
        var price=Stack();price.VerticalAlignment=VerticalAlignment.Center;price.HorizontalAlignment=HorizontalAlignment.Right;
        var cap=T("物品标价",11,Muted);cap.HorizontalAlignment=HorizontalAlignment.Right;price.Children.Add(cap);
        var cost=T(N(i.cost)+" 金",15,Gold,true);cost.HorizontalAlignment=HorizontalAlignment.Right;price.Children.Add(cost);At(top,price,0,2);
        detail.Children.Add(top);
        if(i.kind=="antique"||i.kind=="relicPart")AddCollectionMark(i.id);
        if(hero!=null && i.Final && !InPool(i)){
            var tip=Wrap("此项未列入"+hero.name+"的"+Category(i)+"候选池。",12,Gold);tip.Margin=M(0,8);detail.Children.Add(tip);
        }
        if(i.stats!=null && i.stats.Length>0){
            var attributes=new WrapPanel{Margin=M(0,10,0,0)};
            foreach(var s in i.stats){var p=Pill(s,"#ABD7CE","#23393B");p.Margin=M(0,0,5,4);attributes.Children.Add(p);}
            detail.Children.Add(attributes);
        }
        var description=Wrap(i.intro,13,"#D3DCE4");description.Margin=M(0,5,0,0);Label(description,"装备介绍");detail.Children.Add(description);
    }
    void Recipes(Item item) {
        if(item.routes.Length==0){
            if(item.Final)detail.Children.Add(Wrap("此装备无需合成。",12,Muted));
            return;
        }
        var header=G(null,new[]{-1.0,108});header.Margin=M(0,14,0,6);
        At(header,T("合成散件"+(item.routes.Length>1?"   ·   "+item.routes.Length+" 选 1":""),15,White,true));
        var note=T("点击散件查去向",11,Muted);note.HorizontalAlignment=HorizontalAlignment.Right;At(header,note,0,1);
        detail.Children.Add(header);
        for(int n=0;n<item.routes.Length;n++)RenderRoute(item,item.routes[n],n);
        if(!String.IsNullOrWhiteSpace(item.note)){
            var extra=Wrap(item.note,12,Muted);extra.Margin=M(0,1,0,3);detail.Children.Add(extra);
        }
    }
    void RenderDetail(){
        detail.Children.Clear();detailScroll.ScrollToTop();
        if(augmentView){AugmentFooter();return;}
        if(souvenirView){SouvenirDetail();return;}
        if(current==null){
            var p=Stack();p.Margin=M(12,30,0,0);p.Children.Add(T("没有匹配结果",21,White,true));
            p.Children.Add(Wrap("换个关键词，或清空搜索查看完整目录。",14));
            var b=Btn("清空搜索",()=>query.Clear());b.HorizontalAlignment=HorizontalAlignment.Left;b.Margin=M(0,16);p.Children.Add(b);detail.Children.Add(p);footer.Text="离线资料库   ·   未找到匹配条目";return;
        }
        var i=current;
        Describe(i);
        bool viaIngredient=history.Count!=0 && parents[i.id].Contains(history.Peek().Item1);
        if(!i.Final||viaIngredient){Upgrades(i);Recipes(i);}else{Recipes(i);Upgrades(i);}
        if(i.Final){
            Portraits(i.kind=="antique"?"可出这件古董的英雄":"普通商店可刷出的英雄",db.heroes.Where(h=>h.Has(i.id)),h=>OpenHero(h,i));
        }
        footer.Text=hero!=null?"候选池   /   "+hero.name+"     ·     普通商店与限时特卖分开统计":
                   "离线资料库   /   "+db.heroes.Length+" 位英雄    ·    "+db.items.Length+" 件装备与散件    ·    "+db.items.Sum(x=>x.routes.Length)+" 条合成路线";
    }
    void RenderRoute(Item i,Route r,int k){
        var lines=Stack();var card=B(lines,"#151C22","#303D47",6,M(9,6,9,6));card.Margin=M(0,0,0,7);detail.Children.Add(card);
        if(i.routes.Length>1){var label=T("路线 "+(k+1).ToString("00"),11,Gold,true);label.Margin=M(4,1,0,3);lines.Children.Add(label);}
        foreach(var p in r.ingredients){
            var dest=index[p.id];var grid=G(null,new[]{37.0,-1,24,67});
            var icon=Pic(p.id,31,23);icon.HorizontalAlignment=HorizontalAlignment.Left;At(grid,icon);
            var name=Wrap(dest.name+"  ›",13,Teal);name.FontWeight=FontWeights.SemiBold;name.LineHeight=19;At(grid,name,0,1);
            var qty=T("×"+p.qty,12,Muted);qty.HorizontalAlignment=HorizontalAlignment.Right;At(grid,qty,0,2);
            var value=T(N(p.cost*p.qty)+" 金",12,White);value.HorizontalAlignment=HorizontalAlignment.Right;At(grid,value,0,3);
            var b=Btn("",()=>DetailJump(dest),"查看"+dest.name+"详情");b.Content=grid;b.Tag=dest;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Background=Brushes.Transparent;
            b.BorderBrush=Brushes.Transparent;b.Padding=M(3,4,3,4);b.ToolTip=dest.name+"  ·  "+N(p.cost)+" 金/件\n"+dest.intro+"\n点击查看合成去向";
            AutomationProperties.SetHelpText(b,dest.name+"，"+p.qty+" 件，查看合成去向");lines.Children.Add(b);
        }
        var rule=B(null,"#2C3943");rule.Height=1;rule.Margin=M(3,4,3,5);lines.Children.Add(rule);
        var end=G(null,new[]{-1.0,110});end.Margin=M(4,0,4,2);
        var charge=Wrap(r.scroll==0?"无需卷轴":(i.name=="魔鬼意志"||i.name=="冥灵书"?"专用卷轴  ":"卷轴  ")+N(r.scroll)+" 金",12,Muted);At(end,charge);
        var total=T("合计  "+N(r.total)+" 金",13,Gold,true);total.HorizontalAlignment=HorizontalAlignment.Right;At(end,total,0,1);lines.Children.Add(end);
    }
    Grid aboutPane;
    ScrollViewer aboutScroll;
    bool AboutOpen {get{return aboutPane!=null && aboutPane.Visibility==Visibility.Visible;}}
    void CloseAbout(){
        RestorePage(aboutPane);
        aboutButton.Focus();
    }
    void About(){
        if(AboutOpen){CloseAbout();return;}
        if(aboutPane==null)BuildAbout();
        EnterTool(aboutPane,"资料说明   ·   按 Esc 返回，或用顶部按钮切换页面");
        UpdateHeader();
        aboutScroll.ScrollToTop();aboutScroll.Focus();
    }
    void BuildAbout(){
        aboutPane=G();aboutPane.Margin=M(17,14,17,14);aboutPane.MaxWidth=860;
        aboutPane.Visibility=Visibility.Collapsed;At(root,aboutPane,1);
        var p=Stack();p.Margin=M(23,18,18,22);p.Children.Add(T("迷乱奇境手册  /  资料说明",22,White,true));
        var a=T("离线版 "+AppVersion+"    /    客户端 Build "+db.build+"    /    "+db.verified,12,Gold,true);a.Margin=M(0,4,0,8);p.Children.Add(a);
        p.Children.Add(Section("本局英雄"));
        p.Children.Add(Wrap("进入对局后，在英雄目录右侧点「本局英雄」。手册会切到 Dota 2，读取左上方的四个英雄头像。点头像切换英雄，点卡片下方的古董、成装或纪念品可直接查看相应候选。头像等宽时按原顺序显示，有放大头像时会标出「自己」。",13));
        p.Children.Add(Wrap("在游戏中也可按 Ctrl + Alt + F7，识别后切回手册查看。若未能自动切换窗口，请手动切回游戏，或从按钮旁的下拉菜单导入、粘贴完整游戏截图。用「调整阵容」补选和纠正，点「全部英雄」返回目录。结果只保留到手册关闭。识别在本机完成，不写入收集进度。",13));
        p.Children.Add(Section("收集进度与截图识别"));
        p.Children.Add(Wrap("截取完整浮窗或全部彩色和灰色图标。古董支持 12 至 15 列，英雄末行 1 位，纪念品末行 4 个。按 Ctrl+V 粘贴或选择图片。核对金边项目后补勾或同步，Ctrl+Z 可撤销。新截图识别失败时会保留上一张预览和手动勾选。英雄通关进度与物品收集独立记录。",13));
        p.Children.Add(Section("神秘洗牌  ·  实验功能"));
        p.Children.Add(Wrap(ShuffleFullscreenNotice,13,Gold));
        p.Children.Add(Wrap("在亮奖前点击「开始识别」，或在洗牌页按 Ctrl + Alt + F8。切换手册页面会保留进度。切出游戏时隐藏标记，切回后自动继续，已落定的标记会恢复并保留到洗牌结束。再次按快捷键或点击「停止识别」可提前结束。仅分析前台 Dota 2 画面。青蓝圈代表属性书，红圈代表额外生命，黄圈代表 500 金币。虚线圈和问号表示推测，漏看的换位可能导致误标或留空。实时辅助存在账号风险。",13));
        p.Children.Add(Chip("功能思路参考 · DotaHelper ↗",()=>OpenLink("https://github.com/beanbo/DotaHelper")));
        p.Children.Add(Section("强化模拟"));
        p.Children.Add(Wrap("按 Ctrl+M 或点顶栏「强化模拟」。在左上角选择英雄，点物品栏空格选装备，双击已有装备可换装，右击可卸下。点右下角「选择纪念品」。点「选择强化」选品级，再到「所有强化」点孔镶嵌。悬停已装孔看实际强化，空孔看预览。点高亮的「当前所选」换强化，右击取消选择。",13));
        p.Children.Add(Wrap("「本件」和「全身」可以一次填满多个孔。「单孔」可连续镶嵌。「清空所有强化」只取下强化和邪异，能整批撤销。多个增幅只在同件装备上相加。点右上方「说明」可查看操作方法，点「模拟条件」设置命中、层数、目标和面板数值。",13));
        p.Children.Add(Wrap("模拟使用手册的基础数值与配方。技能伤害按减免前数值展示，条件效果按选项计算。每位英雄单独保存到 %LOCALAPPDATA%\\MidwayAtlas\\simulations，与收集进度分开。",13));
        p.Children.Add(Section("强化百科"));
        var skillPools=db.heroes.Select(h=>db.augmentPools[h.id]).ToArray();
        int skillCount=skillPools.Sum(pool=>pool.skills.Length);
        int skillUpgrades=skillPools.Sum(pool=>pool.augments.Count(entry=>entry.pool!="增幅"));
        int relicUpgrades=db.souvenirAugments.Values.Sum(entries=>entries.Length);
        p.Children.Add(Wrap("选择英雄，打开强化百科，切换「技能」「纪念品」或「其他」。共 "+skillCount+" 个技能、"+skillUpgrades+" 条技能强化、"+relicUpgrades+" 条纪念品强化。点品质列筛选，重复点击取消。每个编号表示一条强化。魔晶与神杖标签取自游戏配置。",13));
        p.Children.Add(Wrap("通用纪念品指多位英雄共享的纪念品。默认仅显示当前英雄池，点「全图鉴」可查 "+db.souvenirs.Length+" 件。纪念品强化需配合相应纪念品使用。",13));
        AugmentPool other;
        if(db.augmentPools.TryGetValue("_special",out other)&&other!=null&&other.augments!=null){
            var categories=other.augments.GroupBy(entry=>entry.pool).Select(g=>g.Key+" "+g.Count()+" 条");
            p.Children.Add(Wrap("「其他」共 "+other.augments.Length+" 条强化，含"+String.Join("、",categories)+"。通用装备可以筛选远古档。难度 3（宫廷小丑）起会出现邪异强化和纪念品。事件奖励按固定值展示，不参与品质筛选。",13));
        }
        if(skillPools.Any(pool=>pool.augments.Any(entry=>entry.pool=="增幅")))
            p.Children.Add(Wrap("森海飞霞的「技能增幅」单列，不计入技能强化总数。增幅作用于同一件装备上的爆栗出击强化。",13));
        p.Children.Add(Wrap("表格按普通、罕见、稀有、传说、远古五档列出单条强化的加成。同一编号下的各项效果同时生效。",13));
        p.Children.Add(Wrap("「命运敕令」「追踪导弹」「太虚之径」的充能恢复时间均按百分比缩减。「太虚之径」从普通到远古的充能恢复时间分别减少 8%、12%、16%、20%、24%。",13));
        p.Children.Add(Chip("技能强化配置 ↗",()=>OpenLink("https://github.com/SteamTracking/GameTracking-Dota2/blob/"+db.commit+"/game/dota_addons/dark_carnival/scripts/npc/npc_items_affixes.txt")));
        p.Children.Add(Chip("纪念品强化配置 ↗",()=>OpenLink("https://github.com/SteamTracking/GameTracking-Dota2/blob/"+db.commit+"/game/dota_addons/dark_carnival/scripts/npc/npc_items_souvenir_affixes.txt")));
        p.Children.Add(Section("收集进度"));
        p.Children.Add(Wrap("「批量反选」会交换左侧筛选结果的勾选状态。先查看将勾选和取消的数量，再点「确认反选」。Esc 取消，确认后可一次撤销。",13));
        p.Children.Add(Wrap("领到纪念品并击败首个首领后再勾选。古董成就只需打造 "+db.achievementAntiques.Length+" 件指定古董中的 "+db.antiqueGoal+" 件，臂甲也计入。「全部图鉴」可继续记录全部 "+collectionIndex.Values.Count(item=>!item.Souvenir)+" 件古董。",13));
        p.Children.Add(Wrap("点击物品可切换收集状态。点击右侧英雄，查看该英雄还有哪些物品没收集。古董中间件列出可合成对应古董的英雄。",13));
        p.Children.Add(Wrap("手动记录会保存在本机当前 Windows 用户的 %LOCALAPPDATA%\\MidwayAtlas\\collection.json。不会同步 Steam 账号。",13));
        p.Children.Add(Chip("游戏成就配置 ↗",()=>OpenLink("https://github.com/SteamTracking/GameTracking-Dota2/blob/"+db.commit+"/game/dota/pak01_dir/scripts/dark_carnival_game_mode_achievements.vdata#L433-L489")));
        p.Children.Add(Section("Build 7052 资料更新"));
        p.Children.Add(Wrap("古董「正义之斧」与游戏图纸同名。古董目录和收集进度也能用旧名「复仇者之斧」搜索。已收集标记自动沿用。",13));
        p.Children.Add(Wrap("与 Build 7041 相比，英雄候选池、配方、强化数值和成就要求未变。",13));
        p.Children.Add(Section("Build 7041 更新"));
        p.Children.Add(Wrap("更新 31 件纪念品的效果说明、21 位英雄的技能强化和 14 件纪念品的强化。凤凰余烬的恒星生命增至 10 格，松鼠瞄准镜每关最多计入 5 名队长，短管枪筒的冷却缩短至 6 秒。",13));
        p.Children.Add(Wrap("熊战士「怒意狂击」的叠层上限和重置时间合并为一项强化。凯「猛禽之舞」新增基础伤害强化，普通至传说依次为 +60、+80、+100、+120。",13));
        p.Children.Add(Wrap("技能基础数值也有调整。冰封禁制每秒伤害为 100/120/140/160，怒意狂击叠层上限为 6/7/8/9，护身甲盾额外护甲为 1/2/3/4，瘴气冷却为 17/15/13/11 秒，瘟疫守卫基础攻击力为 20/40/60/80。强化百科列的是在基础数值上的变化量。",13));
        p.Children.Add(Wrap("英雄装备池、纪念品池、合成配方和成就要求未变。原有收集进度可直接沿用。",13));
        p.Children.Add(Chip("游戏内更新公告（英文） ↗",()=>OpenLink("https://github.com/SteamTracking/GameTracking-Dota2/blob/"+db.commit+"/game/dota/pak01_dir/resource/localization/dark_carnival_game_mode_english.txt#L1095-L1366")));
        p.Children.Add(Section("Build 7035 更新"));
        p.Children.Add(Wrap("琼英碧灵的「神枪手燧发枪」冷却时间从 4 秒缩短至 2 秒，伤害仍为「弹无虚发」的 50%。「凤凰余烬」在物品被禁用时也能触发。",13));
        p.Children.Add(Section("Build 7034 更新"));
        p.Children.Add(Wrap("朗戈的补充池移除巫毒法杖，玛尔斯的补充池移除青蛙铃铛。凯的回音重斩攻击次数转入共鸣打刀强化。其余强化、纪念品与散慧对剑的说明也已更新。",13));
        p.Children.Add(Section("Build 7031 更新"));
        p.Children.Add(Wrap("琼英碧灵的专属纪念品「神枪手燧发枪」触发时，伤害系数由弹无虚发的 25% 提高至 50%。与 Build 7029 相比，英雄候选池、开局筛选及装备配方均未变化。",13));
        SouvenirNotes(p);
        p.Children.Add(Section("此前的装备池调整"));
        foreach(var s in new[]{"贝格至友的普通池移除辉耀，古董池增加朱红长袍。","破晓辰星和矮人直升机的普通池将黯灭换为金箍棒，古董池增加守卫之眼。","巨魔战将、熊战士和剧毒术士的普通池移除猎鹰战刃，古董池增加亲王短刀。","与 Build 7022 相比，古董配方及卷轴费未变。辉耀、黯灭和猎鹰战刃仍可从相关古董的散件列表打开。","亲王短刀、锻星炉、陨星锤、缚灵索和阿托斯之棍的强化配置也有调整。手册列出未强化时的属性。"}){
            var t=Wrap(s,13);t.Margin=M(0,0,0,6);p.Children.Add(t);
        }
        p.Children.Add(Section("查询与计价"));
        foreach(var s in new[]{"选择古董或成装，点开配方里的任意材料即可查看合成去向。悬停查看路径，按退格键返回。","候选按英雄的普通商店池与古董池列出，限时特卖另计。属性和价格均为基础值。配方合计按这一层的材料标价和卷轴费计算。","手册离线运行。本局英雄与洗牌识别会检查游戏窗口和进程名，按需分析画面，不读取游戏内存。Dota 2 名称与图像归 Valve 所有。"}){
            var t=Wrap(s,13);t.Margin=M(0,0,0,7);p.Children.Add(t);
        }
        string prefix="https://github.com/SteamTracking/GameTracking-Dota2/blob/"+db.commit+"/game/";
        var links=new WrapPanel();links.Children.Add(Chip("英雄装备池 ↗",()=>OpenLink(prefix+"dota/pak01_dir/scripts/dark_carnival_game_mode_item_pool.vdata")));
        links.Children.Add(Chip("活动配方 ↗",()=>OpenLink(prefix+"dota_addons/dark_carnival/scripts/npc/npc_items_custom.txt")));
        links.Children.Add(Chip("基础物品 ↗",()=>OpenLink(prefix+"dota/pak01_dir/scripts/npc/items.txt")));p.Children.Add(links);
        var ok=Btn("关闭说明",CloseAbout);ok.Margin=M(0,10,0,0);ok.HorizontalAlignment=HorizontalAlignment.Right;p.Children.Add(ok);
        aboutScroll=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        At(aboutPane,B(aboutScroll,Panel,Line,7,M(3,4,4,4)));
    }
}
}
