"""Verify/build the offline simulator HUD assets from the local game. Python 3.10+, Pillow, numpy.
    python tools/make_hud.py "...\game" [--write]
No network, no game modification. SimHud.json includes only the 31 heroes in Catalog.json.
"""
import argparse, io, json, re, struct, zipfile, xml.etree.ElementTree as ET
from pathlib import Path
from make_party_profiles import selected_vpk_files, decode
import html

root = Path(__file__).resolve().parents[1]
wanted = {}
def textures(folder, names, extension="png"):
    for n in names.split():
        name = n if not n.startswith('primary_attribute_icon_') else n[23:]
        wanted[f"panorama/images/{folder}/{n}_{extension}.vtex_c"] = name
dc = "events/dark_carnival/"
textures(dc+"icons", "cog_empty cog_common cog_uncommon cog_rare cog_legendary cog_unique_big cog_mask cog_bad cog_bad_small affix_border item_affix_socket")
textures(dc+"pve/hud", "souvenir_background")
textures(dc+"pve", "loading_screen")
textures(dc+"pve/icons/augments", "grow shrink plunge splash hexed_bargin")
textures(dc+"textures", "texture_fabric texture_woodgrain")
textures("items/dark_carnival_game_mode", " ".join("dark_carnival_socket_tool_"+n for n in ("upgrade","duplicate","extract","cleanse")))
textures("hud", "cooldown")
textures("hud/reborn/dark_carnival", "ability_bg inventory_bg side_flare_tall right_flare_bg gold_bg", "psd")
textures("hud/reborn", "icon_damage icon_speed icon_attack_speed3 icon_armor icon_magic_resist aghsstatus_scepter aghsstatus_scepter_on aghsstatus_shard aghsstatus_shard_on inventory_item_bevel inventory_item_well gold_small", "psd")
textures("primary_attribute_icons", " ".join("primary_attribute_icon_"+x for x in ("strength","agility","intelligence","all")), "psd")
textures("items/dark_carnival_game_mode", " ".join("dark_carnival_affix_"+x for x in ("item_stat_bonus","item_active_bonus","item_extra_charge","support_all")))
for n in "aoe cooldown_reduction glasscannon magic_resist spell_amp".split():
    wanted[f"panorama/images/{dc}pve/icons/augments/{n}.vsvg_c"] = n

def parse_kv(data):
    ts = (m[0] for m in re.finditer(r'//[^\n]*|"(?:\\.|[^"\\])*"|[{}]|[^\s{}"]+',data.decode('utf-8-sig')) if not m[0].startswith('//'))
    def block():
        d = {}
        for k in ts:
            if k == '}': break
            v = next(ts)
            d[k.strip('"')] = block() if v == '{' else v.strip('"')
        return d
    return block()

def path_data(b):
    for i in range(16, 16+struct.unpack_from('<I',b,12)[0]*12, 12):
        if b[i:i+4] == b'DATA':
            start, n = struct.unpack_from('<II',b,i+4)
            buf = b[start+i+4:start+i+4+n]
            xml = ET.fromstring(buf[buf.index(b'<svg'):].rstrip(b'\0'))
            assert xml.attrib['viewBox'] == '0 0 24 24'
            return " ".join(p.attrib['d'] for p in xml.iter() if p.tag.endswith("}path"))
    raise ValueError("Missing vector DATA")

def merge(a,b):
    if not isinstance(b,dict):
        return dict(a,value=b) if isinstance(a,dict) else b
    if not isinstance(a,dict):
        a = {} if a is None else dict(value=a)
    return {**a,**{k:merge(a.get(k),v) for k,v in b.items()}}

def localize(raw):
    return {k.lower():v.replace('\\n','\n').replace('\\"','"') for k,v in
            re.findall(r'^\s*"([^"]+)"\s*"((?:\\.|[^"\\])*)"',raw.decode("utf-8-sig"),flags=re.M)}

