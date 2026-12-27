// Run against the built EXE. No game process or desktop recording is needed.
// The WPF test uses an off-screen overlay and a dormant session (no worker).
using System;
using System.Reflection;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using R=System.Drawing.Rectangle;

partial class ContinuityChecks {
    const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
    static object Call(object o,string name,params object[] args) {
        return o.GetType().GetMethod(name,B).Invoke(o,args);
    }
    static object Get(object o,string name) {
        var f=o.GetType().GetField(name,B);
        return f==null?o.GetType().GetProperty(name,B).GetValue(o,null):f.GetValue(o);
    }
    static void Check(bool yes,string name) {
        if(!yes)throw new Exception(name);
        Console.WriteLine("PASS "+name);
    }
    static Assembly app;
    static object New(string name,params object[] args) {
        return Activator.CreateInstance(app.GetType("MidwayAtlas."+name,true),B,null,args,null);
    }
    static byte[] Scene(int w,int h,bool lids) {
        byte[] a=new byte[4*w*h];
        for(int j=0;j<h;j++)for(int i=0;i<w;i++)
            a[4*(j*w+i)]=(byte)(50+(j+i)%150);
        if(lids) {
            var g=New("ShuffleGrid",w,h,h*16.0/9);
            for(int i=0;i<24;i++) {
                int x=(int)((double[])Get(g,"X"))[i],y=(int)((double[])Get(g,"Y"))[i];
                for(int b=y-10;b<=y+10;b++)for(int c=x-14;c<=x+14;c++) {
                    int p=4*(b*w+c);a[p]=76;a[p+1]=102;a[p+2]=148;
                }
            }
        }
        return a;
    }
    static object Frame(object flow,byte[] px,long ms,int w=852,int h=480,int x=-12000) {
        return Call(flow,"Accept",px,w,h,h,new R(x,-12000,w,h),R.Empty,ms,"test",0L);
    }
    // A static shop-like pattern deliberately meets the internal colour
    // threshold. The live caption needs additional motion in the book slots.
    static void CheckRevealHint() {
        var engine=New("ShuffleEngine",852,480);
        var grid=New("ShuffleGrid",852,480,480*16.0/9);
        var icons=Scene(852,480,false);
        var pages=(byte[])icons.Clone();
        for(int i=0;i<14;i++) {
            int x=(int)((double[])Get(grid,"PrizeX"))[i],y=(int)((double[])Get(grid,"PrizeY"))[i];
            int radius=i<12?5:13;
            for(int a=y-radius;a<=y+radius;a++)for(int b=x-radius;b<=x+radius;b++) {
                int p=4*(a*852+b);
                if(i<12) {
                    icons[p]=pages[p]=35;icons[p+1]=pages[p+1]=180;icons[p+2]=pages[p+2]=228;
                } else {
                    icons[p]=166;icons[p+1]=52;icons[p+2]=36;
                    pages[p]=205;pages[p+1]=214;pages[p+2]=212;
                }
            }
        }
        bool quiet=true;
        for(long ms=0;ms<16000;ms+=50) {
            Call(engine,"Feed",icons,ms);
            quiet&=(string)Get(engine,"Status")=="等待奖励亮出";
        }
        Check(quiet && Get(engine,"Stage").ToString()=="Reveal","static icons do not announce a reveal");
        for(long ms=16000;ms<18000;ms+=50)Call(engine,"Feed",ms/200%2==0?pages:icons,ms);
        Check((string)Get(engine,"Status")=="核对属性书、生命和金币","turning pages confirm the reveal caption");
        for(long ms=18000;ms<21000;ms+=50)Call(engine,"Feed",icons,ms);
        Check((string)Get(engine,"Status")=="等待奖励亮出","unsupported reveal caption fades");
        var warm=New("ShuffleEngine",852,480);
        for(long ms=0;ms<16000;ms+=50)Call(warm,"Feed",icons,ms);
        // Change the top-row items without a blank frame between the
        // shop and the reveal. The previous screen must not win the vote.
        var real=Scene(852,480,false);
        Array.Copy(real,icons,852*100*4);
        Array.Copy(real,pages,852*100*4);
        for(int a=0;a<2;a++) {
            int x=(int)((double[])Get(grid,"PrizeX"))[a],y=(int)((double[])Get(grid,"PrizeY"))[a];
            for(int b=y-5;b<=y+5;b++)for(int c=x-5;c<=x+5;c++) {
                int p=4*(852*b+c);
                icons[p]=pages[p]=30;icons[p+1]=pages[p+1]=180;icons[p+2]=pages[p+2]=220;
            }
        }
        for(long ms=16000;ms<18600;ms+=50)Call(warm,"Feed",ms/200%2==0?pages:icons,ms);
        var closed=Scene(852,480,true);
        for(long ms=18600;ms<18900;ms+=50)Call(warm,"Feed",closed,ms);
        var labels=(Array)Get(warm,"Prizes");
        bool exact=Get(warm,"Stage").ToString()=="Tracking";
        for(int i=0;i<12;i++)exact&=(labels.GetValue(i).ToString()=="Gold")==(i<2 || i>=6);
        Check(exact,"shop icons cleared before recording actual prize positions");
    }
    // Inspect labels and tooltips in the off-screen WPF tree, not the raw research log.
    static string TextOf(object node) {
        var element=node as FrameworkElement;
        if(element==null)return (node as string)??"";
        var text=element as TextBlock;
        string result=TextOf(element.ToolTip)+"\n";
        if(text!=null)return result+text.Text;
        foreach(object child in LogicalTreeHelper.GetChildren(element))result+=TextOf(child);
        return result;
    }
    static void Click(Button button) {button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    static void CheckTierDisplay(System.Collections.IDictionary pools,System.Collections.IDictionary souvenirs) {
        var groups=new List<Array>();
        foreach(object pool in pools.Values)groups.Add((Array)Get(pool,"augments"));
        foreach(Array group in souvenirs.Values)groups.Add(group);
        var cell=new System.Text.RegularExpressions.Regex(@"\A(?:—|[+−-]?[0-9]+(?:\.[0-9]+)?[%秒个轮次层倍级]?)\z");
        var latest=new Dictionary<string,string>();
        int rows=0,events=0,curses=0,support=0;
        foreach(Array group in groups)foreach(object affix in group) {
            string key=((string)Get(affix,"id")).Replace("item_dark_carnival_affix_","");
            string category=(string)Get(affix,"pool");
            if(category=="事件 NPC")events++;
            if(category=="邪异·负面")curses++;
            if(category=="增幅")support++;
            var last=new List<string>();
            foreach(object row in (Array)Get(affix,"rows")) {
                var values=(string[])Get(row,"values");
                if(values.Length!=5)throw new Exception("Bad tier count for "+key);
                foreach(string value in values)if(!cell.IsMatch(value))throw new Exception("Bad tier display for "+key+": "+value);
                if(category=="事件 NPC"&&String.Join("/",values,1,4)!="—/—/—/—")throw new Exception("Expected fixed reward for "+key);
                if(category=="邪异·负面"&&values[4]!="—")throw new Exception("Unexpected fifth tier for "+key);
                last.Add(values[4]);
                rows++;
            }
            latest.Add(key,String.Join("/",last));
        }
        Check(latest.Count==828&&rows==1247,"all tier cells show numbers with units or a dash");
        Check(events==20&&curses==11&&support==1,"event, curse and support categories");
        var observed=new Dictionary<string,string>{
            {"marci_bodyguard_shared_barrier_duration","+240/+3.5秒"},
            {"bex_tendril_attack_range_slow","+225/+0.6秒"},
            {"relic_goblins_greed_gold","+3/+3"},
            {"void_spirit_aether_remnant_dc_pull_duration","+1.4秒/+180/+60"},
            {"void_spirit_astral_step_AbilityChargeRestoreTime_AbilityManaCost","−24%/−12%"},
            {"legion_commander_gladiators_unite_bonus_damage","+1/+12/+15"},
            {"dawnbreaker_solar_guardian_pulse","+95/+70"},
            {"invoker_chaos_meteor_burn_dps_travel_distance","+300/+48/+410"},
            {"kez_falcon_rush_duration","+2秒"},
            {"snapfire_boomstick_damage_amp_max","+24%"},
            {"ursa_overpower_max_attacks","+3次"},
            {"venomancer_snakekiss_attack_speed_movement_speed","+14%/+21"},
            {"relic_aether_echoes_remnant_effectiveness_pct","+40%"},
            {"void_spirit_astral_step_level","+2级"},
            {"void_spirit_resonant_pulse_dc_damage","+300"},
            {"relic_tether_reach","+2/+200/+200"},
            {"invoker_forge_spirit_spirit_count","+2个/+2个"},
            {"arc_warden_magnetic_field_dc_radius","+150/+2.5秒"},
            {"invoker_sun_strike_dc_AbilityCooldown_AbilityManaCost","−24%/−24%"},
            {"bex_howling_mass_duration_barrier","+3秒/+700"},
            {"invoker_alacrity_bonus_attack_speed_duration","+48/+48/+5秒"},
            {"crystal_maiden_freezing_field_radius_slows","+175/−120/−30%"},
            {"relic_veil_of_avernus_barrier","+25%/−26%"},
            {"venomancer_snakekiss_duration","+3.5秒"},
            {"spirit_breaker_nether_strike_AbilityCastRange","+300"},
            {"relic_miniature_igloo_duration_heal","+1.5秒/+75%/+75%"},
            {"shredder_flamethrower_damage_per_second_width_length","+72/+90/+120"},
            {"relic_trample_hooves_damage","+75%/+100"}};
        foreach(var pair in observed)if(latest[pair.Key]!=pair.Value)throw new Exception("Ancient value mismatch for "+pair.Key);
        Check(observed.Count==28,"28 Ancient values including fractional, constant and nonlinear effects");
        Check(latest["bex_eldritch_grasp_radius_slow_snap"]=="+205/+205/+30%/+195"&&
              latest["void_spirit_dissimilate_damage"]=="+385"&&
              latest["venomancer_venomous_gale_cast_range_speed"]=="+575/+840",
              "current values for Bex, Void Spirit and Venomancer");
    }
    static void CheckCatalog(Window window) {
        var flags=BindingFlags.Static|BindingFlags.NonPublic;
        var status=window.GetType().GetMethod("Status",flags);
        var openingNote=window.GetType().GetMethod("OpeningNote",flags);
        var label=window.GetType().GetMethod("OpeningLabel",flags);
        var data=Get(window,"db");
        var lookup=new Dictionary<string,object>();
        foreach(object s in (Array)Get(data,"souvenirs"))lookup.Add((string)Get(s,"id"),s);
        int opening=0,later=0,uncertain=0,trollOpening=0,trollLater=0,conflicts=0;
        object troll=null;
        foreach(object hero in (Array)Get(data,"heroes")) {
            if((string)Get(hero,"id")=="troll_warlord")troll=hero;
            foreach(string key in (IEnumerable<string>)Get(hero,"Souvenirs")) {
                var s=lookup[key];
                var pair=new object[]{hero,s};
                string state=status.Invoke(null,pair).ToString();
                if(state=="Opening"){opening++;if(hero==troll)trollOpening++;}
                if(state=="Later"){later++;if(hero==troll)trollLater++;}
                if(state=="Unverified")uncertain++;
                string restriction=(string)Get(s,"restriction");
                if(!String.IsNullOrEmpty(restriction)&&restriction!=(string)Get(hero,"attack")&&
                    state=="Opening"&&openingNote.Invoke(null,pair)!=null&&(string)label.Invoke(null,pair)=="开局可刷")conflicts++;
            }
        }
        Check(opening==966 && later==62 && uncertain==0 && trollOpening==33 && trollLater==2 &&
            conflicts==8,"all 1028 opening pairs, including eight attack-type exceptions");
        var pools=(System.Collections.IDictionary)Get(data,"augmentPools");
        var souvenirs=(System.Collections.IDictionary)Get(data,"souvenirAugments");
        CheckTierDisplay(pools,souvenirs);
        var review=new Dictionary<string,string>();
        foreach(Array arr in new Array[]{(Array)Get(pools["hoodwink"],"augments"),
                (Array)Get(pools["void_spirit"],"augments"),(Array)souvenirs["item_dark_carnival_relic_bandits_net"]}) {
            foreach(object affix in arr) {
                var values=new List<string>();
                foreach(object row in (Array)Get(affix,"rows"))values.Add(String.Join("/",(string[])Get(row,"values")));
                review.Add(((string)Get(affix,"id")).Replace("item_dark_carnival_affix_",""),String.Join(" ",values));
            }
        }
        Check(review["hoodwink_acorn_shot_base_damage_pct"].EndsWith("+180 +5%/+10%/+15%/+20%/+25%") &&
              review["hoodwink_acorn_shot_AbilityCooldown_AbilityManaCost"].EndsWith("−24% −4%/−6%/−8%/−10%/−12%") &&
              review["relic_bandits_net_duration_interval"].EndsWith("+4秒 —/—/−7%/−10%/−13%") &&
              review["support_ability_hoodwink_acorn_shot"].EndsWith("+125%"),"Hoodwink skill, souvenir and support values");
        var echo=(string)Get(lookup["item_dark_carnival_relic_aether_echoes"],"intro");
        Check(echo.Contains("200")&&echo.Contains("闪烁匕首")&&
              review["void_spirit_astral_step_AbilityChargeRestoreTime_AbilityManaCost"]==
              "−8%/−12%/−16%/−20%/−24% −4%/−6%/−8%/−10%/−12%","Aether Echoes threshold and Astral Step five tiers");
        Call(window,"SelectNavigation",troll);
        Call(window,"ToggleSouvenirs",true);
        Call(window,"PickSouvenir",lookup["item_dark_carnival_relic_dark_rift_scythe"]);
        Call(window,"BuildAbout");
        string visible=TextOf(Get(window,"souvenirPane"))+TextOf(Get(window,"detail"))+TextOf(Get(window,"aboutPane"));
        Call(window,"OpenAugments");
        visible+=TextOf(Get(window,"augmentPane"));
        Call(window,"SwitchEncyclopedia",false,true);
        visible+=TextOf(Get(window,"augmentPane"));
        Check(visible.Contains("艾兹尤格镰刀")&&!System.Text.RegularExpressions.Regex.IsMatch(visible,
            "测试图|本地测试|wikibox|正式模式.{0,10}待"),"catalog labels and tooltips omit test provenance");
        var ancient=((Button[])Get(window,"gradeButtons"))[4];
        var groups=(Dictionary<string,Button>)Get(window,"skillOptions");
        var expected=new Dictionary<string,string>{
            {"item_stat_bonus","+100%/+125%"},{"item_active_bonus","+105%/+130%"},
            {"item_extra_charge","+1/+2"},{"support_all","+35%/+45%"}};
        Click(ancient);
        var selected=(Array)Get(window,"filteredAugments");
        Check(ancient.Visibility==Visibility.Visible&&selected.Length==4,"mixed categories allow Ancient gear only");
        Click(groups["gear"]);
        string gear=TextOf(Get(window,"statList"));
        foreach(object item in (Array)Get(window,"filteredAugments")) {
            string key=((string)Get(item,"id")).Replace("item_dark_carnival_affix_","");
            var values=(string[])Get(((Array)Get(item,"rows")).GetValue(0),"values");
            if(expected[key]==values[3]+"/"+values[4]&&gear.Contains(values[4]))expected.Remove(key);
        }
        Check(expected.Count==0&&(int)Get(window,"tierFilter")==4,"four legendary and Ancient gear pairs");
        Click(groups["event"]);
        Check(ancient.Visibility==Visibility.Collapsed&&((Array)Get(window,"filteredAugments")).Length==20,
            "fixed event rewards clear tier filter");
        Click(groups["curse"]);
        string curse=TextOf(Get(window,"augmentPane"));
        Check(((Array)Get(window,"filteredAugments")).Length==11&&(curse.Contains("难度3")||
            curse.Contains("难度 3")||curse.Contains("宫廷小丑"))&&!curse.Contains("难度 2")&&!curse.Contains("难度2"),
            "curse unlock at difficulty 3");
        Call(window,"ToggleSouvenirs",false);
    }
    // Test rendering independently of detection. Use three known rewards and
    // three lower-confidence ones on different rows, plus an unmarked 150.
    static void SeedRings(object engine) {
        var known=(Array)Get(engine,"Prizes");
        var estimated=(Array)Get(engine,"TentativePrizes");
        Type type=known.GetType().GetElementType();
        Array.Clear(known,0,known.Length);
        Array.Clear(estimated,0,estimated.Length);
        known.SetValue(Enum.Parse(type,"Other"),0);
        string[] kinds={"Gold","Life","Attribute"};
        for(int i=0;i<kinds.Length;i++){
            known.SetValue(Enum.Parse(type,kinds[i]),4+i*3);
            estimated.SetValue(Enum.Parse(type,kinds[i]),15+i*3);
        }
    }
    static void CheckRings(Canvas layer,object grid,string stage) {
        var x=(double[])Get(grid,"X");
        var y=(double[])Get(grid,"Y");
        string[] labels={"500","+1","属性"};
        string[] colors={"#FFFFD844","#FFFF6472","#FF45D5FF"};
        int[] slots={4,7,10,15,18,21};
        int rings=0,badges=0;
        foreach(UIElement element in layer.Children){
            if(element is System.Windows.Shapes.Ellipse)rings++;
            var badge=element as Border;
            if(badge!=null&&!Double.IsNaN(badge.Width))badges++;
        }
        bool valid=rings==12&&badges==6;
        for(int i=0;i<slots.Length;i++){
            int slot=slots[i],outline=0,tint=0,labelsHere=0;
            bool dashed=i>=3;
            foreach(UIElement element in layer.Children){
                var ring=element as System.Windows.Shapes.Ellipse;
                if(ring!=null && Math.Abs(Canvas.GetLeft(ring)+ring.Width/2-x[slot])<.01 &&
                   Math.Abs(Canvas.GetTop(ring)+ring.Height/2-y[slot])<.01){
                    valid&=(ring.StrokeDashArray!=null&&ring.StrokeDashArray.Count>0)==dashed;
                    if(ring.Stroke.ToString()=="#FF000000")outline++;
                    if(ring.Stroke.ToString()==colors[i%3])tint++;
                }
                var badge=element as Border;
                if(badge!=null && Math.Abs(Canvas.GetLeft(badge)+badge.Width/2-x[slot])<.01 &&
                   Canvas.GetTop(badge)>y[slot] && Canvas.GetTop(badge)<y[slot]+40){
                    labelsHere++;
                    valid&=badge.Background.ToString()==colors[i%3] &&
                        ((TextBlock)badge.Child).Text==labels[i%3]+(dashed?"?":"");
                }
            }
            valid&=outline==1&&tint==1&&labelsHere==1;
        }
        Check(valid,stage+" shows only the three prize types at their correct seats, with matching colors, labels and confidence");
    }
    [STAThread] static int Main(string[] args) {
        var application=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app=Assembly.LoadFrom(args[0]);
        // Run even the first catalog load against a private directory.
        string folder=Path.Combine(Path.GetTempPath(),"MidwayAtlasChecks-"+Guid.NewGuid().ToString("N"));
        var window=(Window)New("Atlas",folder);
        try {
            CheckCurrentBuild(window);
            CheckParty(window);
            CheckSavedAlias(window,folder);
            CheckCatalog(window);
            CheckScanPreview(window);
            CheckRevealHint();
            var flow=New("ShuffleFlow");
            var board=Scene(852,480,true);
            var black=new byte[board.Length];
            var gone=Scene(852,480,false);
            var wait=Call(flow,"Suspend","focus",false,false);
            Check((bool)Get(flow,"Hidden") && !(bool)Get(wait,"Done"),"start without foreground");
            Frame(flow,black,160000);
            Frame(flow,board,161000);Frame(flow,board,161115);Frame(flow,board,161230);
            var engine=Get(flow,"Engine");
            Check((bool)Get(flow,"Tracking"),"reacquire closed board after >90 seconds");
            Call(flow,"Suspend","focus",false,false);
            Frame(flow,board,161430);
            Check(engine==Get(flow,"Engine") && (bool)Get(flow,"Tracking"),"same engine after focus loss");
            SeedRings(engine);
            engine.GetType().GetProperty("Round",B).SetValue(engine,7,null);
            Call(engine,"Settle");
            var result=Frame(flow,board,162500);
            Check(Get(result,"Marks")!=null,"settled position snapshot");
            Call(window,"ShowShuffle");
            var session=New("ShuffleSession",window.Dispatcher,null);
            window.GetType().GetField("shuffleSession",B).SetValue(window,session);
            Call(window,"ShowUpdate",result);
            var overlay=(Window)Get(window,"shuffleOverlay");
            Check(overlay.IsVisible && ((Canvas)Get(overlay,"layer")).Children.Count>=4,"WPF ring rendered");
            CheckRings((Canvas)Get(overlay,"layer"),Get(result,"Grid"),"live overlay");
            CheckRings((Canvas)Get(window,"shuffleMarkers"),Get(window,"previewGrid"),"handbook preview");
            Call(window,"RecallShuffle");
            Call(window,"CloseShuffle");
            Check(Get(window,"shuffleSession")==session,"page change keeps session");
            var hide=Call(flow,"Suspend","focus",false,false);
            Call(window,"ShowUpdate",hide);
            Check(!overlay.IsVisible && Get(window,"settledMarks")!=null,"hidden outside game, layout kept");
            Call(window,"ShowShuffle");
            var restored=Frame(flow,board,282501);
            Call(window,"ShowUpdate",restored);
            Check(overlay.IsVisible && Get(overlay,"signature")!=null,"same window restored after 120 seconds");
            Check(((Border)Get(window,"shuffleReport")).Visibility==Visibility.Visible,"round report remains selected");
            CheckRings((Canvas)Get(overlay,"layer"),Get(restored,"Grid"),"restored overlay");
            Call(window,"RecallShuffle");
            CheckRings((Canvas)Get(window,"shuffleMarkers"),Get(window,"previewGrid"),"reopened handbook preview");
            var dark=Frame(flow,black,282560);
            Call(window,"ShowUpdate",dark);
            for(int i=1;i<=40;i++)Frame(flow,black,282560+i*100);
            Check(!overlay.IsVisible && (bool)Get(flow,"Ready"),"black frames do not expire result");
            var resized=Frame(flow,Scene(640,360,true),287000,640,360,-10500);
            Call(window,"ShowUpdate",resized);
            Check(overlay.IsVisible && ((R)Get(overlay,"previous")).Width==640 &&
                  ((Array)Get(resized,"Marks")).GetValue(4).ToString()=="Gold","resize preserves labels");
            CheckRings((Canvas)Get(overlay,"layer"),Get(resized,"Grid"),"resized overlay after black frames");
            for(int i=0;i<20;i++)Frame(flow,gone,288000+i*100);
            Call(flow,"Suspend","focus",false,false);
            var after=Frame(flow,board,489000);
            Check((bool)Get(flow,"Ready") && !(bool)Get(after,"Done"),"alt-tab resets partial absence");
            object end=null;
            for(int i=0;i<40;i++) {
                end=Frame(flow,gone,490000+i*100);
                if(end!=null && (bool)Get(end,"Done"))break;
            }
            Check(end!=null && (bool)Get(end,"Done"),"sustained disappearance ends session");
            Call(window,"ShowUpdate",end);
            Check(Get(window,"shuffleSession")==null && Get(window,"shuffleOverlay")==null &&
                Get(window,"settledMarks")!=null,"release overlay and keep handbook record");
            CheckRings((Canvas)Get(window,"shuffleMarkers"),Get(window,"previewGrid"),"handbook record after session end");
            return 0;
        } catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally {
            Call(window,"ShutdownShuffle");window.Close();application.Shutdown();
            if(Directory.Exists(folder)){
                File.Delete(Path.Combine(folder,"collection.json"));
                File.Delete(Path.Combine(folder,"collection.json.bak"));
                Directory.Delete(folder);
            }
        }
    }
}
