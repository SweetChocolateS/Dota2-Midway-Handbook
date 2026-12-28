using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Web.Script.Serialization;
using MidwayAtlas;

class SimChecks {
    const string A=SimEngine.Affix,R=SimEngine.Relic;
    const string Nova="crystal_maiden_crystal_nova",Frost="crystal_maiden_frostbite_dc";
    const string Dmg=A+Nova+"_damage",Lev=A+Nova+"_level",CD=A+Nova+"_AbilityCooldown_AbilityManaCost",Amp=SimEngine.Support;
    static SimEngine e;
    static int checks;
    static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);checks++;}
    static void Close(double v,double target,string msg){
        Check(!Double.IsNaN(v)&&!Double.IsInfinity(v)&&Math.Abs(v-target)<=Math.Max(1E-12,Math.Abs(target)*1e-7),msg+" expected "+target+" got "+v);
    }
    static void Set(SimPlan p,int slot,params string[] gems){
        var s=p.bag[slot];Array.Clear(s.gems,0,s.gems.Length);
        for(int i=0;i<gems.Length;i++)s.gems[i]=new SimStone{id=gems[i],tier=4};
    }
    static SimPlan Plan(string h="crystal_maiden",int n=3){
        var p=new SimPlan{hero=h};
        string best=e.Heroes[h].gear.Concat(e.Heroes[h].antiques).OrderByDescending(k=>e.Data.gear[k].holes).First();
        for(int i=0;i<n;i++)e.Equip(p,i,best);return p;
    }
    static SimResult TestNova(SimPlan p,double damage,double cd,double mp){
        var v=e.Calculate(p);
        Close(v.Value(Nova,"nova_damage"),damage,"damage");
        Close(v.Value(Nova,"abilitycooldown"),cd,"cooldown");
        Close(v.Value(Nova,"abilitymanacost"),mp,"mana");
        return v;
    }
    static void Examples(){
        var a=Plan();TestNova(a,260,8,175);
        Set(a,0,Dmg);TestNova(a,560,8,175);
        Set(a,0,Dmg,Amp);TestNova(a,695,8,175);
        Set(a,0,Dmg,Amp,Amp);TestNova(a,830,8,175);
        Set(a,1,Lev);TestNova(a,980,5.359375,235);
        Set(a,2,CD);TestNova(a,980,4.073125,214);
        Set(a,2,CD,CD);TestNova(a,980,3.095575,195);
        Set(a,0,Amp,Amp);TestNova(a,410,3.095575,195);
        Set(a,0,Amp,Amp,Lev);TestNova(a,710,8*Math.Pow(.875,9)*.76*.76,315);
        Set(a,2,CD,CD,Amp);TestNova(a,710,8*Math.Pow(.875,9)*.65*.65,297);
        Set(a,0,Amp,Lev);TestNova(a,660,8*Math.Pow(.875,8)*.65*.65,277);
        Set(a,0,Amp);TestNova(a,410,8*Math.Pow(.875,3)*.65*.65,177);
        a=Plan();
        Set(a,0,"item_dark_carnival_affix_crystal_maiden_frostbite_duration",Amp);a.bag[0].gems[0].tier=0;
        Close(e.Calculate(a).Value(Frost,"duration"),5.54,"outward rounding");
        a.relics.Add(R+"miniature_igloo");
        Close(e.Calculate(a).Value(Frost,"duration"),6.54,"outward rounding with igloo");
        Set(a,0,A+"relic_miniature_igloo_duration_heal",Amp,Amp);
        var r=e.Calculate(a);Close(r.Value(Frost,"duration"),6.9,"igloo chain");Close(r.Value(R+"miniature_igloo","heal_pct"),243,"7052 heal");
        Close(r.Value(Frost,"ally_heal"),388.8,"healing");
        a.relics.Clear();Check(e.Calculate(a).Locked==1,"deactivated relic");Close(e.Calculate(a).Value(Frost,"duration"),3,"removed relic");
        a=Plan();Set(a,0,Dmg);Set(a,1,Amp,Amp,Amp);TestNova(a,560,8,175);
        a=Plan();e.Equip(a,0,"item_veil_of_discord");Set(a,0,SimEngine.Stat,SimEngine.Stat,Amp);
        r=e.Calculate(a);Close(r.Slots[0].Item.Value("bonus_health"),813,"veil health");Close(r.Slots[0].Item.Value("bonus_intellect"),47,"veil int");
        Close(r.Slots[0].Item.Value("spell_amp"),38,"veil spell amp");
        e.Equip(a,0,"item_cyclone");Set(a,0,SimEngine.Active,Amp);r=e.Calculate(a);
        Close(r.Slots[0].Item.Value("cyclone_duration"),7.225,"cyclone");Close(r.Slots[0].Item.Value("tooltip_drop_damage"),145,"cyclone damage");
        e.Equip(a,0,"item_pipe");Set(a,0,SimEngine.Charge,SimEngine.Charge,Amp);Close(e.Calculate(a).Slots[0].Item.Value("abilitycharges"),5,"charges");
        a=Plan("invoker",6);for(int i=0;i<6;i++)Set(a,i,A+"invoker_exort_level",A+"invoker_exort_level");
        r=e.Calculate(a);double l=r.Powers["invoker_exort"].Rank+r.Powers["invoker_exort"].Bonus;
        Close(r.Value("invoker_sun_strike_dc","damage"),175+(l-1)*50,"orb level index");
        var b=Plan("arc_warden",6);
        for(int i=0;i<6;i++)e.Equip(b,i,"item_dc_princes_knife");
        foreach(var s in b.bag)for(int j=0;j<s.gems.Length;j++)s.gems[j]=new SimStone{id=A+"arc_warden_flux_dc_damage_per_second",tier=4};
        r=e.Calculate(b);Check(r.Used==48&&r.Holes==48,"48 sockets");
        Close(r.Value("arc_warden_flux_dc","damage_per_second"),70+48*60,"all sockets same stone");
        b=Plan("hoodwink",6);
        for(int i=0;i<6;i++){
            e.Equip(b,i,"item_dc_princes_knife");
            Set(b,i,SimEngine.Acorn,SimEngine.Acorn,SimEngine.Acorn,SimEngine.Acorn,A+"hoodwink_acorn_shot_level",A+"hoodwink_acorn_shot_level",A+"hoodwink_acorn_shot_level",A+"hoodwink_acorn_shot_level");
        }
        r=e.Calculate(b);Check(r.Powers["hoodwink_acorn_shot"].Bonus==432,"targeted support stack");
        Console.WriteLine("Native vectors + extreme builds OK. Checks: "+checks);
    }
    static void Coverage(){
        int tiers=0,pairs=0,all=0;
        var seen=new HashSet<string>();
        foreach(var h in e.Heroes.Values){
            var p=Plan(h.id,6);
            p.relics=h.Souvenirs.ToList();p.shard=true;p.scepter=true;
            foreach(var k in e.Gear[h.id]){
                var s=p.Clone();e.Equip(s,0,k);Check(s.bag[0].gems.Length>0&&s.bag[0].gems.Length<=8,k+" holes");
                seen.Add(k);
            }
            var result=e.Calculate(p);
            Check(result.Skills.Count==e.Book.augmentPools[h.id].skills.Length,"skill count "+h.id);
            Check(result.Relics.Count==p.relics.Count,"relic count "+h.id);
            foreach(var b in result.Skills.Concat(result.Relics))Check(b.Lines.Count>0,"empty "+b.Id);
        }
        foreach(var gem in e.Gems.Values){
            string owner=e.Owners[gem.id];
            string id=owner=="_special"?"crystal_maiden":owner.StartsWith(R)?e.Heroes.Values.First(h=>h.Souvenirs.Contains(owner)).id:owner;
            var p=Plan(id,6);p.scepter=true;p.shard=true;if(owner.StartsWith(R))p.relics.Add(owner);
            bool curse=gem.pool=="邪异·负面";
            if(gem.id==SimEngine.Charge||gem.id==SimEngine.Active)for(int i=0;i<6;i++)e.Equip(p,i,"item_cyclone");
            for(int tier=0;tier<5;tier++){
                if(!SimEngine.Available(gem,tier))continue;
                Check(e.Allowed(id,gem.id,tier,curse),"allowed "+gem.id);tiers++;
                foreach(var s in p.bag)for(int j=0;j<s.gems.Length;j++)
                    s.gems[j]=curse?new SimStone{id=SimEngine.Stat,tier=4,curse=gem.id,curseTier=tier}:new SimStone{id=gem.id,tier=tier};
                var r=e.Calculate(p);
                Check(r.Locked==0&&r.Used==r.Holes&&r.Holes>0,"hole mismatch "+gem.id);
                if(e.Data.effects.ContainsKey(gem.id)){
                    foreach(var l in e.Data.effects[gem.id]){
                        var v=r.Powers[l.t];
                        if(r.Slots[0].Stones[0].Values[l.i]!=0){
                            var line=v.Get(l.f);
                            Check(line!=null&&line.Source,"missing target "+gem.id+" / "+l.t+" / "+l.f);
                            pairs++;
                        }
                    }
                }
                foreach(var b in r.Skills.Concat(r.Relics).Concat(r.Summary).Concat(r.Slots.Select(s=>s.Item)))foreach(var n in b.Lines){
                    if(Double.IsNaN(n.Value)||Double.IsInfinity(n.Value)||String.IsNullOrEmpty(n.Name))throw new Exception("invalid "+gem.id+" / "+n.Key);
                    if((n.Key.Contains("cooldown")||n.Key=="abilitymanacost"||n.Key=="abilitychargerestoretime")&&n.Key.StartsWith("ability")&&n.Value<0)throw new Exception("negative time "+gem.id);
                    all++;
                }
            }
        }
        Console.WriteLine("Coverage: heroes {0}, skills {1}, relics {2}, item IDs {3} + shard, affixes {4}, tiers {5}, linked effects {6}, finite rows {7}",e.Heroes.Count,e.Skills.Count,e.Relics.Count,seen.Count,e.Gems.Count,tiers,pairs,all);
    }
    static void Stacking(){
        var a=Plan("crystal_maiden",6);
        foreach(var b in a.bag)for(int j=0;j<b.gems.Length;j++)b.gems[j]=new SimStone{id=Lev,tier=4};
        var r=e.Calculate(a);int extra=r.Holes*3;
        Close(r.Value(Nova,"nova_damage"),260+50*extra,"overlevel damage");
        Close(r.Value(Nova,"abilitycooldown"),8*Math.Pow(.875,extra),"overlevel cooldown");
        Close(r.Value(Nova,"abilitymanacost"),175+20*extra,"overlevel cost");
        foreach(var b in a.bag)for(int j=0;j<b.gems.Length;j++)b.gems[j]=new SimStone{id=CD,tier=4};
        r=e.Calculate(a);
        Close(r.Value(Nova,"abilitycooldown"),8*Math.Pow(.76,r.Holes),"whole bag cooldown");
        Close(r.Value(Nova,"abilitymanacost"),Math.Floor(175*Math.Pow(.88,r.Holes)),"whole bag cost");
        a=Plan();Set(a,0,Amp,Amp,CD);r=e.Calculate(a);
        Close(r.Value(Nova,"abilitycooldown"),8*.54,"double support 24 to 46");
        Close(r.Value(Nova,"abilitymanacost"),Math.Floor(175*.77),"double support 12 to 23");
        Set(a,0,Amp,Amp,A+"crystal_maiden_crystal_nova_duration");a.bag[0].gems[2].tier=0;
        Close(e.Calculate(a).Value(Nova,"movespeed_slow"),-69,"negative support");
        Set(a,0,Amp,A+"crystal_maiden_crystal_nova_duration");a.bag[0].gems[1].tier=0;
        Close(e.Calculate(a).Value(Nova,"radius"),498,"round outward");
        Set(a,0,Dmg,Amp);Set(a,1,Amp,Amp,Dmg);Set(a,2,Dmg);
        Close(e.Calculate(a).Value(Nova,"nova_damage"),260+435+570+300,"per-item support");
        a=Plan("troll_warlord");Set(a,0,A+"troll_warlord_whirling_axes_level",Amp);
        r=e.Calculate(a);foreach(var key in new[]{"melee","ranged"})Check(r.Powers["troll_warlord_whirling_axes_"+key].Bonus==5,"linked axes");
        a=Plan("kez");Set(a,0,A+"kez_echo_slash_falcon_rush_level",Amp,Amp);r=e.Calculate(a);
        Check(r.Powers["kez_falcon_rush"].Bonus==6&&r.Powers["kez_echo_slash"].Bonus==6,"linked blades no double credit");
        a=Plan("hoodwink");Set(a,0,SimEngine.Acorn,A+"hoodwink_acorn_shot_level",Amp);
        Set(a,1,A+"hoodwink_acorn_shot_level");r=e.Calculate(a);
        Check(r.Powers["hoodwink_acorn_shot"].Bonus==12,"mixed local support");
        a=Plan("sniper");a.relics.Add(R+"training_scope");
        a.conditions["training_scope"]=6;a.conditions["training_scope2"]=99999;
        r=e.Calculate(a);Close(r.Value(R+"training_scope","captains"),11,"captain cap");Close(r.Value(R+"training_scope","cast"),50,"cast cap");
        Close(r.Value("sniper_assassinate_dc","damage"),930,"ultimate cap plus one and training");
        a=Plan("ursa");a.conditions["swipes"]=99999;r=e.Calculate(a);
        Close(r.Value("ursa_fury_swipes_dc","calc_damage_per_stack"),9*36,"swipes cap");
        a=Plan();a.relics.Add(R+"chilling_cane");a.cane=true;r=e.Calculate(a);
        Close(r.Value(Nova,"cane_nova_damage"),312,"cane damage");
        a=Plan("invoker");a.scepter=true;a.scepterOrb=3;
        r=e.Calculate(a);Close(r.Value("invoker_sun_strike_dc","damage"),575,"level 9 element");Check(r.Powers["invoker_exort"].Rank==9,"selected scepter orb");
        a=Plan();a.relics.Add(R+"arctic_coat");r=e.Calculate(a);Check(r.Powers["crystal_maiden_freezing_field_dc"].Rank==4,"ultimate relic");
        e.Equip(a,0,"item_dc_spell_prism");e.Equip(a,1,"item_octarine_core");e.Equip(a,2,"item_dc_spell_prism");r=e.Calculate(a);
        Close(r.Value(Nova,"final_abilitycooldown"),8*.8*.8,"independent cooldown sources");
        Set(a,0,SimEngine.Stat,SimEngine.Stat,SimEngine.Stat);r=e.Calculate(a);Close(r.Value(Nova,"final_abilitycooldown"),8*.05*.8,"stronger duplicate cooldown");
        a=Plan("crystal_maiden");e.Equip(a,0,"item_black_king_bar");Set(a,0,SimEngine.Active,Amp);r=e.Calculate(a);
        Close(r.Slots[0].Item.Value("duration"),27,"BKB initial");Close(r.Slots[0].Item.Value("duration.1"),24,"BKB second");Close(r.Slots[0].Item.Value("duration.2"),21,"BKB last");
        Check(!SimEngine.Available(e.Gems[Amp],0)&&!SimEngine.Available(e.Gems[SimEngine.Charge],2),"invalid low tiers");
        Close(SimEngine.LevelValue(new double[]{10,8,7,3},6,4,"abilitycooldown"),.75,"cooldown floor factor");
        Close(SimEngine.LevelValue(new double[]{10,8,7,3},6,4,"abilitymanacost"),0,"decreasing linear floor");
        Check(SimEngine.F(1e-20)!="0","small positive value remains visible");
        a=Plan("invoker",0);
        foreach(string key in SimEngine.OrbKeys)a.conditions[key]=3;
        var sanitized=e.Normalize(a);
        Check(SimEngine.OrbKeys.Sum(k=>SimEngine.Input(sanitized,k))==3,"shared element cap");
        a=Plan("arc_warden",0);a.relics.Add(R+"double_bubble");a.relics.Add(R+"flux_repulsor");
        a.conditions["fields"]=4;a.conditions["attack"]=120;a.conditions["flux_seconds"]=99999;
        r=e.Calculate(a);
        Close(r.Value("arc_warden_flux_dc","calc_damage_per_second"),420,"flux capped by duration");
        Close(r.Value("arc_warden_flux_dc","calc_push_dps"),840,"flux push area");
        Close(r.Value("arc_warden_magnetic_field_dc","field_hit"),320,"four fields");
        Close(r.Value("arc_warden_magnetic_field_dc","field_range"),200,"ranged field range");
        Close(r.Value("arc_warden_magnetic_field_dc","field_melee"),50,"melee field range");
        Console.WriteLine("Stacking, ranks, levels, gated conditions and caps OK");
    }
    static SimPlan WithRelic(string id){
        string hero=e.Heroes.Values.First(h=>h.Souvenirs.Contains(R+id)).id;
        var a=Plan(hero,1);a.relics.Add(R+id);return a;
    }
    static void Synergies(){
        var a=WithRelic("lifeline_chain");
        string barrier=R+"lifeline_chain";
        Close(e.Calculate(a).Value(barrier,"linked_damage"),281.25,"base chain");
        Set(a,0,A+"shredder_timber_chain_radius_damage",A+"relic_lifeline_chain_barrier",Amp);
        var r=e.Calculate(a);
        Close(r.Value("shredder_timber_chain_dc","damage"),660,"boosted chain");
        Close(r.Value(barrier,"barrier_pct"),234,"shield gets local boost");
        Close(r.Value(barrier,"linked_damage"),1544.4,"both chain and shield enhanced");
        Close(r.Powers[barrier].Get("linked_damage").Base,281.25,"before/after linked values");
        a=WithRelic("overload");a.conditions["limit_mp"]=2200;
        Set(a,0,A+"relic_overload_area",A+"relic_overload_damage");
        Close(e.Calculate(a).Value(R+"overload","calc_discharge"),3388,"2200 mp, 22% and 7 charges");
        a=WithRelic("veil_of_avernus");a.conditions["limit_hp"]=10000;
        Set(a,0,A+"relic_veil_of_avernus_barrier",A+"relic_veil_of_avernus_explosion");
        Close(e.Calculate(a).Value(R+"veil_of_avernus","explosion"),5850,"hp to barrier to blast");
        a=WithRelic("dark_rift_scythe");a.conditions["dark_rift_scythe2"]=99999;
        Close(e.Calculate(a).Value(R+"dark_rift_scythe","cleave_range"),1500,"scythe hard cap");
        a=WithRelic("bristleback");a.conditions["bristleback"]=99999;
        Close(e.Calculate(a).Value(R+"bristleback","quill"),400,"quill upper limit");
        a=WithRelic("moon_glaive");a.conditions["attack"]=400;
        Close(e.Calculate(a).Value(R+"moon_glaive","bounce_total"),350,"geometric damage");
        Set(a,0,A+"relic_moon_glaive_bounces",A+"relic_moon_glaive_falloff");
        Close(e.Calculate(a).Value(R+"moon_glaive","last"),400*Math.Pow(0.56,7),"retained bounce scale");
        a=WithRelic("heavy_dice");a.conditions["speed"]=600;
        Close(e.Calculate(a).Value(R+"heavy_dice","linked_chance_pct"),12.75,"secondary chance");
        Close(e.Calculate(a).Value(R+"heavy_dice","linked_calc_damage"),140.4,"speed to damage to healing");
        a=WithRelic("cluster_charge");Set(a,0,A+"relic_cluster_charge_bombs");
        Close(e.Calculate(a).Value(R+"cluster_charge","all_bombs"),1120,"full cluster damage");
        a=WithRelic("nesting_urn");a.conditions["nesting_urn"]=4;
        Close(e.Calculate(a).Value(R+"nesting_urn","ward_atk"),272,"merged wards");
        a=WithRelic("sawed_off_barrel");Set(a,0,A+"relic_sawed_off_barrel_multiplier_distance");
        Close(e.Calculate(a).Value(R+"sawed_off_barrel","headshot"),379.5,"decimal headshot multiplier");
        a=WithRelic("stonehall_gauntlet");
        Close(e.Calculate(a).Value(R+"stonehall_gauntlet","ally"),12.5,"ally trigger");
        // All table-driven cross-power links must resolve on a legal hero with all gates open.
        var resolved=new HashSet<string>();
        foreach(var h in e.Heroes.Values){
            var p=Plan(h.id,0);p.scepter=true;p.shard=true;p.relics=h.Souvenirs.ToList();
            foreach(var input in e.Conditions(p))p.conditions[input.Id]=Math.Min(8,input.Max);
            r=e.Calculate(p);
            foreach(var b in r.Relics)foreach(var x in b.Lines.Where(v=>v.Key.StartsWith("linked_")))resolved.Add(b.Id+"."+x.Key);
        }
        Check(resolved.Count==49,"linked skill and relic ratios "+resolved.Count);
        a=Plan("oracle");a.scepter=true;Set(a,0,A+"oracle_diviners_deck_dc_cards_pulled",Amp);r=e.Calculate(a);
        Close(r.Value("oracle_diviners_deck_dc","barrier_amount"),636,"tower shield scaled");
        Close(r.Value("oracle_diviners_deck_dc","int_bonus_pct"),79.5,"world intellect bonus");
        Close(r.Value("oracle_diviners_deck_dc","cards"),3,"aghs more cards");
        a=Plan("bex");Set(a,0,A+"bex_shriek_damage_instances");r=e.Calculate(a);
        Close(r.Value("bex_shriek","damage_per_second_tooltip"),532,"shriek dps follows both fields");
        Close(r.Value("bex_shriek","madness_per_second_tooltip"),28,"shriek madness");
        a=Plan("crystal_maiden");Set(a,0,A+"crystal_maiden_frostbite_damage_per_second");
        Close(e.Calculate(a).Value(Frost,"creep_dps"),1020,"non-ancients");
        a=Plan("keeper_of_the_light");r=e.Calculate(a);
        Close(r.Value("keeper_of_the_light_chakra_magic","self_mana"),455,"self chakra");
        Close(r.Value("keeper_of_the_light_chakra_magic","self_cd"),7.15,"self chakra cooldown");
        Console.WriteLine("All 49 cross-power links, layered shields, caps and chained damage OK");
    }
    static SimPlan Wearing(string name){
        var id="item_"+name;
        var h=e.Heroes.Values.First(v=>e.Gear[v.id].Contains(id));
        var p=Plan(h.id,0);e.Equip(p,0,id);return p;
    }
    static void Equipment(){
        var p=Wearing("dc_havoc_hammer");
        Set(p,0,SimEngine.Stat,SimEngine.Active,Amp);p.bonus[0]=300;
        var r=e.Calculate(p);var b=r.Slots[0].Item;
        Close(b.Value("nuke_str_dmg"),1.65*2.89,"fractional coefficient");
        Close(b.Value("hammer_hit"),564+1.65*2.89*r.Summary[0].Value("stat0"),"item stat, active and support");
        p=Wearing("witch_blade");p.bonus[2]=222;r=e.Calculate(p);
        Close(r.Slots[0].Item.Value("calc_poison_tick"),r.Summary[0].Value("stat2")*3,"witch blade poison");
        p=Wearing("desolator");p.conditions["@0.assist"]=33;p.conditions["@0.kill"]=5;
        Close(e.Calculate(p).Slots[0].Item.Value("kill_bonus"),30,"desolator limit");
        p=Wearing("dc_vermillion_robe");p.conditions["limit_hp"]=6500;
        b=e.Calculate(p).Slots[0].Item;
        Close(b.Value("block"),200,"block from user hp");
        Close(b.Value("blast"),850,"blast from hp");
        p=Wearing("hydras_breath");p.conditions["target_hp"]=2000;
        Close(e.Calculate(p).Slots[0].Item.Value("calc_venom"),150,"target duration");
        p=Wearing("starforge");p.conditions["target_hp"]=2000;
        Close(e.Calculate(p).Slots[0].Item.Value("meteor"),810,"target health and burn");
        p=Wearing("dc_apex");p.bag[0].stat=2;
        Close(e.Calculate(p).Summary[0].Value("mana_rate"),10,"intelligence form percentage");
        p=Plan("crystal_maiden",1);
        double hp=e.Calculate(p).Summary[0].Value("hp"),mana=e.Calculate(p).Summary[0].Value("mana");
        p.bag[0].gems[0]=new SimStone{id=A+"event_npc_tiny_grow",tier=0,curse=A+"eldritch_max_health",curseTier=3};
        p.bag[0].gems[1]=new SimStone{id=A+"event_npc_life_broker_shop_discount",tier=0,curse=A+"eldritch_max_mana",curseTier=3};
        b=e.Calculate(p).Summary[0];
        Close(b.Value("hp"),hp-120,"curse flat hp separate");
        Close(b.Value("hp_rate"),25,"percentage hp separate");
        Close(b.Value("mana"),mana-120,"curse flat mp separate");
        Close(b.Value("mana_rate"),-15,"percentage mana separate");
        Console.WriteLine("Gear activations, item forms, attribute chains, flat points vs percent OK");
    }
    // Enumerate distinct support totals for any free pattern in the other seven sockets.
    // A scaled-integer oracle keeps this check independent of the decimal calculation in SimEngine.
    static int[] BoostTotals(bool acorns){
        var choices=new[]{15,25,35,45};
        if(acorns)choices=choices.Concat(new[]{25,50,75,100,125}).ToArray();
        var sums=new HashSet<int>{0};
        for(int i=1;i<=7;i++)foreach(var current in sums.ToArray())foreach(var choice in choices)sums.Add(current+choice);
        return sums.OrderBy(x=>x).ToArray();
    }
    static double Amplified(string raw,int pct){
        if(String.IsNullOrEmpty(raw)||raw=="—")return 0;
        var text=new string(raw.Where(c=>Char.IsDigit(c)||c=='.').ToArray());
        var pieces=text.Split('.');
        string fraction=pieces.Length==2?pieces[1].TrimEnd('0'):"";
        long magnitude=Int64.Parse(pieces[0]+fraction);
        long rounded=(magnitude*(100+pct)+99)/100;
        int sign=raw.Contains("-")||raw.Contains("−")?-1:1;
        return sign*rounded/Math.Pow(10,fraction.Length);
    }
    static void BoostMatrix(){
        var plain=BoostTotals(false);var mixed=BoostTotals(true);
        int samples=0;
        foreach(var g in e.Gems.Values){
            bool support=g.id==Amp||g.id==SimEngine.Acorn||g.id==SimEngine.Charge||g.pool=="事件 NPC"||g.pool=="邪异·负面";
            var set=g.skills.Contains("hoodwink_acorn_shot")?mixed:plain;
            for(int t=0;t<5;t++)if(SimEngine.Available(g,t))foreach(int pct in set){
                var values=e.Effective(g.id,t,pct);
                for(int k=0;k<g.rows.Length;k++){
                    double expected=Amplified(g.rows[k].values[t],support?0:pct);
                    if(Math.Abs(values[k]-expected)>1e-10)throw new Exception("socket matrix "+g.id+" T"+t+" B"+pct+" "+expected+" vs "+values[k]);
                    samples++;
                }
            }
        }
        Check(plain.First()==0&&plain.Last()==315&&mixed.Last()==875,"all reachable support totals");
        Console.WriteLine("Boost matrix: {0} general totals, {1} mixed totals, {2} independent numeric comparisons",plain.Length,mixed.Length,samples);
    }
    static void Stress(){
        var rng=new Random(7052);int cases=0,rows=0,slots=0,options=0;
        var covered=new HashSet<string>();
        foreach(var h in e.Heroes.Values){
            var items=e.Gear[h.id].OrderBy(x=>x,StringComparer.Ordinal).ToList();
            var curses=e.Gems.Values.Where(g=>g.pool=="邪异·负面").ToArray();
            for(int run=0;run<42;run++){
                var p=Plan(h.id,6);
                p.shard=run%2==0;p.scepter=run%3!=1;p.cane=true;p.scepterOrb=run%3+1;p.shardOrb=3-run%3;
                p.level=run%2==0?30:1;p.attributes=run%2==0?7:0;
                p.relics=h.Souvenirs.Where(k=>run<6||rng.Next(3)==0).ToList();
                var choices=e.Book.augmentPools[h.id].augments.Concat(p.relics.SelectMany(k=>e.Book.souvenirAugments[k]))
                    .Concat(e.Book.augmentPools["_special"].augments.Where(g=>g.pool!="邪异·负面")).ToArray();
                for(int i=0;i<6;i++){
                    string k=items[(run*6+i)%items.Count];e.Equip(p,i,k);covered.Add(k);
                    var s=p.bag[i];s.stat=run%3;
                    for(int j=0;j<s.gems.Length;j++){
                        var a=run%4==0&&j%2==0?e.Gems[Amp]:choices[rng.Next(choices.Length)];
                        int tier=run%5==1?4:rng.Next(5);while(!SimEngine.Available(a,tier))tier=(tier+1)%5;
                        var z=s.gems[j]=new SimStone{id=a.id,tier=tier};
                        if(rng.Next(4)==0){z.curse=curses[rng.Next(curses.Length)].id;z.curseTier=rng.Next(4);}
                        slots++;
                    }
                }
                foreach(var input in e.Conditions(p)){p.conditions[input.Id]=run%2==0?input.Max:Math.Min(3,input.Max);options++;}
                var r=e.Calculate(p);
                if(r.Holes!=r.Used||r.Holes>48)throw new Exception("socket limits "+p.hero);
                foreach(var b in r.Summary.Concat(r.Skills).Concat(r.Relics).Concat(r.Slots.Select(s=>s.Item))){
                    var fields=new HashSet<string>();foreach(var n in b.Lines){
                        if(!fields.Add(n.Key))throw new Exception("duplicate "+b.Id+":"+n.Key);
                        if(Double.IsInfinity(n.Value)||Double.IsNaN(n.Value)||String.IsNullOrEmpty(n.Name))throw new Exception(h.id+"."+n.Key);
                        rows++;
                    }
                }
                cases++;
            }
        }
        Check(covered.Count==181,"stress all equipable data");
        Console.WriteLine("Seed 7052: {0} mixed configurations, {1} sockets, {2} inputs, {3} rows",cases,slots,options,rows);
    }
    static void Persistence(){
        string dir=Path.Combine(Path.GetTempPath(),"Midway-SimChecks-"+Guid.NewGuid().ToString("N"));
        try{
            var b=Plan();Set(b,0,Dmg);Check(SimSave.Store(dir,e,b),"save");
            var path=Path.Combine(dir,b.hero+".json");
            var first=File.ReadAllText(path);
            Check(File.ReadAllText(path+".bak")==first,"first save has a backup");
            Set(b,0,Dmg,Amp);Check(SimSave.Store(dir,e,b),"save backup");
            string msg;var loaded=SimSave.Load(dir,e,b.hero,out msg);
            TestNova(loaded,695,8,175);Check(msg==null,"valid file");
            File.WriteAllText(Path.Combine(dir,b.hero+".json"),"{");
            loaded=SimSave.Load(dir,e,b.hero,out msg);TestNova(loaded,560,8,175);Check(msg!=null,"recovery notice");
            Check(SimSave.Store(dir,e,b)&&File.ReadAllText(path+".bak")==first,"corrupt file never replaces backup");
            File.WriteAllText(path,"{\"hero\":\""+b.hero+"\"}");
            loaded=SimSave.Load(dir,e,b.hero,out msg);
            Check(msg!=null&&loaded.bag[0].gems[0].id==Dmg,"incomplete JSON cannot mask the backup");
            b.bag[0].gems[0].tier=45;b.relics.Add("bad");b.bag[1]=null;b.level=999999;
            loaded=e.Normalize(b);Check(loaded.level==30&&loaded.relics.Count==0&&loaded.bag[0].gems[0]==null,"sanitize");
            Check(!File.Exists(Path.Combine(dir,"collection.json")),"isolated data");
        }finally{
            if(Directory.Exists(dir)) {foreach(var file in Directory.GetFiles(dir))File.Delete(file);Directory.Delete(dir);}
        }
    }
    static void CheckHudData(){
        Check(e.Hud.heroes.Count==31&&e.Hud.skills.Count==183,"HUD roster");
        Check(e.Hud.tips.Count==e.Data.powers.Count+e.Data.gear.Count,"all tooltip records");
        var affixes=e.Book.augmentPools.Where(x=>x.Key!="_special").SelectMany(x=>x.Value.augments).ToArray();
        Check(e.Hud.skills.Values.Count(m=>m.passive)==37,"all passive skills");
        Check(affixes.Count(a=>a.skills.Any(id=>e.Hud.skills[id].passive))==63,"pure passive coverage");
        Check(affixes.Count(e.IsPassive)==83,"pure plus mixed passive effects");
        Check(affixes.Count(a=>a.pool=="神杖")==21&&affixes.Count(a=>a.pool=="魔晶")==20,"41 gated affixes");
        Check(e.IsPassive(e.Gems[A+"crystal_maiden_brilliance_aura_mana_regen"])&&!e.IsPassive(e.Gems[A+"crystal_maiden_brilliance_aura_AbilityCooldown_AbilityManaCost"]),"active and passive split");
        foreach(var h in e.Heroes.Values){
            Check(e.Hud.assets.ContainsKey("portrait_"+h.id),"portrait for "+h.id);
            var pool=e.Book.augmentPools[h.id];
            foreach(var s in pool.skills)Check(!String.IsNullOrEmpty(e.Hud.tips[s.id].body),"skill text "+s.id);
            foreach(var mode in new[]{0,1,2,3}){
                var p=Plan(h.id,1);p.scepter=(mode&1)!=0;p.shard=(mode&2)!=0;
                var r=e.Calculate(p);
                var offered=e.EligibleSkills(p).ToList();
                var expected=pool.augments.Where(a=>(a.pool!="神杖"||p.scepter)&&(a.pool!="魔晶"||p.shard)).ToList();
                Check(offered.SequenceEqual(expected),"gated pool "+h.id+" "+mode);
                Check(r.Skills.Select(b=>b.Id).SequenceEqual(pool.skills.Where(s=>(s.kind!="神杖技能"||p.scepter)&&(s.kind!="魔晶技能"||p.shard)).Select(s=>s.id)),"gated HUD "+h.id+" "+mode);
                Check(offered.All(x=>x.skills.All(id=>r.Powers.ContainsKey(id))),"no hidden powers in eligible pool");
                if(e.Gear[h.id].Contains(SimEngine.Scepter)){
                    var viaItem=p.Clone();viaItem.scepter=false;e.Equip(viaItem,0,SimEngine.Scepter);
                    var forced=p.Clone();forced.scepter=true;
                    Check(e.EligibleSkills(viaItem).SequenceEqual(e.EligibleSkills(forced)),"real staff grants upgrades");
                }
            }
            foreach(var a in pool.augments.Where(x=>x.pool=="神杖"||x.pool=="魔晶")){
                var p=Plan(h.id,1);Set(p,0,a.id);var paused=e.Calculate(p);
                Check(paused.Used==1&&paused.Locked==1,"locked gem on "+a.id);
                if(a.pool=="神杖")p.scepter=true;else p.shard=true;
                var on=e.Calculate(p);Check(on.Locked==0&&on.Used==1,"unlocked "+a.id);
                p.scepter=p.shard=false;Check(e.Calculate(p).Locked==1&&p.bag[0].gems[0].tier==4,"preserve "+a.id);
            }
        }
        foreach(string id in e.Relics.Keys.Concat(e.Data.gear.Keys))Check(!String.IsNullOrEmpty(e.Hud.tips[id].body),"item text "+id);
        var cm=new SimPlan{hero="crystal_maiden",level=1};
        var attrs=e.Calculate(cm).Summary[0];var data=e.Hud.heroes[cm.hero];
        Close(attrs.Value("hud_health"),data.StatusHealth+20*e.Data.attrs[cm.hero][0],"base health");
        Close(attrs.Value("hud_mana"),data.StatusMana+12*e.Data.attrs[cm.hero][2],"base mana");
        cm.scepter=true;Close(e.Calculate(cm).Summary[0].Value("hud_health"),attrs.Value("hud_health"),"consumed scepter no item stats");
        cm.scepter=false;e.Equip(cm,0,SimEngine.Scepter);
        Close(e.Calculate(cm).Summary[0].Value("hud_health"),attrs.Value("hud_health")+375,"carried scepter stats");
        Close(e.Calculate(cm).Summary[0].Value("hud_mana"),attrs.Value("hud_mana")+295,"carried scepter mana");
        cm.conditions["extra_hp"]=101;cm.conditions["extra_mana"]=32;cm.conditions["bonus_cast"]=40;
        var ext=e.Calculate(cm);
        Close(ext.Summary[0].Value("hud_health"),attrs.Value("hud_health")+476,"other health");
        Close(ext.Summary[0].Value("hud_mana"),attrs.Value("hud_mana")+327,"other mana");
        Close(ext.Powers[Nova].Value("final_abilitycastrange"),740,"extra range");
        var ex=Plan("arc_warden",6);
        for(int i=0;i<6;i++)for(int j=0;j<ex.bag[i].gems.Length;j++)ex.bag[i].gems[j]=new SimStone{id=A+"event_npc_tiny_shrink",tier=0};
        Check(e.Calculate(ex).Summary[0].Value("hud_health")==1,"health cannot become negative");
        var tech=new SimPlan{hero="techies",level=16};
        tech.relics.Add(R+"bombastic_ordnance");
        tech.conditions["bonus_cast"]=40;tech.ranks["techies_land_mines"]=3;
        e.Equip(tech,0,"item_veil_of_discord");e.Equip(tech,1,"item_sange");
        e.Equip(tech,2,"item_staff_of_wizardry");e.Equip(tech,3,"item_solar_crest");
        Set(tech,0,A+"techies_land_mines_radius",A+"techies_land_mines_radius",A+"techies_land_mines_damage");
        tech.bag[0].gems[0].tier=tech.bag[0].gems[1].tier=1;tech.bag[0].gems[2].tier=0;
        Set(tech,1,A+"techies_land_mines_damage",A+"relic_bombastic_ordnance_aoe");
        tech.bag[1].gems[0].tier=0;tech.bag[1].gems[1].tier=2;
        var sample=e.Calculate(tech);var mines=sample.Powers["techies_land_mines"];
        Close(mines.Value("radius"),650,"two +75 sockets");
        Close(mines.Value("damage"),950,"two +125 sockets");
        Close(mines.Value("final_abilitycastrange"),490,"range with +40");
        Close(mines.Value("abilitymanacost"),225,"third rank mana");
        Close(mines.Value("abilitychargerestoretime"),12,"third rank charge");
        Check(sample.Slots[0].Active==3&&sample.Slots[1].Active==2,"all source cards active");
        Console.WriteLine("HUD data: 124 hero/upgrade combinations, 41 pause/resume paths, 83 passive-related affixes, Techies fixture OK");
    }

    [STAThread] public static int Main(){
        try{
            using(var str=typeof(SimData).Assembly.GetManifestResourceStream("catalog.json"))
            using(var read=new StreamReader(str))e=new SimEngine(SimSave.Json().Deserialize<Catalog>(read.ReadToEnd()));
            CheckHudData();Examples();Stacking();Synergies();Equipment();BoostMatrix();Coverage();Stress();Persistence();SimWindow.Run();Console.WriteLine("SimChecks PASSED: "+checks);return 0;
        }catch(Exception ex){Console.WriteLine(ex.ToString());return 1;}
    }
}
