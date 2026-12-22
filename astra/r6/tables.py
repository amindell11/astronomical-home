import json
from pathlib import Path
from collections import Counter
import numpy as np
from results import read,tally,death,ci

notes=[]
def say(s=''):notes.append(s)
def table(header,rows):
    say('| '+' | '.join(header)+' |')
    say('|'+'|'.join(['---']+['---:']*(len(header)-1))+'|')
    for r in rows:
        assert len(r)==len(header)
        say('| '+' | '.join(map(str,r))+' |')
    say()
def rate(r,v):
    return f"{60*v.sum()/r['t'].sum():.1f}"
def gun_table(name,title,show=None):
    d=read(name)
    say('### '+title)
    say()
    rows=[]
    for k,r in d.items():
        if show and k not in show:continue
        rows.append([k,tally(r,'out'),tally(r,'outLate'),round(r['damage'].mean(),1),
                     rate(r,r['hits']+r['guardHits']),rate(r,r['hits']),rate(r,r['guardKills']),
                     death(r,'p'),death(r,'b'),tally(r,'friendlyDeath')if 'friendlyDeath'in r else '—'])
    table(['Arm','Out at 26 s','Out at 90 s','Damage','All H/min','Target H/min','K/min','Pilot deaths','Guard deaths','Of which friendly'],rows)

say('# Round six measurements')
say()
say('G/R/W/H in every death column means gun, rock, wreck and live hull contact. A friendly gun death is already in the gun total. H/min means hits per simulated minute. K/min counts guard kills credited to the pilot. All rates pool flight time across all attempts, including failures. A 26 s result counts the deadline. Hit rates use the complete trial, up to 90 s where available.')
say()
say('## Single-pylon comparison with the corrections')
say()
say('Every arm below has 48 starts. The setting named typical uses 18° settled wander, best10 uses 4°. Neither label establishes a human percentile on this large stationary target. These trials include friendly fire, full player engines, rock-only sight, game collision damage and all-side heals. The 240-health pylon absorbs guard rounds and cannot take friendly damage.')
say()
gun_table('finalPylon','Original sight prediction on 446201–248')
gun_table('ring18','18° on 447001–048')
gun_table('ring4','4° on 447001–048')
say('The 1.7 s comparison uses the same starts within each pilot profile. Each number after the arm is the difference against ordinary coverage on that map. Intervals use 10,000 paired map resamples. Sector size means the largest gap between adjacent guard centers seen from the pylon, weighted by time with the pilot within 18 units.')
say()
s=read('ring18')|read('ring4');rows=[]
for k,r in s.items():
    b=s[k.rsplit('_',1)[0]+'_base']
    rows.append([k,ci(100*(r['out']-b['out'])),ci(r['damage']-b['damage']),
        round(r['nearGap'].sum()/r['nearN'].sum(),1),
        int((r['behindAtTurn']>0).sum())if 'around'in k else '—',
        int((r['maxRear']>0).sum()),tally(r,'push')-tally(r,'pushRear'),tally(r,'decisions')])
table(['Arm','Exit points','Damage','Sector °','Rear at crossing','Ever rear','Front pushes','Plans'],rows)
say('## Earlier comparisons')
say()
say('The remaining tables predate the friendly-fire and transparent-pylon corrections. They describe their recorded sandbox configurations. Compare the corrected pylon rows above when making a decision about the game.')
say()
gun_table('hatch','Outer hatch on 445801–848')
gun_table('pylon','Provisional pylon on 446201–248')
gun_table('pillarControls','Provisional sight and contact controls on 446201–248')
say('### Shared skies on 445001–048')
say()
say('All meetings count damage between distinct armed crews. The gun column requires an actual shot hit between Shoal and Veil. All 48 runs in a row last 180 seconds. Weapon counts include rail discharges.')
say()
rows=[]
for name in ['oldSky','allSky','legacyGameSky','gameSky']:
    for k,r in read(name).items():
        rows.append([name+' '+k,*[tally(r,q) for q in ['hit','sv','svGun','bs','bv','late','vShots']],*[death(r,q)for q in 'bsv']])
