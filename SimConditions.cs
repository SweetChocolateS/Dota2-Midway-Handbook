using System;
using System.Collections.Generic;
using System.Linq;

namespace MidwayAtlas {
public sealed class SimCondition {
    public string Id,Title,Group,Icon;
    public int Initial,Max;
}
public sealed partial class SimEngine {
    // All scenario inputs are local to the selected hero. A conditional effect only reads the
    // counter attached to its own ability, equipped item or currently selected keepsake.
    public static int Input(SimPlan p,string id,int initial=0){
        int value;return p.conditions.TryGetValue(id,out value)?value:initial;
    }
    public IEnumerable<SimCondition> Conditions(SimPlan p){
        var list=new List<SimCondition>();var registered=new HashSet<string>();
        string group="",art="";
        Action<string,string,int,int> add=(id,label,initial,max)=>{
            bool shared=id=="attack"||id=="limit_hp"||id=="limit_mp"||id=="target_hp"||id=="silenced";
            if(registered.Add(id))list.Add(new SimCondition{Id=id,Title=label,Group=shared?"面板与目标":group,Icon=shared?Heroes[p.hero].name:art,Initial=initial,Max=max});
        };
        Action<string,string> count=(id,label)=>add(id,label,0,99999);
        group="额外加成";art=Heroes[p.hero].name;
        add("bonus_cast","额外施法距离",0,9999);
        add("extra_hp","额外生命上限",0,99999);
        add("extra_mana","额外魔法上限",0,99999);
        foreach(var k in p.relics){
            var x=k.Substring(Relic.Length);group=Relics[k].name;art=k;
            switch(x){
                case "bristleback":count(x,"身上已有的刺针层数");break;
                case "damathryx_belt":count(x,"奔腾期间有效移动距离");break;
                case "dark_rift_scythe":count(x,"持续期内普通击杀");count(x+"2","持续期内队长击杀");break;
                case "dezun_charm":count(x,"受治疗者的编织层数");break;
                case "drum_magazine":count(x,"瞄准期间攻击次数");break;
                case "false_prophets_manuscripts":count(x,"本关叠加层数");break;
                case "fatal_bonds":count(x,"本次单个目标受到的伤害");count(x+"2","其余连接目标数");break;
                case "fatespinners_threads":count(x,"命运敕令减免的伤害");break;
                case "flak_bombs":count(x,"敌人承受的榴霰弹伤害");break;
                case "frenzied_whistle":count(x,"连续追加冲刺次数");break;
                case "gatling_core":count(x,"站定连续攻击次数");break;
                case "nesting_urn":count(x,"合并的同规格守卫总数");break;
                case "purification":count(x,"本次实际治疗量");break;
                case "pyrebrand":count(x,"受益者额外回复前的每秒生命恢复");break;
                case "serpent_locket":count(x,"剩余毒刺伤害");break;
                case "sharp_shredders":count(x,"超强力量期间击杀数");break;
                case "strygwyrs_tooth":count(x,"血祭生效时的当前生命");break;
                case "sunbreeze_twine":count(x,"束缚击命中英雄数");count(x+"2","命中的非英雄和树木数");break;
                case "swan_song_score":count(x,"本次溢出的伤害");break;
                case "tether":count(x,"本次恢复的生命");count(x+"2","本次恢复的魔法");break;
                case "gorgons_gem":count(x,"本次技能造成的伤害");break;
                case "bladed_fletchettes":case "berserkers_kit":case "counter_helix":
                case "eldwurms_heart":case "healing_hammer":case "juxtapose":case "mark":case "moon_glaive":
                case "napalm_array":case "rage_band":case "tag_team":case "trample_hooves":
                    count("attack","本次普攻伤害（含装备）");break;
                case "overload":count("limit_mp","自身魔法上限");break;
                case "veil_of_avernus":case "oyo_malt_draught":case "healing_ward":case "gravediggers_cloak":
                    count("limit_hp","受益者的生命上限");break;
                case "behemoths_sinew":count(x,"累计标记击杀数");break;
                case "bottomless_gullet":count(x,"普通主目标击杀");count(x+"2","队长主目标击杀");break;
                case "claddish_cutlass":count(x,"当前分裂叠层");break;
                case "commanders_warhorn":count(x,"累计永久攻击奖励");break;
                case "curiosity":count(x,"当前奇心层数（含永久）");break;
                case "engorgers_orb":case "hypnotic_salts":case "veilwalkers_shroud":
                    count(x,"持续期内普通击杀");count(x+"2","队长或首领击杀");break;
                case "executioners_whetstone":count(x,"已斩杀小兵数");break;
                case "frostbite_skull":count(x,"冰封禁制层数");break;
                case "jaw_of_the_vile":count(x,"累计小兵击杀数");count(x+"2","累计队长击杀数");break;
                case "kraken_shell":count(x,"已收集鱼数");break;
                case "moonlit_fletching":count(x,"月神之箭累计击杀");break;
                case "old_pebble":count(x,"获得后完成的战斗关卡数");break;
                case "quantum_knuckles":count(x,"真空拉到的敌人数");break;
                case "stormcrafters_armor":count(x,"目标被击退距离");break;
                case "fire_remnant":if(Heroes[p.hero].attr=="全才")count(x,"本次主属性换算基数");break;
                case "red_mist_war_drum":count(x,"新嘲讽的目标数");break;
                case "training_scope":case "squirrel_scope":count(x,"之前各关累计有效击杀");count(x+"2","本关队长击杀数");break;
                case "tailwind":count(x,"当前普攻叠层");break;
                case "whirling_death":count(x,"活性护甲层数");count(x+"2","此次砍树数");count("armor","未计活性护甲的护甲值");break;
                case "wizards_staff":count(x,"当前施法增幅层数");break;
                case "berserkers_blood":count(x,"灼烧层数");break;
                case "kazurai_katana":count(x,"流血层数");break;
            }
            if(x=="strygwyrs_tooth"||x=="pyrebrand")count("limit_hp","受益者的生命上限");
            if(x=="dark_rift_scythe")count("attack","本次普攻伤害（含装备）");
        }
        for(int i=0;i<6;i++){
            string k=p.bag[i].item;if(k==null)continue;group="第 "+(i+1)+" 格 · "+Items[k].name;art=k;
            string x="@"+i+".";
            switch(k){
                case "item_armlet":case "item_berserkers_sabatons":add(x+"active","开启主动效果",0,1);break;
                case "item_dc_devils_will":count(x+"up","已完成的升级次数");break;
                case "item_watchers_gaze":case "item_desolator":count(x+"kill","累计击杀");count(x+"assist","累计助攻");break;
                case "item_crimson_guard":case "item_dc_vermillion_robe":count("limit_hp","自身生命上限");break;
                case "item_starforge":case "item_hydras_breath":count("target_hp","目标的生命上限");break;
                case "item_bloodthorn":case "item_orchid":count("silenced","沉默期间目标受到的伤害");break;
                case "item_dc_penta_edged_sword":case "item_greater_crit":case "item_lesser_crit":case "item_bfury":
                    count("attack","本次普攻伤害（含装备）");break;
                case "item_dc_arcanists_armor":case "item_consecrated_wraps":count(x+"stacks","当前可用层数");break;
            }
        }
        foreach(var a in Book.augmentPools[p.hero].skills){
            if(!SkillReady(p,a.id))continue;
            group=a.name;art=a.id;
            switch(a.id){
                case "arc_warden_flux_dc":count("flux_seconds","持续作用的秒数");break;
                case "arc_warden_magnetic_field_dc":
                    if(p.relics.Contains(Relic+"double_bubble"))count("fields","同时生效的磁场数");
                    break;
                case "axe_one_man_army_dc":count("axe_armor","触发时的总护甲");break;
                case "axe_culling_blade_dc":count("blade","斩杀护甲层数");break;
                case "bex_shriek":count("shriek","实际命中弹道数");break;
                case "crystal_maiden_glacial_guard":count("mana","本次施法消耗的魔法值");break;
                case "crystal_maiden_freezing_field_dc":count("bursts","同一目标实际爆炸命中数");break;
                case "dark_seer_ion_shell":count("shell","持续命中秒数");break;
                case "dawnbreaker_break_of_dawn_dc":count("dawn","当前层数");break;
                case "dazzle_shadow_wave_dc":count("wave","同一敌人受治疗波波及次数");break;
                case "gyrocopter_rocket_barrage_dc":count("rockets","命中同一敌人的火箭数");break;
                case "hoodwink_acorn_shot":count("acorns","实际命中次数");break;
                case "invoker_quas":case "invoker_wex":case "invoker_exort":add(a.id,"当前环绕的"+a.name+"元素数",0,3);break;
                case "keeper_of_the_light_illuminate":add("illuminate","蓄力进度（百分比）",100,100);break;
                case "kez_echo_slash":count("echo","同一敌人命中的斩击数");break;
                case "kunkka_tidebringer":count("cleave","分裂命中单位数");break;
                case "largo_amphibian_rhapsody":count("rhythm","当前节奏层数");break;
                case "legion_commander_overwhelming_odds_dc":count("odds","范围内普通单位数");count("odds2","范围内队长数");break;
                case "legion_commander_gladiators_unite":count("unite","圈内普通单位阵亡数");count("unite2","圈内队长阵亡数");break;
                case "lina_fiery_soul":count("soul","当前炽魂层数");break;
                case "marci_unleash":count("flurry","打满的连技组数");break;
                case "mars_dauntless_dc":count("mars","附近普通单位数");count("mars2","附近队长数");count("mars3","附近首领数");break;
                case "mirana_arrow":add("arrow","距离加成进度（百分比）",100,100);break;
                case "muerta_supernatural_dc":count("round","已完成关卡数");break;
                case "oracle_purifying_flames_dc":count("heal","治疗叠加层数");break;
                case "shredder_whirling_death_dc":count("timber","砍倒的树木数");break;
                case "shredder_reactive_armor_dc":count("reactive","活性护甲层数");break;
                case "snapfire_lil_shredder":count("shredder","当前减甲叠层");break;
                case "sniper_assassinate_dc":count("assassinate","主目标命中次数");break;
                case "spirit_breaker_greater_bash_dc":count("speed","触发时的移动速度");break;
                case "techies_land_mines":count("mines","命中目标的近距离地雷数");break;
                case "troll_warlord_fervor":count("fervor","当前热血战魂层数");break;
                case "ursa_fury_swipes_dc":count("swipes","当前怒意狂击层数");break;
                case "venomancer_noxious_plague":count("seconds","瘟疫持续秒数");break;
                case "void_spirit_resonant_pulse_dc":count("pulse","命中普通单位数");count("pulse2","命中英雄单位数");break;
                case "windrunner_powershot_dc":add("power","蓄力进度（百分比）",100,100);break;
            }
        }
        group="条件换算";art=Heroes[p.hero].name;
        if(p.bag.Any(s=>s.item=="item_dc_khanda")||p.relics.Contains(Relic+"kazurai_katana")||
            p.relics.Contains(Relic+"double_bubble")||new[]{"hoodwink","kez","sniper","kunkka","mars","snapfire"}.Contains(p.hero))
            count("attack","本次普攻伤害（含装备）");
        return list.OrderBy(x=>x.Group=="面板与目标"?0:1);
    }
    static void AddValue(SimBlock b,string key,double delta,string source){
        var x=b.Get(key);
        if(x==null||delta==0)return;
        x.Value+=delta;x.Source=true;b.Affected=true;x.Details=(x.Details+"\n"+source+"  "+Signed(delta)+x.Unit).Trim();
    }
    static double Count(Work c,string key,double max=99999){
        return Math.Min(Math.Max(0,max),Input(c.Plan,key));
    }
    static double TrackedKills(Work c,SimBlock r,string k){
        double limit=Math.Max(r.Value("max_captains_per_round"),r.Value("max_stacks_per_round"));
        return Count(c,k)+Count(c,k+"2",limit);
    }
    void SumConditions(Work c,double[] stats,ref double hp,ref double atk,ref double aoe) {
        var p=c.Plan;var r=c.Out;
        if(c.Has("gorgons_gem")){
            var raw=Data.attrs[p.hero];
            var gem=r.Powers[Relic+"gorgons_gem"];
            double transfer=(raw[0]+(p.level-1)*raw[3])*gem.Value("str_to_int")/100;
            stats[0]-=transfer;stats[2]+=transfer;
            Derived(gem,"converted","转化的基础力量","",transfer,"基础力量与每级成长之和，不含装备和其他附加属性");
        }
        if(p.hero=="invoker"){
            foreach(var b in r.Skills.Where(x=>Orb(x.Id)>0)){
                int idx=Orb(b.Id)-1;
                double amt=(b.Rank+b.Bonus)*b.Value(new[]{"strength_bonus","agility_bonus","intelligence_bonus"}[idx]);
                stats[idx]+=amt;Derived(b,"orb_attributes","被动"+new[]{"力量","敏捷","智力"}[idx],"",amt,"当前元素总等级 × 每级属性");
            }
        }
        if(p.hero=="axe"&&Count(c,"axe_armor")>0){
            var b=r.Powers["axe_one_man_army_dc"];
            double gain=Count(c,"axe_armor")*b.Value("armor_pct_as_strength")/100;
            stats[0]+=gain;Derived(b,"bonus_strength","护甲换算力量","",gain,"输入的总护甲 × 转化比例");
        }
        foreach(var slot in r.Slots){
            var it=slot.Item;if(it==null)continue;
            string id="@"+it.Index+".";
            if(it.Id=="item_watchers_gaze"||it.Id=="item_desolator"){
                double bonus=Math.Min(it.Value("max_damage"),Input(p,id+"kill")*it.Value("bonus_damage_per_kill")+Input(p,id+"assist")*it.Value("bonus_damage_per_assist"));
                if(bonus>0){atk+=bonus;Derived(it,"kill_bonus","累计攻击加成","",bonus,"击杀与助攻击破奖励，受额外攻击力上限限制");}
            }
            if(it.Id=="item_dc_devils_will"){
                double levels=Input(p,id+"up");
                AddValue(it,"damage",levels*it.Value("damage_per_level"),"累计升级 "+levels+" 次");
                AddValue(it,"cast_range_bonus",levels*it.Value("cast_range_bonus_per_level"),"累计升级 "+levels+" 次");
                AddValue(it,"current_level",levels,"累计升级");
            }
            if(it.Id=="item_dc_arcanists_armor"||it.Id=="item_consecrated_wraps"){
                double stacks=Count(c,id+"stacks",it.Value("wraps_max_stacks",it.Value("abilitycharges")));
                if(stacks>0)Derived(it,"current_shield","当前叠层护盾","",stacks*it.Value("barrier_per_stack"),"每层护盾 × "+F(stacks));
            }
        }
        foreach(var b in r.Relics){
            string id=b.Id.Substring(Relic.Length);double n=Count(c,id),m=Count(c,id+"2");
            switch(id){
                case "old_pebble":
                    n+=1;atk+=n*b.Value("bonus_damage");
                    Derived(b,"stacks","已成长","次",n,"获得时成长一次，每个战斗关卡继续成长");
                    Derived(b,"pebble_atk","基础攻击加成","",n*b.Value("bonus_damage"),"每次攻击加成 × "+F(n));
                    Derived(b,"pebble_def","护甲加成","",n*b.Value("bonus_armor"),"每次护甲加成 × "+F(n));
                    Derived(b,"pebble_ms","移速加成","",n*b.Value("move_speed"),"每次移动速度 × "+F(n));
                    Derived(b,"pebble_as","攻击速度降低","%",n*b.Value("attack_speed_reduction"),"每次攻击速度降低 × "+F(n));break;
                case "bottomless_gullet":
                    double str=(n+m*b.Value("captain_strength_multiplier"))*b.Value("strength_per_kill");stats[0]+=str;
                    if(str>0)Derived(b,"bonus_str","累计力量","",str,"普通击杀与队长倍率合计");break;
                case "training_scope":
                    double total=TrackedKills(c,b,id);
                    if(total<=0)break;
                    stats[1]+=total*b.Value("captain_agility_gain");
                    Derived(b,"captains","累计有效击杀","",total,"往期有效击杀 + 本关不超过上限的击杀");
                    Derived(b,"agility","累计敏捷","",total*b.Value("captain_agility_gain"),"有效击杀 × 单次敏捷");
                    Derived(b,"cast","前摇缩减","%",Math.Min(b.Value("max_cast_point_reduction_pct"),total*b.Value("cast_point_reduction_pct")),"按有效击杀数计算并套用上限");
                    AddValue(r.Powers["sniper_assassinate_dc"],"damage",total*b.Value("captain_damage_gain"),b.Title);break;
                case "quantum_knuckles":
                    stats[2]+=n*b.Value("int_per_enemy");
                    EffectTimes(b,"int_per_enemy","当前智力加成","",n,"真空拉取数");
                    EffectTimes(b,"cleave_radius_pct","分裂范围","",r.Value("dark_seer_vacuum_dc","radius")/100,"真空半径 ÷ 100");break;
                case "curiosity":
                    if(n==0)break;
                    atk+=n*b.Value("curiosity_attack_damage");aoe+=n*b.Value("curiosity_aoe_bonus");
                    Derived(b,"aoe","累计范围加成","",n*b.Value("curiosity_aoe_bonus"),"每层作用范围 × "+n);
                    Derived(b,"amp","累计时长加成","%",n*b.Value("curiosity_modifier_amp"),"每层延长比例 × "+n);
                    Derived(b,"atk","累计攻击加成","",n*b.Value("curiosity_attack_damage"),"每层攻击 × "+n);break;
                case "jaw_of_the_vile":
                    double health=Math.Floor(n/Math.Max(1,b.Value("creep_kills_per_health")))*b.Value("health_per_creep_kills")+m*b.Value("health_per_captain_kill");
                    hp+=health;if(health>0)Derived(b,"total_hp","累计生命上限","",health,"完整小兵击杀组数与队长奖励相加");break;
            }
        }
    }
}
}
