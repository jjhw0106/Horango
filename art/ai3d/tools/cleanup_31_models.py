"""
Unified Blender 4.5.17 LTS mesh cleanup, hole filling, floater removal, toon smooth-normal enforcement,
gentle shadow-lift / concept-art color calibration, and metric measurement for Horango AI3D GLBs.

Usage (Blender 4.5.17 LTS headless):
    blender.exe -b --python-exit-code 1 --python cleanup_31_models.py -- \
        --config path/to/assets_config.json \
        --repo-root path/to/Horango \
        --ids "id1,id2"  (optional; omit to process all 31) \
        --report-json path/to/audit_after.json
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
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--config", required=True)
    p.add_argument("--repo-root", required=True)
    p.add_argument("--ids", default="", help="Comma-separated subset of asset IDs (empty = all)")
    p.add_argument("--skip-ids", default="", help="Comma-separated IDs to skip")
    p.add_argument("--no-color-fix", action="store_true", help="Disable gentle shadow-lift / color calibration")
    p.add_argument("--color-thresh", type=float, default=22.0, help="dRGB threshold to trigger color alignment")
    p.add_argument("--rot-z-map", default="", help="Optional comma-separated id:deg Z rotations before cleanup")
    p.add_argument("--report-json", required=True)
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
    corners = np.concatenate([
        arr[:10, :10].reshape(-1, 3),
        arr[:10, -10:].reshape(-1, 3),
        arr[-10:, :10].reshape(-1, 3),
        arr[-10:, -10:].reshape(-1, 3),
    ], axis=0)
    bg = np.median(corners, axis=0)
    diff = np.max(np.abs(arr - bg[None, None, :]), axis=-1)
    fg = diff > 22.0
    if np.sum(fg) < 100:
        fg = np.ones((h, w), dtype=bool)
    mean_rgb = arr[fg].mean(axis=0)
    bpy.data.images.remove(im)
    return mean_rgb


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
    mean = (acc / wsum) if wsum > 0 else arr.reshape(-1, 3).mean(axis=0)
    return mean, arr


def get_connected_components(bm):
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    visited = set()
    comps = []
    for f in bm.faces:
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
    comps.sort(key=lambda c: -len(c))
    return comps


def measure_topology(bm):
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    tris = sum(max(1, len(f.verts) - 2) for f in bm.faces)
    bnd = sum(1 for e in bm.edges if len(e.link_faces) == 1)
    nonman = sum(1 for e in bm.edges if len(e.link_faces) > 2)
    comps = get_connected_components(bm)
    return tris, bnd, nonman, len(comps)


def remove_floating_components(bm, height_m: float):
    """
    Remove detached small floating TRELLIS artifacts while preserving intended multi-part geometry
    (e.g., stacked stones in stone_cairn, berries touching bush, braids/pouches/weapons).

    Criteria:
      - Main component (largest face count) is always kept.
      - Secondary component is REMOVED if:
          (a) Tiny speck (faces <= 12) AND detached from main body surface (> max(3mm, 0.002 * H)), OR
          (b) Small fragment (faces < max(35, 3% of total faces)) AND detached (> max(6mm, 0.004 * H))
              AND bounding box volume < 1.5% of main component volume.
      - Touching parts (min_dist <= 3mm) or substantial sub-parts (>= 3% faces or >= 1.5% volume) are KEPT.
    """
    comps = get_connected_components(bm)
    if len(comps) <= 1:
        return 0, 0

    total_faces = len(bm.faces)
    main_faces = comps[0]
    mpts = [v.co for f in main_faces for v in f.verts]
    main_vol = max(
        1e-8,
        (max(p.x for p in mpts) - min(p.x for p in mpts))
        * (max(p.y for p in mpts) - min(p.y for p in mpts))
        * (max(p.z for p in mpts) - min(p.z for p in mpts)),
    )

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

    del_faces = []
    removed_comps = 0
    small_face_thresh = max(35, int(total_faces * 0.03))
    dist_small = max(0.006, height_m * 0.004)
    dist_speck = max(0.003, height_m * 0.002)

    for cf in comps[1:]:
        n_f = len(cf)
        cverts = list({v for f in cf for v in f.verts})
        min_d = min(
            (bvh.find_nearest(v.co)[3] for v in cverts if bvh.find_nearest(v.co)[3] is not None),
            default=999.0,
        )
        cvol = (
            (max(v.co.x for v in cverts) - min(v.co.x for v in cverts))
            * (max(v.co.y for v in cverts) - min(v.co.y for v in cverts))
            * (max(v.co.z for v in cverts) - min(v.co.z for v in cverts))
        )
        is_speck = n_f <= 12 and min_d > dist_speck
        is_floater = n_f < small_face_thresh and min_d > dist_small and cvol < main_vol * 0.015
        if is_speck or is_floater:
            del_faces.extend(cf)
            removed_comps += 1

    bm_main.free()

    removed_faces = len(del_faces)
    if del_faces:
        bmesh.ops.delete(bm, geom=del_faces, context="FACES")
        orphans = [v for v in bm.verts if not v.link_faces]
        if orphans:
            bmesh.ops.delete(bm, geom=orphans, context="VERTS")
    return removed_comps, removed_faces


def remove_nonmanifold_fins(bm):
    """
    Remove degenerate 1-triangle non-manifold 'fin' flaps produced by mesh decimation:
    faces with >=2 boundary edges and >=1 non-manifold edge (>2 incident faces).
    Removing such fins eliminates both spurious boundary edges and non-manifold edges.
    """
    removed = 0
    for _ in range(8):
        bm.faces.ensure_lookup_table()
        bm.edges.ensure_lookup_table()
        fins = [
            f
            for f in bm.faces
            if sum(1 for e in f.edges if len(e.link_faces) == 1) >= 2
            and sum(1 for e in f.edges if len(e.link_faces) > 2) >= 1
        ]
        if not fins:
            break
        bmesh.ops.delete(bm, geom=fins, context="FACES")
        removed += len(fins)
    orphans = [v for v in bm.verts if not v.link_faces]
    if orphans:
        bmesh.ops.delete(bm, geom=orphans, context="VERTS")
    return removed


def trace_boundary_cycles(bm):
    """
    Extract simple closed boundary edge cycles (each edge has len(link_faces) == 1).
    Works even when vertices touch non-manifold edges or bow-tie pinches.
    """
    bm.edges.ensure_lookup_table()
    bnd_edges = {e for e in bm.edges if len(e.link_faces) == 1}
    if not bnd_edges:
        return []

    # Build directed boundary half-edges opposite to the existing face winding
    # so new cap faces match outward orientation!
    adj = {}
    edge_lookup = {}
    for e in bnd_edges:
        f = e.link_faces[0]
        # Find loop in f using edge e
        v_src, v_dst = e.verts[0], e.verts[1]
        for loop in f.loops:
            if loop.edge == e:
                # Existing face traverses loop.vert -> loop.link_loop_next.vert
                # Hole cap should traverse opposite: dst -> src
                v_src = loop.link_loop_next.vert
                v_dst = loop.vert
                break
        adj.setdefault(v_src, []).append((v_dst, e))
        edge_lookup[e] = (v_src, v_dst)

    used_edges = set()
    cycles = []
    for start_e in list(bnd_edges):
        if start_e in used_edges:
            continue
        v_start, v_cur = edge_lookup[start_e]
        path_verts = [v_start, v_cur]
        path_edges = [start_e]
        used_edges.add(start_e)
        visited_idx = {v_start: 0, v_cur: 1}

        for _ in range(512):
            cands = [(nv, ne) for (nv, ne) in adj.get(v_cur, []) if ne not in used_edges]
            if not cands:
                break
            # Prefer closing back to v_start if available
            picked = None
            for nv, ne in cands:
                if nv == v_start:
                    picked = (nv, ne)
                    break
            if picked is None:
                # Next prefer closing any earlier vertex in path (handles figure-8 pinches cleanly)
                for nv, ne in cands:
                    if nv in visited_idx:
                        picked = (nv, ne)
                        break
            if picked is None:
                picked = cands[0]

            nv, ne = picked
            used_edges.add(ne)
            path_edges.append(ne)
            if nv in visited_idx:
                idx = visited_idx[nv]
                cyc_verts = path_verts[idx:]
                cyc_edges = path_edges[idx:]
                if len(cyc_verts) >= 3:
                    cycles.append((cyc_verts, cyc_edges))
                break
            visited_idx[nv] = len(path_verts)
            path_verts.append(nv)
            v_cur = nv

    return cycles


def fill_all_holes_preserve_uv(bm):
    """
    Fill open boundary holes (including bottoms and holes adjacent to non-manifold verts)
    per isolated boundary cycle so separate shells are NEVER bridged together.
    Assigns newly created cap face UVs from adjacent existing vertices.
    """
    uv_lay = bm.loops.layers.uv.active

    # Remove degenerate 1-tri non-manifold fins first so boundary loops become clean
    remove_nonmanifold_fins(bm)

    # Cache a representative UV per vertex from existing faces BEFORE filling
    vert_uv = {}
    if uv_lay is not None:
        for f in bm.faces:
            for loop in f.loops:
                if loop.vert not in vert_uv:
                    vert_uv[loop.vert] = loop[uv_lay].uv.copy()

    def apply_uv_to_new_faces(new_faces):
        if uv_lay is None or not new_faces:
            return
        for f in new_faces:
            if not f.is_valid:
                continue
            known = [vert_uv[l.vert] for l in f.loops if l.vert in vert_uv]
            fallback = (sum(known, Vector((0.0, 0.0))) / len(known)) if known else Vector((0.5, 0.5))
            for loop in f.loops:
                uv = vert_uv.get(loop.vert, fallback)
                loop[uv_lay].uv = uv.copy()
                if loop.vert not in vert_uv:
                    vert_uv[loop.vert] = uv.copy()

    # Pass 1: Clean manifold hole fill (never bridges across disjoint loops)
    for _ in range(3):
        bm.edges.ensure_lookup_table()
        bnd_edges = [e for e in bm.edges if len(e.link_faces) == 1]
        if not bnd_edges:
            break
        ret = bmesh.ops.holes_fill(bm, edges=bnd_edges, sides=0)
        created = [f for f in ret.get("faces", []) if f.is_valid]
        if not created:
            break
        tri_ret = bmesh.ops.triangulate(bm, faces=created)
        all_new = list({f for f in list(created) + list(tri_ret.get("faces", [])) if f.is_valid})
        apply_uv_to_new_faces(all_new)

    # Pass 2: Per-cycle direct cap (3-vert triangle or centroid fan for >=4 verts)
    # Handles remaining cycles touching pinched/non-manifold vertices without creating cross-bridges.
    for _ in range(4):
        cycles = trace_boundary_cycles(bm)
        if not cycles:
            break
        any_added = False
        new_faces = []
        for cyc_verts, _cyc_edges in cycles:
            n = len(cyc_verts)
            if n < 3:
                continue
            if n == 3:
                try:
                    f = bm.faces.new(cyc_verts)
                    new_faces.append(f)
                    any_added = True
                except ValueError:
                    pass
            else:
                center_co = sum((v.co for v in cyc_verts), Vector((0.0, 0.0, 0.0))) / float(n)
                vc = bm.verts.new(center_co)
                if uv_lay is not None:
                    known = [vert_uv[v] for v in cyc_verts if v in vert_uv]
                    if known:
                        vert_uv[vc] = sum(known, Vector((0.0, 0.0))) / float(len(known))
                for i in range(n):
                    v0 = cyc_verts[i]
                    v1 = cyc_verts[(i + 1) % n]
                    if v0 == v1:
                        continue
                    try:
                        f = bm.faces.new((v0, v1, vc))
                        new_faces.append(f)
                        any_added = True
                    except ValueError:
                        pass
                if not vc.link_faces:
                    bm.verts.remove(vc)
        apply_uv_to_new_faces(new_faces)
        if not any_added:
            break

    # Remove any zero-area degenerate faces and unify outward normals
    bm.faces.ensure_lookup_table()
    degen = [f for f in bm.faces if f.calc_area() < 1e-10]
    if degen:
        bmesh.ops.delete(bm, geom=degen, context="FACES")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # Second safety check: if any newly created cap faces have inward-pointing normals on a closed solid,
    # ensure consistent outward winding via mesh-center heuristic only for isolated flipped triangles.
    bm.faces.ensure_lookup_table()
    bm.normal_update()
    for f in bm.faces:
        if not f.is_valid:
            continue
        adj_normals = [nf.normal for e in f.edges for nf in e.link_faces if nf != f and nf.is_valid]
        if len(adj_normals) >= 2:
            avg_n = sum(adj_normals, Vector((0.0, 0.0, 0.0)))
            if avg_n.length > 1e-6 and f.normal.dot(avg_n.normalized()) < -0.5:
                f.normal_flip()
    bm.normal_update()


def calibrate_texture_for_toon(obj, img, concept_rgb: np.ndarray, tmp_png_path: str, color_thresh: float = 22.0):
    """
    Soften crushed baked shadows for Unity toon shader and nudge overall exposure/tint gently
    toward the concept art foreground average when clearly darkened or shifted.
    Returns (before_rgb, after_rgb, applied_note).
    """
    tex_rgb, arr = sample_mesh_tex_rgb(obj, img)
    luma_c = float(0.299 * concept_rgb[0] + 0.587 * concept_rgb[1] + 0.114 * concept_rgb[2])
    luma_t = float(0.299 * tex_rgb[0] + 0.587 * tex_rgb[1] + 0.114 * tex_rgb[2])
    d_before = float(np.linalg.norm(concept_rgb - tex_rgb))

    # Only adjust if clearly darkened (luma_t < 0.88 * luma_c) or clearly shifted (dRGB > color_thresh)
    if luma_t >= 0.88 * luma_c and d_before <= color_thresh:
        return tex_rgb, tex_rgb, "none"

    work = np.clip(arr / 255.0, 0.0, 1.0)

    # 1. Shadow lift gamma (lifts crushed dark crevices gently for toon shader without clipping highlights)
    gamma = 1.0
    if luma_t < 0.88 * luma_c and luma_t > 5.0:
        # Compute conservative gamma in [0.76, 0.96]
        ratio = luma_c / max(luma_t, 1.0)
        gamma = clamp(1.0 / (1.0 + 0.42 * math.log(max(1.0, ratio))), 0.76, 0.96)
        work = np.power(np.clip(work, 1e-6, 1.0), gamma)

    # Re-evaluate lifted mean RGB on pixels (weighted estimate via ratio)
    lifted_rgb = np.power(np.clip(tex_rgb / 255.0, 1e-6, 1.0), gamma) * 255.0

    # 2. Gentle bounded per-channel white-balance / exposure alignment (55% toward concept art, clamped [0.80, 1.28])
    gains = []
    for ch in range(3):
        raw_g = concept_rgb[ch] / max(lifted_rgb[ch], 8.0)
        blended_g = 1.0 + 0.55 * (raw_g - 1.0)
        gains.append(clamp(blended_g, 0.80, 1.28))
    gains_arr = np.array(gains, dtype=np.float32)
    work = np.clip(work * gains_arr[None, None, :], 0.0, 1.0)

    u8 = np.clip(np.round(work * 255.0), 0, 255).astype(np.uint8)
    write_rgb_png(tmp_png_path, u8)

    new_img = bpy.data.images.load(tmp_png_path, check_existing=False)
    new_img.name = img.name + "_cal"
    new_img.colorspace_settings.name = "sRGB"
    new_img.pack()

    # Replace image on material
    for slot in obj.material_slots:
        if slot.material and slot.material.use_nodes:
            for n in slot.material.node_tree.nodes:
                if n.type == "TEX_IMAGE":
                    n.image = new_img
    bpy.data.images.remove(img, do_unlink=True)

    after_rgb, _ = sample_mesh_tex_rgb(obj, new_img)
    note = f"gamma={gamma:.2f},gain={[round(g,2) for g in gains]}"
    return tex_rgb, after_rgb, note


def check_glb_uv_seam_normals(glb_path: str):
    """Verify 0 normal splits across shared 3D positions in exported GLB."""
    with open(glb_path, "rb") as f:
        f.read(12)
        jlen, _ = struct.unpack("<I4s", f.read(8))
        gltf = json.loads(f.read(jlen).decode("utf-8"))
        blen, _ = struct.unpack("<I4s", f.read(8))
        bin_data = f.read(blen)
    accs = gltf.get("accessors", [])
    bvs = gltf.get("bufferViews", [])

    def read_vec3(idx):
        acc = accs[idx]
        bv = bvs[acc["bufferView"]]
        stride = bv.get("byteStride") or 12
        base = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
        return [struct.unpack_from("<3f", bin_data, base + i * stride) for i in range(acc["count"])]

    pos_groups = {}
    for m in gltf.get("meshes", []):
        for prim in m.get("primitives", []):
            attrs = prim.get("attributes", {})
            if "POSITION" not in attrs or "NORMAL" not in attrs:
                continue
            for p, n in zip(read_vec3(attrs["POSITION"]), read_vec3(attrs["NORMAL"])):
                key = (round(p[0], 4), round(p[1], 4), round(p[2], 4))
                pos_groups.setdefault(key, []).append(n)
    splits = 0
    min_dot = 1.0
    for nlist in pos_groups.values():
        if len(nlist) < 2:
            continue
        n0 = nlist[0]
        l0 = math.sqrt(n0[0] ** 2 + n0[1] ** 2 + n0[2] ** 2) or 1.0
        for nk in nlist[1:]:
            lk = math.sqrt(nk[0] ** 2 + nk[1] ** 2 + nk[2] ** 2) or 1.0
            dot = (n0[0] * nk[0] + n0[1] * nk[1] + n0[2] * nk[2]) / (l0 * lk)
            if dot < min_dot:
                min_dot = dot
            if dot < 0.999:
                splits += 1
    return splits, round(min_dot, 5)


def process_one(item, repo_root: str, no_color_fix: bool, rot_z_deg: float = 0.0, color_thresh: float = 22.0):
    aid = item["id"]
    cat = item["category"].replace("/", os.sep)
    glb_path = os.path.join(repo_root, "art", "ai3d", cat, aid, f"{aid}.glb")
    concept_path = os.path.join(repo_root, item["front_image"].replace("/", os.sep))
    target_h = float(item["height_m"])

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=glb_path)
    objs = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = aid
    if obj.parent is not None:
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    for o in list(bpy.data.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    if abs(rot_z_deg) > 1e-5:
        obj.rotation_mode = "XYZ"
        obj.rotation_euler[2] += math.radians(rot_z_deg)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    # Normalize scale early so floater distance thresholds are always in exact meters
    pts0 = [v.co for v in obj.data.vertices]
    if pts0:
        z_span0 = max(p.z for p in pts0) - min(p.z for p in pts0)
        if z_span0 > 1e-6 and abs(z_span0 - target_h) > 1e-3:
            s0 = target_h / z_span0
            obj.scale = (s0, s0, s0)
            bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    # Weld UV-seam split verts (preserves per-loop UVs!) to get true 3D topology
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-4)

    tris_before, bnd_before, nonman_before, comps_before = measure_topology(bm)

    # Remove loose wire edges / orphan verts before floater & hole processing
    loose_edges = [e for e in bm.edges if not e.link_faces]
    if loose_edges:
        bmesh.ops.delete(bm, geom=loose_edges, context="EDGES")
    loose_verts = [v for v in bm.verts if not v.link_faces]
    if loose_verts:
        bmesh.ops.delete(bm, geom=loose_verts, context="VERTS")

    # 1. Remove detached floating fragments (preserving intended parts)
    removed_comps, removed_faces = remove_floating_components(bm, target_h)

    # 2. Fill open holes (including bottom) while preserving UV coordinates
    fill_all_holes_preserve_uv(bm)

    # Final triangulation + clean writeback
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    tris_after, bnd_after, nonman_after, comps_after = measure_topology(bm)
    bm.to_mesh(obj.data)
    bm.free()

    # 3. Enforce 100% smooth normals (no sharp edges, no custom split normals)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    if obj.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    for aname in ("sharp_edge", "sharp_face"):
        attr = obj.data.attributes.get(aname)
        if attr is not None:
            obj.data.attributes.remove(attr)
    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))
    obj.data.validate(verbose=False)
    obj.data.update()

    # 4. Normalize exact height_m, center X/Y=0, base Z=0.000
    pts = [v.co for v in obj.data.vertices]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    s = target_h / max(1e-6, mx.z - mn.z)
    obj.scale = (s, s, s)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    pts = [v.co for v in obj.data.vertices]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    obj.location = Vector((-(mn.x + mx.x) * 0.5, -(mn.y + mx.y) * 0.5, -mn.z))
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # 5. Clean single material + gentle toon shadow-lift/color calibration
    concept_rgb = avg_concept_rgb(concept_path)
    img = find_base_color_image(obj)
    color_note = "none"
    if img is not None:
        if not no_color_fix:
            tmp_png = os.path.join(r"C:\Windows\Temp", f"horango_cal_{aid}.png")
            tex_before, tex_after, color_note = calibrate_texture_for_toon(
                obj, img, concept_rgb, tmp_png, color_thresh=color_thresh
            )
            try:
                os.remove(tmp_png)
            except OSError:
                pass
        else:
            tex_before, _ = sample_mesh_tex_rgb(obj, img)
            tex_after = tex_before
        # Ensure clean single Principled BSDF material (Metallic=0, Roughness=0.9)
        img_final = find_base_color_image(obj)
        mat = bpy.data.materials.new(name="Horango_BaseColor_Mat")
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out_n = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.inputs["Metallic"].default_value = 0.0
        bsdf.inputs["Roughness"].default_value = 0.9
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = 0.15
        if img_final is not None:
            tn = nt.nodes.new("ShaderNodeTexImage")
            tn.image = img_final
            nt.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
        nt.links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])
        obj.data.materials.clear()
        obj.data.materials.append(mat)
        for m in list(bpy.data.materials):
            if m != mat:
                bpy.data.materials.remove(m, do_unlink=True)
        for im in list(bpy.data.images):
            if im != img_final:
                bpy.data.images.remove(im, do_unlink=True)
    else:
        tex_before = np.zeros(3)
        tex_after = np.zeros(3)

    # 6. Export cleaned GLB
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        use_selection=True,
        export_format="GLB",
        export_image_format="AUTO",
        export_materials="EXPORT",
        export_yup=True,
        export_normals=True,
        export_tangents=False,
    )

    pts = [v.co for v in obj.data.vertices]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    dims = mx - mn
    normal_splits, min_dot = check_glb_uv_seam_normals(glb_path)

    res = {
        "id": aid,
        "category": item["category"],
        "tris_before": tris_before,
        "tris_after": tris_after,
        "bnd_before": bnd_before,
        "bnd_after": bnd_after,
        "nonman_after": nonman_after,
        "comps_before": comps_before,
        "comps_after": comps_after,
        "removed_floaters_comps": removed_comps,
        "removed_floaters_faces": removed_faces,
        "dims": [round(dims.x, 3), round(dims.y, 3), round(dims.z, 3)],
        "z_min": round(mn.z, 5),
        "concept_rgb": [round(float(x), 1) for x in concept_rgb],
        "tex_rgb_before": [round(float(x), 1) for x in tex_before],
        "tex_rgb_after": [round(float(x), 1) for x in tex_after],
        "dRGB_before": round(float(np.linalg.norm(concept_rgb - tex_before)), 1),
        "dRGB_after": round(float(np.linalg.norm(concept_rgb - tex_after)), 1),
        "color_note": color_note,
        "normal_splits": normal_splits,
        "normal_min_dot": min_dot,
        "glb_size_bytes": os.path.getsize(glb_path),
    }
    print(
        f"[CLEAN] {aid:20s} | tris {tris_before:4d}->{tris_after:4d} | bnd {bnd_before:4d}->{bnd_after:3d} "
        f"| floaters -{removed_comps:2d}({removed_faces:3d}f) | dRGB {res['dRGB_before']:5.1f}->{res['dRGB_after']:5.1f} "
        f"| norm_splits={normal_splits} | Z0={res['z_min']:.4f}"
    )
    return res


def main():
    args = parse_args()
    with open(args.config, "r", encoding="utf-8") as f:
        cfg = json.load(f)

    only_ids = {s.strip() for s in args.ids.split(",") if s.strip()}
    skip_ids = {s.strip() for s in args.skip_ids.split(",") if s.strip()}
    rot_map = {}
    for pair in args.rot_z_map.split(","):
        if ":" in pair:
            k, v = pair.split(":", 1)
            rot_map[k.strip()] = float(v.strip())

    results = []
    for item in cfg["assets"]:
        aid = item["id"]
        if only_ids and aid not in only_ids:
            continue
        if aid in skip_ids:
            continue
        results.append(
            process_one(
                item,
                args.repo_root,
                args.no_color_fix,
                rot_z_deg=rot_map.get(aid, 0.0),
                color_thresh=args.color_thresh,
            )
        )

    os.makedirs(os.path.dirname(os.path.abspath(args.report_json)), exist_ok=True)
    with open(args.report_json, "w", encoding="utf-8") as f:
        json.dump(results, f, indent=2, ensure_ascii=False)
    print(f"DONE cleanup_31_models ({len(results)} models) -> {args.report_json}")


if __name__ == "__main__":
    main()
