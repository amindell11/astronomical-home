s=open('../../neon/r7/exp_r7A2_plain26.mjs',encoding='utf-8').read()
s=s[:s.index('function bootDiff')]
def rep(a,b,n=1):
    global s
    assert s.count(a)==n,(s.count(a),a); s=s.replace(a,b)
rep("from '../brains/shoal.mjs'","from '../../neon/brains/shoal.mjs'")
s=s.replace("from '../r6/","from '../../neon/r6/")
rep("function runCell(seeds, handName, mode) {","function runCell(seeds, handName, mode, homeSafe) {")
rep("{ allowRip: mode === 'rip' }","{ allowRip: mode === 'rip', homeSafe }")
s+="""
// The lead's repeat. homeSafe false is the round 6 Shoal the claim was made on, true is what neon/brains/shoal.mjs flies now.
import os from 'node:os'; try{os.setPriority(process.pid,10);}catch{}
const [base,n,tag]=process.argv.slice(2),F=`rip1_${tag}_${base}.jsonl`;
if(fs.existsSync(F))throw Error('exists '+F);
for(let i=0;i<+n;i++)for(const old of [true,false])for(const hand of ['best10','typical'])for(const mode of ['guns','spin','rip'])
  fs.appendFileSync(F,JSON.stringify({old,hand,mode,...runCell([+base+i],hand,mode,!old).rows[0]})+'\\n');
"""
open('rip1.mjs','w',encoding='utf-8').write(s)
