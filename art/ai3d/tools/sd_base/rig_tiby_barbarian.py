"""
Stage 2: Rig CC0 Tiby mesh (body + separate Hair) onto KayKit Barbarian's 41-bone armature
and 76 animations WITHOUT moving any Barbarian joints (0.0 cm joint offset).

Usage (Blender 4.5.17 LTS headless):
    blender.exe -b --python rig_tiby_barbarian.py -- \
        --barbarian path/to/Barbarian.glb \
        --tiby path/to/TIBY.blend \
        --name survivor_male_sd \
        --target-height 1.65 \
        --output path/to/survivor_male_sd_rigged.glb \
        --tex-dir path/to/stage2 \
        --report-json path/to/stats.json
"""

import argparse
import json
import math
import os
import struct
import sys
import zlib

import bpy
import bmesh
import numpy as np
from mathutils import Matrix, Quaternion, Vector


DEFORM_BONES = [
    "hips",
    "spine",
    "chest",
    "head",
    "upperarm.l",
    "lowerarm.l",
    "wrist.l",
    "hand.l",
    "upperarm.r",
    "lowerarm.r",
    "wrist.r",
    "hand.r",
    "upperleg.l",
    "lowerleg.l",
    "foot.l",
    "toes.l",
    "upperleg.r",
    "lowerleg.r",
    "foot.r",
    "toes.r",
]

KAYKIT_DELETE_MESHES = [
    "Barbarian_ArmLeft",
    "Barbarian_ArmRight",
    "Barbarian_Body",
    "Barbarian_Head",
    "Barbarian_LegLeft",
    "Barbarian_LegRight",
    "Barbarian_Hat",
    "Barbarian_Cape",
    "1H_Axe_Offhand",
    "Barbarian_Round_Shield",
    "2H_Axe",
    "Mug",
]

# Concept art flat sRGB palette (survivor_male_v1_front.png) — NO baked shading/AO
PALETTE_MALE = {
    "skin": (242, 198, 165),
    "hair": (67, 46, 33),
    "vest": (146, 86, 50),
    "vest_trim": (122, 68, 38),
    "shirt": (228, 206, 154),
    "belt": (146, 128, 92),
    "buckle": (232, 226, 204),
    "buckle_border": (96, 80, 56),
    "shorts": (158, 141, 106),
    "bracer": (118, 76, 46),
    "boot": (114, 75, 45),
    "boot_cuff": (128, 86, 52),
    "sole": (76, 50, 31),
    "eye_outline": (30, 18, 12),
    "eye_iris": (78, 46, 28),
    "eye_pupil": (32, 20, 14),
    "eye_white": (252, 252, 252),
    "brow": (56, 35, 22),
    "nose": (196, 140, 106),
    "mouth": (158, 96, 70),
}

PALETTE_FEMALE = {
    "skin": (246, 208, 180),
    "hair": (74, 49, 36),
    "vest": (139, 75, 46),
    "vest_trim": (110, 58, 34),
    "shirt": (232, 217, 181),
    "belt": (122, 83, 55),
    "buckle": (232, 217, 181),
    "buckle_border": (86, 58, 38),
    "shorts": (122, 83, 55),
    "leggings": (106, 82, 63),
    "bracer": (122, 78, 49),
    "boot": (120, 80, 50),
    "boot_cuff": (134, 92, 58),
    "sole": (74, 48, 30),
    "eye_outline": (28, 16, 12),
    "eye_iris": (86, 50, 30),
    "eye_pupil": (30, 18, 12),
    "eye_white": (252, 252, 252),
    "brow": (66, 40, 26),
    "nose": (200, 146, 114),
    "mouth": (196, 112, 98),
}


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--barbarian", required=True)
    p.add_argument("--tiby", required=True)
    p.add_argument("--name", default="survivor_male_sd")
    p.add_argument("--gender", choices=["male", "female"], default="male")
    p.add_argument("--target-height", type=float, default=1.65)
    p.add_argument("--output", required=True)
    p.add_argument("--tex-dir", default="")
    p.add_argument("--report-json", default="")
    return p.parse_args(argv)


