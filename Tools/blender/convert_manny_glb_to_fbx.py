"""Convert KayKit colored mannequin GLB files to FBX for Unity.

Usage:
    blender --background --python Tools/blender/convert_manny_glb_to_fbx.py -- <src.glb> <dst.fbx> [--info]

Why: bluedygreen_manny.glb and redyelow_manny.glb use the same palette texture as
Mannequin_Medium.glb but different UVs (team colours live in TEXCOORD_0, not in the texture).
Migration.md 2.3 explicitly allows converting them to FBX when materials/UVs do not match.
"""
import sys
import bpy


def describe():
    for obj in bpy.context.scene.objects:
        parent = obj.parent.name if obj.parent else None
        loc = tuple(round(v, 3) for v in obj.location)
        scale = tuple(round(v, 3) for v in obj.scale)
        dims = tuple(round(v, 3) for v in obj.dimensions)
        print(f"OBJ {obj.name} | {obj.type} | parent={parent} | loc={loc} | scale={scale} | dims={dims}")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    src, dst = argv[0], argv[1]
    info = "--info" in argv

    bpy.ops.wm.read_factory_settings(use_empty=True)
    ext = src.lower().rsplit(".", 1)[-1]
    if ext == "glb" or ext == "gltf":
        bpy.ops.import_scene.gltf(filepath=src)
    else:
        bpy.ops.import_scene.fbx(filepath=src)

    if info:
        print("=== SOURCE", src)
        describe()

    # KayKit GLB files ship an extra unparented "Icosphere" helper mesh; keep only the rig and its skinned meshes.
    for obj in list(bpy.context.scene.objects):
        if obj.type == "ARMATURE":
            continue
        if obj.type == "MESH" and obj.parent is not None and obj.parent.type == "ARMATURE":
            continue
        bpy.data.objects.remove(obj, do_unlink=True)

    if dst == "-":
        return

    bpy.ops.export_scene.fbx(
        filepath=dst,
        use_selection=False,
        object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        add_leaf_bones=False,
        bake_anim=False,
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        path_mode="AUTO",
        embed_textures=False,
    )
    print("EXPORTED", dst)


main()
