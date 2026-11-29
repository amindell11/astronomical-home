"""Write the prompt packets and flattened reference images for the Bastion small-props concept round.

Run: python make_packets.py <branch checkout root>
Each task is then run from this folder with:
  codex exec -s workspace-write --skip-git-repo-check -i <refs...> - < tasks/<id>.md
"""
import json
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(sys.argv[1])
HERE = Path(__file__).resolve().parent
R3 = ROOT / "blockout/bastion-fable-r3-props"
NAVY = (17, 19, 44)

STYLE = (
    "Concept sheet for a 2.5D space shooter. Hand-drawn lineart with confident, selectively weighted ink contours, "
    "simplified dimensional shading with a few decisive light and shadow planes, broad flat local colours, small "
    "bright highlights on lights and edges. No glossy rendering, no dense panel lines, no photo texture. Match the "
    "drawn look of the attached station reference. Plain dark navy space background, each object separated with "
    "space around it so it could be cut out as a placeable asset. No text or labels."
)
DIRECTION = (
    "These belong to the Bastion, a warrior-clan faction holding a fortified line in an asteroid field. Palette: "
    "Bastion red, oxblood, bone off-white, dark steel, warm amber windows and lamps. No yellow, no gold, no brass. "
    "Everything floats free in space and has a finished underside: nothing is ground-built, no feet, no flat bases. "
    "Show every object at a turned, tilted angle, tumbling a little, so its sides, underside and depth show; use "
    "layered heights and overhangs. Give each one story and energy: dents, patched plates, scorch marks, chalked "
    "tally marks, trailing cables, lit lamps, small signs of crew use, pennants and banners caught mid-movement. "
    "Clan emblems are painted on as livery, never raised shapes. Avoid: a clean RTS or tower-defense kit, isometric "
    "game-icon framing, perfectly symmetric straight-on views, toy proportions."
)

PROPS = {
    "p1-approach-buoys": (["approach-buoys"],
        "4 variants of an approach buoy: a small lit lane marker, about the size of a single-seat fighter, that "
        "Bastion pilots follow home in pairs. The attached render is our plain baseline (a spindle with a lamp at "
        "each end and four fins, one red and one bone). Keep that idea and size, and give each variant its own "
        "character and a clearly visible warm lamp."),
    "p2-clan-standard": (["clan-standard"],
        "4 variants of a clan standard: a floating mast, about two fighter lengths, flying a Bastion banner at the "
        "edge of their territory. The attached render is our plain baseline (a lit hub, a boom and a rigid "
        "swallowtail plate). The banner can be rigid plate, chain-hung panels or heavy cloth frozen mid-swing; its "
        "emblem is painted on."),
    "p3-caltrops": (["caltrops"],
        "4 variants of a caltrop: a floating four-spike obstacle about one fighter length across, scattered in "
        "groups to break up an attack run. The attached render is our plain baseline. Show two single caltrops "
        "and two small clusters, each recognisably Bastion-made rather than a generic spike."),
    "p4-power-conduit": (["power-conduit"],
        "A kit of 4 power conduit pieces: a straight run, a bend, a junction and a broken or sagging end. Heavy "
        "armoured cable or pipe with clamp collars that links a generator to the things it feeds. The attached "
        "render is our plain baseline."),
    "p5-generator-pod": (["generator-pod"],
        "3 variants of a generator pod: a small reactor about two fighter lengths across with a glowing core and "
        "sockets where conduits plug in. The attached render is our plain baseline (a drum with glowing shoulder "
        "panels, red caps and bone ribs)."),
    "p6-fuel-tanks": (["fuel-tanks"],
        "3 variants of a fuel tank cluster: strapped tanks about two fighter lengths long, parked near docks and "
        "guns, that clearly look dangerous to shoot. The attached render is our plain baseline (three banded "
        "capsules round a spine)."),
    "p7-slab-bits-relay": (["slab-bits", "relay-pylon"],
        "A sheet of 4 pieces. Two are small cover: a half slab and a lone armoured pylon, cut down from a bigger "
        "cover slab that Bastion fighters shelter behind. Two are variants of a relay pylon: a small shield "
        "repeater holding a glowing red-orange orb between claws, open on two sides so a beam passes through. "
        "The two attached renders are our plain baselines."),
}
VIGNETTE = (
    "A small scene, not a sheet: a Bastion gun emplacement floating in an asteroid field, seen from a high "
    "three-quarter camera, never flat top-down. A twin-barrel gun buoy in the middle distance; a lane of paired "
    "lit buoys leading toward it; a clan standard at the edge; caltrops scattered to funnel an approach; a "
    "generator pod feeding the gun through a sagging conduit; fuel tanks strapped near a small hangar dock; a "
    "short armoured cover slab with a fighter sheltering behind it. Pieces sit at different heights and angles "
    "in depth. The two attached renders are our plain baseline: a flat top-down layout and the gun buoy."
)


