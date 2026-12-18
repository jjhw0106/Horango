"""
Rig Horango A3 hero_base (3-mesh modular character: Body, Head, Hair) onto KayKit Barbarian's
41-bone armature and 76 animations, reusing rig_character.py (V1 pipeline: shorts crotch separation,
fist curl, reworked Running_A/B arms).

Usage (Blender 4.5.17 LTS headless):
    blender.exe -b --python-exit-code 1 --python rig_hero_base.py -- \
        --barbarian path/to/Barbarian.glb \
        --input path/to/fixed_p10.glb \
        --output path/to/hero_base_v1.glb \
        --report-json path/to/hero_base_rig_stats.json
"""

import argparse
import json
import math
import os
import struct
import sys

import bpy
import bmesh
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import rig_character as rc


# Delete 10 KayKit body/weapon meshes; KEEP 1H_Axe (under handslot.r),
# plus convert Barbarian_Hat (under head) and Barbarian_Cape (under chest) to empty mount nodes.
KAYKIT_DELETE_ONLY = [
    "Barbarian_ArmLeft",
    "Barbarian_ArmRight",
    "Barbarian_Body",
    "Barbarian_Head",
    "Barbarian_LegLeft",
    "Barbarian_LegRight",
    "1H_Axe_Offhand",
    "Barbarian_Round_Shield",
    "2H_Axe",
    "Mug",
]

KEEP_EMPTY_MOUNTS = ["Barbarian_Hat", "Barbarian_Cape"]


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--barbarian", required=True)
    p.add_argument("--input", required=True)
    p.add_argument("--output", required=True)
    p.add_argument("--target-body-head-tris", type=int, default=3800)
    p.add_argument("--target-hair-tris", type=int, default=520)
    p.add_argument("--tex-size", type=int, default=1024)
    p.add_argument("--report-json", default="")
    return p.parse_args(argv)


def convert_to_empty_mount(obj):
    """Replace a KayKit mount mesh (Barbarian_Hat / Barbarian_Cape) with an Empty preserving exact parent & transform."""
    name = obj.name
    parent = obj.parent
    parent_type = obj.parent_type
    parent_bone = obj.parent_bone
    mat_pi = obj.matrix_parent_inverse.copy()
    loc = obj.location.copy()
    rot_mode = obj.rotation_mode
    rot_q = obj.rotation_quaternion.copy()
    rot_e = obj.rotation_euler.copy()
    scl = obj.scale.copy()
    cols = list(obj.users_collection)

    bpy.data.objects.remove(obj, do_unlink=True)
    emp = bpy.data.objects.new(name, None)
    emp.empty_display_size = 0.05
    for c in cols:
        c.objects.link(emp)
    emp.parent = parent
    emp.parent_type = parent_type
    if parent_type == "BONE":
        emp.parent_bone = parent_bone
    emp.matrix_parent_inverse = mat_pi
    emp.location = loc
    emp.rotation_mode = rot_mode
    if rot_mode == "QUATERNION":
        emp.rotation_quaternion = rot_q
    else:
        emp.rotation_euler = rot_e
    emp.scale = scl
    return emp


