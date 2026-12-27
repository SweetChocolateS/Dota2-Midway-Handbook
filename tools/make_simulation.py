"""Rebuild or check Simulation.json from the local Dota 2 game folder.
Requires Python 3.10+ and the matching Catalog.json. Only reads game assets.
Without --output, checks the packaged overlay without changing the source tree.
"""
import argparse, collections, hashlib, json, re, struct, zlib
from collections import defaultdict
from pathlib import Path

tools=Path(__file__).resolve().parent
root=tools.parent
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument("game",type=Path,help="game directory containing dota and dota_addons")
parser.add_argument("--output",type=Path,help="write a generated file to this location")
args=parser.parse_args()
db=json.loads((root/"Catalog.json").read_text("utf-8-sig"))
dota=args.game/"dota"
addon=args.game/"dota_addons"/"dark_carnival"

def selected_vpk_files(directory, wanted):
    data = (directory / "pak01_dir.vpk").read_bytes()
    magic, version, tree_size = struct.unpack_from("<III", data)
    assert magic == 0x55aa1234 and version == 2
    pos = 28

    def next_string():
        nonlocal pos
        end = data.index(b"\0", pos)
        value = data[pos:end].decode("utf-8")
        pos = end + 1
        return value

    while ext := next_string():
        while folder := next_string():
            while name := next_string():
                crc, pre, arc, off, size, terminator = struct.unpack_from("<IHHIIH", data, pos)
                assert terminator == 65535
                pos += 18 + pre
                name = f"{folder}/{name}.{ext}"
                if name not in wanted:
                    continue
                with (directory / f"pak01_{arc:03d}.vpk").open("rb") as archive:
                    archive.seek(off)
                    raw = data[pos-pre:pos] + archive.read(size)
                assert zlib.crc32(raw) == crc
                yield name, raw
    assert pos == 28 + tree_size


def parse_kv(path):
    stream=path.decode("utf-8-sig")
    ts=(m[0] for m in re.finditer(r'//[^\n]*|"(?:\\.|[^"\\])*"|[{}]|[^\s{}"]+',stream) if not m[0].startswith('//'))
    def block():
        d={}
        for k in ts:
            if k=='}':return d
            v=next(ts)
            d[k.strip('"')]=block() if v=='{' else v.strip('"')
        return d
    return block()

def loc(path):
    text=path.decode("utf-8-sig")
    return {key.lower():v.replace('\\n','\n').replace('\\"','"') for key,v in re.findall(r'^\s*"([^"]+)"\s*"((?:\\.|[^"\\])*)"',text,flags=re.M)}


def merge(a,b):
 if not isinstance(b,dict):
  if isinstance(a,dict):return dict(a,value=b)
  return b
 if not isinstance(a,dict):a={} if a==None else dict(value=a)
 return {**a,**{k:merge(a.get(k),v) for k,v in b.items()}}

# Read only the numbered VPK entries used for the selected heroes and localized labels.
text_files=["resource/localization/"+f+"_schinese.txt" for f in ("abilities","dota","dark_carnival_game_mode")]
hero_files={h["id"]:"scripts/npc/heroes/npc_dota_hero_"+h["id"]+".txt" for h in db["heroes"]}
base_items="scripts/npc/items.txt"
blobs=dict(selected_vpk_files(dota,set(text_files+list(hero_files.values())+[base_items])))
lv={}
for path in text_files:
    lv.update(loc(blobs[path]))
lv.update(loc((addon/"resource/addon_schinese.txt").read_bytes()))
heroes={}
abilities={}
for short,path in hero_files.items():
    record=parse_kv(blobs[path])["DOTAHeroes"]["npc_dota_hero_"+short]
    heroes[short]={k:v for k,v in record.items() if isinstance(v,str)}
    for group in record.values():
        if isinstance(group,dict):
            for name,definition in group.items():
                if isinstance(definition,dict) and ("AbilityValues" in definition or "AbilityBehavior" in definition):
                    abilities[name]=definition

def npc(name):
    return parse_kv((addon/"scripts/npc"/(name+".txt")).read_bytes())["DOTAAbilities"]

for name in ["npc_abilities_custom","npc_abilities_override"]:
    abilities=merge(abilities,npc(name))

def inherited(key,path=()):
    if key in path:
        raise ValueError(f"Circular inheritance: {key}")
    d=abilities[key]
    base=d.get("_base") if isinstance(d,dict) else None
    return merge(inherited(base,(*path,key)),d) if base in abilities and base!=key else d

