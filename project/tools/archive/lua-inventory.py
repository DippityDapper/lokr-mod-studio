#!/usr/bin/env python3
"""Inventories the Lua content (quests, encounters, dialogs, loot tables, items, configs) for the Lua-to-C# conversion: helper calls, table keys, lambda kinds, enums, localization calls and control flow.
Usage: tools/archive/lua-inventory.py [Resources/balance dir] [output.json]   (defaults: ExportedProject/Assets/Resources/balance, test-output/lua-inventory.json)
"""
import os,re,sys,collections,json
here=os.path.dirname(os.path.abspath(__file__))
root=sys.argv[1] if len(sys.argv)>1 else os.path.join(here,'..','ExportedProject','Assets','Resources','balance')
output=sys.argv[2] if len(sys.argv)>2 else os.path.join(here,'..','test-output','lua-inventory.json')
files=[]
for d,_,fs in os.walk(root):
    for f in fs:
        if f.endswith(('.txt','.lua','.bytes')) and not os.path.relpath(d,root).startswith(('abilitiesscript','unitdefinitions')):
            p=os.path.join(d,f); s=open(p,errors='ignore').read()
            if re.search(r'function\s*\(|\|\w*(,\s*\w+)*\||helper\.|cinematicHelper\.|dialogs\.|encounterLogic',s):
                files.append((os.path.relpath(p,root),s))
def cat(p):
    parts=p.split('/'); return parts[0] if parts[0] not in ('questsdefinitions','encounterdefinitions') else parts[0]+'/'+(parts[1] if len(parts)>2 else '')
strip_strings=lambda s: re.sub(r'"(?:[^"\\]|\\.)*"|\'(?:[^\'\\]|\\.)*\'','""',s)
strip_comments=lambda s: re.sub(r'--\[\[.*?\]\]|--[^\n]*','',s,flags=re.S)
C=collections.Counter
calls=C(); colon=C(); keys=C(); lam_ctx=C(); lam_params=C(); func_ctx=C(); enums=C(); loc=C(); flow=C(); globals_assign=C(); cats=C(); lines_by_cat=C()
for p,s in files:
    c=cat(p); cats[c]+=1; lines_by_cat[c]+=s.count('\n')+1
    for m in re.finditer(r'__([DNRC])\s*\(',s): loc[m.group(1)]+=1
    t=strip_strings(strip_comments(s))
    for m in re.finditer(r'(?<![\w.:])([A-Za-z_]\w*)\.([A-Za-z_]\w*)\s*\(',t): calls[m.group(1)+'.'+m.group(2)]+=1
    for m in re.finditer(r'(?<![\w.:])([A-Za-z_]\w*):([A-Za-z_]\w*)\s*\(',t): colon[m.group(1)+':'+m.group(2)]+=1
    for m in re.finditer(r'[{,\s](\w+)\s*=(?!=)',t): keys[m.group(1)]+=1
    for m in re.finditer(r'(\w+)\s*=\s*\|([^|]*)\|',t): lam_ctx[m.group(1)]+=1; lam_params[('|'+m.group(2).replace(' ','')+'|')]+=1
    for m in re.finditer(r'(\w+)\s*=\s*function\s*\(([^)]*)\)',t): func_ctx[m.group(1)+'('+m.group(2).replace(' ','')+')']+=1
    for m in re.finditer(r'(?<![\w.:])([A-Z]\w*)\.([A-Z]\w*)(?!\s*\()',t): enums[m.group(1)+'.'+m.group(2)]+=1
    for kw in ('if','elseif','for','while','repeat','return','local','goto','break','and','or','not'):
        flow[kw]+=len(re.findall(r'\b'+kw+r'\b',t))
    flow['..(concat)']+=t.count('..')
    flow['#(length)']+=len(re.findall(r'#\w',t))
    for m in re.finditer(r'^\s*([A-Za-z_]\w*)\s*=\s*',t,flags=re.M): globals_assign[m.group(1)]+=1
out={'files':len(files),'cats':cats.most_common(),'lines':lines_by_cat.most_common(),'calls':calls.most_common(400),'colon':colon.most_common(60),'keys':keys.most_common(150),'lam_ctx':lam_ctx.most_common(80),'lam_params':lam_params.most_common(30),'func_ctx':func_ctx.most_common(60),'enums':enums.most_common(80),'loc':loc.most_common(),'flow':flow.most_common()}
os.makedirs(os.path.dirname(output),exist_ok=True)
json.dump(out,open(output,'w'),indent=0)
print(len(files),'files'); print(cats.most_common())
