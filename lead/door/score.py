import json,glob,random
R={(r['hands'],r['arm'],r['seed']):r for f in glob.glob('door_score_*.jsonl') for r in map(json.loads,open(f))}
seeds=sorted({k[2] for k in R});H=('typical','best10');random.seed(3);print(len(R),len(seeds))
for w in('alone','both'):
    T={p:sum(R[(h,f'{w} {p}',s)]['late'] for h in H for s in seeds) for p in('stay','bites8','bites15')};print(w,T)
    for p in('bites8','bites15'):
        d=[sum(R[(h,f'{w} {p}',s)]['late']-R[(h,f'{w} stay',s)]['late'] for h in H) for s in seeds]
        bs=sorted(sum(random.choices(d,k=len(d)))/(2*len(d))*96 for _ in range(10000));print('  ',p,'minus stay, of 96:',sum(d),f'[{bs[250]:.0f}, {bs[9749]:.0f}]')
