from results import *
out=[]
say=out.append
def table(cols,rows):
    say('| '+' | '.join(cols)+' |')
    say('|'+'|'.join(['---']+['---:']*(len(cols)-1))+'|')
    for r in rows:
        assert len(r)==len(cols)
        say('| '+' | '.join(map(str,r))+' |')
    say('')

say('# Counterpoint measurements')
say('')
say('Each exit required the pylon to fall and the live pilot to reach y ≤ −35 within 26 s of starting. Personal means the player supplied all required hits. The 90 s columns also count later completions. Rates pool all hits and pilot gun kills per minute of active trial time. Objective hits are included and broken out. Cold waits are excluded from active time. These angular settings are labels for simulated hands. The close, large, stationary target inflates hits per minute.')
say('')
say('Every set of death counts is ordered gun / rock / wreck / live hull. Gun counts include friendly fire. In the paired sky B is the four original guards. E is the extra crew. In the double control E is also Bastion. A war requires damage between different hostile crews. The double control has allies.')
say('')
for title,names in [('Pylon at 240 health, first conclusive prefix 448101–126',['primary','side','double','wait']),('Length sweep 448201–248',['length_typical','length_best10'])]:
    say('## '+title);say('')
    rows=[]
    for file in names:
        for k,r in read(file).items():
            assert n(r,'pGunDead')+n(r,'pRockDead')==n(r,'dead')
            for q in ('b','e'):assert n(r,q+'GunDead')+n(r,q+'RockDead')==n(r,q+'lost')
            rows.append([file+' '+k,len(r['out']),n(r,'out'),n(r,'personal'),n(r,'late'),mean(r,'damage'),
                *rate(r),n(r,'war'),n(r,'warBefore'),*[cause(r,q)for q in ('p','b','e')]])
    table(['Arm','Starts','Out','Personal','Late included','Damage','H/min','Pylon H/min','Ship H/min','K/min','War','Before fall','Pilot deaths','B deaths','E deaths'],rows)
say('## Arrival and fire')
say('')
say('Times are medians in seconds. The columns for reaching firing range, firing at the pilot and first damage are elapsed since a recognized powered change. Each time is followed by its count of observed events. Never-fired and never-hit flights do not enter those conditional medians. Work is cumulative time behind the center before the pylon fell or the pilot died. Rear includes the exit. Escape is time after destruction among pilots who got out.')
say('')
rows=[]
def stamp(r,a,b):
    n,m=diff(r,a,b)
    return f'{m:.2f} ({n})' if n else '—'
for name in ['primary','length_typical','length_best10']:
    for k,r in read(name).items():
        if not ('burn' in k or 'rear' in k):continue
        rows.append([name+' '+k,len(r['t']),med(r['atRear']),med(r['engaged']),med(r['behind']),stamp(r,'exit','done'),
          med(r['firstBurn']),int(np.isfinite(r['firstBurn']).sum()),
          *[stamp(r,q,'firstBurn') for q in ('firstRangeAfterBurn','firstRoundAfterBurn','firstHitAfterBurn')],
          int((r['firstVeilHit']>=r['done']).sum()),n(r,'heard'),n(r,'shots')])
table(['Pilot','N','Cross','Work','Rear','Escape','Burn','Noticed','To range','To shot','To hit','First hit after fall','Shots seen','Shots fired'],rows)
say('## Fatal shots and time behind')
say('')
say('A guard is behind when its center passes y = −4.5. Occupancy below is the share of rear work time with at least one such guard. Guard time in the lead’s separate cause test uses a different denominator. Each row was reproduced before reading the individual weapon records.')
say('')
rows=[]
for hand,name in [('typical','trace18'),('best10','trace4')]:
    d=read(name);raw=read('length_'+hand)
    events=[json.loads(l) for l in Path(name+'.jsonl').read_text().splitlines()]
    for k,v in d.items():
        np.testing.assert_array_equal(v['seed'],raw[k]['seed'])
        final=[(e,q) for e in events if e['variant']==k for q in e['bullets'] if q['fatal']]
        assert len(final)==n(raw[k],'pGunDead')
        assert sum(n(v,j)for j in ['bDirected','bUnintended','vDirected','vUnintended'])==n(raw[k],'pGunHits')
        B=[(e,q)for e,q in final if q['who']=='b'];V=[(e,q)for e,q in final if q['who']=='v']
        rows.append([hand+' '+k,len(B),sum(q['aimID']==0 for _,q in B),sum(q['past'] for _,q in B),
          sum(any(p['who']=='v' and p['impact']<q['time'] for p in e['bullets'])for e,q in B),
          sum(q['extraOnly']for _,q in B),len(V),sum(q['aimID']==0 for _,q in V),
          n(v,'bDirected'),n(v,'bUnintended'),round(100*v['hasRear'].sum()/v['rearTime'].sum(),1)])
table(['Arm','B fatal','Aimed at pilot','From rear','V hit first','V alone enabled','V fatal','Aimed at pilot','B direct hits','B stray hits','Rear occupied %'],rows)
say('## Current game and hypothetical longer tasks')
say('')
say('Map-level contrasts use 10,000 paired resamples of the 48 starts. Both hands are kept together in a resample. The rate difference below is the percentage-point cost of adding Veil. The 480 and 720 pylon values are experimental only.')
say('')
g=[read('length_'+s)for s in ['typical','best10']]
rows=[]
for hp in (240,480,720):
    b=[d['base_'+str(hp)]for d in g]
    a=[d['rear_'+str(hp)]for d in g]
    t=lambda group:sum(n(r,'late')for r in group)
    rows.append([hp,t(b),t(a),ci(50*sum(u['late']-v['late']for u,v in zip(b,a))),
                 *[ci(100*(u['late']-v['late']))for u,v in zip(b,a)]])
table(['Health','Solo out /96','Pair out /96','Cost pooled','18° cost','4° cost'],rows)
say('The following descriptive clock uses the longest fight. It starts at each pilot’s first crossing behind the center and records a death by the listed second. People who have already escaped stay in the denominator. A map’s two pilots are correlated.')
say('')
rows=[]
for sec in (4,6,8,9,10,12,15,18):
    def deaths(v):return v['dead']*(v['t']-v['atRear']<=sec+1e-7)
    base=[deaths(d['base_720'])for d in g];both=[deaths(d['rear_720'])for d in g]
    rows.append([sec,int(sum(map(np.sum,base))),int(sum(map(np.sum,both))),ci(50*sum(x-y for x,y in zip(both,base)))])
table(['Seconds','Bastion deaths of pilots','Both crews, pilot deaths','Additional percentage points'],rows)
Path('measurements.md').write_text('\n'.join(out)+'\n',encoding='utf8')
