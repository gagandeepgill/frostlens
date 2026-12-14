"""Extract per-base roll ranges from the pinned Exile-UI checkout."""
import hashlib
import json
import sys
import re
from pathlib import Path
source=Path(sys.argv[1])/'data'/'global'
def read(name, expected):
    raw=(source/('item '+name+' 2.json')).read_bytes()
    assert hashlib.sha1(b'blob %d\0'%len(raw)+raw).hexdigest()==expected
    return json.loads(raw.decode('utf-8-sig'))
items=read('bases','3cd2608930b1d80b06836e6a4609b3e9668c3d09')
mods=read('mods','2b1dcea3dc8fa23c0c35429f8ea6ac33a04fd21b')['universal']
def applies(tags,weights):
    for w in weights:
        if w[0] in tags: return len(w)>1 and w[1]>0
    return False
def textkey(text):
    return re.sub('[^a-z]','',text.lower())
lines=[]
profiles={}
for slot in items:
    if slot in ('charms','flasks','jewels'): continue
    for name,item in items[slot].items():
        tags=tuple(sorted(item['tags']))
        if tags not in profiles:
            profile=str(len(profiles))
            profiles[tags]=profile
            for key,series in mods.items():
                if len(series)<2 or any(len(m['text'])!=1 for m in series): continue
                rolls=[m for m in series if applies(tags,m.get('weights',[]))]
                for tier,m in enumerate(reversed(rolls),1):
                    text,values=m['text'][0][:2]
                    if not values or not all(isinstance(v,(int,float)) for v in values): continue
                    if text.count('.*')>2: continue
                    lines.append('\t'.join(map(str,['R',profile,textkey(text),tier,min(values),max(values),m['level'],m['name'],text.count('.*')])))
        lines.append('\t'.join(['B',name,slot,profiles[tags]]))
Path('rolls.tsv').write_text('\n'.join(lines)+'\n',encoding='utf-8',newline='\n')
