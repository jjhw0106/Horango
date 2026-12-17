"""
Weapon mount & verification renderer for Horango Stage 6 (spec Section 3).

Mounts a weapon GLB (origin = grip center, +Z = handle/tip, +X = blade edge) onto Survivor_Male_V1's
`handslot.r` bone (hiding KayKit's placeholder `1H_Axe`), renders Front & Side views for
`Idle`, `Walking_A`, and `1H_Melee_Attack_Chop`, and measures:
  1) Ground clearance in `Idle` (lowest weapon Z vs ground Z=0)
  2) Head penetration / minimum distance to head during `1H_Melee_Attack_Chop` (every frame)

Usage (Blender 4.5.17 LTS headless):
    blender.exe -b --python-exit-code 1 --python equip_weapon_render.py -- \
        --body path/to/v1_rigged.glb \
        --weapon path/to/stone_axe.glb \
        --out-dir path/to/weapon_check \
        --stats-json path/to/weapon_stats.json
"""

import argparse
import json
import math
import os
import sys

import bpy
import bmesh
from mathutils import Euler, Matrix, Vector
from mathutils.bvhtree import BVHTree


POSES = ["Idle", "Walking_A", "1H_Melee_Attack_Chop"]


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--body", required=True, help="Rigged body GLB (e.g. v1_rigged.glb)")
    p.add_argument("--weapon", required=True, help="Weapon GLB (origin=grip, +Z=handle/head, +X=blade)")
    p.add_argument("--out-dir", required=True, help="Output directory for 6 pose PNGs")
    p.add_argument("--stats-json", required=True, help="Output JSON for ground/head clearance measurements")
    p.add_argument("--res", type=int, default=448)
    return p.parse_args(argv)


def setup_eevee_studio(res: int):
    scene = bpy.context.scene
    avail = {e.identifier for e in scene.render.bl_rna.properties["engine"].enum_items}
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in avail else "BLENDER_EEVEE"
    if hasattr(scene, "eevee") and hasattr(scene.eevee, "taa_render_samples"):
        scene.eevee.taa_render_samples = 16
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


def point_camera_at(cam_obj, loc: Vector, target: Vector):
    cam_obj.location = loc
    cam_obj.rotation_euler = (target - loc).to_track_quat("-Z", "Y").to_euler()


