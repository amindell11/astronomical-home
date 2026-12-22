import json,glob,random,os,statistics as st
random.seed(5)
def boot(d,n=3000):
    m=sorted(sum(random.choice(d) for _ in d)/len(d) for _ in range(n)); return [round(x,3) for x in (sum(d)/len(d),m[int(.025*n)],m[int(.975*n)])]
med=lambda v:round(st.median(v),1) if v else None
R={}
for f in ['shoal','bastion','veil']:
    for a in ['today','r11','mind']:
        p=f'approach13/{f}_{a}.json'
        if os.path.exists(p): R[f,a]=json.load(open(p))['result']
for (f,a),r in R.items():
    for pl,rows in r.items():
        n=len(rows); hit=sum(x['tHit'] is not None for x in rows)
        real=[x['tMind'] for x in rows if x['tMind'] is not None]; fake=[x['tFake'] for x in rows if x['tFake'] is not None]
        print(f"{f:8}{a:6}{pl:7} hit {hit}/{n} medHit {med([x['tHit'] if x['tHit'] is not None else 40 for x in rows])} shot {med([x['tShot'] if x['tShot'] is not None else 40 for x in rows])} near {med([x['tNear'] if x['tNear'] is not None else 40 for x in rows])} | shape about you {len(real)}/{n} @{med(real)} about nobody {len(fake)}/{n} @{med(fake)} | share {boot([x['realShare']-x['fakeShare'] for x in rows])} real {round(sum(x['realShare'] for x in rows)/n,2)} fake {round(sum(x['fakeShare'] for x in rows)/n,2)} | pre {sum(x['mindPre'] for x in rows)} | before shot {sum(x['tMind'] is not None and x['tMind']+.5<(x['tShot'] if x['tShot'] is not None else 40) for x in rows)}/{n} fake-before {sum(x['tFake'] is not None and x['tFake']+.5<(x['tShot'] if x['tShot'] is not None else 40) for x in rows)} dmind {med([x['dMind'] for x in rows if x['dMind']])}")
