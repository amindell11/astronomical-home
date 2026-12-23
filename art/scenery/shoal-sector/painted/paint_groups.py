"""Atlas groups share the mesh, UV, paint and verification pipeline."""
from dataclasses import dataclass

@dataclass(frozen=True)
class PaintGroup:
    name:str
    ids:tuple
    rock_density:int=14

    @property
    def prefix(self):return 'Shoal_'+self.name

    @property
    def display_name(self):return 'Small Craft' if self.name=='SmallCraft' else self.name

    @property
    def material(self):return 'Shoal '+self.display_name+' Paint'

    @property
    def folder(self):return self.display_name.lower().replace(' ','-')


GROUPS={g.name.lower():g for g in (
    PaintGroup('Homestead',(1,14,18,31),15),
    PaintGroup('Homes',tuple(range(2,8))),
    PaintGroup('Mining',tuple(range(8,13))),
    PaintGroup('SmallCraft',(13,15,16,26,27,28,29,30)),
    PaintGroup('Wrecks',tuple(range(19,26))),
)}


def from_args(args):
    name=args[args.index('--group')+1].lower() if '--group' in args else 'homestead'
    return GROUPS[name]


def retouch_chart(c):
    tag=c['obj'].split('.')[0]
    if c['id']==2:
        return c['mat'] not in ('Glass','Roof glass') and tag in (
            'Housing over forepeak','Double-skinned hold side','Clipped hold shoulder','Platform cut from hatch covers',
            'Recovered hold floor','Recessed games floor insert','Inset deck corner','Communal bench','Shipboard galley',
            'Drive room weather cover','Stage step')
    if c['id']==6:
        return c['axis']==2 and c['positive'] and ((tag=='Glazed growing tunnel' and c['mat']=='Roof glass')
            or tag in ('Racked planting tray','Crop channel'))
    return c['id']==7 and tag in ('Replaceable collar shoe','Freight collar','Cargo sling mesh','Sling perimeter binding')


def hall_correction(c):
    return c['id']==2 and (c['obj'].split('.')[0]=='Clipped hold shoulder' or
        (c['obj']=='Recovered hold floor.004' and c['axis']==2 and c['positive'] and c['mat']=='Hull'))
