from frozen import *
def split(r):
    win=r['success']>0
    return [int(sum(win&(r['tries']==j))) for j in range(4)]
def rows(path):
    a=data(path)
    print('condition          n    0    1    2    3   win alive past45  wrong tries   stop  bump  turned on first')
    for v,r in a.items():
        n=len(r['success'])
        print(f'{v:17} {n:3} '+' '.join(f'{j:4}' for j in split(r))+' '+' '.join(f'{r[k].mean():5.2f}' for k in ['success','alive','reached','wrong','tries','stop','firstTurn'])+f'   {np.mean((r["tries"]==1)&(r["success"]>0)):.2f}')
def precise(path):
    a=data(path)
    for v,r in a.items():
        x=r['success'];w=x>0
        print(v,'P',interval(pair(x)),'alive',int(r['alive'].sum()),'first/second/third',split(r),
              'attempt distribution',np.bincount(r['tries'].astype(int)).tolist(),
              'median elapsed winning',np.median(r['stop'][w]).round(2),'avg successful tries',np.mean(r['tries'][w]).round(2))
    for x,y in [('seek','once'),('seek','direct'),('lethal','onceLive'),('shape','direct'),('shapeOnce','headOnce'),('shapeAim','seek'),('seek','sharp'),('shapeLive','lethal')]:
        if x in a and y in a:print(x,y,interval(pair(a[x]['success']-a[y]['success'])))
if __name__=='__main__':
    rows(sys.argv[1])
    if len(sys.argv)>2:precise(sys.argv[1])