abilities={key:inherited(key) for key in abilities}
gitems=merge(merge(parse_kv(blobs[base_items])["DOTAAbilities"],npc("npc_items_custom")),npc("npc_items_levels_override"))
relics=npc("npc_items_relics")
aff=npc("npc_items_affixes")|npc("npc_items_souvenir_affixes")|npc("npc_items_affixes_event_npcs")
aug=db['augmentPools'];sv=db['souvenirAugments']
heros={h['id']:h for h in db['heroes']}
skills=[a for k,p in aug.items() if k!='_special' for a in p['augments']]
rels=[a for p in sv.values() for a in p]
special=aug['_special']['augments']
items={h['id']:h for h in db['items']}
data=abilities|relics
rv={x['id']:x for x in db['souvenirs']}
hd={a['id']:a for h,p in aug.items() if h!='_special' for a in p['skills']}
bases=hd|rv
def props(k,obj=data):
 t=obj[k];co={x:v for x,v in t.items() if x.startswith('Ability') and type(v)==str and re.fullmatch(r'[-.\d\s]+',v)}
 for f,v in t.get('AbilityValues',{}).items():
  if type(v)==dict:v=v.get('value',co.get(f))
  co[f]=v
 return {x.lower():v for x,v in co.items()}
def meta(k,f):return data[k].get('AbilityValues',{}).get(f,{})
def label(k,f):return lv.get("dota_tooltip_ability_"+k+"_"+f.lower(),'')
symbols=['AbilityCooldown','AbilityChargeRestoreTime','AbilityManaCost']
def nv(s):
 if not s or s=='—':return 0
 return float(re.search(r'[+\-]?[0-9.]+',s.replace("−","-"))[0])
def val(v):
 return [*map(float,v.split())]
def fifth(v):
 return v[-1]*2-v[-2]
def pairs(a):
 out=[]
 ar=aff[a['id']]['AbilityValues']
 for k,sub in ar.items():
  if type(sub)!=dict:continue
  for f,z in sub.items():
   t=val(z)
   q=t+[round(fifth(t),8)]
   found=[i for i,r in enumerate(a['rows']) if list(map(lambda x:abs(nv(x)),r['values']))==list(map(abs,q))]
   out.append((k,f,q,found,z))
 return out

P="item_dark_carnival_relic_"
A="item_dark_carnival_affix_"
target=defaultdict(dict)
links={}
baseNames={'abilitycooldown':('冷却时间','秒'),'abilitymanacost':('魔法消耗',''),'abilitycastrange':('施法距离',''),
 'abilitydamage':('技能伤害',''),'abilitycharges':('充能次数','次'),'abilitychargerestoretime':('充能恢复时间','秒'),
 'abilityduration':('持续时间','秒'),'abilitychanneltime':('持续施法','秒'),'abilitychannelcost':('每秒魔法消耗',''),
 'abilityhealthcost':('生命消耗',''),'abilityhealthcostpercentage':('生命消耗','%'),'additional_levels':('额外等级','级')}
baseNames.update({'attack_rate_tooltip':('触手攻击间隔','秒'),'horror_release_threshold':('释放魔物所需损失的护盾',''),
 'sidegunner_fire_rate':('侧翼机枪攻击间隔','秒'),'damage_reduction_percent':('每次弹跳的伤害损失','%'),
 'step_distance':('每次践踏距离',''),'pulse_interval':('引爆间隔','秒'),'tree_distance':('树木距离',''),
 'missile_spawn_interval':('导弹间隔','秒'),'damage_cleanse':('每次驱散需要伤害',''),'distance_per_mine':('每颗地雷距离',''),
 'strike_interval':('攻击间隔','秒'),'base_attack_time':('基础攻击间隔','秒'),'attack_rate':('攻击间隔','秒')})
aliases={'horror_damage_min':'魔物最低攻击','horror_damage_max':'魔物最高攻击','horror_damage_tooltip':'魔物平均攻击',
'illusion_damage_out_pct':'幻象输出修正','replica_damage_outgoing':'复制体攻击修正','focusfire_damage_reduction':'自身攻击伤害修正',
'tooltip_outgoing':'复制体实际输出','redirect_speed_penatly':'举盾移速变化','damage_reduction_percent':'每次弹跳的伤害损失',
'AbilityCastRange':'施法距离','movespeed_slow':'移动速度变化','trail_move_slow':'路径移速变化','movement_slow':'移动速度变化',
'attack_slow':'攻击速度变化','attackspeed_slow':'攻击速度变化','min_target_distance':'飞轮最短投掷距离',
'max_target_distance':'飞轮最远投掷距离','max_throw_duration':'飞轮最远投掷用时','strike_interval':'回音重斩攻击间隔'}
other={}
def floatArray(z):
 if not z:return []
 try: return val(z)
 except: return []
