using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using System.Windows.Threading;
namespace MidwayAtlas {
public partial class Atlas {
    static void Check(bool v,string msg){if(!v)throw new Exception("验证未通过 · "+msg);}
    List<string> verifyLog=new List<string>();
    void Passed(string s){verifyLog.Add("通过    "+s);}
    void Snap(string dir,string file,int w,int h){
        root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
        Dispatcher.Invoke(DispatcherPriority.ContextIdle,new Action(delegate{}));
        var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);image.Render(root);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var f=File.Create(System.IO.Path.Combine(dir,file)))png.Save(f);
    }
    static IEnumerable<DependencyObject> Tree(DependencyObject rootNode){
        yield return rootNode;int count=VisualTreeHelper.GetChildrenCount(rootNode);for(int j=0;j<count;j++){var child=VisualTreeHelper.GetChild(rootNode,j);foreach(var n in Tree(child))yield return n;}
    }
    void Press(Button b){b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));}

    Button ActionButton(string name){return Tree(detail).OfType<Button>().First(b=>AutomationProperties.GetName(b)==name);}
    void VerifySouvenirs(string dir){
        Check(db.souvenirs.Length==184 && db.heroes.Sum(h=>h.Souvenirs.Count())==1028,"纪念品与英雄对应关系数量");
        Check(db.souvenirs.All(s=>Picture(s.id)!=null && !String.IsNullOrWhiteSpace(s.intro) && !String.IsNullOrWhiteSpace(s.english) && souvenirOwners[s.id].Any()),"纪念品图标、介绍及所属英雄");
        Check(db.souvenirs.Count(s=>s.excluded)==2 && db.souvenirs.Count(s=>souvenirOwners[s.id].Count()==1)==125,"开局排除与专属");
        var equipment=current;
        Press(souvenirTab);
        Check(souvenirView && !openingOnly && tiles.Count==32,"水晶室女的全部纪念品");
        Snap(dir,"souvenirs.png",1240,760);
        var coat=souvenirIndex["item_dark_carnival_relic_arctic_coat"];
        Press(tiles[coat]);Check(selectedSouvenir==coat && Status(hero,coat)==Availability.Opening,"水晶室女专属开局");
        Snap(dir,"coat.png",1240,760);
        souvenirSearch.Text="神秘商人";Check(tiles.Count==1 && selectedSouvenir.excluded,"搜索开局不出");
        Press(onlyButton);Check(tiles.Count==0 && selectedSouvenir==null,"过滤开局排除");
        Press(resetFilter);Check(tiles.Count==30 && tiles.Keys.All(s=>!s.excluded),"只看开局");
        Press(onlyButton);Press(tiles[souvenirIndex["item_dark_carnival_relic_shopkeepers_favor"]]);
        Check(souvenirOwners[selectedSouvenir.id].Count()==31,"全英雄共有的补充纪念品");
        Snap(dir,"excluded.png",1240,760);
        Press(equipTab);Check(!souvenirView&&current==equipment,"恢复装备选择");
        Press(souvenirTab);Press(ActionButton("斧王"));
        Check(hero.id=="axe" && selectedSouvenir.excluded && tiles.Count==35,"点击头像保留纪念品");
        Snap(dir,"souvenir-small.png",820,490);
        Snap(dir,"souvenir-wide.png",1420,855);
        int open=0,later=0,conflicts=0;
        foreach(var row in nav.Items.OfType<ListBoxItem>()){
            nav.SelectedItem=row;
            var h=(Hero)row.Tag;
            Check(hero==h && souvenirView && tiles.Count==h.Souvenirs.Distinct().Count() && h.mainPool.Length==16 && h.flexPool.Length>=15 && h.flexPool.Length<=19,"换英雄并展示两池 "+h.name);
            Check(h.mainPool.Count(k=>souvenirOwners[k].Count()==1)==(h.id=="invoker"?5:4),"英雄专属数量 "+h.name);
            foreach(var id in h.Souvenirs){
                var s=souvenirIndex[id];
                Check(tiles.ContainsKey(s) && AutomationProperties.GetHelpText(tiles[s]).StartsWith(StatusText(Status(h,s))),"按钮与标记 "+s.name);
                switch(Status(h,s)){
                    case Availability.Opening:open++;break;
                    case Availability.Later:later++;break;
                    default:conflicts++;break;
                }
            }
            Check(tiles.Keys.Count(s=>s.excluded)==2,"所有英雄都有两件明确排除 "+h.name);
            if(h.id=="troll_warlord"){
                var uncertain=tiles.Keys.First(s=>Status(h,s)==Availability.Unverified);
                Press(tiles[uncertain]);Snap(dir,"souvenir-check.png",1240,810);
            }
            Press(onlyButton);
            Check(tiles.Keys.All(s=>Status(h,s)==Availability.Opening) && tiles.Count==h.Souvenirs.Count(id=>Status(h,souvenirIndex[id])==Availability.Opening),"开局筛选 "+h.name);
            Press(onlyButton);
        }
        Check(open==958 && later==62 && conflicts==8,"各类关联总数");
        query.Text="琼英碧灵";souvenirSearch.Text="神枪手燧发枪";
        Check(hero.id=="muerta" && tiles.Count==1 && selectedSouvenir.id=="item_dark_carnival_relic_deadeye_flintlocks" && Status(hero,selectedSouvenir)==Availability.Opening,"琼英碧灵开局专属");
        Check(selectedSouvenir.intro.Contains("50%") && !selectedSouvenir.intro.Contains("25%"),"神枪手燧发枪伤害");
        souvenirSearch.Clear();Press(tiles[souvenirIndex["item_dark_carnival_relic_deadeye_flintlocks"]]);
        Snap(dir,"muerta.png",1240,760);
        Check(Tree(detail).OfType<TextBlock>().Any(t=>t.Text==selectedSouvenir.intro),"新版说明已显示");
        Check(selectedSouvenir.intro.Contains("冷却 2 秒"),"神枪手燧发枪冷却时间");
        Passed("神枪手燧发枪在琼英碧灵的开局池中，详情显示 50% 伤害和 2 秒冷却。");
        souvenirSearch.Text="凤凰余烬";
        Check(tiles.Count==1 && selectedSouvenir==souvenirIndex["item_dark_carnival_relic_supernova"],"凤凰余烬搜索");
        Snap(dir,"phoenix-ash.png",1240,760);
        Check(selectedSouvenir.intro.Contains("即使物品被禁用，也会") &&
            Tree(detail).OfType<TextBlock>().Any(t=>t.Text==selectedSouvenir.intro),"凤凰余烬触发说明");
        Passed("凤凰余烬的详情已说明物品被禁用时也能触发。");
        souvenirSearch.Clear();
        query.Text="天穹守望者";souvenirSearch.Text="独轮车";Check(tiles.Count==0,"天穹守望者无独轮车");
        query.Text="找不到的英雄";Check(!souvenirView&&hero==null,"纪念品搜索空英雄");
        query.Text="水晶室女";Check(souvenirView && tiles.Count==32,"空结果恢复");
        Press(gTab);Check(!souvenirView&&nav.Items.Count==38,"纪念品切换成装");
        Passed("184 件纪念品、125 件专属、1,028 条英雄关联均已核对。开局可刷 "+open+" 条，开局不出 "+later+" 条，待确认 "+conflicts+" 条。");
        Passed("逐位检查纪念品池及只看开局，验证切换英雄、头像跳转、名称搜索、空结果恢复与切回装备池。");
    }
    void CheckHeader(string context,Grid visible){
        root.Measure(new Size(790,470));root.Arrange(new Rect(0,0,790,470));root.UpdateLayout();
        var pages=new[]{body,album,scanPane,shufflePane,aboutPane};
        Check(visible!=null && visible.Visibility==Visibility.Visible &&
            pages.Count(p=>p!=null && p.Visibility==Visibility.Visible)==1,context+" 只显示一页");
        foreach(var button in new[]{shuffleButton,scanButton,albumButton,pin,aboutButton}){
            string label=AutomationProperties.GetName(button);
            Check(button.IsEnabled && button.Visibility==Visibility.Visible && button.IsHitTestVisible &&
                button.ActualWidth>0 && button.ActualHeight>0,context+" 按钮可用 "+label);
            var center=button.TranslatePoint(new Point(button.ActualWidth/2,button.ActualHeight/2),root);
            Check(ButtonAt(center)==button,context+" 点击未被遮挡 "+label);
        }
        var frame=(Border)scanButton.Template.FindName("bd",scanButton);
        Check(scanButton.Template==albumButton.Template && scanButton.Opacity==1 &&
            scanButton.Foreground.ToString()==aboutButton.Foreground.ToString() &&
            frame.Background.ToString()==aboutButton.Background.ToString() &&
            frame.BorderBrush.ToString()==aboutButton.BorderBrush.ToString(),context+" 截图按钮普通配色");
    }
    void VerifyNavigation(string dir){
        if(collecting)Press(albumButton);
        var before=collected.ToArray();
        CheckHeader("图鉴",body);
        Press(scanButton);CheckHeader("截图识别",scanPane);
        ShowActionHint(scanAccept.TranslatePoint(new Point(scanAccept.ActualWidth/2,scanAccept.ActualHeight/2),root));
        Check(actionHint.Visibility==Visibility.Visible && actionHint.Text.Contains("截图") && !scanAccept.IsEnabled,
              "无图时点确认会提示先选择图片，不能提交");
        Snap(dir,"navigation-hint.png",790,470);
        ShowActionHint(shuffleButton.TranslatePoint(new Point(5,5),root));
        Check(actionHint.Visibility==Visibility.Collapsed,"其他点击清除操作提示");
        Press(shuffleButton);CheckHeader("截图转洗牌",shufflePane);
        Check(shuffleSession==null && (string)albumButton.Content=="收集进度","切页不启动跟踪");
        Press(scanButton);CheckHeader("洗牌转截图",scanPane);
        var demo=new ShotScanner.Result{Kind=ShotScanner.Heroes,Candidates=victories.Keys.ToArray(),
            Found=new HashSet<string>(new[]{"map.lina"}),Colored=1,W=20,H=20};
        ShowResult(demo,Picture("水晶室女"));Press(scanReplace);
        Press(shuffleButton);Press(shuffleButton);
        CheckHeader("洗牌返回截图预览",scanPane);
        Check(pending==demo && checkedScan.SetEquals(demo.Found) && replaceCategory,"保留待核对的截图");
        Press(aboutButton);CheckHeader("资料说明",aboutPane);
        Snap(dir,"navigation-about.png",940,620);
        Press(shuffleButton);CheckHeader("说明转洗牌",shufflePane);
        Press(albumButton);CheckHeader("洗牌直达收集",album);
        Check(!scanning && pending==null && collected.SetEquals(before),"切页不提交预览");
        Press(shuffleButton);Press(albumButton);CheckHeader("洗牌返回收集",album);
        Press(scanButton);RejectScan("剪贴板里没有可读取的单张截图。");
        CheckHeader("识别错误",scanPane);Press(shuffleButton);
        Check(!ScanWarningOpen && scanPane.IsEnabled && shuffleOpen,"错误提示不阻断洗牌");
        PasteData(new DataObject());CheckHeader("洗牌页粘贴",scanPane);
        Check(!shuffleOpen && ScanWarningOpen,"洗牌页粘贴进入识别");
        Press(aboutButton);Press(scanButton);CheckHeader("说明返回截图",scanPane);
        readingShot=true;int request=++scanRequest;
        Press(shuffleButton);Press(scanButton);
        Check(!readingShot && scanRequest!=request && scanPaste.IsEnabled && scanFile.IsEnabled,
              "识别中切页使旧回调失效");
        Press(scanButton);CheckHeader("退出截图",album);
        Press(albumButton);CheckHeader("返回图鉴",body);
        Press(pin);Press(shuffleButton);Check(!Topmost && pin.IsEnabled,"洗牌临时暂停置顶");
        Press(shuffleButton);Check(Topmost,"退出自动恢复置顶");
        Press(shuffleButton);Press(pin);Check(Topmost,"洗牌可手动置顶");
        Press(pin);Check(!Topmost,"洗牌可手动取消置顶");
        // An unstarted session exercises the cleanup path without capturing a frame.
        shuffleSession=new ShuffleSession(Dispatcher,ShowUpdate);
        Press(scanButton);
        Check(!Topmost && shuffleSession==null && shuffleSource==null && shuffleOverlay==null &&
              scanning && !shuffleOpen,"离开洗牌关闭会话且保留手动置顶选择");
        Press(aboutButton);Press(aboutButton);CheckHeader("说明返回",scanPane);
        Press(scanCancel);Press(albumButton);CheckHeader("恢复原图鉴",body);
        Check(collected.SetEquals(before),"导航不修改收集进度");
        Passed("顶栏逐页点击位置和普通配色，截图、预览、错误提示、说明、洗牌、收集与图鉴互跳均通过。");
        Passed("已检查离开洗牌清理会话、置顶手动切换和自动恢复、保留预览、取消过期回调与未确认不导入。");
    }
    void ValidateData(){
        Check(AppVersion=="1.1.5" && db.build==7035 && db.heroes.Length==31,"预期的客户端与英雄数");
        Check(db.heroes.Sum(h=>h.antiques.Length)==395 && db.heroes.Sum(h=>h.gear.Length)==469,"装备池");
        Check(db.items.Length==182 && db.items.Sum(i=>i.routes.Length)==130,"物品总数和配方路线数");
        Check(db.items.Where(i=>i.kind=="antique"||i.kind=="relicPart").Sum(i=>i.routes.Length)==38,"古董配方");
        Check(db.items.All(i=>i.cost>0 && !String.IsNullOrWhiteSpace(i.intro) && i.stats!=null && !i.intro.Contains("{") && !i.intro.Contains("}")),"装备介绍和价格");
        Check(db.items.Where(i=>!i.Final).All(i=>parents[i.id].Count>0),"所有散件都有上级装备");
        Check(db.items.Count(i=>i.Final)==63,"25+38 件候选成品");
        foreach(var i in db.items){
            Check(Picture(i.id)!=null && Picture(i.id).PixelWidth>0,"图片 "+i.name);
            foreach(var r in i.routes){
                Check(r.ingredients.Length>0 && r.ingredients.All(p=>p.qty>0 && p.cost==index[p.id].cost) && r.ingredients.Sum(p=>p.qty*p.cost)+r.scroll==r.total,"合计 "+i.name);
                foreach(var p in r.ingredients)Check(parents[p.id].Contains(i),"散件回溯 "+i.name);
            }
            if(!i.Final)Check(UpgradePaths(i).Keys.Any(n=>n.Final),"散件能够到达成品 "+i.name);
        }
        foreach(var h in db.heroes){
            Check(Picture(h.name)!=null && h.antiques.All(id=>index[id].kind=="antique") && h.gear.All(id=>index[id].kind=="gear"),"候选类型 "+h.name);
            if(h.id=="bex")Check(!h.Has("item_radiance")&&h.Has("item_dc_vermillion_robe"),"贝格至友变更");
            if(h.id=="gyrocopter"||h.id=="dawnbreaker")Check(!h.Has("item_desolator")&&h.Has("item_monkey_king_bar")&&h.Has("item_watchers_gaze"),"黯灭、金箍棒与守卫之眼变更");
            if(new[]{"troll_warlord","ursa","venomancer"}.Contains(h.id))Check(!h.Has("item_falcon_blade")&&h.Has("item_dc_princes_knife"),"亲王短刀变更");
        }
        Passed("v"+AppVersion+" / Build "+db.build+" 的 31 位英雄、395 条古董候选及 469 条普通成装候选均已核对。");
        Passed("182 件装备与散件均有介绍和图标，130 条路线的材料、数量、合计与反向关系一致。");
    }
    void Verify(string dir){
        Directory.CreateDirectory(dir);
        ValidateData();
        Check(hero.id=="crystal_maiden" && current.id=="item_dc_spell_prism","初始面板");
        Snap(dir,"hero.png",1240,760);
        Press(ActionButton("查看加速护符详情"));Check(current.id=="item_dc_quickening_charm","古董中的散件");
        Press(ActionButton("查看坚韧球详情"));Check(current.id=="item_pers","中间件继续下钻");
        Press(ActionButton("查看治疗指环详情"));Check(current.id=="item_ring_of_health","基础件");
        Check(UpgradePaths(current).Keys.Any(d=>d.id=="item_dc_spell_prism"),"完整回查");
        Press(ActionButton("回到起点"));Check(history.Count==0&&current.id=="item_dc_spell_prism","回到起点");
        for(int j=0;j<nav.Items.Count;j++){
            nav.SelectedIndex=j;var h=(Hero)((ListBoxItem)nav.Items[j]).Tag;Check(hero==h,"切换英雄 "+h.name);
            foreach(var list in new[]{pool,gearPool}){
                var expected=list==pool?h.antiques:h.gear;
                Check(list.Items.Count==expected.Length,"候选数量");
                foreach(var row in list.Items.OfType<ListBoxItem>()){
                    list.SelectedItem=row;Check(current==row.Tag && current.Final && expected.Contains(current.id),"仅展示候选 "+h.name);
                }
            }
        }
        Passed("遍历每位英雄两栏中的全部装备，古董和成装列表均无散件。");
        query.Text="CM";Check(nav.Items.Count==1&&hero.id=="crystal_maiden","英文缩写");query.Text="冰女";Check(nav.Items.Count==1&&hero.id=="crystal_maiden","中文别名");
        query.Text="bgzy";Check(hero.id=="bex","拼音别名");query.Text="zzzzz未找到";Check(current==null&&nav.Items.Count==0,"空结果");
        Press(clear);Check(nav.Items.Count==31,"清空搜索");
        Press(gTab);Check(page==Page.Gear&&nav.Items.Count==38 && nav.Items.OfType<ListBoxItem>().All(row=>((Item)row.Tag).kind=="gear"),"成装目录不含散件");
        query.Text="黑皇杖";Check(current.id=="item_black_king_bar","普通成装查询");Snap(dir,"gear.png",1160,710);
        Press(ActionButton("查看食人魔之斧详情"));Check(current.id=="item_ogre_axe","普通成装进入散件");
        Snap(dir,"parts.png",1160,710);
        Press(ActionButton("合成黑皇杖"));Check(current.id=="item_black_king_bar","散件定位成装");
        Back();Check(current.id=="item_ogre_axe","返回散件");Back();Check(current.id=="item_black_king_bar","返回成装");
        Press(ActionButton("斧王"));Check(heroesMode&&hero.id=="axe"&&current.id=="item_black_king_bar","普通成装头像");
        Press(iTab);Check(page==Page.Antique && nav.Items.Count==25 && nav.Items.OfType<ListBoxItem>().All(row=>((Item)row.Tag).kind=="antique"),"古董目录不含散件");
        query.Text="浩劫巨锤";Snap(dir,"portraits.png",1160,768);
        var portraits=Tree(detail).OfType<Button>().Where(b=>b.Tag is Hero).ToArray();
        Check(portraits.Length==12 && portraits.All(b=>b.Content is Border && ((Border)b.Content).Background is ImageBrush),"英雄行只显示头像");
        Press(ActionButton("斧王"));Check(heroesMode&&hero.id=="axe"&&current.name=="浩劫巨锤","头像保留当前古董");
        Press(iTab);query.Text="臂甲";Check(nav.Items.OfType<ListBoxItem>().All(r=>((Item)r.Tag).Final) && nav.Items.Count>=2,"臂甲仅匹配可制成品");
        query.Text="三叉戟";Check(current.routes.Length==4,"多条路线");Snap(dir,"recipes.png",1160,710);
        query.Text="朱红长袍";Press(ActionButton("查看辉耀详情"));Check(!current.Final&&current.name=="辉耀","新版辉耀以散件访问");
        Press(ActionButton("合成朱红长袍"));Check(current.name=="朱红长袍","回查朱红长袍");
        Press(ActionButton("贝格至友"));Check(hero.id=="bex"&&current.name=="朱红长袍","贝格至友新增古董");
        Snap(dir,"change.png",1240,760);
        Switch(Page.Hero,"水晶室女");Snap(dir,"compact.png",844,495);
        Press(pin);Check(Topmost,"置顶");Press(pin);Check(!Topmost,"取消置顶");
        Passed("验证逐级查看散件、直接与多级合成反查、头像跳转、历史返回、搜索、空结果及置顶。");
        VerifySouvenirs(dir);
        VerifyCollection(dir);
        VerifyAugments(dir);
        VerifyScanUI(dir);
        VerifyInvert(dir);
        VerifyShuffle(dir);
        VerifyNavigation(dir);
        File.WriteAllLines(System.IO.Path.Combine(dir,"verification.txt"),verifyLog.ToArray(),new System.Text.UTF8Encoding(true));
    }
}
}
