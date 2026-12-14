"""
Rig a static TRELLIS.2 character GLB onto KayKit Barbarian's 41-bone armature and 76 animations.

Usage (Blender 5.3.1 headless):
    blender.exe -b --python rig_character.py -- \
        --barbarian path/to/Barbarian.glb \
        --character path/to/survivor_male_v1.glb \
        --name survivor_male_v1 \
        --output path/to/survivor_male_v1_rigged.glb \
        --rot-z 0.0 \
        --report-json path/to/stats.json
"""

import argparse
import json
import math
import os
import struct
import sys

import bpy
import bmesh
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

BARBARIAN_BODY_MESHES = [
    "Barbarian_ArmLeft",
    "Barbarian_ArmRight",
    "Barbarian_Body",
    "Barbarian_Head",
    "Barbarian_LegLeft",
    "Barbarian_LegRight",
]


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--barbarian", required=True, help="Reference Barbarian.glb path")
    p.add_argument("--character", required=True, help="Input static character GLB path")
    p.add_argument("--name", required=True, help="Character mesh & output name")
    p.add_argument("--output", required=True, help="Output rigged GLB path")
    p.add_argument("--rot-z", type=float, default=0.0, help="Extra Z rotation (deg) for input mesh")
    p.add_argument("--report-json", default="", help="Optional JSON stats path")
    return p.parse_args(argv)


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


