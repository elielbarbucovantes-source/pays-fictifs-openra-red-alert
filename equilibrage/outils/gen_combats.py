import json, itertools, random, os, sys
import os; T=os.environ.get('TRAVAIL', os.path.expanduser('~/openra-combats/travail'))
cat={x['actor']:x for x in json.load(open(T+'/catalogue.json')) if 'actor' in x}
pf=json.load(open(T+'/parfaction.json'))
def dom(u):
    x=cat[u]
    if x['loco']=='air': return 'air'
    if 'Ship' in x['queue']: return 'mer'
    if 'Train' in x['queue'] or x['loco'] in ('rail','train'): return 'rail'
    return 'sol'
own={}
for f,us in pf.items():
    for u in us: own.setdefault(u,[]).append(f)
arm=[u for u in own if (cat[u]['arms'] or u in ('mukhar','porte.drone')) and dom(u)!='rail']
def closest(u,pool,k):
    return sorted(pool,key=lambda v:abs(cat[v]['cost']-cat[u]['cost']))[:k]
F=list(pf)
fights=[]; seen=set()
def n_for(a,b): return 5 if max(cat[a]['cost'],cat[b]['cost'])<=1600 else 3
def add(a,b,mode):
    key=(mode,)+tuple(sorted((a,b))) if mode=='egal' else (mode,a,b)
    if key in seen or a==b: return
    seen.add(key); n=n_for(a,b)
    na,nb=(n,n) if mode=='egal' else (max(1,round(n*0.6)),n)
    fights.append(dict(a=a,b=b,na=na,nb=nb,mode=mode,dom=dom(a) if dom(a)==dom(b) else dom(a)+'/'+dom(b)))
for a in arm:
    fa=own[a]; da=dom(a)
    for f in F:
        if f in fa: continue
        pool_same=[v for v in pf[f] if v in arm and dom(v)==da]
        if da=='air':
            for v in closest(a,pool_same,1): add(a,v,'egal')
            for v in closest(a,[v for v in pf[f] if v in arm and dom(v)=='sol'],1): add(a,v,'egal')
        else:
            for v in closest(a,pool_same,2): add(a,v,'egal')
    others=[v for f in F if f not in fa for v in pf[f] if v in arm and dom(v)==da]
    for v in closest(a,others,3): add(a,v,'sous_nombre')
random.Random(1).shuffle(fights)
json.dump(fights,open(T+'/combats.json','w'),indent=0)
cnt={}
for x in fights:
    for u in (x['a'],x['b']): cnt[u]=cnt.get(u,0)+1
print(len(fights),'combats;', len(arm),'unités armées; min apparitions', min(cnt.values()), [u for u in arm if cnt.get(u,0)<3])
print('non testées (sans arme ou rail):', sorted(u for u in own if u not in arm))
