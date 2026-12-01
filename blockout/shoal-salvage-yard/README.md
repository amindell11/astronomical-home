# Shoal salvage yard

The crew has cut open the flank of a 35.6-unit warship. An octagonal armor drum caps the bastioned bow. A missing rim plate exposes its steel layers. Gun positions flank the raised citadel, and the empty engine mounts sit beside the surviving drive. A mess and grow dome occupy two level pads on the surviving hull. A short supply hose connects them. A cutting cradle grips the exposed lower deck, while a separate 17.5-unit breaker holds a sled of reclaimed plates. The old salvage pod and two-unit Vanguard give the yard a familiar scale.

[Earlier wedge and hammerhead silhouettes](renders/warship-comparison.png) · [Scrap ship with the camp mounted](renders/scrap-ship-camp.png) · [Breaker with a loaded sled](renders/breaker-at-work.png) · [Nine-piece model sheet](renders/salvage-kit.png) · [Whole yard at camera size 25](renders/yard-25.png) · [Camp approach at camera size 15](renders/yard-15.png)

Three alternative bows carry the same guns, camp and stern. [Compare the silhouettes](bow-studies/three-bows.png) or [see them beside the fighter](bow-studies/fighter-scale.png). Open the camp-mounted models in Blender. [Offset lance](bow-studies/lance.blend), [Split forecastle](bow-studies/forecastle.blend), [Bastioned bow](bow-studies/bastioned.blend).

Open the [yard scene](blend/shoal-salvage-yard.blend) to move the structures. Append the collection **Shoal scrap ship camp** from the [assembled landmark](blend/scrap-ship-camp.blend) to place the ship, both camp modules, supply hose and hull-mounted cutter together.

| Placeable model | Longest dimension | Placement |
| --- | ---: | --- |
| [Stripped warship](blend/scrap-ship.blend) | 35.6 u | The bow points toward local −X and the cut flank faces −Y. |
| [Breaker rig](blend/breaker-rig.blend) | 17.5 u | Feed plates into the open jaw from +X. |
| [Cutting cradle](blend/cutting-cradle.blend) | 4.3 u | The origin sits at the clamp. The cutting head extends toward +X. |
| [Mess hab](blend/mess-hab.blend) | 5.1 u | Mount the base at deck height. The supply port faces +X. |
| [Grow dome](blend/grow-dome.blend) | 3.1 u | The beds and glazed dome fit on the second dorsal pad. |
| [Plate sled](blend/plate-sled.blend) | 6.3 u | The straps hold the plates between two tow bridles. |
| [Tow winch](blend/tow-winch.blend) | 3.6 u | The grapple pays out toward +X. |
| [Stores raft](blend/stores-raft.blend) | 4.4 u | Berth fittings sit on the sides of the strapped cargo deck. |
| [Claim beacon](blend/claim-beacon.blend) | 2.5 u | A recovery lamp and asymmetric pennant mark the crew's claim. |

The Blender field uses the previous round's camera, lighting, pod and shaded Vanguard. At the default field placement there is a passage between the hull and rig. Collision, motion and the encounter itself belong to the [Shoal sector issue](https://github.com/amindell11/astronomical-home/issues/1830).

## Rebuild

Run these commands from this directory in the evidence checkout with Blender 5.1 and Python with Pillow. Earlier rounds supply the base materials and mesh helpers.

```sh
blender -b -P scripts/hulk.py
blender -b -P scripts/yard_tools.py
blender -b -P scripts/camp.py
blender -b -P scripts/yard.py
python scripts/sheet.py
```
