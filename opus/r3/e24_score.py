"""python e24_score.py <glob>"""
import json, sys, glob, random, collections
R = random.Random(24); D = {}
for f in glob.glob(sys.argv[1]):
    for l in open(f): r = json.loads(l); D[r['world'], r['how'], r['seed']] = r
A = sorted({k[:2] for k in D}); S = [s for s in sorted({k[2] for k in D}) if all((*a, s) in D for a in A)]; print(len(S), 'maps', S[0], 'to', S[-1])
m = lambda w, h, k, I=S: sum(D[w, h, s][k] for s in I) / len(I)
for w, h in A: print(f"{w:6}{h:8} you alive {100*m(w,h,'alive'):4.0f}%   Shoal dead {m(w,h,'shoalDead'):.2f} of 3   Veil dead {m(w,h,'veilDead'):.2f}   you hit by Veil {m(w,h,'hitByVeil'):4.0f}, by Shoal {m(w,h,'hitByShoal'):4.0f}")
def ci(f): v = sorted(f([R.choice(S) for _ in S]) for _ in range(4000)); return f'{f(S):+.2f} [{v[100]:+.2f}, {v[3899]:+.2f}]'
for h in ('through', 'cold', 'round'): print(f"{h:8} Shoal dead, veil minus deaf {ci(lambda I: m('veil',h,'shoalDead',I)-m('deaf',h,'shoalDead',I))}   alive, veil minus none {ci(lambda I: m('veil',h,'alive',I)-m('none',h,'alive',I))}   alive, veil minus deaf {ci(lambda I: m('veil',h,'alive',I)-m('deaf',h,'alive',I))}")