def set_active_object(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def reset_pose_bones(arm):
    for pb in arm.pose.bones:
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = Vector((1.0, 1.0, 1.0))


def replace_axe_material(axe_obj):
    mat = bpy.data.materials.new(name="AxeMountMat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (0.35, 0.30, 0.25, 1.0)
    bsdf.inputs["Metallic"].default_value = 0.2
    bsdf.inputs["Roughness"].default_value = 0.75
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    axe_obj.data.materials.clear()
    axe_obj.data.materials.append(mat)
    return mat


def measure_a_pose_landmarks(mesh_obj):
    """Estimate symmetric A-pose joint positions directly from scaled character vertices."""
    pts = [mesh_obj.matrix_world @ v.co for v in mesh_obj.data.vertices]
    h = max(p.z for p in pts)

    def avg_pt(filt, default):
        sub = [p for p in pts if filt(p)]
        if not sub:
            return Vector(default)
        return sum(sub, Vector((0.0, 0.0, 0.0))) / len(sub)

    torso_pts = [p for p in pts if abs(p.x) < 0.18 and 0.68 < p.z < 1.44]
    y_torso = sum(p.y for p in torso_pts) / len(torso_pts) if torso_pts else 0.0
    y_torso = max(-0.01, min(0.02, y_torso))

    sh_l = avg_pt(lambda p: 0.21 <= p.x <= 0.27 and 1.18 <= p.z <= 1.45, (0.24, 0.02, 1.32))
    sh_l.y = max(-0.01, min(0.03, sh_l.y))
    el_l = avg_pt(lambda p: 0.43 <= p.x <= 0.49 and 0.90 <= p.z <= 1.40, (0.46, 0.05, 1.19))
    wr_l = avg_pt(lambda p: 0.61 <= p.x <= 0.66 and 0.75 <= p.z <= 1.25, (0.64, -0.04, 1.01))
    hd_l = avg_pt(lambda p: 0.66 <= p.x <= 0.71 and 0.75 <= p.z <= 1.15, (0.68, -0.04, 0.96))
    ft_l = avg_pt(lambda p: p.x >= 0.73 and 0.75 <= p.z <= 1.10, (0.76, -0.05, 0.87))

    hip_l = avg_pt(lambda p: 0.06 <= p.x <= 0.28 and 0.63 <= p.z <= 0.73, (0.17, 0.01, 0.68))
    knee_l = avg_pt(lambda p: 0.08 <= p.x <= 0.34 and 0.38 <= p.z <= 0.46, (0.20, 0.04, 0.42))
    ank_l = avg_pt(lambda p: 0.10 <= p.x <= 0.34 and 0.13 <= p.z <= 0.20, (0.24, 0.04, 0.16))
    foot_pts = [p for p in pts if p.x > 0.05 and p.z < 0.09]
    y_toe = min(p.y for p in foot_pts) if foot_pts else -0.22
    x_foot = ank_l.x + 0.015

    head_top = min(h * 0.93, 2.02)

    def mir(v):
        return Vector((-v.x, v.y, v.z))

    return {
        "hips": (Vector((0.0, y_torso, hip_l.z)), Vector((0.0, y_torso, hip_l.z + 0.20))),
        "spine": (Vector((0.0, y_torso, hip_l.z + 0.20)), Vector((0.0, y_torso + 0.01, 1.14))),
        "chest": (Vector((0.0, y_torso + 0.01, 1.14)), Vector((0.0, y_torso + 0.01, 1.44))),
        "head": (Vector((0.0, y_torso, 1.46)), Vector((0.0, y_torso, head_top))),
        "upperarm.l": (sh_l, el_l),
        "lowerarm.l": (el_l, wr_l),
        "wrist.l": (wr_l, hd_l),
        "hand.l": (hd_l, ft_l),
        "upperarm.r": (mir(sh_l), mir(el_l)),
        "lowerarm.r": (mir(el_l), mir(wr_l)),
        "wrist.r": (mir(wr_l), mir(hd_l)),
        "hand.r": (mir(hd_l), mir(ft_l)),
        "upperleg.l": (Vector((hip_l.x, hip_l.y, hip_l.z)), knee_l),
        "lowerleg.l": (knee_l, ank_l),
        "foot.l": (ank_l, Vector((x_foot, y_toe * 0.45, 0.03))),
        "toes.l": (Vector((x_foot, y_toe * 0.45, 0.03)), Vector((x_foot, y_toe, 0.03))),
        "upperleg.r": (mir(Vector((hip_l.x, hip_l.y, hip_l.z))), mir(knee_l)),
        "lowerleg.r": (mir(knee_l), mir(ank_l)),
        "foot.r": (mir(ank_l), Vector((-x_foot, y_toe * 0.45, 0.03))),
        "toes.r": (Vector((-x_foot, y_toe * 0.45, 0.03)), Vector((-x_foot, y_toe, 0.03))),
    }


def seg_dist(p: Vector, h: Vector, t: Vector) -> float:
    seg = t - h
    l2 = seg.length_squared
    u = 0.0 if l2 < 1e-10 else max(0.0, min(1.0, (p - h).dot(seg) / l2))
    return (p - (h + seg * u)).length


def in_a_pose_arm(p: Vector) -> bool:
    """A자세에서 팔(어깨~손끝)에 속하는 점인가.
    (2026-12-14) 예전엔 |x|>0.26, z 0.72~1.44 상자 전체를 팔로 봐서 반바지 옆쪽까지 팔에 묶였고,
    T자세로 팔을 들 때 반바지 밑단이 같이 들려 치마처럼 벌어졌다. 어깨(0.24, 1.32)→손끝(0.76, 0.87) 선에서
    몸 쪽으로 0.14 m 안쪽까지만 팔로 본다."""
    x, z = abs(p.x), p.z
    if x <= 0.26 or not (0.72 <= z <= 1.44):
        return False
    if z >= 1.25:
        return True
    x_line = 0.24 + (1.32 - z) / (1.32 - 0.87) * (0.76 - 0.24)
    return x > x_line - 0.14


def candidate_bones_for_point(p: Vector, pose_mode: str) -> list:
    """Restrict candidate deform bones anatomically so limbs/torso/L-R never cross-bleed."""
    arm_l = ["upperarm.l", "lowerarm.l", "wrist.l", "hand.l"]
    arm_r = ["upperarm.r", "lowerarm.r", "wrist.r", "hand.r"]
    leg_l = ["upperleg.l", "lowerleg.l", "foot.l", "toes.l"]
    leg_r = ["upperleg.r", "lowerleg.r", "foot.r", "toes.r"]
    trunk = ["hips", "spine", "chest", "head"]

    if (p.z > 1.51 and abs(p.x) < 0.34) or (p.z > 1.42 and p.y > 0.08 and abs(p.x) < 0.18):
        return ["head"]

    if pose_mode == "A":
        if in_a_pose_arm(p) and p.x > 0:
            return arm_l + (["chest"] if p.x < 0.36 else [])
        if in_a_pose_arm(p) and p.x < 0:
            return arm_r + (["chest"] if p.x > -0.36 else [])
    else:
        if p.x > 0.22 and p.z > 1.05:
            return arm_l + (["chest"] if p.x < 0.38 else [])
        if p.x < -0.22 and p.z > 1.05:
            return arm_r + (["chest"] if p.x > -0.38 else [])

    if p.z < 0.66:
        base = leg_l if p.x >= 0.0 else leg_r
        return base + (["hips"] if p.z > 0.54 else [])

    cands = ["hips", "spine", "chest"] + (["head"] if p.z > 1.38 and abs(p.x) < 0.19 else [])
    if p.x > 0.15 and p.z > 1.15:
        cands += ["upperarm.l"]
    elif p.x < -0.15 and p.z > 1.15:
        cands += ["upperarm.r"]
    if p.z < 0.76:
        cands += ["upperleg.l"] if p.x >= 0.0 else ["upperleg.r"]
    return cands


def ensure_all_vertices_weighted(mesh_obj, arm_obj, deform_bone_names, pose_mode: str = "T"):
    """Verify automatic weights succeeded; assign smooth Gaussian capsule weights for any zero-weight vertices."""
    for bname in deform_bone_names:
        if bname not in mesh_obj.vertex_groups:
            mesh_obj.vertex_groups.new(name=bname)

    bone_segs = {}
    for bname in deform_bone_names:
        b = arm_obj.data.bones[bname]
        h = arm_obj.matrix_world @ b.head_local
        t = arm_obj.matrix_world @ b.tail_local
        bone_segs[bname] = (h, t)

    sigma = 0.095
    zero_count = 0
    for v in mesh_obj.data.vertices:
        total = sum(g.weight for g in v.groups)
        if total >= 1e-6:
            continue
        zero_count += 1
        p = mesh_obj.matrix_world @ v.co
        cands = candidate_bones_for_point(p, pose_mode)
        scored = []
        for bname in cands:
            h, t = bone_segs[bname]
            d = seg_dist(p, h, t)
            scored.append((d, bname))
        scored.sort(key=lambda x: x[0])
        d_min = scored[0][0]
        # Shift distances by d_min for numerical stability and pick top 4
        top = scored[:4]
        weights = [(bname, math.exp(-((d - d_min) / sigma) ** 2) * (1.0 / (d + 0.02))) for d, bname in top]
        wsum = sum(w for _, w in weights)
        for bname, w in weights:
            nw = w / wsum
            if nw > 0.01:
                mesh_obj.vertex_groups[bname].add([v.index], nw, "REPLACE")
    return zero_count


def clean_a_pose_weights(mesh_obj):
    """Isolate head, torso, and L/R legs before rotating A-pose into T-pose."""
    vg_idx = {vg.name: vg.index for vg in mesh_obj.vertex_groups}
    arm_l = {vg_idx[n] for n in ("upperarm.l", "lowerarm.l", "wrist.l", "hand.l") if n in vg_idx}
    arm_r = {vg_idx[n] for n in ("upperarm.r", "lowerarm.r", "wrist.r", "hand.r") if n in vg_idx}
    leg_l = {vg_idx[n] for n in ("upperleg.l", "lowerleg.l", "foot.l", "toes.l") if n in vg_idx}
    leg_r = {vg_idx[n] for n in ("upperleg.r", "lowerleg.r", "foot.r", "toes.r") if n in vg_idx}
    head_vg = mesh_obj.vertex_groups.get("head")

    for v in mesh_obj.data.vertices:
        p = mesh_obj.matrix_world @ v.co
        if p.z > 1.48 and abs(p.x) < 0.34 and head_vg is not None:
            for g in list(v.groups):
                if g.group != head_vg.index:
                    mesh_obj.vertex_groups[g.group].remove([v.index])
            head_vg.add([v.index], 1.0, "REPLACE")
            continue

        if abs(p.x) < 0.20 and p.z < 1.38:
            for gi in arm_l | arm_r:
                mesh_obj.vertex_groups[gi].remove([v.index])

        if p.z < 0.62:
            if p.x > 0.01:
                for gi in leg_r:
                    mesh_obj.vertex_groups[gi].remove([v.index])
            elif p.x < -0.01:
                for gi in leg_l:
                    mesh_obj.vertex_groups[gi].remove([v.index])

    set_active_object(mesh_obj)
    bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
    bpy.ops.object.vertex_group_smooth(group_select_mode="ALL", factor=0.35, repeat=2, expand=0.0)
    bpy.ops.object.mode_set(mode="OBJECT")
    # 다듬기가 팔 무게를 몸·반바지로 번지게 하므로, 팔이 아닌 점에서 팔 무게를 다시 뺀다 (2026-12-14)
    for v in mesh_obj.data.vertices:
        p = mesh_obj.matrix_world @ v.co
        if p.z < 1.25 and not in_a_pose_arm(p):
            for gi in arm_l | arm_r:
                mesh_obj.vertex_groups[gi].remove([v.index])
    bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    bpy.ops.object.mode_set(mode="OBJECT")


def pose_bone_to_world_dir(arm_obj, bone_name: str, target_dir: Vector):
    """Rotate a pose bone around its current head so its head->tail matches target_dir."""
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


def pose_a_to_t(rig_a):
    """Pose temporary Rig_A from A-pose to clean horizontal T-pose and straightened stance."""
    set_active_object(rig_a)
    bpy.ops.object.mode_set(mode="POSE")
    reset_pose_bones(rig_a)
    bpy.context.view_layer.update()

    for b in ("upperarm.l", "lowerarm.l", "wrist.l", "hand.l"):
        pose_bone_to_world_dir(rig_a, b, Vector((1.0, 0.0, 0.0)))
    for b in ("upperarm.r", "lowerarm.r", "wrist.r", "hand.r"):
        pose_bone_to_world_dir(rig_a, b, Vector((-1.0, 0.0, 0.0)))

    for side, sx in ((".l", 1.0), (".r", -1.0)):
        pb_up = rig_a.pose.bones["upperleg" + side]
        pb_lo = rig_a.pose.bones["lowerleg" + side]
        h_hip = rig_a.matrix_world @ pb_up.head
        t_ank = rig_a.matrix_world @ pb_lo.tail
        leg_vec = (t_ank - h_hip).normalized()
        tgt_leg = Vector((sx * 0.03, 0.0, -1.0)).normalized()
        q_leg = leg_vec.rotation_difference(tgt_leg)
        m_world = rig_a.matrix_world @ pb_up.matrix
        new_world = Matrix.Translation(h_hip) @ q_leg.to_matrix().to_4x4() @ Matrix.Translation(-h_hip) @ m_world
        pb_up.matrix = rig_a.matrix_world.inverted() @ new_world
        bpy.context.view_layer.update()

        pose_bone_to_world_dir(rig_a, "foot" + side, Vector((0.0, -0.68, -0.73)).normalized())
        pose_bone_to_world_dir(rig_a, "toes" + side, Vector((0.0, -1.0, 0.0)))

    bpy.ops.object.mode_set(mode="OBJECT")


def fit_barbarian_rig_to_tpose(arm_obj, mesh_obj, orig_bones):
    """Move Barbarian joints to match T-posed survivor while keeping exact bone directions & rolls."""
    pts = [mesh_obj.matrix_world @ v.co for v in mesh_obj.data.vertices]
    h = max(p.z for p in pts)

    def avg_pt(filt, default):
        sub = [p for p in pts if filt(p)]
        if not sub:
            return Vector(default)
        return sum(sub, Vector((0.0, 0.0, 0.0))) / len(sub)

    torso_pts = [p for p in pts if abs(p.x) < 0.18 and 0.68 < p.z < 1.44]
    y_torso = sum(p.y for p in torso_pts) / len(torso_pts) if torso_pts else 0.0
    y_torso = max(-0.01, min(0.02, y_torso))

    sh_l = avg_pt(lambda p: 0.21 <= p.x <= 0.27 and 1.20 <= p.z <= 1.46, (0.24, 0.02, 1.32))
    sh_l.y = max(-0.01, min(0.03, sh_l.y))
    el_l = avg_pt(lambda p: 0.45 <= p.x <= 0.51 and 1.18 <= p.z <= 1.46, (0.48, 0.03, 1.32))
    wr_l = avg_pt(lambda p: 0.68 <= p.x <= 0.75 and 1.18 <= p.z <= 1.46, (0.72, 0.00, 1.32))
    hd_l = avg_pt(lambda p: 0.75 <= p.x <= 0.81 and 1.18 <= p.z <= 1.46, (0.77, 0.00, 1.32))
    ft_l = avg_pt(lambda p: p.x >= 0.84 and 1.18 <= p.z <= 1.46, (0.87, 0.00, 1.32))

    hip_l = avg_pt(lambda p: 0.06 <= p.x <= 0.28 and 0.63 <= p.z <= 0.73, (0.17, 0.01, 0.68))
    knee_l = avg_pt(lambda p: 0.06 <= p.x <= 0.30 and 0.37 <= p.z <= 0.46, (0.19, 0.03, 0.41))
    ank_l = avg_pt(lambda p: 0.06 <= p.x <= 0.30 and 0.13 <= p.z <= 0.20, (0.20, 0.03, 0.16))
    foot_pts = [p for p in pts if p.x > 0.05 and p.z < 0.09]
    y_toe = min(p.y for p in foot_pts) if foot_pts else -0.22

    hs_offset_l = orig_bones["handslot.l"]["head"] - orig_bones["hand.l"]["head"]
    hs_offset_r = orig_bones["handslot.r"]["head"] - orig_bones["hand.r"]["head"]

    set_active_object(arm_obj)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_obj.data.edit_bones

    def place_exact_dir(name: str, head_pos: Vector, length: float):
        b = eb[name]
        b.use_connect = False
        b.head = head_pos
        b.tail = head_pos + orig_bones[name]["dir"] * max(0.01, length)
        b.roll = orig_bones[name]["roll"]
        return b.tail.copy()

    hips_h = Vector((0.0, y_torso, hip_l.z))
    spine_h = place_exact_dir("hips", hips_h, 0.20)
    chest_h = place_exact_dir("spine", spine_h, 0.26)
    place_exact_dir("chest", chest_h, 0.28)
    place_exact_dir("head", Vector((0.0, y_torso, 1.46)), min(0.50, h - 1.50))

    for side, sx in ((".l", 1.0), (".r", -1.0)):
        ua_h = Vector((sx * sh_l.x, sh_l.y, sh_l.z))
        len_ua = max(0.15, (el_l - sh_l).length)
        len_la = max(0.15, (wr_l - el_l).length)
        len_wr = max(0.04, (hd_l - wr_l).length)
        len_hd = max(0.07, (ft_l - hd_l).length)

        la_h = place_exact_dir("upperarm" + side, ua_h, len_ua)
        wr_h = place_exact_dir("lowerarm" + side, la_h, len_la)
        hd_h = place_exact_dir("wrist" + side, wr_h, len_wr)
        place_exact_dir("hand" + side, hd_h, len_hd)

        hs_off = hs_offset_l if sx > 0 else hs_offset_r
        hand_ratio = len_hd / max(0.01, orig_bones["hand" + side]["len"])
        hs_h = hd_h + Vector((hs_off.x * hand_ratio, hs_off.y, hs_off.z * 0.75))
        place_exact_dir("handslot" + side, hs_h, orig_bones["handslot" + side]["len"])

    for side, sx in ((".l", 1.0), (".r", -1.0)):
        ul_h = Vector((sx * max(0.15, hip_l.x), hip_l.y, hip_l.z))
        dir_ul = orig_bones["upperleg" + side]["dir"]
        dir_ll = orig_bones["lowerleg" + side]["dir"]
        dir_ft = orig_bones["foot" + side]["dir"]

        len_ul = max(0.15, (knee_l.z - ul_h.z) / dir_ul.z)
        ll_h = place_exact_dir("upperleg" + side, ul_h, len_ul)
        len_ll = max(0.10, (ank_l.z - ll_h.z) / dir_ll.z)
        ft_h = place_exact_dir("lowerleg" + side, ll_h, len_ll)
        len_ft = max(0.08, (0.026 - ft_h.z) / dir_ft.z)
        to_h = place_exact_dir("foot" + side, ft_h, len_ft)
        len_to = max(0.10, abs(y_toe - to_h.y) * 0.85)
        place_exact_dir("toes" + side, to_h, len_to)

    bpy.ops.object.mode_set(mode="OBJECT")


def clean_t_pose_weights(mesh_obj):
    """Apply clean anatomical weight masks and smooth transitions on the T-posed mesh bound to Rig."""
    vg_idx = {vg.name: vg.index for vg in mesh_obj.vertex_groups}
    arm_l = {vg_idx[n] for n in ("upperarm.l", "lowerarm.l", "wrist.l", "hand.l") if n in vg_idx}
    arm_r = {vg_idx[n] for n in ("upperarm.r", "lowerarm.r", "wrist.r", "hand.r") if n in vg_idx}
    leg_l = {vg_idx[n] for n in ("upperleg.l", "lowerleg.l", "foot.l", "toes.l") if n in vg_idx}
    leg_r = {vg_idx[n] for n in ("upperleg.r", "lowerleg.r", "foot.r", "toes.r") if n in vg_idx}
    trunk = {vg_idx[n] for n in ("hips", "spine", "chest", "head") if n in vg_idx}
    head_vg = mesh_obj.vertex_groups.get("head")
    chest_vg = mesh_obj.vertex_groups.get("chest")

    protected_head = set()
    left_legs = set()
    right_legs = set()

    def enforce_masks():
        for v in mesh_obj.data.vertices:
            p = mesh_obj.matrix_world @ v.co

            if head_vg is not None and (
                (p.z > 1.51 and abs(p.x) < 0.34)
                or (p.z > 1.42 and p.y > 0.08 and abs(p.x) < 0.18)
            ):
                for g in list(v.groups):
                    if g.group != head_vg.index:
                        mesh_obj.vertex_groups[g.group].remove([v.index])
                head_vg.add([v.index], 1.0, "REPLACE")
                protected_head.add(v.index)
                continue

            if head_vg is not None and (abs(p.x) > 0.20 and p.z < 1.48):
                head_vg.remove([v.index])

            if 1.43 <= p.z <= 1.51 and abs(p.x) < 0.20 and head_vg is not None and chest_vg is not None:
                t = (p.z - 1.43) / 0.08
                for g in list(v.groups):
                    if g.group not in (head_vg.index, chest_vg.index):
                        mesh_obj.vertex_groups[g.group].remove([v.index])
                head_vg.add([v.index], t, "REPLACE")
                chest_vg.add([v.index], 1.0 - t, "REPLACE")
                continue

            if abs(p.x) < 0.17 and p.z < 1.24:
                for gi in arm_l | arm_r:
                    mesh_obj.vertex_groups[gi].remove([v.index])
            if abs(p.x) > 0.38:
                for gi in trunk | leg_l | leg_r:
                    mesh_obj.vertex_groups[gi].remove([v.index])
                for gi in (arm_r if p.x > 0.38 else arm_l):
                    mesh_obj.vertex_groups[gi].remove([v.index])

            if 0.64 <= p.z <= 0.94 and abs(p.x) < 0.32:
                for gi in arm_l | arm_r:
                    mesh_obj.vertex_groups[gi].remove([v.index])
                if head_vg is not None:
                    head_vg.remove([v.index])

            if p.z < 0.64:
                for gi in arm_l | arm_r:
                    mesh_obj.vertex_groups[gi].remove([v.index])
                if p.x > 0.01:
                    left_legs.add(v.index)
                    for gi in leg_r:
                        mesh_obj.vertex_groups[gi].remove([v.index])
                elif p.x < -0.01:
                    right_legs.add(v.index)
                    for gi in leg_l:
                        mesh_obj.vertex_groups[gi].remove([v.index])

            if p.z < 0.14:
                for side in (".l", ".r"):
                    if (side == ".l" and p.x < -0.01) or (side == ".r" and p.x > 0.01):
                        continue
                    f_vg = mesh_obj.vertex_groups.get("foot" + side)
                    t_vg = mesh_obj.vertex_groups.get("toes" + side)
                    if f_vg and t_vg:
                        if p.y < -0.10:
                            f_vg.remove([v.index])
                            t_vg.add([v.index], 1.0, "REPLACE")
                        elif p.y > -0.05:
                            t_vg.remove([v.index])
                            f_vg.add([v.index], 1.0, "REPLACE")

    enforce_masks()
    set_active_object(mesh_obj)
    bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
    bpy.ops.object.vertex_group_smooth(group_select_mode="ALL", factor=0.4, repeat=4, expand=0.0)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Re-enforce rigid masks after smoothing (head/hair and L/R leg separation)
    if head_vg is not None:
        for idx in protected_head:
            v = mesh_obj.data.vertices[idx]
            for g in list(v.groups):
                if g.group != head_vg.index:
                    mesh_obj.vertex_groups[g.group].remove([idx])
            head_vg.add([idx], 1.0, "REPLACE")
    for idx in left_legs:
        for gi in leg_r:
            mesh_obj.vertex_groups[gi].remove([idx])
    for idx in right_legs:
        for gi in leg_l:
            mesh_obj.vertex_groups[gi].remove([idx])
    if head_vg is not None:
        for v in mesh_obj.data.vertices:
            p = mesh_obj.matrix_world @ v.co
            if abs(p.x) > 0.20 and p.z < 1.48:
                head_vg.remove([v.index])

    bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    bpy.ops.object.mode_set(mode="OBJECT")


def reorder_glb_skin_joints(glb_path: str, target_joint_names: list):
    """Reorder skin[0].joints, inverseBindMatrices, and JOINTS_0 in-place to match Barbarian.glb."""
    with open(glb_path, "rb") as f:
        magic, version, total_len = struct.unpack("<4sII", f.read(12))
        j_len, j_type = struct.unpack("<I4s", f.read(8))
        j_bytes = f.read(j_len)
        b_len, b_type = struct.unpack("<I4s", f.read(8))
        b_bytes = bytearray(f.read(b_len))

    gltf = json.loads(j_bytes.decode("utf-8"))
    nodes = gltf["nodes"]
    skin = gltf["skins"][0]
    old_joints = skin["joints"]
    old_names = [nodes[j]["name"] for j in old_joints]

    if old_names == target_joint_names:
        return

    name_to_old_pos = {name: idx for idx, name in enumerate(old_names)}
    perm = [name_to_old_pos[name] for name in target_joint_names]
    inv_perm = [0] * len(perm)
    for new_i, old_i in enumerate(perm):
        inv_perm[old_i] = new_i

    # 1. Reorder skin[0].joints
    skin["joints"] = [old_joints[old_i] for old_i in perm]

    # 2. Reorder inverseBindMatrices (41 * 64 bytes)
    acc_ibm = gltf["accessors"][skin["inverseBindMatrices"]]
    bv_ibm = gltf["bufferViews"][acc_ibm["bufferView"]]
    ibm_off = bv_ibm.get("byteOffset", 0) + acc_ibm.get("byteOffset", 0)
    old_ibm = bytes(b_bytes[ibm_off : ibm_off + len(perm) * 64])
    for new_i, old_i in enumerate(perm):
        b_bytes[ibm_off + new_i * 64 : ibm_off + (new_i + 1) * 64] = old_ibm[old_i * 64 : (old_i + 1) * 64]

    # 3. Remap JOINTS_0 (and JOINTS_1 if present) in all skinned mesh primitives
    buffer_views = gltf["bufferViews"]
    accessors = gltf["accessors"]
    for mesh in gltf.get("meshes", []):
        for prim in mesh.get("primitives", []):
            for attr_name in ("JOINTS_0", "JOINTS_1"):
                if attr_name not in prim.get("attributes", {}):
                    continue
                acc = accessors[prim["attributes"][attr_name]]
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
                        fmt,
                        b_bytes,
                        off,
                        inv_perm[j0],
                        inv_perm[j1],
                        inv_perm[j2],
                        inv_perm[j3],
                    )

    # Write back aligned GLB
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


def curl_fingers_to_fist(mesh_obj, arm_obj):
    """(2026-12-14) 원화가 손을 편 모양이라 무기 손잡이가 손바닥 옆에 떠 보였다. KayKit 뼈대엔 손가락 뼈가 없어
    동작으로 쥘 수 없으므로, T자세 메시에서 손가락(손 뼈 끝보다 바깥)을 손바닥 아래쪽으로 말아 주먹을 만든다.
    손 뼈 끝(손가락 시작)을 중심으로 반지름 Rb의 원통을 따라 굽힘 — 원통 중심이 무기 자리(handslot) 근처에 오게."""
    pts = mesh_obj.data.vertices
    for side, sx in ((".l", 1.0), (".r", -1.0)):
        hb = arm_obj.data.bones["hand" + side]
        hs = arm_obj.data.bones["handslot" + side]
        kx = abs((arm_obj.matrix_world @ hb.tail_local).x)            # 손가락 시작 (|x|)
        hs_z = (arm_obj.matrix_world @ hs.head_local).z
        fing = [v for v in pts if sx * v.co.x > kx and abs(v.co.z - hs_z) < 0.12]
        if not fing:
            continue
        tip = max(sx * v.co.x for v in fing)
        z_ref = sum(v.co.z for v in fing) / len(fing)
        length = tip - kx
        rb = max(0.015, length / 3.3)                                  # 손끝이 약 190° 돌아 손바닥 아래로
        cz = z_ref - rb
        for v in fing:
            d = sx * v.co.x - kx
            r = rb + (v.co.z - z_ref)
            th = d / rb
            v.co.x = sx * (kx + r * math.sin(th))
            v.co.z = cz + r * math.cos(th)
        print(f"[fist] {side}: 손가락 점 {len(fing)}개, 길이 {length:.3f}, 굽힘 반지름 {rb:.3f}, 중심 z {cz:.3f} (무기 자리 z {hs_z:.3f})")
    mesh_obj.data.update()


RUN_ARM_SETTINGS = {
    # 동작 이름: (팔 앞뒤 흔들기 최대 각도, 팔꿈치 굽힘 각도)
    "Running_A": (32.0, 60.0),   # 게임에서 걷기
    "Running_B": (48.0, 85.0),   # 게임에서 달리기
}


def rework_run_arms(arm_obj):
    """(2026-12-14) KayKit 달리기는 배가 둥근 꼬마 몸에 맞춰 팔을 옆·앞으로 벌린 채 거의 안 흔든다 →
    날씬한 몸에선 좀비처럼 보임. Running_A/B의 팔 4개 뼈(양쪽)만 다시 키 — 팔을 몸 옆으로 내리고,
    같은 쪽 다리와 반대 박자로 앞뒤로 흔들고, 팔꿈치를 굽힌다. 몸통 기울기는 가슴 뼈 회전을 따라간다."""
    ad = arm_obj.animation_data
    saved_action = ad.action
    mutes = [(t, t.mute) for t in ad.nla_tracks]
    for t in ad.nla_tracks:
        t.mute = True
    scene = bpy.context.scene
    set_active_object(arm_obj)
    bpy.ops.object.mode_set(mode="POSE")
    mw = arm_obj.matrix_world
    abd = math.radians(8.0)
    for act_name, (swing_deg, elbow_deg) in RUN_ARM_SETTINGS.items():
        act = bpy.data.actions.get(act_name)
        if act is None:
            continue
        ad.action = act
        if hasattr(ad, "action_slot") and getattr(act, "slots", None):
            ad.action_slot = act.slots[0]
        f0, f1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        frames = list(range(f0, f1 + 1))
        # 1) 다리 앞뒤 각도 모으기 (앞 = -y)
        leg = {".l": [], ".r": []}
        for f in frames:
            scene.frame_set(f)
            for side in leg:
                pb = arm_obj.pose.bones["upperleg" + side]
                d = ((mw @ pb.tail) - (mw @ pb.head)).normalized()
                leg[side].append(math.atan2(-d.y, -d.z))
        # 2) 프레임마다 팔 방향 정해 키 넣기
        for i, f in enumerate(frames):
            scene.frame_set(f)
            chest = arm_obj.pose.bones["chest"]
            r_delta = (mw @ chest.matrix).to_3x3() @ (mw @ chest.bone.matrix_local).to_3x3().inverted()
            for side, sx in ((".l", 1.0), (".r", -1.0)):
                vals = leg[side]
                lo, hi = min(vals), max(vals)
                half = max(1e-3, (hi - lo) * 0.5)
                a = -math.radians(swing_deg) * ((vals[i] - (lo + hi) * 0.5) / half)   # 같은 쪽 다리와 반대
                e = math.radians(elbow_deg)
                up = Vector((sx * math.sin(abd), -math.sin(a) * math.cos(abd), -math.cos(a) * math.cos(abd)))
                fore = Vector((sx * math.sin(abd) * 0.5, -math.sin(a + e), -math.cos(a + e))).normalized()
                pose_bone_to_world_dir(arm_obj, "upperarm" + side, r_delta @ up)
                pose_bone_to_world_dir(arm_obj, "lowerarm" + side, r_delta @ fore)
                pose_bone_to_world_dir(arm_obj, "wrist" + side, r_delta @ fore)
                pose_bone_to_world_dir(arm_obj, "hand" + side, r_delta @ fore)
                for b in ("upperarm", "lowerarm", "wrist", "hand"):
                    arm_obj.pose.bones[b + side].keyframe_insert("rotation_quaternion", frame=f)
        print(f"[run-arms] {act_name}: 프레임 {f0}~{f1}, 흔들기 ±{swing_deg}°, 팔꿈치 {elbow_deg}°")
    bpy.ops.object.mode_set(mode="OBJECT")
    ad.action = saved_action
    for t, m in mutes:
        t.mute = m


def main():
    args = parse_args()
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # 1. Import Barbarian.glb
    bpy.ops.import_scene.gltf(filepath=args.barbarian)

    arm = bpy.data.objects.get("Rig")
    if arm is None or arm.type != "ARMATURE":
        raise RuntimeError("Armature 'Rig' not found in Barbarian.glb")

    body_objs = [bpy.data.objects[n] for n in BARBARIAN_BODY_MESHES if n in bpy.data.objects]
    bmin_ref, bmax_ref = world_bbox_objs(body_objs)
    h_ref = bmax_ref.z - bmin_ref.z

    if arm.animation_data:
        arm.animation_data.action = None
        for tr in arm.animation_data.nla_tracks:
            tr.mute = True
    set_active_object(arm)
    bpy.ops.object.mode_set(mode="POSE")
    reset_pose_bones(arm)
    bpy.context.view_layer.update()

    bpy.ops.object.mode_set(mode="EDIT")
    orig_bone_order = [b.name for b in arm.data.edit_bones]
    orig_bones = {}
    for b in arm.data.edit_bones:
        vec = b.tail - b.head
        orig_bones[b.name] = {
            "parent": b.parent.name if b.parent else None,
            "head": b.head.copy(),
            "tail": b.tail.copy(),
            "dir": vec.normalized() if vec.length > 1e-8 else Vector((0.0, 0.0, 1.0)),
            "len": vec.length,
            "roll": b.roll,
        }
    bpy.ops.object.mode_set(mode="OBJECT")

    deleted_meshes = []
    for mname in KAYKIT_DELETE_MESHES:
        o = bpy.data.objects.get(mname)
        if o is not None:
            deleted_meshes.append(mname)
            bpy.data.objects.remove(o, do_unlink=True)

    axe_obj = bpy.data.objects.get("1H_Axe")
    if axe_obj is None:
        raise RuntimeError("1H_Axe not found in Barbarian.glb")
    axe_mat = replace_axe_material(axe_obj)

    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)
    for mat in list(bpy.data.materials):
        if mat != axe_mat:
            bpy.data.materials.remove(mat, do_unlink=True)
    for img in list(bpy.data.images):
        bpy.data.images.remove(img, do_unlink=True)

    # 2. Import static character GLB
    prev_objs = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=args.character)
    new_objs = [o for o in bpy.data.objects if o not in prev_objs]
    new_meshes = [o for o in new_objs if o.type == "MESH"]
    if not new_meshes:
        raise RuntimeError(f"No mesh found in {args.character}")

    bpy.ops.object.select_all(action="DESELECT")
    for o in new_meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = new_meshes[0]
    if len(new_meshes) > 1:
        bpy.ops.object.join()
    char_obj = bpy.context.view_layer.objects.active
    char_obj.name = args.name
    if char_obj.parent is not None:
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    for o in new_objs:
        if o != char_obj and o.name in bpy.data.objects:
            bpy.data.objects.remove(o, do_unlink=True)

    set_active_object(char_obj)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    orig_tris = count_tris(char_obj)

    if abs(args.rot_z) > 1e-5:
        char_obj.rotation_euler[2] += math.radians(args.rot_z)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    cmin, cmax = world_bbox_objs([char_obj])
    scale_f = h_ref / max(1e-6, cmax.z - cmin.z)
    char_obj.scale = (scale_f, scale_f, scale_f)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    cmin, cmax = world_bbox_objs([char_obj])
    char_obj.location = Vector((-(cmin.x + cmax.x) * 0.5, -(cmin.y + cmax.y) * 0.5, -cmin.z))
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # 3. A-pose -> T-pose via temporary Rig_A
    rig_a_data = arm.data.copy()
    rig_a_data.name = "Rig_A_Data"
    rig_a = bpy.data.objects.new("Rig_A", rig_a_data)
    bpy.context.scene.collection.objects.link(rig_a)
    rig_a.matrix_world = arm.matrix_world.copy()
    rig_a.animation_data_clear()

    a_landmarks = measure_a_pose_landmarks(char_obj)
    set_active_object(rig_a)
    bpy.ops.object.mode_set(mode="EDIT")
    for b in rig_a.data.edit_bones:
        b.use_deform = b.name in DEFORM_BONES
        if b.name in a_landmarks:
            b.use_connect = False
            b.head, b.tail = a_landmarks[b.name]
    bpy.ops.object.mode_set(mode="OBJECT")

    bpy.ops.object.select_all(action="DESELECT")
    char_obj.select_set(True)
    rig_a.select_set(True)
    bpy.context.view_layer.objects.active = rig_a
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")

    zero_a = ensure_all_vertices_weighted(char_obj, rig_a, DEFORM_BONES, pose_mode="A")
    clean_a_pose_weights(char_obj)
    pose_a_to_t(rig_a)

    set_active_object(char_obj)
    for mod in list(char_obj.modifiers):
        if mod.type == "ARMATURE":
            bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    char_obj.vertex_groups.clear()

    bpy.data.objects.remove(rig_a, do_unlink=True)
    bpy.data.armatures.remove(rig_a_data, do_unlink=True)

    cmin, cmax = world_bbox_objs([char_obj])
    char_obj.location = Vector((0.0, 0.0, -cmin.z))
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # 4. Fit original Rig joint positions (strictly preserving bone directions & rolls)
    fit_barbarian_rig_to_tpose(arm, char_obj, orig_bones)

    # 4-1. 손가락을 말아 주먹 (무기 손잡이를 감싸게)
    curl_fingers_to_fist(char_obj, arm)

    # 5. Skin T-posed mesh to original Rig + cleanup weights
    for b in arm.data.bones:
        b.use_deform = b.name in DEFORM_BONES

    bpy.ops.object.select_all(action="DESELECT")
    char_obj.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")

    zero_t = ensure_all_vertices_weighted(char_obj, arm, DEFORM_BONES, pose_mode="T")
    clean_t_pose_weights(char_obj)

    for b in arm.data.bones:
        b.use_deform = True

    # 5-1. 걷기·달리기 팔 흔들기 다시 키
    rework_run_arms(arm)

    if arm.animation_data:
        for tr in arm.animation_data.nla_tracks:
            tr.mute = False

    # 6. Export GLB (selecting ONLY Rig, character mesh, and 1H_Axe; excludes Icosphere)
    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    char_obj.select_set(True)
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
    )

    # Reorder skin[0].joints (+ inverseBindMatrices + JOINTS_0) to match Barbarian.glb 41/41
    reorder_glb_skin_joints(args.output, orig_bone_order)

    final_tris = count_tris(char_obj)
    stats = {
        "name": args.name,
        "output_glb": args.output,
        "h_ref_m": round(h_ref, 4),
        "scale_factor": round(scale_f, 4),
        "orig_tris": orig_tris,
        "final_tris": final_tris,
        "bone_count": len(orig_bone_order),
        "action_count": len(bpy.data.actions),
        "deleted_meshes": deleted_meshes,
        "kept_mount": "1H_Axe",
        "zero_weight_fallbacks_a": zero_a,
        "zero_weight_fallbacks_t": zero_t,
        "images_count": len(bpy.data.images),
        "glb_size_bytes": os.path.getsize(args.output),
    }
    print("RIG_STATS_JSON=" + json.dumps(stats, ensure_ascii=False))
    if args.report_json:
        os.makedirs(os.path.dirname(os.path.abspath(args.report_json)), exist_ok=True)
        with open(args.report_json, "w", encoding="utf-8") as f:
            json.dump(stats, f, indent=2, ensure_ascii=False)


if __name__ == "__main__":
    main()