def srgb_to_linear_rgb(rgb_255):
    def c(v):
        x = v / 255.0
        return x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4
    return (c(rgb_255[0]), c(rgb_255[1]), c(rgb_255[2]), 1.0)


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def smoothstep(e0, e1, x):
    t = clamp((x - e0) / max(1e-8, e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def piecewise_linear(x, xs, ys):
    if x <= xs[0]:
        slope = (ys[1] - ys[0]) / max(1e-8, xs[1] - xs[0])
        return ys[0] + (x - xs[0]) * slope
    for i in range(len(xs) - 1):
        if x <= xs[i + 1]:
            t = (x - xs[i]) / max(1e-8, xs[i + 1] - xs[i])
            return ys[i] * (1.0 - t) + ys[i + 1] * t
    slope = (ys[-1] - ys[-2]) / max(1e-8, xs[-1] - xs[-2])
    return ys[-1] + (x - xs[-1]) * slope


def set_active_object(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def count_tris(obj) -> int:
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    n = len(bm.faces)
    bm.free()
    return n


def world_bbox_objs(objs):
    pts = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx


def reset_pose_bones(arm):
    for pb in arm.pose.bones:
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = Vector((1.0, 1.0, 1.0))


def pose_bone_to_world_dir(arm_obj, bone_name: str, target_dir: Vector):
    pb = arm_obj.pose.bones[bone_name]
    pb.rotation_mode = "QUATERNION"
    h = arm_obj.matrix_world @ pb.head
    t = arm_obj.matrix_world @ pb.tail
    cur_vec = t - h
    if cur_vec.length < 1e-6:
        return
    q_delta = cur_vec.normalized().rotation_difference(target_dir.normalized())
    m_world = arm_obj.matrix_world @ pb.matrix
    rot_m = q_delta.to_matrix().to_4x4()
    new_world = Matrix.Translation(h) @ rot_m @ Matrix.Translation(-h) @ m_world
    pb.matrix = arm_obj.matrix_world.inverted() @ new_world
    bpy.context.view_layer.update()


def enforce_smooth_normals(mesh_obj):
    """Ensure 100% smooth averaged vertex normals even across UV seams (for toon outline)."""
    me = mesh_obj.data
    set_active_object(mesh_obj)
    if me.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    # Remove any sharp_edge / sharp_face attributes
    for attr_name in ("sharp_edge", "sharp_face"):
        attr = me.attributes.get(attr_name)
        if attr is not None:
            me.attributes.remove(attr)
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.update()


def load_and_prepare_tiby(tiby_path: str):
    """
    Append Tiby Cube (body), Cube.001 (hair), and temporary Armature from TIBY.blend.
    1. Capture original 3D vertex coords & vertex groups (used for exact texture mapping & clean rigging).
    2. Pose Tiby arms horizontally into T-pose using Tiby's own artist-weighted rig, bake to mesh.
    3. Discard Tiby's 25-bone Armature & IK completely (per directive: mesh only).
    """
    with bpy.data.libraries.load(tiby_path, link=False) as (data_from, data_to):
        want_objs = [n for n in ("Cube", "Cube.001", "Armature") if n in data_from.objects]
        data_to.objects = want_objs

    loaded = {}
    for obj in data_to.objects:
        if obj is not None:
            bpy.context.scene.collection.objects.link(obj)
            loaded[obj.name] = obj

    body = loaded.get("Cube")
    hair = loaded.get("Cube.001")
    tiby_arm = loaded.get("Armature")
    if body is None or hair is None or tiby_arm is None:
        raise RuntimeError(f"Expected Cube, Cube.001, Armature in {tiby_path}, got {list(loaded.keys())}")

    # Disable all IK/copy constraints on Tiby's temporary rig so we can pose arms cleanly to T-pose
    for pb in tiby_arm.pose.bones:
        for con in pb.constraints:
            con.mute = True
    reset_pose_bones(tiby_arm)
    bpy.context.view_layer.update()

    # Save original Tiby world coordinates and vertex group weights BEFORE T-posing
    orig_body_coords = [(body.matrix_world @ v.co).copy() for v in body.data.vertices]
    orig_hair_coords = [(hair.matrix_world @ v.co).copy() for v in hair.data.vertices]
    orig_vg_names = [vg.name for vg in body.vertex_groups]
    orig_vert_weights = []
    for v in body.data.vertices:
        w = {}
        for g in v.groups:
            if g.weight > 1e-4:
                w[orig_vg_names[g.group]] = g.weight
        orig_vert_weights.append(w)

    # Measure Tiby arm bone world positions before T-pose
    arm_pose_orig = {}
    for bname in ("Upper Arm.L", "Lower Arm.L", "Hand.L", "Upper Leg.L", "Lower Leg.L", "Foot.L", "Head", "Neck"):
        b = tiby_arm.data.bones[bname]
        arm_pose_orig[bname] = (
            (tiby_arm.matrix_world @ b.head_local).copy(),
            (tiby_arm.matrix_world @ b.tail_local).copy(),
        )

    # Pose Tiby's arms horizontally into clean T-pose (along +X / -X)
    set_active_object(tiby_arm)
    bpy.ops.object.mode_set(mode="POSE")
    for b in ("Upper Arm.L", "Lower Arm.L", "Hand.L"):
        pose_bone_to_world_dir(tiby_arm, b, Vector((1.0, 0.0, 0.0)))
    for b in ("Upper Arm.R", "Lower Arm.R", "Hand.R"):
        pose_bone_to_world_dir(tiby_arm, b, Vector((-1.0, 0.0, 0.0)))
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()

    # Measure T-posed arm landmarks in Tiby space
    arm_tpose = {}
    for bname in ("Upper Arm.L", "Lower Arm.L", "Hand.L"):
        pb = tiby_arm.pose.bones[bname]
        arm_tpose[bname] = (
            (tiby_arm.matrix_world @ pb.head).copy(),
            (tiby_arm.matrix_world @ pb.tail).copy(),
        )

    # Bake T-pose onto body and hair, clear parent, remove Tiby's 25-bone rig completely
    for obj in (body, hair):
        set_active_object(obj)
        for mod in list(obj.modifiers):
            if mod.type == "ARMATURE":
                bpy.ops.object.modifier_apply(modifier=mod.name)
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        obj.vertex_groups.clear()

    # Delete Tiby's 25-bone armature & data completely (keep mesh ONLY)
    tiby_arm_data = tiby_arm.data
    bpy.data.objects.remove(tiby_arm, do_unlink=True)
    if tiby_arm_data.users == 0:
        bpy.data.armatures.remove(tiby_arm_data)

    return body, hair, orig_body_coords, orig_hair_coords, orig_vert_weights, arm_pose_orig, arm_tpose


def adjust_front_bangs_for_quarter_view(hair_obj, orig_hair_coords, gender: str):
    """
    Lift/trim Tiby's long front bangs (which droop to z=4.68..5.26 and jut to y=-1.45,
    occluding eyes in 50-deg top-down camera) cleanly above the eyebrows (~z=6.05)
    while keeping sideburns, full forehead/crown skull coverage (no skull poke-through!),
    compact crown height, and watertight manifold topology intact.
    """
    z_floor = 6.02 if gender == "male" else 5.98
    head_center = Vector((0.0, 0.12, 5.66))
    for v, p0 in zip(hair_obj.data.vertices, orig_hair_coords):
        p = v.co.copy()
        # 1. Lift drooping front bangs (only vertices below z=6.28 in front of face)
        if p0.y < -0.35 and abs(p0.x) < 0.96 and p0.z < 6.32:
            mx = 1.0 - smoothstep(0.68, 0.96, abs(p0.x))
            my = smoothstep(0.35, 0.68, -p0.y)
            mz = 1.0 - smoothstep(6.05, 6.32, p0.z)
            m = mx * my
            if m > 1e-4:
                arch = 0.08 * (1.0 - smoothstep(0.0, 0.42, abs(p0.x)))
                target_z = z_floor + arch
                if p.z < target_z:
                    excess = target_z - p.z
                    new_z = target_z - 0.05 * min(excess, 1.0)
                    p.z = p.z * (1.0 - m) + new_z * m
                # Pull only the overhanging visor tips (y < -1.16) cleanly back to -1.16
                # so they hug outside the forehead skull (y ~ -1.03) without poking inside!
                max_front_y = -1.16
                if p.y < max_front_y:
                    p.y = p.y * (1.0 - m * mz) + max_front_y * (m * mz)
        # 2. Ensure hair shell always stays comfortably outside the head skull at forehead & crown
        # Head top reaches z=6.901; give crown +0.055 clearance so peach scalp never pokes through
        if p.z > 6.35:
            d = p - head_center
            r = d.length
            if r > 1e-5:
                min_r = 1.31 if p.z > 6.65 else 1.27
                if r < min_r:
                    p = head_center + d * (min_r / r)
        v.co = p
    hair_obj.data.update()


def fit_tiby_mesh_to_barbarian_bones(
    body, hair, orig_body_coords, orig_vert_weights, arm_pose_orig, arm_tpose, barb_bones
):
    """
    Deform Tiby's T-posed body + hair smoothly to match Barbarian's EXACT UNMOVED 41-bone rest pose
    in Rig-local space (zero Barbarian joints moved!).
    Head + Hair stay 100% rigid uniform scale so facial proportions are never squashed/stretched.
    """
    # Measure Tiby key landmarks in Tiby raw units
    z_sole_t = min(p.z for p in orig_body_coords)
    # Torso Y center (Tiby is slightly shifted +Y by ~0.165)
    torso_ys = [p.y for p in orig_body_coords if abs(p.x) < 0.55 and 2.1 < p.z < 4.1]
    y_center_t = sum(torso_ys) / len(torso_ys)

    z_hip_t = arm_pose_orig["Upper Leg.L"][0].z - z_sole_t
    z_knee_t = arm_pose_orig["Upper Leg.L"][1].z - z_sole_t
    z_ankle_t = arm_pose_orig["Lower Leg.L"][1].z - z_sole_t
    z_sh_t = arm_tpose["Upper Arm.L"][0].z - z_sole_t
    z_neck_t = 4.402 - z_sole_t  # bottom of Tiby head island

    x_hip_t = arm_pose_orig["Upper Leg.L"][0].x
    x_sh_t = arm_tpose["Upper Arm.L"][0].x
    x_el_t = arm_tpose["Lower Arm.L"][0].x
    x_wr_t = arm_tpose["Hand.L"][0].x
    x_ht_t = arm_tpose["Hand.L"][1].x

    # Base uniform scale k0: preserves Tiby's ~2.9-head SD proportion relative to Barbarian's neck z=1.2414
    z_head_b = barb_bones["head"]["head"].z       # 1.2414
    z_sh_b = barb_bones["upperarm.l"]["head"].z   # 1.1068
    z_hip_b = barb_bones["upperleg.l"]["head"].z  # 0.5193
    z_knee_b = barb_bones["lowerleg.l"]["head"].z # 0.2923
    z_ank_b = barb_bones["foot.l"]["head"].z      # 0.1452

    x_hip_b = barb_bones["upperleg.l"]["head"].x  # 0.1709
    x_sh_b = barb_bones["upperarm.l"]["head"].x   # 0.2120
    x_el_b = barb_bones["lowerarm.l"]["head"].x   # 0.4535
    x_wr_b = barb_bones["wrist.l"]["head"].x      # 0.7132
    x_ht_b = barb_bones["hand.l"]["tail"].x       # 0.8990

    k0 = z_head_b / z_neck_t  # ~0.2807 (keeps head & body at exact 2.97-head proportion!)

    # Z piecewise map (in scaled Rig-local meters, sole=0 -> neck=z_head_b)
    z_src = [0.0, z_ankle_t * k0, z_knee_t * k0, z_hip_t * k0, z_sh_t * k0, z_head_b]
    z_dst = [0.0, z_ank_b,        z_knee_b,      z_hip_b,      z_sh_b,      z_head_b]

    # Arm X piecewise map (for |x| from shoulder to hand tip)
    ax_src = [x_sh_t * k0, x_el_t * k0, x_wr_t * k0, x_ht_t * k0]
    ax_dst = [x_sh_b,      x_el_b,      x_wr_b,      x_ht_b + 0.025]

    # Leg X shift (move each leg center from x_hip_t*k0 to x_hip_b without tearing crotch x=0)
    leg_dx = x_hip_b - (x_hip_t * k0)

    def map_point(p_tpose: Vector, p_orig: Vector, w_dict: dict, is_hair: bool = False) -> Vector:
        # Base uniform scale + sole Z=0 + torso Y centered to 0
        x = p_tpose.x * k0
        y = (p_tpose.y - y_center_t) * k0
        z = (p_tpose.z - z_sole_t) * k0

        if is_hair:
            # 100% rigid uniform scale on head/hair (zero distortion)
            return Vector((x, y, z))

        w_head = w_dict.get("Head", 0.0)
        w_arm = (
            w_dict.get("Upper Arm.L", 0.0)
            + w_dict.get("Lower Arm.L", 0.0)
            + w_dict.get("Hand.L", 0.0)
            + w_dict.get("Upper Arm.R", 0.0)
            + w_dict.get("Lower Arm.R", 0.0)
            + w_dict.get("Hand.R", 0.0)
        )
        w_hand = w_dict.get("Hand.L", 0.0) + w_dict.get("Hand.R", 0.0)

        # Head stays 100% rigid uniform scale
        if p_orig.z >= 4.402 and w_head > 0.5:
            return Vector((x, y, z))

        # 1. Vertical fit (body/legs/shoulders -> Barbarian unmoved joints)
        if z < z_head_b:
            z_mapped = piecewise_linear(z, z_src, z_dst)
        else:
            z_mapped = z

        # 2. Leg stance widening to match Barbarian upperleg.l/r (x = +-0.1709)
        leg_z_mask = 1.0 - smoothstep(z_hip_b + 0.02, z_sh_b - 0.10, z_mapped)
        if leg_z_mask > 1e-4 and w_arm < 0.2:
            sx = 1.0 if x >= 0.0 else -1.0
            inner_ramp = smoothstep(0.0, 0.055, abs(x))
            x = x + sx * leg_dx * leg_z_mask * inner_ramp

            # Align boots slightly forward (-Y) so foot/toes cover Barbarian foot bone cleanly
            if z_mapped < z_ank_b + 0.06:
                foot_m = 1.0 - smoothstep(z_ank_b - 0.02, z_ank_b + 0.06, z_mapped)
                y = y - 0.035 * foot_m

        # 3. Arm X/Z/Y alignment to Barbarian horizontal T-pose arm (z=1.1068, x=0.212..0.90)
        arm_blend = smoothstep(0.15, 0.85, w_arm) * smoothstep(x_sh_t * k0 * 0.70, x_sh_t * k0 * 1.05, abs(x))
        if arm_blend > 1e-4:
            sx = 1.0 if x >= 0.0 else -1.0
            ax = abs(x)
            ax_new = piecewise_linear(ax, ax_src, ax_dst)
            # Align arm centerline vertically to Barbarian z_sh_b (1.1068)
            arm_z_center_src = z_sh_t * k0
            z_arm = z_sh_b + (z - arm_z_center_src)
            # Slightly lower hand grip center slightly toward handslot.r (z=1.049) so weapon sits snugly
            if w_hand > 0.2:
                hm = smoothstep(0.2, 0.9, w_hand)
                z_arm -= 0.022 * hm
            x = x * (1.0 - arm_blend) + (sx * ax_new) * arm_blend
            z_mapped = z_mapped * (1.0 - arm_blend) + z_arm * arm_blend
            # Center arm Y cleanly on y=0.0
            y_arm_center = (arm_tpose["Upper Arm.L"][0].y - y_center_t) * k0
            y = y * (1.0 - arm_blend) + (y - y_arm_center) * arm_blend

        return Vector((x, y, z_mapped))

    for idx, v in enumerate(body.data.vertices):
        v.co = map_point(v.co, orig_body_coords[idx], orig_vert_weights[idx], is_hair=False)
    body.data.update()

    for v in hair.data.vertices:
        v.co = map_point(v.co, v.co, {}, is_hair=True)
    hair.data.update()

    # Exact sole Z=0 clamp
    bmin, bmax = world_bbox_objs([body, hair])
    if abs(bmin.z) > 1e-5:
        for obj in (body, hair):
            for v in obj.data.vertices:
                v.co.z -= bmin.z
            obj.data.update()

    return k0


def split_face_material_and_unmirror_head_uv(body, orig_body_coords):
    """
    Assign material slot 0 = BodyMat, slot 1 = FaceMat.
    Polygons on the Head UV island (all verts have orig z >= 4.40) get FaceMat,
    and their UVs are cleanly unmirrored & scaled to fill [0.04, 0.96] of the 512x512 Face texture
    with the nose centerline (x=0) at u=0.50.
    """
    uv_layer = body.data.uv_layers.active
    head_polys = []
    body_polys = []

    for poly in body.data.polygons:
        zs = [orig_body_coords[vi].z for vi in poly.vertices]
        if min(zs) >= 4.39:
            head_polys.append(poly.index)
            poly.material_index = 1
        else:
            body_polys.append(poly.index)
            poly.material_index = 0

    # Measure original head UV bounds
    us, vs = [], []
    for pi in head_polys:
        for li in body.data.polygons[pi].loop_indices:
            uv = uv_layer.data[li].uv
            us.append(uv.x)
            vs.append(uv.y)
    u_min, u_max = min(us), max(us)
    v_min, v_max = min(vs), max(vs)
    u_span = max(1e-6, u_max - u_min)
    v_span = max(1e-6, v_max - v_min)

    # Unmirror head polygons: character's right (x < 0) -> left half of texture (u < 0.5),
    # character's left (x > 0) -> right half of texture (u > 0.5)
    for pi in head_polys:
        poly = body.data.polygons[pi]
        cx = sum(orig_body_coords[vi].x for vi in poly.vertices) / len(poly.vertices)
        sign = 1.0 if cx >= 0.0 else -1.0
        for li in poly.loop_indices:
            uv = uv_layer.data[li].uv
            un = (uv.x - u_min) / u_span  # 0 at face center, 1 at back of head
            vn = (uv.y - v_min) / v_span  # 0 at neck/chin, 1 at top of head
            uv.x = 0.50 + sign * un * 0.46
            uv.y = 0.04 + vn * 0.92

    body.data.update()
    return head_polys, body_polys


def dilate_texture(img: np.ndarray, mask: np.ndarray, iterations: int = 12):
    """Fill pixels outside UV islands by dilating valid island colors so mipmaps never bleed black."""
    out = img.copy()
    valid = mask.copy()
    for _ in range(iterations):
        # 4-neighbor dilation
        up = np.roll(valid, -1, axis=0)
        dn = np.roll(valid, 1, axis=0)
        lt = np.roll(valid, -1, axis=1)
        rt = np.roll(valid, 1, axis=1)
        grow = (~valid) & (up | dn | lt | rt)
        if not np.any(grow):
            break
        acc = np.zeros_like(out, dtype=np.float32)
        cnt = np.zeros(valid.shape, dtype=np.float32)
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            sv = np.roll(np.roll(valid, dy, axis=0), dx, axis=1)
            si = np.roll(np.roll(out, dy, axis=0), dx, axis=1)
            m = grow & sv
            acc[m] += si[m]
            cnt[m] += 1.0
        nz = grow & (cnt > 0)
        out[nz] = (acc[nz] / cnt[nz, None]).astype(np.uint8)
        valid[nz] = True
    return out


def rasterize_uv_3d_maps(body, orig_body_coords, poly_indices, size: int):
    """
    Rasterize each UV triangle of `poly_indices` into (size x size) buffers storing
    interpolated original Tiby 3D coordinates (X, Y, Z) and a boolean coverage mask.
    """
    uv_layer = body.data.uv_layers.active
    xyz_map = np.zeros((size, size, 3), dtype=np.float32)
    mask = np.zeros((size, size), dtype=bool)

    for pi in poly_indices:
        poly = body.data.polygons[pi]
        loops = list(poly.loop_indices)
        # Fan triangulate polygon
        for k in range(1, len(loops) - 1):
            l0, l1, l2 = loops[0], loops[k], loops[k + 1]
            uv0 = uv_layer.data[l0].uv
            uv1 = uv_layer.data[l1].uv
            uv2 = uv_layer.data[l2].uv
            p0 = orig_body_coords[body.data.loops[l0].vertex_index]
            p1 = orig_body_coords[body.data.loops[l1].vertex_index]
            p2 = orig_body_coords[body.data.loops[l2].vertex_index]

            # Pixel coords (v=0 bottom -> row 0 in Blender image buffer; we work in Blender bottom-up rows!)
            x0, y0 = uv0.x * size, uv0.y * size
            x1, y1 = uv1.x * size, uv1.y * size
            x2, y2 = uv2.x * size, uv2.y * size

            min_x = max(0, int(math.floor(min(x0, x1, x2))) - 1)
            max_x = min(size - 1, int(math.ceil(max(x0, x1, x2))) + 1)
            min_y = max(0, int(math.floor(min(y0, y1, y2))) - 1)
            max_y = min(size - 1, int(math.ceil(max(y0, y1, y2))) + 1)
            if min_x > max_x or min_y > max_y:
                continue

            denom = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
            if abs(denom) < 1e-8:
                continue

            xs = np.arange(min_x, max_x + 1, dtype=np.float32) + 0.5
            ys = np.arange(min_y, max_y + 1, dtype=np.float32) + 0.5
            gx, gy = np.meshgrid(xs, ys)

            w0 = ((y1 - y2) * (gx - x2) + (x2 - x1) * (gy - y2)) / denom
            w1 = ((y2 - y0) * (gx - x2) + (x0 - x2) * (gy - y2)) / denom
            w2 = 1.0 - w0 - w1

            inside = (w0 >= -0.002) & (w1 >= -0.002) & (w2 >= -0.002)
            if not np.any(inside):
                continue

            sub_mask = mask[min_y : max_y + 1, min_x : max_x + 1]
            sub_xyz = xyz_map[min_y : max_y + 1, min_x : max_x + 1]

            sub_xyz[inside, 0] = w0[inside] * p0.x + w1[inside] * p1.x + w2[inside] * p2.x
            sub_xyz[inside, 1] = w0[inside] * p0.y + w1[inside] * p1.y + w2[inside] * p2.y
            sub_xyz[inside, 2] = w0[inside] * p0.z + w1[inside] * p1.z + w2[inside] * p2.z
            sub_mask[inside] = True

    return xyz_map, mask


def paint_body_texture(body, orig_body_coords, body_polys, palette: dict, size: int = 1024):
    """
    Paint flat concept-art outfit colors (zero baked shading!) directly from Tiby's exact 3D coordinates.
    Covers: vest, undershirt collar & short sleeves, belt + bone buckle, shorts, bare knees/arms/hands,
    wrist bracers, leather boots + cuff + sole.
    """
    xyz, mask = rasterize_uv_3d_maps(body, orig_body_coords, body_polys, size)
    X, Y, Z = xyz[:, :, 0], xyz[:, :, 1], xyz[:, :, 2]
    ax = np.abs(X)

    img = np.zeros((size, size, 3), dtype=np.uint8)
    img[:, :] = palette["skin"]

    # Default torso/arm/leg regions by exact 3D coordinates in original Tiby space:
    # 1. Torso vest (|x| <= 0.72, z in [2.12, 4.22])
    in_torso = (ax <= 0.72) & (Z >= 1.80) & (Z <= 4.46)
    img[mask & in_torso & (Z >= 2.12) & (Z <= 4.24)] = palette["vest"]

    # Undershirt neckline / V-collar at top of torso (z in [3.95, 4.26], |x| < 0.34)
    collar = in_torso & (
        ((Z >= 4.02) & (Z <= 4.26) & (ax <= 0.36))
        | ((Y < -0.05) & (Z >= 3.74) & (Z <= 4.10) & (ax <= 0.14 * (1.0 - (4.02 - Z) / 0.35)))
    )
    img[mask & collar] = palette["shirt"]

    # Neck skin above collar (z > 4.22)
    img[mask & in_torso & (Z > 4.22)] = palette["skin"]

    # Vest bottom trim border (subtle flat darker line for crisp tunic edge at z in [2.10, 2.20])
    img[mask & in_torso & (Z >= 2.10) & (Z < 2.20)] = palette["vest_trim"]

    # Waist belt (z in [2.56, 2.94])
    belt = in_torso & (Z >= 2.56) & (Z <= 2.94)
    img[mask & belt] = palette["belt"]
    # Belt top/bottom crisp flat edge
    img[mask & in_torso & (((Z >= 2.53) & (Z < 2.57)) | ((Z > 2.93) & (Z <= 2.97)))] = palette["buckle_border"]

    # Front bone belt buckle (y < -0.1, |x| <= 0.21, z in [2.52, 2.98])
    buckle_outer = in_torso & (Y < -0.10) & (ax <= 0.21) & (Z >= 2.52) & (Z <= 2.98)
    buckle_inner = in_torso & (Y < -0.10) & (ax <= 0.17) & (Z >= 2.57) & (Z <= 2.93)
    buckle_hole = in_torso & (Y < -0.10) & (ax <= 0.08) & (Z >= 2.66) & (Z <= 2.84)
    img[mask & buckle_outer] = palette["buckle_border"]
    img[mask & buckle_inner] = palette["buckle"]
    img[mask & buckle_hole] = palette["belt"]

    # Shorts (lower pelvis + upper thighs: z in [1.46, 2.12], |x| <= 0.72)
    shorts = (ax <= 0.72) & (Z >= 1.46) & (Z < 2.12)
    img[mask & shorts] = palette["shorts"]

    # Bare knees / thighs (or leggings for female survivor_female_v1)
    knee_col = palette.get("leggings", palette["skin"])
    img[mask & (ax <= 0.72) & (Z >= 0.96) & (Z < 1.46)] = knee_col

    # Leather boots (z in [0.08, 0.98], |x| <= 0.76)
    img[mask & (ax <= 0.76) & (Z >= 0.08) & (Z < 0.98)] = palette["boot"]
    # Boot folded cuff (z in [0.74, 0.98]) + crisp flat cuff seam line
    img[mask & (ax <= 0.76) & (Z >= 0.74) & (Z < 0.98)] = palette["boot_cuff"]
    img[mask & (ax <= 0.76) & (Z >= 0.71) & (Z < 0.75)] = palette["sole"]

    # Boot soles (z < 0.14)
    img[mask & (ax <= 0.76) & (Z < 0.14)] = palette["sole"]

    # Short sleeves (upper arm near shoulder: 0.62 <= |x| <= 1.15, z in [3.35, 4.25])
    sleeve = (ax >= 0.62) & (ax <= 1.16) & (Z >= 3.35) & (Z <= 4.26)
    img[mask & sleeve] = palette["shirt"]

    # Bare mid-arm (1.16 < |x| < 1.46, z in [3.15, 4.00]) -> skin
    img[mask & (ax > 1.16) & (ax < 1.46) & (Z >= 3.15) & (Z <= 4.00)] = palette["skin"]

    # Leather wrist bracers (1.46 <= |x| <= 2.04, z in [3.10, 3.85])
    bracer = (ax >= 1.46) & (ax <= 2.04) & (Z >= 3.10) & (Z <= 3.85)
    img[mask & bracer] = palette["bracer"]
    # Crisp bracer rim
    img[mask & (((ax >= 1.44) & (ax < 1.49)) | ((ax > 2.00) & (ax <= 2.05))) & (Z >= 3.10) & (Z <= 3.85)] = palette["sole"]

    # Hands (|x| > 2.04) -> skin
    img[mask & (ax > 2.04) & (Z >= 2.90) & (Z <= 3.70)] = palette["skin"]

    # Dilate outside UV islands to prevent black seam bleeding
    img = dilate_texture(img, mask, iterations=14)
    return img


def paint_face_texture(body, orig_body_coords, head_polys, palette: dict, size: int = 512):
    """
    Paint crisp, bold, unshaded 2D SD anime face onto 512x512 texture using exact 3D head coordinates.
    Eyes are large, high-contrast, and clearly visible from a 50-deg top-down mobile camera!
    """
    xyz, mask = rasterize_uv_3d_maps(body, orig_body_coords, head_polys, size)
    X, Y, Z = xyz[:, :, 0], xyz[:, :, 1], xyz[:, :, 2]

    img = np.zeros((size, size, 3), dtype=np.float32)
    img[:, :] = palette["skin"]

    # Front face mask (only draw facial features on front hemisphere y < -0.45)
    front = mask & (Y < -0.45)

    def blend(color, alpha):
        a = np.clip(alpha, 0.0, 1.0) * front.astype(np.float32)
        for c in range(3):
            img[:, :, c] = img[:, :, c] * (1.0 - a) + color[c] * a

    # Draw symmetric LEFT & RIGHT eyes (in original Tiby 3D units: head front x in [-1.0, 1.0], z in [4.5, 6.7])
    # Eye center: |x| = 0.42, z = 5.42 (large, bold & readable even at 50-deg top-down mobile camera!)
    eye_cx = 0.42
    eye_cz = 5.42
    eye_rx = 0.245
    eye_rz = 0.210

    for sx in (-1.0, 1.0):
        # Local eye coordinates (ex > 0 toward outer temple, ez > 0 upward)
        ex = (X - sx * eye_cx) * sx
        ez = Z - eye_cz

        # Slight anime almond shape: slightly flatter bottom, bold arched top lash
        d_eye = np.sqrt((ex / eye_rx) ** 2 + (ez / eye_rz) ** 2)

        # 1. White sclera (clean almond)
        sclera_a = 1.0 - np.clip((d_eye - 0.94) / 0.08, 0.0, 1.0)
        blend(palette["eye_white"], sclera_a)

        # 2. Big dark brown iris (slightly shifted inward/center for lively gaze)
        iris_dx = (ex + 0.025) / 0.155
        iris_dz = (ez + 0.005) / 0.175
        d_iris = np.sqrt(iris_dx ** 2 + iris_dz ** 2)
        iris_a = (1.0 - np.clip((d_iris - 0.95) / 0.08, 0.0, 1.0)) * sclera_a
        blend(palette["eye_iris"], iris_a)

        # 3. Dark pupil inside iris
        d_pupil = np.sqrt(((ex + 0.025) / 0.082) ** 2 + ((ez + 0.005) / 0.095) ** 2)
        pupil_a = (1.0 - np.clip((d_pupil - 0.90) / 0.12, 0.0, 1.0)) * iris_a
        blend(palette["eye_pupil"], pupil_a)

        # 4. Crisp white catchlights (BOTH shifted top-left in world X so light direction is consistent!)
        hl1_dx = (X - (sx * eye_cx - 0.055)) / 0.050
        hl1_dz = (Z - (eye_cz + 0.058)) / 0.052
        hl1_a = (1.0 - np.clip((np.sqrt(hl1_dx ** 2 + hl1_dz ** 2) - 0.85) / 0.18, 0.0, 1.0)) * iris_a
        blend(palette["eye_white"], hl1_a)

        hl2_dx = (X - (sx * eye_cx + 0.048)) / 0.028
        hl2_dz = (Z - (eye_cz - 0.052)) / 0.028
        hl2_a = (1.0 - np.clip((np.sqrt(hl2_dx ** 2 + hl2_dz ** 2) - 0.85) / 0.22, 0.0, 1.0)) * iris_a
        blend(palette["eye_white"], hl2_a)

        # 5. Thick bold upper eyelash outline (crucial for 50-deg quarter-view readability!)
        lash_outer = 1.0 - np.clip((d_eye - 1.18) / 0.07, 0.0, 1.0)
        lash_inner = np.clip((d_eye - 0.84) / 0.06, 0.0, 1.0)
        lash_vert = np.clip((ez + 0.06) / 0.10, 0.0, 1.0)
        top_thick = 1.0 - np.clip((np.sqrt((ex / (eye_rx * 1.12)) ** 2 + ((ez - 0.035) / (eye_rz * 1.12)) ** 2) - 1.05) / 0.07, 0.0, 1.0)
        upper_lash_a = np.maximum(lash_outer * lash_inner * lash_vert, top_thick * lash_inner * np.clip((ez - 0.01) / 0.06, 0.0, 1.0))
        blend(palette["eye_outline"], upper_lash_a)

        # Thin crisp lower lash line
        low_lash_a = (
            (1.0 - np.clip((d_eye - 1.05) / 0.06, 0.0, 1.0))
            * np.clip((d_eye - 0.92) / 0.05, 0.0, 1.0)
            * np.clip((-ez - 0.04) / 0.08, 0.0, 1.0)
        ) * 0.75
        blend(palette["eye_outline"], low_lash_a)

        # 6. Bold expressive eyebrow above eye (slightly angled down toward center, like survivor_male_v1)
        bx = ex / 0.26
        brow_z_center = 5.78 + 0.065 * bx - 0.045 * (bx ** 2)
        brow_half_thick = 0.050 * (1.0 - 0.28 * np.clip(bx, 0.0, 1.0))
        brow_x_mask = (1.0 - np.clip((np.abs(ex) - 0.24) / 0.04, 0.0, 1.0))
        brow_z_mask = 1.0 - np.clip((np.abs(Z - brow_z_center) - brow_half_thick) / 0.018, 0.0, 1.0)
        blend(palette["brow"], brow_x_mask * brow_z_mask)

    # 7. Crisp small anime nose mark (x ≈ 0, z ≈ 5.14)
    d_nose = np.sqrt((X / 0.055) ** 2 + ((Z - 5.14) / 0.022) ** 2)
    nose_a = (1.0 - np.clip((d_nose - 0.85) / 0.25, 0.0, 1.0)) * 0.85
    blend(palette["nose"], nose_a)

    # 8. Determined clean mouth line (x in [-0.14, 0.14], z ≈ 4.92)
    mouth_z = 4.92 - 0.012 * ((X / 0.14) ** 2)
    mouth_x_mask = 1.0 - np.clip((np.abs(X) - 0.13) / 0.025, 0.0, 1.0)
    mouth_z_mask = 1.0 - np.clip((np.abs(Z - mouth_z) - 0.018) / 0.010, 0.0, 1.0)
    blend(palette["mouth"], mouth_x_mask * mouth_z_mask * 0.90)

    out = np.clip(img, 0, 255).astype(np.uint8)
    out = dilate_texture(out, mask, iterations=12)
    return out


def write_rgb_png(path: str, img_bottom_up_u8: np.ndarray):
    """Write bottom-up HxWx3 uint8 sRGB array as a standard top-down 8-bit RGB PNG."""
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    top_down = np.ascontiguousarray(img_bottom_up_u8[::-1, :, :])
    h, w, _ = top_down.shape
    raw = bytearray()
    for y in range(h):
        raw.append(0)  # filter type 0 (None)
        raw.extend(top_down[y].tobytes())

    def chunk(tag: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(bytes(raw), 6)) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)


def make_blender_image_from_uint8(name: str, img_u8: np.ndarray, save_path: str = ""):
    """Write exact sRGB PNG via stdlib zlib, then load & pack into Blender."""
    if not save_path:
        import tempfile
        save_path = os.path.join(tempfile.gettempdir(), f"{name}.png")
    write_rgb_png(save_path, img_u8)
    bl_img = bpy.data.images.load(save_path, check_existing=False)
    bl_img.name = name
    bl_img.colorspace_settings.name = "sRGB"
    bl_img.pack()
    return bl_img


def make_flat_textured_material(name: str, bl_img):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bl_img
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = 0.85
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.15
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def make_flat_solid_material(name: str, rgb_255):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = srgb_to_linear_rgb(rgb_255)
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = 0.85
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.15
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def skin_body_and_hair_to_barbarian(body, hair, arm, orig_body_coords, orig_vert_weights, barb_bones):
    """
    Bind `body` and `hair` to Barbarian's UNMOVED 41-bone armature.
    - `hair`: 100% rigid weight on `head` bone.
    - `body`: Automatic heat weights on clean watertight manifold + anatomical isolation
      (head rigid, L/R legs isolated, no arm bleed into shorts/torso, clean foot/toe split).
    """
    for b in arm.data.bones:
        b.use_deform = b.name in DEFORM_BONES

    # 1. Hair -> 100% head bone
    hair.vertex_groups.clear()
    vg_hair_head = hair.vertex_groups.new(name="head")
    vg_hair_head.add(list(range(len(hair.data.vertices))), 1.0, "REPLACE")
    bpy.ops.object.select_all(action="DESELECT")
    hair.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE")

    # 2. Body -> ARMATURE_AUTO (succeeds cleanly on Tiby's watertight 0-duplicate manifold!)
    body.vertex_groups.clear()
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")

    # Ensure all deform vertex groups exist
    for bname in DEFORM_BONES:
        if bname not in body.vertex_groups:
            body.vertex_groups.new(name=bname)

    # Check if any vertex got 0 weight
    zero_verts = 0
    for v in body.data.vertices:
        if sum(g.weight for g in v.groups) < 1e-6:
            zero_verts += 1

    # Anatomical cleanup using Tiby's exact original part membership + Barbarian bone geometry
    vg_idx = {vg.name: vg.index for vg in body.vertex_groups}
    arm_l = {vg_idx[n] for n in ("upperarm.l", "lowerarm.l", "wrist.l", "hand.l")}
    arm_r = {vg_idx[n] for n in ("upperarm.r", "lowerarm.r", "wrist.r", "hand.r")}
    leg_l = {vg_idx[n] for n in ("upperleg.l", "lowerleg.l", "foot.l", "toes.l")}
    leg_r = {vg_idx[n] for n in ("upperleg.r", "lowerleg.r", "foot.r", "toes.r")}
    trunk = {vg_idx[n] for n in ("hips", "spine", "chest", "head")}
    head_vg = body.vertex_groups["head"]
    chest_vg = body.vertex_groups["chest"]

    z_head = barb_bones["head"]["head"].z
    z_hip = barb_bones["upperleg.l"]["head"].z
    z_ank = barb_bones["foot.l"]["head"].z

    protected_head = set()
    left_leg_verts = set()
    right_leg_verts = set()
    left_arm_verts = set()
    right_arm_verts = set()

    for idx, v in enumerate(body.data.vertices):
        p = v.co
        p0 = orig_body_coords[idx]
        wd = orig_vert_weights[idx]

        # Rigid head (above neck seam)
        if p0.z >= 4.44 or (wd.get("Head", 0.0) > 0.85 and p.z > z_head):
            for g in list(v.groups):
                if g.group != head_vg.index:
                    body.vertex_groups[g.group].remove([idx])
            head_vg.add([idx], 1.0, "REPLACE")
            protected_head.add(idx)
            continue

        # Smooth neck transition (4.22 <= p0.z < 4.44)
        if p0.z >= 4.22 and abs(p0.x) < 0.35:
            t = clamp((p0.z - 4.22) / 0.22, 0.0, 1.0)
            for g in list(v.groups):
                if g.group not in (head_vg.index, chest_vg.index):
                    body.vertex_groups[g.group].remove([idx])
            head_vg.add([idx], t, "REPLACE")
            chest_vg.add([idx], 1.0 - t, "REPLACE")
            continue

        # Never let head pull shoulders/arms/chest
        if p.z < z_head - 0.04:
            head_vg.remove([idx])

        # Pure arm vertices (past shoulder)
        w_al = wd.get("Upper Arm.L", 0.0) + wd.get("Lower Arm.L", 0.0) + wd.get("Hand.L", 0.0)
        w_ar = wd.get("Upper Arm.R", 0.0) + wd.get("Lower Arm.R", 0.0) + wd.get("Hand.R", 0.0)
        if w_al > 0.85 and p.x > 0.28:
            left_arm_verts.add(idx)
            for gi in trunk | arm_r | leg_l | leg_r:
                body.vertex_groups[gi].remove([idx])
        elif w_ar > 0.85 and p.x < -0.28:
            right_arm_verts.add(idx)
            for gi in trunk | arm_l | leg_l | leg_r:
                body.vertex_groups[gi].remove([idx])

        # Never let arms pull torso/shorts below armpit
        if p.z < z_head - 0.26 and w_al < 0.15 and w_ar < 0.15:
            for gi in arm_l | arm_r:
                body.vertex_groups[gi].remove([idx])

        # Isolate L/R legs below hip
        if p.z < z_hip + 0.02:
            for gi in arm_l | arm_r:
                body.vertex_groups[gi].remove([idx])
            if p.x > 0.015:
                left_leg_verts.add(idx)
                for gi in leg_r:
                    body.vertex_groups[gi].remove([idx])
            elif p.x < -0.015:
                right_leg_verts.add(idx)
                for gi in leg_l:
                    body.vertex_groups[gi].remove([idx])

        # Clean foot vs toes split under ankle
        if p.z < z_ank - 0.01:
            side = ".l" if p.x >= 0.0 else ".r"
            f_vg = body.vertex_groups["foot" + side]
            t_vg = body.vertex_groups["toes" + side]
            if p.y < -0.105:
                for g in list(v.groups):
                    if g.group != t_vg.index:
                        body.vertex_groups[g.group].remove([idx])
                t_vg.add([idx], 1.0, "REPLACE")
            elif p.y > -0.045:
                t_vg.remove([idx])

    # Gentle smooth pass on weights
    set_active_object(body)
    bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
    bpy.ops.object.vertex_group_smooth(group_select_mode="ALL", factor=0.30, repeat=2, expand=0.0)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Re-enforce hard anatomical barriers after smooth
    for idx in protected_head:
        v = body.data.vertices[idx]
        for g in list(v.groups):
            if g.group != head_vg.index:
                body.vertex_groups[g.group].remove([idx])
        head_vg.add([idx], 1.0, "REPLACE")
    for idx in left_leg_verts:
        for gi in leg_r | arm_l | arm_r:
            body.vertex_groups[gi].remove([idx])
    for idx in right_leg_verts:
        for gi in leg_l | arm_l | arm_r:
            body.vertex_groups[gi].remove([idx])
    for idx in left_arm_verts:
        for gi in arm_r | leg_l | leg_r:
            body.vertex_groups[gi].remove([idx])
    for idx in right_arm_verts:
        for gi in arm_l | leg_l | leg_r:
            body.vertex_groups[gi].remove([idx])

    set_active_object(body)
    bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Restore use_deform=True on all 41 bones so GLB exports all 41 joints in skin
    for b in arm.data.bones:
        b.use_deform = True

    return zero_verts


def reorder_all_glb_skins(glb_path: str, target_joint_names: list):
    """
    Reorder EVERY skin's joints[], inverseBindMatrices, and every skinned mesh primitive's
    JOINTS_0 / JOINTS_1 to match Barbarian.glb's exact 41-joint order.
    """
    with open(glb_path, "rb") as f:
        magic, version, total_len = struct.unpack("<4sII", f.read(12))
        j_len, j_type = struct.unpack("<I4s", f.read(8))
        j_bytes = f.read(j_len)
        b_len, b_type = struct.unpack("<I4s", f.read(8))
        b_bytes = bytearray(f.read(b_len))

    gltf = json.loads(j_bytes.decode("utf-8"))
    nodes = gltf["nodes"]
    buffer_views = gltf["bufferViews"]
    accessors = gltf["accessors"]

    # Map each skin index -> inv_perm
    skin_inv_perms = {}
    for si, skin in enumerate(gltf.get("skins", [])):
        old_joints = skin["joints"]
        old_names = [nodes[j]["name"] for j in old_joints]
        if old_names == target_joint_names:
            continue
        name_to_old_pos = {name: idx for idx, name in enumerate(old_names)}
        perm = [name_to_old_pos[name] for name in target_joint_names]
        inv_perm = [0] * len(perm)
        for new_i, old_i in enumerate(perm):
            inv_perm[old_i] = new_i
        skin_inv_perms[si] = inv_perm

        # 1. Reorder joints
        skin["joints"] = [old_joints[old_i] for old_i in perm]

        # 2. Reorder inverseBindMatrices
        acc_ibm = accessors[skin["inverseBindMatrices"]]
        bv_ibm = buffer_views[acc_ibm["bufferView"]]
        ibm_off = bv_ibm.get("byteOffset", 0) + acc_ibm.get("byteOffset", 0)
        old_ibm = bytes(b_bytes[ibm_off : ibm_off + len(perm) * 64])
        for new_i, old_i in enumerate(perm):
            b_bytes[ibm_off + new_i * 64 : ibm_off + (new_i + 1) * 64] = old_ibm[
                old_i * 64 : (old_i + 1) * 64
            ]

    # 3. Remap JOINTS_0 / JOINTS_1 for each mesh node using its assigned skin
    remapped_accessors = set()
    for node in nodes:
        if "mesh" not in node or "skin" not in node:
            continue
        si = node["skin"]
        if si not in skin_inv_perms:
            continue
        inv_perm = skin_inv_perms[si]
        mesh = gltf["meshes"][node["mesh"]]
        for prim in mesh.get("primitives", []):
            for attr_name in ("JOINTS_0", "JOINTS_1"):
                if attr_name not in prim.get("attributes", {}):
                    continue
                acc_idx = prim["attributes"][attr_name]
                if acc_idx in remapped_accessors:
                    continue
                remapped_accessors.add(acc_idx)
                acc = accessors[acc_idx]
                bv = buffer_views[acc["bufferView"]]
                comp_type = acc["componentType"]
                count = acc["count"]
                elem_size = 1 if comp_type == 5121 else 2 if comp_type == 5123 else None
                if elem_size is None:
                    raise RuntimeError(f"Unsupported {attr_name} componentType={comp_type}")
                fmt = "<4B" if comp_type == 5121 else "<4H"
                stride = bv.get("byteStride") or (4 * elem_size)
                base_off = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
                for vi in range(count):
                    off = base_off + vi * stride
                    j0, j1, j2, j3 = struct.unpack_from(fmt, b_bytes, off)
                    struct.pack_into(
                        fmt, b_bytes, off, inv_perm[j0], inv_perm[j1], inv_perm[j2], inv_perm[j3]
                    )

    new_j = json.dumps(gltf, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
    while len(new_j) % 4 != 0:
        new_j += b" "
    while len(b_bytes) % 4 != 0:
        b_bytes.append(0)
    new_total = 12 + 8 + len(new_j) + 8 + len(b_bytes)
    with open(glb_path, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, new_total))
        f.write(struct.pack("<I4s", len(new_j), b"JSON"))
        f.write(new_j)
        f.write(struct.pack("<I4s", len(b_bytes), b"BIN\x00"))
        f.write(b_bytes)


def main():
    args = parse_args()
    palette = PALETTE_MALE if args.gender == "male" else PALETTE_FEMALE

    bpy.ops.wm.read_factory_settings(use_empty=True)

    # 1. Import Barbarian.glb (READ-ONLY reference for 41 bones + 76 animations + 1H_Axe)
    bpy.ops.import_scene.gltf(filepath=args.barbarian)
    arm = bpy.data.objects.get("Rig")
    if arm is None or arm.type != "ARMATURE":
        raise RuntimeError("Armature 'Rig' not found in Barbarian.glb")

    if arm.animation_data:
        arm.animation_data.action = None
        for tr in arm.animation_data.nla_tracks:
            tr.mute = True
    set_active_object(arm)
    bpy.ops.object.mode_set(mode="POSE")
    reset_pose_bones(arm)
    bpy.context.view_layer.update()

    # Record Barbarian's EXACT 41 bone positions & order (we will NOT move any joint!)
    bpy.ops.object.mode_set(mode="EDIT")
    orig_bone_order = [b.name for b in arm.data.edit_bones]
    barb_bones = {}
    for b in arm.data.edit_bones:
        barb_bones[b.name] = {
            "parent": b.parent.name if b.parent else None,
            "head": b.head.copy(),
            "tail": b.tail.copy(),
        }
    bpy.ops.object.mode_set(mode="OBJECT")

    # Delete unwanted KayKit body/armor/prop meshes (keep ONLY 1H_Axe under handslot.r)
    deleted_meshes = []
    for mname in KAYKIT_DELETE_MESHES:
        o = bpy.data.objects.get(mname)
        if o is not None:
            deleted_meshes.append(mname)
            bpy.data.objects.remove(o, do_unlink=True)

    axe_obj = bpy.data.objects.get("1H_Axe")
    if axe_obj is None:
        raise RuntimeError("1H_Axe not found in Barbarian.glb")

    # Purge unused KayKit materials/images/meshes
    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat, do_unlink=True)
    for img in list(bpy.data.images):
        bpy.data.images.remove(img, do_unlink=True)

    # 2. Load Tiby mesh ONLY (pose arms to T-pose with Tiby's rig, then discard Tiby's 25 bones & IK)
    body, hair, orig_body_coords, orig_hair_coords, orig_vert_weights, arm_pose_orig, arm_tpose = (
        load_and_prepare_tiby(args.tiby)
    )
    body.name = args.name
    hair.name = "Hair"

    # 3. Lift/trim front bangs on Hair so eyes are clearly visible in 50-deg game camera
    adjust_front_bangs_for_quarter_view(hair, orig_hair_coords, args.gender)

    # 4. Fit Tiby body + Hair smoothly to Barbarian's UNMOVED 41-bone rest pose (0 joints moved!)
    k0 = fit_tiby_mesh_to_barbarian_bones(
        body, hair, orig_body_coords, orig_vert_weights, arm_pose_orig, arm_tpose, barb_bones
    )

    # 5. Split Body/Face UVs & paint flat concept-art textures (0 baked shading!)
    head_polys, body_polys = split_face_material_and_unmirror_head_uv(body, orig_body_coords)

    body_u8 = paint_body_texture(body, orig_body_coords, body_polys, palette, size=1024)
    face_u8 = paint_face_texture(body, orig_body_coords, head_polys, palette, size=512)

    body_tex_path = os.path.join(args.tex_dir, f"{args.name}_body_tex.png") if args.tex_dir else ""
    face_tex_path = os.path.join(args.tex_dir, f"{args.name}_face_tex.png") if args.tex_dir else ""
    img_body = make_blender_image_from_uint8(f"{args.name}_BodyTex", body_u8, body_tex_path)
    img_face = make_blender_image_from_uint8(f"{args.name}_FaceTex", face_u8, face_tex_path)

    # Exactly 3 materials total (BodyMat, FaceMat, HairMat; 1H_Axe reuses HairMat so total <= 3!)
    mat_body = make_flat_textured_material("BodyMat", img_body)
    mat_face = make_flat_textured_material("FaceMat", img_face)
    mat_hair = make_flat_solid_material("HairMat", palette["hair"])

    body.data.materials.clear()
    body.data.materials.append(mat_body)
    body.data.materials.append(mat_face)
    # Assign material indices AFTER appending slots so clear() doesn't reset them!
    head_poly_set = set(head_polys)
    for poly in body.data.polygons:
        poly.material_index = 1 if poly.index in head_poly_set else 0
    body.data.update()

    hair.data.materials.clear()
    hair.data.materials.append(mat_hair)

    axe_obj.data.materials.clear()
    axe_obj.data.materials.append(mat_hair)

    # Remove old unused Tiby materials so only our 3 materials remain
    keep_mats = {mat_body, mat_face, mat_hair}
    for m in list(bpy.data.materials):
        if m not in keep_mats:
            bpy.data.materials.remove(m, do_unlink=True)

    # 7. Enforce smooth averaged vertex normals across UV seams (for toon outline)
    enforce_smooth_normals(body)
    enforce_smooth_normals(hair)

    # 8. Skin body + Hair onto Barbarian's UNMOVED 41-bone Rig
    zero_verts = skin_body_and_hair_to_barbarian(
        body, hair, arm, orig_body_coords, orig_vert_weights, barb_bones
    )

    # 9. Apply uniform scale on Rig root ONLY so world height = target_height (1.65m),
    # keeping ALL 41 bone local positions & ALL 76 animation translation keys 100% untouched!
    bmin_local, bmax_local = world_bbox_objs([body, hair])
    h_local = bmax_local.z - bmin_local.z
    rig_scale = args.target_height / max(1e-6, h_local)
    arm.scale = (rig_scale, rig_scale, rig_scale)
    bpy.context.view_layer.update()

    # Unmute NLA tracks before export
    if arm.animation_data:
        for tr in arm.animation_data.nla_tracks:
            tr.mute = False

    # Measure final world height
    bmin_world, bmax_world = world_bbox_objs([body, hair])
    final_height = bmax_world.z - bmin_world.z
    head_z_world = (arm.matrix_world @ barb_bones["head"]["head"]).z
    head_ratio = final_height / max(1e-6, bmax_world.z - head_z_world)

    # 10. Export GLB (selecting ONLY Rig, body, Hair, 1H_Axe; excludes Icosphere)
    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    body.select_set(True)
    hair.select_set(True)
    axe_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm

    bpy.ops.export_scene.gltf(
        filepath=args.output,
        use_selection=True,
        export_format="GLB",
        export_yup=True,
        export_skins=True,
        export_def_bones=False,
        export_animations=True,
        export_animation_mode="ACTIONS",
        export_materials="EXPORT",
        export_image_format="AUTO",
        export_normals=True,
        export_tangents=False,
    )

    # 11. Reorder EVERY skin's joints + IBM + JOINTS_0 to match Barbarian.glb 41/41
    reorder_all_glb_skins(args.output, orig_bone_order)

    body_tris = count_tris(body)
    hair_tris = count_tris(hair)
    axe_tris = count_tris(axe_obj)
    stats = {
        "name": args.name,
        "gender": args.gender,
        "output_glb": args.output,
        "joints_moved_count": 0,
        "joints_moved_detail": "없음 (Barbarian 41개 관절 0.0 cm 이동 — Rig 루트 균일 스케일만 적용)",
        "rig_root_scale": round(rig_scale, 5),
        "local_height_m": round(h_local, 4),
        "world_height_m": round(final_height, 4),
        "world_z_min_m": round(bmin_world.z, 5),
        "world_z_max_m": round(bmax_world.z, 4),
        "head_ratio": round(head_ratio, 2),
        "body_tris": body_tris,
        "hair_tris": hair_tris,
        "character_total_tris": body_tris + hair_tris,
        "axe_tris": axe_tris,
        "material_count": len(bpy.data.materials),
        "material_names": [m.name for m in bpy.data.materials],
        "image_count": len(bpy.data.images),
        "images": [{"name": im.name, "size": list(im.size)} for im in bpy.data.images],
        "bone_count": len(orig_bone_order),
        "action_count": len(bpy.data.actions),
        "zero_weight_verts_before_clean": zero_verts,
        "deleted_meshes": deleted_meshes,
        "kept_mount": "1H_Axe",
        "glb_size_bytes": os.path.getsize(args.output),
    }
    print("STAGE2_STATS_JSON=" + json.dumps(stats, ensure_ascii=False))
    if args.report_json:
        os.makedirs(os.path.dirname(os.path.abspath(args.report_json)), exist_ok=True)
        with open(args.report_json, "w", encoding="utf-8") as f:
            json.dump(stats, f, indent=2, ensure_ascii=False)


if __name__ == "__main__":
    main()
