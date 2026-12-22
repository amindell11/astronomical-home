"""python sheet.py <seed> <faction> <shuffle>: two unlabelled rows, the new crew and today's, 4 moments round letting go."""
import sys,json,random
src=open('film.py',encoding='utf-8').read().split("A=[next(")[0];exec(src.replace("seed,fac,out=sys.argv[1:4]","seed,fac,mix=sys.argv[1:4]"))
A=[next(f['a'] for f in v['frames'] if f['a']) for v,_ in V];order=[0,1];random.Random(int(mix)).shuffle(order);T=[-3,0,3.5,7];w,h=640,360;G=10
o=Image.new('RGB',(w*4+G*3,h*2+44),'#3a4456')
for r,i in enumerate(order):
    v=V[i][0];fr=v['frames']
    for c,t in enumerate(T):
        tt=min(A[i]+t,fr[-1]['t']-.2);f=at(fr,tt);f['hit']=-99;f['c']=wide(v,min(tt,fr[-1]['t']-1));im,_=panel(f,v['rocks']);o.paste(im.resize((w,h),Image.LANCZOS),(c*(w+G),r*(h+44)))
o.save(f'../../../eyes/sheet_{ {"bastion":"six","shoal":"seven"}[fac]}.png');json.dump({'top':V[order[0]][1],'bottom':V[order[1]][1],'map':seed,'thief lived after let-go':[v['frames'][-1]['t']-a for (v,_),a in zip(V,A)]},open(f'key_{fac}.json','w'))