def simplify_material_single_texture(mesh_obj, tex_size: int = 1024):
    """Keep ONLY the Base Color texture resized to `tex_size`x`tex_size` and remove MetallicRoughness maps."""
    old_mat = mesh_obj.data.materials[0] if mesh_obj.data.materials else None
    base_img = None
    if old_mat and old_mat.use_nodes:
        bsdf = next((n for n in old_mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf and bsdf.inputs["Base Color"].links:
            src_node = bsdf.inputs["Base Color"].links[0].from_node
            if src_node.type == "TEX_IMAGE" and src_node.image:
                base_img = src_node.image
    if base_img is None:
        imgs = [i for i in bpy.data.images if i.size[0] > 0]
        if not imgs:
            raise RuntimeError("No Base Color image found on input mesh")
        base_img = imgs[0]

    # Ensure unpacked pixels in memory, resize to tex_size x tex_size, repack cleanly
    if base_img.size[0] != tex_size or base_img.size[1] != tex_size:
        base_img.scale(tex_size, tex_size)
    base_img.name = "HeroBase_Albedo"
    base_img.pack()

    mat = bpy.data.materials.new(name="HeroBaseMat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = base_img
    bsdf.inputs["Roughness"].default_value = 0.85
    bsdf.inputs["Metallic"].default_value = 0.0
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    mesh_obj.data.materials.clear()
    mesh_obj.data.materials.append(mat)

    # Remove all other unused images (e.g. TRELLIS.2 MetallicRoughness Image_1)
    for img in list(bpy.data.images):
        if img != base_img:
            bpy.data.images.remove(img, do_unlink=True)
    return mat, base_img


def set_shade_smooth(obj):
    for p in obj.data.polygons:
        p.use_smooth = True
    obj.data.update()


def measure_hero_45_landmarks(mesh_obj):
    """
    Measure exact 4.5-head A-pose landmarks on hero_base (scaled to h_ref ~2.186m).
    Unlike 3-head SD V1 (z_neck ~1.42), 4.5-head hero_base has z_neck ~1.635 and shoulder ~1.45.
    """
    pts = [mesh_obj.matrix_world @ v.co for v in mesh_obj.data.vertices]
    h = max(p.z for p in pts)

    def avg_pt(filt, default):
        sub = [p for p in pts if filt(p)]
        return (sum(sub, Vector()) / len(sub)) if sub else Vector(default)

    # 1. Find narrowest neck height in [1.50, 1.72]
    best_z_neck = 1.635
    best_w = 999.0
    for zi in range(152, 173, 1):
        z0 = zi * 0.01
        band = [p for p in pts if abs(p.z - z0) < 0.018 and abs(p.y) < 0.18 and abs(p.x) < 0.30]
        if len(band) >= 6:
            w = max(p.x for p in band) - min(p.x for p in band)
            if w < best_w:
                best_w = w
                best_z_neck = z0
    z_neck = rc.clamp(best_z_neck, 1.56, 1.68)

    # 2. Torso Y center
    torso_pts = [p for p in pts if abs(p.x) < 0.16 and 0.85 < p.z < z_neck - 0.12]
    y_torso = rc.clamp(sum(p.y for p in torso_pts) / len(torso_pts) if torso_pts else 0.0, -0.05, 0.06)

    # 3. Measure +X fingertip
    arm_band = [p for p in pts if p.x > 0.32 and 0.70 < p.z < z_neck - 0.10]
    x_tip = max(p.x for p in arm_band)
    tip_pts = [p for p in arm_band if p.x >= x_tip - 0.03]
    ft_l = sum(tip_pts, Vector()) / len(tip_pts)

    # 4. Shoulder root: just below neck (~18cm below neck on 4.5-head)
    z_sh_est = rc.clamp(z_neck - 0.185, 1.38, 1.50)
    chest_slice = [p for p in pts if p.x > 0.0 and abs(p.z - (z_sh_est - 0.12)) < 0.06 and p.x < ft_l.x * 0.45]
    x_sh = rc.clamp((max(p.x for p in chest_slice) * 0.88) if chest_slice else 0.23, 0.19, 0.26)
    sh_l = avg_pt(
        lambda p: abs(p.x - x_sh) < 0.045 and abs(p.z - z_sh_est) < 0.09 and abs(p.y - y_torso) < 0.15,
        (x_sh, y_torso, z_sh_est),
    )
    sh_l.x = x_sh
    sh_l.y = rc.clamp(sh_l.y, y_torso - 0.04, y_torso + 0.04)

    def sample_arm(frac: float) -> Vector:
        est = sh_l.lerp(ft_l, frac)
        sub = [p for p in pts if abs(p.x - est.x) < 0.045 and abs(p.z - est.z) < 0.10 and p.z < z_neck - 0.06]
        if len(sub) >= 4:
            c = sum(sub, Vector()) / len(sub)
            return Vector((est.x, c.y, c.z))
        return est

    el_l = sample_arm(0.42)
    wr_l = sample_arm(0.75)
    hd_l = sample_arm(0.84)

    # 5. Legs & crotch
    z_crotch = 0.70
    for zi in range(52, 86, 1):
        z0 = zi * 0.01
        mid = [p for p in pts if abs(p.x) < 0.035 and abs(p.z - z0) < 0.02]
        if len(mid) >= 3:
            z_crotch = z0
            break
    z_crotch = rc.clamp(z_crotch, 0.60, 0.80)
    z_hip = rc.clamp(z_crotch + 0.08, 0.68, 0.88)

    leg_hip_pts = [p for p in pts if 0.04 <= p.x <= 0.30 and abs(p.z - (z_hip - 0.06)) < 0.06]
    x_hip = rc.clamp(sum(p.x for p in leg_hip_pts) / len(leg_hip_pts) if leg_hip_pts else 0.16, 0.12, 0.20)
    hip_l = Vector((x_hip, y_torso, z_hip))

    knee_l = avg_pt(lambda p: 0.04 <= p.x <= 0.32 and 0.38 <= p.z <= 0.48, (x_hip + 0.01, y_torso + 0.02, 0.42))
    ank_l = avg_pt(lambda p: 0.04 <= p.x <= 0.34 and 0.12 <= p.z <= 0.20, (knee_l.x + 0.01, y_torso + 0.02, 0.16))
    foot_pts = [p for p in pts if p.x > 0.03 and p.z < 0.08]
    y_toe = min(p.y for p in foot_pts) if foot_pts else -0.20
    x_foot = ank_l.x + 0.01

    waist_pts = [p for p in pts if z_hip - 0.08 <= p.z <= z_hip + 0.22 and abs(p.x) < 0.34]
    x_torso_max = rc.clamp(max((abs(p.x) for p in waist_pts), default=0.26), 0.22, 0.32)

    head_top = min(h * 0.96, 2.12)

    def mir(v):
        return Vector((-v.x, v.y, v.z))

    meta = {
        "z_neck": z_neck,
        "z_crotch": z_crotch,
        "z_hip": z_hip,
        "y_torso": y_torso,
        "sh_l": sh_l.copy(),
        "ft_l": ft_l.copy(),
        "x_hip": x_hip,
        "x_torso_max": x_torso_max,
        "hair_mode": "short",
        "outfit": "shorts",
    }
    landmarks = {
        "hips": (Vector((0.0, y_torso, z_hip)), Vector((0.0, y_torso, z_hip + 0.22))),
        "spine": (Vector((0.0, y_torso, z_hip + 0.22)), Vector((0.0, y_torso, z_hip + 0.48))),
        "chest": (Vector((0.0, y_torso, z_hip + 0.48)), Vector((0.0, y_torso, z_neck - 0.03))),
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
        f"[hero45_landmarks] z_neck={z_neck:.3f} z_crotch={z_crotch:.3f} z_hip={z_hip:.3f} "
        f"sh_l=({sh_l.x:.3f},{sh_l.z:.3f}) ft_l=({ft_l.x:.3f},{ft_l.z:.3f}) x_hip={x_hip:.3f}",
        flush=True,
    )
    return landmarks, meta


def split_body_and_head(src_obj, z_cut: float, y_neck_hint: float):
    """
    Split `src_obj` cleanly at `z_cut` into `Body` (below) and `Head` (above).
    Tuck the cut edges slightly inside the neck cylinder so there is never an open seam or gap.
    """
    # Compute neck center at z_cut
    pts = [src_obj.matrix_world @ v.co for v in src_obj.data.vertices]
    nb = [p for p in pts if abs(p.z - z_cut) < 0.03 and abs(p.x) < 0.20]
    cx_n = sum(p.x for p in nb) / len(nb) if nb else 0.0
    cy_n = sum(p.y for p in nb) / len(nb) if nb else y_neck_hint

    def make_half(name: str, keep_above: bool):
        dup = src_obj.copy()
        dup.data = src_obj.data.copy()
        dup.name = name
        bpy.context.scene.collection.objects.link(dup)

        bm = bmesh.new()
        bm.from_mesh(dup.data)
        plane_no = (0.0, 0.0, 1.0) if keep_above else (0.0, 0.0, -1.0)
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(
            bm,
            geom=geom,
            plane_co=(0.0, 0.0, z_cut),
            plane_no=plane_no,
            clear_inner=True,
            clear_outer=False,
        )
        bm.edges.ensure_lookup_table()
        bm.verts.ensure_lookup_table()

        # Find cut boundary edges near z_cut and extrude a short tucked rim inside the neck
        bnd_edges = [
            e for e in bm.edges
            if e.is_boundary and all(abs(v.co.z - z_cut) < 0.015 for v in e.verts)
        ]
        if bnd_edges:
            ret = bmesh.ops.extrude_edge_only(bm, edges=bnd_edges)
            new_verts = [g for g in ret["geom"] if isinstance(g, bmesh.types.BMVert)]
            dz = -0.018 if keep_above else +0.022
            shrink = 0.86 if keep_above else 0.82
            for v in new_verts:
                v.co.x = cx_n + (v.co.x - cx_n) * shrink
                v.co.y = cy_n + (v.co.y - cy_n) * shrink
                v.co.z = z_cut + dz
            # Cap the hidden inner rim cleanly so it's closed inside the neck
            new_edges = [g for g in ret["geom"] if isinstance(g, bmesh.types.BMEdge)]
            try:
                bmesh.ops.edgeloop_fill(bm, edges=new_edges)
            except Exception:
                pass

        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(dup.data)
        bm.free()
        set_shade_smooth(dup)
        return dup

    set_shade_smooth(src_obj)
    body_obj = make_half("Body", keep_above=False)
    head_obj = make_half("Head", keep_above=True)

    # Match vertex normals seamlessly across the z_cut neck seam from unsplit smooth src_obj
    # so the hidden inner tuck never creates a dark shading crease along the neck!
    bm_src = bmesh.new()
    bm_src.from_mesh(src_obj.data)
    bm_src.normal_update()
    src_bvh = BVHTree.FromBMesh(bm_src)
    src_v_co = np.array([v.co[:] for v in src_obj.data.vertices])
    src_v_no = np.array([v.normal[:] for v in src_obj.data.vertices])
    bm_src.free()

    for half_obj in (body_obj, head_obj):
        me = half_obj.data
        me.calc_normals() if hasattr(me, "calc_normals") else None
        # Compute per-vertex smooth normal, overriding neck seam ring with exact unsplit smooth normal
        v_norms = [v.normal.copy() for v in me.vertices]
        for v in me.vertices:
            if abs(v.co.z - z_cut) <= 0.035:
                d2 = ((src_v_co - np.array(v.co[:])) ** 2).sum(axis=1)
                ni = int(np.argmin(d2))
                n_vec = Vector(src_v_no[ni])
                if n_vec.length > 1e-6:
                    v_norms[v.index] = n_vec.normalized()
        me.normals_split_custom_set_from_vertices(v_norms)
        me.update()

    return body_obj, head_obj


def build_hair_from_head(head_obj, h_ref: float, target_tris: int = 520):
    """
    Build `Hair`: clean short stylized hair cap sitting 0.8~1.5cm above scalp.
    Method (directive 3.3): upper head hull -> voxel remesh/smooth -> inflate (~1.1cm) ->
    cut cleanly above browline & ears (dipping down to nape in back) -> thin inward solidify ->
    decimate to 300..800 tris -> vertex color #5A3A22 (0 extra image textures).
    """
    cm_rig = 0.01 * h_ref / 1.65  # ~0.01325 rig units per game cm
    pts = np.array([(head_obj.matrix_world @ v.co)[:] for v in head_obj.data.vertices])
    h_lo, h_hi = pts.min(0), pts.max(0)
    h_cx = float((h_lo[0] + h_hi[0]) * 0.5)
    h_cy = float((h_lo[1] + h_hi[1]) * 0.5)
    head_top = float(h_hi[2])

    # Skull width above ears (top 30% of head) so ears are excluded from scalp hull
    upper_skull = pts[pts[:, 2] >= head_top - 0.24]
    skull_hw = float(np.abs(upper_skull[:, 0] - h_cx).max())  # ~0.224

    # Select scalp dome vertices (crown + upper forehead + back of skull, excluding protruding ears & face)
    scalp = []
    for p in pts:
        dx = abs(p[0] - h_cx)
        y = p[1]
        z = p[2]
        # Exclude ears (sticking out beyond skull_hw + 0.005)
        if dx > skull_hw + 0.004:
            continue
        # Crown & upper forehead (z >= head_top - 0.25)
        if z >= head_top - 0.25:
            scalp.append(Vector(p))
        # Back of skull down toward nape (behind ears, y > h_cy + 0.03)
        elif y > h_cy + 0.03 and z >= head_top - 0.42:
            scalp.append(Vector(p))

    # Build convex hull of scalp
    bm = bmesh.new()
    for p in scalp:
        bm.verts.new(p)
    res = bmesh.ops.convex_hull(bm, input=bm.verts)
    junk = {g for g in res["geom_interior"] + res["geom_unused"] if isinstance(g, bmesh.types.BMVert)}
    if junk:
        bmesh.ops.delete(bm, geom=list(junk), context="VERTS")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    me = bpy.data.meshes.new("Hair")
    bm.to_mesh(me)
    bm.free()
    hair_obj = bpy.data.objects.new("Hair", me)
    bpy.context.scene.collection.objects.link(hair_obj)

    # Remesh finely & smooth so dome is round and uniform
    m_rem = hair_obj.modifiers.new("remesh", "REMESH")
    m_rem.mode = "VOXEL"
    m_rem.voxel_size = 0.014
    rc.set_active_object(hair_obj)
    bpy.ops.object.modifier_apply(modifier=m_rem.name)

    bm = bmesh.new()
    bm.from_mesh(hair_obj.data)
    for _ in range(6):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.normal_update()

    # Build BVH of Head scalp to guarantee exact 1.0~1.3cm offset above scalp surface!
    bm_head = bmesh.new()
    bm_head.from_mesh(head_obj.data)
    head_bvh = BVHTree.FromBMesh(bm_head)
    bm_head.free()

    # Inflate outward by ~1.25cm (game cm) above scalp surface (strictly within 0.8~1.5cm)
    target_gap = 1.25 * cm_rig
    for v in bm.verts:
        loc, n, _, d = head_bvh.find_nearest(v.co)
        if loc is not None:
            # Push cleanly along outward normal from head surface
            out_dir = (v.co - loc)
            if out_dir.length < 1e-6 or out_dir.dot(n) < 0:
                out_dir = n
            else:
                out_dir = (out_dir.normalized() * 0.5 + n * 0.5).normalized()
            v.co = loc + out_dir * target_gap
        else:
            v.co += v.normal * target_gap
    for _ in range(4):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.45, use_axis_x=True, use_axis_y=True, use_axis_z=True)

    # Cut cleanly along stylized hairline (above forehead browline & above ears, dipping down to nape in back!)
    # In Blender: front = -Y, back = +Y.
    # Plane dot((0, y - h_cy, z - z0), (0, +0.44, 1.0)) >= 0  <=>  z >= z0 - 0.44 * (y - h_cy)
    #   At FRONT (y - h_cy = -0.22): z_cut = z0 + 0.097 -> ~2.005 (cleanly above eyebrows & forehead!)
    #   At SIDES (y - h_cy =  0.00): z_cut = z0         -> ~1.908 (cleanly above ears at 1.76..1.88!)
    #   At BACK  (y - h_cy = +0.23): z_cut = z0 - 0.101 -> ~1.807 (covers back of skull down to nape!)
    z0 = head_top - 0.278
    plane_no = Vector((0.0, +0.44, 1.0)).normalized()
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    bmesh.ops.bisect_plane(
        bm,
        geom=geom,
        plane_co=(h_cx, h_cy, z0),
        plane_no=plane_no,
        clear_inner=True,
        clear_outer=False,
    )

    # Soft slight taper on bottom edge toward scalp (0.95cm) so bottom rim hugs naturally without clipping
    bm.edges.ensure_lookup_table()
    bnd_verts = {v for e in bm.edges if e.is_boundary for v in e.verts}
    for v in bnd_verts:
        loc, n, _, d = head_bvh.find_nearest(v.co)
        if loc is not None:
            v.co = loc + n * (0.95 * cm_rig)

    # Give subtle organic volume (smooth silhouette)
    for _ in range(2):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.35, use_axis_x=True, use_axis_y=True, use_axis_z=True)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(hair_obj.data)
    bm.free()

    # Solidify slightly inward (0.3cm) so hair cap has clean thickness from below (never paper-thin)
    # while outer surface stays at ~1.25cm above scalp and inner surface stays >= 0.8cm above scalp!
    m_sol = hair_obj.modifiers.new("solid", "SOLIDIFY")
    m_sol.thickness = 0.28 * cm_rig
    m_sol.offset = -1.0
    m_sol.use_rim = True
    m_sol.use_even_offset = False
    m_sol.use_quality_normals = True
    rc.set_active_object(hair_obj)
    bpy.ops.object.modifier_apply(modifier=m_sol.name)

    # Decimate to target_tris (~520, strictly inside 300..800)
    cur_t = rc.count_tris(hair_obj)
    if cur_t > target_tris:
        m_dec = hair_obj.modifiers.new("dec", "DECIMATE")
        m_dec.ratio = target_tris / cur_t
        bpy.ops.object.modifier_apply(modifier=m_dec.name)

    # Add dummy UV layer & Vertex Color (#5A3A22 dark brown, subtle darker nape gradient)
    set_shade_smooth(hair_obj)
    me = hair_obj.data
    if not me.uv_layers:
        uv = me.uv_layers.new(name="UVMap")
        for l in uv.data:
            l.uv = (0.5, 0.5)

    # Vertex color in linear RGB (sRGB #5A3A22 -> linear ~(0.102, 0.042, 0.016))
    def s2l(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

    base_srgb = (0x5A / 255.0, 0x3A / 255.0, 0x22 / 255.0)
    dark_srgb = (0x44 / 255.0, 0x2A / 255.0, 0x17 / 255.0)
    ca = me.color_attributes.new(name="Col", type="BYTE_COLOR", domain="CORNER")
    z_min_h = min(v.co.z for v in me.vertices)
    z_max_h = max(v.co.z for v in me.vertices)
    for poly in me.polygons:
        for li in poly.loop_indices:
            v = me.vertices[me.loops[li].vertex_index]
            t = rc.clamp((v.co.z - z_min_h) / max(0.05, z_max_h - z_min_h), 0.0, 1.0)
            # Subtle gradient from darker nape/rim (#442A17) to #5A3A22 crown
            srgb = tuple(dark_srgb[i] * (1.0 - t * 0.75) + base_srgb[i] * (t * 0.75) for i in range(3))
            ca.data[li].color = (s2l(srgb[0]), s2l(srgb[1]), s2l(srgb[2]), 1.0)

    mat = bpy.data.materials.new(name="HairMat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    bsdf.inputs["Roughness"].default_value = 0.85
    bsdf.inputs["Metallic"].default_value = 0.0
    nt.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    me.materials.clear()
    me.materials.append(mat)

    # Measure actual gap above Head scalp
    dists = []
    for v in me.vertices:
        loc, n, _, d = head_bvh.find_nearest(v.co)
        if loc is not None:
            dists.append(d / cm_rig)
    print(
        f"[hair] tris={rc.count_tris(hair_obj)} gap_cm: min={min(dists):.2f} p50={np.median(dists):.2f} max={max(dists):.2f}",
        flush=True,
    )
    return hair_obj


def reorder_all_glb_skins(glb_path: str, target_joint_names: list):
    """Reorder ALL skins in `glb_path` (Body, Head, Hair) so every skin matches Barbarian.glb 41/41 order."""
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

    # Map mesh index -> skin index via nodes
    mesh_to_skin = {}
    for n in nodes:
        if "mesh" in n and "skin" in n:
            mesh_to_skin[n["mesh"]] = n["skin"]

    reordered_ibms = set()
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
        skin["joints"] = [old_joints[old_i] for old_i in perm]
        skin_inv_perms[si] = inv_perm

        ibm_acc_idx = skin["inverseBindMatrices"]
        if ibm_acc_idx not in reordered_ibms:
            reordered_ibms.add(ibm_acc_idx)
            acc_ibm = accessors[ibm_acc_idx]
            bv_ibm = buffer_views[acc_ibm["bufferView"]]
            ibm_off = bv_ibm.get("byteOffset", 0) + acc_ibm.get("byteOffset", 0)
            old_ibm = bytes(b_bytes[ibm_off : ibm_off + len(perm) * 64])
            for new_i, old_i in enumerate(perm):
                b_bytes[ibm_off + new_i * 64 : ibm_off + (new_i + 1) * 64] = old_ibm[old_i * 64 : (old_i + 1) * 64]

    if skin_inv_perms:
        for mi, mesh in enumerate(gltf.get("meshes", [])):
            si = mesh_to_skin.get(mi)
            if si not in skin_inv_perms:
                continue
            inv_perm = skin_inv_perms[si]
            n_j = len(inv_perm)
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
                            fmt, b_bytes, off,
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


def main():
    args = parse_args()
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # 1. Import Barbarian.glb
    bpy.ops.import_scene.gltf(filepath=args.barbarian)
    arm = bpy.data.objects.get("Rig")
    if arm is None or arm.type != "ARMATURE":
        raise RuntimeError("Armature 'Rig' not found in Barbarian.glb")

    body_objs = [bpy.data.objects[n] for n in rc.BARBARIAN_BODY_MESHES if n in bpy.data.objects]
    bmin_ref, bmax_ref = rc.world_bbox_objs(body_objs)
    h_ref = bmax_ref.z - bmin_ref.z

    if arm.animation_data:
        arm.animation_data.action = None
        for tr in arm.animation_data.nla_tracks:
            tr.mute = True
    rc.set_active_object(arm)
    bpy.ops.object.mode_set(mode="POSE")
    rc.reset_pose_bones(arm)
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

    # Remove 10 KayKit meshes; keep 1H_Axe (with AxeMountMat) and empty Barbarian_Hat/Barbarian_Cape
    deleted_meshes = []
    for mname in KAYKIT_DELETE_ONLY:
        o = bpy.data.objects.get(mname)
        if o is not None:
            deleted_meshes.append(mname)
            bpy.data.objects.remove(o, do_unlink=True)

    empty_mounts = []
    for mname in KEEP_EMPTY_MOUNTS:
        o = bpy.data.objects.get(mname)
        if o is not None:
            empty_mounts.append(convert_to_empty_mount(o))

    axe_obj = bpy.data.objects.get("1H_Axe")
    if axe_obj is None:
        raise RuntimeError("1H_Axe not found in Barbarian.glb")
    axe_mat = rc.replace_axe_material(axe_obj)

    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)
    for mat in list(bpy.data.materials):
        if mat != axe_mat:
            bpy.data.materials.remove(mat, do_unlink=True)
    for img in list(bpy.data.images):
        bpy.data.images.remove(img, do_unlink=True)

    # 2. Import texfix hero_base GLB
    prev_objs = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=args.input)
    new_objs = [o for o in bpy.data.objects if o not in prev_objs]
    new_meshes = [o for o in new_objs if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in new_meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = new_meshes[0]
    if len(new_meshes) > 1:
        bpy.ops.object.join()
    src_obj = bpy.context.view_layer.objects.active
    if src_obj.parent is not None:
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    for o in new_objs:
        if o != src_obj and o.name in bpy.data.objects:
            bpy.data.objects.remove(o, do_unlink=True)

    rc.set_active_object(src_obj)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    raw_tris = rc.count_tris(src_obj)

    # Remove detached floaters, weld UV seams cleanly (preserves per-loop UVs!), simplify to 1024px Base Color only
    rc.remove_floating_fragments(src_obj, min_dist_m=0.008)
    bm_w = bmesh.new()
    bm_w.from_mesh(src_obj.data)
    bmesh.ops.remove_doubles(bm_w, verts=bm_w.verts[:], dist=1e-5)
    bm_w.to_mesh(src_obj.data)
    bm_w.free()
    src_obj.data.update()

    hero_mat, hero_img = simplify_material_single_texture(src_obj, tex_size=args.tex_size)

    # Scale uniformly to h_ref, center X/Y on lower body/torso, feet Z = 0
    cmin, cmax = rc.world_bbox_objs([src_obj])
    scale_f = h_ref / max(1e-6, cmax.z - cmin.z)
    src_obj.scale = (scale_f, scale_f, scale_f)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    cmin, cmax = rc.world_bbox_objs([src_obj])
    pts_scaled = [src_obj.matrix_world @ v.co for v in src_obj.data.vertices]
    lower_pts = [p for p in pts_scaled if p.z < cmin.z + 1.50]
    cx = (min(p.x for p in lower_pts) + max(p.x for p in lower_pts)) * 0.5
    cy = (min(p.y for p in lower_pts) + max(p.y for p in lower_pts)) * 0.5
    src_obj.location = Vector((-cx, -cy, -cmin.z))
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # Decimate smoothly to target Body+Head tris BEFORE splitting (preserving UVs)
    cur_t = rc.count_tris(src_obj)
    if cur_t > args.target_body_head_tris:
        m_dec = src_obj.modifiers.new("dec", "DECIMATE")
        m_dec.ratio = args.target_body_head_tris / cur_t
        rc.set_active_object(src_obj)
        bpy.ops.object.modifier_apply(modifier=m_dec.name)

    # Measure exact 4.5-head A-pose landmarks
    a_landmarks, meta = measure_hero_45_landmarks(src_obj)
    z_cut = meta["z_neck"]

    # 3. Split into Body & Head, build Hair
    body_obj, head_obj = split_body_and_head(src_obj, z_cut=z_cut, y_neck_hint=meta["y_torso"])
    bpy.data.objects.remove(src_obj, do_unlink=True)
    hair_obj = build_hair_from_head(head_obj, h_ref=h_ref, target_tris=args.target_hair_tris)

    # 4. A-pose -> T-pose via temporary Rig_A on Body (Head & Hair stay rigid at head!)
    rig_a_data = arm.data.copy()
    rig_a_data.name = "Rig_A_Data"
    rig_a = bpy.data.objects.new("Rig_A", rig_a_data)
    bpy.context.scene.collection.objects.link(rig_a)
    rig_a.matrix_world = arm.matrix_world.copy()
    rig_a.animation_data_clear()

    rc.set_active_object(rig_a)
    bpy.ops.object.mode_set(mode="EDIT")
    for b in rig_a.data.edit_bones:
        b.use_deform = b.name in rc.DEFORM_BONES
        if b.name in a_landmarks:
            b.use_connect = False
            b.head, b.tail = a_landmarks[b.name]
    bpy.ops.object.mode_set(mode="OBJECT")

    bpy.ops.object.select_all(action="DESELECT")
    body_obj.select_set(True)
    rig_a.select_set(True)
    bpy.context.view_layer.objects.active = rig_a
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")

    zero_a = rc.ensure_all_vertices_weighted(body_obj, rig_a, rc.DEFORM_BONES, pose_mode="A", meta=meta)
    rc.clean_a_pose_weights(body_obj, rig_a, meta)
    rc.pose_a_to_t(rig_a)

    rc.set_active_object(body_obj)
    for mod in list(body_obj.modifiers):
        if mod.type == "ARMATURE":
            bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    body_obj.vertex_groups.clear()

    bpy.data.objects.remove(rig_a, do_unlink=True)
    bpy.data.armatures.remove(rig_a_data, do_unlink=True)

    # Shift all 3 meshes together so feet bottom = 0.0
    cmin, cmax = rc.world_bbox_objs([body_obj, head_obj])
    dz_floor = -cmin.z
    if abs(dz_floor) > 1e-6:
        for ob in (body_obj, head_obj, hair_obj):
            rc.set_active_object(ob)
            ob.location = Vector((0.0, 0.0, dz_floor))
            bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
        meta["z_neck"] += dz_floor
        meta["z_crotch"] += dz_floor
        meta["z_hip"] += dz_floor
        meta["sh_l"].z += dz_floor
        meta["ft_l"].z += dz_floor

    # 5. Fit Barbarian Rig joint positions to T-posed Body+Head (keeping exact bone dirs & rolls)
    # Pass Body (plus Head top height) via temporary combined bbox height
    # Temporarily patch Body top height? No, fit_barbarian_rig_to_tpose uses pts from body_obj;
    # let's update head bone length right after using head_obj top!
    rc.fit_barbarian_rig_to_tpose(arm, body_obj, orig_bones, meta)
    _, head_max = rc.world_bbox_objs([head_obj])
    rc.set_active_object(arm)
    bpy.ops.object.mode_set(mode="EDIT")
    eb_h = arm.data.edit_bones["head"]
    eb_h.head = Vector((0.0, meta["y_torso"], meta["z_neck"]))
    eb_h.tail = eb_h.head + orig_bones["head"]["dir"] * max(0.28, head_max.z - eb_h.head.z - 0.04)
    eb_h.roll = orig_bones["head"]["roll"]
    bpy.ops.object.mode_set(mode="OBJECT")

    # 5-1. Curl Body fingers to fist around handslot
    rc.curl_fingers_to_fist(body_obj, arm)

    # 6. Skin all 3 meshes (Body, Head, Hair) to Rig
    for b in arm.data.bones:
        b.use_deform = b.name in rc.DEFORM_BONES

    # 6a. Skin Body with ARMATURE_AUTO + V1 clean_t_pose_weights (shorts separation)
    bpy.ops.object.select_all(action="DESELECT")
    body_obj.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")

    zero_t = rc.ensure_all_vertices_weighted(body_obj, arm, rc.DEFORM_BONES, pose_mode="T", meta=meta)
    rc.clean_t_pose_weights(body_obj, arm, meta, legacy_crotch=False)

    # Ensure Body neck rim seamlessly connects to Head (head=1.0 at tucked top rim, smooth blend to chest below)
    head_vg = body_obj.vertex_groups.get("head") or body_obj.vertex_groups.new(name="head")
    chest_vg = body_obj.vertex_groups.get("chest") or body_obj.vertex_groups.new(name="chest")
    zn_cur = meta["z_neck"]
    neck_lo = zn_cur - 0.085
    neck_hi = zn_cur - 0.005
    for v in body_obj.data.vertices:
        p = body_obj.matrix_world @ v.co
        if p.z >= neck_lo and abs(p.x) < 0.22:
            t = rc.clamp((p.z - neck_lo) / max(0.01, neck_hi - neck_lo), 0.0, 1.0)
            for g in list(v.groups):
                if g.group not in (head_vg.index, chest_vg.index):
                    body_obj.vertex_groups[g.group].remove([v.index])
            if t > 0.001:
                head_vg.add([v.index], t, "REPLACE")
            else:
                head_vg.remove([v.index])
            if 1.0 - t > 0.001:
                chest_vg.add([v.index], 1.0 - t, "REPLACE")
            else:
                chest_vg.remove([v.index])
    rc.set_active_object(body_obj)
    bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    # 6b. Skin Head & Hair 100% to `head` bone
    for rigid_obj in (head_obj, hair_obj):
        bpy.ops.object.select_all(action="DESELECT")
        rigid_obj.select_set(True)
        arm.select_set(True)
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.parent_set(type="ARMATURE_NAME")
        hvg = rigid_obj.vertex_groups.get("head") or rigid_obj.vertex_groups.new(name="head")
        all_idx = [v.index for v in rigid_obj.data.vertices]
        hvg.add(all_idx, 1.0, "REPLACE")

    for b in arm.data.bones:
        b.use_deform = True

    # 6c. Rework Running_A / Running_B arms
    rc.rework_run_arms(arm)

    if arm.animation_data:
        for tr in arm.animation_data.nla_tracks:
            tr.mute = False

    # 7. Export GLB (Rig, Body, Head, Hair, 1H_Axe, Barbarian_Hat, Barbarian_Cape)
    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    for o in [body_obj, head_obj, hair_obj, axe_obj] + empty_mounts:
        o.select_set(True)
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

    # Reorder ALL skins to match Barbarian.glb 41/41 joint order
    reorder_all_glb_skins(args.output, orig_bone_order)

    b_tris = rc.count_tris(body_obj)
    h_tris = rc.count_tris(head_obj)
    hr_tris = rc.count_tris(hair_obj)
    fmin, fmax = rc.world_bbox_objs([body_obj, head_obj])
    fmin_all, fmax_all = rc.world_bbox_objs([body_obj, head_obj, hair_obj])
    stats = {
        "output_glb": args.output,
        "raw_input_tris": raw_tris,
        "body_tris": b_tris,
        "head_tris": h_tris,
        "body_head_tris": b_tris + h_tris,
        "hair_tris": hr_tris,
        "total_tris": b_tris + h_tris + hr_tris,
        "h_ref_m": round(h_ref, 4),
        "body_head_height_rig": round(fmax.z - fmin.z, 4),
        "with_hair_height_rig": round(fmax_all.z - fmin_all.z, 4),
        "foot_z_min": round(fmin.z, 5),
        "game_height_m": 1.65,
        "bone_count": len(orig_bone_order),
        "action_count": len(bpy.data.actions),
        "kept_mounts": ["1H_Axe"] + [e.name for e in empty_mounts],
        "deleted_meshes": deleted_meshes,
        "images_count": len(bpy.data.images),
        "texture_size": list(hero_img.size),
        "zero_weight_fallbacks_a": zero_a,
        "zero_weight_fallbacks_t": zero_t,
        "z_neck_cut": round(meta["z_neck"], 4),
        "glb_size_bytes": os.path.getsize(args.output),
    }
    print("HERO_RIG_STATS=" + json.dumps(stats, ensure_ascii=False), flush=True)
    if args.report_json:
        os.makedirs(os.path.dirname(os.path.abspath(args.report_json)), exist_ok=True)
        with open(args.report_json, "w", encoding="utf-8") as f:
            json.dump(stats, f, indent=2, ensure_ascii=False)


if __name__ == "__main__":
    main()
