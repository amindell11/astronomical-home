import sys,json
from pathlib import Path
from pick import crews,load,byPlayer
from score import metric
arms=['still','rivals','fragile']
def freeze(name):
    R=load(name+'_hpPick')
    assert len(R)==len(set((r['crew'],r['seed'],r['bot']) for r in R))==32*30*3
    picks={}
    for c in crews+['fixed']:
        sample=[r for r in R if c=='fixed' or r['crew']==c]
        table=byPlayer(sample)
        picks[c]=table[0][0]
        print(name,c,[(p,n,-d) for p,n,d,t in table[:4]])
    return picks
def evaluate(name,picks):
    A=load(name+'_hpHeld')
    D={(r['crew'],r['bot'],r['seed']):r for r in A}
    seeds=list(range(417301,417429))
    assert len(A)==len(D)==len(picks['menu'])*128*3
    P=picks[name];out={'matrix':{},'wipes':{}}
    for bot in picks['menu']:
        Y=[[D[f,bot,i] for i in seeds] for f in crews]
        out['matrix'][bot]=[sum(x['result']=='blue' for x in y) for y in Y]
        out['wipes'][bot]=[sum(x['result']=='blue' and x['kills']==4 for x in y) for y in Y]
    successes=lambda f,p,i: int(D[f,p,i]['result']=='blue')
    per=sum(out['matrix'][P[c]][j] for j,c in enumerate(crews));fixed=sum(out['matrix'][P['fixed']])
    wipes=sum(out['wipes'][P[c]][j] for j,c in enumerate(crews))
    print(name,'selected',P,'recovered',per,'of which wipes',wipes,'fixed',fixed)
    print('all',out['matrix'])
    out['gain']=metric([sum(successes(c,P[c],i)-successes(c,P['fixed'],i) for c in crews)/3 for i in seeds],name)
    return out
if __name__=='__main__':
    if 'score' in sys.argv:
        picks=json.loads(Path('hp_picks.json').read_text())
        out={a:evaluate(a,picks) for a in arms}
        Path('hp_scores.json').write_text(json.dumps(out,indent=2))
    else:
        P={name:freeze(name) for name in arms}
        P['menu']=list(dict.fromkeys([p for d in P.values() for p in d.values()]+['kill','brush','farFirst','hunt49','pressTrack']))
        print('frozen',P)
        Path('hp_picks.json').write_text(json.dumps(P,indent=2))
