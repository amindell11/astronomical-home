"""Export each named sector span from one Blender source with the shared Veil baker."""
import argparse
import importlib.util
import json
import os
import sys
from pathlib import Path

import bpy
import numpy as np


def main():
    folder = Path(__file__).absolute().parent
    root = folder.parents[3]
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baker", type=Path, default=folder.parent / "veil_modular_paint.py")
    parser.add_argument("--packages", type=Path, default=Path.home() / "Miniconda3/Lib/site-packages")
    parser.add_argument("--out-dir", type=Path, default=root / "src/Asteroids3D/Assets/Visuals/Environment/Scenery/Veil/Cables")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    sys.dont_write_bytecode = True
    sys.path.append(str(args.packages))
    if os.name == "nt":
        dll_handle = os.add_dll_directory(str(args.packages.parents[1] / "Library/bin"))
    from PIL import Image, PngImagePlugin
    spec = importlib.util.spec_from_file_location("veil_modular_paint", args.baker)
    paint = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(paint)
    out = args.out_dir
    out.mkdir(parents=True, exist_ok=True)
    source = folder / "source/01-sector-cable-spans.blend"
    bpy.ops.wm.open_mainfile(filepath=str(source), load_ui=False)
    groups = {}
    for ob in bpy.context.scene.objects:
        if ob.type == "MESH" and not ob.hide_render:
            groups.setdefault(ob["span"], []).append(ob)
    names = sorted(groups)
    sources = paint.Sources()
    gathered = [paint.gather(sources, groups[name]) for name in names]
    uvs, maps, proof = paint.bake(gathered, sources)
    counts = {name: (len(objects),sum("Live filament" in ob.name for ob in objects)) for name,objects in groups.items()}
    models = []
    for name, buffers, uv in zip(names, gathered, uvs):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        vertices, faces, _, normals, _, _ = buffers
        used, inverse = np.unique(faces, return_inverse=True)
        cloud = vertices[used]
        lo, hi = cloud.min(axis=0), cloud.max(axis=0)
        center = (lo + hi) * 0.5
        material = bpy.data.materials.new("Veil Cables Paint")
        ob = paint.painted_mesh(name, cloud-center, inverse.reshape(-1,3), uv, normals, material)
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.export_scene.fbx(filepath=str(out / (name + ".fbx")), use_selection=True,
            apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z",
            axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF", add_leaf_bones=False,
            bake_anim=False, path_mode="STRIP", use_mesh_modifiers=False)
        strands, filaments = counts[name]
        models.append(dict(source=source.name, fbx=name+".fbx", triangles=len(faces),
            dimensions_unity_xyz=(hi-lo).round(6).tolist(), position=(center*[1,1,-1]).tolist(),
            world_z=[float(-hi[2]),float(-lo[2])], ribbed_strands=strands-filaments, lime_filaments=filaments))
    atlases = []
    for channel, data in zip(paint.CHANNELS, maps):
        name = "Veil_Cables_" + channel + ".png"
        tags = PngImagePlugin.PngInfo()
        if channel == "Ink":
            tags.add(b"gAMA", (100000).to_bytes(4, "big"))
        else:
            tags.add(b"sRGB", bytes([0]))
        Image.fromarray(data[::-1]).save(out / name, pnginfo=tags)
        atlases.append(name)
    manifest = dict(units="Unity units", axes=dict(x="right",y="up",negative_z="toward flight camera"),
        material="Veil Cables Paint", uv="PaintUV", atlases=atlases, models=models, paint=proof)
    (folder / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()

