from pathlib import Path
from results import read, tally, np
import json

raw=read('pointer')
paths=read('beam')
scores={}
for tag,arms in [('long',['longPrice','longUsual','longWrong']),('short',['priced','usual','backwards'])]:
    scores[tag]=[]
    for arm in arms:
        d=raw[arm];v=paths[arm]
        np.testing.assert_array_equal(d['seed'],v['seed'])
        np.testing.assert_array_equal(d['openBoth'],v['whole'])
        q={k:tally(d,k)for k in ('openOne','openBoth','clearReturn','bothClear')}
        q['passedBoth']=tally(v,'passedBoth')
        scores[tag].append(q)

html=Path('pilot.template').read_text(encoding='utf8')
html=html.replace('__FLIGHTS__',Path('beam-frames.json').read_text()).replace('__SCORES__',json.dumps(scores,separators=(',',':')))
Path('pilot.html').write_text(html,encoding='utf8')