table(['Arm','Any','S–V','S–V gun','B–S','B–V','Hit after 90 s','Veil shots','B deaths','S deaths','V deaths'],rows)
say('### Four guards facing four Shoal')
say()
say('All launches occurred without a player. The first two blocks use 445101–148. Lifetime uses 445301–348. Transfer uses 445601–648. Every row covers 48 maps and 60 seconds. Living shade is the additional whole-deck seconds supplied by live guards. The screen measure is the integrated weighted hostile gun rays intercepted by the guards, which also depends on enemy aim.')
say()
rows=[]
for name in ['wallOld','wallGame','lifetime','transfer']:
    for k,r in read(name).items():
        rows.append([name+' '+k,*[f"{r[q].mean():.2f}" for q in ['cover','added','screened','lifetime','post','killOnSameSpot']],
            tally(r,'recognizes'),tally(r,'inRay'),tally(r,'atPostGun'),death(r,'b'),death(r,'s')])
table(['Arm','Shade','Living shade','Screen','Ship s','Near s','Repeat deaths','Killer known','Gun scored','Shot at post','B deaths','S deaths'],rows)
say('### Pilot points without firing on 445501–548')
say()
say('Zero pilot hits and kills per minute. First and second refer to the order of the two ends. Both hatches on the aimed end must be uncovered for half a second. Return requires one guard to reclaim its former sample after a full gap. The projectile check is a possible individual muzzle shot during that gap. A dash marks an untested comparison.')
say()
rows=[];b=read('beam')
for k,r in read('pointer').items():
    rows.append([k,*[tally(r,j)for j in ['openFirst','openSecond','openOne','openBoth','clearReturn','bothClear']],
      *[tally(b[k],j)if k in b else '—' for j in ['cleanHole','passedBoth']],round(r['hpLost'].mean(),1),death(r,'p'),death(r,'b')])
table(['Arm','First','Second','Either','Both','Return','Both back','Shot','Shot at both','Damage','Pilot deaths','Guard deaths'],rows)
say('### Independent launcher on 445901–948')
say()
say('Shots and kills by the pilot were zero. The launcher threw the light hull on a diagonal except in heavy rows. All 48 attempts count. Clean requires an unchanged free trajectory until the whole hull clears the deck, within 1.2 units at crossing, while the pilot lives.')
say()
rows=[]
for name in ['relaySoft','relayRock']:
    for k,r in read(name).items():
        rows.append([name+' '+k,tally(r,'pass'),tally(r,'timed'),round(r['hurt'].mean(),1),death(r,'p'),death(r,'b')])
table(['Arm','Clean','Through with contact allowed','Damage','Pilot deaths','Guard deaths'],rows)
say('### Inside the wall on 446101–148')
say()
say('The pilot never fires. All hit and kill rates are zero. The two-second pause starts behind the line, except atRest which starts at the deck. The coasting controls cut thrust immediately after the first crossing. Removed guards are excluded from death counts.')
say()
rows=[]
for name in ['returnLeg','braking','atRest']:
    for k,r in read(name).items():
        rows.append([name+' '+k,*[tally(r,q) for q in ['inside','outside','closed','blockedAtTurn','diedIn','diedHold','diedOut']],
            death(r,'p'),death(r,'b')])
table(['Arm','In','Out','Reclosed','Guard at turn','Lost in','Lost holding','Lost out','Pilot deaths','Guard deaths'],rows)
say('### Matching earlier Trawl flights')
say()
say('Exactly 64 maps per row. Stay uses 438301–364. Hit uses 438501–564. Old denotes the original bump law. Game denotes soft wrecks and rock denotes a damaging wreck. Hit counts by cause refer to the pilot receiving damage. Target hits cause no ship damage in this earlier experiment.')
say()
rows=[]
for k,r in read('contacts').items():
    rows.append([k,tally(r,'out'),round(r['damage'].mean(),1),rate({'t':r['time']},r['hits']),rate({'t':r['time']},r['pilotKills']),
       '/'.join(str(tally(r,'p'+c+'Hits')) for c in ['Gun','Rock','Wreck','Hull']),death(r,'p'),death(r,'b')])
table(['Arm','Out','Damage','H/min','K/min','Pilot hits G/R/W/H','Pilot deaths','Guard deaths'],rows)
Path('measurements.md').write_text('\n'.join(notes)+'\n',encoding='utf8')
