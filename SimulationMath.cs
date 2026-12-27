using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MidwayAtlas {
public sealed partial class SimEngine {
    // All contributions keep their actual socket. Two stones assigned to two items never share support.
    sealed class StackValue {
        public double Add,Factor=1;
        public readonly Dictionary<string,int> Sources=new Dictionary<string,int>();
        public void Put(int pos,double value,bool reduce,double boost) {
            if(value==0)return;
            if(reduce)Factor*=Math.Max(0,1-Math.Abs(value)/100);
            else Add+=value;
            string key=(pos>=0?"第 "+(pos+1)+" 格  ":"")+(reduce?"缩减 "+F(Math.Abs(value))+"%":Signed(value))
                +(boost==0?"":"  ·  已计 "+F(boost)+"% 增幅");
            if(!Sources.ContainsKey(key))Sources[key]=0;
            Sources[key]++;
        }
        public string Trace(){
            return String.Join("\n",Sources.Select(s=>s.Key+(s.Value>1?"  × "+s.Value:"")));
        }
    }
    sealed class Work {
        public SimPlan Plan;
        public readonly SimResult Out=new SimResult();
        public readonly Dictionary<string,StackValue> Changes=new Dictionary<string,StackValue>();
        public readonly Dictionary<string,StackValue> Extras=new Dictionary<string,StackValue>();
        public readonly Dictionary<string,string> Units=new Dictionary<string,string>();
        public StackValue Get(string key,string field){
            StackValue from;Changes.TryGetValue(key+"."+field,out from);return from;
        }
        public StackValue Assign(string key,string field){
            string id=key+"."+field;StackValue x;
            if(!Changes.TryGetValue(id,out x))Changes[id]=x=new StackValue();
            return x;
        }
        public bool Has(string suffix){return Plan.relics.Contains(Relic+suffix);}
        public void Extra(Augment a,int i,int pos,double value){
            string key=a.rows[i].label;
            StackValue x;if(!Extras.TryGetValue(key,out x))Extras[key]=x=new StackValue();
            Units[key]=TierUnit(a.rows[i]);x.Put(pos,value,false,0);
        }
    }
    public SimResult Calculate(SimPlan input) {
        var c=new Work{Plan=Normalize(input)};
        SimPlan p=c.Plan;SimResult r=c.Out;
        for(int i=0;i<6;i++)ReadSlot(c,i);
        foreach(var id in p.relics){
            var v=Relics[id];var block=new SimBlock{Id=id,Icon=id,Title=v.name,Note=v.intro,Group=2};
            r.Relics.Add(block);r.Powers.Add(id,block);
            ComputePower(c,id,block);
            if(id==Relic+"warped_saw"){
                const string saw="shredder_twisted_chakram";
                r.Powers.Add(saw,block);ComputePower(c,saw,block);
            }
        }
        foreach(var s in Book.augmentPools[p.hero].skills) {
            if(!SkillReady(p,s.id))continue;
            var block=new SimBlock{Id=s.id,Icon=s.id,Title=s.name,Note=SkillKind(s.id),Group=1};
            r.Skills.Add(block);r.Powers.Add(s.id,block);
            ComputePower(c,s.id,block);
        }
        ApplyRelics(c);
        Totals(c);
        AddVitals(c);
        return r;
    }
    void ReadSlot(Work c,int index){
        var plan=c.Plan;var r=c.Out;var s=plan.bag[index];
        var slot=r.Slots[index]=new SimSlotResult{Stones=new SimGemResult[s.gems.Length]};
        if(s.item==null)return;
        var item=Items[s.item];var type=Data.gear[s.item];r.Price+=item.cost;
        r.Holes+=type.holes;
        slot.Item=new SimBlock{Id=s.item,Index=index,Group=3,Title=item.name,Icon=s.item,Note=item.intro};
        foreach(var z in s.gems){
            if(z==null)continue;
            if(z.id==Support)slot.Support+=(double)amounts[z.id][0][z.tier];
            if(z.id==Acorn)slot.Acorn+=(double)amounts[z.id][0][z.tier];
        }
        for(int j=0;j<s.gems.Length;j++){
            var z=s.gems[j];if(z==null)continue;
            r.Used++;slot.Count++;
            var g=Gems[z.id];string issue=Blocked(plan,s,z.id);
            bool boostable=z.id!=Support&&z.id!=Acorn&&z.id!=Charge&&g.pool!="事件 NPC"&&g.pool!="邪异·负面";
            double bonus=boostable?slot.Support+(g.skills.Contains("hoodwink_acorn_shot")?slot.Acorn:0):0;
            var now=Effective(z.id,z.tier,bonus);
            slot.Stones[j]=new SimGemResult{Id=z.id,Tier=z.tier,Locked=issue,Boost=bonus,Values=now};
            if(z.curse!=null){
                Augment curse=Gems[z.curse];
                var neg=Effective(z.curse,z.curseTier,0);
                for(int f=0;f<neg.Length;f++)c.Extra(curse,f,index,neg[f]);
            }
            if(issue!=null){r.Locked++;r.Warn("第 "+(index+1)+" 格 · "+issue+"，对应强化暂停生效");continue;}
            slot.Active++;
            if(z.id==Support||z.id==Acorn)continue;
            if(z.id==Stat){slot.Stats+=now[0];continue;}
            if(z.id==Active){slot.Use+=now[0];continue;}
            if(z.id==Charge){slot.Charges+=now[0];continue;}
            if(g.pool=="事件 NPC"||g.pool=="邪异·负面"){
                for(int f=0;f<now.Length;f++)c.Extra(g,f,index,now[f]);continue;
            }
            foreach(var e in Data.effects[z.id]){
                double n=now[e.i]*(e.rev?-1:1);
                if(n!=0)c.Assign(e.t,e.f).Put(index,n,e.red,bonus);
            }
        }
        for(int pass=1;pass<=3;pass++)foreach(var pair in type.fields){
            var x=pair.Value;if((x.type==0?3:x.type)!=pass)continue;
            double pct=x.type==1?slot.Stats:x.type==2?slot.Use:0;
            for(int j=0;j<x.v.Length;j++){
                double v=x.v[j],final=ItemScale(v,pct);
                string info=x.type==1?"属性":x.type==2?"主动":"固定";
                string suffix=x.v.Length<2?"":j==x.v.Length-1?" · 第 "+(j+1)+" 次起":" · 第 "+(j+1)+" 次";
                if(pct!=0)info+="强化 "+Signed(pct)+"%  ·  "+F(v)+" × "+F(1+pct/100)+(v==Math.Truncate(v)?"，整数向上取整":"");
                slot.Item.Add(pair.Key+(j>0?"."+j:""),x.n+suffix,x.u,v,final,info,pct!=0);
            }
        }
        if(type.use&&slot.Charges>0){
            SimNumber charges=slot.Item.Get("abilitycharges");
            if(charges==null)slot.Item.Add("abilitycharges","可用充能","次",1,1+slot.Charges,"基础 1 次，额外充能独立相加",true);
            else {charges.Value+=slot.Charges;charges.Details+="\n额外充能 "+Signed(slot.Charges)+" 次";charges.Source=true;slot.Item.Affected=true;}
        }
        if(slot.Support>0||slot.Acorn>0){
            bool any=slot.Stones.Any(x=>x!=null&&x.Locked==null&&x.Boost>0);
            if(!any)r.Warn("第 "+(index+1)+" 格 · 增幅没有匹配的同件强化");
        }
    }
    public static double ItemScale(double value,double pct){
        if(pct==0||value==0)return value;
        if(value!=Math.Truncate(value))return value*(1+pct/100);
        // Match the native single-precision multiplier before rounding integer special values.
        float factor=(float)(1f+(float)pct/100f);
        return Math.Ceiling((double)(float)((float)value*factor));
    }
    public static double LevelValue(double[] values,int level,int maximum,string field){
        if(values==null||values.Length==0)return 0;
        int n=values.Length;
        if(level<=n)return values[Math.Max(0,level-1)];
        double last=values[n-1];
        if(n==1||n!=maximum)return last;
        double step=last-values[n-2];
        if(last>0&&step<0&&(field=="abilitycooldown"||field=="abilitychargerestoretime"))
            return last*Math.Pow(Math.Max(0.5,1+step/last),level-n);
        double value=last+step*(level-n);
        return values[0]>0?Math.Max(0,value):value;
    }
    static double Upgrade(double n,string raw,int level,string field){
        string[] tokens=raw.TrimStart('=','+').Replace("%","").Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
        double[] a=Array.ConvertAll(tokens,t=>Double.Parse(t,Inv));
        double v=LevelValue(a,level,a.Length,field);
        if(raw.Contains("%"))return n*(1+v/100);
        return raw.StartsWith("+")||raw.StartsWith("-")?n+v:v;
    }
    double Native(SimPlan p,SimField m,string key,int rank,int cap,bool upgrades) {
        double n=LevelValue(m.v,rank,cap,key);
        if(m.step!=0)n+=m.step*(p.level/Math.Max(1,m.every));
        if(m.up!=null&&upgrades)foreach(var e in m.up){
            if((p.HasScepter()&&(e.Key=="scepter"||e.Key=="scepter_"+p.scepterOrb))||
                (p.shard&&(e.Key=="shard"||e.Key=="shard_"+p.shardOrb)))n=Upgrade(n,e.Value,rank,key);
        }
        return n;
    }
    int ExtraLevel(Work c,string id){
        var effect=c.Get(id,"additional_levels")??c.Get(RankKey(id),"additional_levels");
        return effect==null?0:(int)effect.Add;
    }
    void ComputePower(Work c,string id,SimBlock block){
        var spec=Data.powers[id];var p=c.Plan;
        int normal=Rank(p,id),extra=ExtraLevel(c,id),level=normal+extra;
        if(Skills.ContainsKey(id)){
            block.Rank=normal;block.Bonus=extra;block.Cap=Cap(p,id);
            if(extra>0){
                StackValue added=c.Get(id,"additional_levels")??c.Get(RankKey(id),"additional_levels");
                block.Add("additional_levels","技能等级","级",normal,level,added.Trace(),true);
            }
        }
        if(spec.fields==null)return;
        foreach(var kv in spec.fields){
            string f=kv.Key;var m=kv.Value;
            if((m.shard&&!p.shard)||(m.scepter&&!p.HasScepter()))continue;
            int basis=normal,real=level,cap=spec.cap;
            string source="";
            if(m.orb!=null){
                basis=Rank(p,m.orb);real=basis+ExtraLevel(c,m.orb);cap=9;
                source=Skills[m.orb].name+" "+real+" 级";
            } else if(Orb(id)>0)cap=9;
            else if(id==Relic+"scattering_prism"&&m.v.Length==3){
                basis=Rank(p,"windrunner_focusfire_dc");real=basis+ExtraLevel(c,"windrunner_focusfire_dc");cap=3;
                source="集中火力 "+real+" 级";
            }
            var stack=c.Get(id,f);
            double raw=Native(p,m,f,basis,cap,false);
            double before=Native(p,m,f,real,cap,true),now=before;
            if(m.up!=null&&before!=Native(p,m,f,real,cap,false))source+=((source=="")?"":"  ·  ")+"计入神杖或魔晶";
            if(m.step!=0)source+="英雄 "+p.level+" 级，每 "+m.every+" 级 "+Signed(m.step);
            if(real!=basis&&m.orb==null&&before!=raw)source+="  ·  "+real+" 级基础 "+F(before);
            if(stack!=null){
                double a=stack.Add,factor=stack.Factor;
                now=(before+a)*factor;
                if(f=="abilitymanacost"){
                    double highest=Native(p,m,f,Math.Min(cap,real),cap,true);
                    now=Math.Floor(Math.Max(0,(highest+a)*factor+before-highest)+1e-8);
                    if(real>cap&&Math.Abs(before-highest)>1e-9)source+="\n基础耗蓝缩减后另加超等级成长 "+Signed(before-highest);
                }
                if(factor<1)source+="\n连乘后剩余 "+F(factor*100)+"%";
                source+="\n"+stack.Trace();
            }
            if(f=="abilitycooldown"||f=="abilitychargerestoretime"||f=="abilitymanacost")now=Math.Max(0,now);
            if(f=="frostbite_delay"&&raw<0){if(now<0)continue;raw=0;}
            if(raw==0&&now==0&&stack==null&&(m.up!=null||spec.fields.Count>1))continue;
            block.Add(f,m.n,m.u,raw,now,source.Trim(' ','·','\n'),stack!=null);
        }
    }
}
}
