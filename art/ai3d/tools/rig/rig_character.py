"""
Rig a static TRELLIS.2 character GLB onto KayKit Barbarian's 41-bone armature and 76 animations.

Usage (Blender 4.5.17 LTS / 5.3.1 headless):
    blender.exe -b --python rig_character.py -- \
        --barbarian path/to/Barbarian.glb \
        --character path/to/survivor_male_v2.glb \
        --name survivor_male_v2 \
        --output path/to/survivor_male_v2_rigged.glb \
        --outfit shorts \
        --hair-mode short \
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
from mathutils.bvhtree import BVHTree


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
    p.add_argument("--outfit", choices=["shorts", "skirt"], default="shorts", help="Lower-body outfit weight mode")
    p.add_argument(
        "--hair-mode",
        choices=["short", "ponytail_r", "braids"],
        default="short",
        help="Hair/ponytail protection mode",
    )
    p.add_argument(
        "--floater-dist-mm",
        type=float,
        default=8.0,
        help="Remove detached 3D fragments farther than this distance (mm) from main body (0 to disable)",
    )
    p.add_argument(
        "--legacy-crotch",
        action="store_true",
        help="Use legacy (pre-12-15) crotch weighting for before/after comparison renders",
    )
    p.add_argument("--report-json", default="", help="Optional JSON stats path")
    return p.parse_args(argv)


def clamp(v: float, lo: float, hi: float) -> float:
    return lo if v < lo else (hi if v > hi else v)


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


def remove_floating_fragments(mesh_obj, min_dist_m: float = 0.008, max_comp_faces: int = 25):
    """
    Detect TRUE 3D-detached floating TRELLIS specks (ignoring UV-seam splits by welding a temporary copy)
    whose minimum surface distance to the main body component exceeds `min_dist_m` and size <= `max_comp_faces`.
    Deletes only those floating faces on the original mesh without altering UV seams on the main body.
    Returns (removed_comp_count, removed_tri_count).
    """
    if min_dist_m <= 0.0:
        return 0, 0

    bm_weld = bmesh.new()
    bm_weld.from_mesh(mesh_obj.data)
    bmesh.ops.remove_doubles(bm_weld, verts=bm_weld.verts[:], dist=1e-3)
    bm_weld.verts.ensure_lookup_table()
    bm_weld.faces.ensure_lookup_table()

    visited = set()
    comps = []
    for f in bm_weld.faces:
        if f.index in visited:
            continue
        stack = [f]
        visited.add(f.index)
        cf = []
        while stack:
            cur = stack.pop()
            cf.append(cur)
            for e in cur.edges:
                for nf in e.link_faces:
                    if nf.index not in visited:
                        visited.add(nf.index)
                        stack.append(nf)
        comps.append(cf)
    if len(comps) <= 1:
        bm_weld.free()
        return 0, 0

    comps.sort(key=lambda c: -len(c))
    main_faces = comps[0]

    # Build BVHTree of main component
    bm_main = bmesh.new()
    vmap = {}
    for f in main_faces:
        nvs = []
        for v in f.verts:
            if v.index not in vmap:
                vmap[v.index] = bm_main.verts.new(v.co)
            nvs.append(vmap[v.index])
        try:
            bm_main.faces.new(nvs)
        except ValueError:
            pass
    bvh = BVHTree.FromBMesh(bm_main)

    # Identify floating components to remove (by quantized vertex positions)
    bad_pos_keys = set()
    removed_comps = 0
    for cf in comps[1:]:
        if len(cf) > max_comp_faces:
            continue
        cverts = list({v for f in cf for v in f.verts})
        min_d = min(
            (bvh.find_nearest(v.co)[3] for v in cverts if bvh.find_nearest(v.co)[3] is not None),
            default=999.0,
        )
        if min_d > min_dist_m:
            removed_comps += 1
            for v in cverts:
                bad_pos_keys.add((round(v.co.x, 3), round(v.co.y, 3), round(v.co.z, 3)))

    bm_main.free()
    bm_weld.free()

    if not bad_pos_keys:
        return 0, 0

    tris_before = count_tris(mesh_obj)
    bm_orig = bmesh.new()
    bm_orig.from_mesh(mesh_obj.data)
    del_faces = []
    for f in bm_orig.faces:
        if all((round(v.co.x, 3), round(v.co.y, 3), round(v.co.z, 3)) in bad_pos_keys for v in f.verts):
            del_faces.append(f)
    if del_faces:
        bmesh.ops.delete(bm_orig, geom=del_faces, context="FACES")
        orphan_verts = [v for v in bm_orig.verts if not v.link_faces]
        if orphan_verts:
            bmesh.ops.delete(bm_orig, geom=orphan_verts, context="VERTS")
        bm_orig.to_mesh(mesh_obj.data)
        mesh_obj.data.update()
    bm_orig.free()
    tris_after = count_tris(mesh_obj)
    removed_tris = max(0, tris_before - tris_after)
    print(f"[floaters] removed {removed_comps} detached fragments ({removed_tris} tris)")
    return removed_comps, removed_tris


def measure_a_pose_landmarks(mesh_obj, hair_mode: str = "short", outfit: str = "shorts"):
    """
    Adaptively measure symmetric A-pose joint positions directly from the scaled character mesh
    (handles both broad male silhouettes and slimmer female silhouettes + side ponytails).
    """
    pts = [mesh_obj.matrix_world @ v.co for v in mesh_obj.data.vertices]
    h = max(p.z for p in pts)

    def avg_pt(filt, default):
        sub = [p for p in pts if filt(p)]
        if not sub:
            return Vector(default)
        return sum(sub, Vector((0.0, 0.0, 0.0))) / len(sub)

    # 1. Estimate neck height (narrowest X span in [1.34, 1.52] near center Y, below upper-face taper)
    best_z_neck = 1.45
    best_w = 999.0
    for zi in range(134, 153, 2):
        z0 = zi * 0.01
        band = [p for p in pts if abs(p.z - z0) < 0.025 and abs(p.y) < 0.16 and abs(p.x) < 0.30]
        if len(band) >= 6:
            w = max(p.x for p in band) - min(p.x for p in band)
            if w < best_w:
                best_w = w
                best_z_neck = z0
    z_neck = clamp(best_z_neck, 1.38, 1.50)

    # 2. Torso Y center & half-width at upper chest (just below neck)
    torso_pts = [p for p in pts if abs(p.x) < 0.16 and 0.72 < p.z < z_neck - 0.04]
    y_torso = sum(p.y for p in torso_pts) / len(torso_pts) if torso_pts else 0.0
    y_torso = clamp(y_torso, -0.04, 0.04)

    # 3. Measure right-side (+X) arm tip (use +X so female_v1's -X ponytail never interferes!)
    arm_band = [p for p in pts if p.x > 0.28 and 0.72 < p.z < z_neck - 0.06]
    if arm_band:
        x_tip = max(p.x for p in arm_band)
        tip_pts = [p for p in arm_band if p.x >= x_tip - 0.03]
        ft_l = sum(tip_pts, Vector()) / len(tip_pts)
    else:
        ft_l = Vector((0.70, y_torso - 0.04, 0.90))

    # Shoulder root: measure actual arm-root center in [1.18, min(z_neck - 0.02, 1.43)] so collar/hair never pull it up
    z_sh_est = clamp(z_neck - 0.13, 1.26, 1.37)
    torso_chest = [p for p in pts if p.x > 0.0 and abs(p.z - (z_sh_est - 0.10)) < 0.06 and p.x < ft_l.x * 0.48]
    x_sh = clamp((max(p.x for p in torso_chest) * 0.85) if torso_chest else 0.21, 0.17, 0.25)
    sh_l = avg_pt(
        lambda p: abs(p.x - x_sh) < 0.04 and 1.18 <= p.z <= min(z_neck - 0.02, 1.43) and abs(p.y - y_torso) < 0.15,
        (x_sh, y_torso, z_sh_est),
    )
    sh_l.x = x_sh
    sh_l.y = clamp(sh_l.y, y_torso - 0.04, y_torso + 0.04)
    # Keep z_neck anatomically consistent with measured shoulder center (10~16cm above shoulder)
    z_neck = clamp(z_neck, sh_l.z + 0.10, sh_l.z + 0.16)

    # Interpolate arm chain from sh_l -> ft_l, refining centroids near each joint
    def sample_arm(frac: float) -> Vector:
        est = sh_l.lerp(ft_l, frac)
        sub = [p for p in pts if abs(p.x - est.x) < 0.045 and abs(p.z - est.z) < 0.10 and p.z < z_neck - 0.04]
        if len(sub) >= 4:
            c = sum(sub, Vector()) / len(sub)
            return Vector((est.x, c.y, c.z))
        return est

    el_l = sample_arm(0.42)
    wr_l = sample_arm(0.75)
    hd_l = sample_arm(0.84)

    # 4. Measure legs (+X side) & crotch height
    # Find crotch Z: highest empty gap between legs at |x| < 0.045, scanning upward from z=0.45
    z_crotch = 0.68
    for zi in range(48, 90, 2):
        z0 = zi * 0.01
        mid = [p for p in pts if abs(p.x) < 0.035 and abs(p.z - z0) < 0.025]
        if len(mid) >= 3:
            z_crotch = z0
            break
    z_crotch = clamp(z_crotch, 0.56, 0.82)
    z_hip = clamp(z_crotch + 0.06, 0.64, 0.86)

    leg_hip_pts = [p for p in pts if 0.04 <= p.x <= 0.30 and abs(p.z - (z_hip - 0.04)) < 0.06]
    x_hip = clamp(sum(p.x for p in leg_hip_pts) / len(leg_hip_pts) if leg_hip_pts else 0.15, 0.11, 0.20)
    hip_l = Vector((x_hip, y_torso, z_hip))

    knee_l = avg_pt(lambda p: 0.04 <= p.x <= 0.32 and 0.38 <= p.z <= 0.48, (x_hip + 0.01, y_torso + 0.01, 0.42))
    ank_l = avg_pt(lambda p: 0.04 <= p.x <= 0.34 and 0.12 <= p.z <= 0.20, (knee_l.x + 0.01, y_torso + 0.01, 0.16))
    foot_pts = [p for p in pts if p.x > 0.03 and p.z < 0.09]
    y_toe = min(p.y for p in foot_pts) if foot_pts else -0.20
    x_foot = ank_l.x + 0.01

    head_top = min(h * 0.94, 2.04)

    def mir(v):
        return Vector((-v.x, v.y, v.z))

    # Measure torso waist/shorts max half-width (below hands, excluding arms) so in_a_pose_arm never clips forearm/bracer
    waist_pts = [p for p in pts if z_hip - 0.08 <= p.z <= z_hip + 0.18 and abs(p.x) < 0.36]
    x_torso_max = clamp(max((abs(p.x) for p in waist_pts), default=0.26), 0.20, 0.32)

    meta = {
        "z_neck": z_neck,
        "z_crotch": z_crotch,
        "z_hip": z_hip,
        "y_torso": y_torso,
        "sh_l": sh_l.copy(),
        "ft_l": ft_l.copy(),
        "x_hip": x_hip,
        "x_torso_max": x_torso_max,
        "hair_mode": hair_mode,
        "outfit": outfit,
    }

    landmarks = {
        "hips": (Vector((0.0, y_torso, z_hip)), Vector((0.0, y_torso, z_hip + 0.20))),
        "spine": (Vector((0.0, y_torso, z_hip + 0.20)), Vector((0.0, y_torso, z_hip + 0.44))),
        "chest": (Vector((0.0, y_torso, z_hip + 0.44)), Vector((0.0, y_torso, z_neck - 0.02))),
        "head": (Vector((0.0, y_torso, z_neck)), Vector((0.0, y_torso, head_top))),
        "upperarm.l": (sh_l, el_l),
        "lowerarm.l": (el_l, wr_l),
        "wrist.l": (wr_l, hd_l),
        "hand.l": (hd_l, ft_l),
        "upperarm.r": (mir(sh_l), mir(el_l)),
        "lowerarm.r": (mir(el_l), mir(wr_l)),
        "wrist.r": (mir(wr_l), mir(hd_l)),
        "hand.r": (mir(hd_l), mir(ft_l)),
        "upperleg.l": (hip_l, knee_l),
        "lowerleg.l": (knee_l, ank_l),
        "foot.l": (ank_l, Vector((x_foot, y_toe * 0.45, 0.03))),
        "toes.l": (Vector((x_foot, y_toe * 0.45, 0.03)), Vector((x_foot, y_toe, 0.03))),
        "upperleg.r": (mir(hip_l), mir(knee_l)),
        "lowerleg.r": (mir(knee_l), mir(ank_l)),
        "foot.r": (mir(ank_l), Vector((-x_foot, y_toe * 0.45, 0.03))),
        "toes.r": (Vector((-x_foot, y_toe * 0.45, 0.03)), Vector((-x_foot, y_toe, 0.03))),
    }
    print(
        f"[landmarks] z_neck={z_neck:.3f} z_crotch={z_crotch:.3f} z_hip={z_hip:.3f} "
        f"sh_l=({sh_l.x:.3f},{sh_l.z:.3f}) ft_l=({ft_l.x:.3f},{ft_l.z:.3f}) x_hip={x_hip:.3f}"
    )
    return landmarks, meta


def seg_dist(p: Vector, h: Vector, t: Vector) -> float:
    seg = t - h
    l2 = seg.length_squared
    u = 0.0 if l2 < 1e-10 else max(0.0, min(1.0, (p - h).dot(seg) / l2))
    return (p - (h + seg * u)).length


def is_head_or_hair_point(p: Vector, meta: dict) -> bool:
    """Identify rigid head/hair/ponytail vertices that must stay 100% bound to `head`."""
    zn = meta["z_neck"]
    hmode = meta["hair_mode"]
    if hmode == "ponytail_r":
        # Full head + sweeping -X side ponytail; stay strictly behind T-pose right arm (arm y <= 0.06)
        if p.z > zn + 0.06 and abs(p.x) < 0.48:
            return True
        if p.z > zn - 0.16 and p.x < -0.12 and p.y > 0.105:
            return True
        if p.z > zn - 0.04 and p.y > 0.105 and abs(p.x) < 0.36:
            return True
        return False
    if hmode == "braids":
        if p.z > zn + 0.04 and abs(p.x) < 0.36:
            return True
        if p.z > zn - 0.05 and p.y > 0.08 and abs(p.x) < 0.24:
            return True
        return False
    # short hair
    return (p.z > zn + 0.04 and abs(p.x) < 0.36) or (p.z > zn - 0.04 and p.y > 0.08 and abs(p.x) < 0.20)


def in_a_pose_arm(p: Vector, meta: dict) -> bool:
    """Adaptive A-pose arm region along this character's measured shoulder->fingertip line."""
    if is_head_or_hair_point(p, meta):
        return False
    sh = meta["sh_l"]
    ft = meta["ft_l"]
    x_torso_max = meta.get("x_torso_max", 0.28)
    x, z = abs(p.x), p.z
    x_min_arm = sh.x + 0.015
    z_min_arm = ft.z - 0.16
    z_max_arm = sh.z + 0.12
    if x <= x_min_arm or not (z_min_arm <= z <= z_max_arm):
        return False
    # Anything strictly outside the torso/shorts cylinder is always arm/bracer/hand!
    if x > x_torso_max + 0.03:
        return True
    if z >= sh.z - 0.05:
        return True
    dz = max(0.08, sh.z - ft.z)
    x_line = sh.x + (sh.z - z) / dz * (ft.x - sh.x)
    margin = 0.12 if ft.x < 0.64 else 0.15
    return x > x_line - margin


