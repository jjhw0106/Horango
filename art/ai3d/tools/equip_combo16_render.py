"""
16-combination quarter-view (45 deg top-down) equipment grid renderer (spec Section 4-3).
Renders 4 helmets (None + 3) x 4 body armors (None + 3) = 16 tiles on Survivor_Male_V1 in `Idle`.

Usage (Blender 4.5.17 LTS headless):
    blender.exe -b --python-exit-code 1 --python equip_combo16_render.py -- \
        --body path/to/v1_rigged.glb \
        --helmets "none,h1.glb,h2.glb,h3.glb" \
        --armors "none,a1.glb,a2.glb,a3.glb" \
        --out-dir path/to/combo16_tiles \
        --res 384
"""

import argparse
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

PART_TO_BONE = {
    "Helmet": "head",
    "Armor_Chest": "chest",
    "Armor_Shoulder.l": "upperarm.l",
    "Armor_Shoulder.r": "upperarm.r",
    "Armor_Waist": "hips",
}


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--body", required=True)
    p.add_argument("--helmets", required=True, help="4 comma-separated helmet specs ('none' or GLB path)")
    p.add_argument("--armors", required=True, help="4 comma-separated body armor specs ('none' or GLB path)")
    p.add_argument("--out-dir", required=True)
    p.add_argument("--res", type=int, default=384)
    p.add_argument("--armor-space", choices=["world_rest", "bone_local"], default="bone_local")
    return p.parse_args(argv)


def setup_eevee_studio(res: int):
    scene = bpy.context.scene
    avail = {e.identifier for e in scene.render.bl_rna.properties["engine"].enum_items}
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in avail else "BLENDER_EEVEE"
    if hasattr(scene, "eevee") and hasattr(scene.eevee, "taa_render_samples"):
        scene.eevee.taa_render_samples = 12
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.694, 0.694, 0.694, 1.0)
        bg.inputs["Strength"].default_value = 0.90

    def add_sun(name, energy, rot_deg):
        ldata = bpy.data.lights.new(name=name, type="SUN")
        ldata.energy = energy
        ldata.angle = math.radians(15.0)
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        scene.collection.objects.link(lobj)
        lobj.rotation_euler = tuple(math.radians(a) for a in rot_deg)

    add_sun("KeySun", 2.2, (50, 0, -35))
    add_sun("FillSun", 1.1, (40, 0, 140))
    add_sun("RimSun", 0.8, (25, 0, 180))


def mount_glb_parts(arm, glb_path: str, armor_space: str):
    if not glb_path or glb_path.lower() == "none":
        return []
    prev = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=glb_path)
    created = [o for o in bpy.data.objects if o not in prev]
    mounted = []
    for obj in created:
        if obj.type != "MESH":
            continue
        base_name = obj.name.split(".")[0] if obj.name not in PART_TO_BONE else obj.name
        matched = obj.name if obj.name in PART_TO_BONE else (base_name if base_name in PART_TO_BONE else None)
        if matched is None:
            obj.hide_render = True
            continue
        bname = PART_TO_BONE[matched]
        bone = arm.data.bones[bname]
        rest_bone_world = arm.matrix_world @ bone.matrix_local
        if armor_space == "bone_local":
            part_world_rest = Matrix.Translation(rest_bone_world.to_translation()) @ obj.matrix_world
        else:
            part_world_rest = obj.matrix_world.copy()
        local_in_bone = rest_bone_world.inverted() @ part_world_rest
        mounted.append((obj, bname, local_in_bone))
    return created, mounted


def main():
    args = parse_args()
    os.makedirs(args.out_dir, exist_ok=True)
    helmets = [s.strip() for s in args.helmets.split(",")]
    armors = [s.strip() for s in args.armors.split(",")]

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=args.body)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body = next(o for o in bpy.data.objects if o.type == "MESH" and o.name == "survivor_male_v1")
    ref_axe = bpy.data.objects.get("1H_Axe")
    if ref_axe:
        ref_axe.hide_render = True

    if arm.animation_data:
        for tr in arm.animation_data.nla_tracks:
            tr.mute = True
    else:
        arm.animation_data_create()
    idle = bpy.data.actions["Idle"]
    arm.animation_data.action = idle
    if hasattr(arm.animation_data, "action_slot") and getattr(idle, "slots", None):
        arm.animation_data.action_slot = idle.slots[0]
    mid = int(round((idle.frame_range[0] + idle.frame_range[1]) * 0.5))
    bpy.context.scene.frame_set(mid)
    bpy.context.view_layer.update()

    setup_eevee_studio(args.res)
    dg = bpy.context.evaluated_depsgraph_get()
    be = body.evaluated_get(dg)
    me = be.to_mesh()
    pts = [be.matrix_world @ v.co for v in me.vertices]
    be.to_mesh_clear()
    bmin = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    bmax = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    center = (bmin + bmax) * 0.5
    dist = max((bmax - bmin).length, 2.2) * 1.45

    cam_data = bpy.data.cameras.new("ComboCam")
    cam_data.lens = 50.0
    cam_obj = bpy.data.objects.new("ComboCam", cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj
    # 45 deg top-down quarter view
    cam_loc = center + Vector((dist * 0.5, -dist * 0.5, dist * 0.7071))
    cam_obj.location = cam_loc
    cam_obj.rotation_euler = (center - cam_loc).to_track_quat("-Z", "Y").to_euler()

    manifest = []
    for r, hpath in enumerate(helmets):
        for c, apath in enumerate(armors):
            created_all = []
            mounted_all = []
            for pth in (hpath, apath):
                if pth and pth.lower() != "none":
                    cr, mt = mount_glb_parts(arm, pth, args.armor_space)
                    created_all.extend(cr)
                    mounted_all.extend(mt)
            # Apply Idle pose bone transforms to rigidly attached armor parts
            for obj, bname, local_in_bone in mounted_all:
                pb = arm.pose.bones[bname]
                obj.matrix_world = arm.matrix_world @ pb.matrix @ local_in_bone
            bpy.context.view_layer.update()

            h_lbl = "none" if not hpath or hpath.lower() == "none" else os.path.splitext(os.path.basename(hpath))[0]
            a_lbl = "none" if not apath or apath.lower() == "none" else os.path.splitext(os.path.basename(apath))[0]
            tile_png = os.path.join(args.out_dir, f"combo_r{r}_c{c}_{h_lbl}__{a_lbl}.png")
            bpy.context.scene.render.filepath = tile_png
            bpy.ops.render.render(write_still=True)
            manifest.append({"row": r, "col": c, "helmet": h_lbl, "armor": a_lbl, "png": tile_png})

            for o in created_all:
                bpy.data.objects.remove(o, do_unlink=True)

    with open(os.path.join(args.out_dir, "combo16_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    print(f"COMBO16_DONE ({len(manifest)} tiles) -> {args.out_dir}")


if __name__ == "__main__":
    main()
