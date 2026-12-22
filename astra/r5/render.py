import json
from pathlib import Path
from field import load

g=json.loads(Path('story.json').read_text())['gates']
for pair in g.values():
    for clip in pair:
        for f in clip['frames']:f['s']=[s[:6] for s in f['s']]
w=json.loads(Path('durable-scenes.json').read_text())
results=load('follow')|load('calibrated')|load('equalRange')
back={}
for name,profile in [('bot',''),('best10','best10'),('typical','typical')]:
    bars=[]
    for k,title in [('hunter','Published hunter'),('flank','Close rear'),('mirror','Close front'),('back','26 u rear'),('front','26 u front')]:
        m=results[k+profile]
        if len(m['ok'])!=32:raise ValueError('Incomplete '+k+profile)
        bars.append([title,int(m['ok'].sum())])
    back[name]=bars
html=Path('replay.template').read_text(encoding='utf8').replace('__STORY__',json.dumps(dict(gates=g,wreck=w,back=back),separators=(',',':')))
Path('replay.html').write_text(html,encoding='utf8')