def candidate_bones_for_point(p: Vector, pose_mode: str, meta: dict) -> list:
    """Restrict candidate deform bones anatomically so limbs/torso/L-R never cross-bleed."""
    arm_l = ["upperarm.l", "lowerarm.l", "wrist.l", "hand.l"]
    arm_r = ["upperarm.r", "lowerarm.r", "wrist.r", "hand.r"]
    leg_l = ["upperleg.l", "lowerleg.l", "foot.l", "toes.l"]
    leg_r = ["upperleg.r", "lowerleg.r", "foot.r", "toes.r"]

    if is_head_or_hair_point(p, meta):
        return ["head"]

    zn = meta["z_neck"]
    zh = meta["z_hip"]
    sh_x = meta["sh_l"].x
    sh_z = meta["sh_l"].z

    if pose_mode == "A":
        if in_a_pose_arm(p, meta) and p.x > 0:
            return arm_l + (["chest"] if p.x < sh_x + 0.12 else [])
        if in_a_pose_arm(p, meta) and p.x < 0:
            return arm_r + (["chest"] if p.x > -(sh_x + 0.12) else [])
    else:
        if p.x > sh_x and p.z > sh_z - 0.22:
            return arm_l + (["chest"] if p.x < sh_x + 0.14 else [])
        if p.x < -sh_x and p.z > sh_z - 0.22:
            return arm_r + (["chest"] if p.x > -(sh_x + 0.14) else [])

    if p.z < zh - 0.04:
        base = leg_l if p.x >= 0.0 else leg_r
        if meta["outfit"] == "skirt" and p.z > 0.63:
            return ["hips"] + base
        return base + (["hips"] if p.z > meta["z_crotch"] - 0.02 else [])

    cands = ["hips", "spine", "chest"] + (["head"] if p.z > zn - 0.08 and abs(p.x) < 0.22 else [])
    if p.x > sh_x - 0.06 and p.z > sh_z - 0.15:
        cands += ["upperarm.l"]
    elif p.x < -(sh_x - 0.06) and p.z > sh_z - 0.15:
        cands += ["upperarm.r"]
    if p.z < zh + 0.08:
        cands += ["upperleg.l"] if p.x >= 0.0 else ["upperleg.r"]
    return cands


