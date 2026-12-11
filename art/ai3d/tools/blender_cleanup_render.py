"""
Blender 4.5 headless cleanup, decimation, texture simplification, GLB export, and 4-view render script.

Usage:
    blender.exe --background --python blender_cleanup_render.py -- \
        --input raw.glb \
        --output-glb cleaned.glb \
        --render-dir renders/ \
        --height-m 1.65 \
        --target-tris 4000 \
        --tex-size 1024 \
        --stats-json stats.json
"""

import argparse
import json
import math
import os
import sys

import bpy
import bmesh
from mathutils import Vector


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    parser = argparse.ArgumentParser()
    parser.add_argument("--input", required=True, help="Input raw GLB path")
    parser.add_argument("--output-glb", required=True, help="Output cleaned GLB path")
    parser.add_argument("--render-dir", default="", help="Directory for 4-view PNG renders")
    parser.add_argument("--height-m", type=float, default=1.65, help="Target Z height in meters")
    parser.add_argument("--target-tris", type=int, default=4000, help="Target triangle count")
    parser.add_argument("--tex-size", type=int, default=1024, help="Base Color texture resolution")
    parser.add_argument("--rot-z", type=float, default=0.0, help="Extra Z rotation in degrees before normalizing")
    parser.add_argument("--stats-json", default="", help="Optional output JSON for exact measured stats")
    parser.add_argument("--render-res", type=int, default=768, help="Render square resolution")
    parser.add_argument("--samples", type=int, default=32, help="Cycles render samples")
    return parser.parse_args(argv)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def count_mesh_triangles(obj) -> int:
    depsgraph = bpy.context.evaluated_depsgraph_get()
    eval_obj = obj.evaluated_get(depsgraph)
    mesh = eval_obj.to_mesh()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    tri_count = len(bm.faces)
    bm.free()
    eval_obj.to_mesh_clear()
    return tri_count


def get_world_bbox(obj):
    verts_world = [obj.matrix_world @ v.co for v in obj.data.vertices]
    xs = [v.x for v in verts_world]
    ys = [v.y for v in verts_world]
    zs = [v.z for v in verts_world]
    return Vector((min(xs), min(ys), min(zs))), Vector((max(xs), max(ys), max(zs)))


def find_base_color_image(obj):
    for slot in obj.material_slots:
        mat = slot.material
        if not mat or not mat.use_nodes:
            continue
        for node in mat.node_tree.nodes:
            if node.type == "BSDF_PRINCIPLED":
                base_in = node.inputs.get("Base Color")
                if base_in and base_in.is_linked:
                    src = base_in.links[0].from_node
                    if src.type == "TEX_IMAGE" and src.image:
                        return src.image
                    # Follow one hop if Mix/Color/Separate node sits in between
                    for inp in src.inputs:
                        if inp.is_linked and inp.links[0].from_node.type == "TEX_IMAGE":
                            img = inp.links[0].from_node.image
                            if img:
                                return img
        # Fallback: any TEX_IMAGE node in material
        for node in mat.node_tree.nodes:
            if node.type == "TEX_IMAGE" and node.image:
                return node.image
    # Global fallback
    for img in bpy.data.images:
        if img.size[0] > 0 and img.size[1] > 0:
            return img
    return None