def eval_world_pts(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in objs:
        eo = o.evaluated_get(dg)
        me = eo.to_mesh()
        m = eo.matrix_world
        pts.extend(m @ v.co for v in me.vertices)
        eo.to_mesh_clear()
    return pts


def main():
    args = parse_args()
    os.makedirs(args.out_dir, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=args.body)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    body_obj = next((o for o in bpy.data.objects if o.type == "MESH" and o.name == "survivor_male_v1"), None)
    if arm is None or body_obj is None:
        raise RuntimeError("Armature or survivor_male_v1 mesh not found")

    # Match weapon scale to V1's Barbarian unit scale (v1_rigged height / 1.65m)
    b_pts_rest = [body_obj.matrix_world @ v.co for v in body_obj.data.vertices]
    body_h_units = max(p.z for p in b_pts_rest) - min(p.z for p in b_pts_rest)
    unit_scale = body_h_units / 1.65  # ~1.331x in v1_rigged.glb units

    # Hide placeholder 1H_Axe and read its exact bone-space mount on handslot.r
    ref_axe = bpy.data.objects.get("1H_Axe")
    if ref_axe is not None:
        ref_axe.hide_render = True
        ref_axe.hide_viewport = True

    # Import weapon GLB (may contain base mesh + optional Glow mesh)
    prev = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=args.weapon)
    weap_meshes = [o for o in bpy.data.objects if o not in prev and o.type == "MESH"]
    if not weap_meshes:
        raise RuntimeError(f"No mesh found in weapon GLB: {args.weapon}")

    # Create weapon mount empty parented rigidly to handslot.r
    mount = bpy.data.objects.new("WeaponMount", None)
    bpy.context.scene.collection.objects.link(mount)
    mount.parent = arm
    mount.parent_type = "BONE"
    mount.parent_bone = "handslot.r"
    # Align with 1H_Axe mount: in Blender BONE parenting, local origin is bone tail, local +Y is head->tail.
    # handslot.r points forward (-Y world in T-pose); match 1H_Axe local offset (-0.0678 along bone Y)
    # and orient weapon +Z (handle/tip) along handslot forward (+Y bone local) with blade (+X) facing forward/down cleanly.
    if ref_axe is not None:
        mount.matrix_parent_inverse = ref_axe.matrix_parent_inverse.copy()
        mount.location = ref_axe.location.copy()
        mount.rotation_mode = "QUATERNION"
        mount.rotation_quaternion = ref_axe.rotation_quaternion.copy()
    else:
        mount.location = Vector((0.0, -0.0678, 0.0))
        mount.rotation_mode = "XYZ"
        mount.rotation_euler = Euler((math.radians(90.0), 0.0, 0.0), "XYZ")
    mount.scale = (unit_scale, unit_scale, unit_scale)

    for wm in weap_meshes:
        wm.parent = mount
        wm.matrix_parent_inverse = Matrix.Identity(4)
        # Spec weapon has +Z handle/tip and +X blade; 1H_Axe has +Z handle/tip and -X blade -> rotate 180 deg around Z
        wm.rotation_mode = "XYZ"
        wm.rotation_euler = Euler((0.0, 0.0, math.pi), "XYZ")

    if arm.animation_data:
        for tr in arm.animation_data.nla_tracks:
            tr.mute = True
    else:
        arm.animation_data_create()

    setup_eevee_studio(args.res)
    cam_data = bpy.data.cameras.new("WeapCam")
    cam_data.lens = 50.0
    cam_obj = bpy.data.objects.new("WeapCam", cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj

    vis_objs = [body_obj] + weap_meshes
    rendered = {}
    idle_min_z_m = None
    chop_min_head_dist_m = 999.0
    chop_head_overlap_frames = 0

    for idx, pname in enumerate(POSES):
        act = bpy.data.actions.get(pname)
        if act is None:
            raise RuntimeError(f"Action '{pname}' not found")
        arm.animation_data.action = act
        if hasattr(arm.animation_data, "action_slot") and getattr(act, "slots", None):
            arm.animation_data.action_slot = act.slots[0]

        f0 = int(round(act.frame_range[0]))
        f1 = int(round(act.frame_range[1]))
        mid = int(round((f0 + f1) * 0.5))

        # Check all frames of Idle for ground drag, and all frames of Chop for head penetration
        if pname == "Idle":
            min_z_u = 999.0
            for fr in range(f0, f1 + 1, 2):
                bpy.context.scene.frame_set(fr)
                bpy.context.view_layer.update()
                wpts = eval_world_pts(weap_meshes)
                if wpts:
                    min_z_u = min(min_z_u, min(p.z for p in wpts))
            idle_min_z_m = round(min_z_u / unit_scale, 4)

        if pname == "1H_Melee_Attack_Chop":
            head_bone = arm.pose.bones["head"]
            for fr in range(f0, f1 + 1):
                bpy.context.scene.frame_set(fr)
                bpy.context.view_layer.update()
                head_center = arm.matrix_world @ ((head_bone.head + head_bone.tail) * 0.5)
                head_radius_u = 0.22 * unit_scale  # SD head sphere approx
                wpts = eval_world_pts(weap_meshes)
                if wpts:
                    d_u = min((p - head_center).length for p in wpts)
                    d_m = (d_u - head_radius_u) / unit_scale
                    if d_m < chop_min_head_dist_m:
                        chop_min_head_dist_m = d_m
                    if d_m < 0.0:
                        chop_head_overlap_frames += 1

        # Render representative mid frame (Front & Side)
        bpy.context.scene.frame_set(mid)
        bpy.context.view_layer.update()
        pts = eval_world_pts(vis_objs)
        bmin = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        bmax = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        center = (bmin + bmax) * 0.5
        size = bmax - bmin
        dist = max(size.x, size.y, size.z, 1.8) * 1.95

        for vname, loc in (("front", center + Vector((0.0, -dist, 0.0))), ("side", center + Vector((-dist, 0.0, 0.0)))):
            point_camera_at(cam_obj, loc, center)
            out_png = os.path.join(args.out_dir, f"{idx:02d}_{pname}_{vname}.png")
            bpy.context.scene.render.filepath = out_png
            bpy.ops.render.render(write_still=True)
            rendered[f"{pname}_{vname}"] = out_png

    stats = {
        "weapon": args.weapon,
        "unit_scale": round(unit_scale, 4),
        "idle_weapon_z_min_m": idle_min_z_m,
        "idle_drags_ground": bool(idle_min_z_m is not None and idle_min_z_m < 0.02),
        "chop_min_head_clearance_m": round(chop_min_head_dist_m, 4),
        "chop_head_overlap_frames": chop_head_overlap_frames,
        "renders": rendered,
    }
    os.makedirs(os.path.dirname(os.path.abspath(args.stats_json)), exist_ok=True)
    with open(args.stats_json, "w", encoding="utf-8") as f:
        json.dump(stats, f, indent=2, ensure_ascii=False)
    print("WEAPON_CHECK_JSON=" + json.dumps(stats, ensure_ascii=False))


if __name__ == "__main__":
    main()