def ensure_all_vertices_weighted(mesh_obj, arm_obj, deform_bone_names, pose_mode: str, meta: dict):
    """Assign smooth Gaussian capsule weights for any vertices left unweighted by ARMATURE_AUTO."""
    for bname in deform_bone_names:
        if bname not in mesh_obj.vertex_groups:
            mesh_obj.vertex_groups.new(name=bname)

    bone_segs = {}
    for bname in deform_bone_names:
        b = arm_obj.data.bones[bname]
        h = arm_obj.matrix_world @ b.head_local
        t = arm_obj.matrix_world @ b.tail_local
        bone_segs[bname] = (h, t)

    sigma = 0.090
    zero_count = 0
    for v in mesh_obj.data.vertices:
        total = sum(g.weight for g in v.groups)
        if total >= 1e-6:
            continue
        zero_count += 1
        p = mesh_obj.matrix_world @ v.co
        cands = candidate_bones_for_point(p, pose_mode, meta)
        scored = []
        for bname in cands:
            h, t = bone_segs[bname]
            d = seg_dist(p, h, t)
            scored.append((d, bname))
        scored.sort(key=lambda x: x[0])
        d_min = scored[0][0]
        top = scored[:4]
        weights = [(bname, math.exp(-((d - d_min) / sigma) ** 2) * (1.0 / (d + 0.02))) for d, bname in top]
        wsum = sum(w for _, w in weights)
        for bname, w in weights:
            nw = w / wsum
            if nw > 0.01:
                mesh_obj.vertex_groups[bname].add([v.index], nw, "REPLACE")
    return zero_count


