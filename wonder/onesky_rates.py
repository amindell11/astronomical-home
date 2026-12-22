import json

for tag in ['sky1', 'sky2', 'sky3', 'sky1_s55', 'sky1_s35']:
    d = json.load(open(f'onesky/{tag}.json'))
    s = d['samples']
    close = sum(1 for x in s if any(v is not None and v < 70 for v in x['pairMin'].values()))
    crew_ev = [e for e in d['events'] if e['bySide'] != 2 and e['idSide'] != 2]
    ev_secs = len({int(e['t']) for e in crew_ev})
    print(tag, 'spread', d['spread'], 'sampleSecs', len(s), 'secs any pair<70:', close,
          'crewEvSecs', ev_secs, 'crewEv', len(crew_ev), 'shots', d['shotsBy'], 'losses', d['losses'])
