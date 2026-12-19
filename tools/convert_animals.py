# 북유럽 들짐승 모델 만들기 (Blender 배경 실행용) — 받은 CC0 원본을 게임용 glb 로 바꾼다.
#
#   "/mnt/c/workspace/00. tools/blender/5.3.1/blender.exe" -b --factory-startup --disable-autoexec \
#       --python "$(wslpath -w tools/convert_animals.py)" -- <poly.pizza 받은 폴더> <boar_0.blend> <내보낼 폴더>
#
# 하는 일
#   - Quaternius Ultimate Animated Animals (사슴·수사슴·늑대·황소): 쓰는 동작 5개만 남기고(원본은 같은 동작이 이름만 달리 두 벌),
#     게임이 찾는 이름 Idle·Walk·Run·Attack·Death 로 맞춘다(Gallop → Run, Attack_Headbutt → Attack). 재질 이름을 Beast_* 로 바꾼다. 황소는 검정 → 들소 갈색.
#   - OpenGameArt 멧돼지(Teh_Bucket): 앞을 다른 모델과 같은 쪽으로 돌리고, 얼룩이 심한 털 텍스처를 뭉개고 밝혀서
#     다른 짐승처럼 단색에 가깝게 만든다. 원본에 걷기·공격만 있어서 Idle(숨쉬기)·Run(걷기를 빠르게)·Death(옆으로 쓰러짐)를 만든다.
#   - 재질 이름 Beast_* : 게임(Models.FixMaterials)이 공룡에게 하던 "채도·밝기 올리기"를 하지 않는 표시.
# 출처·라이선스는 docs/LICENSES.md.
import bpy, sys, os, math
import numpy as np
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index("--") + 1:]
SRC, BOAR_BLEND, OUT = args[0], args[1], args[2]

# 이름 → (원본 파일, 남길 동작 {원본 이름: 새 이름}, 재질 색 바꾸기 {재질 이름: 선형 RGB})
QUATERNIUS = {
    "Deer": ("Deer_T6Cs7tmMHJ.glb", {"Idle": "Idle", "Walk": "Walk", "Gallop": "Run", "Attack_Headbutt": "Attack", "Death": "Death"}, {}),
    "Stag": ("Stag_tQdzbZ1Cmw.glb", {"Idle": "Idle", "Walk": "Walk", "Gallop": "Run", "Attack_Headbutt": "Attack", "Death": "Death"}, {}),
    "Wolf": ("Wolf_P1gU3Qkr9r.glb", {"Idle": "Idle", "Walk": "Walk", "Gallop": "Run", "Attack": "Attack", "Death": "Death"}, {}),
    "Bison": ("Bull_a8PIIYwF7r.glb", {"Idle": "Idle", "Walk": "Walk", "Gallop": "Run", "Attack_Headbutt": "Attack", "Death": "Death"},
              {"Main": (0.075, 0.042, 0.024), "Main_Light": (0.15, 0.095, 0.055), "Muzzle": (0.03, 0.018, 0.014), "Horns": (0.55, 0.50, 0.36)}),
}


def fcurves(action):
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                yield from bag.fcurves


def set_tracks(arm, actions):
    """뼈대의 NLA 를 비우고 동작마다 줄 하나씩 — 줄 이름이 glb 안의 동작 이름이 된다."""
    ad = arm.animation_data or arm.animation_data_create()
    ad.action = None
    for t in list(ad.nla_tracks):
        ad.nla_tracks.remove(t)
    for name, act in actions.items():
        act.name = name
        tr = ad.nla_tracks.new()
        tr.name = name
        st = tr.strips.new(name, int(act.frame_range[0]), act)
        if hasattr(st, "action_slot") and st.action_slot is None and len(act.slots) > 0:
            st.action_slot = act.slots[0]
        st.name = name


def export(path):
    bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', export_animation_mode='NLA_TRACKS',
                              export_apply=True, export_yup=True, export_force_sampling=True, export_vertex_color='NONE',
                              export_optimize_animation_size=True, export_cameras=False, export_lights=False)
    print("RESULT wrote", path, os.path.getsize(path))


def convert_quaternius(name, src, keep, colors):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, src))
    arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
    chosen = {}
    for old, new in keep.items():
        act = bpy.data.actions.get(old)
        if act is None:
            raise RuntimeError(f"{name}: 동작 없음 {old}")
        chosen[new] = act
    for act in list(bpy.data.actions):
        if act not in chosen.values():
            bpy.data.actions.remove(act)
    set_tracks(arm, chosen)
    for m in bpy.data.materials:
        base = m.name.split(".")[0] if m.name.startswith("Main") else m.name
        if base in colors and m.node_tree:
            for n in m.node_tree.nodes:
                if n.type == 'BSDF_PRINCIPLED':
                    n.inputs['Base Color'].default_value = (*colors[base], 1.0)
        m.name = f"Beast_{name}_{m.name}"
    export(os.path.join(OUT, name + ".glb"))