def clean_a_pose_weights(mesh_obj, arm_obj, meta: dict):
    """Isolate head/hair, torso, arms, and L/R legs before rotating A-pose into T-pose."""
    vg_idx = {vg.name: vg.index for vg in mesh_obj.vertex_groups}
    arm_l = {vg_idx[n] for n in ("upperarm.l", "lowerarm.l", "wrist.l", "hand.l") if n in vg_idx}
    arm_r = {vg_idx[n] for n in ("upperarm.r", "lowerarm.r", "wrist.r", "hand.r") if n in vg_idx}
    leg_l = {vg_idx[n] for n in ("upperleg.l", "lowerleg.l", "foot.l", "toes.l") if n in vg_idx}
    leg_r = {vg_idx[n] for n in ("upperleg.r", "lowerleg.r", "foot.r", "toes.r") if n in vg_idx}
    head_vg = mesh_obj.vertex_groups.get("head")

    sh_x = meta["sh_l"].x
    sh_z = meta["sh_l"].z
    z_hip = meta["z_hip"]
    x_torso_max = meta.get("x_torso_max", 0.28)

    protected_head = set()
    for v in mesh_obj.data.vertices:
        p = mesh_obj.matrix_world @ v.co
        if head_vg is not None and is_head_or_hair_point(p, meta):
            for g in list(v.groups):
                if g.group != head_vg.index:
                    mesh_obj.vertex_groups[g.group].remove([v.index])
            head_vg.add([v.index], 1.0, "REPLACE")
            protected_head.add(v.index)
            continue

        if abs(p.x) < sh_x - 0.03 and p.z < sh_z + 0.04:
            for gi in arm_l | arm_r:
                mesh_obj.vertex_groups[gi].remove([v.index])

        if p.z < z_hip - 0.04:
            if p.x > 0.008:
                for gi in leg_r:
                    mesh_obj.vertex_groups[gi].remove([v.index])
            elif p.x < -0.008:
                for gi in leg_l:
                    mesh_obj.vertex_groups[gi].remove([v.index])

    set_active_object(mesh_obj)
    bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
    bpy.ops.object.vertex_group_smooth(group_select_mode="ALL", factor=0.32, repeat=2, expand=0.0)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Re-enforce non-arm (strictly in torso/shorts zone below elbow!) & head/ponytail protection
    for v in mesh_obj.data.vertices:
        p = mesh_obj.matrix_world @ v.co
        if v.index in protected_head and head_vg is not None:
            for g in list(v.groups):
                if g.group != head_vg.index:
                    mesh_obj.vertex_groups[g.group].remove([v.index])
            head_vg.add([v.index], 1.0, "REPLACE")
            continue
        if p.z < z_hip + 0.30 and abs(p.x) < x_torso_max + 0.03 and not in_a_pose_arm(p, meta):
            for gi in arm_l | arm_r:
                mesh_obj.vertex_groups[gi].remove([v.index])

    # Refill any vertices left unweighted after cleanup
    ensure_all_vertices_weighted(mesh_obj, arm_obj, DEFORM_BONES, pose_mode="A", meta=meta)

    bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    bpy.ops.object.mode_set(mode="OBJECT")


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
        tgt_leg = Vector((sx * 0.02, 0.0, -1.0)).normalized()
        q_leg = leg_vec.rotation_difference(tgt_leg)
        m_world = rig_a.matrix_world @ pb_up.matrix
        new_world = Matrix.Translation(h_hip) @ q_leg.to_matrix().to_4x4() @ Matrix.Translation(-h_hip) @ m_world
        pb_up.matrix = rig_a.matrix_world.inverted() @ new_world
        bpy.context.view_layer.update()

        pose_bone_to_world_dir(rig_a, "foot" + side, Vector((0.0, -0.68, -0.73)).normalized())
        pose_bone_to_world_dir(rig_a, "toes" + side, Vector((0.0, -1.0, 0.0)))

    bpy.ops.object.mode_set(mode="OBJECT")