def simplify_material_base_color_only(obj, tex_size: int):
    src_img = find_base_color_image(obj)

    # Create a clean copy of Base Color image at target resolution
    clean_img = None
    if src_img is not None:
        clean_img = src_img.copy()
        clean_img.name = f"BaseColor_{tex_size}"
        clean_img.colorspace_settings.name = "sRGB"
        if clean_img.size[0] != tex_size or clean_img.size[1] != tex_size:
            clean_img.scale(tex_size, tex_size)
        clean_img.file_format = "PNG"
        clean_img.pack()

    # Build clean single Principled BSDF material (Base Color only, no Metallic/Roughness maps)
    mat = bpy.data.materials.new(name="Horango_BaseColor_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out_node = nt.nodes.new("ShaderNodeOutputMaterial")
    out_node.location = (300, 0)

    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (0, 0)
    bsdf.inputs["Metallic"].default_value = 0.0
    bsdf.inputs["Roughness"].default_value = 0.9
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.15

    if clean_img is not None:
        tex_node = nt.nodes.new("ShaderNodeTexImage")
        tex_node.location = (-320, 0)
        tex_node.image = clean_img
        nt.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])

    nt.links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])

    obj.data.materials.clear()
    obj.data.materials.append(mat)

    # Purge unused materials and images (strips metallic/roughness textures completely)
    for m in list(bpy.data.materials):
        if m != mat:
            bpy.data.materials.remove(m, do_unlink=True)
    for img in list(bpy.data.images):
        if img != clean_img:
            bpy.data.images.remove(img, do_unlink=True)

    return clean_img


def setup_render_scene(res: int, samples: int):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"

    # Match Horango #D9D9D9 light-gray background (sRGB 217/255 ≈ 0.851 -> linear ~0.694)
    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.694, 0.694, 0.694, 1.0)
        bg.inputs["Strength"].default_value = 0.85

    # Soft studio 3-point lighting
    def add_sun(name, energy, rot_deg):
        ldata = bpy.data.lights.new(name=name, type="SUN")
        ldata.energy = energy
        ldata.angle = math.radians(15.0)
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        scene.collection.objects.link(lobj)
        lobj.rotation_euler = tuple(math.radians(a) for a in rot_deg)

    add_sun("KeySun", 2.2, (50, 0, -35))
    add_sun("FillSun", 1.0, (40, 0, 140))
    add_sun("RimSun", 0.7, (25, 0, 180))