def build_tips(lv, database, sim, catalog):
    def inherit(key,path=()):
        d = database.get(key,{})
        parent = d.get('_base')
        if parent in database and parent not in path+(key,): return merge(inherit(parent,path+(key,)),d)
        return d
    def clean(s):
        s = re.sub(r"<br\s*/?>","\n",s,flags=re.I)
        s = re.sub(r"<h1>(.*?)</h1>",r"\n【\1】\n",s,flags=re.I)
        return re.sub(r"\n{3,}","\n\n",html.unescape(re.sub(r"<[^>]*>","",s))).strip()
    def val(d,k):
        v=d.get(k)
        if isinstance(v,dict): v=v.get('value')
        return v or ''
    def numbers(v):
        return [float(s) for s in v.split()] if v and re.fullmatch(r'[-+\d.\s]+',v) else []
    result={}
    items={x['id']:x for x in catalog['items']+catalog['souvenirs']}
    for key,power in (sim['powers']|sim['gear']).items():
        d=inherit(key)
        prefix='dota_tooltip_ability_'+key.lower()
        tags=[prefix,prefix.removesuffix('_dc')]
        if d.get('_base'): tags.append('dota_tooltip_ability_'+d['_base'].lower())
        def tag(s):
            return next((lv[t+'_'+s] for t in tags if t+'_'+s in lv),'')
        body=clean(tag("description"))
        fields=power.get('fields',{})
        values=d.get('AbilityValues',{})
        raw={k.lower():val(d,k) for k in d if isinstance(d.get(k),str)}
        raw.update({k.lower():val(values,k) for k in values if val(values,k)})
        fallback={}
        tokens=set(q.lower() for q in re.findall(r'%([a-zA-Z0-9_]+)%',body))
        for t in tokens - fields.keys():
            f=numbers(raw.get(t,''))
            if f:fallback[t]=f
        if not body or any(t not in fields and t not in fallback for t in tokens) or re.search(r'\{[sdf]:|%[a-z_]+:',body):
            body=items.get(key,{}).get('intro',body)
        flags=d.get('AbilityBehavior','')
        kind=[]
        for flag,name in [('PASSIVE','被动'),('POINT','点目标'),('UNIT_TARGET','单位目标'),('NO_TARGET','无目标'),('TOGGLE','切换'),('AUTOCAST','自动施放')]:
            if 'DOTA_ABILITY_BEHAVIOR_'+flag in flags:kind.append(name)
        if not kind and key=='troll_warlord_battle_trance':kind=['无目标']
        if not kind and key in sim['gear']:kind=['主动' if power.get('use') else '被动']
        dmg={'DAMAGE_TYPE_MAGICAL':'魔法','DAMAGE_TYPE_PHYSICAL':'物理','DAMAGE_TYPE_PURE':'纯粹'}.get(d.get('AbilityUnitDamageType'),'')
        pierce={'SPELL_IMMUNITY_ENEMIES_YES':'是','SPELL_IMMUNITY_ENEMIES_NO':'否'}.get(d.get('SpellImmunityType'),'')
        dispel={'SPELL_DISPELLABLE_YES':'是','SPELL_DISPELLABLE_NO':'否','SPELL_DISPELLABLE_YES_STRONG':'仅强驱散'}.get(d.get('SpellDispellableType'),'')
        labels={}
        for f in fields:
            txt=tag(f).strip('%：: ')
            if txt and '$' not in txt and '%' not in txt and len(txt)<23:labels[f]=txt
        tip=dict(kind=' / '.join(kind),damage=dmg,pierce=pierce,dispel=dispel,body=body,labels=labels,extra=fallback)
        for t in ('scepter','shard'):
            # Invoker ties each upgraded spell to one specific element, including
            # binary switches that are deliberately absent from the numeric sheet.
            orbs={int(field[-1]) for v in values.values() if isinstance(v,dict) for field in v
                  if re.fullmatch('special_bonus_'+t+'_[123]',field)}
            if orbs:
                assert len(orbs)==1,(key,t,orbs)
                tip[t+'Element']=orbs.pop()
            desc=clean(tag(t+'_description'))
            if desc and not any(q.lower() not in fields for q in re.findall(r'%([a-zA-Z0-9_]+)%',desc)):tip[t]=desc
        result[key]={k:v for k,v in tip.items() if v}
    return result

