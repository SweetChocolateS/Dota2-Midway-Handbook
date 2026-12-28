using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

partial class ContinuityChecks {
    static void CheckSavedAlias(Window window,string folder) {
        const string axe="item_dc_vindicators_axe";
        const string other="map.axe";
        var testStore=New("CollectionStore",folder);
        var original=new HashSet<string>{axe,other};
        Check((string)Get(window,"storePath")==folder && (bool)Call(testStore,"Save",original),
            "isolated collection seeded with pre-rename antique and unrelated victory");
        Call(window,"ToggleCollection");
        var album=(TextBox)Get(window,"albumSearch");
        album.Text="复仇者之斧";
        var invert=(Button)Get(window,"invertButton");
        Click(invert);
        Check(((HashSet<string>)Get(window,"collected")).SetEquals(original) &&
            ((string)invert.Content).Contains("确认反选"),"filtered inversion waits for confirmation");
        Click(invert);
        Check(((HashSet<string>)Call(testStore,"Load")).SetEquals(new[]{other}),
            "confirmed inversion removes only the selected antique");
        Click((Button)Get(window,"undoButton"));
        Check(((HashSet<string>)Call(testStore,"Load")).SetEquals(original),
            "undo restores pre-rename collection and unrelated victory");
        album.Clear();
        Call(window,"ToggleCollection");
    }
    static void CheckCurrentBuild(Window window) {
        object db=Get(window,"db");
        Check((int)Get(db,"build")==7052 && app.GetName().Version.ToString(3)=="1.1.12",
            "executable and embedded catalog versions");
        const string axe="item_dc_vindicators_axe";
        var terms=new[]{"正义之斧","复仇者之斧","Vindicator's Axe"};
        Click((Button)Get(window,"iTab"));
        var search=(TextBox)Get(window,"query");
        var list=(ListBox)Get(window,"nav");
        foreach(string s in terms){
            search.Text=s;
            var item=Get(window,"current");
            if(list.Items.Count!=1||item==null||(string)Get(item,"id")!=axe||(string)Get(item,"name")!=terms[0])
                throw new Exception("Antique search "+s);
        }
        Check(TextOf(Get(window,"detail")).Contains("正义之斧") &&
              TextOf(Get(window,"detail")).Contains("30%"),"antique aliases point at one item with full active stats");
        Call(window,"ToggleCollection");
        var album=(TextBox)Get(window,"albumSearch");
        foreach(string s in terms){
            album.Text=s;
            var visible=(IList)Get(window,"visibleMarks");
            if(visible.Count!=1||(string)Get(visible[0],"Id")!=axe||(string)Get(visible[0],"Name")!=terms[0])
                throw new Exception("Collection search "+s);
        }
        Check(true,"both Chinese names and English name resolve to the same collection ID");
        album.Clear();
        Call(window,"ToggleCollection");
        Click((Button)Get(window,"hTab"));
        var laterIds=new HashSet<string>{"item_dark_carnival_relic_shopkeepers_favor","item_dark_carnival_relic_goblins_greed"};
        var heroes=(Array)Get(db,"heroes");
        var filter=(Button)Get(window,"onlyButton");
        var query=(TextBox)Get(window,"souvenirSearch");
        Func<HashSet<string>> shown=()=>new HashSet<string>(((IDictionary)Get(window,"tiles")).Keys.Cast<object>()
            .Select(s=>(string)Get(s,"id")));
        int total=0;
        foreach(object hero in heroes){
            Call(window,"SelectNavigation",hero);
            Call(window,"ToggleSouvenirs",true);
            var all=shown();
            if(!all.SetEquals((IEnumerable<string>)Get(hero,"Souvenirs"))||!all.IsSupersetOf(laterIds))
                throw new Exception("Pool for "+Get(hero,"name"));
            Click(filter);
            var opening=shown();
            all.ExceptWith(laterIds);
            if(!opening.SetEquals(all))throw new Exception("Opening filter "+Get(hero,"name"));
            total+=opening.Count;
            Click(filter);
        }
        Check(heroes.Length==31 && total==966,"each of 31 hero screens excludes only the same two souvenirs");
        Click(filter);
        query.Text="神秘商人的恩惠";
        var pane=(StackPanel)Get(window,"souvenirList");
        Check(shown().Count==0 && TextOf(pane).Contains("31 位英雄") && TextOf(pane).Contains("拉泽尔的迈达斯补剂"),
            "filtered search explains why later rewards are hidden");
        Check(TextOf(Get(window,"detail")).Contains("开局三选一") &&
            !TextOf(Get(window,"detail")).Contains("从左侧选择"),"empty results describe scope without prompting an impossible selection");
        Click(pane.Children.OfType<Button>().Single());
        Check(query.Text=="神秘商人的恩惠" && shown().SetEquals(new[]{"item_dark_carnival_relic_shopkeepers_favor"}) &&
            TextOf(Get(window,"detail")).Contains("31 位英雄"),"reveal keeps search term and opens correct reward");
        query.Text="不存在的纪念品名称";
        Check(TextOf(Get(window,"detail")).Contains("中英文名") && !TextOf(Get(window,"detail")).Contains("开局三选一"),
            "unfiltered empty state uses the correct search scope");
        Click(pane.Children.OfType<Button>().Single());
        Check(query.Text==""&&shown().Count>2,"genuine no-match search still resets the filter");
        Call(window,"ToggleSouvenirs",false);
        var oldTab=(Button)Get(window,"souvenirTab");
        Click((Button)Get(window,"iTab"));Click(filter);Click(oldTab);
        Check(!(bool)Get(window,"openingOnly")&&!(bool)Get(window,"souvenirView")&&Get(window,"hero")==null,
            "a hidden filter and a detached tab cannot change the active catalog");
        Click((Button)Get(window,"hTab"));
    }
}
