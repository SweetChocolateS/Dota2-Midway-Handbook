using System;
using System.Collections.Generic;
using System.Linq;

namespace MidwayAtlas {
public sealed partial class SimEngine {
    // The effect coefficient and its input skill can both be enhanced. Always read the
    // finished skill after its direct modifiers, stacks and extra levels have been applied.
    sealed class RatioEffect {
        public readonly string RelicKey,Skill,Field,Rate,Caption,Unit;
        public RatioEffect(string relic,string skill,string field,string rate,string name,string unit=""){
            RelicKey=Relic+relic;Skill=skill;Field=field;Rate=rate;Caption=name;Unit=unit;
        }
    }
    static readonly RatioEffect[] Transfers={
        new RatioEffect("aether_echoes","void_spirit_aether_remnant_dc","impact_damage","remnant_effectiveness_pct","传送残阴伤害"),
        new RatioEffect("aether_echoes","void_spirit_aether_remnant_dc","pull_duration","remnant_effectiveness_pct","传送残阴牵引时间","秒"),
        new RatioEffect("aviators_radio","gyrocopter_call_down","damage","call_down_power_pct","单次追加打击伤害"),
        new RatioEffect("aviators_radio","gyrocopter_call_down","slow_duration","call_down_power_pct","追加减速时间","秒"),
        new RatioEffect("barbed_plate","shredder_chakram","pass_damage","damage_pct","小飞轮穿越伤害"),
        new RatioEffect("bear_scouts_sash","ursa_fury_swipes_dc","damage_per_stack","cub_swipes_modifier","熊崽每层附伤"),
        new RatioEffect("berserkers_kit","troll_warlord_berserkers_rage","ensnare_duration","rage_effect_pct","诱捕时间","秒"),
        new RatioEffect("berserkers_kit","troll_warlord_berserkers_rage","maim_duration","rage_effect_pct","残废时间","秒"),
        new RatioEffect("berserkers_kit","troll_warlord_berserkers_rage","maim_damage","rage_effect_pct","残废伤害"),
        new RatioEffect("blastfire_wraith","arc_warden_spark_wraith_dc","spark_damage_base","spark_damage_pct","普攻触发幽魂伤害"),
        new RatioEffect("bloated_bilesac","bex_cosmic_horrors","impact_damage","impact_pct","死亡爆炸伤害"),
        new RatioEffect("bloated_bilesac","bex_cosmic_horrors","impact_madness","impact_pct","死亡爆炸疯狂值"),
        new RatioEffect("bloody_stew","axe_battle_hunger_dc","heal_per_second","ally_heal_pct","队友每秒治疗"),
        new RatioEffect("bloody_stew","axe_battle_hunger_dc","lifesteal_percent","ally_heal_pct","分享的吸血比例","%"),
        new RatioEffect("boomstick","mars_spear_dc","damage","explosion_damage_pct","每次爆炸伤害"),
        new RatioEffect("bronze_legion_emblem","legion_commander_overwhelming_odds_dc","radius","odds_factor_pct","自动打击范围"),
        new RatioEffect("bronze_legion_emblem","legion_commander_overwhelming_odds_dc","bonus_attack_speed","odds_factor_pct","单次自动打击攻速"),
        new RatioEffect("bronze_legion_emblem","legion_commander_overwhelming_odds_dc","shield","odds_factor_pct","自动打击魔晶护盾"),
        new RatioEffect("deadeye_flintlocks","muerta_dead_shot","damage","bounce_strength_pct","触发弹无虚发的伤害"),
        new RatioEffect("frostbound_compass","invoker_cold_snap_dc","freeze_damage","icicle_damage_pct","每根冰锥伤害"),
        new RatioEffect("frostbound_compass","invoker_ice_wall","damage_per_second","ice_wall_damage_pct","冰墙每秒伤害"),
        new RatioEffect("frostbound_compass","invoker_ice_wall","slow","ice_wall_slow_pct","冰墙移速变化","%"),
        new RatioEffect("gleaming_hammer","dawnbreaker_solar_guardian","radius","solar_guardian_radius_pct","重锤光环范围"),
        new RatioEffect("gleaming_hammer","dawnbreaker_solar_guardian","base_damage","solar_guardian_pct","每次脉冲伤害"),
        new RatioEffect("gleaming_hammer","dawnbreaker_solar_guardian","base_heal","solar_guardian_pct","每次脉冲治疗"),
        new RatioEffect("heavy_dice","spirit_breaker_greater_bash_dc","chance_pct","rebash_chance_pct","每次续击概率","%"),
        new RatioEffect("heavy_dice","spirit_breaker_greater_bash_dc","calc_damage","bash_lifesteal_pct","单次重击治疗"),
        new RatioEffect("imperators_regalia","spirit_breaker_greater_bash_dc","calc_damage","bash_effectiveness_pct","分身重击伤害"),
        new RatioEffect("ishkafels_kaleidoscope","dark_seer_ion_shell","duration","ground_duration_pct","地面外壳时间","秒"),
        new RatioEffect("kraws_old_faithful","kez_raptor_dance","base_damage","image_damage_pct","镜像每击基础伤害"),
        new RatioEffect("kraws_old_faithful","kez_raptor_dance","radius","image_radius_pct","镜像打击范围"),
        new RatioEffect("lifeline_chain","shredder_timber_chain_dc","damage","barrier_pct","锯链护盾"),
        new RatioEffect("pyromancers_flint","oracle_purifying_flames_dc","damage","efficacy_pct","联动涤罪之焰伤害"),
        new RatioEffect("pyromancers_flint","oracle_purifying_flames_dc","heal_per_second","efficacy_pct","联动每秒治疗"),
        new RatioEffect("resounding_gong","invoker_deafening_blast","disarm_duration","confusion_duration_pct","混乱持续时间","秒"),
        new RatioEffect("royal_escort_sash","marci_bodyguard_dc","shared_barrier","barrier_multiplier","共享护盾容量"),
        new RatioEffect("sanctified_shroud","keeper_of_the_light_blinding_light","miss_rate","barrier_pct","护盾容量"),
        new RatioEffect("sanctified_shroud","keeper_of_the_light_blinding_light","duration","duration_pct","护盾时间","秒"),
        new RatioEffect("sea_legs","kunkka_torrent","torrent_damage","torrent_power_pct","移动触发洪流伤害"),
        new RatioEffect("spiteblood_gland","venomancer_noxious_plague","impact_damage","plague_damage_pct","触发瘟疫初始伤害"),
        new RatioEffect("spiteblood_gland","venomancer_noxious_plague","flat_damage_per_second","plague_damage_pct","触发瘟疫每秒伤害"),
        new RatioEffect("springstep_boots","marci_unleash","pulse_damage","fury_effectiveness_pct","落地连技脉冲伤害"),
        new RatioEffect("stomping_metronome","largo_frogstomp","damage_per_stomp","frogstomp_damage_pct","节拍触发践踏伤害"),
        new RatioEffect("sunburst_quiver","mirana_celestial_quiver_dc","bonus_damage","quiver_bonus_pct","普攻附加魔法伤害"),
        new RatioEffect("sunburst_quiver","mirana_celestial_quiver_dc","bonus_potency","quiver_bonus_pct","附加物品威力","%"),
        new RatioEffect("tiny_boat","kunkka_ghostship","abilitydamage","boat_factor_pct","小船伤害"),
        new RatioEffect("wheel_of_fortune","oracle_fortunes_end_dc","damage","crit_multiplier","暴击时伤害"),
        new RatioEffect("whirlwind_rig","shredder_whirling_death_dc","whirling_damage","whirling_death_pct","单次旋风基础伤害"),
        new RatioEffect("whirlwind_rig","shredder_whirling_death_dc","tree","whirling_death_pct","单次旋风含砍树伤害")
    };
    void FinishRelics(Work c){
        var r=c.Out;
        foreach(var map in Transfers){
            SimBlock relic,skill;
            if(!r.Powers.TryGetValue(map.RelicKey,out relic)||!r.Powers.TryGetValue(map.Skill,out skill))continue;
            var amount=skill.Get(map.Field);var pct=relic.Get(map.Rate);
            if(amount==null||pct==null)continue;
            string origin=skill.Title+" · "+amount.Name+" "+F(amount.Value)+" × "+pct.Name+" "+F(pct.Value)+"%";
            string key="linked_"+map.Field;
            if(amount.Derived||pct.Derived)Derived(relic,key,map.Caption,map.Unit,amount.Value*pct.Value/100,origin);
            else relic.Add(key,map.Caption,map.Unit,amount.Base*pct.Base/100,amount.Value*pct.Value/100,origin,amount.Source||pct.Source);
        }
        foreach(var b in r.Relics)FinishRelic(c,b);
    }
    static void ConditionalPercent(SimBlock b,string key,string title,double amount,string rate,string name,string unit=""){
        if(amount<=0)return;
        var field=b.Get(rate);if(field==null)return;
        Derived(b,key,title,unit,amount*field.Value/100,name+" "+F(amount)+" × "+field.Name+" "+F(field.Value)+"%");
    }
    void FinishRelic(Work c,SimBlock b){
        var r=c.Out;
        string id=b.Id.Substring(Relic.Length);
        double n=Count(c,id),m=Count(c,id+"2");
        double hit=Count(c,"attack"),hp=Count(c,"limit_hp"),mp=Count(c,"limit_mp");
        const string atk="本次普攻伤害",maxHp="生命上限";
        switch(id){
            case "bandits_net":
                if(b.Value("pulse_interval")>0)Derived(b,"tree_pulses","每棵树完整周期","次",Math.Floor(b.Value("tree_duration")/b.Value("pulse_interval")),"树木持续时间 ÷ 触发间隔，取完整周期");
                break;
            case "barbed_plate":
                double armor=Math.Min(Count(c,"reactive"),r.Value("shredder_reactive_armor_dc","stack_limit"));
                if(armor>0&&b.Value("stacks_per_chakram")>0)Derived(b,"satellites","环绕小飞轮","枚",Math.Floor(armor/b.Value("stacks_per_chakram")),"有效活性护甲层数 ÷ 每枚所需层数");
                break;
            case "berserkers_kit":ConditionalPercent(b,"instant","即时攻击伤害",hit,"rage_effect_pct",atk);break;
            case "bladed_fletchettes":ConditionalPercent(b,"retaliate","回击伤害",hit,"attack_damage_pct",atk);break;
            case "bloated_bilesac":
                ConditionalPercent(b,"lesser_explosion","小魔物爆炸伤害",b.Value("linked_impact_damage"),"lesser_horror_pct","魔物死亡爆炸伤害");break;
            case "bristleback":
                Derived(b,"quill","当前刺针伤害","",Math.Min(b.Value("quill_max_damage"),b.Value("quill_base_damage")+n*b.Value("quill_stack_damage")),"基础 + 已有层数 × 每层伤害，最高 "+F(b.Value("quill_max_damage")));break;
            case "captains_wheel":
                if(b.Value("torrent_storm_interval")>0)Derived(b,"cycles","完整洪流周期","次",Math.Floor(b.Value("torrent_storm_duration")/b.Value("torrent_storm_interval")),"风暴持续时间 ÷ 洪流间隔，取完整周期");
                break;
            case "cluster_charge":
                double main=r.Value("techies_sticky_bomb","damage");
                double small=main*Math.Max(0,1-b.Value("damage_falloff_pct")/100);
                Derived(b,"split","每枚小炸弹伤害","",small,"粘性炸弹伤害 × 衰减后比例");
                Derived(b,"all_bombs","大小炸弹全命中","",main+b.Value("extra_bombs")*small,"原伤害 + 小炸弹数量 × 每枚伤害");break;
            case "counter_helix":ConditionalPercent(b,"helix","旋斩纯粹伤害",hit,"damage_pct",atk);break;
            case "curse_whistle":
                Derived(b,"heal","单次尖啸治疗","",r.Value("bex_shriek","damage"),"舒格斯尖啸单次伤害等额转为治疗");break;
            case "damathryx_belt":
                if(b.Value("heal_distance")>0&&n>0)EffectTimes(b,"heal_amount","累计治疗","",Math.Floor(n/b.Value("heal_distance")),"已走完整段数");break;
            case "dark_rift_scythe":
                if(n+m>0){
                    double range=b.Value("cleave_distance_base")+(n+m*b.Value("captain_kill_distance_multiplier"))*b.Value("distance_per_kill");
                    Derived(b,"cleave_range","当前分裂距离","",Math.Min(range,b.Value("max_distance")),"基础距离 + 折算击杀数 × 每次加成，最高 "+F(b.Value("max_distance")));
                    ConditionalPercent(b,"cleave","分裂伤害",hit,"cleave_damage_pct",atk);
                }break;
            case "dezun_charm":EffectTimes(b,"barrier_per_weave_stack","物理护盾","",n,"编织层数");break;
            case "dirty_claws":
                double after=Math.Min(r.Value("ursa_fury_swipes_dc","max_swipe_stack"),Count(c,"swipes")+b.Value("stacks_applied"));
                Derived(b,"claw_extra","震撼大地额外伤害","",after*r.Value("ursa_fury_swipes_dc","damage_per_stack"),"命中后 "+F(after)+" 层 × 怒意狂击每层附伤");break;
            case "drum_magazine":EffectTimes(b,"attack_speed_per_attack","本次瞄准累计攻速","",n,"瞄准期间攻击次数");break;
            case "eldwurms_heart":ConditionalPercent(b,"splash","龙形态溅射伤害",hit,"ranged_splash_damage_pct",atk);break;
            case "false_prophets_manuscripts":
                EffectTimes(b,"bonus_damage_amp_pct","队友累计伤害增强","%",n,"本关叠层");
                EffectTimes(b,"bonus_movespeed_pct","队友累计移速加成","%",n,"本关叠层");
                EffectTimes(b,"calc_bonus_damage_amp_pct","自身累计伤害增强","%",b.Value("oracle_bonus_multiplier"),"神谕者倍率");
                EffectTimes(b,"calc_bonus_movespeed_pct","自身累计移速加成","%",b.Value("oracle_bonus_multiplier"),"神谕者倍率");break;
            case "fatal_bonds":
                ConditionalPercent(b,"share","单个其余目标伤害",n,"damage_share_pct","原伤害");
                EffectTimes(b,"share","连锁伤害总和","",m,"其余连接目标数");break;
            case "fatespinners_threads":
                if(n>=b.Value("min_damage_threshold"))ConditionalPercent(b,"reflect","反弹魔法伤害",n,"reflect_damage_pct","减免量");break;
            case "flak_bombs":ConditionalPercent(b,"explosion","死亡爆炸伤害",n,"damage_pct","承受的榴霰弹伤害");break;
            case "frenzied_whistle":
                double charges=Math.Min(n,b.Value("max_charges"));
                EffectTimes(b,"bonus_speed_per_charge","累计额外移速","",charges,"追加次数");
                if(charges>0)Derived(b,"mp_cost","连锁总魔耗","",r.Value("spirit_breaker_charge_of_darkness_dc","abilitymanacost")*(charges+1),"暗影冲刺面板魔耗 ×（1 + 追加冲刺次数）");
                break;
            case "gatling_core":EffectTimes(b,"attack_speed_per_stack","当前额外攻速","",Math.Min(n,b.Value("max_stacks")),"有效层数");break;
            case "gorgons_gem":ConditionalPercent(b,"leech","本次吸取魔法",n,"mana_leech_from_spells","技能伤害");break;
            case "gravediggers_cloak":ConditionalPercent(b,"heal","每次击杀治疗",hp,"max_health_heal_pct",maxHp);break;
            case "healing_hammer":
                ConditionalPercent(b,"bonus_damage","每次额外纯粹伤害",hit,"bonus_pure_damage_pct",atk);
                ConditionalPercent(b,"heal","消耗一层治疗",hit,"heal_percent",atk);break;
            case "healing_ward":ConditionalPercent(b,"heal","每秒治疗",hp,"heal_pct",maxHp);break;
            case "juxtapose":
                ConditionalPercent(b,"illusion","幻象单次普攻",hit,"tooltip_illusion_damage",atk);
                Derived(b,"duration_child","幻象生成的幻象时间","秒",b.Value("illusion_duration")/2,"原幻象持续时间 × 50%");break;
            case "mark":ConditionalPercent(b,"crit","标记目标暴击伤害",hit,"base_crit_pct",atk);break;
            case "meteoric_lodestone":
                Derived(b,"meteors","本次陨石总数","颗",1+b.Value("bonus_meteors"),"基础 1 颗 + 额外陨石");
                Derived(b,"meteor_hit","同步命中直接伤害","",b.Value("meteors")*r.Value("invoker_chaos_meteor_dc","main_damage"),"陨石数量 × 每颗单次直接伤害，不计灼烧");break;
            case "moon_glaive":
                if(hit>0){
                    double current=hit,total=0,factor=Math.Max(0,1-b.Value("damage_reduction_percent")/100);
                    int count=(int)b.Value("bounces");
                    for(int i=1;i<=count;i++){current*=factor;total+=current;}
                    Derived(b,"first","首次弹跳伤害","",hit*factor,"普攻伤害 × 每次保留比例");
                    Derived(b,"last","末次弹跳伤害","",current,"每次保留 "+F(factor*100)+"%，共 "+count+" 跳");
                    Derived(b,"bounce_total","全部弹跳合计","",total,"逐跳累加，不含首次普攻");
                }break;
            case "napalm_array":
                ConditionalPercent(b,"burn","火径单次伤害",hit,"attack_damage_pct",atk);
                if(b.Value("burn_interval")>0)EffectTimes(b,"burn","完整周期伤害","",Math.Floor(b.Value("trail_duration")/b.Value("burn_interval")),"完整周期数");
                break;
            case "nesting_urn":
                if(n>1){
                    ConditionalPercent(b,"ward_hp","合体生命上限",n*r.Value("venomancer_plague_ward","ward_max_health"),"health_pct","同规格守卫生命总和");
                    ConditionalPercent(b,"ward_atk","合体攻击力",n*r.Value("venomancer_plague_ward","ward_base_damage"),"damage_pct","同规格守卫攻击总和");
                }break;
            case "overload":
                ConditionalPercent(b,"discharge","每次附加伤害",mp,"max_mana_pct_damage","魔法上限");
                EffectTimes(b,"discharge","全部充能总伤害","",b.Value("charges_per_cast"),"强化攻击次数");break;
            case "oyo_malt_draught":ConditionalPercent(b,"heal","低血量每秒额外恢复",hp,"max_hp_regen",maxHp);break;
            case "purification":ConditionalPercent(b,"outburst","治疗转范围伤害",n,"heal_to_damage_pct","治疗量");break;
            case "pyrebrand":
                ConditionalPercent(b,"regen","每秒额外生命恢复",hp,"max_health_regen_pct",maxHp);
                if(hp>0)ConditionalPercent(b,"burn","灼烧每秒伤害",n+b.Value("regen"),"burn_regen_pct","计入额外回复后的每秒恢复");
                break;
            case "rage_band":ConditionalPercent(b,"rage_atk","单次远程攻击",hit,"rage_attack_damage_pct",atk);break;
            case "reverberating_gloves":
                var pulse=r.Powers["void_spirit_resonant_pulse_dc"];
                ConditionalPercent(b,"attack_speed","护盾提供攻速",pulse.Value("barrier",pulse.Value("base_absorb_amount")),"attack_speed_pct","计入命中后的初始护盾");break;
            case "sawed_off_barrel":
                var shot=r.Powers["sniper_headshot_dc"];
                Derived(b,"headshot","本次爆头额外伤害","",shot.Value("damage")*b.Value("headshot_damage_multiplier"),"爆头额外伤害 × 爆头伤害倍率");
                Derived(b,"slow","减速时长","秒",shot.Value("slow_duration")*b.Value("headshot_multiplier"),"减速持续时间 × 爆头减速倍率");
                Derived(b,"knockback","击退距离","",shot.Value("knockback_distance")*b.Value("headshot_multiplier")*b.Value("knockback_pct")/100,"基础击退距离 × 减速倍率 × 击退比例");
                if(hit>0)Derived(b,"full_hit","计入普攻伤害","",hit+b.Value("headshot"),"普攻伤害 + 本次爆头额外伤害");break;
            case "serpent_locket":ConditionalPercent(b,"burst","立即结算伤害",n,"burst_damage_pct","剩余毒刺伤害");break;
            case "sharp_shredders":
                if(n>0)Derived(b,"attacks","累计可用攻击次数","次",r.Value("ursa_overpower","max_attacks")+n*b.Value("base_stacks"),"原攻击次数 + 击杀增加次数，未扣已消耗次数");break;
            case "stonehall_gauntlet":ConditionalPercent(b,"ally","队友触发概率",b.Value("courage_chance_pct"),"ally_chance_multiplier_pct","自身触发概率","%");break;
            case "strygwyrs_tooth":
                ConditionalPercent(b,"kill","击杀回复生命",hp,"max_health_on_kill",maxHp);
                if(n>0)Derived(b,"blood","血祭伤害","",b.Value("blood_rite_damage")+n*b.Value("blood_rite_current_health_pct")/100,"固定伤害 + 生效时当前生命 × 生命比例");break;
            case "sunbreeze_twine":
                if(n+m>0)Derived(b,"amplify","累计伤害增强","%",b.Value("damage_amp_per_hero")*(n+m*b.Value("creep_tree_amp_pct")/100),"每个英雄加成 ×（命中英雄数 + 非英雄及树木数 × 折算比例）");break;
            case "swan_song_score":ConditionalPercent(b,"splash","爆炸伤害",n,"explosion_pct","溢出伤害");break;
            case "tag_team":
                ConditionalPercent(b,"punch","海象神拳暴击",hit,"punch_crit_pct",atk);
                ConditionalPercent(b,"kick","海象飞踢暴击",hit,"kick_crit_pct",atk);break;
            case "tether":
                ConditionalPercent(b,"shared_hp","队友获得生命",n,"tether_heal_amp","自身恢复生命");
                ConditionalPercent(b,"shared_mp","队友获得魔法",m,"tether_mana_amp","自身恢复魔法");break;
            case "trample_hooves":ConditionalPercent(b,"step","每次践踏伤害",hit,"attack_reduction",atk);break;
            case "veil_of_avernus":
                ConditionalPercent(b,"initial","初始护盾容量",hp,"health_to_barrier_pct",maxHp);
                ConditionalPercent(b,"explosion","护盾爆炸伤害",b.Value("initial"),"explosion_damage_pct","初始护盾");break;
        }
    }
}
}
