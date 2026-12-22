import json,sys
from pathlib import Path
from pick import crews,load,byPlayer
arms=['links','stick','drift','vanish']
def choose(arm):
    A=load(arm+'_pick')
    n=32*28*3
    assert len(A)==n==len(set((r['crew'],r['seed'],r['bot']) for r in A))
    assert set(r['seed'] for r in A)==set(range(413001,413033))
    selected={}
    for c in crews+['fixed']:
        results=byPlayer([r for r in A if r['crew']==c or c=='fixed'])
        selected[c]=results[0][0]
        print(arm,c,[(p,w,-d) for p,w,d,t in results[:4]])
    return selected
if __name__=='__main__':
    result={arm:choose(arm) for arm in arms}
    result['union']=list(dict.fromkeys([p for a in result.values() for p in a.values()]+['kill','brush','lean','tail','hunt49']))
    print(result)
    Path('death_picks.json').write_text(json.dumps(result,indent=2))