def generate(game):
    catalog = json.loads((root/'Catalog.json').read_text('utf-8-sig'))
    roster = [h['id'] for h in catalog['heroes']]
    for hero in roster:
        wanted["panorama/images/heroes/selection/npc_dota_hero_"+hero+"_png.vtex_c"]="portrait_"+hero
    hero_files = {k:'scripts/npc/heroes/npc_dota_hero_'+k+'.txt' for k in roster+['base']}
    locs = ['resource/localization/'+n+'_schinese.txt' for n in ('abilities','dota','dark_carnival_game_mode')]
    item_file = 'scripts/npc/items.txt'
    blobs = dict(selected_vpk_files(game/'dota', set(wanted)|set(hero_files.values())|set(locs)|{item_file}))
    assert set(wanted)<=blobs.keys(), set(wanted)-blobs.keys()
    base = parse_kv(blobs[hero_files['base']])['DOTAHeroes']['npc_dota_hero_base']
    npc = game/'dota_addons'/'dark_carnival'/'scripts'/'npc'
    overrides = {s['override_hero']:s for s in parse_kv((npc/'npc_heroes_custom.txt').read_bytes())['DOTAHeroes'].values()
                 if type(s)==dict and 'override_hero' in s}
    stats, abilities, skills, vectors, files = {}, {}, {}, {}, {}
    fields = ('StatusHealth StatusMana StatusHealthRegen StatusManaRegen ArmorPhysical MagicalResistance '
              'BaseAttackSpeed AttackDamageMin AttackDamageMax MovementSpeed').split()
    for hero in roster:
        prefix = 'npc_dota_hero_'+hero
        rec = parse_kv(blobs[hero_files[hero]])['DOTAHeroes'][prefix]
        spec = base|rec|overrides.get(prefix,{})
        stats[hero] = {k:float(spec[k]) for k in fields}
        for group in rec.values():
            if isinstance(group,dict):
                for key,d in group.items():
                    if type(d)==dict and ('AbilityBehavior' in d or 'AbilityValues' in d):
                        abilities[key] = d
        for s in catalog['augmentPools'][hero]['skills']:
            ability = s['id']
            pos = next((i for i in range(1,10) if spec.get('Ability'+str(i),'').removesuffix('_dc')==ability.removesuffix('_dc')),0)
            skills[ability] = dict(slot=pos)
    for name in ('npc_abilities_custom', 'npc_abilities_override'):
        for key,d in parse_kv((npc/(name+'.txt')).read_bytes())['DOTAAbilities'].items():
            if isinstance(d,dict):
                abilities[key] = merge(abilities.get(key,{}),d)
    def behavior(key, seen=()):
        d = abilities[key]
        if 'AbilityBehavior' in d: return d['AbilityBehavior']
        parent = d.get('_base')
        return behavior(parent,seen+(key,)) if parent in abilities and parent not in seen+(key,) else ''
    for key, s in skills.items():
        flags = behavior(key)
        s['passive'] = 'DOTA_ABILITY_BEHAVIOR_PASSIVE' in flags
        s['toggle'] = 'DOTA_ABILITY_BEHAVIOR_TOGGLE' in flags or 'DOTA_ABILITY_BEHAVIOR_AUTOCAST' in flags
    for path, key in wanted.items():
        b = blobs[path]
        if path.endswith('vsvg_c'):
            vectors[key] = path_data(b)
        else:
            payload=b[struct.unpack_from('<I',b)[0]:]
            if payload.startswith(b'\x89PNG'):
                files[key+'.png'] = payload
                continue
            mem = io.BytesIO()
            decode(b).save(mem,'PNG')
            files[key+'.png'] = mem.getvalue()
    lv={}
    for path in locs: lv.update(localize(blobs[path]))
    lv.update(localize((npc.parents[1]/'resource'/'addon_schinese.txt').read_bytes()))
    items=parse_kv(blobs[item_file])['DOTAAbilities']
    for name in ('npc_items_custom','npc_items_levels_override','npc_items_relics'):
        items=merge(items,parse_kv((npc/(name+'.txt')).read_bytes())['DOTAAbilities'])
    sim=json.loads((root/'Simulation.json').read_text('utf-8-sig'))
    tips=build_tips(lv,abilities|items,sim,catalog)
    metadata = dict(heroes=stats, skills=skills, vectors=vectors, tips=tips, assets={v:k for k,v in wanted.items()})
    return metadata, files

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('game',type=Path)
    parser.add_argument('--write',action='store_true')
    args = parser.parse_args()
    meta, images = generate(args.game)
    meta_file, image_file = root/'SimHud.json', root/'hud.zip'
    if args.write:
        meta_file.write_text(json.dumps(meta,sort_keys=True,ensure_ascii=False,separators=(',',':'))+'\n','utf8',newline='\n')
        with zipfile.ZipFile(image_file,'w') as archive:
            for name,b in sorted(images.items()):
                archive.writestr(zipfile.ZipInfo(name), b)
    else:
        assert json.loads(meta_file.read_text('utf8')) == meta
        # Compare actual pixels, independent of the installed PNG encoder.
        from PIL import Image
        with zipfile.ZipFile(image_file) as archive:
            assert set(archive.namelist()) == set(images)
            for k,b in images.items():
                with Image.open(io.BytesIO(b)) as one, Image.open(io.BytesIO(archive.read(k))) as two:
                    assert one.size==two.size and one.tobytes()==two.tobytes(), k
    print(len(meta['heroes']), 'heroes,',len(meta['skills']),'skills,',sum(x['passive'] for x in meta['skills'].values()),'passives,',len(images),'textures,',len(meta['vectors']),'vectors')
if __name__ == '__main__':
    main()
