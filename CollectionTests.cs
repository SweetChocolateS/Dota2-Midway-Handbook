using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Automation;

namespace MidwayAtlas {
public partial class Atlas {
    void SimulateMissing(params string[] ids){
        var keep=new HashSet<string>(ids);
        Check(keep.All(id=>collectionIndex.ContainsKey(id)),"测试物品名称");
        Check(ChangeMarks(keep,false) && ChangeMarks(collectionIndex.Keys.Except(keep),true),"载入测试进度");
        Check(collected.Count==215-keep.Count,"勾选后物品总数");
    }
    void VerifyAlbumButton(string label){
        var about=Tree(root).OfType<Button>().First(b=>AutomationProperties.GetName(b)=="资料说明");
        var frame=(Border)albumButton.Template.FindName("bd",albumButton);
        Check(AutomationProperties.GetName(albumButton)==label &&
              albumButton.Foreground.ToString()==about.Foreground.ToString() &&
              frame.Background.ToString()==about.Background.ToString() &&
              frame.BorderBrush.ToString()==about.BorderBrush.ToString(),label+"使用普通按钮配色");
    }
    void VerifyCollection(string dir){
        Check(!Directory.Exists(storePath)&&collected.Count==0,"首次使用不写入文件");
        Check(collectionIndex.Count==215 && collectionIndex.Values.Count(c=>c.Counts)==210 && db.antiqueGoal==22,"成就清单");
        // Independently checked against all 1,550 item/hero pairs in ownership.json.
        var pairs=collectionIndex.Values.SelectMany(c=>c.Owners.Select(h=>c.Id+"="+h.id)).OrderBy(x=>x,StringComparer.Ordinal);
        using(var hash=System.Security.Cryptography.SHA256.Create()){
            var digest=hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(String.Join("\n",pairs)));
            Check(BitConverter.ToString(digest).Replace("-","")=="2CAC9DB2D1E042A10579F5E59FC9F9C63784632B9C3760CD8CC6940C8D4140DC","逐对核验物品与英雄归属");
        }
        Check(collectionIndex.Values.Where(c=>c.Component).Sum(c=>c.Owners.Count)==127,"中间件合成归属");
        Check(collectionIndex.Values.Count(c=>c.Counts&&c.Component)==1&&collectionIndex["item_dc_vambrace"].Counts,"只有臂甲计入中间件成就");
        const string coat="item_dark_carnival_relic_arctic_coat",axe="item_dc_havoc_hammer",gun="item_dark_carnival_relic_deadeye_flintlocks";
        const string core="item_dark_carnival_relic_attunement_core",khanda="item_dc_khanda",quiver="item_dc_enchanted_quiver";
        const string shop="item_dark_carnival_relic_shopkeepers_favor",devil="item_dc_devils_will",charm="item_dc_quickening_charm";
        Switch(Page.Antique,axe);Press(ActionButton("收集标记 浩劫巨锤"));
        Switch(Page.Hero,"水晶室女");Press(souvenirTab);Press(tiles[souvenirIndex[coat]]);Press(ActionButton("收集标记 北极外套"));
        Check(new CollectionStore(storePath).Load().SetEquals(new[]{axe,coat}),"两个详情页的标记能够持久化");
        VerifyAlbumButton("收集进度");
        Press(albumButton);Check(collecting&&visibleMarks.Count==210&&scores.Count==31,"进入成就模式");
        Snap(dir,"initial.png",1240,760);
        VerifyAlbumButton("返回图鉴");
        Press(filterStates[2]);Check(visibleMarks.Count==2,"筛选已收集");
        Press(markButtons[coat]);Check(visibleMarks.Count==1&&!collected.Contains(coat),"取消勾选");
        Press(undoButton);Check(visibleMarks.Count==2&&collected.Contains(coat),"撤销取消勾选");
        Press(filterStates[1]);Press(filterKinds[1]);Check(visibleMarks.Count==183,"纪念品缺项");
        albumSearch.Text="神枪手";Check(visibleMarks.Count==1&&scores.Single().Hero.id=="muerta","物品搜索并筛选唯一英雄");
        Press(markButtons[gun]);Check(scores.Count==0&&visibleMarks.Count==0,"最后一个候选自动消失");
        Press(undoButton);ResetFilters();Press(filterKinds[2]);Check(visibleMarks.Count==26,"26 件计入古董");
        Press(batchButton);Check(pendingBulk==BulkAction.Mark&&collected.Count==2,"批量确认前不更改进度");
        Press(batchButton);Check(AchievementCount()==26&&scores.Count==0,"批量勾选筛选结果");
        Press(undoButton);Check(AchievementCount()==1,"撤销批量");
        var extra=db.achievementAntiques.Where(id=>id!=axe).Take(21).ToArray();
        ChangeMarks(extra,true);Check(scores.Count==0&&AchievementCount()==22,"22 件达标后停止推荐古董");
        Press(fullButton);Check(visibleMarks.Count==31&&scores.Count>0,"完整模式继续显示其他古董");
        ResetFilters();
        Passed("成就模式按 26 选 22 计数，完整模式可标记 215 个条目，全部 1,550 条物品和英雄关联均通过独立核对。");
        SimulateMissing(core,khanda,quiver);Press(filterStates[1]);
        Check(scores.Count==14&&scores[0].Hero.id=="arc_warden"&&scores[0].Missing.Length==3&&scores[1].Missing.Length==2,"天穹守望者覆盖三件，隐藏 17 位无缺项英雄");
        Press(focusButtons[core]);Check(scores.Count==1&&scores[0].Hero.id=="arc_warden","单物品反查");
        Press(focusReset);Press(rankButtons["arc_warden"]);Check(filterHero.id=="arc_warden"&&visibleMarks.Count==3,"按英雄查看缺项");
        Press(heroFilter);
        SimulateMissing(coat,"item_dark_carnival_relic_gleaming_hammer",charm);
        Check(scores.Count==31&&scores.Count(r=>r.Missing.Length==2)==2,"跨英雄共享中间件");
        Press(markButtons[charm]);Check(scores.Count==2&&scores.All(s=>s.Hero.id=="crystal_maiden"||s.Hero.id=="dawnbreaker"),"共享收集只计一次");
        SimulateMissing(shop,devil,quiver);
        Check(scores.Count==31&&scores.Take(2).All(r=>r.Missing.Length==3&&(r.Hero.id=="invoker"||r.Hero.id=="lina")),"保留两件开局不出纪念品和并列英雄");
        Press(batchButton);Press(batchButton);Check(scores.Count==0 && collected.Count==215,"全部收集完成");
        Snap(dir,"completed.png",1100,690);
        Passed("三组混合缺项结果正确，覆盖专属、共享、非开局纪念品、同分英雄、完成后清空推荐。");
        var demoMissing=new[]{core,khanda,gun,coat,devil,
            "item_dark_carnival_relic_frosty_locket","item_dark_carnival_relic_chilling_cane","item_dark_carnival_relic_gleaming_hammer"};
        SimulateMissing(demoMissing);Snap(dir,"missing.png",1240,760);
        Press(rankButtons["crystal_maiden"]);Snap(dir,"hero-missing.png",1180,715);Press(heroFilter);
        Press(focusButtons[coat]);Snap(dir,"one-item.png",1180,715);Press(focusReset);
        Press(filterStates[0]);Press(filterKinds[2]);Snap(dir,"marks.png",1240,760);
        Snap(dir,"small-collection.png",790,470);
        Press(achievementButton);ResetFilters();Press(filterKinds[1]);
        albumSearch.Text="北极外套";Press(markButtons[coat]);
        Press(albumButton);Check(!collecting&&souvenirView&&selectedSouvenir.id==coat,"返回原查询位置");
        Snap(dir,"marked-detail.png",1240,760);
        VerifyAlbumButton("收集进度");
        Check((string)ActionButton("收集标记 北极外套").Content=="✓  已收集","详情与清单同步");
        var copy=new CollectionStore(storePath).Load();Check(copy.SetEquals(collected)&&copy.Contains(coat),"重新读取进度");
        Passed("详情勾选、搜索、按英雄和按物品反查、批量勾选、撤销、无结果、重开保存和小窗口均通过。");
    }
    void VerifyInvertScope(string label,int count,string dir=null){
        var before=new HashSet<string>(collected);
        var scope=new HashSet<string>(visibleMarks.Select(c=>c.Id));
        Check(scope.Count==count&&invertButton.IsEnabled,label+"反选范围");
        var expected=before.Except(scope).Concat(scope.Except(before)).ToArray();
        int depth=undoMarks.Count;
        Press(invertButton);
        Check(collected.SetEquals(before)&&undoMarks.Count==depth&&new CollectionStore(storePath).Load().SetEquals(before),label+"首次点击不改动记录");
        if(dir!=null){
            Check(scope.Overlaps(before)&&scope.Except(before).Any(),"通用纪念品同时含已勾选和未勾选项");
            Snap(dir,"invert-confirm.png",1240,760);
            Snap(dir,"invert-small.png",790,470);
        }
        Press(invertButton);
        Check(collected.SetEquals(expected)&&undoMarks.Count==depth+1&&new CollectionStore(storePath).Load().SetEquals(expected),label+"只反选筛选范围内的记录并整批保存");
        if(dir!=null)Snap(dir,"invert.png",1240,760);
        Press(undoButton);
        Check(collected.SetEquals(before)&&undoMarks.Count==depth&&new CollectionStore(storePath).Load().SetEquals(before),label+"一次撤销恢复原进度");
    }
    void VerifyInvert(string dir){
        if(!collecting)Press(albumButton);
        var original=new HashSet<string>(collected);
        ResetFilters();Press(achievementButton);
        var sample=new HashSet<string>(visibleMarks.Where((c,i)=>i%3==0).Select(c=>c.Id));
        sample.Add("map.axe");sample.Add("item_dc_enchanted_quiver");
        Check(StoreMarks(sample,false),"准备混合勾选记录");
        Press(filterKinds[1]);Press(relicKinds[1]);
        Press(invertButton);Press(batchButton);Press(invertButton);
        Check(collected.SetEquals(sample)&&pendingBulk!=BulkAction.Mark,"批量勾选和反选不能互相确认");
        albumSearch.Text="无匹配记录XYZ";
        Check(visibleMarks.Count==0&&!invertButton.IsEnabled,"空结果禁用反选");
        albumSearch.Clear();
        VerifyInvertScope("通用纪念品",59,dir);
        Press(invertButton);Press(relicKinds[2]);
        VerifyInvertScope("切换到专属纪念品取消旧确认",125);
        albumSearch.Text="北极外套";VerifyInvertScope("按名称搜索",1);
        ResetFilters();Press(filterKinds[2]);VerifyInvertScope("成就古董",26);
        Press(fullButton);Press(filterKinds[0]);VerifyInvertScope("全部图鉴物品",215);
        Press(filterKinds[3]);VerifyInvertScope("英雄通关",31);
        Press(filterStates[2]);VerifyInvertScope("仅已通关",1);
        Press(filterStates[1]);VerifyInvertScope("仅未通关",30);
        Check(StoreMarks(original,false),"还原隔离测试进度");
        Press(albumButton);
        Passed("批量反选覆盖全部物品、成就古董、通用与专属纪念品、英雄通关、搜索及状态筛选，确认、取消、范围保护、重读和整批撤销均通过。");
    }
}
}
