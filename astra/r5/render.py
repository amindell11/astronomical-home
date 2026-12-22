import json
from pathlib import Path
import numpy as np
from field import load
from stats import data

def read(name):
    return json.loads(Path(name+'.json').read_text(encoding='utf8'))

def rate(m,k,t):
    return round(float(m[k].sum()*60/m[t].sum()),1)

g=read('story')['gates']
for pair in g.values():
    for clip in pair:
        for frame in clip['frames']:
            frame['s']=[s[:6] for s in frame['s']]
w=read('durable-scenes')
back={}
for name,results in [('bot',load('follow')|load('equalRange')),('four',load('fullFour')),('eighteen',load('fullEighteen'))]:
    bars=[]
    for k,title in [('hunter','Published hunter'),('flank','Close rear'),('mirror','Close front'),('back','26 u rear'),('front','26 u front')]:
        m=results[k]
        assert len(m['ok'])==32
        bars.append([title,int(m['ok'].sum()),f"{rate(m,'hits','t'):.1f} / {rate(m,'kills','t'):.1f}"])
    back[name]=bars

score={}
for key,d in [('original',data('laser')|data('engines')),('charged',data('costGun'))]:
    bars=[]
    for v,title in [('plug','Throw the plug'),('around','Fly around'),('corner','Reverse around'),('turn','Turn in front'),('loose','Throw loose'),('sham','Sham'),('straight','Straight in')]:
        m=d['late_'+v]
        assert len(m['out'])==64 and not m['guardDeaths'].any()
        bars.append([title,int(m['out'].sum()),f"{m['damage'].mean():.0f}  ·  {rate(m,'hits','time'):.1f} / 0"])
    score[key]=bars

returns={}
for key,d in [('original',data('return40')|data('free40')),('charged',data('cost40'))]:
    bars=[]
    for v,title in [('pilot','Player throw'),('flee','Throw and leave'),('drift','Sideways drift'),('oblique','Diagonal drift'),('shoal','Quiet Shoal'),('live','Armed Shoal')]:
        m=d[v]
        assert len(m['left'])==48
        n=int(m['retaken'].sum())
        center=int(np.sum(m['stable']*m['left']))
        anyDeck=int(np.sum(np.maximum(m['anyStable'],m['stable'])*m['left']))
        lane=int(np.sum(m['stable']*m['left']*m['originalGap']))
        bars.append([title,n,f"{center} / {lane} / {anyDeck}"])
    returns[key]=bars
story=dict(gates=g,wreck=w,back=back,score=score,returns=returns,**read('routes'))
html=Path('replay.template').read_text(encoding='utf8').replace('__STORY__',json.dumps(story,separators=(',',':'),allow_nan=False))
Path('replay.html').write_text(html,encoding='utf8')

