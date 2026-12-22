"""Exact replica of lead/tell_apart.py ridge classifier applied to neon/tell_qd_*.json."""
import json, os, sys, numpy as np

DIR = os.path.dirname(os.path.abspath(__file__))
in_file = sys.argv[1] if len(sys.argv) > 1 else 'tell_qd_all.json'
out_file = sys.argv[2] if len(sys.argv) > 2 else 'tell_qd_score.json'
d = json.load(open(os.path.join(DIR, in_file), 'r', encoding='utf-8'))
K = d.get('kinds') or ['qd_a', 'qd_b', 'qd_c']
R = d['rows']
X = np.sqrt(np.array([r['f'] for r in R]))
y = np.array([K.index(r['kind']) for r in R])
g = np.array([r['seed'] for r in R])
b = np.array([r['bot'] for r in R])

def ridge(Xtr, ytr, Z, l=3.0):
    m, s = Xtr.mean(0), Xtr.std(0) + 0.02
    Xtr = (Xtr - m) / s
    Z = (Z - m) / s
    Y = np.eye(3)[ytr] - 1 / 3
    W = np.linalg.solve(Xtr.T @ Xtr + l * len(Xtr) * np.eye(Xtr.shape[1]) * 0.1, Xtr.T @ Y)
    return (Z @ W).argmax(1)

p = np.zeros(len(y), int)
q = np.zeros(len(y), int)
for f in range(7):
    t = (g % 7) == f
    p[t] = ridge(X[~t], y[~t], X[t])
for u in set(b):
    t = b == u
    q[t] = ridge(X[~t], y[~t], X[t])

rng = np.random.default_rng(0)
null = []
for _ in range(30):
    z = rng.permutation(y)
    a = np.zeros(len(y), int)
    for f in range(7):
        t = (g % 7) == f
        a[t] = ridge(X[~t], z[~t], X[t])
    null.append((a == z).mean())

conf_maps = [[int(((y == i) & (p == j)).sum()) for j in range(3)] for i in range(3)]
conf_style = [[int(((y == i) & (q == j)).sum()) for j in range(3)] for i in range(3)]
res = {
    'kinds': K,
    'trio': d.get('trio'),
    'new_maps_acc': round(float((p == y).mean()), 4),
    'new_player_style_acc': round(float((q == y).mean()), 4),
    'guessing_mean': round(float(np.mean(null)), 4),
    'guessing_std': round(float(np.std(null)), 4),
    'confusion_maps': conf_maps,
    'confusion_style': conf_style,
}
print(f"{in_file} ({','.join(K)})  right faction, new maps {100*res['new_maps_acc']:.1f}%  new player style {100*res['new_player_style_acc']:.1f}%  (guessing {100*res['guessing_mean']:.0f}% +- {100*res['guessing_std']:.0f}%)")
print(f"  confusion (maps):  {conf_maps}")
print(f"  confusion (style): {conf_style}")
with open(os.path.join(DIR, out_file), 'w', encoding='utf-8') as f:
    json.dump(res, f, indent=2)
