"""python e21_score.py <glob> : differences in the share who get out alive, bootstrapped over maps"""
import json, sys, glob, random
R = random.Random(21); D = {}
for f in glob.glob(sys.argv[1]):
    for l in open(f): r = json.loads(l); D[r['world'], r['pilot'], r['seed']] = r
S = sorted({k[2] for k in D}); A = sorted({k[:2] for k in D}); S = [s for s in S if all((*a, s) in D for a in A)]; print(len(S), 'maps', S[0], 'to', S[-1])
def ok(w, p, I): return 100 * sum(D[w, p, s]['ok'] for s in I) / len(I)
def ci(f): v = sorted(f([R.choice(S) for _ in S]) for _ in range(4000)); return f'{f(S):+4.0f} points [{v[100]:+.0f}, {v[3899]:+.0f}]'
def d(a, b): return lambda I: ok(*a, I) - ok(*b, I)
print('1a cold over twitch, veil          ', ci(d(('veil', 'cold'), ('veil', 'twitch')))); print('1b the same, minus today           ', ci(lambda I: d(('veil', 'cold'), ('veil', 'twitch'))(I) - d(('today', 'cold'), ('today', 'twitch'))(I)))
print('2  cold over misread, veil         ', ci(d(('veil', 'cold'), ('veil', 'misread')))); print('3  lure noticed over not noticed   ', ci(d(('veil', 'lure'), ('veil-flare', 'lure')))); print('   lure over cold, veil            ', ci(d(('veil', 'lure'), ('veil', 'cold')))); print('   loud with lure over loud, veil  ', ci(d(('veil', 'loudlure'), ('veil', 'loud'))))
print('4a loud over lure, today           ', ci(d(('today', 'loud'), ('today', 'lure')))); print('4b lure over loud, veil            ', ci(d(('veil', 'lure'), ('veil', 'loud')))); print('4c lure over armed, veil           ', ci(d(('veil', 'lure'), ('veil', 'armed')))); print('4d armed over lure, today          ', ci(d(('today', 'armed'), ('today', 'lure')))); print('5  lands at worst over lands on you', ci(d(('veil', 'lure'), ('veil-you', 'lure'))))