def fieldRecord(obj,key,source):
 x=source[obj];m={k.lower():y for k,y in x.get('AbilityValues',{}).items()}.get(key)
 z={k.lower():v for k,v in x.items() if isinstance(v,str)}.get(key)
 if isinstance(m,dict): return floatArray(m.get('value',z)),m
 return floatArray(m if m!=None else z),{}
def unitName(txt):
 unit=''
 if txt[-1] in '秒个级层次倍%°' and not txt.endswith(('等级','升级','层次','每秒','总计','首次','暴击倍率','最后一次','每层','每次')):unit=txt[-1];txt=txt[:-1]
 return txt,unit
def clean(l):
 l=re.sub('<[^>]+>','',l)
 l=re.sub(r'%[\w_]+%','',l)
 return l.strip().strip('%+:： \t')
def local(k,f):
 return label(k,f) or label(k.replace('_dc',''),f) or label(k.removesuffix('_dc'),f)
def cnunit(k,f,m):
 l=local(k,f);n=clean(l)
 if f.startswith('ability') and f in baseNames:return baseNames[f]
 if (k,f) in other: return other[k,f]
 if f in other: return other[f]
 if not n or not re.search('[一-鿿]',n):return '',''
 u=''
 if '%' in l or re.search('(_pct|_percent|_percentage)$',f) or m.get('display_type')=='percent':u='%'
 elif re.search('(_delay|duration|_interval|_cooldown|_time|_lifetime|_duration_tooltip|_delay_tooltip)$',f) or re.search('(时间|持续|施法间隔|冷却|延迟)$',n):u='秒'
 return n,u
def thin(d):return {k:v for k,v in d.items() if v not in (0,False,'',[],{},None)}
for a in skills+rels:
 rows=[]
 pp=pairs(a)
 for i,(k,f,q,indexes,z) in enumerate(pp):
  if not indexes:raise ValueError(f"Unmatched tier series in {a['id']}: {k}.{f} {z}")
  idx=i if len(pp)==len(a['rows']) and i in indexes else indexes[0]
  r=a['rows'][idx]
  key=f.lower()
  v,m=fieldRecord(k,key,data)
  red=key in [x.lower() for x in symbols] or m.get('affix_percent_reduction')=='1'
  sign=1
  for x,y in zip(r['values'],q):
   if y and nv(x):
    sign=1 if (nv(x)>0)==(y>0) else -1
    break
  n=r['label'].split(' · ')[-1]
  unit=re.sub(r'^[+−\-.\d\s]+','',r['values'][-1])
  if red or key.startswith('ability') and key in baseNames:
   if key in baseNames:n,unit=baseNames[key]
   elif red:unit='秒' if '间隔' in n else ''
  if f in aliases:n=aliases[f]
  if k=='item_dark_carnival_relic_side_gunner' and key=='sidegunner_fire_rate':n='攻击间隔'
  if key!='additional_levels':target[k][key]=(n,unit)
  rows.append(dict(t=k,f=key,i=idx,rev=sign<0,red=red))
 links[a['id']]=rows
# Fixed and variable properties. Keep every numeric target even if a prerequisite supplies the only nonzero value.
shared={'kez_falcon_rush':'kez_echo_slash','kez_talon_toss':'kez_grappling_claw','kez_shodo_sai':'kez_kazurai_katana','kez_ravens_veil':'kez_raptor_dance','troll_warlord_whirling_axes_melee':'troll_warlord_whirling_axes_ranged','bex_engorge':'bex_howling_mass'}
for k in hd:
 if k.startswith('largo_song'):shared[k]='largo_amphibian_rhapsody'
otherPath=(tools/"power_fields.txt")
if otherPath.exists():
 for line in otherPath.read_text('utf8').splitlines():
  if not line or line.startswith('#'):continue
  key,n=line.split(None,1)
  other[tuple(key.split('.')) if '.' in key else key]=unitName(n)
