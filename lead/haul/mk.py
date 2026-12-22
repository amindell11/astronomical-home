s=open('wonder/haul.mjs',encoding='utf8').read()
def r(a,b):
    global s
    assert s.count(a)==1,(s.count(a),a); s=s.replace(a,b)
s=s.replace("from '../","from '../../").replace("from './shoal_kidnap.mjs'","from '../../wonder/shoal_kidnap.mjs'")
r("fs.mkdirSync('haul', { recursive: true });\nconst out = `haul/${TAG}_${base}.jsonl`;","fs.mkdirSync('rows', { recursive: true });\nconst out = `rows/${TAG}_${base}.jsonl`;")
r("`haul/frames_${TAG}_${seed}_${arm}.json`","`rows/frames_${TAG}_${seed}_${arm}.json`")
r("const [brainKind, policy] = [arm.slice(0, arm.lastIndexOf('-')), arm.slice(arm.lastIndexOf('-') + 1)];",
  "const brainKind = arm.slice(0, arm.lastIndexOf('-')), policy0 = arm.slice(arm.lastIndexOf('-') + 1);\n  const dull = policy0 === 'baitdull', policy = dull ? 'bait' : policy0;")
r("const hullList = bait ? [theirs, bait] : [theirs];","const hullList = bait && !dull ? [theirs, bait] : [theirs];")
r("const rec = { seed, arm, brain: brainKind, policy,","const rec = { seed, arm, brain: brainKind, policy: policy0,")
open('lead/haul/haul.mjs','w',encoding='utf8',newline='\n').write(s)
