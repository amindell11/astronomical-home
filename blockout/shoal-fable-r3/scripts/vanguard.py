"""Place the Vanguard with its authored hull, glass, trim and engine colors."""
from pathlib import Path

import bpy


def add_vanguard(scene, source):
    """Return an identity-transform instance of the player ship from Vanguard.blend."""
    collection_name = "Vanguard scale reference"
    model = bpy.data.collections.get(collection_name)
    if model is None:
        roles = ["role.hull", "role.canopy", "role.cores", "role.ink"]
        with bpy.data.libraries.load(str(Path(source).resolve()), link=False) as (_, dest):
            dest.collections = roles.copy()
        model = bpy.data.collections.new(collection_name)
        for role in dest.collections:
            model.children.link(role)

        hull = list(model.all_objects)
        for parent in {obj.parent for obj in hull if obj.parent}:
            model.objects.link(parent)

        # The source holds its palette on material swatches; its render nodes still have gray defaults.
        for material in {slot.material for obj in hull for slot in obj.material_slots}:
            base = tuple(material.diffuse_color)
            shader = next(node for node in material.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
            shader.inputs["Base Color"].default_value = base
            if material.name.startswith("CanopyGlass"):
                shader.inputs["Roughness"].default_value = .24
            if material.name.startswith("CoreGlow"):
                shader.inputs["Emission Color"].default_value = base
                shader.inputs["Emission Strength"].default_value = 1.0

    instance = bpy.data.objects.new("Vanguard (player ship)", None)
    instance.instance_type = "COLLECTION"
    instance.instance_collection = model
    instance.empty_display_size = .15
    scene.collection.objects.link(instance)
    return instance
