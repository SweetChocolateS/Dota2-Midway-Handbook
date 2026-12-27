using System;
using System.Collections.Generic;
using System.Linq;

namespace MidwayAtlas {
public sealed partial class SimEngine {
    // All values here belong to the same simulated loadout as the result list.
    // No target HP, real-time combat state or current player resources are read.
    static double DamageStat(string attr,double str,double agi,double intel){
        return attr=="力量"?str:attr=="敏捷"?agi:attr=="智力"?intel:(str+agi+intel)*.45;
    }
    static double EquipmentStat(SimBlock b,string key){
        var line=b.Get(key);
        return line==null?0:line.Value;
    }
    static double Aura(Dictionary<string,double> values,string group,double amount){
        double previous;
        values.TryGetValue(group,out previous);
        if(amount<=previous)return 0;
        values[group]=amount;
        return amount-previous;
    }
    static double Restrict(double n,double lo,double hi){return Math.Max(lo,Math.Min(hi,n));}
    static double CountResource(double value,bool life){return Math.Max(life?1:0,Math.Floor(value+.000001));}
    static double Resistance(double baseValue,double intel,double remaining){
        return 100-(100-baseValue)*Math.Max(0,1-intel*.00125)*remaining;
    }
    void AddVitals(Work c){
        SimPlan p=c.Plan;var r=c.Out;SimHudHero data=Hud.heroes[p.hero];var h=Heroes[p.hero];
        var b=r.Summary.First(s=>s.Id=="hero");var uniq=new Dictionary<string,double>();
        double str=b.Value("stat0"),agi=b.Value("stat1"),intel=b.Value("stat2");
        double s0=b.Get("stat0").Base,a0=b.Get("stat1").Base,i0=b.Get("stat2").Base;
        double hp=b.Value("hp")+Input(p,"extra_hp"),mp=b.Value("mana")+Input(p,"extra_mana"),hpPct=b.Value("hp_rate"),mpPct=b.Value("mana_rate");
        double hpRegen=0,mpRegen=0,hpAmp=0,mpAmp=0,armor=0,magic=1,boot=0,damage=b.Value("atk");
        double cast=Input(p,"bonus_cast");
        double speed=Extra(c,"移动速度",""),percent=Extra(c,"移动速度","%"),rate=Extra(c,"攻击速度","");
        bool uncapped=false;
        foreach(var slot in r.Slots){
            var it=slot.Item;if(it==null)continue;
            int stat=p.bag[it.Index].stat;
            bool select=it.Id=="item_dc_apex";
            // Avoid counting an activated item's buff as a permanent attribute.
            Func<string,double> v=k=>Data.gear[it.Id].fields.ContainsKey(k)&&Data.gear[it.Id].fields[k].type==1?EquipmentStat(it,k):0;
            if(!select||stat==0)hpRegen+=v("bonus_health_regen")+v("health_regen")+v("hp_regen")+v("bonus_regen");
            if(!select||stat==2)mpRegen+=v("bonus_mana_regen")+v("mana_regen");
            if(!select||stat==1){
                armor+=v("bonus_armor")+v("armor");rate+=v("bonus_attack_speed")+v("bonus_speed");
            }
            if(it.Id=="item_treads_of_ermacor"){
                if(stat==0)hpRegen+=v("bonus_selected_health_regen");
                if(stat==1){armor+=v("bonus_selected_armor");rate+=v("bonus_selected_attack_speed");}
                if(stat==2)mpRegen+=v("bonus_selected_mana_regen");
            }
            if(it.Id=="item_armlet"||it.Id=="item_berserkers_sabatons"){
                if(Input(p,"@"+it.Index+".active")>0)armor+=it.Value("unholy_bonus_armor");
            }
            string family=it.Id=="item_ancient_janggo"||it.Id=="item_dc_boots_of_bearing"?"drum":"support";
            hpRegen+=Aura(uniq,"health_"+family,v("aura_health_regen"));
            mpRegen+=Aura(uniq,"mana_"+family,v("aura_mana_regen")+v("mana_regen_aura"));
            rate+=Aura(uniq,"attack_"+family,v("aura_attack_speed"));
            armor+=Aura(uniq,"armor_"+family,v("bonus_aoe_armor")+v("aura_positive_armor"));
            speed+=Aura(uniq,"speed_"+family,v("aura_movement_speed"));
            hpAmp=Math.Max(hpAmp,v("hp_regen_amp"));mpAmp=Math.Max(mpAmp,v("mana_regen_multiplier"));
            magic*=Math.Max(0,1-(v("bonus_magical_armor")+v("magic_resistance"))/100);
            double move=v("bonus_movement_speed")+v(h.attack=="近战"?"bonus_movement_speed_melee":"bonus_movement_speed_ranged");
            if(it.Id=="item_arcane_boots"||it.Id=="item_guardian_greaves")move+=v("bonus_movement");
            if(it.Id=="item_dc_force_boots")uncapped=true;
            if(it.Id=="item_aether_lens"||it.Id=="item_dc_force_boots")cast+=Aura(uniq,"aether",it.Value("cast_range_bonus"));
            if(it.Id=="item_dc_telescope")cast+=Aura(uniq,"telescope",it.Value("self_cast_range"));
            if(it.Id=="item_dc_keen_optic")cast+=Aura(uniq,"optic",it.Value("cast_range_bonus"));
            if(it.Id.Contains("boots")||it.Id.Contains("treads")||it.Id=="item_berserkers_sabatons"||it.Id=="item_guardian_greaves"||it.Id=="item_slippers_of_the_abyss")
                boot=Math.Max(boot,move);
            else if(it.Id=="item_manta")percent+=Aura(uniq,"yasha",move);
            else speed+=Aura(uniq,"move_"+it.Id,move+v("bonus_move_speed")+v("movement_speed"));
            double pct=h.attack=="近战"&&v("movement_speed_percent_bonus_melee")!=0?v("movement_speed_percent_bonus_melee"):v("movement_speed_percent_bonus");
            percent+=Aura(uniq,"yasha",pct);
            Aura(uniq,"magic",v("magic_resistance_aura"));
        }
        if(uniq.ContainsKey("magic"))magic*=Math.Max(0,1-uniq["magic"]/100);
        magic*=Math.Max(0,1-Extra(c,"闪闪的魔法抗性")/100);
        Func<string,string,double> skill=(id,key)=>r.Powers.ContainsKey(id)?r.Powers[id].Value(key):0;
        hpPct+=skill("dawnbreaker_break_of_dawn_dc","calc_health_pct_per_stack");
        hpRegen+=skill("shredder_reactive_armor_dc","calc_bonus_hp_regen")+skill("invoker_quas","calc_hp_regen_per_instance");
        mpRegen+=skill("crystal_maiden_brilliance_aura_dc","base_mana_regen");
        damage+=skill("invoker_exort","calc_bonus_damage_per_instance")+skill("marci_bodyguard_dc","bonus_damage");
        speed+=boot+skill("keeper_of_the_light_bright_speed_dc","calc_movement_speed_bonus");
        percent+=skill("invoker_wex","calc_move_speed_per_instance")+skill("lina_fiery_soul","calc_fiery_soul_move_speed_bonus");
        rate+=skill("troll_warlord_fervor","calc_attack_speed")+skill("lina_fiery_soul","calc_fiery_soul_attack_speed_bonus")
            +skill("invoker_wex","calc_attack_speed_per_instance")+skill("dark_seer_aggrandize","calc_int_to_atkspd");
        armor+=skill("shredder_reactive_armor_dc","calc_bonus_armor")+skill("axe_culling_blade_dc","calc_armor_per_stack");
        double attackSpeed=Restrict(data.BaseAttackSpeed+agi+rate,20,700);
        armor+=Math.Floor(attackSpeed/30)*skill("troll_warlord_switch_stance","armor_per_interval");
        double fullHealth=CountResource((data.StatusHealth+20*str+hp)*(1+hpPct/100),true);
        double fullMana=CountResource((data.StatusMana+12*intel+mp)*(1+mpPct/100),false);
        if(cast!=0){
            b.Add("hud_cast","额外施法距离","",0,cast,"装备提供的被动加成与模拟条件中的额外施法距离");
            foreach(var spell in r.Skills.Concat(r.Slots.Where(x=>x.Item!=null).Select(x=>x.Item))){
                double distance=spell.Value("abilitycastrange");
                if(distance>0&&distance<99999&&spell.Get("final_abilitycastrange")==null)
                    Derived(spell,"final_abilitycastrange","计入加成后施法距离","",distance+cast,"施法距离 "+F(distance)+" + 额外施法距离 "+F(cast));
            }
        }
        if(p.hero=="techies"){
            var passive=r.Powers["techies_mutually_assured_destruction"];
            double gain=fullMana*passive.Value("bonus_mana_as_mana_regen")/100;
            mpRegen+=gain;
            Derived(passive,"current_mana_regen","每秒魔法恢复","",gain,"魔法上限 × 恢复比例");
            Derived(passive,"current_explosion","木桶爆炸伤害","",passive.Value("base_damage")+fullMana*passive.Value("max_mana_pct_as_damage")/100,"基础伤害 + 魔法上限 × 伤害比例");
        }
        b.Add("hud_health","生命上限","",CountResource(data.StatusHealth+20*s0,true),fullHealth,
            "基础 "+F(data.StatusHealth)+" + 力量 "+F(str)+" × 20 + 固定 "+F(hp)+"\n合计后应用生命比例 "+Signed(hpPct)+"%");
        b.Add("hud_mana","魔法上限","",CountResource(data.StatusMana+12*i0,false),fullMana,
            "基础 "+F(data.StatusMana)+" + 智力 "+F(intel)+" × 12 + 固定 "+F(mp)+"\n合计后应用魔法比例 "+Signed(mpPct)+"%");
        b.Add("hud_hp_regen","每秒生命恢复","",data.StatusHealthRegen+.1*s0,(data.StatusHealthRegen+.1*str+hpRegen)*(1+hpAmp/100),
            "基础 "+F(data.StatusHealthRegen)+" + 力量 × 0.1 + 恢复 "+F(hpRegen)+"\n恢复增强 "+Signed(hpAmp)+"%");
        b.Add("hud_mp_regen","每秒魔法恢复","",data.StatusManaRegen+.05*i0,(data.StatusManaRegen+.05*intel+mpRegen)*(1+mpAmp/100),
            "基础 "+F(data.StatusManaRegen)+" + 智力 × 0.05 + 恢复 "+F(mpRegen)+"\n恢复增强 "+Signed(mpAmp)+"%");
        double atk=(data.AttackDamageMin+data.AttackDamageMax)/2;
        double dmgStat=DamageStat(h.attr,str,agi,intel);
        b.Add("hud_damage","平均攻击力","",atk+DamageStat(h.attr,s0,a0,i0),Math.Max(0,atk+dmgStat+damage),
            "基础 "+F(data.AttackDamageMin)+" – "+F(data.AttackDamageMax)+"，取平均 "+F(atk)+"\n"+(h.attr=="全才"?"三属性总和 × 0.45":"主属性")+" "+Signed(dmgStat)+"，直接攻击 "+Signed(damage));
        b.Add("hud_attack_speed","攻击速度","",Restrict(data.BaseAttackSpeed+a0,20,700),attackSpeed,
            "基础 "+F(data.BaseAttackSpeed)+" + 敏捷 "+F(agi)+" + 额外 "+F(rate)+"\n常规攻速范围 20 – 700");
        b.Add("hud_armor","护甲","",data.ArmorPhysical+a0/6,data.ArmorPhysical+agi/6+armor,
            "基础 "+F(data.ArmorPhysical)+" + 敏捷 "+F(agi)+" ÷ 6 + 额外 "+F(armor));
        b.Add("hud_resist","魔法抗性","%",Resistance(data.MagicalResistance,i0,1),Resistance(data.MagicalResistance,intel,magic),
            "基础 "+F(data.MagicalResistance)+"%，智力每点提供 0.125%\n各独立来源按剩余伤害比例相乘");
        b.Add("hud_speed","移动速度","",data.MovementSpeed,Restrict((data.MovementSpeed+speed)*(1+percent/100),100,uncapped?Double.MaxValue:550),
            "基础 "+F(data.MovementSpeed)+" + 固定 "+F(speed)+"，再应用 "+Signed(percent)+"%\n鞋类取最高移速"+(uncapped?"，已解除移速上限":"，常规上限 550"));
    }
}
}