def fit_barbarian_rig_to_tpose(arm_obj, mesh_obj, orig_bones, meta: dict):
    """Move Barbarian joints to match T-posed survivor while keeping exact bone directions & rolls."""
    pts = [mesh_obj.matrix_world @ v.co for v in mesh_obj.data.vertices]
    h = max(p.z for p in pts)

    def avg_pt(filt, default):
        sub = [p for p in pts if filt(p)]
        if not sub:
            return Vector(default)
        return sum(sub, Vector((0.0, 0.0, 0.0))) / len(sub)

    zn = meta["z_neck"]
    y_torso = meta["y_torso"]
    sh_z_est = meta["sh_l"].z
    sh_x_est = meta["sh_l"].x

    # Measure actual T-posed +X arm span (ignore -X ponytail!)
    arm_t = [p for p in pts if p.x > sh_x_est + 0.02 and abs(p.z - sh_z_est) < 0.22]
    x_tip = max(p.x for p in arm_t) if arm_t else 0.84
    arm_len = max(0.32, x_tip - sh_x_est)

    def arm_pt(frac: float) -> Vector:
        tx = sh_x_est + arm_len * frac
        sub = [p for p in arm_t if abs(p.x - tx) < 0.045]
        if sub:
            c = sum(sub, Vector()) / len(sub)
            return Vector((tx, clamp(c.y, y_torso - 0.06, y_torso + 0.06), c.z))
        return Vector((tx, y_torso, sh_z_est))

    sh_l = arm_pt(0.0)
    sh_l.y = clamp(sh_l.y, y_torso - 0.03, y_torso + 0.03)
    el_l = arm_pt(0.40)
    wr_l = arm_pt(0.75)
    hd_l = arm_pt(0.84)
    ft_l = arm_pt(0.98)

    z_hip = meta["z_hip"]
    hip_l = avg_pt(lambda p: 0.04 <= p.x <= 0.28 and abs(p.z - (z_hip - 0.03)) < 0.06, (meta["x_hip"], y_torso, z_hip))
    hip_l.z = z_hip
    knee_l = avg_pt(lambda p: 0.04 <= p.x <= 0.30 and 0.37 <= p.z <= 0.47, (hip_l.x, y_torso + 0.02, 0.41))
    ank_l = avg_pt(lambda p: 0.04 <= p.x <= 0.30 and 0.12 <= p.z <= 0.20, (hip_l.x, y_torso + 0.02, 0.16))
    foot_pts = [p for p in pts if p.x > 0.03 and p.z < 0.09]
    y_toe = min(p.y for p in foot_pts) if foot_pts else -0.20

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

    hips_h = Vector((0.0, y_torso, z_hip))
    spine_len = max(0.16, (zn - z_hip) * 0.28)
    chest_len = max(0.18, (zn - z_hip) * 0.34)
    spine_h = place_exact_dir("hips", hips_h, spine_len)
    chest_h = place_exact_dir("spine", spine_h, chest_len)
    place_exact_dir("chest", chest_h, max(0.18, zn - chest_h.z - 0.02))
    place_exact_dir("head", Vector((0.0, y_torso, zn)), min(0.50, max(0.25, h - zn - 0.04)))

    for side, sx in ((".l", 1.0), (".r", -1.0)):
        ua_h = Vector((sx * sh_l.x, sh_l.y, sh_l.z))
        len_ua = max(0.13, (el_l - sh_l).length)
        len_la = max(0.13, (wr_l - el_l).length)
        len_wr = max(0.035, (hd_l - wr_l).length)
        len_hd = max(0.055, (ft_l - hd_l).length)

        la_h = place_exact_dir("upperarm" + side, ua_h, len_ua)
        wr_h = place_exact_dir("lowerarm" + side, la_h, len_la)
        hd_h = place_exact_dir("wrist" + side, wr_h, len_wr)
        place_exact_dir("hand" + side, hd_h, len_hd)

        hs_off = hs_offset_l if sx > 0 else hs_offset_r
        hand_ratio = len_hd / max(0.01, orig_bones["hand" + side]["len"])
        hs_h = hd_h + Vector((hs_off.x * hand_ratio, hs_off.y, hs_off.z * 0.72))
        place_exact_dir("handslot" + side, hs_h, orig_bones["handslot" + side]["len"])

    for side, sx in ((".l", 1.0), (".r", -1.0)):
        ul_h = Vector((sx * clamp(hip_l.x, 0.11, 0.20), hip_l.y, z_hip))
        dir_ul = orig_bones["upperleg" + side]["dir"]
        dir_ll = orig_bones["lowerleg" + side]["dir"]
        dir_ft = orig_bones["foot" + side]["dir"]

        len_ul = max(0.14, (knee_l.z - ul_h.z) / dir_ul.z)
        ll_h = place_exact_dir("upperleg" + side, ul_h, len_ul)
        len_ll = max(0.10, (ank_l.z - ll_h.z) / dir_ll.z)
        ft_h = place_exact_dir("lowerleg" + side, ll_h, len_ll)
        len_ft = max(0.08, (0.026 - ft_h.z) / dir_ft.z)
        to_h = place_exact_dir("foot" + side, ft_h, len_ft)
        len_to = max(0.08, abs(y_toe - to_h.y) * 0.85)
        place_exact_dir("toes" + side, to_h, len_to)

    bpy.ops.object.mode_set(mode="OBJECT")


