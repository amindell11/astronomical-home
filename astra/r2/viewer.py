from pathlib import Path
import json
from collections import OrderedDict
def take(file):
    d=json.loads(Path(file).read_text())
    def pack(f):
        return [round(f['t'],2),[None if a is None else [round(v,3) for v in a[:3]] for a in f['s']],
          [[a[0],round(a[2])] for a in f.get('ropes',[])],[[a[0],round(a[1])] for a in f.get('beams',[])]]
    return {'frames':[pack(f)for f in d['frames']if f['t']<6.00001],'rocks':[[v['x'],v['y'],v['r']]for v in d['rocks']if abs(v['x']-17)<58 and abs(v['y'])<40],'target':d['goals']['bastion']}
def group(prefix,bot,seed):
    files=[take(f'{prefix}_{j}_{c}_{bot}_{seed}.json')for j,c in enumerate(['bastion','shoal','veil'])]
    field=list({tuple(o):o for d in files for o in d.pop('rocks')}.values())
    return {'d':files,'rocks':field}
out={'quiet':group('demo','watch',410901),'live':group('play','brush',410911)}
template=Path('viewer.template').read_text(encoding='utf-8')
Path('compare.html').write_text(template.replace('/* FRAMES */',json.dumps(out,separators=(',',':'))),encoding='utf-8')

