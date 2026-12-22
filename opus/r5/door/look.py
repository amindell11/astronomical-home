import json,glob,sys
R=[json.loads(l) for g in sys.argv[1:] for f in glob.glob(g) for l in open(f)]
def m(a):
    a=[x for x in a if x is not None]; return round(sum(a)/len(a),1) if a else None
for arm in dict.fromkeys(r['arm'] for r in R):
    A=[r for r in R if r['arm']==arm]; print(arm.ljust(9),'out',sum(bool(r['pylon'] and r['alive']) for r in A),'of',len(A),f"({'+'.join(str(sum(bool(r['pylon'] and r['alive']) for r in A if r['hands']==h)) for h in ('typical','best10'))})",'back at',m([r['atRear'] for r in A]),'nearest Veil',m([r['nearVAtRear'] for r in A]),'war after',m([r['firstWar']-r['atRear'] for r in A if r['firstWar'] and r['atRear'] is not None]),'guards behind',m([100*r['guardBehind']/r['guardT'] for r in A if r['guardT']]),'dmg front/back',m([r['frontDamage'] for r in A]),m([r['backDamage'] for r in A]),'pylon dmg',m([r['ownDamage']+r['external'] for r in A]),'killers',{k:sum(r['killer']==k for r in A) for k in ('b','e','terrain')},'missiles',m([r['missiles'] for r in A]))