def soften_texture(img):
    """얼룩진 털을 갈색 한 가지로 덮는다(크게 뭉갠 명암만 조금 남김) — 엄니·코·눈처럼 밝은 곳은 뭉갠 원본 그대로."""
    w, h = img.size
    px = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)
    k = w // 256
    small = px.reshape(256, k, 256, k, 4).mean(axis=(1, 3))[..., :3]

    def box(a, r):
        pad = np.pad(a, ((r, r), (r, r), (0, 0)), mode='edge')
        n = 2 * r + 1
        return sum(pad[y:y + 256, x:x + 256] for y in range(n) for x in range(n)) / (n * n)

    fine, wide = box(small, 1), box(small, 6)
    peak = fine.max(axis=2, keepdims=True)
    t = np.clip((peak - 0.40) / (0.55 - 0.40), 0, 1)
    bright = t * t * (3 - 2 * t)                       # 1 = 엄니·코·눈
    shade = 0.86 + 0.28 * np.clip(wide.max(axis=2, keepdims=True) / 0.16, 0, 1)
    fur = np.array([0.25, 0.18, 0.13], dtype=np.float32) * shade
    rgb = fur * (1 - bright) + fine * bright
    out = np.concatenate([np.clip(rgb, 0, 1), np.ones((256, 256, 1), dtype=np.float32)], axis=2)
    new = bpy.data.images.new("boar_soft", 256, 256, alpha=False)
    new.pixels.foreach_set(out.astype(np.float32).ravel())
    new.pack()
    return new


def key_pose(arm, action, frame, poses):
    """poses: {뼈 이름: 뼈대 공간에서 곱할 행렬} — 쉬는 자세에 곱한 모습으로 키를 넣는다 (부모 뼈는 쉬는 방향이라고 봄).
    뼈 값을 바로 적고 곧장 키를 넣는다 — 중간에 장면을 갱신하면 동작이 다시 계산돼 방금 잡은 자세가 지워진다."""
    arm.animation_data.action = action
    for bone, mat in poses.items():
        pb = arm.pose.bones[bone]
        rest = arm.data.bones[bone].matrix_local
        pb.rotation_mode = 'QUATERNION'
        pb.matrix_basis = rest.inverted() @ mat @ rest
        pb.keyframe_insert('location', frame=frame)
        pb.keyframe_insert('rotation_quaternion', frame=frame)


def about(point, axis, deg):
    return Matrix.Translation(point) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-Vector(point))


def convert_boar():
    bpy.ops.wm.open_mainfile(filepath=BOAR_BLEND, use_scripts=False)
    sc = bpy.context.scene
    arm = bpy.data.objects['boar_armature']
    mesh = bpy.data.objects['boar_mesh.000']
    for o in list(sc.objects):
        if o not in (arm, mesh):
            bpy.data.objects.remove(o)

    # 재질: 뭉갠 텍스처 하나
    tex = soften_texture(bpy.data.images['boar'])
    mat = bpy.data.materials.new("Beast_Boar")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = 1.0
    bsdf.inputs['Metallic'].default_value = 0.0
    node = nt.nodes.new('ShaderNodeTexImage')
    node.image = tex
    nt.links.new(node.outputs['Color'], bsdf.inputs['Base Color'])
    mesh.data.materials.clear()
    mesh.data.materials.append(mat)
    for p in mesh.data.polygons:
        p.use_smooth = True
    for uv in [u for u in mesh.data.uv_layers if not u.active_render]:
        mesh.data.uv_layers.remove(uv)

    # 뼈대 공간의 바닥·몸 가운데 (쉬는 자세 꼭짓점으로 잼)
    inv = arm.matrix_world.inverted()
    vs = [inv @ (mesh.matrix_world @ v.co) for v in mesh.data.vertices]
    ground = min(v.z for v in vs)
    half_w = max(abs(v.x) for v in vs)
    mid_y = (min(v.y for v in vs) + max(v.y for v in vs)) / 2
    head = arm.data.bones['head'].head_local

    walk, attack = bpy.data.actions['walk'], bpy.data.actions['attack']
    run = walk.copy()
    for fc in fcurves(run):
        for kp in fc.keyframe_points:
            kp.co.x *= 0.4
            kp.handle_left.x *= 0.4
            kp.handle_right.x *= 0.4
        fc.update()

    for pb in arm.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.rotation_euler = (0, 0, 0)

    # Idle: 2초 숨쉬기 (몸이 살짝 내려갔다 오고 머리를 조금 끄덕임)
    idle = bpy.data.actions.new("Idle")
    for f, dz, nod in [(0, 0.0, 0.0), (24, -0.035, 3.0), (48, 0.0, 0.0)]:
        key_pose(arm, idle, f, {"Hips": Matrix.Translation((0, 0, dz)), "head": about(head, 'X', nod)})

    # Death: 뒤로 움찔 → 옆으로 쓰러져 눕는다 (ROOT 가 다리 IK 목표까지 다 끌고 감)
    for pb in arm.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
    death = bpy.data.actions.new("Death")
    pivot = Vector((0, mid_y, ground))
    for f, roll in [(0, 0), (4, -7), (9, 35), (14, 84), (17, 93), (20, 90)]:
        lift = Matrix.Translation((0, 0, half_w * 0.8 * abs(math.sin(math.radians(roll)))))
        key_pose(arm, death, f, {"ROOT": lift @ about(pivot, 'Y', roll)})

    # 다른 짐승과 같은 쪽(-Y, glb 로는 +Z)을 보게
    arm.rotation_euler = (0, 0, math.pi)
    for pb in arm.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
    for act in list(bpy.data.actions):
        if act not in (walk, attack, run, idle, death):
            bpy.data.actions.remove(act)
    set_tracks(arm, {"Idle": idle, "Walk": walk, "Run": run, "Attack": attack, "Death": death})
    export(os.path.join(OUT, "Boar.glb"))


os.makedirs(OUT, exist_ok=True)
for name, (src, keep, colors) in QUATERNIUS.items():
    convert_quaternius(name, src, keep, colors)
convert_boar()
