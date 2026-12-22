import json,sys
from pathlib import Path
from pick import crews,load
from score import metric
from deathpick import arms
plan=json.loads(Path('death_picks.json').read_text())
policies=plan['union']
A=[r for arm in arms for r in load(arm+'_held')]
seeds=list(range(414001,414129))
D={(r['death'],r['crew'],r['bot'],r['seed']):r for r in A}
assert len(D)==len(A)==len(arms)*len(seeds)*len(policies)*3
def win(a,c,p,i):
    return int(D[a,c,p,i]['result']=='blue')
def advantage(a,picks):
    return [sum(win(a,c,picks[c],i)-win(a,c,picks['fixed'],i) for c in crews)/3 for i in seeds]
def change(x,y):return [a-b for a,b in zip(x,y)]
def rate(a,picks):
    return [[sum(win(a,c,p,i) for i in seeds) for p in [picks[c],picks['fixed'],'kill']] for c in crews]
output={'plan':plan,'n':len(seeds),'arms':{},'contrasts':{}}
for a in arms:
    picks=plan[a];out={}
    out['counts']=rate(a,picks)
    out['linkCounts']=rate(a,plan['links'])
    print(a,picks,'own (specialist, fixed, kill)',out['counts'],'same links',out['linkCounts'])
    out['gain']=metric(advantage(a,picks),'own gain')
    out['linksGain']=metric(advantage(a,plan['links']),'same choices')
    out['matrix']={p:[sum(win(a,c,p,i) for i in seeds) for c in crews] for p in policies}
    out['use']={c:{f:sum(D[a,c,picks[c],i].get(f,0)>0 for i in seeds) for f in ['latched','inherit','loaded','wreckContacts']} for c in crews}
    print(a,'affected',out['use'])
    print('posthoc best fixed',max((sum(row),p) for p,row in out['matrix'].items()))
    output['arms'][a]=out
for a in arms[1:]:
    c=output['contrasts'][a]={}
    c['own']=metric(change(advantage('links',plan['links']),advantage(a,plan[a])),'gain contrast vs '+a)
    c['same']=metric(change(advantage('links',plan['links']),advantage(a,plan['links'])),'matched picks vs '+a)
    c['absolute']=metric([sum(win('links',f,plan['links'][f],i)-win(a,f,plan[a][f],i) for f in crews)/3 for i in seeds],'absolute specialists vs '+a)
    c['kill']=metric([sum(win('links',f,'kill',i)-win(a,f,'kill',i) for f in crews)/3 for i in seeds],'old fixed vs '+a)
Path('death_results.json').write_text(json.dumps(output,indent=2))

