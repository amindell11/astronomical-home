import json
from pathlib import Path

crews=['bastion','shoal','veil']
def load(path):
    return [json.loads(l) for l in Path(path+'.jsonl').read_text().splitlines()]
def metric(rows):
    return (sum(r['result']=='blue' for r in rows),-sum(r['result']=='death' for r in rows),-sum(r['t'] for r in rows)/len(rows))
def byPlayer(rows):
    players=list(dict.fromkeys(r['bot'] for r in rows))
    return sorted([(p,*metric([r for r in rows if r['bot']==p])) for p in players],key=lambda x:x[1:],reverse=True)
if __name__=='__main__':
    A=load('choose')
    assert len(A)==32*25*3 and len(set((r['crew'],r['bot'],r['seed']) for r in A))==len(A)
    plan={}
    for c in crews+['fixed']:
        ranked=byPlayer([r for r in A if r['crew']==c or c=='fixed'])
        plan[c]=ranked[0][0]
        print(c,[(p,n,-d,round(-t,1)) for p,n,d,t in ranked[:8]])
    plan['additional']=list(dict.fromkeys([p for c in crews+['fixed'] for p,*_ in byPlayer([r for r in A if r['crew']==c or c=='fixed'])[:2]]+['brush','bank','finish49','hunt49']))
    print(plan)
    Path('picks.json').write_text(json.dumps(plan,indent=2))

