using System;
using System.Collections.Generic;
using System.Linq;

namespace MidwayAtlas {
public sealed partial class SimEngine {
    static void EffectTimes(SimBlock b,string f,string title,string unit,double n,string what){
        var v=b.Get(f);if(v==null||n<=0)return;
        Derived(b,"calc_"+f,title,unit,v.Value*n,v.Name+" "+F(v.Value)+" × "+what+" "+F(n));
    }
    static void ExtendTime(Work c,SimBlock relic,string skill,string key,double extension){
        SimBlock b=c.Out.Powers[skill];
        double limit=b.Value(key)*relic.Value("max_bonus_duration_pct")/100;
        if(extension>0)Derived(b,"extended","击杀后持续时间","秒",b.Value(key)+Math.Min(limit,extension),
            relic.Title+" · 原时长 "+F(b.Value(key))+" 秒，延长 "+F(extension)+" 秒，最多延长 "+F(limit)+" 秒");
    }
    static void AddConditional(SimBlock b,string key,string title,string unit,double value,string explain){
        if(value!=0)Derived(b,key,title,unit,value,explain);
    }
    void ItemCombinations(Work c,SimBlock b,double[] stats,double attack){
        double hp=Count(c,"limit_hp"),target=Count(c,"target_hp");
        switch(b.Id){
            case "item_dc_havoc_hammer":
                Derived(b,"hammer_hit","主动魔法伤害","",b.Value("nuke_base_dmg")+b.Value("nuke_str_dmg")*stats[0],"基础伤害 + 力量 "+F(stats[0])+" × 力量伤害倍率");break;
            case "item_dc_minotaur_horn":
                ConditionalPercent(b,"charge_hit","按冲锋速度计算伤害",b.Value("movement_speed"),"movement_speed_damage_multiplier","冲锋速度");break;
            case "item_witch_blade":case "item_devastator":
                Derived(b,"poison_tick","每秒智力毒伤","",stats[2]*b.Value("int_damage_multiplier"),"智力 "+F(stats[2])+" × 智力伤害倍率");
                EffectTimes(b,"poison_tick","完整时长毒伤","",b.Value("slow_duration"),"持续秒数");
                ConditionalPercent(b,"building","建筑每秒毒伤",b.Value("poison_tick"),"building_effectiveness_pct","每秒毒伤");break;
            case "item_orchid":case "item_bloodthorn":
                ConditionalPercent(b,"silence_total","结束时额外伤害",Count(c,"silenced"),"silence_damage_percent","沉默期间总伤害");break;
            case "item_hydras_breath":
                ConditionalPercent(b,"venom","每秒毒伤",target,"poison_damage_per_second","目标生命上限");
                EffectTimes(b,"venom","完整时长毒伤","",b.Value("poison_duration"),"持续秒数");break;
            case "item_dc_penta_edged_sword":case "item_greater_crit":case "item_lesser_crit":
                ConditionalPercent(b,"attack_crit","暴击时伤害",attack,"crit_multiplier","普攻伤害");break;
            case "item_bfury":
                ConditionalPercent(b,"cleave","分裂伤害",attack,"cleave_damage_percent","普攻伤害");
                ConditionalPercent(b,"cleave_unit","对普通单位分裂伤害",attack,"cleave_damage_percent_creep","普攻伤害");break;
            case "item_crimson_guard":case "item_dc_vermillion_robe":
                if(hp>0){
                    double block=b.Value("block_damage_active")+hp*b.Value("max_hp_pct")/100;
                    Derived(b,"block","主动单次格挡","",block,"主动格挡基础值 + 生命上限 × 生命比例");
                    if(b.Id=="item_dc_vermillion_robe")Derived(b,"blast","主动爆发伤害","",b.Value("nuke_base_damage")+hp*b.Value("nuke_max_hp_pct")/100,"基础爆发伤害 + 生命上限 × 伤害比例");
                }break;
            case "item_meteor_hammer":case "item_starforge":
                EffectTimes(b,"burn_dps_units","完整灼烧伤害","",b.Value("burn_duration"),"持续秒数");
                if(b.Id=="item_starforge")EffectTimes(b,"burn_per_second","独立被动灼烧伤害","",b.Value("passive_debuff_duration"),"被动持续秒数");
                if(b.Id=="item_meteor_hammer"||target>0){
                    double strike=b.Value("impact_damage_units")+target*b.Value("impact_damage_units_pct_health")/100;
                    if(b.Id=="item_starforge")Derived(b,"impact","含目标生命的落地伤害","",strike,"落地伤害 + 目标生命上限 × 生命比例");
                    Derived(b,"meteor","落地与主动灼烧合计","",strike+b.Value("calc_burn_dps_units"),"落地伤害 + 完整灼烧，不含被动");
                }break;
        }
    }
    static void Converted(SimBlock b,string key,string title,string unit,string input,string proportion,string detail,bool bonus=false){
        var amount=b.Get(input);var pct=b.Get(proportion);
        if(amount==null||pct==null)return;
        double before=amount.Base*((bonus?1:0)+pct.Base/100);
        double after=amount.Value*((bonus?1:0)+pct.Value/100);
        b.Add(key,title,unit,before,after,detail,amount.Source||pct.Source);
    }
    void Scenarios(Work c,double[] stats){
        var r=c.Out;var p=c.Plan;
        double attack=Count(c,"attack");
        foreach(var b in r.Relics){
            string id=b.Id.Substring(Relic.Length);double n=Count(c,id),m=Count(c,id+"2");
            switch(id){
                case "blade_dance":
                    EffectTimes(b,"agility_crit_multiplier","敏捷提供的暴击倍率","%",stats[1],"敏捷");break;
                case "caustic_finale":
                    AttributeFormula(r,id,"explosion_damage","explosion_pct","死亡爆炸伤害",stats.Sum(),"全属性总和");break;
                case "wisp_spirits":
                    AttributeFormula(r,id,"explosion_damage","explosion_damage_attributes_pct","幽魂爆炸伤害",stats.Sum(),"全属性总和");
                    EffectTimes(b,"explosion_damage_attributes_pct_total","穿过普通单位伤害","",b.Value("pass_damage_pct")/100,"穿过伤害系数");break;
                case "fire_remnant":
                    int idx=Array.IndexOf(new[]{"力量","敏捷","智力"},Heroes[p.hero].attr);
                    double primary=idx<0?n:stats[idx];
                    EffectTimes(b,"remnant_primary_pct","残焰爆发伤害","",primary/100,"主属性 ÷ 100");
                    EffectTimes(b,"immolation_primary_pct","每秒灼烧伤害","",primary/100,"主属性 ÷ 100");break;
                case "frogling_flippers":
                    double bonus=Math.Floor(stats[0]/Math.Max(1,b.Value("strength_step")))*b.Value("damage_pct_per_strength_step");
                    var stomp=r.Powers["largo_frogstomp"];
                    AddValue(stomp,"damage_per_stomp",stomp.Value("damage_per_stomp")*bonus/100,b.Title+" · 力量换算 "+F(bonus)+"%");
                    Derived(b,"from_strength","当前伤害加成","%",bonus,"完整力量档数 × 每档加成");break;
                case "stormcrafters_armor":
                    Derived(b,"push_damage","击退伤害","",stats[2]*b.Value("int_damage_pct")/100+n*b.Value("damage_pct")/100,"智力 × 智力系数 + 击退距离 × 距离系数");break;
                case "behemoths_sinew":
                    AddValue(r.Powers["windrunner_powershot_dc"],"powershot_damage",n*b.Value("damage_per_marked_kill"),b.Title+" · "+n+" 次击杀");break;
                case "bottomless_gullet":
                    EffectTimes(b,"barrier_strength_multiplier","击杀护盾","",stats[0],"力量");break;
                case "claddish_cutlass":
                    EffectTimes(b,"bonus_pct_per_stack","叠层移速与攻击加成","%",Math.Min(n,b.Value("max_stacks")),"有效层数");break;
                case "commanders_warhorn":
                    if(n>0)Derived(b,"trooper","步兵攻击","",b.Value("trooper_base_damage")+n*b.Value("trooper_base_damage_multiplier"),"基础攻击 + 永久奖励 × 倍率");break;
                case "engorgers_orb":
                    ExtendTime(c,b,"bex_howling_mass","duration",n*b.Value("unit_duration")+m*b.Value("captain_duration"));
                    AddValue(r.Powers["bex_howling_mass"],"damage_radius",(n+m)*b.Value("aoe_per_kill"),b.Title);break;
                case "hypnotic_salts":
                    ExtendTime(c,b,"troll_warlord_battle_trance","trance_duration",n*b.Value("duration_per_kill")+m*b.Value("duration_per_captain_kill"));break;
                case "veilwalkers_shroud":
                    ExtendTime(c,b,"muerta_pierce_the_veil","duration",n*b.Value("kill_extension")+m*b.Value("captain_kill_extension"));break;
                case "executioners_whetstone":
                    if(n>0)Derived(r.Powers["axe_culling_blade_dc"],"stored","消耗积攒后的伤害","",r.Value("axe_culling_blade_dc","damage")+n*b.Value("damage_per_creep"),b.Title+" · 面板伤害 + 小兵数 × 额外伤害");break;
                case "frostbite_skull":
                    EffectTimes(b,"slow_pct","累计移速降低","%",n,"层数");
                    if(n>0){
                        double bonusTick=stats[2]*b.Value("int_damage_pct")/100*n;
                        Derived(b,"tick","每秒智力伤害","",bonusTick,"智力 × 每层比例 × 层数");
                        Derived(b,"tick_total","叠层后每秒总伤害","",b.Value("base_damage")+bonusTick,"基础伤害 + 每层的智力伤害 × 层数");
                    }break;
                case "kraken_shell":
                    AddValue(b,"damage_block",n*b.Value("fish_damage_block"),"收集 "+n+" 条鱼");EffectTimes(b,"fish_attack_range","累计攻击距离","",n,"收集数");break;
                case "moonlit_fletching":
                    EffectTimes(b,"damage_per_kill_pct","永久伤害加成","%",n,"有效击杀");break;
                case "red_mist_war_drum":
                    AddValue(b,"active_duration",Math.Min(n*b.Value("duration_per_taunt"),b.Value("active_duration")*b.Value("max_bonus_duration_pct")/100),"新嘲讽目标，计入延长上限");
                    EffectTimes(b,"armor_per_taunt","累计护甲","",n,"新嘲讽目标");break;
                case "squirrel_scope":
                    EffectTimes(b,"spell_amp_per_captain","永久技能增强","%",TrackedKills(c,b,id),"已按每关上限计入的击杀数");break;
                case "tailwind":
                    EffectTimes(b,"movespeed_bonus","叠层移速加成","%",n,"当前层数");EffectTimes(b,"evasion_per_stack","叠层闪避","%",n,"当前层数");break;
                case "berserkers_blood":
                    EffectTimes(b,"burn_damage_per_stack","叠层灼烧每秒伤害","",n,"灼烧层数");break;
                case "kazurai_katana":
                    if(n>0&&attack>0)Derived(b,"bleed","叠层流血每秒伤害","",n*attack*b.Value("katana_bleed_attack_damage_pct")/100,"普攻伤害 × 每层比例 × 层数");break;
                case "whirling_death":
                    double stacks=Math.Min(n,b.Value("armor_max_stacks"));
                    EffectTimes(b,"armor_per_stack","叠层护甲","",stacks,"有效层数");
                    EffectTimes(b,"hp_regen_per_stack","叠层每秒生命恢复","",stacks,"有效层数");
                    double armor=Count(c,"armor")+stacks*b.Value("armor_per_stack");
                    if(armor>0||m>0)Derived(b,"whirl_damage","单次旋刃伤害","",b.Value("whirling_damage")+armor*b.Value("damage_per_armor")+m*b.Value("tree_damage_scale"),
                        "基础伤害 + 护甲 "+F(armor)+" × 护甲系数 + 砍树数 × 单棵加成");break;
                case "wizards_staff":
                    double multiplier=1+n*b.Value("empower_pct")/100;
                    if(n>0){EffectTimes(b,"int_damage_pct_total","增幅后每秒伤害","",multiplier,"施法倍率");EffectTimes(b,"radius","增幅后作用范围","",multiplier,"施法倍率");}break;
            }
        }
        foreach(var x in r.Slots){
            var it=x.Item;if(it==null)continue;
            if(it.Id=="item_dc_giants_ring")EffectTimes(it,"pct_str_damage_per_second","每秒踩踏伤害","",stats[0]/100,"力量 ÷ 100");
            ItemCombinations(c,it,stats,attack);
            if(it.Id=="item_dc_khanda"&&attack>0){
                double baseDamage=it.Value("bonus_spell_damage"),extra=attack*it.Value("attack_damage_pct")/100;
                Derived(it,"single","触发伤害","",baseDamage+extra,"基础技能伤害 + 普攻伤害 × 系数");
                Derived(it,"crit","触发暴击伤害","",baseDamage+extra*it.Value("crit_multiplier")/100,"只有攻击力部分乘以暴击倍率");
            }
            if(it.Id=="item_wand_of_the_brine"&&it.Value("heal_tick_interval")>0)
                EffectTimes(it,"bubble_heal_per_tick","完整周期治疗量","",Math.Floor(it.Value("bubble_duration")/it.Value("heal_tick_interval")),"完整周期数");
        }
        foreach(var b in r.Skills){
            switch(b.Id){
                case "arc_warden_flux_dc":
                    double elapsed=Count(c,"flux_seconds",b.Value("duration"));
                    EffectTimes(b,"damage_per_second","累计伤害/治疗","",elapsed,"作用秒数");
                    EffectTimes(b,"push_dps","击退区累计伤害","",elapsed,"作用秒数");
                    break;
                case "arc_warden_magnetic_field_dc":
                    if(c.Has("double_bubble")){
                        double fields=Count(c,"fields");EffectTimes(b,"attack_speed_bonus","磁场叠加攻速","",fields,"生效磁场");
                        AddConditional(b,"field_damage","磁场叠加攻击","",fields*r.Value(Relic+"double_bubble","bonus_damage"),"磁场数 × 每个磁场的攻击加成");
                        double ranges=fields*r.Value(Relic+"double_bubble","bonus_attack_range");
                        AddConditional(b,"field_range","远程攻击距离加成","",ranges,"磁场数 × 每个磁场的攻击距离加成");
                        AddConditional(b,"field_melee","近战攻击距离加成","",ranges*r.Value(Relic+"double_bubble","melee_attack_range_pct")/100,"远程加成 × 近战比例");
                        if(attack>0&&fields>0)Derived(b,"field_hit","磁场中的单次攻击","",attack+fields*r.Value(Relic+"double_bubble","bonus_damage"),"未计磁场的普攻伤害 + 磁场数 × 每个磁场攻击加成");
                    }
                    break;
                case "axe_culling_blade_dc":EffectTimes(b,"armor_per_stack","永久护甲","",Count(c,"blade"),"斩杀层数");break;
                case "bex_shriek":
                    EffectTimes(b,"damage","命中总伤害","",Count(c,"shriek"),"命中次数");
                    if(b.Value("abilityduration")>0){
                        double hits=b.Value("projectile_count")/b.Value("abilityduration");
                        AddValue(b,"damage_per_second_tooltip",b.Value("damage")*hits-b.Value("damage_per_second_tooltip"),"每次伤害 × 伤害次数 ÷ 施法时间");
                        AddValue(b,"madness_per_second_tooltip",b.Value("madness")*hits-b.Value("madness_per_second_tooltip"),"每次疯狂值 × 伤害次数 ÷ 施法时间");
                    }break;
                case "crystal_maiden_frostbite_dc":
                    var damage=b.Get("damage_per_second");
                    b.Add("creep_dps","对非远古每秒伤害","",damage.Base*b.Value("creep_multiplier"),damage.Value*b.Value("creep_multiplier"),"每秒伤害 × 非远古单位伤害倍率",damage.Source);
                    break;
                case "crystal_maiden_glacial_guard":EffectTimes(b,"mana_multiplier","转化的物理护盾","",Count(c,"mana")/100,"本次消耗的魔法 ÷ 100");break;
                case "crystal_maiden_freezing_field_dc":EffectTimes(b,"damage","命中总伤害","",Count(c,"bursts"),"命中次数");break;
                case "dark_seer_ion_shell":EffectTimes(b,"damage_per_second","持续伤害合计","",Count(c,"shell",b.Value("duration")),"命中秒数");break;
                case "dark_seer_aggrandize":EffectTimes(b,"int_to_atkspd","智力提供攻速","",stats[2],"智力");break;
                case "dawnbreaker_break_of_dawn_dc":
                    double dawn=Count(c,"dawn",b.Value("max_stacks"));
                    EffectTimes(b,"dmg_pct_per_stack","叠层伤害比例","%",dawn,"当前层数");EffectTimes(b,"health_pct_per_stack","叠层生命比例","%",dawn,"当前层数");break;
                case "dazzle_shadow_wave_dc":EffectTimes(b,"damage","同一目标总伤害","",Count(c,"wave",b.Value("tooltip_max_targets_inc_dazzle")),"实际波及次数");break;
                case "gyrocopter_rocket_barrage_dc":
                    double rockets=Math.Floor(b.Value("barrage_duration")*b.Value("rockets_per_second")+1e-8);
                    EffectTimes(b,"rocket_damage","命中总伤害","",Count(c,"rockets",rockets),"实际命中火箭数");break;
                case "hoodwink_acorn_shot":
                    if(attack>0){
                        double each=attack*b.Value("base_damage_pct")/100+b.Value("acorn_shot_damage");
                        Derived(b,"per_acorn","单次弹射伤害","",each,"普攻伤害 × 攻击力比例 + 额外伤害");
                        EffectTimes(b,"per_acorn","弹射合计伤害","",Count(c,"acorns"),"实际命中次数");
                    }break;
                case "invoker_quas":case "invoker_wex":case "invoker_exort":
                    foreach(var line in b.Lines.Where(l=>l.Key.EndsWith("_per_instance")).ToArray())
                        EffectTimes(b,line.Key,"当前元素 · "+line.Name,line.Unit,Count(c,b.Id,3),"该元素数量");
                    break;
                case "keeper_of_the_light_chakra_magic":
                    Converted(b,"self_mana","自身回魔","", "mana_restore","self_bonus","恢复量 ×（1 + 对自身加成）",true);
                    Converted(b,"self_cd","自身基础技能冷却减少","秒","cooldown_reduction","self_bonus","冷却减少量 ×（1 + 对自身加成）",true);break;
                case "keeper_of_the_light_bright_speed_dc":
                    if(b.Value("intelligence_per_speed")>0)EffectTimes(b,"movement_speed_bonus","智力提供移速","",Math.Floor(stats[2]/b.Value("intelligence_per_speed")),"完整智力档数");break;
                case "keeper_of_the_light_illuminate":
                    int ch=Input(p,"illuminate",100);
                    if(ch<100)Derived(b,"charge_damage","当前蓄力伤害","",b.Value("total_damage")*ch/100,"满蓄力伤害 × "+ch+"%");break;
                case "kez_echo_slash":
                    if(attack>0){
                        Derived(b,"each","每次重斩伤害","",b.Value("echo_base_damage")+b.Value("katana_echo_damage")*attack/100,"基础伤害 + 攻击力 × 系数");
                        EffectTimes(b,"each","重斩总伤害","",Count(c,"echo"),"实际命中次数");
                    }break;
                case "kunkka_tidebringer":
                    if(attack>0){
                        Derived(b,"splash","单个分裂目标伤害","",(attack+b.Value("damage_bonus"))*b.Value("cleave_damage")/100,"（普攻伤害 + 额外攻击力）× 分裂比例");
                        EffectTimes(b,"splash","分裂伤害合计","",Count(c,"cleave"),"分裂目标");}
                    break;
                case "largo_amphibian_rhapsody":
                    double rhythm=Count(c,"rhythm",b.Value("max_stacks"));EffectTimes(b,"armor_per_stack","累计护甲","",rhythm,"当前层数");break;
                case "largo_frogstomp":
                    if(b.Affected)EffectTimes(b,"damage_per_stomp","全部践踏命中伤害","",b.Value("total_ticks"),"践踏次数");break;
                case "legion_commander_outfight_them":
                    Converted(b,"ally_armor","每层友军护甲","","armor","ally_factor","每层护甲 × 友军效果比例");break;
                case "legion_commander_overwhelming_odds_dc":
                    double odds=Count(c,"odds"),heroes=Count(c,"odds2");
                    if(odds+heroes>0){
                        Derived(b,"wave_damage","含单位加成伤害","",b.Value("damage")+odds*b.Value("damage_per_unit")+heroes*b.Value("damage_per_hero"),"基础 + 普通单位数 × 单位伤害 + 队长数 × 英雄伤害");
                        if(p.shard)Derived(b,"shield","魔晶总护盾","",odds*b.Value("shard_barrier_per_unit")+heroes*b.Value("shard_barrier_per_captain"),"两类单位提供的护盾之和");
                    }break;
                case "legion_commander_gladiators_unite":
                    double units=Count(c,"unite"),leaders=Count(c,"unite2");
                    if(units+leaders>0){
                        double bonus=Math.Min(units*b.Value("bonus_damage_per_unit")+leaders*b.Value("bonus_damage_per_captain"),b.Value("permanent_bonus_damage_max"));
                        Derived(b,"reward","本次永久攻击","",bonus,"普通单位和队长的奖励总和，最多为单次上限");
                        Derived(b,"heal","本次治疗","",units*b.Value("heal_per_unit_kill")+leaders*b.Value("heal_per_captain_kill"),"普通单位与队长奖励相加");
                    }break;
                case "lina_fiery_soul":
                    double soul=Count(c,"soul",b.Value("fiery_soul_max_stacks"));
                    EffectTimes(b,"fiery_soul_attack_speed_bonus","累计攻速","",soul,"有效层数");
                    EffectTimes(b,"fiery_soul_move_speed_bonus","累计移速","%",soul,"有效层数");
                    if(c.Has("smoldering_soul"))EffectTimes(r.Powers[Relic+"smoldering_soul"],"burn_power_pct_per_stack","累计慢热威力","%",soul,"炽魂层数");
                    break;
                case "marci_bodyguard_dc":
                    Converted(b,"partner_life","搭档吸血","%","lifesteal_pct","max_partner_penalty","自身吸血 × 搭档被动加成比例");
                    Converted(b,"partner_attack","搭档额外攻击力","","bonus_damage","max_partner_penalty","自身攻击力加成 × 搭档被动加成比例");break;
                case "marci_unleash":EffectTimes(b,"charges_per_flurry","连技攻击次数","次",Count(c,"flurry"),"打满的连技组数");EffectTimes(b,"pulse_damage","脉冲总伤害","",Count(c,"flurry"),"打满的连技组数");break;
                case "mars_gods_rebuke_dc":
                    if(attack>0)Derived(b,"attack_hit","命中英雄伤害","",attack*b.Value("crit_mult")/100+b.Value("bonus_damage_vs_heroes"),"普攻伤害 × 暴击倍率 + 英雄额外伤害");break;
                case "mars_dauntless_dc":AddConditional(b,"regen","累计回复比例","%",Count(c,"mars")*b.Value("regen_pct_per_unit")+Count(c,"mars2")*b.Value("regen_pct_per_captain")+Count(c,"mars3")*b.Value("regen_pct_per_boss"),"普通单位、队长与首领的回复贡献相加");break;
                case "mirana_arrow":
                    double multiplier=c.Has("moonlit_fletching")?1+r.Value(Relic+"moonlit_fletching","damage_per_kill_pct")*Count(c,"moonlit_fletching")/100:1;
                    if(multiplier!=1||Input(p,"arrow",100)!=100)Derived(b,"arrow_damage","计入距离与击杀","",(b.Value("abilitydamage")+b.Value("arrow_bonus_damage")*Input(p,"arrow",100)/100)*multiplier,"基础与距离加成之和 × 永久伤害倍率");break;
                case "muerta_supernatural_dc":EffectTimes(b,"spell_amp_per_round","累计技能增强","%",Count(c,"round"),"已完成关卡");break;
                case "oracle_diviners_deck_dc":
                    double cards=b.Value("card_bonus_pct")/100;
                    foreach(var card in new[]{"spell_amplification","gold_bonus_pct","int_bonus_pct","heal_amplification","barrier_amount"})
                        AddValue(b,card,b.Value(card)*cards,"塔罗牌加成 "+F(100*cards)+"%");
                    if(b.Value("scepter_bonus_cards")>0)Derived(b,"cards","每关抽取数量","张",b.Value("cards_pulled")+b.Value("scepter_bonus_cards"),"基础数量 + 神杖额外卡牌");
                    break;
                case "oracle_purifying_flames_dc":
                    EffectTimes(b,"heal_per_second","叠层每秒治疗","",Count(c,"heal"),"层数");
                    if(b.Get("total_heal_tooltip")!=null){
                        double v=b.Value("heal_per_second")*b.Value("duration");
                        AddValue(b,"total_heal_tooltip",v-b.Value("total_heal_tooltip"),"每秒治疗 × 持续时间");
                    }break;
                case "shredder_whirling_death_dc":
                    if(Count(c,"timber")>0)Derived(b,"tree","含树木加成伤害","",b.Value("whirling_damage")+Count(c,"timber")*b.Value("tree_damage_scale"),"基础伤害 + 砍树数 × 单棵加成");break;
                case "shredder_reactive_armor_dc":
                    double layers=Count(c,"reactive",b.Value("stack_limit"));EffectTimes(b,"bonus_armor","累计护甲","",layers,"有效层数");
                    EffectTimes(b,"bonus_hp_regen","每秒生命恢复合计","",layers,"有效层数");break;
                case "snapfire_scatterblast":
                    Converted(b,"point_blank_damage","基础平射伤害","","damage","point_blank_dmg_bonus_pct","伤害 ×（1 + 平射额外比例）",true);
                    Converted(b,"point_blank_time","平射减速时间","秒","debuff_duration","point_blank_debuff_duration_pct","减速时间 ×（1 + 平射加成）",true);
                    break;
                case "snapfire_lil_shredder":
                    EffectTimes(b,"armor_reduction_per_attack","累计减甲","",Count(c,"shredder"),"当前叠层");
                    if(attack>0)Derived(b,"per_shot","单发攻击伤害","",b.Value("damage")+attack*b.Value("damage_pct")/100,"固定伤害 + 普攻伤害 × 比例");break;
                case "sniper_assassinate_dc":
                    double shot=b.Value("damage")+attack*b.Value("attack_factor_tooltip",100)/100;
                    if(attack>0)Derived(b,"per_shot","含攻击力单次伤害","",shot,"额外伤害 + 普攻伤害 × 攻击系数");
                    AddConditional(b,"assassinate_total","多次主目标合计","",Count(c,"assassinate")*shot,"单次伤害 × 主目标命中次数");
                    if(c.Has("training_scope")){
                        var scope=r.Powers[Relic+"training_scope"];
                        Derived(b,"cone","单个贯穿目标伤害","",shot*scope.Value("cone_damage_pct")/100,"单次伤害 × 贯穿伤害系数");
                        if(scope.Value("cast")>0)Derived(b,"cast_after","缩减后前摇","秒",b.Value("scepter_cast_point",b.Value("abilitycastpoint"))*Math.Max(0,1-scope.Value("cast")/100),"训练瞄准镜 · 已套用缩减上限");
                    }
                    break;
                case "spirit_breaker_greater_bash_dc":EffectTimes(b,"damage","移速转化伤害","",Count(c,"speed")/100,"触发时移速 ÷ 100");break;
                case "techies_land_mines":
                    Converted(b,"outer_hit","每颗边缘伤害","","damage","outer_damage","近距离伤害 × 边缘伤害比例");
                    Converted(b,"building_hit","每颗对建筑伤害","","damage","building_damage_pct","地雷伤害 × 对建筑伤害比例");
                    EffectTimes(b,"damage","近距离地雷总伤害","",Count(c,"mines"),"全额命中的地雷数量");break;
                case "troll_warlord_fervor":
                    double fervor=Count(c,"fervor",b.Value("max_stacks"));EffectTimes(b,"attack_speed","累计攻速","",fervor,"有效层数");
                    if(fervor>0&&b.Value("extra_attack_chance_per_stack")>0)Derived(b,"extra_attack","额外攻击概率","%",b.Value("base_chance")+fervor*b.Value("extra_attack_chance_per_stack"),"基础概率 + 叠层加成");break;
                case "ursa_fury_swipes_dc":EffectTimes(b,"damage_per_stack","有效叠层伤害","",Count(c,"swipes",b.Value("max_swipe_stack")),"有效层数");break;
                case "venomancer_noxious_plague":
                    double secs=Count(c,"seconds",b.Value("debuff_duration"));if(secs>0)Derived(b,"total_dot","首目标累计伤害","",b.Value("impact_damage")+secs*b.Value("flat_damage_per_second"),"初始伤害 + 持续秒数 × 每秒伤害");break;
                case "void_spirit_resonant_pulse_dc":
                    double u=Count(c,"pulse"),h=Count(c,"pulse2");if(u+h>0)Derived(b,"barrier","命中后护盾","",b.Value("base_absorb_amount")+u*b.Value("absorb_per_unit_hit")+h*b.Value("absorb_per_hero_hit"),"基础护盾 + 普通单位与英雄贡献");break;
                case "windrunner_powershot_dc":
                    int progress=Input(p,"power",100);if(progress!=100)Derived(b,"powershot","当前蓄力伤害","",b.Value("powershot_damage")*progress/100,"满蓄力伤害 × "+progress+"%");break;
            }
        }
    }
}
}