def clean_t_pose_weights(mesh_obj, arm_obj, meta: dict, legacy_crotch: bool = False):
    """
    Apply clean anatomical weight masks and smooth transitions on the T-posed mesh bound to Rig.
    2026-12-15 improvements:
      - `shorts`: hard L/R leg separation all the way up through the crotch/shorts zone + zero `hips`
        anchor on the shorts hem below `z_crotch - 0.02`, eliminating the webbed-skirt crotch stretch.
      - `skirt`: elevated pelvis (`hips`) weight on the skirt body with gentle L/R thigh blend at the hem
        so thighs do not poke through the skirt during Walking_A / Running_B.
      - `ponytail_r` / `braids`: full head/ponytail protection so hair follows `head` without arm pull or body clipping.
    """
    vg_idx = {vg.name: vg.index for vg in mesh_obj.vertex_groups}
    arm_l = {vg_idx[n] for n in ("upperarm.l", "lowerarm.l", "wrist.l", "hand.l") if n in vg_idx}
    arm_r = {vg_idx[n] for n in ("upperarm.r", "lowerarm.r", "wrist.r", "hand.r") if n in vg_idx}
    leg_l = {vg_idx[n] for n in ("upperleg.l", "lowerleg.l", "foot.l", "toes.l") if n in vg_idx}
    leg_r = {vg_idx[n] for n in ("upperleg.r", "lowerleg.r", "foot.r", "toes.r") if n in vg_idx}
    trunk = {vg_idx[n] for n in ("hips", "spine", "chest", "head") if n in vg_idx}
    head_vg = mesh_obj.vertex_groups.get("head")
    chest_vg = mesh_obj.vertex_groups.get("chest")
    hips_vg = mesh_obj.vertex_groups.get("hips")
    ul_l_vg = mesh_obj.vertex_groups.get("upperleg.l")
    ul_r_vg = mesh_obj.vertex_groups.get("upperleg.r")

    zn = meta["z_neck"]
    zh = meta["z_hip"]
    zc = meta["z_crotch"]
    sh_x = meta["sh_l"].x
    sh_z = meta["sh_l"].z
    outfit = meta["outfit"]
    hmode = meta["hair_mode"]

    protected_head = set()
    left_legs = set()
    right_legs = set()
    shorts_no_hips = set()
    skirt_verts = {}  # v.index -> (w_hips, w_ul_l, w_ul_r)

    def enforce_masks():
        for v in mesh_obj.data.vertices:
            p = mesh_obj.matrix_world @ v.co

            # 1. Head & Hair / Ponytail protection
            if head_vg is not None and is_head_or_hair_point(p, meta):
                for g in list(v.groups):
                    if g.group != head_vg.index:
                        mesh_obj.vertex_groups[g.group].remove([v.index])
                head_vg.add([v.index], 1.0, "REPLACE")
                protected_head.add(v.index)
                continue

            if head_vg is not None and not is_head_or_hair_point(p, meta) and p.z < zn - 0.04:
                head_vg.remove([v.index])

            # Smooth neck transition (and front braids blend for female_v2)
            neck_lo = zn - 0.06
            neck_hi = zn + 0.04
            if neck_lo <= p.z <= neck_hi and abs(p.x) < 0.22 and head_vg is not None and chest_vg is not None:
                t = clamp((p.z - neck_lo) / max(0.01, neck_hi - neck_lo), 0.0, 1.0)
                if hmode == "braids" and p.y < -0.09 and abs(p.x) > 0.08:
                    # Front braids dipping onto chest follow head mostly with slight chest anchor
                    t = max(t, 0.65)
                for g in list(v.groups):
                    if g.group not in (head_vg.index, chest_vg.index):
                        mesh_obj.vertex_groups[g.group].remove([v.index])
                head_vg.add([v.index], t, "REPLACE")
                chest_vg.add([v.index], 1.0 - t, "REPLACE")
                continue

            # 2. Arms vs Torso separation
            if abs(p.x) < sh_x - 0.05 and p.z < sh_z - 0.08:
                for gi in arm_l | arm_r:
                    mesh_obj.vertex_groups[gi].remove([v.index])
            if abs(p.x) > sh_x + 0.14 and not is_head_or_hair_point(p, meta):
                for gi in trunk | leg_l | leg_r:
                    mesh_obj.vertex_groups[gi].remove([v.index])
                for gi in (arm_r if p.x > 0 else arm_l):
                    mesh_obj.vertex_groups[gi].remove([v.index])

            if zh - 0.06 <= p.z <= zh + 0.26 and abs(p.x) < 0.34:
                for gi in arm_l | arm_r:
                    mesh_obj.vertex_groups[gi].remove([v.index])

            # 3. Lower body: Shorts vs Skirt vs Legacy crotch
            if legacy_crotch:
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
            elif outfit == "skirt":
                # Skirt sits over z in [0.64, zh + 0.16]; below 0.64 are legs/leggings
                z_hem = 0.64
                z_waist = zh + 0.14
                if z_hem <= p.z <= z_waist and abs(p.x) < 0.32 and hips_vg and ul_l_vg and ul_r_vg:
                    u = clamp((p.z - z_hem) / max(0.05, z_waist - z_hem), 0.0, 1.0)
                    # High pelvis weight (0.58 at hem -> 0.90 at waist) + smooth matching-side leg follow
                    # so skirt swings gently with the thigh without tearing or thigh poke-through!
                    w_hips = 0.58 + 0.32 * u
                    w_leg_tot = 1.0 - w_hips
                    lr = clamp(0.5 + p.x / 0.14, 0.0, 1.0)
                    w_l = w_leg_tot * lr
                    w_r = w_leg_tot * (1.0 - lr)
                    for g in list(v.groups):
                        mesh_obj.vertex_groups[g.group].remove([v.index])
                    hips_vg.add([v.index], w_hips, "REPLACE")
                    if w_l > 0.02:
                        ul_l_vg.add([v.index], w_l, "REPLACE")
                    if w_r > 0.02:
                        ul_r_vg.add([v.index], w_r, "REPLACE")
                    skirt_verts[v.index] = (w_hips, w_l, w_r)
                elif p.z < z_hem:
                    for gi in arm_l | arm_r:
                        mesh_obj.vertex_groups[gi].remove([v.index])
                    if hips_vg:
                        hips_vg.remove([v.index])
                        shorts_no_hips.add(v.index)
                    if p.x > 0.008:
                        left_legs.add(v.index)
                        for gi in leg_r:
                            mesh_obj.vertex_groups[gi].remove([v.index])
                    elif p.x < -0.008:
                        right_legs.add(v.index)
                        for gi in leg_l:
                            mesh_obj.vertex_groups[gi].remove([v.index])
            else:
                # SHORTS: crisp L/R leg separation all the way through crotch & shorts hem!
                z_split_top = zh + 0.06
                if p.z < z_split_top:
                    for gi in arm_l | arm_r:
                        mesh_obj.vertex_groups[gi].remove([v.index])
                    if p.x > 0.006:
                        left_legs.add(v.index)
                        for gi in leg_r:
                            mesh_obj.vertex_groups[gi].remove([v.index])
                    elif p.x < -0.006:
                        right_legs.add(v.index)
                        for gi in leg_l:
                            mesh_obj.vertex_groups[gi].remove([v.index])

                    # Below crotch - 0.01: shorts legs move 100% with their thigh (no `hips` tether!)
                    if p.z < zc - 0.01 and hips_vg is not None:
                        hips_vg.remove([v.index])
                        shorts_no_hips.add(v.index)
                        # Ensure vertex still has weight on its own upperleg if it was mostly hips before
                        if sum(g.weight for g in v.groups) < 0.05:
                            target_ul = ul_l_vg if p.x >= 0.0 else ul_r_vg
                            if target_ul:
                                target_ul.add([v.index], 1.0, "REPLACE")
                    elif zc - 0.01 <= p.z <= z_split_top and hips_vg and ul_l_vg and ul_r_vg:
                        # Smooth vertical transition from thigh (0% hips at zc-0.01) to pelvis (85% hips at z_split_top)
                        t = clamp((p.z - (zc - 0.01)) / max(0.04, z_split_top - (zc - 0.01)), 0.0, 1.0)
                        w_hips = 0.85 * t
                        w_leg = 1.0 - w_hips
                        if abs(p.x) > 0.006:
                            target_ul = ul_l_vg if p.x > 0.0 else ul_r_vg
                            for g in list(v.groups):
                                if g.group not in (hips_vg.index, target_ul.index):
                                    mesh_obj.vertex_groups[g.group].remove([v.index])
                            hips_vg.add([v.index], w_hips, "REPLACE")
                            target_ul.add([v.index], w_leg, "REPLACE")

            # 4. Foot vs toes under ankle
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
    bpy.ops.object.vertex_group_smooth(
        group_select_mode="ALL", factor=0.35, repeat=4 if legacy_crotch else 2, expand=0.0
    )
    bpy.ops.object.mode_set(mode="OBJECT")

    # Re-enforce hard barriers after smoothing so weights never bleed back across crotch/head/legs!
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
    if hips_vg is not None:
        for idx in shorts_no_hips:
            hips_vg.remove([idx])
            v = mesh_obj.data.vertices[idx]
            if sum(g.weight for g in v.groups) < 0.05:
                p = mesh_obj.matrix_world @ v.co
                target_ul = ul_l_vg if p.x >= 0.0 else ul_r_vg
                if target_ul:
                    target_ul.add([idx], 1.0, "REPLACE")
    if outfit == "skirt" and hips_vg and ul_l_vg and ul_r_vg:
        for idx, (wh, wl, wr) in skirt_verts.items():
            v = mesh_obj.data.vertices[idx]
            for g in list(v.groups):
                if g.group not in (hips_vg.index, ul_l_vg.index, ul_r_vg.index):
                    mesh_obj.vertex_groups[g.group].remove([idx])
            hips_vg.add([idx], wh, "REPLACE")
            if wl > 0.02:
                ul_l_vg.add([idx], wl, "REPLACE")
            if wr > 0.02:
                ul_r_vg.add([idx], wr, "REPLACE")

    if head_vg is not None:
        for v in mesh_obj.data.vertices:
            p = mesh_obj.matrix_world @ v.co
            if not is_head_or_hair_point(p, meta) and p.z < zn - 0.04:
                head_vg.remove([v.index])

    # Refill any vertices left unweighted after cleanup so GLB JOINTS_0 never gets out-of-range indices
    ensure_all_vertices_weighted(mesh_obj, arm_obj, DEFORM_BONES, pose_mode="T", meta=meta)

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

    skin["joints"] = [old_joints[old_i] for old_i in perm]

    acc_ibm = gltf["accessors"][skin["inverseBindMatrices"]]
    bv_ibm = gltf["bufferViews"][acc_ibm["bufferView"]]
    ibm_off = bv_ibm.get("byteOffset", 0) + acc_ibm.get("byteOffset", 0)
    old_ibm = bytes(b_bytes[ibm_off : ibm_off + len(perm) * 64])
    for new_i, old_i in enumerate(perm):
        b_bytes[ibm_off + new_i * 64 : ibm_off + (new_i + 1) * 64] = old_ibm[old_i * 64 : (old_i + 1) * 64]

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
                    n_j = len(inv_perm)
                    struct.pack_into(
                        fmt,
                        b_bytes,
                        off,
                        inv_perm[j0] if j0 < n_j else 0,
                        inv_perm[j1] if j1 < n_j else 0,
                        inv_perm[j2] if j2 < n_j else 0,
                        inv_perm[j3] if j3 < n_j else 0,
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


def curl_fingers_to_fist(mesh_obj, arm_obj):
    """Curl open fingers around the weapon grip center (handslot) into a fist."""
    pts = mesh_obj.data.vertices
    for side, sx in ((".l", 1.0), (".r", -1.0)):
        hb = arm_obj.data.bones["hand" + side]
        hs = arm_obj.data.bones["handslot" + side]
        kx = abs((arm_obj.matrix_world @ hb.tail_local).x) - 0.02
        hs_z = (arm_obj.matrix_world @ hs.head_local).z
        fing = [v for v in pts if sx * v.co.x > kx and abs(v.co.z - hs_z) < 0.14]
        if not fing:
            continue
        tip = max(sx * v.co.x for v in fing)
        z_ref = sum(v.co.z for v in fing) / len(fing)
        length = tip - kx
        if length < 0.02:
            continue
        rb = max(0.015, length / 3.3)
        cz = z_ref - rb
        for v in fing:
            d = sx * v.co.x - kx
            r = rb + (v.co.z - z_ref)
            th = d / rb
            v.co.x = sx * (kx + r * math.sin(th))
            v.co.z = cz + r * math.cos(th)
        print(f"[fist] {side}: 손가락 점 {len(fing)}개, 길이 {length:.3f}, 굽힘 반지름 {rb:.3f}")
    mesh_obj.data.update()


RUN_ARM_SETTINGS = {
    "Running_A": (32.0, 60.0),
    "Running_B": (48.0, 85.0),
}


def rework_run_arms(arm_obj):
    """Re-key Running_A / Running_B arms to swing naturally beside torso instead of sticking out wide."""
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
        leg = {".l": [], ".r": []}
        for f in frames:
            scene.frame_set(f)
            for side in leg:
                pb = arm_obj.pose.bones["upperleg" + side]
                d = ((mw @ pb.tail) - (mw @ pb.head)).normalized()
                leg[side].append(math.atan2(-d.y, -d.z))
        for i, f in enumerate(frames):
            scene.frame_set(f)
            chest = arm_obj.pose.bones["chest"]
            r_delta = (mw @ chest.matrix).to_3x3() @ (mw @ chest.bone.matrix_local).to_3x3().inverted()
            for side, sx in ((".l", 1.0), (".r", -1.0)):
                vals = leg[side]
                lo, hi = min(vals), max(vals)
                half = max(1e-3, (hi - lo) * 0.5)
                a = -math.radians(swing_deg) * ((vals[i] - (lo + hi) * 0.5) / half)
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
    raw_min, raw_max = world_bbox_objs([char_obj])
    orig_height_m = raw_max.z - raw_min.z

    # Remove detached floating TRELLIS specks BEFORE scaling/rigging
    removed_floaters_count, removed_floaters_tris = remove_floating_fragments(
        char_obj, min_dist_m=args.floater_dist_mm / 1000.0
    )

    if abs(args.rot_z) > 1e-5:
        char_obj.rotation_euler[2] += math.radians(args.rot_z)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    cmin, cmax = world_bbox_objs([char_obj])
    scale_f = h_ref / max(1e-6, cmax.z - cmin.z)
    char_obj.scale = (scale_f, scale_f, scale_f)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    cmin, cmax = world_bbox_objs([char_obj])
    # Center X symmetrically by torso (not side ponytail!) so legs & spine align cleanly at X=0
    pts_scaled = [char_obj.matrix_world @ v.co for v in char_obj.data.vertices]
    lower_pts = [p for p in pts_scaled if p.z < cmin.z + 1.25]
    cx = (min(p.x for p in lower_pts) + max(p.x for p in lower_pts)) * 0.5 if lower_pts else (cmin.x + cmax.x) * 0.5
    cy = (min(p.y for p in lower_pts) + max(p.y for p in lower_pts)) * 0.5 if lower_pts else (cmin.y + cmax.y) * 0.5
    char_obj.location = Vector((-cx, -cy, -cmin.z))
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # 3. A-pose -> T-pose via temporary Rig_A
    rig_a_data = arm.data.copy()
    rig_a_data.name = "Rig_A_Data"
    rig_a = bpy.data.objects.new("Rig_A", rig_a_data)
    bpy.context.scene.collection.objects.link(rig_a)
    rig_a.matrix_world = arm.matrix_world.copy()
    rig_a.animation_data_clear()

    a_landmarks, meta = measure_a_pose_landmarks(char_obj, hair_mode=args.hair_mode, outfit=args.outfit)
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

    zero_a = ensure_all_vertices_weighted(char_obj, rig_a, DEFORM_BONES, pose_mode="A", meta=meta)
    clean_a_pose_weights(char_obj, rig_a, meta)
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
    fit_barbarian_rig_to_tpose(arm, char_obj, orig_bones, meta)

    # 4-1. Curl open fingers into a fist around weapon grip
    curl_fingers_to_fist(char_obj, arm)

    # 5. Skin T-posed mesh to original Rig + cleanup weights
    for b in arm.data.bones:
        b.use_deform = b.name in DEFORM_BONES

    bpy.ops.object.select_all(action="DESELECT")
    char_obj.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")

    zero_t = ensure_all_vertices_weighted(char_obj, arm, DEFORM_BONES, pose_mode="T", meta=meta)
    clean_t_pose_weights(char_obj, arm, meta, legacy_crotch=args.legacy_crotch)

    for b in arm.data.bones:
        b.use_deform = True

    # 5-1. Rework Running_A/B arms to swing naturally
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

    final_min, final_max = world_bbox_objs([char_obj])
    final_tris = count_tris(char_obj)
    stats = {
        "name": args.name,
        "outfit": args.outfit,
        "hair_mode": args.hair_mode,
        "output_glb": args.output,
        "orig_height_m": round(orig_height_m, 4),
        "rigged_height_m": round(final_max.z - final_min.z, 4),
        "h_ref_m": round(h_ref, 4),
        "scale_factor": round(scale_f, 4),
        "orig_tris": orig_tris,
        "removed_floaters_count": removed_floaters_count,
        "removed_floaters_tris": removed_floaters_tris,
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
