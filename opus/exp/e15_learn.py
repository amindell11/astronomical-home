"""E15b. The fairness claim, without a person. Two learners fed by e15_bank rows.
STEER: a learner that only knows 'did it land where I was told to make it land'. Six moves, Beta(1,1) Thompson sampling, no idea of the rule. KILL RULE: success over squads 11-20 must beat squads 1-5 and the 'dice' learner. Under dice it should stay flat.
WATCH: an observer who sees where squads come down (15 u of eyeball error) and weighs five theories: where I am now, where I was at the last kill, at the captain's death, when somebody last got away, or no pattern. How many landings until it is 90% sure, and is it right?
DAMAGE: the same six moves, rewarded only by less damage. Tells us whether a person could learn it from being hurt less.
usage: python e15_learn.py <seed>"""
import json, sys, glob, math, random, collections
R = random.Random(int(sys.argv[1]) if len(sys.argv) > 1 else 1); rows = [json.loads(l) for f in sorted(glob.glob('e15_bank_*.jsonl')) for l in open(f)]
G = collections.defaultdict(list)
for r in rows: G[r['faction'], r['rule']].append(r)
MOVES = ['towards', 'half towards', 'sideways', 'half away', 'away', 'stay']; RUNS, K = 4000, 20
print('chance of a random landing hitting the named direction: 25%\n')
for (f, rule), B in sorted(G.items()):
    by = {m: [r for r in B if r['move'] == m] for m in MOVES}
    print(f'{f} / {rule}: {len(B)} landings.  hit rate by move:', '  '.join(f"{m} {100*sum(r['hit'] for r in by[m])/max(1,len(by[m])):.0f}% (n {len(by[m])})" for m in MOVES))
    win = [0]*K; picks = collections.Counter()
    for _ in range(RUNS):
        a = {m: [1, 1] for m in MOVES}; bank = {m: [R.choice(by[m]) for _ in by[m]] for m in MOVES}  # each learner gets its own resample
        for k in range(K):
            m = max(MOVES, key=lambda m: R.betavariate(*a[m])); h = R.choice(bank[m])['hit']; a[m][1-h] += 1; win[k] += h
            if k >= 15: picks[m] += 1
    p = [x/RUNS for x in win]; print(f'   STEER  squads 1-5: {100*sum(p[:5])/5:.0f}%   6-10: {100*sum(p[5:10])/5:.0f}%   11-20: {100*sum(p[10:])/10:.0f}%   favourite by then: {picks.most_common(1)[0][0]}')
    D = {m: [r for r in by[m] if r.get('kills')] for m in MOVES}; dm = {m: sum(r['taken'] for r in D[m])/max(1, sum(r['kills'] for r in D[m])) for m in MOVES}; print('   DAMAGE per kill by move:', '  '.join(f'{m} {dm[m]:.0f}' for m in MOVES))
    TH = ['now', 'lastkill', 'captain', 'escape', 'none']; done = []; right = collections.Counter(); final = collections.Counter(); perr = [[], []]
    S = collections.defaultdict(list)
    for r in B: S[r['seed']].append(r)
    keys = list(S)
    for _ in range(1500):
        lp = {t: 0.0 for t in TH}; seq = [r for s in R.sample(keys, min(4, len(keys))) for r in S[s]][:20]; sure = None
        for i, r in enumerate(seq):
            c = [r['c'][0]+R.gauss(0, 15), r['c'][1]+R.gauss(0, 15)]; pos = {t: r['at'].get(t) or r['at']['start'] for t in TH if t != 'none'}; best = max(lp, key=lp.get)
            if i in (0, 1) or i >= 8: g = pos.get(best, r['at']['now']); perr[0 if i < 2 else 1].append(math.hypot(g[0]-r['c'][0], g[1]-r['c'][1]))
            for t in TH:
                if t == 'none': L = 1/(math.pi*300**2)
                else: d2 = (c[0]-pos[t][0])**2+(c[1]-pos[t][1])**2; L = 0.85*math.exp(-d2/(2*28**2))/(2*math.pi*28**2)+0.15/(math.pi*300**2)
                lp[t] += math.log(L)
            m = max(lp.values()); z = sum(math.exp(v-m) for v in lp.values()); top = max(lp, key=lp.get)
            if sure is None and 1/z > 0.9 and lp[top] == m: sure = i+1; right[top] += 1
        done.append(sure or 99); final[max(lp, key=lp.get)] += 1
    done.sort(); med = lambda a: sorted(a)[len(a)//2]
    print(f'   WATCH  90% sure after {done[len(done)//2]} landings (9 in 10 by {done[int(.9*len(done))]}), first settles on {dict(right.most_common(3))}, ends on {dict(final.most_common(3))}; guess of the next landing off by {med(perr[0]):.0f} u at first, {med(perr[1]):.0f} u later\n')
