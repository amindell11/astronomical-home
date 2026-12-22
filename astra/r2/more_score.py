from pick import crews,load,byPlayer
from score import metric
from pathlib import Path
import json,sys
from statistics import mean
arms=['repeatWaves','lastWave']
def winners(a):
    R=load(a+'_train')
    assert len(R)==len(set((r['seed'],r['crew'],r['bot']) for r in R))==32*30*3
    p={}
    for f in crews+['fixed']:
        t=byPlayer([r for r in R if r['crew']==f or f=='fixed'])
        p[f]=t[0][0];print(a,f,[(x,w,-d) for x,w,d,_ in t[:4]])
    return p
def evaluate(a,choice):
    R=load(a+'_test');M=choice['menu'];P=choice[a]
    Q={(r['seed'],r['crew'],r['bot']):r for r in R}
    seeds=list(range(418101,418229))
    assert len(R)==len(Q)==128*3*len(M)
    def rows(p):return [Q[s,f,p[f] if type(p)==dict else p] for s in seeds for f in crews]
    def descriptive(A):
        m=len(A)
        mins=sum(r['t'] for r in A)/60
        W=[r for r in A if r['result']=='blue']
        total=lambda k:sum(r[k] for r in A)
        return dict(N=m,wins=len(W),deliveries=sum(r['result']==r['crew'] for r in A),deaths=sum(r['result']=='death' for r in A),
                    timeouts=sum(r['result']=='timeout' for r in A),wiped=sum(r['unopposed'] for r in W),wavesInWins=sum(bool(r['arrivals']) for r in W),
                    clearWinSeconds=mean(r['clearSeconds'] for r in W) if W else None,arrivals=total('arrivals'),
                    minutes=mins,winsPerMinute=len(W)/mins,killsPerMinute=total('kills')/mins,newShipsPerMinute=total('entered')/mins,
                    clearFraction=total('clearSeconds')/(60*mins),unseenArrival=total('unseenArrivals'),contacts=sum(r['metrics']['veil']['contacts']>0 for r in A))
    def gain(pl):
        return metric([sum(int(Q[s,f,pl[f]]['result']=='blue')-int(Q[s,f,pl['fixed']]['result']=='blue') for f in crews)/3 for s in seeds],a+' conditioned')
    mat={p:[descriptive([Q[s,f,p] for s in seeds]) for f in crews] for p in M}
    for p in mat:print(a,p,[x['wins'] for x in mat[p]],sum(x['wins'] for x in mat[p]))
    print('specialists',descriptive(rows(P)))
    print('fixed',descriptive(rows(P['fixed'])))
    return dict(matrix=mat,chosen=descriptive(rows(P)),constant=descriptive(rows(P['fixed'])),ownAdvantage=gain(P),
                repeatChoices=gain(choice['repeatWaves']),exactPicks={f:descriptive([Q[s,f,P[f]] for s in seeds]) for f in crews})
if __name__=='__main__':
    if 'test' not in sys.argv:
        P={a:winners(a) for a in arms}
        P['menu']=list(dict.fromkeys([p for m in P.values() for p in m.values()]+['kill','brush','pressLock','pressTrack','hunt49','long','farFirst']))
        Path('more_picks.json').write_text(json.dumps(P,indent=2));print(P)
    else:
        P=json.loads(Path('more_picks.json').read_text())
        out={a:evaluate(a,P) for a in arms}
        Path('more_results.json').write_text(json.dumps(out,indent=2))

