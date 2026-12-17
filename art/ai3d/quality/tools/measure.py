import bpy, sys, os, json, math
from mathutils import Vector
argv = sys.argv[sys.argv.index('--')+1:]
src, out = argv[0], argv[1]
res = {}
def setup():
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE_NEXT'
    try: sc.eevee.taa_render_samples = 1
    except Exception: pass
    sc.render.resolution_x = sc.render.resolution_y = 512
    sc.render.film_transparent = True
    sc.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    cam.data.type = 'ORTHO'
    sc.collection.objects.link(cam); sc.camera = cam
    return cam
for fn in sorted(os.listdir(src)):
    if not fn.endswith('.glb'): continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(src, fn))
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH' and not o.name.startswith(('1H_', '2H_', 'Icosphere'))]
    tris = sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in meshes)
    imgs = sorted({(i.name, i.size[0], i.size[1]) for i in bpy.data.images if i.size[0]})
    mats = sorted({m.name for o in meshes for m in o.data.materials if m})
    for o in bpy.context.scene.objects:
        if o.type == 'MESH' and o not in meshes: o.hide_render = True
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in meshes:
        ev = o.evaluated_get(dg); me = ev.to_mesh()
        pts += [o.matrix_world @ v.co for v in me.vertices]; ev.to_mesh_clear()
    lo = Vector([min(p[i] for p in pts) for i in range(3)]); hi = Vector([max(p[i] for p in pts) for i in range(3)])
    c = (lo+hi)/2; size = hi-lo
    # materials: albedo emission, then world normal emission
    def set_mode(mode):
        for o in meshes:
            for slot in o.material_slots:
                m = slot.material
                if not m or not m.use_nodes: continue
                nt = m.node_tree
                bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
                outn = next((n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'), None)
                em = nt.nodes.get('qa_em') or nt.nodes.new('ShaderNodeEmission'); em.name = 'qa_em'
                for l in list(em.inputs['Color'].links): nt.links.remove(l)
                if mode == 'albedo':
                    src_sock = None
                    if bsdf and bsdf.inputs['Base Color'].links:
                        src_sock = bsdf.inputs['Base Color'].links[0].from_socket
                    if src_sock: nt.links.new(src_sock, em.inputs['Color'])
                    elif bsdf: em.inputs['Color'].default_value = bsdf.inputs['Base Color'].default_value
                else:
                    geo = nt.nodes.get('qa_geo') or nt.nodes.new('ShaderNodeNewGeometry'); geo.name = 'qa_geo'
                    mp = nt.nodes.get('qa_map') or nt.nodes.new('ShaderNodeVectorMath'); mp.name = 'qa_map'
                    mp.operation = 'MULTIPLY_ADD'; mp.inputs[1].default_value = (0.5,0.5,0.5); mp.inputs[2].default_value = (0.5,0.5,0.5)
                    nt.links.new(geo.outputs['Normal'], mp.inputs[0]); nt.links.new(mp.outputs[0], em.inputs['Color'])
                nt.links.new(em.outputs[0], outn.inputs['Surface'])
                m.blend_method = 'CLIP' if hasattr(m, 'blend_method') else None
    cam = setup()
    base = fn[:-4]
    for view, d in (('front', Vector((0,-1,0))), ('side', Vector((1,0,0)))):
        cam.location = c + d*10                      # d = 물체에서 카메라 쪽 (정면 = -Y)
        cam.rotation_euler = (-d).to_track_quat('-Z','Y').to_euler()
        cam.data.ortho_scale = max(size.x if view=='front' else size.y, size.z) * 1.05
        for mode in ('albedo', 'normal'):
            set_mode(mode)
            bpy.context.scene.render.filepath = os.path.join(out, f'{base}_{view}_{mode}.png')
            bpy.ops.render.render(write_still=True)
    res[base] = {'tris': tris, 'images': imgs, 'materials': len(mats), 'size': [round(x,3) for x in size]}
    print('QA', base, tris, imgs, flush=True)
json.dump(res, open(os.path.join(out, 'meta.json'), 'w'), indent=1)
