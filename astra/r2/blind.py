import json,collections
def score(name,sheet,guess):
    rows=json.load(open(sheet+'.json'))
    key=''.join(r['crew'][0].upper() for r in rows)
    assert len(key)==len(guess)==12
    print(name,sheet,guess,key,sum(a==b for a,b in zip(key,guess)),dict(collections.Counter(zip(key,guess))))
for sheet,guess in zip(['prize','ships','prize_live','ships_live'],['BSBVBBSVVSSV','VVVSVBBBSSBS','SVVSSBBSVBBV','VBSSVBBSSVBV']):
    score('lead',sheet,guess)
for sheet,guess in zip(['prize','ships','prize_live','ships_live'],['VSVBVVSB BSSB','VBBSVBVVSSBS','SBBSSVVSBVVB','BVSSBBVSSBVV']):
    score('astra',sheet,guess.replace(' ',''))

