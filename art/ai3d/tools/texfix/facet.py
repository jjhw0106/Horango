"""
facet — 바위·광석·돌탑용 각진 저폴리 후처리 (quality_plan 2절 4번)  2026-12-17
  blender.exe -b --python facet.py -- in.glb out.glb [각도=8] [목표삼각형=0]
평면 데시메이트(각도 이하로 거의 평평한 면을 합침) → 면마다 평평한 셰이딩 → GLB 내보내기.
텍스처·UV·재질은 유지한다. 뼈 없는 정지 모델 전용.
"""
import bpy, sys, math
a = sys.argv[sys.argv.index('--') + 1:]
src, dst = a[0], a[1]
angle = float(a[2]) if len(a) > 2 else 8.0
target = int(a[3]) if len(a) > 3 else 0
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
tris0 = tris1 = 0
for o in [o for o in bpy.context.scene.objects if o.type == 'MESH']:
    tris0 += sum(len(p.vertices) - 2 for p in o.data.polygons)
    bpy.context.view_layer.objects.active = o
    m = o.modifiers.new('planar', 'DECIMATE')
    m.decimate_type = 'DISSOLVE'
    m.angle_limit = math.radians(angle)
    m.delimit = {'UV'}                      # UV 경계는 지키기(텍스처 깨짐 방지)
    bpy.ops.object.modifier_apply(modifier='planar')
    tr = bpy.ops.object.modifier_add(type='TRIANGULATE'); bpy.ops.object.modifier_apply(modifier=o.modifiers[-1].name)
    if target:
        t = sum(len(p.vertices) - 2 for p in o.data.polygons)
        if t > target:
            d = o.modifiers.new('dec', 'DECIMATE'); d.ratio = target / t
            bpy.ops.object.modifier_apply(modifier='dec')
    for p in o.data.polygons:
        p.use_smooth = False
    tris1 += sum(len(p.vertices) - 2 for p in o.data.polygons)
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', export_animations=False)
print(f'[facet] {src} → {dst}: 삼각형 {tris0} → {tris1}, 각도 {angle}°', flush=True)
