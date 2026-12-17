"""
Render 8 required animation poses (Front & Side) from a rigged character GLB using BLENDER_EEVEE.

Usage (Blender 5.3.1 headless):
    blender.exe -b --python render_poses.py -- \
        --input path/to/survivor_male_v1_rigged.glb \
        --temp-dir path/to/tmp_poses \
        --res 512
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
    "PickUp",
    "Death_A",
]


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--input", required=True, help="Rigged GLB path")
    p.add_argument("--temp-dir", required=True, help="Temporary directory for 16 PNGs")
    p.add_argument("--res", type=int, default=512, help="Square render resolution")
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
        ldata.angle = math.radians(18.0)
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        scene.collection.objects.link(lobj)
        lobj.rotation_euler = tuple(math.radians(a) for a in rot_deg)

    add_sun("KeySun", 2.2, (50, 0, -35))
    add_sun("FillSun", 1.1, (40, 0, 140))
    add_sun("RimSun", 0.8, (25, 0, 180))


def evaluated_bbox(mesh_objs):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    pts = []
    for obj in mesh_objs:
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


def main():
    args = parse_args()
    os.makedirs(args.temp_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=args.input)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm is None:
        raise RuntimeError("No armature found in rigged GLB")

    scene_objs = set(bpy.context.scene.collection.all_objects)
    mesh_objs = [o for o in bpy.data.objects if o.type == "MESH" and o in scene_objs and o.name != "Icosphere"]
    if not mesh_objs:
        raise RuntimeError("No mesh objects found in rigged GLB")

    if arm.animation_data:
        for tr in arm.animation_data.nla_tracks:
            tr.mute = True
    else:
        arm.animation_data_create()

    setup_eevee_studio(args.res)
    cam_data = bpy.data.cameras.new("PoseCam")
    cam_data.lens = 50.0
    cam_obj = bpy.data.objects.new("PoseCam", cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj

    for idx, pose_name in enumerate(POSES):
        act = bpy.data.actions.get(pose_name)
        if act is None:
            raise RuntimeError(f"Action '{pose_name}' not found in {args.input}")
        arm.animation_data.action = act
        if hasattr(arm.animation_data, "action_slot") and getattr(act, "slots", None):
            arm.animation_data.action_slot = act.slots[0]

        mid_frame = int(round((act.frame_range[0] + act.frame_range[1]) * 0.5))
        bpy.context.scene.frame_set(mid_frame)
        bpy.context.view_layer.update()

        bmin, bmax = evaluated_bbox(mesh_objs)
        center = (bmin + bmax) * 0.5
        size = bmax - bmin
        dist = max(size.x, size.y, size.z, 1.6) * 1.85

        views = {
            "front": center + Vector((0.0, -dist, 0.0)),
            "side": center + Vector((-dist, 0.0, 0.0)),
        }
        for vname, loc in views.items():
            point_camera_at(cam_obj, loc, center)
            out_png = os.path.join(args.temp_dir, f"{idx:02d}_{pose_name}_{vname}.png")
            bpy.context.scene.render.filepath = out_png
            bpy.ops.render.render(write_still=True)

    print(f"Rendered {len(POSES) * 2} EEVEE pose frames to {args.temp_dir}")


if __name__ == "__main__":
    main()
