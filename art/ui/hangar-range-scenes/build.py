"""Bakes index.html from shell.html + scenes.js, inlining the console's two fonts. Output goes to out/, which git ignores."""
import base64, pathlib
here = pathlib.Path(__file__).parent
fonts = here.parents[2] / 'src/Asteroids3D/Assets/Visuals/Ui/Fonts'
src = (here / 'shell.html').read_text(encoding='utf-8').replace('@@SCRIPT@@', (here / 'scenes.js').read_text(encoding='utf-8'))
for tag, f in (('@@RAJ@@', 'Rajdhani-Medium.ttf'), ('@@ORB@@', 'Orbitron-Medium.ttf')):
    src = src.replace(tag, base64.b64encode((fonts / f).read_bytes()).decode())
out = here / 'out'; out.mkdir(exist_ok=True)
(out / 'index.html').write_text(src, encoding='utf-8', newline='\n')
print('built', out / 'index.html', len(src), 'bytes')
