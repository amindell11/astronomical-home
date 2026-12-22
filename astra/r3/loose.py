from frozen import *
def report():
    a=data('opposed')
    for k,v in a.items():
        print(k,'fast, still, total turns, power and brake kills, kpm',
              *(round(x.mean(),2) for x in [v['fast'],v['slow'],v['swept']/(2*np.pi),v['powerKills'],v['quietKills'],v['kills']*60/v['t']]))
    for key in ['fast','slow','swept','damage','kills']:
        A=a['shootQuiet'][key]-a['shootPower'][key]
        B=a['samePowerQ'][key]-a['samePowerP'][key]
        C=a['sameQuietQ'][key]-a['sameQuietP'][key]
        print(key,'shoot quiet less shoot power',interval(A), 'drive-only',interval(B),'brake-only',interval(C))
    b=data('cargo')
    for k,v in b.items():
        print(k,'angular time',interval(pair(signed(v,'ccw')-signed(v,'cw'))),
              'direction',int(sum(signed(v,'atV')>0)),'mark',interval(pair(signed(v,'sixty'))),
              'freight at 2s',interval(pair(signed(v,'y2'))),'3s',interval(pair(signed(v,'y3'))),
              'moved spawn',int(sum(v['startX']>17.1)))
    print('rate sign',interval(pair((signed(b['power'],'atV')>0)*1.-(signed(b['signed'],'atV')>0))))
    print('freight',interval(pair(signed(b['power'],'y3')-signed(b['signed'],'y3'))))
    for k,l in [('quiet','loose'),('stop','free')]:
        print(k,l,interval(pair(signed(b[k],'sixty')-signed(b[l],'sixty'))))
if __name__=='__main__':report()