def flatten(src, dst):
    im = Image.open(src).convert("RGBA")
    bg = Image.new("RGBA", im.size, NAVY + (255,))
    bg.alpha_composite(im)
    bg.convert("RGB").save(dst)


def packet(pid, refs, body):
    names = ", ".join(f"Image {i + 3}" for i in range(len(refs)))
    return (
        "Use your built-in image generation tool (do not write code to draw anything). The attached images are, in "
        "order: Image 1, our stations in Bastion dress, the style reference: match its ink contours, flat shading "
        "planes and colour handling; Image 2, an in-game capture showing the player ship and asteroids for scale; "
        f"{names}, plain 3D baseline render(s) of the object(s) to redesign: use them for the base idea and "
        "rough proportions only, and push well past them in character.\n"
        f"Generate ONE image from the exact prompt below, landscape 1536x1024, and save it as out/{pid}.png "
        "relative to the current working directory (copy it from wherever the tool saves it). Do nothing else. At "
        "the end print the saved path and any refusal text verbatim.\n\nPROMPT:\n"
        f"{STYLE} {DIRECTION} {body}\n")


(HERE / "refs").mkdir(exist_ok=True)
(HERE / "tasks").mkdir(exist_ok=True)
(HERE / "out").mkdir(exist_ok=True)
flatten(ROOT / "concepts/r1/style-refs/station-dress-bastion.png", HERE / "refs/style-bastion.png")
flatten(ROOT / "concepts/r1/style-refs/combat-scale-copper.png", HERE / "refs/scale-combat.png")
manifest = {}
for pid, (tags, body) in PROPS.items():
    refs = []
    for tag in tags:
        flatten(R3 / f"renders/{tag}-concept-view.png", HERE / f"refs/r3-{tag}.png")
        refs.append(f"refs/r3-{tag}.png")
    (HERE / f"tasks/{pid}.md").write_text(packet(pid, refs, body), encoding="utf-8")
    manifest[pid] = {"refs": ["refs/style-bastion.png", "refs/scale-combat.png"] + refs, "prompt": f"{STYLE} {DIRECTION} {body}"}
flatten(R3 / "sheets/bastion-fable-r3-layout-vignette.png", HERE / "refs/r3-vignette.png")
flatten(ROOT / "blockout/bastion-fable-r2/renders/turret-float-concept-view.png", HERE / "refs/r2-gun-buoy.png")
vrefs = ["refs/r3-vignette.png", "refs/r2-gun-buoy.png"]
(HERE / "tasks/p8-vignette.md").write_text(packet("p8-vignette", vrefs, VIGNETTE), encoding="utf-8")
manifest["p8-vignette"] = {"refs": ["refs/style-bastion.png", "refs/scale-combat.png"] + vrefs,
                           "prompt": f"{STYLE} {DIRECTION} {VIGNETTE}"}
(HERE / "prompts.json").write_text(json.dumps(manifest, indent=1), encoding="utf-8")
print("packets", list(manifest))
