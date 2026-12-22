import json, sys, numpy as np
K=['shoal','bastion','veil']
def load(s): 
    R=[r for k in K for r in json.load(open(f'out/tell_{s}_{k}.json'))]; return np.sqrt(np.array([r['f'] for r in R])), np.array([K.index(r['kind']) for r in R]), np.array([r['seed'] for r in R]), np.array([r['bot'] for r in R])
def ridge(X,y,Z,l=3.0):
    m,s=X.mean(0),X.std(0)+.02; X=(X-m)/s; Z=(Z-m)/s; Y=np.eye(3)[y]-1/3; W=np.linalg.solve(X.T@X+l*len(X)*np.eye(X.shape[1])*.1,X.T@Y); return (Z@W).argmax(1)
for s in sys.argv[1:] or ['today','moments']:
    X,y,g,b=load(s); p=np.zeros(len(y),int); q=np.zeros(len(y),int)
    for f in range(7): t=(g%7)==f; p[t]=ridge(X[~t],y[~t],X[t])            # unseen maps
    for u in set(b): t=b==u; q[t]=ridge(X[~t],y[~t],X[t])                   # unseen player style
    r=np.random.default_rng(0); null=[]
    for _ in range(30):
        z=r.permutation(y); a=np.zeros(len(y),int)
        for f in range(7): t=(g%7)==f; a[t]=ridge(X[~t],z[~t],X[t])
        null.append((a==z).mean())
    print(f'{s:8} right faction, new maps {100*(p==y).mean():.0f}%  new player style {100*(q==y).mean():.0f}%  (guessing {100*np.mean(null):.0f}% +- {100*np.std(null):.0f})  confusion {[[int(((y==i)&(p==j)).sum()) for j in range(3)] for i in range(3)]}')
