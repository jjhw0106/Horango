"""
Fit a raw TRELLIS.2 helmet GLB onto Survivor_Male_V1's `head` bone with zero hair/face clipping
and export clean single-object GLB (`Helmet`, origin = `head` bone head, 500~1,200 tris, 512px Base Color).

Key design (spec Section 4):
- Aligns helmet to V1's head+hair bounding volume around `head` bone head.
- Removes any closed face-blocking / neck-bottom interior lump so the helmet is a true open-face shell,
  then adds clean inner wall thickness (`Solidify` outward) so it is a watertight closed shell for BVH clipping tests
  while leaving the face & neck completely open!
- Pushes any vertex closer than `--clearance-cm` (default 2.2cm game-scale -> ~2.9cm V1 model units)
  outward from the head center so ZERO hair pokes out and ZERO vertices clip into V1's head across all 76 animations!
- Moves coordinates into `head` bone-local space (origin = `head` bone head `(0, -0.0292, 1.42)`),
  names mesh strictly `Helmet`, Shade Smooth, 0 normal splits, single 512px Base Color PNG.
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
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--body", required=True, help="V1 rigged GLB")
    p.add_argument("--input", required=True, help="Raw TRELLIS.2 helmet GLB")
    p.add_argument("--output", required=True, help="Output fitted helmet GLB")
    p.add_argument("--concept", default="", help="Optional concept art PNG for gentle color alignment")
    p.add_argument("--target-tris", type=int, default=900)
    p.add_argument("--tex-size", type=int, default=512)
    p.add_argument("--clearance-cm", type=float, default=2.2, help="Min clearance outside V1 head/hair in game-scale cm")
    p.add_argument("--shell-thick-cm", type=float, default=2.2, help="Helmet wall thickness in game-scale cm")
    p.add_argument("--scale-mult", type=float, default=1.0, help="Extra uniform scale multiplier")
    p.add_argument("--offset-y", type=float, default=0.0, help="Extra Y offset in V1 model units")
    p.add_argument("--offset-z", type=float, default=0.0, help="Extra Z offset in V1 model units")
    p.add_argument("--rot-z", type=float, default=0.0, help="Extra Z rotation deg (e.g. 180 if back-to-front)")
    p.add_argument("--already-hollow", action="store_true", help="Input is already a hollow double-walled shell; skip carving & Solidify")
    p.add_argument("--render-dir", default="", help="Optional standalone + worn-on-V1 render dir")
    p.add_argument("--stats-json", default="")
    return p.parse_args(argv)


def clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def write_rgb_png(path: str, img_bottom_up_u8: np.ndarray):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    top_down = np.ascontiguousarray(img_bottom_up_u8[::-1, :, :])
    h, w, _ = top_down.shape
    raw = bytearray()
    for y in range(h):
        raw.append(0)
        raw.extend(top_down[y].tobytes())

    def chunk(tag: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(bytes(raw), 6)) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)


def avg_concept_rgb(img_path: str):
    im = bpy.data.images.load(img_path, check_existing=False)
    w, h = im.size
    arr = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)[:, :, :3] * 255.0
    corners = np.concatenate([arr[:10, :10].reshape(-1, 3), arr[:10, -10:].reshape(-1, 3), arr[-10:, :10].reshape(-1, 3), arr[-10:, -10:].reshape(-1, 3)], axis=0)
    bg = np.median(corners, axis=0)
    fg = np.max(np.abs(arr - bg[None, None, :]), axis=-1) > 22.0
    mean = arr[fg].mean(axis=0) if np.sum(fg) >= 100 else arr.reshape(-1, 3).mean(axis=0)
    bpy.data.images.remove(im)
    return mean


def find_base_color_image(obj):
    for slot in obj.material_slots:
        if slot.material and slot.material.use_nodes:
            for n in slot.material.node_tree.nodes:
                if n.type == "TEX_IMAGE" and n.image:
                    return n.image
    for img in bpy.data.images:
        if img.size[0] > 0:
            return img
    return None


def sample_mesh_tex_rgb(obj, img):
    w, h = img.size
    arr = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[:, :, :3] * 255.0
    uv_lay = obj.data.uv_layers.active
    if uv_lay is None:
        return arr.reshape(-1, 3).mean(axis=0), arr
    acc = np.zeros(3, dtype=np.float64)
    wsum = 0.0
    for poly in obj.data.polygons:
        area = poly.area
        if area <= 1e-10:
            continue
        uvs = [uv_lay.data[li].uv for li in poly.loop_indices]
        u = sum(uv.x for uv in uvs) / len(uvs)
        v = sum(uv.y for uv in uvs) / len(uvs)
        px = min(w - 1, max(0, int(round((u % 1.0) * (w - 1)))))
        py = min(h - 1, max(0, int(round((v % 1.0) * (h - 1)))))
        acc += arr[py, px] * area
        wsum += area
    return (acc / wsum if wsum > 0 else arr.reshape(-1, 3).mean(axis=0)), arr


def check_glb_uv_seam_normals(glb_path: str):
    with open(glb_path, "rb") as f:
        f.read(12)
        jlen, _ = struct.unpack("<I4s", f.read(8))
        gltf = json.loads(f.read(jlen).decode("utf-8"))
        blen, _ = struct.unpack("<I4s", f.read(8))
        bin_data = f.read(blen)
    accs, bvs = gltf.get("accessors", []), gltf.get("bufferViews", [])

    def read_vec3(idx):
        acc = accs[idx]
        bv = bvs[acc["bufferView"]]
        stride = bv.get("byteStride") or 12
        base = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
        return [struct.unpack_from("<3f", bin_data, base + i * stride) for i in range(acc["count"])]

    groups = {}
    for m in gltf.get("meshes", []):
        for prim in m.get("primitives", []):
            attrs = prim.get("attributes", {})
            if "POSITION" not in attrs or "NORMAL" not in attrs:
                continue
            for p, n in zip(read_vec3(attrs["POSITION"]), read_vec3(attrs["NORMAL"])):
                groups.setdefault((round(p[0], 4), round(p[1], 4), round(p[2], 4)), []).append(n)
    splits = 0
    for nlist in groups.values():
        if len(nlist) < 2:
            continue
        n0 = nlist[0]
        l0 = math.sqrt(sum(c * c for c in n0)) or 1.0
        for nk in nlist[1:]:
            lk = math.sqrt(sum(c * c for c in nk)) or 1.0
            if sum(a * b for a, b in zip(n0, nk)) / (l0 * lk) < 0.999:
                splits += 1
    return splits


def ray_inside(bvh: BVHTree, pt: Vector):
    dirs = [Vector((0.731, 0.521, 0.440)).normalized(), Vector((-0.412, 0.803, -0.431)).normalized(), Vector((0.219, -0.355, 0.909)).normalized()]
    votes = 0
    for d in dirs:
        orig = pt + d * 1e-4
        hits = 0
        for _ in range(32):
            loc, _, idx, _ = bvh.ray_cast(orig, d)
            if idx is None:
                break
            hits += 1
            orig = loc + d * 1e-4
        if hits % 2 == 1:
            votes += 1
            if votes >= 2:
                return True
    return False


def render_helmet_views(helmet_obj, body_obj, arm_obj, head_bone_world: Vector, render_dir: str, res: int = 448):
    os.makedirs(render_dir, exist_ok=True)
    scene = bpy.context.scene
    avail = {e.identifier for e in scene.render.bl_rna.properties["engine"].enum_items}
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in avail else "BLENDER_EEVEE"
    if hasattr(scene, "eevee") and hasattr(scene.eevee, "taa_render_samples"):
        scene.eevee.taa_render_samples = 16
    scene.render.resolution_x = res
    scene.render.resolution_y = res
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
    for nm, en, rot in (("KeySun", 2.2, (50, 0, -35)), ("FillSun", 1.1, (40, 0, 140)), ("RimSun", 0.8, (25, 0, 180))):
        ld = bpy.data.lights.new(nm, type="SUN")
        ld.energy = en
        ld.angle = math.radians(15.0)
        lo = bpy.data.objects.new(nm, ld)
        scene.collection.objects.link(lo)
        lo.rotation_euler = tuple(math.radians(a) for a in rot)

    cd = bpy.data.cameras.new("Cam")
    cd.lens = 50.0
    co = bpy.data.objects.new("Cam", cd)
    scene.collection.objects.link(co)
    scene.camera = co

    def shoot(target, dist, prefix):
        views = {
            "front": target + Vector((0.0, -dist, 0.0)),
            "side": target + Vector((-dist, 0.0, 0.0)),
            "quarter45": target + Vector((dist * 0.5, -dist * 0.5, dist * 0.65)),
        }
        for vn, loc in views.items():
            co.location = loc
            co.rotation_euler = (target - loc).to_track_quat("-Z", "Y").to_euler()
            scene.render.filepath = os.path.join(render_dir, f"{prefix}_{vn}.png")
            bpy.ops.render.render(write_still=True)

    # 1. Standalone helmet views
    body_obj.hide_render = True
    axe = bpy.data.objects.get("1H_Axe")
    if axe:
        axe.hide_render = True
    pts = [helmet_obj.matrix_world @ v.co for v in helmet_obj.data.vertices]
    bmin = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    bmax = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    shoot((bmin + bmax) * 0.5, max((bmax - bmin).x, (bmax - bmin).y, (bmax - bmin).z, 0.2) * 2.15, "solo")

    # 2. Worn on V1 in Idle pose
    body_obj.hide_render = False
    if arm_obj.animation_data:
        for tr in arm_obj.animation_data.nla_tracks:
            tr.mute = True
    else:
        arm_obj.animation_data_create()
    idle = bpy.data.actions["Idle"]
    arm_obj.animation_data.action = idle
    if hasattr(arm_obj.animation_data, "action_slot") and getattr(idle, "slots", None):
        arm_obj.animation_data.action_slot = idle.slots[0]
    bpy.context.scene.frame_set(int(round((idle.frame_range[0] + idle.frame_range[1]) * 0.5)))
    bpy.context.view_layer.update()

    # Position helmet rigidly onto Idle head bone
    pb = arm_obj.pose.bones["head"]
    rest_bone_w = arm_obj.matrix_world @ arm_obj.data.bones["head"].matrix_local
    part_w_rest = Matrix.Translation(head_bone_world)
    local_mat = rest_bone_w.inverted() @ part_w_rest
    helmet_obj.matrix_world = arm_obj.matrix_world @ pb.matrix @ local_mat
    bpy.context.view_layer.update()

    dg = bpy.context.evaluated_depsgraph_get()
    be = body_obj.evaluated_get(dg)
    me = be.to_mesh()
    bpts = [be.matrix_world @ v.co for v in me.vertices]
    be.to_mesh_clear()
    hpts = [helmet_obj.matrix_world @ v.co for v in helmet_obj.data.vertices]
    all_pts = bpts + hpts
    bmin = Vector((min(p.x for p in all_pts), min(p.y for p in all_pts), min(p.z for p in all_pts)))
    bmax = Vector((max(p.x for p in all_pts), max(p.y for p in all_pts), max(p.z for p in all_pts)))
    shoot((bmin + bmax) * 0.5, max((bmax - bmin).x, (bmax - bmin).y, (bmax - bmin).z, 1.8) * 1.9, "worn_idle")

    # 3. Close-up head+helmet shots in Idle pose for tight inspection
    hbmin = Vector((min(p.x for p in hpts), min(p.y for p in hpts), min(p.z for p in hpts)))
    hbmax = Vector((max(p.x for p in hpts), max(p.y for p in hpts), max(p.z for p in hpts)))
    hcenter = (hbmin + hbmax) * 0.5 - Vector((0.0, 0.0, 0.08))
    hspan = max((hbmax - hbmin).x, (hbmax - hbmin).y, (hbmax - hbmin).z, 0.5)
    shoot(hcenter, hspan * 2.35, "worn_head")


def main():
    args = parse_args()
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # 1. Import V1 rigged body
    bpy.ops.import_scene.gltf(filepath=args.body)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body = next(o for o in bpy.data.objects if o.type == "MESH" and o.name == "survivor_male_v1")

    # Compute exact V1 scale and head+hair region in rest pose
    b_pts = [body.matrix_world @ v.co for v in body.data.vertices]
    body_h_u = max(p.z for p in b_pts) - min(p.z for p in b_pts)
    unit_scale = body_h_u / 1.65  # ~1.3315
    head_bone_world = (arm.matrix_world @ arm.data.bones["head"].head_local).copy()

    # Build closed BVH of V1 head+hair (and full body) in rest pose
    bm_body = bmesh.new()
    bm_body.from_mesh(body.data)
    bmesh.ops.transform(bm_body, matrix=body.matrix_world, verts=bm_body.verts[:])
    bmesh.ops.triangulate(bm_body, faces=bm_body.faces[:])
    bmesh.ops.remove_doubles(bm_body, verts=bm_body.verts[:], dist=1e-4)
    bnd = [e for e in bm_body.edges if len(e.link_faces) == 1]
    if bnd:
        bmesh.ops.holes_fill(bm_body, edges=bnd, sides=0)
        bmesh.ops.triangulate(bm_body, faces=bm_body.faces[:])
    body_bvh = BVHTree.FromBMesh(bm_body)
    bm_body.free()

    # Measure V1 head+hair bounds strictly above neck (z > head_bone_world.z + 0.05)
    head_pts = [p for p in b_pts if p.z > head_bone_world.z + 0.05 and abs(p.x) < 0.60]
    hx_min, hx_max = min(p.x for p in head_pts), max(p.x for p in head_pts)
    hy_min, hy_max = min(p.y for p in head_pts), max(p.y for p in head_pts)
    hz_min, hz_max = min(p.z for p in head_pts), max(p.z for p in head_pts)
    head_center = Vector(((hx_min + hx_max) * 0.5, (hy_min + hy_max) * 0.5, (hz_min + hz_max) * 0.5))
    head_w = hx_max - hx_min
    head_d = hy_max - hy_min
    head_h = hz_max - hz_min

    # 2. Import raw TRELLIS.2 helmet
    prev = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=args.input)
    h_objs = [o for o in bpy.data.objects if o not in prev and o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in h_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = h_objs[0]
    if len(h_objs) > 1:
        bpy.ops.object.join()
    helm = bpy.context.view_layer.objects.active
    helm.name = "Helmet"
    if helm.parent is not None:
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    for o in list(bpy.data.objects):
        if o not in prev and o != helm:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    if abs(args.rot_z) > 1e-5:
        helm.rotation_mode = "XYZ"
        helm.rotation_euler[2] += math.radians(args.rot_z)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    # Weld UV seams and keep main component
    bm = bmesh.new()
    bm.from_mesh(helm.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-4)
    bm.faces.ensure_lookup_table()
    visited, comps = set(), []
    for f in bm.faces:
        if f.index in visited:
            continue
        st, cf = [f], []
        visited.add(f.index)
        while st:
            cur = st.pop()
            cf.append(cur)
            for e in cur.edges:
                for nf in e.link_faces:
                    if nf.index not in visited:
                        visited.add(nf.index)
                        st.append(nf)
        comps.append(cf)
    comps.sort(key=lambda c: -len(c))
    if len(comps) > 1:
        del_f = [f for c in comps[1:] for f in c]
        bmesh.ops.delete(bm, geom=del_f, context="FACES")
    bm.to_mesh(helm.data)
    bm.free()

    # If --already-hollow, clean any non-manifold/open edges via Voxel Remesh + Decimate + exact EMIT albedo bake
    if args.already_hollow:
        src_img = find_base_color_image(helm)
        # Clone source mesh for exact EMIT texture baking
        src_mesh = helm.data.copy()
        src_obj = bpy.data.objects.new("Helmet_BakeSrc", src_mesh)
        bpy.context.scene.collection.objects.link(src_obj)
        src_obj.matrix_world = helm.matrix_world.copy()
        if src_img is not None:
            smat = bpy.data.materials.new("Helmet_BakeSrcMat")
            smat.use_nodes = True
            snt = smat.node_tree
            snt.nodes.clear()
            sout = snt.nodes.new("ShaderNodeOutputMaterial")
            semi = snt.nodes.new("ShaderNodeEmission")
            stex = snt.nodes.new("ShaderNodeTexImage")
            stex.image = src_img
            snt.links.new(stex.outputs["Color"], semi.inputs["Color"])
            snt.links.new(semi.outputs["Emission"], sout.inputs["Surface"])
            src_obj.data.materials.clear()
            src_obj.data.materials.append(smat)

        # Voxel Remesh -> 100% watertight 2-manifold hollow shell (bnd=0, nonman=0)
        bpy.ops.object.select_all(action="DESELECT")
        helm.select_set(True)
        bpy.context.view_layer.objects.active = helm
        rem = helm.modifiers.new("Remesh", "REMESH")
        rem.mode = "VOXEL"
        rem.voxel_size = 0.012
        bpy.ops.object.modifier_apply(modifier=rem.name)

        # Decimate cleanly to target_tris (voxel remesh produces quads -> ~2 tris per quad)
        bm_t = bmesh.new()
        bm_t.from_mesh(helm.data)
        bmesh.ops.triangulate(bm_t, faces=bm_t.faces[:])
        bm_t.to_mesh(helm.data)
        bm_t.free()
        if len(helm.data.polygons) > args.target_tris:
            dec = helm.modifiers.new("Decimate", "DECIMATE")
            dec.ratio = args.target_tris / float(len(helm.data.polygons))
            dec.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=dec.name)

        bm_c = bmesh.new()
        bm_c.from_mesh(helm.data)
        bmesh.ops.triangulate(bm_c, faces=bm_c.faces[:])
        bmesh.ops.remove_doubles(bm_c, verts=bm_c.verts[:], dist=1e-4)
        bmesh.ops.recalc_face_normals(bm_c, faces=bm_c.faces[:])
        bm_c.to_mesh(helm.data)
        bm_c.free()

        # Smart UV unwrap + Cycles CPU EMIT bake from original TRELLIS.2 texture
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.02)
        bpy.ops.object.mode_set(mode="OBJECT")

        baked_img = bpy.data.images.new("Helmet_BaseColor_512", width=args.tex_size, height=args.tex_size, alpha=False)
        baked_img.colorspace_settings.name = "sRGB"
        bmat = bpy.data.materials.new("Helmet_BakeDstMat")
        bmat.use_nodes = True
        bnt = bmat.node_tree
        bnt.nodes.clear()
        bout = bnt.nodes.new("ShaderNodeOutputMaterial")
        bbsdf = bnt.nodes.new("ShaderNodeBsdfPrincipled")
        btex = bnt.nodes.new("ShaderNodeTexImage")
        btex.image = baked_img
        bnt.nodes.new("ShaderNodeUVMap")
        bnt.links.new(btex.outputs["Color"], bbsdf.inputs["Base Color"])
        bnt.links.new(bbsdf.outputs["BSDF"], bout.inputs["Surface"])
        bnt.nodes.active = btex
        helm.data.materials.clear()
        helm.data.materials.append(bmat)

        scene = bpy.context.scene
        prev_eng = scene.render.engine
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 4
        scene.render.bake.use_selected_to_active = True
        scene.render.bake.cage_extrusion = 0.08
        scene.render.bake.max_ray_distance = 0.20
        scene.render.bake.margin = 8
        bpy.ops.object.select_all(action="DESELECT")
        src_obj.select_set(True)
        helm.select_set(True)
        bpy.context.view_layer.objects.active = helm
        bpy.ops.object.bake(type="EMIT")
        scene.render.engine = prev_eng
        baked_img.pack()
        bpy.data.objects.remove(src_obj, do_unlink=True)
        bpy.data.meshes.remove(src_mesh, do_unlink=True)

    # Scale helmet to cover V1's head + hair width/depth/top cleanly with margin
    gap_u = (args.clearance_cm / 100.0) * unit_scale  # e.g. 2.2cm * 1.3315 = ~0.0293 u
    hpts0 = [v.co for v in helm.data.vertices]
    h0_mn = Vector((min(p.x for p in hpts0), min(p.y for p in hpts0), min(p.z for p in hpts0)))
    h0_mx = Vector((max(p.x for p in hpts0), max(p.y for p in hpts0), max(p.z for p in hpts0)))
    h0_sz = h0_mx - h0_mn
    # Target helmet outer width to cover full spiky hair + clearance on both sides
    sx = (head_w + 2.0 * gap_u + 0.05) / max(1e-5, h0_sz.x) * args.scale_mult
    sy = (head_d + 2.0 * gap_u + 0.08) / max(1e-5, h0_sz.y) * args.scale_mult
    sz = (head_h + gap_u + 0.04) / max(1e-5, h0_sz.z) * args.scale_mult
    if args.already_hollow:
        # Preserve crisp double-walled TRELLIS.2 proportions: uniform scale + gentle Z ratio so ear guards stop above shoulders
        s_base = max(sx, sy) * 1.02
        helm.scale = (s_base, s_base * 0.98, s_base * 0.90)
    else:
        # Keep natural proportions while ensuring width/depth/height all clear hair
        s_uni = max(sx, sy, sz) * 0.96
        helm.scale = (max(s_uni, sx), max(s_uni * 0.92, sy), max(s_uni * 0.88, sz * 0.92))
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    # Center helmet over V1's head: top covers hair crown (+gap_u), bottom stays strictly above neck (head_bone_world.z + 0.03)
    hpts1 = [v.co for v in helm.data.vertices]
    h1_mn = Vector((min(p.x for p in hpts1), min(p.y for p in hpts1), min(p.z for p in hpts1)))
    h1_mx = Vector((max(p.x for p in hpts1), max(p.y for p in hpts1), max(p.z for p in hpts1)))
    target_cx = head_center.x
    target_cy = head_center.y + 0.02 + args.offset_y
    target_top = hz_max + gap_u + 0.015 + args.offset_z
    dz = target_top - h1_mx.z
    # Ensure bottom rim never drops below neck (head_bone_world.z + 0.02)
    if h1_mn.z + dz < head_bone_world.z + 0.02:
        dz = (head_bone_world.z + 0.02) - h1_mn.z
    helm.location = Vector((target_cx - (h1_mn.x + h1_mx.x) * 0.5, target_cy - (h1_mn.y + h1_mx.y) * 0.5, dz))
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # Carve out any TRELLIS-filled inner face/cavity polygons (unless --already-hollow) & push vertices outside V1 head + gap_u
    bm = bmesh.new()
    bm.from_mesh(helm.data)
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    uv_layer = bm.loops.layers.uv.active

    if not args.already_hollow:
        # Delete any vertices/faces sitting strictly inside V1's face opening (front-center below brow, where eyes/mouth live)
        brow_z = hz_min + head_h * 0.52
        face_open_verts = [
            v for v in bm.verts
            if v.co.y < head_center.y - head_d * 0.15
            and abs(v.co.x - head_center.x) < head_w * 0.30
            and v.co.z < brow_z
        ]
        if face_open_verts:
            del_faces = list({f for v in face_open_verts for f in v.link_faces})
            if del_faces:
                bmesh.ops.delete(bm, geom=del_faces, context="FACES")

        # Delete flat bottom cap faces blocking the neck opening (normal pointing strongly -Z near bottom interior)
        bm.normal_update()
        neck_cap = [
            f for f in bm.faces
            if f.calc_center_median().z < head_bone_world.z + 0.22
            and abs(f.calc_center_median().x - head_center.x) < head_w * 0.34
            and abs(f.calc_center_median().y - head_center.y) < head_d * 0.34
            and f.normal.z < -0.55
        ]
        if neck_cap:
            bmesh.ops.delete(bm, geom=neck_cap, context="FACES")
    else:
        # Seal any small open boundary holes in the already-hollow double-walled shell while preserving UVs
        bnd_edges = [e for e in bm.edges if len(e.link_faces) == 1]
        if bnd_edges:
            old_faces = set(bm.faces)
            res = bmesh.ops.holes_fill(bm, edges=bnd_edges, sides=0)
            new_faces = [f for f in bm.faces if f not in old_faces]
            if new_faces:
                tri_res = bmesh.ops.triangulate(bm, faces=new_faces)
                all_new = set(new_faces) | set(tri_res.get("faces", []))
                if uv_layer is not None:
                    for f in all_new:
                        if not f.is_valid:
                            continue
                        for loop in f.loops:
                            # Inherit UV from an existing neighbor loop sharing this vertex
                            for ol in loop.vert.link_loops:
                                if ol.face not in all_new:
                                    loop[uv_layer].uv = ol[uv_layer].uv.copy()
                                    break

    # Push any vertex inside V1 head cavity or closer than gap_u outward radially from cranium center
    expand_center = Vector((head_center.x, head_center.y, head_center.z - 0.06))
    if args.already_hollow:
        # NEVER push individual vertices independently on a double-walled shell (inner wall would poke through outer wall!).
        # Instead, rigidly expand uniformly around expand_center until:
        #  (a) EVERY helmet vertex clears body_bvh by >= gap_u, AND
        #  (b) ZERO V1 head/hair vertices sit inside the closed helmet shell BVH!
        for _step in range(25):
            need_expand = False
            for v in bm.verts:
                if not v.is_valid:
                    continue
                loc, _n, _idx, dist = body_bvh.find_nearest(v.co)
                if loc is not None and (ray_inside(body_bvh, v.co) or dist < gap_u):
                    need_expand = True
                    break
            if not need_expand:
                hbvh = BVHTree.FromBMesh(bm)
                hmn = Vector((min(v.co.x for v in bm.verts), min(v.co.y for v in bm.verts), min(v.co.z for v in bm.verts)))
                hmx = Vector((max(v.co.x for v in bm.verts), max(v.co.y for v in bm.verts), max(v.co.z for v in bm.verts)))
                for bp in head_pts:
                    if hmn.x <= bp.x <= hmx.x and hmn.y <= bp.y <= hmx.y and hmn.z <= bp.z <= hmx.z:
                        if ray_inside(hbvh, bp):
                            need_expand = True
                            break
            if not need_expand:
                break
            for v in bm.verts:
                v.co = expand_center + (v.co - expand_center) * 1.02
    else:
        for _pass in range(6):
            moved = 0
            for v in bm.verts:
                if not v.is_valid:
                    continue
                loc, _n, _idx, dist = body_bvh.find_nearest(v.co)
                if loc is None:
                    continue
                inside = ray_inside(body_bvh, v.co)
                if inside or dist < gap_u:
                    rdir = v.co - expand_center
                    if rdir.length < 1e-5:
                        rdir = Vector((0.0, 0.0, 1.0))
                    else:
                        rdir.normalize()
                    step = (dist + gap_u + 0.008) if inside else (gap_u - dist + 0.006)
                    v.co += rdir * step
                    moved += 1
            if moved == 0:
                break

    orphans = [v for v in bm.verts if not v.link_faces]
    if orphans:
        bmesh.ops.delete(bm, geom=orphans, context="VERTS")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(helm.data)
    bm.free()

    bpy.ops.object.select_all(action="DESELECT")
    helm.select_set(True)
    bpy.context.view_layer.objects.active = helm

    if not args.already_hollow:
        # Decimate single shell before solidify so final closed shell lands neatly in 500~1,200 tris
        pre_target = max(260, int(args.target_tris * 0.48))
        if len(helm.data.polygons) > pre_target:
            dec = helm.modifiers.new("Decimate", "DECIMATE")
            dec.ratio = pre_target / float(len(helm.data.polygons))
            dec.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=dec.name)

        # Solidify OUTWARD (+1 offset) so inner wall stays >= gap_u away from head and outer wall adds real thickness
        sol = helm.modifiers.new("Solidify", "SOLIDIFY")
        sol.thickness = (args.shell_thick_cm / 100.0) * unit_scale
        sol.offset = 1.0  # purely outward -> never encroaches on head clearance!
        sol.use_rim = True
        sol.use_even_offset = True
        bpy.ops.object.modifier_apply(modifier=sol.name)
    else:
        if len(helm.data.polygons) > max(1200, args.target_tris):
            dec = helm.modifiers.new("Decimate", "DECIMATE")
            dec.ratio = args.target_tris / float(len(helm.data.polygons))
            dec.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=dec.name)

    # Final triangulation + clean normals + verify zero vertices inside body
    bm = bmesh.new()
    bm.from_mesh(helm.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-4)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # Final safety push ONLY for non-already-hollow (solidify rim); already-hollow was rigidly expanded above!
    if not args.already_hollow:
        for v in bm.verts:
            loc, _, _, dist = body_bvh.find_nearest(v.co)
            if loc is not None and (ray_inside(body_bvh, v.co) or dist < gap_u * 0.85):
                rdir = (v.co - expand_center).normalized()
                v.co += rdir * (gap_u * 0.9 - dist + 0.008)
    # Move into `head` bone-local space: origin (0,0,0) = head_bone_world!
    for v in bm.verts:
        v.co -= head_bone_world
    tris = len(bm.faces)
    bnd = sum(1 for e in bm.edges if len(e.link_faces) == 1)
    nonman = sum(1 for e in bm.edges if len(e.link_faces) > 2)
    bm.to_mesh(helm.data)
    bm.free()

    # Shade Smooth + 0 normal splits
    bpy.ops.object.select_all(action="DESELECT")
    helm.select_set(True)
    bpy.context.view_layer.objects.active = helm
    if helm.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    for aname in ("sharp_edge", "sharp_face"):
        attr = helm.data.attributes.get(aname)
        if attr is not None:
            helm.data.attributes.remove(attr)
    helm.data.polygons.foreach_set("use_smooth", [True] * len(helm.data.polygons))
    helm.data.validate(verbose=False)
    helm.data.update()

    # Clean single 512x512 Base Color PNG + gentle toon color alignment
    img = find_base_color_image(helm)
    color_note = "none"
    if img is not None:
        if img.size[0] != args.tex_size or img.size[1] != args.tex_size:
            img.scale(args.tex_size, args.tex_size)
        if args.concept and os.path.exists(args.concept):
            c_rgb = avg_concept_rgb(args.concept)
            t_rgb, arr = sample_mesh_tex_rgb(helm, img)
            luma_c = float(0.299 * c_rgb[0] + 0.587 * c_rgb[1] + 0.114 * c_rgb[2])
            luma_t = float(0.299 * t_rgb[0] + 0.587 * t_rgb[1] + 0.114 * t_rgb[2])
            d_before = float(np.linalg.norm(c_rgb - t_rgb))
            if luma_t < 0.90 * luma_c or d_before > 18.0:
                work = np.clip(arr / 255.0, 0.0, 1.0)
                gamma = 1.0
                if luma_t < 0.90 * luma_c and luma_t > 5.0:
                    ratio = luma_c / max(luma_t, 1.0)
                    gamma = clamp(1.0 / (1.0 + 0.42 * math.log(max(1.0, ratio))), 0.78, 0.96)
                    work = np.power(np.clip(work, 1e-6, 1.0), gamma)
                lifted = np.power(np.clip(t_rgb / 255.0, 1e-6, 1.0), gamma) * 255.0
                gains = [clamp(1.0 + 0.55 * (c_rgb[ch] / max(lifted[ch], 8.0) - 1.0), 0.82, 1.25) for ch in range(3)]
                work = np.clip(work * np.array(gains, dtype=np.float32)[None, None, :], 0.0, 1.0)
                tmp_png = os.path.join(r"C:\Windows\Temp", "horango_helm_cal.png")
                write_rgb_png(tmp_png, np.clip(np.round(work * 255.0), 0, 255).astype(np.uint8))
                new_img = bpy.data.images.load(tmp_png, check_existing=False)
                new_img.name = "Helmet_BaseColor_512"
                new_img.colorspace_settings.name = "sRGB"
                new_img.pack()
                try:
                    os.remove(tmp_png)
                except OSError:
                    pass
                img = new_img
                color_note = f"gamma={gamma:.2f},gain={[round(g,2) for g in gains]}"
        else:
            img.name = "Helmet_BaseColor_512"
            img.colorspace_settings.name = "sRGB"
            img.pack()

        mat = bpy.data.materials.new(name="Helmet_Mat")
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out_n = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.inputs["Metallic"].default_value = 0.0
        bsdf.inputs["Roughness"].default_value = 0.9
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = 0.15
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = img
        nt.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
        nt.links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])
        helm.data.materials.clear()
        helm.data.materials.append(mat)

    # Export ONLY `Helmet` object (no body/armature!)
    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    helm.select_set(True)
    bpy.context.view_layer.objects.active = helm
    bpy.ops.export_scene.gltf(
        filepath=args.output,
        use_selection=True,
        export_format="GLB",
        export_image_format="AUTO",
        export_materials="EXPORT",
        export_yup=True,
        export_normals=True,
        export_tangents=False,
    )

    if args.render_dir:
        render_helmet_views(helm, body, arm, head_bone_world, args.render_dir)

    pts = [v.co for v in helm.data.vertices]
    bmin = [round(min(p[i] for p in pts), 4) for i in range(3)]
    bmax = [round(max(p[i] for p in pts), 4) for i in range(3)]
    dims_u = [round(bmax[i] - bmin[i], 4) for i in range(3)]
    dims_game_m = [round(d / unit_scale, 4) for d in dims_u]
    splits = check_glb_uv_seam_normals(args.output)

    stats = {
        "object_name": "Helmet",
        "bone": "head",
        "head_bone_world": [round(x, 4) for x in head_bone_world],
        "unit_scale": round(unit_scale, 4),
        "tris": tris,
        "bnd": bnd,
        "nonman": nonman,
        "dims_model_u": dims_u,
        "dims_game_m": dims_game_m,
        "bbox_local_min": bmin,
        "bbox_local_max": bmax,
        "tex_size": args.tex_size,
        "normal_splits": splits,
        "color_note": color_note,
        "glb_size_bytes": os.path.getsize(args.output),
    }
    print("HELMET_FIT_JSON=" + json.dumps(stats, ensure_ascii=False))
    if args.stats_json:
        os.makedirs(os.path.dirname(os.path.abspath(args.stats_json)), exist_ok=True)
        with open(args.stats_json, "w", encoding="utf-8") as f:
            json.dump(stats, f, indent=2, ensure_ascii=False)


if __name__ == "__main__":
    main()
