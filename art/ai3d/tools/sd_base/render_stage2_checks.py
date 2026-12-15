"""
Render Stage 2 verification views from a rigged SD GLB (and reference Survivor_Male_V1.glb)
using Blender 4.5.17 LTS BLENDER_EEVEE_NEXT.

Outputs raw 512x512 PNGs into --out-dir:
  - compare_new_front.png, compare_new_side.png, compare_new_q50.png, compare_new_q35.png
  - compare_old_front.png, compare_old_q50.png  (if --old-glb provided)
  - pose_00_Idle_front.png, pose_00_Idle_side.png, ... (6 poses x 2 views)
"""

import argparse
import math
import os
import sys

import bpy
from mathutils import Vector


POSES = [
    "Idle",
    "Walking_A",
    "Running_B",
    "1H_Melee_Attack_Chop",
    "Dodge_Forward",
    "Jump_Idle",
]


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--new-glb", required=True)
    p.add_argument("--old-glb", default="")
    p.add_argument("--out-dir", required=True)
    p.add_argument("--res", type=int, default=512)
    return p.parse_args(argv)


def setup_studio(res: int):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE_NEXT"
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.eevee.taa_render_samples = 16

    world = bpy.data.worlds.new("Stage2Studio")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.76, 0.78, 0.80, 1.0)
        bg.inputs["Strength"].default_value = 0.85

    def add_sun(name, energy, rot_deg):
        ldata = bpy.data.lights.new(name=name, type="SUN")
        ldata.energy = energy
        ldata.angle = math.radians(20.0)
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        scene.collection.objects.link(lobj)
        lobj.rotation_euler = tuple(math.radians(a) for a in rot_deg)

    add_sun("KeySun", 2.0, (48, 0, -30))
    add_sun("FillSun", 1.0, (35, 0, 145))
    add_sun("RimSun", 0.6, (25, 0, 180))


def evaluated_bbox(mesh_objs):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    pts = []
    for obj in mesh_objs:
        if obj.hide_render:
            continue
        eval_obj = obj.evaluated_get(depsgraph)
        me = eval_obj.to_mesh()
        m = eval_obj.matrix_world
        pts.extend(m @ v.co for v in me.vertices)
        eval_obj.to_mesh_clear()
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx


def point_camera_at(cam_obj, loc: Vector, target: Vector):
    cam_obj.location = loc
    cam_obj.rotation_euler = (target - loc).to_track_quat("-Z", "Y").to_euler()


def set_action_midframe(arm, pose_name: str):
    act = bpy.data.actions.get(pose_name)
    if act is None:
        raise RuntimeError(f"Action '{pose_name}' not found")
    if not arm.animation_data:
        arm.animation_data_create()
    for tr in arm.animation_data.nla_tracks:
        tr.mute = True
    arm.animation_data.action = act
    if hasattr(arm.animation_data, "action_slot") and getattr(act, "slots", None):
        arm.animation_data.action_slot = act.slots[0]
    mid_frame = int(round((act.frame_range[0] + act.frame_range[1]) * 0.5))
    bpy.context.scene.frame_set(mid_frame)
    bpy.context.view_layer.update()


def render_model_views(glb_path: str, prefix: str, out_dir: str, res: int, render_poses: bool):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=glb_path)
    setup_studio(res)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    # Exclude unlinked/helper bone-shape meshes (e.g. glTF importer's Icosphere)
    scene_objs = set(bpy.context.scene.collection.all_objects)
    mesh_objs = [o for o in bpy.data.objects if o.type == "MESH" and o in scene_objs and o.name != "Icosphere"]
    axe_obj = bpy.data.objects.get("1H_Axe")

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 50.0
    cam_obj = bpy.data.objects.new("Cam", cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj

    # 1. Compare views in Idle pose with 1H_Axe hidden (matching in-game CharacterView.Init)
    if arm:
        set_action_midframe(arm, "Idle")
    if axe_obj:
        axe_obj.hide_render = True
        axe_obj.hide_viewport = True

    bmin, bmax = evaluated_bbox(mesh_objs)
    center = (bmin + bmax) * 0.5
    h = max(bmax.z - bmin.z, 0.5)
    print(f"[CAM {prefix}] bmin={[round(v,3) for v in bmin]} bmax={[round(v,3) for v in bmax]} center={[round(v,3) for v in center]} h={h:.3f}")
    dist = h * 1.55

    # Front (-Y), Side (-X), 50-deg top-down quarter view (game camera), 35-deg quarter view
    def spherical_cam(elev_deg: float, azim_deg: float, radius: float):
        el = math.radians(elev_deg)
        az = math.radians(azim_deg)
        x = radius * math.cos(el) * math.sin(az)
        y = -radius * math.cos(el) * math.cos(az)
        z = radius * math.sin(el)
        return center + Vector((x, y, z))

    compare_views = {
        "front": center + Vector((0.0, -dist, 0.0)),
        "side": center + Vector((-dist, 0.0, 0.0)),
        "q50": spherical_cam(50.0, 0.0, dist * 1.02),
        "q35": spherical_cam(35.0, -20.0, dist * 1.00),
    }
    for vname, loc in compare_views.items():
        if not render_poses and vname in ("side", "q35"):
            continue
        point_camera_at(cam_obj, loc, center)
        bpy.context.scene.render.filepath = os.path.join(out_dir, f"{prefix}_{vname}.png")
        bpy.ops.render.render(write_still=True)

    # 2. Pose checks (with 1H_Axe VISIBLE to verify right-hand weapon grip & tracking!)
    if render_poses and arm:
        if axe_obj:
            axe_obj.hide_render = False
            axe_obj.hide_viewport = False
        body_meshes = [o for o in mesh_objs if o != axe_obj]
        for idx, pose_name in enumerate(POSES):
            set_action_midframe(arm, pose_name)
            pmin, pmax = evaluated_bbox(body_meshes)
            pcenter = (pmin + pmax) * 0.5
            psize = pmax - pmin
            pdist = max(psize.x, psize.y, psize.z, 1.45) * 1.75
            for vname, loc in (
                ("front", pcenter + Vector((0.0, -pdist, 0.0))),
                ("side", pcenter + Vector((-pdist, 0.0, 0.0))),
            ):
                point_camera_at(cam_obj, loc, pcenter)
                bpy.context.scene.render.filepath = os.path.join(
                    out_dir, f"pose_{idx:02d}_{pose_name}_{vname}.png"
                )
                bpy.ops.render.render(write_still=True)


def main():
    args = parse_args()
    os.makedirs(args.out_dir, exist_ok=True)
    render_model_views(args.new_glb, "compare_new", args.out_dir, args.res, render_poses=True)
    if args.old_glb:
        render_model_views(args.old_glb, "compare_old", args.out_dir, args.res, render_poses=False)
    print("DONE render_stage2_checks")


if __name__ == "__main__":
    main()
