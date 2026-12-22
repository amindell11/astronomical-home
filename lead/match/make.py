s=open('../../wonder/match18.mjs',encoding='utf-8').read()
def rep(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a); s=s.replace(a,b)
for d in('petri','opus'): s=s.replace(f"from '../{d}/",f"from '../../{d}/")
rep("from '../lead/brains/","from '../brains/")
rep("make('yours', { sharp: true })","make('yours', { sharp: true, newest: true })")
rep("bump: 'game', heals: 'all', wrecks: 'soft' }","bump: 'game', heals: 'all', friends: 'game', wrecks: 'soft' }")
rep("fs.mkdirSync('match18', { recursive: true });\nconst out = `match18/${TAG}_${base}.jsonl`; fs.writeFileSync(out, '');","import os from 'node:os'; try { os.setPriority(process.pid, 10); } catch {}\nconst out = `${TAG}_${base}.jsonl`; if (fs.existsSync(out)) throw Error('exists ' + out); fs.writeFileSync(out, '');")
open('match.mjs','w',encoding='utf-8').write(s)
g=open('../../wonder/match18_score.py',encoding='utf-8').read()
assert g.count("match18/{tag}_*.jsonl")==1
open('score.py','w',encoding='utf-8').write(g.replace("match18/{tag}_*.jsonl","{tag}_*.jsonl"))
