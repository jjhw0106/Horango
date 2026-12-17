"""
Post-process a raw TRELLIS.2 weapon GLB for Horango Stage 6 (spec Sections 2 & 3).

Guarantees:
- Origin = grip center (configurable --grip-z-frac along Z length, centered on handle X/Y at grip band)
- Orientation = handle along Blender +Z (head/tip at +Z), cutting edge along Blender +X
- Exact target length (--length-m, e.g. 0.65m for stone_axe)
- Clean low-poly topology (300~800 tris, max 1,500), holes filled, floaters removed
- Shade Smooth, 0 UV-seam normal splits, single 512x512 Base Color PNG (no Metallic/Roughness maps)
- Optional gentle toon shadow-lift & concept-art color alignment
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
    p.add_argument("--input", required=True)
    p.add_argument("--output", required=True)
    p.add_argument("--name", required=True)
    p.add_argument("--concept", default="", help="Optional concept art PNG for gentle color alignment")
    p.add_argument("--length-m", type=float, default=0.65)
    p.add_argument("--target-tris", type=int, default=700)
    p.add_argument("--tex-size", type=int, default=512)
    p.add_argument("--grip-z-frac", type=float, default=0.22, help="Grip center Z fraction from bottom [0..1]")
    p.add_argument("--rot-x", type=float, default=0.0)
    p.add_argument("--rot-y", type=float, default=0.0)
    p.add_argument("--rot-z", type=float, default=0.0)
    p.add_argument("--render-dir", default="", help="Optional standalone Front/Side/Quarter45 render dir")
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


def render_standalone(obj, render_dir: str, res: int = 448):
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

    pts = [obj.matrix_world @ v.co for v in obj.data.vertices]
    bmin = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    bmax = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    center = (bmin + bmax) * 0.5
    dist = max((bmax - bmin).x, (bmax - bmin).y, (bmax - bmin).z, 0.2) * 2.1

    cd = bpy.data.cameras.new("Cam")
    cd.lens = 50.0
    co = bpy.data.objects.new("Cam", cd)
    scene.collection.objects.link(co)
    scene.camera = co

    views = {
        "front": center + Vector((0.0, -dist, 0.0)),
        "side": center + Vector((dist, 0.0, 0.0)),
        "quarter45": center + Vector((dist * 0.55, -dist * 0.55, dist * 0.62)),
    }
    for vn, loc in views.items():
        co.location = loc
        co.rotation_euler = (center - loc).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(render_dir, f"{vn}.png")
        bpy.ops.render.render(write_still=True)


def main():
    args = parse_args()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=args.input)
    objs = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = args.name
    if obj.parent is not None:
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    for o in list(bpy.data.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Optional orientation adjustments (so handle=+Z, blade=+X)
    obj.rotation_mode = "XYZ"
    if abs(args.rot_x) > 1e-5 or abs(args.rot_y) > 1e-5 or abs(args.rot_z) > 1e-5:
        obj.rotation_euler = (math.radians(args.rot_x), math.radians(args.rot_y), math.radians(args.rot_z))
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    # Weld UV-seam verts, remove small floaters, fill open holes preserving UV
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-4)

    # Keep main component + any substantial attached components (>5% faces)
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
        tot_f = len(bm.faces)
        del_f = [f for c in comps[1:] if len(c) < max(20, int(tot_f * 0.05)) for f in c]
        if del_f:
            bmesh.ops.delete(bm, geom=del_f, context="FACES")

    uv_lay = bm.loops.layers.uv.active
    vert_uv = {}
    if uv_lay:
        for f in bm.faces:
            for l in f.loops:
                vert_uv.setdefault(l.vert, l[uv_lay].uv.copy())
    for _ in range(3):
        bnd = [e for e in bm.edges if len(e.link_faces) == 1]
        if not bnd:
            break
        ret = bmesh.ops.holes_fill(bm, edges=bnd, sides=0)
        created = [f for f in ret.get("faces", []) if f.is_valid]
        if not created:
            break
        tri_ret = bmesh.ops.triangulate(bm, faces=created)
        all_new = list({f for f in list(created) + list(tri_ret.get("faces", [])) if f.is_valid})
        if uv_lay:
            for f in all_new:
                known = [vert_uv[l.vert] for l in f.loops if l.vert in vert_uv]
                fb = (sum(known, Vector((0.0, 0.0))) / len(known)) if known else Vector((0.5, 0.5))
                for l in f.loops:
                    l[uv_lay].uv = vert_uv.get(l.vert, fb).copy()

    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(obj.data)
    bm.free()

    # Optional decimate if over target_tris
    if args.target_tris > 0 and len(obj.data.polygons) > int(args.target_tris * 1.08):
        mod = obj.modifiers.new("Decimate", "DECIMATE")
        mod.ratio = args.target_tris / float(len(obj.data.polygons))
        mod.use_collapse_triangulate = True
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)

    # Scale exact total length along Z to args.length_m
    pts = [v.co for v in obj.data.vertices]
    z_min, z_max = min(p.z for p in pts), max(p.z for p in pts)
    s = args.length_m / max(1e-6, z_max - z_min)
    obj.scale = (s, s, s)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    # Place origin (0,0,0) at grip center: Z = z_min + grip_z_frac * length, X/Y = handle center at grip band
    pts = [v.co for v in obj.data.vertices]
    z_min, z_max = min(p.z for p in pts), max(p.z for p in pts)
    z_grip = z_min + (z_max - z_min) * args.grip_z_frac
    grip_band = [p for p in pts if abs(p.z - z_grip) <= 0.06]
    if grip_band:
        gx = (min(p.x for p in grip_band) + max(p.x for p in grip_band)) * 0.5
        gy = (min(p.y for p in grip_band) + max(p.y for p in grip_band)) * 0.5
    else:
        gx = (min(p.x for p in pts) + max(p.x for p in pts)) * 0.5
        gy = (min(p.y for p in pts) + max(p.y for p in pts)) * 0.5
    obj.location = Vector((-gx, -gy, -z_grip))
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # Shade Smooth + 0 split normals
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

    # Single 512x512 Base Color PNG + optional gentle toon shadow-lift
    img = find_base_color_image(obj)
    color_note = "none"
    if img is not None:
        if img.size[0] != args.tex_size or img.size[1] != args.tex_size:
            img.scale(args.tex_size, args.tex_size)
        if args.concept and os.path.exists(args.concept):
            c_rgb = avg_concept_rgb(args.concept)
            t_rgb, arr = sample_mesh_tex_rgb(obj, img)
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
                tmp_png = os.path.join(r"C:\Windows\Temp", f"horango_weap_{args.name}.png")
                write_rgb_png(tmp_png, np.clip(np.round(work * 255.0), 0, 255).astype(np.uint8))
                new_img = bpy.data.images.load(tmp_png, check_existing=False)
                new_img.name = f"{args.name}_BaseColor_512"
                new_img.colorspace_settings.name = "sRGB"
                new_img.pack()
                try:
                    os.remove(tmp_png)
                except OSError:
                    pass
                img = new_img
                color_note = f"gamma={gamma:.2f},gain={[round(g,2) for g in gains]}"
        else:
            img.name = f"{args.name}_BaseColor_512"
            img.colorspace_settings.name = "sRGB"
            img.pack()

        mat = bpy.data.materials.new(name=f"{args.name}_Mat")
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
        obj.data.materials.clear()
        obj.data.materials.append(mat)
        for m in list(bpy.data.materials):
            if m != mat:
                bpy.data.materials.remove(m, do_unlink=True)
        for im in list(bpy.data.images):
            if im != img:
                bpy.data.images.remove(im, do_unlink=True)

    # Export GLB
    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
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
        render_standalone(obj, args.render_dir)

    bm_m = bmesh.new()
    bm_m.from_mesh(obj.data)
    bmesh.ops.triangulate(bm_m, faces=bm_m.faces[:])
    bmesh.ops.remove_doubles(bm_m, verts=bm_m.verts[:], dist=1e-4)
    tris = len(bm_m.faces)
    bnd = sum(1 for e in bm_m.edges if len(e.link_faces) == 1)
    bm_m.free()

    pts = [v.co for v in obj.data.vertices]
    bmin = [round(min(p[i] for p in pts), 4) for i in range(3)]
    bmax = [round(max(p[i] for p in pts), 4) for i in range(3)]
    dims = [round(bmax[i] - bmin[i], 4) for i in range(3)]
    splits = check_glb_uv_seam_normals(args.output)

    stats = {
        "name": args.name,
        "output": args.output,
        "tris": tris,
        "bnd": bnd,
        "dims_m": dims,
        "bbox_min": bmin,
        "bbox_max": bmax,
        "grip_z_frac": args.grip_z_frac,
        "tex_size": args.tex_size,
        "normal_splits": splits,
        "color_note": color_note,
        "glb_size_bytes": os.path.getsize(args.output),
    }
    print("WEAPON_POST_JSON=" + json.dumps(stats, ensure_ascii=False))
    if args.stats_json:
        os.makedirs(os.path.dirname(os.path.abspath(args.stats_json)), exist_ok=True)
        with open(args.stats_json, "w", encoding="utf-8") as f:
            json.dump(stats, f, indent=2, ensure_ascii=False)


if __name__ == "__main__":
    main()
