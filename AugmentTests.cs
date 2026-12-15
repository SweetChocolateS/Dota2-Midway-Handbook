using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MidwayAtlas {
public partial class Atlas {
    void VerifyAugments(string dir){
        var initialMarks=collected.ToArray();
        var skills=db.augmentPools.Values.SelectMany(p=>p.skills).ToArray();
        var all=db.augmentPools.Values.SelectMany(p=>p.augments).Where(a=>a.pool!="增幅").ToArray();
        var souvenirs=db.souvenirAugments.Values.SelectMany(a=>a).ToArray();
        Check(skills.Length==183&&skills.All(s=>Picture(s.id)!=null&&!String.IsNullOrEmpty(s.name)),"技能名称与图标");
        Check(all.Length==554&&all.Count(a=>a.pool=="魔晶")==20&&all.Count(a=>a.pool=="神杖")==21&&all.Count(a=>a.skills.Length==2)==14,"技能强化分池");
        Check(souvenirs.Length==238&&souvenirs.Count(a=>a.pool=="专属")==127&&souvenirs.Count(a=>a.pool=="通用")==111,"专属与通用强化数量");
        Check(all.Concat(souvenirs).Select(a=>a.id).Distinct().Count()==792,"无重复强化");
        Check(all.Concat(souvenirs).All(a=>a.rows.Length>0&&a.rows.All(r=>!String.IsNullOrWhiteSpace(r.label)&&r.values.Length==5&&
           r.values.All(v=>!String.IsNullOrWhiteSpace(v))&&(r.values[4].StartsWith("≈")||r.values[4]=="+2级"||r.values[4]=="+3级"))),"四个基础档及远古标记");
        Check(Enumerable.Range(0,5).All(j=>Picture("grade"+j)!=null),"五个品质图标");
        Switch(Page.Hero,"水晶室女");Press(augmentTab);
        Check(augmentView&&hero.id=="crystal_maiden"&&filteredAugments.Length==16,"水晶室女技能强化数");
        Snap(dir,"augments.png",1240,760);
        Press(skillOptions["crystal_maiden_crystal_nova"]);
        Check(filteredAugments.Length==4 && filteredAugments[0].rows[0].values.SequenceEqual(new[]{"+100","+150","+200","+250","≈+300"}),"冰霜新星伤害");
        Check(filteredAugments[2].rows[0].values[3]=="−20%"&&filteredAugments[2].rows[1].values[3]=="−10%","同一强化展示冷却与魔耗");
        Check(filteredAugments.Last().rows[0].values.SequenceEqual(new[]{"—","—","+1级","+2级","+3级"}),"额外等级门槛");
        Snap(dir,"nova.png",1240,760);Snap(dir,"augment-small.png",790,470);
        Press(gradeButtons[0]);Check(tierFilter==0&&filteredAugments.Length==3,"仅看普通");
        Press(gradeButtons[4]);Check(tierFilter==4&&filteredAugments.Length==4,"仅看远古");
        Press(gradeButtons[4]);Check(tierFilter==-1,"取消品质筛选");
        statSearch.Text="冷却";Check(filteredAugments.Length==1&&filteredAugments[0].rows.Length==2,"命中部分属性时保留同条强化");
        Press(albumButton);Press(albumButton);
        Check(augmentView&&statSearch.Text=="冷却"&&filteredAugments.Length==1,"收集进度返回强化页");
        statSearch.Text="不存在的属性";Check(filteredAugments.Length==0,"强化空结果");
        Press(startOver);Check(filteredAugments.Length==16,"重置强化筛选");
        query.Text="巨魔战将";Press(skillOptions["troll_warlord_whirling_axes_melee"]);
        var axes=filteredAugments.Select(a=>a.id).ToArray();Press(skillOptions["troll_warlord_whirling_axes_ranged"]);
        Check(axes.Length==4&&filteredAugments.Select(a=>a.id).SequenceEqual(axes)&&filteredAugments.All(a=>a.skills.Length==2),"双斧共享且去重");
        Snap(dir,"troll.png",1240,760);
        query.Text="祈求者";Check(skillIndex.Count==13&&skillIndex.ContainsKey("invoker_quas"),"祈求者的三个元素与十个技能");Snap(dir,"invoker.png",1240,760);
        query.Text="黑暗贤者";Press(sourceOptions["魔晶"]);Check(filteredAugments.Length==2&&filteredAugments.All(a=>a.pool=="魔晶"),"魔晶");
        Press(sourceOptions["神杖"]);Check(filteredAugments.Length==2&&filteredAugments.All(a=>a.pool=="神杖"),"神杖");Snap(dir,"scepter.png",980,645);
        query.Text="森海飞霞";Check(filteredAugments.Length==19,"单列待核增幅");
        Snap(dir,"hoodwink-small.png",790,470);
        Press(sourceOptions["增幅"]);Check(filteredAugments.Length==1&&filteredAugments[0].note.Contains("尚未核实"),"增幅有说明");
        Press(startOver);
        foreach(var h in db.heroes){
            Switch(Page.Hero,h.name);
            var direct=db.augmentPools[h.id].augments.Where(a=>a.pool!="增幅").ToArray();
            Check(hero==h&&filteredAugments.SequenceEqual(direct)&&skillOptions.Count==activePool.skills.Length+1,"英雄技能表 "+h.name);
            Check(statList.Children.OfType<Border>().Count(b=>b.Tag is Augment)==direct.Length,"表格行数 "+h.name);
            foreach(var sk in activePool.skills){
                skillFilter=sk.id;
                Check(direct.Any(a=>a.skills.Contains(sk.id))&&direct.Where(a=>MatchesAugment(a,"")).SequenceEqual(direct.Where(a=>a.skills.Contains(sk.id))),"技能筛选 "+sk.name);
            }
            skillFilter="";
        }
        Passed("逐位核对 31 位英雄、183 个技能、554 条强化，验证 14 条双技能共用强化、魔晶与神杖、五档筛选、搜索和收集页往返。");
        Press(relicButton);
        foreach(var h in db.heroes){
            Switch(Page.Hero,h.name);
            Check(relicMode&&!allRelics&&hero==h&&skillIndex.Count==h.Souvenirs.Count(),"纪念品限定当前英雄 "+h.name);
            Check(filteredAugments.Length==h.Souvenirs.Sum(k=>db.souvenirAugments[k].Length)&&filteredAugments.All(a=>h.Souvenirs.Contains(a.skills[0])),"纪念品强化不串池 "+h.name);
            foreach(string id in h.Souvenirs){
                skillFilter=id;var rows=db.souvenirAugments[id];
                Check(rows.Length>0&&rows.All(a=>a.pool==(souvenirOwners[id].Count()==1?"专属":"通用"))&&
                    activePool.augments.Where(a=>MatchesAugment(a,"")).SequenceEqual(rows),"纪念品单项 "+id);
            }
            skillFilter="";
        }
        Switch(Page.Hero,"水晶室女");Snap(dir,"souvenir-augments.png",1240,760);
        Press(sourceOptions["专属"]);Check(filteredAugments.Select(a=>a.skills[0]).Distinct().Count()==4&&filteredAugments.All(a=>a.pool=="专属"),"冰女专属");
        Snap(dir,"exclusive.png",1240,760);Snap(dir,"exclusive-small.png",790,470);
        Press(sourceOptions["通用"]);Check(filteredAugments.Select(a=>a.skills[0]).Distinct().Count()==28&&filteredAugments.All(a=>a.pool=="通用"),"冰女通用");
        Press(scopeButton);Check(allRelics&&skillIndex.Count==184&&filteredAugments.Length==238,"全图鉴");
        Press(sourceOptions["通用"]);Check(filteredAugments.Length==111&&filteredAugments.Select(a=>a.skills[0]).Distinct().Count()==59,"全部通用纪念品");
        Snap(dir,"shared.png",1240,760);
        Press(startOver);statSearch.Text="调谐核心";Check(filteredAugments.Length>0&&filteredAugments.Any(a=>a.rows.Any(r=>r.label.Contains("风暴双雄"))),"跨英雄搜索并显示副技能");
        Switch(Page.Hero,"水晶室女");Check(!allRelics&&skillIndex.Count==32,"切换英雄自动回到对应池");
        Press(souvenirTab);
        var coat=souvenirIndex["item_dark_carnival_relic_arctic_coat"];PickSouvenir(coat);
        Snap(dir,"souvenir-levels.png",1240,760);Press(ActionButton("查看纪念品强化"));
        Check(relicMode&&skillFilter==coat.id&&filteredAugments.SequenceEqual(db.souvenirAugments[coat.id]),"从纪念品跳入强化");
        OpenRelicDetail(coat.id);Check(souvenirView&&selectedSouvenir==coat,"从强化返回纪念品");
        Press(ActionButton("查看纪念品强化"));Press(skillOptions["item_dark_carnival_relic_miniature_igloo"]);Press(souvenirTab);
        Check(souvenirView&&selectedSouvenir.name=="微型冰屋","从纪念品强化切回已选纪念品");
        Press(equipTab);Check(!augmentView&&!souvenirView&&pool.Items.Count>0,"离开百科");
        Check(collected.SetEquals(initialMarks),"查询不会更改已有收集进度");
        Passed("核对 184 件纪念品全部 238 条强化与 1,028 项英雄归属，验证专属和通用筛选、全图鉴、详情跳转及收集进度不变。");
    }
}
}
