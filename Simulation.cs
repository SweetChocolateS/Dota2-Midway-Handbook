using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Web.Script.Serialization;

namespace MidwayAtlas {

// Numeric data only. Tier availability, display names and the candidate pools live in Catalog.json.
public sealed class SimData {
    public Dictionary<string,SimPower> powers {get;set;}
    public Dictionary<string,SimLink[]> effects {get;set;}
    public Dictionary<string,SimItem> gear {get;set;}
    public Dictionary<string,double[]> attrs {get;set;}
    public static SimData Read() {
        using (var stream=typeof(SimData).Assembly.GetManifestResourceStream("simulation.json"))
        using (var reader=new StreamReader(stream,Encoding.UTF8))
            return SimSave.Json().Deserialize<SimData>(reader.ReadToEnd());
    }
}
public sealed class SimPower {
    public int cap {get;set;}
    public string bind {get;set;}
    public bool ult {get;set;}
    public bool raiseUlt {get;set;}
    public string gate {get;set;}
    public Dictionary<string,SimField> fields {get;set;}
}
public sealed class SimItem {
    public int holes {get;set;}
    public bool use {get;set;}
    public Dictionary<string,SimField> fields {get;set;}
}
public sealed class SimField {
    public string n {get;set;}
    public string u {get;set;}
    public double[] v {get;set;}
    public int type {get;set;}
    public double step {get;set;}
    public int every {get;set;}
    public string orb {get;set;}
    public bool aoe {get;set;}
    public bool dmg {get;set;}
    public bool scepter {get;set;}
    public bool shard {get;set;}
    public Dictionary<string,string> up {get;set;}
}
public sealed class SimLink {
    public string t {get;set;}
    public string f {get;set;}
    public int i {get;set;}
    public bool rev {get;set;}
    public bool red {get;set;}
}
public sealed class SimStone {
    public string id {get;set;}
    public int tier {get;set;}
    public string curse {get;set;}
    public int curseTier {get;set;}
    public SimStone Clone(){return (SimStone)MemberwiseClone();}
}
public sealed class SimSlot {
    public string item {get;set;}
    public int stat {get;set;}
    public SimStone[] gems {get;set;}
    public SimSlot(){gems=new SimStone[0];}
    public SimSlot Clone(){return new SimSlot{item=item,stat=stat,gems=gems.Select(z=>z==null?null:z.Clone()).ToArray()};}
}
public sealed class SimPlan {
    public string hero {get;set;}
    public int level {get;set;}
    public bool scepter {get;set;}
    public bool shard {get;set;}
    public int scepterOrb {get;set;}
    public int shardOrb {get;set;}
    public int attributes {get;set;}
    public bool cane {get;set;}
    public int[] bonus {get;set;}
    public Dictionary<string,int> conditions {get;set;}
    public Dictionary<string,int> ranks {get;set;}
    public List<string> relics {get;set;}
    public SimSlot[] bag {get;set;}
    public SimPlan(){
        bag=Enumerable.Range(0,6).Select(n=>new SimSlot()).ToArray();
        ranks=new Dictionary<string,int>();relics=new List<string>();
        level=25;scepterOrb=1;shardOrb=1;bonus=new int[3];conditions=new Dictionary<string,int>();
    }
    public SimPlan Clone(){
        var x=(SimPlan)MemberwiseClone();
        x.ranks=new Dictionary<string,int>(ranks);x.relics=new List<string>(relics);x.bonus=(int[])bonus.Clone();
        x.conditions=new Dictionary<string,int>(conditions);
        x.bag=bag.Select(s=>s.Clone()).ToArray();
        return x;
    }
    public bool HasScepter(){return scepter||bag.Any(s=>s.item=="item_ultimate_scepter");}
}
public static class SimSave {
    public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=8000000,RecursionLimit=48};}
    public static string DefaultDirectory(){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MidwayAtlas","simulations");}
    // Keep an unreadable file distinct from a missing or malformed one.
    // In particular a sharing violation must never authorize a replacement.
    static SimPlan ReadPlan(string path,SimEngine engine,string hero,out bool damaged){
        damaged=false;
        string text;
        try{
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                if(file.Length>262144){damaged=true;return null;}
                using(var reader=new StreamReader(file,new UTF8Encoding(false,true)))text=reader.ReadToEnd();
            }
        }catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
        catch(DecoderFallbackException){damaged=true;return null;}
        try{
            var json=Json();
            var fields=json.DeserializeObject(text) as Dictionary<string,object>;
            // SimPlan's default constructor would supply an empty bag when absent.
            if(fields!=null&&fields.ContainsKey("bag")){
                var raw=json.ConvertToType<SimPlan>(fields);
                if(raw!=null&&raw.hero==hero&&raw.bag!=null&&raw.bag.Length==6)return engine.Normalize(raw);
            }
        }catch(ArgumentException){}
        catch(InvalidOperationException){}
        catch(FormatException){}
        catch(OverflowException){}
        catch(InvalidCastException){}
        damaged=true;return null;
    }
    public static SimPlan Load(string dir,SimEngine engine,string hero,out string warning) {
        warning=null;
        if(!engine.Heroes.ContainsKey(hero))throw new ArgumentException("英雄不存在");
        string path=Path.Combine(dir,hero+".json");
        bool problem=false;
        foreach(string name in new[]{path,path+".bak"}) {
            try{
                bool damaged;
                var loaded=ReadPlan(name,engine,hero,out damaged);
                problem|=damaged;
                if(loaded==null)continue;
                if(name!=path)warning="配装主文件缺失或无法读取，已载入备份";
                return loaded;
            }catch(Exception){problem=true;}
        }
        if(problem)warning="配装文件无法读取，已打开空方案";
        return new SimPlan{hero=hero};
    }
    static void Publish(string path,string text,string backup){
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                var bytes=Encoding.UTF8.GetBytes(text);
                file.Write(bytes,0,bytes.Length);file.Flush(true);
            }
            if(File.Exists(path))File.Replace(tmp,path,backup,true);
            else File.Move(tmp,path);
        }finally{
            try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    public static bool Store(string dir,SimEngine engine,SimPlan plan) {
        string previous=null,warning;
        return StoreCurrent(dir,engine,plan,ref previous,out warning);
    }
    internal static bool StoreCurrent(string dir,SimEngine engine,SimPlan plan,ref string previous,out string warning){
        warning="配装未保存，修改暂存于此窗口。请检查文件占用或权限，下一次修改时会重试";
        try{
            var valid=engine.Normalize(plan);
            var json=Json();string next=json.Serialize(valid);
            string path=Path.Combine(dir,valid.hero+".json");
            using(var gate=new System.Threading.Mutex(false,@"Local\MidwayAtlas.Simulation."+valid.hero)){
                try{if(!gate.WaitOne(300))return false;}
                catch(System.Threading.AbandonedMutexException){} // the current thread now owns it
                try{
                    Directory.CreateDirectory(dir);
                    bool damaged;
                    var primary=ReadPlan(path,engine,valid.hero,out damaged);
                    var current=primary??ReadPlan(path+".bak",engine,valid.hero,out damaged);
                    if(previous!=null&&current!=null){
                        string disk=json.Serialize(current);
                        if(disk!=previous&&disk!=next){
                            warning="磁盘配装已变更，本窗口的修改未保存。重新打开手册可读取磁盘方案";
                            return false;
                        }
                    }
                    // Never rotate a broken primary over the last readable copy.
                    if(current==null)Publish(path+".bak",next,null);
                    Publish(path,next,primary==null?null:path+".bak");
                    previous=next;warning=null;return true;
                }finally{gate.ReleaseMutex();}
            }
        }catch(Exception){return false;}
    }
}
public sealed class SimNumber {
    public string Key,Name,Unit,Details;
    public double Base,Value;
    public bool Modified {get{return Base!=Value&&Math.Abs(Base-Value)>Math.Max(Math.Abs(Base),Math.Abs(Value))*1e-10;}}
    public bool Source,Derived;
}
public sealed class SimBlock {
    public string Id,Title,Note,Icon;
    public int Index=-1,Rank,Cap,Bonus,Group;
    public bool Affected;
    public readonly List<SimNumber> Lines=new List<SimNumber>();
    public SimNumber Get(string key){return Lines.FirstOrDefault(x=>x.Key==key);}
    public double Value(string key,double fallback=0){var n=Get(key);return n==null?fallback:n.Value;}
    public SimNumber Add(string key,string name,string unit,double before,double after,string info="",bool source=false){
        var line=new SimNumber{Key=key,Name=name,Unit=unit??"",Base=before,Value=after,Details=info,Source=source};
        Lines.Add(line);if(line.Modified||line.Source)Affected=true;return line;
    }
}
public sealed class SimGemResult {
    public string Id,Locked;
    public int Tier;
    public double Boost;
    public double[] Values;
}
public sealed class SimSlotResult {
    public int Count,Active;
    public double Support,Acorn,Stats,Use,Charges;
    public SimBlock Item;
    public SimGemResult[] Stones;
}
public sealed class SimResult {
    public readonly Dictionary<string,SimBlock> Powers=new Dictionary<string,SimBlock>();
    public readonly List<SimBlock> Skills=new List<SimBlock>();
    public readonly List<SimBlock> Relics=new List<SimBlock>();
    public readonly List<SimBlock> Summary=new List<SimBlock>();
    public readonly SimSlotResult[] Slots=new SimSlotResult[6];
    public readonly List<string> Alerts=new List<string>();
    public int Used,Holes,Locked,Price;
    public void Warn(string message){if(!Alerts.Contains(message))Alerts.Add(message);}
    public double Value(string power,string key) {return Powers[power].Value(key);}
}
public sealed partial class SimEngine {
    public const string Affix="item_dark_carnival_affix_",Relic="item_dark_carnival_relic_";
    public const string Support=Affix+"support_all",Acorn=Affix+"support_ability_hoodwink_acorn_shot";
    public const string Stat=Affix+"item_stat_bonus",Active=Affix+"item_active_bonus",Charge=Affix+"item_extra_charge";
    public const string Shard="item_aghanims_shard",Scepter="item_ultimate_scepter";
    public readonly SimData Data;
    public readonly Catalog Book;
    public readonly Dictionary<string,Hero> Heroes;
    public readonly Dictionary<string,Item> Items;
    public readonly Dictionary<string,Souvenir> Relics;
    public readonly Dictionary<string,AugmentSkill> Skills;
    public readonly Dictionary<string,Augment> Gems=new Dictionary<string,Augment>();
    public readonly Dictionary<string,string> Owners=new Dictionary<string,string>();
    public readonly Dictionary<string,HashSet<string>> Gear=new Dictionary<string,HashSet<string>>();
    readonly Dictionary<string,decimal[][]> amounts=new Dictionary<string,decimal[][]>();
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    public SimEngine(Catalog book) {
        Book=book;Data=SimData.Read();Heroes=book.heroes.ToDictionary(h=>h.id);Items=book.items.ToDictionary(m=>m.id);Relics=book.souvenirs.ToDictionary(r=>r.id);
        Skills=book.augmentPools.Where(x=>x.Key!="_special").SelectMany(x=>x.Value.skills).ToDictionary(x=>x.id);
        foreach(var h in Heroes.Values){
            var allowed=new HashSet<string>();
            foreach(string k in h.gear.Concat(h.antiques)) Include(allowed,k);
            allowed.Remove(Shard);Gear[h.id]=allowed;
        }
        foreach(var p in book.augmentPools)foreach(var a in p.Value.augments)Register(a,p.Key);
        foreach(var p in book.souvenirAugments)foreach(var a in p.Value)Register(a,p.Key);
    }
    void Include(HashSet<string> allowed,string id){
        if(!allowed.Add(id))return;
        foreach(var path in Items[id].routes??new Route[0])foreach(var p in path.ingredients)Include(allowed,p.id);
    }
    void Register(Augment a,string key){
        Gems.Add(a.id,a);Owners.Add(a.id,key);
        amounts[a.id]=a.rows.Select(r=>r.values.Select(TierNumber).ToArray()).ToArray();
    }
    static decimal TierNumber(string raw){
        if(String.IsNullOrEmpty(raw))return 0;
        var s=new string(raw.Replace('−','-').Where(c=>Char.IsDigit(c)||c=='.'||c=='-'||c=='+').ToArray());
        return s.Length==0?0:decimal.Parse(s,Inv);
    }
    public static int Clamp(int x,int a,int b){return Math.Max(a,Math.Min(b,x));}
    public static bool Available(Augment a,int i){
        return a!=null&&i>=0&&i<5&&a.rows.Any(r=>r.values.Length>i&&!String.IsNullOrEmpty(r.values[i])&&r.values[i]!="—");
    }
    public bool Allowed(string hero,string id,int tier,bool curse){
        Augment a; if(String.IsNullOrEmpty(id)||!Gems.TryGetValue(id,out a)||!Available(a,tier)||curse&&a.pool!="邪异·负面")return false;
        string key=Owners[id];
        return key=="_special"||key==hero||Heroes[hero].Souvenirs.Contains(key);
    }
    public string Gate(SimPlan plan,string id) {
        string key=Owners[id],pool=Gems[id].pool;
        if(key.StartsWith(Relic,StringComparison.Ordinal)&&!plan.relics.Contains(key))return "未选"+Relics[key].name;
        if(pool=="神杖"&&!plan.HasScepter())return "需要神杖";
        if(pool=="魔晶"&&!plan.shard)return "需要魔晶";
        if(key==plan.hero)foreach(string skill in Gems[id].skills)
            if(!SkillReady(plan,skill))return "需要"+Data.powers[skill].gate;
        return null;
    }
    public string Blocked(SimPlan plan,SimSlot slot,string id) {
        string gate=Gate(plan,id);if(gate!=null)return gate;
        if(String.IsNullOrEmpty(slot.item))return "先选装备";
        SimItem item=Data.gear[slot.item];
        if(id==Charge&&!item.use)return "无可充能的主动技能";
        if(id==Active&&!item.fields.Values.Any(v=>v.type==2))return "没有可强化的主动数值";
        if(id==Stat&&!item.fields.Values.Any(v=>v.type==1))return "没有可强化的属性";
        return null;
    }
    public int Cap(SimPlan plan,string id){
        var spec=Data.powers[id];int max=spec.cap;
        if(spec.ult&&plan.relics.Any(k=>Data.powers[k].raiseUlt))max++;
        if(plan.HasScepter()&&Orb(id)==plan.scepterOrb)max++;
        return max;
    }
    public static readonly string[] OrbKeys={"invoker_quas","invoker_wex","invoker_exort"};
    public static int Orb(string k){return k=="invoker_quas"?1:k=="invoker_wex"?2:k=="invoker_exort"?3:0;}
    public string RankKey(string id){return Data.powers[id].bind??id;}
    public int Rank(SimPlan plan,string id){
        int n,cap=Cap(plan,id);
        return plan.ranks.TryGetValue(RankKey(id),out n)?Clamp(n,1,cap):cap;
    }
    public SimPlan Normalize(SimPlan source){
        Hero h=Heroes[source.hero];
        var plan=new SimPlan{hero=h.id,level=Clamp(source.level,1,30),shard=source.shard,scepter=source.scepter,
            scepterOrb=Clamp(source.scepterOrb,1,3),shardOrb=Clamp(source.shardOrb,1,3),attributes=Clamp(source.attributes,0,7)};
        plan.cane=source.cane;
        for(int i=0;i<3&&source.bonus!=null&&i<source.bonus.Length;i++)plan.bonus[i]=Clamp(source.bonus[i],-9999,99999);
        if(source.relics!=null)plan.relics=source.relics.Where(x=>x!=null&&h.Souvenirs.Contains(x)).Distinct().ToList();
        if(source.ranks!=null)foreach(var a in Book.augmentPools[h.id].skills){
            int rank;if(source.ranks.TryGetValue(a.id,out rank)&&RankKey(a.id)==a.id)plan.ranks[a.id]=Clamp(rank,1,10);
        }
        for(int i=0;i<6&&source.bag!=null&&i<source.bag.Length;i++){
            var s=source.bag[i]; if(s==null||!Gear[h.id].Contains(s.item))continue;
            Equip(plan,i,s.item);
            plan.bag[i].stat=Clamp(s.stat,0,2);
            for(int j=0;s.gems!=null&&j<Math.Min(s.gems.Length,plan.bag[i].gems.Length);j++){
                var g=s.gems[j];if(g==null||!Allowed(h.id,g.id,g.tier,false))continue;
                var z=g.Clone();
                if(Gems[z.id].pool=="邪异·负面"||!Allowed(h.id,z.curse,z.curseTier,true)){z.curse=null;z.curseTier=0;}
                plan.bag[i].gems[j]=z;
            }
        }
        if(source.conditions!=null)foreach(var entry in source.conditions.Take(256))
            if(entry.Key!=null&&entry.Key.Length<=96)plan.conditions[entry.Key]=Clamp(entry.Value,0,99999);
        foreach(var key in new[]{"arrow","illuminate","power"})if(plan.conditions.ContainsKey(key))plan.conditions[key]=Math.Min(100,plan.conditions[key]);
        if(plan.hero=="invoker"){
            int free=3;
            foreach(var key in OrbKeys)if(plan.conditions.ContainsKey(key)){
                plan.conditions[key]=Math.Min(free,plan.conditions[key]);free-=plan.conditions[key];
            }
        }
        return plan;
    }
    public void Equip(SimPlan plan,int position,string key){
        if(key==Shard){plan.shard=true;return;}
        if(key!=null&&!Gear[plan.hero].Contains(key))throw new ArgumentException("不在当前英雄装备池中");
        int holes=key==null?0:Data.gear[key].holes;
        var original=plan.bag[position].gems;
        var next=new SimSlot{item=key,gems=new SimStone[holes]};
        if(plan.bag[position].item!=key)foreach(var id in plan.conditions.Keys.Where(x=>x.StartsWith("@"+position+".",StringComparison.Ordinal)).ToArray())plan.conditions.Remove(id);
        Array.Copy(original,next.gems,Math.Min(holes,original.Length));
        plan.bag[position]=next;
    }
    public static string F(double x){
        if(x==0)return "0";
        if(Math.Abs(x)<0.000001||Math.Abs(x)>=1e10)return x.ToString("0.#####E+0",Inv);
        if(Math.Abs(x)<0.01)return x.ToString("0.##########",Inv);
        return x.ToString("0.######",Inv);
    }
    public static string Signed(double x){return (x>0?"+":"")+F(x);}
    public static string TierUnit(AugmentRow r){
        foreach(var s in r.values)if(s!="—"&&!String.IsNullOrEmpty(s)){
            char last=s[s.Length-1];return Char.IsDigit(last)?"":last.ToString();
        }return "";
    }
    // Amplification is applied to individual stones. Preserve the precision of the base increment.
    public static double Boosted(decimal value,decimal pct) {
        if(pct==0||value==0)return (double)value;
        decimal a=Math.Abs(value),scale=1;
        while(a*scale!=Math.Truncate(a*scale)&&scale<100000000)scale*=10;
        return (double)(Math.Sign(value)*Math.Ceiling(a*(100+pct)*scale/100)/scale);
    }
    public double[] Effective(string id,int tier,double bonus){
        decimal pct=(id==Support||id==Acorn||id==Charge||Gems[id].pool=="事件 NPC"||Gems[id].pool=="邪异·负面")?0:(decimal)bonus;
        return amounts[id].Select(a=>Boosted(a[tier],pct)).ToArray();
    }
}
}
