using System;
using System.Collections.Generic;
using System.Linq;

namespace MidwayAtlas {
public sealed partial class SimEngine {
    // Relics are evaluated first. A skill reads each final relic value exactly once.
    static void Transfer(Work c,string relic,string prop,string skill,string key,string title,string unit,string mode="+",double initial=0) {
        SimBlock from,to;
        if(!c.Out.Powers.TryGetValue(Relic+relic,out from)||!c.Out.Powers.TryGetValue(skill,out to))return;
        SimNumber v=from.Get(prop);if(v==null)return;
        SimNumber dest=to.Get(key)??to.Add(key,title,unit,initial,initial);
        double n=v.Value;
        if(mode=="=")dest.Value=n;
        else if(mode=="%")dest.Value*=Math.Max(0,1-n/100);
        else dest.Value+=n;
        dest.Source=true;to.Affected=true;
        dest.Details=(dest.Details+"\n"+from.Title+"  "+(mode=="="?"设为 "+F(n):mode=="%"?"降低 "+F(n)+"%":Signed(n)+unit)).Trim();
    }
    static void Derived(SimBlock block,string key,string label,string unit,double value,string trace) {
        block.Add(key,label,unit,0,value,trace,true).Derived=true;
    }
    void ApplyRelics(Work c){
        Transfer(c,"miniature_igloo","bonus_duration","crystal_maiden_frostbite_dc","duration","持续时间","秒");
        Transfer(c,"arctic_coat","cast_range","crystal_maiden_freezing_field_dc","abilitycastrange","起点施法距离","","=");
        Transfer(c,"frosty_locket","global_cast_range","crystal_maiden_crystal_nova","abilitycastrange","施法距离","","=");
        Transfer(c,"attunement_core","additional_duration","arc_warden_tempest_double_dc","duration","持续时间","秒");
        Transfer(c,"flux_repulsor","bonus_knockback_radius","arc_warden_flux_dc","knockback_radius","击退范围","");
        Transfer(c,"double_bubble","bonus_charges","arc_warden_magnetic_field_dc","abilitycharges","充能次数","次","=");
        Transfer(c,"rocket_rig","bonus_duration","gyrocopter_rocket_barrage_dc","barrage_duration","弹幕持续时间","秒");
        Transfer(c,"rocket_rig","cast_range","gyrocopter_rocket_barrage_dc","abilitycastrange","施法距离","","=");
        Transfer(c,"solar_mirror","sun_strike_charges","invoker_sun_strike_dc","abilitycharges","充能次数","次","=");
        Transfer(c,"solar_mirror","sun_strike_bonus_radius","invoker_sun_strike_dc","area_of_effect","打击范围","");
        Transfer(c,"solar_mirror","sun_strike_delay","invoker_sun_strike_dc","delay","打击延迟","秒","=");
        Transfer(c,"emberfall_gauntlets","bonus_alacrity_duration","invoker_alacrity","duration","持续时间","秒");
        Transfer(c,"claddish_cutlass","tidebringer_charges","kunkka_tidebringer","abilitycharges","充能次数","次","=");
        Transfer(c,"dragon_shells","bonus_charges","snapfire_scatterblast","abilitycharges","充能次数","次","=");
        Transfer(c,"dancing_dragon","bonus_cast_range","lina_dragon_slave_dc","abilitycastrange","施法距离","");
        Transfer(c,"medic_spring","bonus_cast_range","techies_suicide","abilitycastrange","施法距离","");
        Transfer(c,"porters_gauntlets","bonus_throw_range","marci_grapple_dc","throw_distance_behind","过肩摔投掷距离","");
        Transfer(c,"prayer_beads","additional_heroes","keeper_of_the_light_chakra_magic","allies","影响英雄","个","+",1);
        Transfer(c,"resonant_uchigatana","katana_radius","kez_echo_slash","katana_radius","重斩宽度","");
        Transfer(c,"rift_aid_kit","phase_duration","void_spirit_dissimilate","phase_duration","相位时间","秒","=");
        Transfer(c,"spare_coil","bonus_explosion_radius","techies_reactive_tazer_dc","explosion_radius","爆炸范围","");
        Transfer(c,"splintered_bolt","bonus_damage","lina_laguna_blade","damage","伤害","");
        Transfer(c,"spread_shooter","extra_targets","snapfire_lil_shredder","extra_targets","额外目标","个");
        Transfer(c,"total_rebuke","bonus_radius","mars_gods_rebuke_dc","radius","作用范围","");
        Transfer(c,"squirrel_scope","manacost_reduction_pct","hoodwink_sharpshooter","abilitymanacost","魔法消耗","","%");
        Transfer(c,"starcallers_sight","cast_range","mirana_starfall_dc","abilitycastrange","施法距离","","=");
        Transfer(c,"starcallers_sight","max_channel_time","mirana_starfall_dc","abilitychanneltime","持续施法","秒","=");
        var r=c.Out;
        foreach(var b in r.Skills){
            if(c.Has("miniature_igloo")&&b.Id=="crystal_maiden_frostbite_dc"){
                Derived(b,"ally_heal","友军每秒治疗","",b.Value("damage_per_second")*r.Value(Relic+"miniature_igloo","heal_pct")/100,"微型冰屋 · 每秒伤害 × 治疗比例");
                Derived(b,"counter","反击禁制时间","秒",b.Value("duration")*r.Value(Relic+"miniature_igloo","counter_duration_pct")/100,"微型冰屋 · 持续时间 × 反击比例");
            }
            if(c.Has("frosty_locket")&&b.Id=="crystal_maiden_crystal_nova")
                Derived(b,"extra_barrier","额外友军护盾","",b.Value("nova_damage")*r.Value(Relic+"frosty_locket","nova_damage_pct")/100,"新星面板伤害 × 护盾比例");
            if(c.Has("rift_aid_kit")&&b.Id=="void_spirit_dissimilate")
                Derived(b,"heal","出口治疗","",b.Value("abilitydamage")*r.Value(Relic+"rift_aid_kit","heal_pct")/100,"异化伤害 × 治疗比例");
            if(c.Has("medic_spring")&&b.Id=="techies_suicide")
                Derived(b,"heal","随行治疗","",b.Value("damage")*r.Value(Relic+"medic_spring","heal_pct")/100,"爆破起飞伤害 × 治疗比例");
            if(c.Has("spare_coil")&&b.Id=="techies_reactive_tazer_dc")
                Derived(b,"coil","线圈持续时间","秒",b.Value("duration")*2,"备用线圈 · 持续时间 × 2");
            if(c.Has("scattering_prism")&&b.Id=="windrunner_focusfire_dc")
                Derived(b,"whirl","旋风持续时间","秒",b.Value("abilityduration")*r.Value(Relic+"scattering_prism","whirlwind_duration_multiplier"),"集中火力持续时间 × 旋风系数");
            if(c.Has("splintered_bolt")&&b.Id=="lina_laguna_blade")
                Derived(b,"all_hit","同一目标全中伤害","",b.Value("damage")*(1+r.Value(Relic+"splintered_bolt","additional_targets")),"每次伤害 ×（1 + 追加光束数），未扣抗性");
            if(c.Has("flux_repulsor")&&b.Id=="arc_warden_flux_dc")
                Derived(b,"push_dps","击退区每秒伤害","",b.Value("damage_per_second")*r.Value(Relic+"flux_repulsor","push_damage_multiplier"),"击退区域内每秒伤害");
        }
    }
    static double Extra(Work c,string name,string unit=null) {
        return c.Extras.Where(x=>(x.Key==name||x.Key.EndsWith(" · "+name,StringComparison.Ordinal))&&(unit==null||unit==c.Units[x.Key])).Sum(x=>x.Value.Add);
    }
    public static bool ToggleStat(string key){return key=="item_dc_apex"||key=="item_treads_of_ermacor"||key=="item_power_treads";}
    static void AttributeFormula(SimResult r,string relic,string baseKey,string ratio,string name,double stat,string statName,string unit=""){
        SimBlock b;if(!r.Powers.TryGetValue(Relic+relic,out b))return;
        if(b.Get(ratio)==null||baseKey!=""&&b.Get(baseKey)==null)return;
        double v=b.Value(baseKey),gain=b.Value(ratio);
        Derived(b,ratio+"_total",name,unit,v+stat*gain/100,F(v)+" + "+statName+" "+F(stat)+" × "+F(gain)+"%");
    }
    void Totals(Work c){
        var r=c.Out;var p=c.Plan;
        var load=new SimBlock{Group=0,Title="英雄属性",Id="hero",Icon=p.hero,Note="当前等级、属性点、装备与附加属性"};
        var baseAttrs=Data.attrs[p.hero];
        double[] stats=new double[3],baseStats=new double[3];
        string[] names={"力量","敏捷","智力"};
        for(int i=0;i<3;i++){
            baseStats[i]=baseAttrs[i]+baseAttrs[i+3]*(p.level-1);
            stats[i]=baseStats[i]+2*p.attributes+p.bonus[i]+Extra(c,names[i])+Extra(c,"全属性");
        }
        double cd=1,mp=1,aoe=0,atk=Extra(c,"攻击力",""),hp=Extra(c,"最大生命值",""),mana=Extra(c,"最大魔法值","");
        double hpRate=Extra(c,"最大生命值","%"),manaRate=Extra(c,"最大魔法值","%");
        var sources=new Dictionary<string,double>();var expenses=new Dictionary<string,double>();
        foreach(var s in r.Slots){
            var it=s.Item;if(it==null)continue;
            int stat=p.bag[it.Index].stat;
            if(it.Id=="item_dc_apex"){
                int primary=Array.IndexOf(names,Heroes[p.hero].attr);
                for(int i=0;i<3;i++)stats[i]+=(i==stat?it.Value("bonus_primary_stat"):it.Value("bonus_secondary_stat"))
                    +(primary<0?it.Value("primary_stat_universal"):primary==i?it.Value("primary_stat"):0);
            }else if(it.Id=="item_treads_of_ermacor"){
                for(int i=0;i<3;i++)stats[i]+=it.Value(i==stat?"bonus_selected_stat":"bonus_all_stats");
            }else if(it.Id=="item_power_treads")stats[stat]+=it.Value("bonus_stat");
            else for(int i=0;i<3;i++)stats[i]+=it.Value("bonus_all_stats");
            stats[0]+=it.Value("bonus_strength")+it.Value("strength")+it.Value("bonus_str");
            stats[1]+=it.Value("bonus_agility")+it.Value("agility");
            stats[2]+=it.Value("bonus_intellect")+it.Value("intelligence")+it.Value("intellect");
            if(it.Id!="item_dc_apex"||stat==0)hp+=it.Value("bonus_health")+it.Value("bonus_hp");
            if(it.Id=="item_treads_of_ermacor"&&stat==0)hp+=it.Value("bonus_selected_health");
            if(it.Id=="item_treads_of_ermacor"&&stat==2)manaRate+=it.Value("bonus_selected_max_mana_percentage");
            if(it.Id=="item_dc_apex"&&stat==2)manaRate+=it.Value("bonus_max_mana_percentage");
            mana+=it.Value("bonus_mana");
            atk+=it.Value("bonus_attack_damage");
            if(it.Id!="item_dc_ballista"&&it.Id!="item_dc_enchanted_quiver")atk+=it.Value("bonus_damage");
            if(it.Id=="item_hydras_breath"||it.Id=="item_dc_penta_edged_sword")atk+=it.Value("damage");
            if(it.Value("bonus_cooldown")>0)sources[it.Id]=Math.Max(it.Value("bonus_cooldown"),sources.ContainsKey(it.Id)?sources[it.Id]:0);
            if(it.Value("manacost_reduction")>0)expenses[it.Id]=Math.Max(it.Value("manacost_reduction"),expenses.ContainsKey(it.Id)?expenses[it.Id]:0);
            aoe+=it.Value("aoe_bonus")+it.Value("bonus_aoe");
            if(it.Id=="item_armlet"||it.Id=="item_berserkers_sabatons"){
                if(Input(p,"@"+it.Index+".active")>0){
                    stats[0]+=it.Value("unholy_bonus_strength");atk+=it.Value("unholy_bonus_damage");
                    Derived(it,"active_stat","开启后额外力量","",it.Value("unholy_bonus_strength"),"已启用物品主动效果");
                }
            }
        }
        SumConditions(c,stats,ref hp,ref atk,ref aoe);
        aoe+=Extra(c,"憨包的作用范围")+Extra(c,"憨包 · 作用范围");
        foreach(double v in sources.Values)cd*=Math.Max(0,1-v/100);
        foreach(double v in expenses.Values)mp*=Math.Max(0,1-v/100);
        cd*=Math.Max(0,1-(Extra(c,"憨包的冷却时间减少")+Extra(c,"憨包 · 冷却时间减少"))/100);
        if(c.Has("chilling_cane")&&p.cane)mp*=1+r.Value(Relic+"chilling_cane","bonus_manacost_pct")/100;
        for(int i=0;i<3;i++){
            stats[i]=Math.Max(0,stats[i]);
            load.Add("stat"+i,names[i],"",baseStats[i],stats[i],"基础 "+F(baseAttrs[i])+"  +  每级 "+F(baseAttrs[i+3])+" × "+(p.level-1)
                +"\n属性点 "+Signed(2*p.attributes)+"  ·  其他补正 "+Signed(p.bonus[i])+"\n装备与额外效果 "+Signed(stats[i]-baseStats[i]-p.bonus[i]-2*p.attributes));
        }
        if(hp!=0)load.Add("hp","固定生命加成","",0,hp,"固定数值之和，不含力量和百分比加成");
        if(mana!=0)load.Add("mana","固定魔法加成","",0,mana,"固定数值之和，不含智力和百分比加成");
        if(hpRate!=0)load.Add("hp_rate","生命上限比例合计","%",0,hpRate,"事件效果提供的百分比之和，固定点数单独列出");
        if(manaRate!=0)load.Add("mana_rate","魔法上限比例合计","%",0,manaRate,"装备当前形态与事件效果提供的百分比之和，固定点数单独列出");
        if(atk!=0)load.Add("atk","固定攻击加成","",0,atk,"不含属性转攻击、光环和触发特效");
        if(cd!=1)load.Add("cooldown","全局冷却缩减","%",0,100*(1-cd),"同名冷却装备取最高，独立来源的剩余比例相乘");
        if(mp!=1)load.Add("mana_cost","全局魔耗倍率","%",100,100*mp,"按各来源的消耗倍率连乘");
        if(aoe!=0)load.Add("aoe","作用范围加成","",0,aoe,"装备与事件强化");
        r.Summary.Add(load);
        if(c.Extras.Count>0){
            var special=new SimBlock{Id="extra",Group=0,Title="事件与邪异效果",Note="按来源显示附带数值"};
            foreach(var e in c.Extras)special.Add(e.Key,e.Key,c.Units[e.Key],0,e.Value.Add,e.Value.Trace(),true);
            r.Summary.Add(special);
        }
        AttributeFormula(r,"arcane_bolt","base_damage","int_damage_pct","单次伤害",stats[2],"智力");
        AttributeFormula(r,"lightning_hands","base_damage","int_damage_pct","单次伤害",stats[2],"智力");
        AttributeFormula(r,"frostbite_skull","base_damage","int_damage_pct","单层基础与智力伤害",stats[2],"智力");
        AttributeFormula(r,"admirals_cutlass","damage_bonus","str_damage_pct","附加伤害",stats[0],"力量");
        AttributeFormula(r,"deploy_turrets","missile_damage","missile_int_damage_pct","每枚导弹伤害",stats[2],"智力");
        AttributeFormula(r,"nishai_totem","body_damage","body_str_damage_pct","撞击伤害",stats[0],"力量");
        AttributeFormula(r,"gummy_vitamin","zombie_damage","zombie_damage_strength_pct","僵尸攻击",stats[0],"力量");
        AttributeFormula(r,"spectral_prowlers","damage_per_second","damage_agility_pct","轨迹每秒伤害",stats[1],"敏捷");
        AttributeFormula(r,"sun_beam","damage_per_second","str_damage_pct","光束每秒伤害",stats[0],"力量");
        AttributeFormula(r,"sun_beam","heal_per_second","str_heal_pct","光束每秒治疗",stats[0],"力量");
        AttributeFormula(r,"supernova","burn_damage_per_second","str_damage_pct","恒星每秒伤害",stats[0],"力量");
        AttributeFormula(r,"wild_raptors","dive_damage","dive_damage_strength_pct","俯冲伤害",stats[0],"力量");
        AttributeFormula(r,"wizards_staff","base_damage","int_damage_pct","每秒魔法伤害",stats[2],"智力");
        AttributeFormula(r,"berserkers_blood","","health_regen_per_strength_pct","每秒额外恢复",stats[0],"力量");
        if(c.Has("sugarsnaps")&&r.Powers.ContainsKey("snapfire_firesnap_cookie")){
            var b=r.Powers["snapfire_firesnap_cookie"];var n=b.Get("impact_damage");
            if(n!=null){
                n.Value+=stats[0]*r.Value(Relic+"sugarsnaps","strength_pct")/100;n.Details+="\n计入力量加成";n.Source=true;
                Derived(b,"cookie_heal","撞击治疗","",n.Value,"治疗等于撞击伤害");
            }
        }
        Scenarios(c,stats);
        FinishRelics(c);
        if(c.Has("chilling_cane")&&p.cane){
            var cane=r.Powers[Relic+"chilling_cane"];
            double amp=cane.Value("bonus_damage_pct");
            Derived(load,"cane_amp","手杖技能增伤","%",amp,"手杖已开启");
            foreach(var b in r.Skills)foreach(var x in b.Lines.ToArray()){
                if(x.Key=="nova_damage"||x.Key=="damage_per_second"||x.Key=="damage")
                    Derived(b,"cane_"+x.Key,"手杖开启 · "+x.Name,x.Unit,x.Value*(1+amp/100),"基础技能伤害 × "+F(100+amp)+"%，未扣目标减免");
            }
        }
        foreach(var b in r.Skills.Concat(r.Slots.Where(x=>x.Item!=null).Select(x=>x.Item))){
            foreach(var line in b.Lines.ToArray()){
                if(cd!=1&&(line.Key=="abilitycooldown"||line.Key=="abilitychargerestoretime")&&line.Value>0)
                    Derived(b,"final_"+line.Key,line.Key=="abilitycooldown"?"计入全局后冷却":"计入全局后充能","秒",line.Value*cd,"技能或物品冷却 × "+F(cd*100)+"%");
                if(line.Key=="abilitymanacost"&&line.Value>0){
                    if(b.Group==1&&c.Has("berserkers_blood")){
                        double factor=r.Value(Relic+"berserkers_blood","health_cost_multiplier");
                        Derived(b,"health_cost","改为消耗生命","",line.Value*mp*factor,"原魔法消耗 × "+F(mp)+" × "+F(factor));
                    }else if(mp!=1)Derived(b,"final_mana","计入全局后魔耗","",Math.Max(0,Math.Floor(line.Value*mp+1e-8)),"魔法消耗 × "+F(mp*100)+"%");
                }
                var fields=b.Group==1?Data.powers[b.Id].fields:Data.gear[b.Id].fields;
                if(aoe!=0&&fields.ContainsKey(line.Key)&&fields[line.Key].aoe&&line.Key!="radius_tooltip")
                    Derived(b,"final_"+line.Key,"含范围加成 · "+line.Name,line.Unit,Math.Max(0,line.Value+aoe),"面板范围 "+Signed(aoe));
                if(line.Value>100&&line.Unit=="%"&&(line.Name.Contains("几率")||line.Name.Contains("概率")))
                    Derived(b,"single_"+line.Key,line.Name+" · 单次判定","%",100,"保留原始面板值，单次判定成功率上限为 100%");
            }
        }
        foreach(var b in r.Relics)foreach(var line in b.Lines.ToArray())
            if(line.Value>100&&line.Unit=="%"&&(line.Name.Contains("几率")||line.Name.Contains("概率")))
                Derived(b,"single_"+line.Key,line.Name+" · 单次判定","%",100,"保留原始面板值，单次判定成功率上限为 100%");
    }
}
}