def point_camera_at(cam_obj, location: Vector, target: Vector):
    cam_obj.location = location
    direction = target - location
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def render_four_views(obj, render_dir: str, res: int, samples: int):
    os.makedirs(render_dir, exist_ok=True)
    setup_render_scene(res, samples)

    bmin, bmax = get_world_bbox(obj)
    center = (bmin + bmax) * 0.5
    size = bmax - bmin
    max_dim = max(size.x, size.y, size.z, 0.1)

    cam_data = bpy.data.cameras.new("RenderCam")
    cam_data.lens = 50.0
    cam_obj = bpy.data.objects.new("RenderCam", cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj

    dist = max_dim * 2.15
    views = {
        "front": center + Vector((0.0, -dist, 0.0)),
        "side": center + Vector((-dist, 0.0, 0.0)),
        "back": center + Vector((0.0, dist, 0.0)),
        # Quarter-view: 45 deg top-down elevation, 45 deg azimuth (front-right)
        "quarter45": center + Vector((dist * 0.5, -dist * 0.5, dist * 0.7071)) * 1.05,
    }

    rendered = {}
    for name, loc in views.items():
        point_camera_at(cam_obj, loc, center)
        out_path = os.path.join(render_dir, f"{name}.png")
        bpy.context.scene.render.filepath = out_path
        bpy.ops.render.render(write_still=True)
        rendered[name] = out_path
    return rendered


def main():
    args = parse_args()
    clear_scene()

    bpy.ops.import_scene.gltf(filepath=args.input)

    mesh_objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not mesh_objs:
        raise RuntimeError(f"No mesh objects found in {args.input}")

    # Apply existing transforms and join into a single mesh object
    bpy.ops.object.select_all(action="DESELECT")
    for o in mesh_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = mesh_objs[0]
    if len(mesh_objs) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = os.path.splitext(os.path.basename(args.output_glb))[0]

    # Unparent if needed while keeping transform
    if obj.parent is not None:
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    # Remove leftover empties
    for o in list(bpy.context.scene.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Weld duplicate UV-seam vertices (preserves per-loop UVs!) and clear broken split normals
    bm_weld = bmesh.new()
    bm_weld.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm_weld, verts=bm_weld.verts[:], dist=1e-5)
    bm_weld.to_mesh(obj.data)
    bm_weld.free()
    obj.data.validate(verbose=False)
    obj.data.update()
    try:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    except Exception:
        pass

    raw_tris = count_mesh_triangles(obj)

    # Optional extra Z rotation (degrees)
    if abs(args.rot_z) > 1e-5:
        obj.rotation_euler[2] += math.radians(args.rot_z)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    # Normalize scale to target height_m, center X/Y at 0, place feet at Z = 0
    bmin, bmax = get_world_bbox(obj)
    cur_height = max(bmax.z - bmin.z, 1e-6)
    scale_factor = args.height_m / cur_height
    obj.scale = (scale_factor, scale_factor, scale_factor)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    bmin, bmax = get_world_bbox(obj)
    offset = Vector((-(bmin.x + bmax.x) * 0.5, -(bmin.y + bmax.y) * 0.5, -bmin.z))
    obj.location = offset
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # Decimate to target_tris only if mesh exceeds target by >8%
    if args.target_tris > 0 and raw_tris > int(args.target_tris * 1.08):
        ratio = max(0.005, min(1.0, args.target_tris / float(raw_tris)))
        mod = obj.modifiers.new(name="Decimate", type="DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)

        # Second pass if still >12% over target
        mid_tris = count_mesh_triangles(obj)
        if mid_tris > int(args.target_tris * 1.12):
            ratio2 = max(0.1, args.target_tris / float(mid_tris))
            mod2 = obj.modifiers.new(name="Decimate2", type="DECIMATE")
            mod2.decimate_type = "COLLAPSE"
            mod2.ratio = ratio2
            mod2.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=mod2.name)

    # Ensure clean normals & exact post-decimation scale/origin (feet at Z=0)
    bpy.ops.object.shade_smooth()
    bmin_d, bmax_d = get_world_bbox(obj)
    cur_h2 = max(bmax_d.z - bmin_d.z, 1e-6)
    s2 = args.height_m / cur_h2
    obj.scale = (s2, s2, s2)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bmin_d, bmax_d = get_world_bbox(obj)
    obj.location = Vector((-(bmin_d.x + bmax_d.x) * 0.5, -(bmin_d.y + bmax_d.y) * 0.5, -bmin_d.z))
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    clean_img = simplify_material_base_color_only(obj, args.tex_size)

    final_tris = count_mesh_triangles(obj)
    bmin_f, bmax_f = get_world_bbox(obj)
    dims_f = bmax_f - bmin_f

    os.makedirs(os.path.dirname(os.path.abspath(args.output_glb)), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    bpy.ops.export_scene.gltf(
        filepath=args.output_glb,
        use_selection=True,
        export_format="GLB",
        export_image_format="AUTO",
        export_materials="EXPORT",
        export_yup=True,
    )

    rendered = {}
    if args.render_dir:
        rendered = render_four_views(obj, args.render_dir, args.render_res, args.samples)

    stats = {
        "input": args.input,
        "output_glb": args.output_glb,
        "raw_triangles": raw_tris,
        "final_triangles": final_tris,
        "bbox_min": [round(v, 4) for v in bmin_f],
        "bbox_max": [round(v, 4) for v in bmax_f],
        "dimensions_m": [round(v, 4) for v in dims_f],
        "texture_size": list(clean_img.size) if clean_img else None,
        "num_images_exported": len(bpy.data.images),
        "glb_size_bytes": os.path.getsize(args.output_glb),
        "renders": rendered,
    }
    print("BLENDER_STATS_JSON=" + json.dumps(stats, ensure_ascii=False))
    if args.stats_json:
        os.makedirs(os.path.dirname(os.path.abspath(args.stats_json)), exist_ok=True)
        with open(args.stats_json, "w", encoding="utf-8") as f:
            json.dump(stats, f, indent=2, ensure_ascii=False)


if __name__ == "__main__":
    main()
