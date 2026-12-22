"""Round 3's pilots on the lead's table under the game's rules (r4/table). And the hands against the other crews (e30_game)."""
import json, glob, random
R = random.Random(39); D = {}
for f in glob.glob('table/game_*.jsonl'):
    for r in map(json.loads, open(f)): D[r['kind'], r['p'], r['seed']] = r
S = sorted({k[2] for k in D}); print(len(S), 'maps', S[0], 'to', S[-1])
def boot(g, S): v = sorted(g([R.choice(S) for _ in S]) for _ in range(4000)); return f"{g(S):+.0f} [{v[100]:+.0f}, {v[3899]:+.0f}]"
for k in ('new', 'today'):
    for p in ('burn', 'coast', 'missile'): A = [D[k, p, s] for s in S]; print(f"  Veil {k:6s}{p:8s} out {100*sum(r['ok'] for r in A)/len(A):3.0f}%  dead {100*sum(r['dead'] for r in A)/len(A):3.0f}%  hull lost {sum(r['taken'] for r in A)/len(A):.0f}")
for a, b in ((('new', 'missile'), ('new', 'burn')), (('new', 'coast'), ('new', 'burn')), (('new', 'burn'), ('today', 'burn')), (('new', 'coast'), ('today', 'coast'))): print('  ', *a, 'minus', *b, boot(lambda I: 100 * sum(D[(*a, s)]['ok'] - D[(*b, s)]['ok'] for s in I) / len(I), S))
D = {}
for f in glob.glob('e30_game_*.jsonl'):
    for r in map(json.loads, open(f)): D[r['f'] + ' ' + r['kind'], r['probe'], r['seed']] = r
for f in ('veil today', 'bastion new', 'shoal new'):
    S = sorted({k[2] for k in D if k[0] == f and all((f, p, k[2]) in D for p in ('best10+', 'typical+', 'quiet5'))}); print(f, len(S), 'maps')
    if not S: continue
    for p in ('best10+', 'typical+', 'quiet5'): A = [D[f, p, s] for s in S]; T = sum(r['t'] for r in A); print(f"  {p:8s} out {100*sum(r['ok'] for r in A)/len(A):3.0f}%  died to guns {sum(r['how']=='gun' for r in A)}, rocks {sum(r['how']=='rock' for r in A)}, out of time {sum(not r['ok'] and not r['dead'] for r in A)}  kills/min {60*sum(r['theirs']['you'] for r in A)/T:.1f}  hits/min {60*sum(r['hits'] for r in A)/T:.0f}  rocks took {sum(r['rocks'] for r in A)/len(A):.0f}")
    for p in ('best10+', 'typical+'): print('  ', p, 'minus quiet5', boot(lambda I: 100 * sum(D[f, p, s]['ok'] - D[f, 'quiet5', s]['ok'] for s in I) / len(I), S))
