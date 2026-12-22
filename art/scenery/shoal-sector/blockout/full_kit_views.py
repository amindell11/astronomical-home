"""Overhead EEVEE clay reviews at a fixed camera height, including the +Y hangar view."""
from pathlib import Path
import sys,json,shutil,subprocess
import bpy
from mathutils import Vector
from world_compare import ASSETS,load_asset,setup,expose
ROOT=Path(__file__).resolve().parent
OUT=ROOT/'renders/full-kit'
CACHE=ROOT/'.full-kit-tiles'
# Close views centre on the work, in source coordinates.
CLOSE={1:(-12.62,1.37),2:(-7.12,0),3:(-.45,0),4:(-1.10,-.9),5:(.0,.2),6:(-.2,-.4),
       8:(-.55,1.46),9:(-1.42,.42),10:(-.15,-.15),11:(.47,.04),12:(.20,0),
       18:(-5.55,4.03),19:(-3.55,-1.05),20:(-4.68,-.15),24:(-.33,.04),25:(.38,0),26:(-2.0,0)}
GAME={1:(-2,.8),8:(-.5,0)}


def photograph(path,axis,scale,key,modes,focus,game_focus):
    scene,lo,hi=load_asset(path,grey_glass=True)
    size=hi-lo;center=(hi+lo)*.5;v=1 if axis=='XY' else 2
    fit=max(size.x*.75,size[v])*scale*1.15
    cam=setup(scene,axis,(1440,1080))
    for mode,h,res,dest in modes(fit):
        p=center.copy()
        if mode in ['game','close']:
            xy=game_focus if mode=='game' else focus
            if xy:p.x,p[v]=xy
        if axis=='XY':p.z=hi.z+100
        else:p.y=hi.y+100
        expose(scene,cam,dest,p,h,scale,res)
    return fit


def references():
    for key,title,path,scale,axis in ASSETS[:2]:
        dest=CACHE/f'{key}-game.png'
        if dest.exists():continue
        sc,lo,hi=load_asset(path,grey_glass=True);cam=setup(sc,axis,(1440,1080))
        p=(lo+hi)/2;size=hi-lo
        if key=='warship':
            p.x-=size.x*.15;p.y+=size.y*.05;p.z=hi.z+100
        else:p.z+=size.z*.125;p.y=hi.y+100
        expose(sc,cam,dest,p,30,scale,(1440,1080))


def render_group(group):
    OUT.mkdir(exist_ok=True,parents=True);(OUT/'close').mkdir(exist_ok=True)
    CACHE.mkdir(exist_ok=True);references()
    rows=json.loads((ROOT/'manifest.json').read_text())
    for r in rows:
        i=r['id']
        if group=='lantern' and i!=1:continue
        if group!='lantern' and (group!=r['group'] or (i==1 and (CACHE/'01-game.png').exists())):continue
        stem=Path(r['file']).stem
        large=max(r['dimensions'].values())>8.0001
        def modes(fit):
            return [('fit',fit,(1440,1080) if i==1 else (960,720),CACHE/f'{i:02d}-fit.png'),
                    ('game',30,(1440,1080),CACHE/f'{i:02d}-game.png'),
                    ('close' if large else 'fit',9 if large else fit,(1440,1080),OUT/'close'/f'{stem}.png')]
        photograph(ROOT/r['file'],'XY',1,stem,modes,CLOSE.get(i),GAME.get(i))
        if i==1:
            shutil.copyfile(CACHE/'01-fit.png',OUT/'01-whole.png')
            shutil.copyfile(CACHE/'01-game.png',OUT/'01-game.png')
    if group!='lantern':sheet(group)


def sheet(group):
    subprocess.run([shutil.which('python'),str(ROOT/'full_kit_sheets.py'),group],check=True)


def render_index():
    CACHE.mkdir(exist_ok=True);references()
    rows=json.loads((ROOT/'manifest.json').read_text())
    for r in rows:
        i=r['id'];dest=CACHE/f'{i:02d}-game.png'
        if dest.exists():continue
        def mode(fit):return [('game',30,(1440,1080),dest)]
        photograph(ROOT/r['file'],'XY',1,str(i),mode,None,GAME.get(i))
    sheet('all')
    expected={f"{r['id']:02d}-{mode}.png" for r in rows for mode in ['fit','game']} | {'hangar-game.png','warship-game.png'}
    if CACHE.is_symlink() or CACHE.resolve().parent!=ROOT.resolve():raise ValueError(CACHE)
    for name in expected:
        tile=CACHE/name
        if tile.is_file() and not tile.is_symlink():tile.unlink()
    if not any(CACHE.iterdir()):CACHE.rmdir()
