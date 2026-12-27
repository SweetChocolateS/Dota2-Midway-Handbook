using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace MidwayAtlas {
public sealed class SimHudSkill {
    public int slot {get;set;}
    public bool passive {get;set;}
    public bool toggle {get;set;}
}
public sealed class SimHudHero {
    public double StatusHealth {get;set;}
    public double StatusMana {get;set;}
    public double StatusHealthRegen {get;set;}
    public double StatusManaRegen {get;set;}
    public double ArmorPhysical {get;set;}
    public double MagicalResistance {get;set;}
    public double BaseAttackSpeed {get;set;}
    public double AttackDamageMin {get;set;}
    public double AttackDamageMax {get;set;}
    public double MovementSpeed {get;set;}
}
public sealed class SimHudTip {
    public string kind {get;set;}
    public string body {get;set;}
    public string damage {get;set;}
    public string pierce {get;set;}
    public string dispel {get;set;}
    public string scepter {get;set;}
    public string shard {get;set;}
    public int scepterElement {get;set;}
    public int shardElement {get;set;}
    public string UpgradeText(SimPlan plan,bool staff){
        if(staff)return plan.HasScepter()&&(scepterElement==0||plan.scepterOrb==scepterElement)?scepter:null;
        return plan.shard&&(shardElement==0||plan.shardOrb==shardElement)?shard:null;
    }
    public Dictionary<string,string> labels {get;set;}
    public Dictionary<string,double[]> extra {get;set;}
}
public sealed class SimHudData {
    public Dictionary<string,SimHudTip> tips {get;set;}
    public Dictionary<string,SimHudHero> heroes {get;set;}
    public Dictionary<string,SimHudSkill> skills {get;set;}
    public Dictionary<string,string> vectors {get;set;}
    public Dictionary<string,string> assets {get;set;}
    public static SimHudData Read(){
        using(var stream=typeof(SimHudData).Assembly.GetManifestResourceStream("simhud.json"))
        using(var reader=new StreamReader(stream,Encoding.UTF8))
            return SimSave.Json().Deserialize<SimHudData>(reader.ReadToEnd());
    }
}
public sealed partial class SimEngine {
    public readonly SimHudData Hud=SimHudData.Read();
    // A castable skill can also give passive bonuses. Include the particular affixes
    // changing those bonuses, not unrelated duration, cooldown or casting effects.
    static readonly HashSet<string> HybridAffixes=new HashSet<string>(new[]{
        "crystal_maiden_brilliance_aura_mana_regen","crystal_maiden_brilliance_aura_level",
        "invoker_quas_level","invoker_wex_level","invoker_exort_level",
        "kez_kazurai_katana_katana_bleed_attack_damage_pct","kez_kazurai_katana_shodo_sai_level",
        "kez_shodo_sai_base_crit_pct","kez_shodo_sai_sai_proc_vuln_chance",
        "marci_bodyguard_lifesteal_pct","marci_bodyguard_bonus_damage","marci_bodyguard_level",
        "mars_bulwark_dc_physical_damage_reduction","mars_bulwark_dc_level",
        "muerta_gunslinger_double_shot_chance","muerta_gunslinger_bonus_damage","muerta_gunslinger_level",
        "sniper_take_aim_attack_range","sniper_take_aim_level","troll_warlord_switch_stance_armor_per_interval"
    }.Select(k=>Affix+k));
    public bool IsPassive(Augment a){
        return HybridAffixes.Contains(a.id)||a.skills.Any(id=>Hud.skills.ContainsKey(id)&&Hud.skills[id].passive);
    }
    public bool SkillReady(SimPlan p,string id){
        string need=Data.powers[id].gate;
        return (need!="神杖"||p.HasScepter())&&(need!="魔晶"||p.shard);
    }
    public IEnumerable<Augment> EligibleSkills(SimPlan p){
        return Book.augmentPools[p.hero].augments.Where(a=>Gate(p,a.id)==null);
    }
    public string SkillKind(string id){
        var m=Hud.skills[id];
        string kind=Skills[id].kind;
        if(m.passive)return String.IsNullOrEmpty(kind)?"被动":kind.Replace("技能","")+" · 被动";
        if(m.toggle)return kind==""?"切换":kind+" · 切换";
        return kind==""?"主动":kind;
    }
}
}