powers={}
omitted=[]
for k in list(bases)+['shredder_twisted_chakram']:
 x=data[k]
 sk=hd.get(k,{})
 kind=sk.get("kind",'')
 cap=int(x.get("MaxLevel",3 if x.get("AbilityType")=='ABILITY_TYPE_ULTIMATE' else 4)) if k in hd else 1
 fields={}
 keys=list(dict.fromkeys([*target[k],*props(k),*[f.lower() for f in x.get('AbilityValues',{})]]))
 for f in keys:
  v,m=fieldRecord(k,f,data)
  up={b.removeprefix('special_bonus_'):y for b,y in m.items() if re.fullmatch('special_bonus_(scepter|shard)(_[123])?',b)}
  grow=float(m.get("hero_levelup",0));interval=int(m.get("levelup_interval",1))
  orb=m.get('levelkey','').replace('level','')
  n,u=target[k].get(f,cnunit(k,f,m))
  if (k,f) in other: n,u=other[k,f]
  if f not in target[k] and (not (any(v) or up or grow) or not n or f=='abilitycastpoint' and k!='sniper_assassinate_dc'):
   if (any(v) or up or grow) and f!='abilitycastpoint':omitted.append([k,f,v,up,grow])
   continue
  if f in target[k] and not v and not up:print('ZERO',k,f,n)
  fields[f]=thin(dict(n=n,u=u,v=v or [0],up=up,step=grow,every=interval if grow else 0,orb='invoker_'+orb if orb else '',
      aoe=m.get('affected_by_aoe_increase')=='1',dmg=m.get('CalculateSpellDamageTooltip')=='1',
      shard=m.get('RequiresShard')=='1',scepter=m.get('RequiresScepter')=='1'))
 powers[k]=thin(dict(cap=cap,bind=shared.get(k),ult=kind.startswith("终极") or kind=='乐曲' or k=='bex_engorge',
    raiseUlt='等级上限' in rv.get(k,{}).get('intro',''),gate=kind[:2] if kind in ['神杖技能','魔晶技能'] else '',fields=fields))
def leaves(k):
 if k=='item_aghanims_shard':return 0
 if not items[k]['routes']:return 1
 return sum(leaves(r['id'])*r['qty'] for r in items[k]['routes'][0]['ingredients']) or 1
im={}
for line in (tools/"item_fields.txt").read_text('utf8').splitlines():
 if not line or line.startswith('#'):continue
 f,n=line.split(None,1);im[f.lower()]=unitName(n)
gear={}
extraItems=[]
for k,cat in items.items():
 x=gitems[k];fields={};il=int(x.get('ItemBaseLevel','1'))
 for f in props(k,gitems):
  v,m=fieldRecord(k,f,gitems)
  if not any(v):continue
  t=1 if m.get('apply_stat_bonus')=='1' else 2 if m.get('apply_active_bonus')=='1' else 0
  n,u=im.get(f,cnunit(k,f,m))
  if f in baseNames and f.startswith('ability'):n,u=baseNames[f]
  if not n:
   if t: raise ValueError((k,f))
   if cat['kind'] in ('antique','gear'):extraItems.append((k,f,v))
   continue
  if k=='item_manta' and f=='bonus_movement_speed':u='%'
  if k=='item_hydras_breath' and f=='damage':n='攻击力'
  if k=='item_hydras_breath' and f=='poison_damage_per_second':n='每秒目标生命伤害';u='%'
  if f=='abilitycastpoint':continue
  if (k,f) in other:n,u=other[k,f]
  if f=='mana_cost_tooltip' and 'abilitymanacost' in props(k,gitems):continue
  if f=='radius_tooltip' and k=='item_gungir':continue
  if k=='item_vampire_fangs':v=v[:1]
  if f=='bonus_aoe':n='作用范围加成'
  if k.startswith('item_necronomicon') or k.startswith('item_dagon'):v=[v[min(il-1,len(v)-1)]]
  fields[f]=thin(dict(n=n,u=u,v=v,type=t,aoe=m.get('affected_by_aoe_increase')=='1'))
 behavior=x.get('AbilityBehavior','')
 use=('PASSIVE' not in behavior and 'TOGGLE' not in behavior and bool(fields.get('abilitycooldown') or fields.get('abilitychargerestoretime')))
 gear[k]=dict(holes=leaves(k),use=use,fields=fields)
attrs={k:[float(h.get('Attribute'+p+s+q,0)) for p,q in (('Base',''),('','Gain')) for s in ('Strength','Agility','Intelligence')] for k,h in heroes.items() if k in heros}
result={'powers':powers,'effects':links,'gear':gear,'attrs':attrs}
expected={a["id"] for a in skills+rels}
assert set(links)==expected
for gem,entries in links.items():
    for effect in entries:
        field=effect["f"]
        assert field=="additional_levels" or field in powers[effect["t"]].get("fields",{}),gem
output=json.dumps(result,ensure_ascii=False,separators=(",",":"),allow_nan=False).encode("utf-8")
print("Gems:",len(links),"targets:",sum(map(len,links.values())),"items:",len(gear))
print("SHA256:",hashlib.sha256(output).hexdigest())
if args.output:
    args.output.write_bytes(output)
elif output!=(root/"Simulation.json").read_bytes():
    raise SystemExit("Simulation data differs. Inspect the client build and catalog before replacing files.")
else:
    print("Match: Simulation.json")
