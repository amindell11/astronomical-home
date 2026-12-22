from pathlib import Path
import json

def clip(name,lo=0,hi=60):
    d=json.loads(Path(name+'.json').read_text(encoding='utf-8'))
    frames=[[round(f['t'],2),[[round(v,3) for v in p[:3]] if p else None for p in f['s']], [round(f['prize'][j],2) for j in ['x','y']] if 'prize' in f else None] for f in d['frames'] if lo-.001<=f['t']<=hi+.001]
    return {'frames':frames,'r':d['radii'],'rocks':[[z['x'],z['y'],z['r']] for z in d['rocks']]}
files={
 'save':[clip('fight-bounded-shove-0-1839'),clip('release-bounded-shove-0-1839')],
 'grip':[clip('rubber-bounded-brush-0-3030'),clip('smooth-bounded-brush-0-3030')],
 'crew':[clip('bring-bounded-watch-0-1706',0,6.6),clip('bring-offset-watch-0-1706',0,6.6)],
 'pass':[clip('mouth_scout-mouth-center-101',-8),clip('mouth_scout-looseMouth-center-101',-8)],
 'bluff':[clip('strict_demo-coast-803'),clip('strict_demo-last-803')]}
template=Path('replays.template').read_text(encoding='utf-8')
Path('replay.html').write_text(template.replace('/* DATA */',json.dumps(files,separators=(',',':'))),encoding='utf-8')

