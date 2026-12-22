# The restaged introduction (r4/meet.mjs) with the crew that learns. Writes meet5.mjs, nothing else changed.
s=open('../r4/meet.mjs',encoding='utf8').read()
for a,b in [("'./meet_stage.mjs'","'../r4/meet_stage.mjs'"),("'./cause.mjs'","'../r4/cause.mjs'"),("'./screen.mjs'","'../r4/screen.mjs'"),("veil4.mjs","veil5.mjs"),("{ patch: set.patch ?? SET.patch, last, calm }","{ patch: set.patch ?? SET.patch, last, calm, mates: true, learn: globalThis.LEARN ?? false }")]:
    assert a in s,a; s=s.replace(a,b)
open('meet5.mjs','w',encoding='utf8').write(s)
