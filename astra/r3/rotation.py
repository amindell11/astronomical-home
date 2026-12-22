from frozen import *
def rotation(path):
    a=data(path)
    print('condition         speed  angle  turns   sign  endsgn  y60    revs  rot30 rot08   rim   pkill  qkill   kpm')
    for k,r in a.items():
        ang=r['a']+np.pi/4
        fields=[r['swept']/60,ang*r['sign'],r['swept']/(2*np.pi),signed(r,'ccw')-signed(r,'cw'),
                signed(r,'v')>0,signed(r),r['reverse'],r.get('fast',r['v']*0),r.get('slow',r['v']*0),
                r['returned'],r.get('powerKills',r['v']*0),r.get('quietKills',r['v']*0),r['kills']*60/r['t']]
        print(k.ljust(16)+' '.join(f'{np.mean(x):6.2f}' for x in fields))
if __name__=='__main__':
    for path in sys.argv[1:]:rotation(path)

