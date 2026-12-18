"""
forge — AI용 장비 모델링 도구 (Blender 4.5 헤드리스 엔진 위의 레시피 실행기)

사람이 Blender 화면을 만지는 대신, 에이전트가 '뜻이 담긴 명령'을 JSON 레시피로 쓰고
숫자(간격·뚫림·삼각형·규칙 위반)와 고정 시점 렌더로 결과를 돌려받는다. 같은 레시피 = 같은 결과.

실행:
  blender.exe -b --python forge.py -- recipe.json            # 레시피 실행
  blender.exe -b --python forge.py -- --landmarks body.glb    # 몸 기준점만 출력

좌표: Blender 월드(위 = +Z, 캐릭터 앞 = -Y, 캐릭터 왼쪽 = +X), 단위 m. 레시피 안의 높이·위치는
숫자(m) 또는 "기준점±cm" 문자열(예: "head_center+2", "neck-1")로 쓴다. 기준점 목록은 --landmarks 로 본다.
자세한 사용법은 README.md.
"""
import bpy, bmesh, json, math, os, sys, time
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

PASS_ANIMS = ['Idle', 'Walking_A', 'Running_A', 'Running_B', '1H_Melee_Attack_Chop',
              '1H_Melee_Attack_Slice_Horizontal', '1H_Melee_Attack_Stab', '1H_Ranged_Shoot',
              'PickUp', 'Hit_A', 'Death_A', 'Jump_Idle']
RAY_DIR = Vector((1.0, 0.0013, 0.0007)).normalized()
WEAPON_SKIP = {'hand.r', 'wrist.r', 'handslot.r'}
SHIELD_SKIP = {'hand.l', 'wrist.l', 'handslot.l'}
BLOCK_ANIMS = ['Block', 'Blocking', 'Block_Hit']
# KayKit Barbarian_Round_Shield가 handslot.l 뼈에 붙는 상대 행렬(Barbarian.glb에서 잼, 12-17).
# 방패 파일 규칙 = 이 방패와 같은 축: 원판은 XZ 평면, 앞면(바깥)은 -Y, 원점은 원판 중심(손잡이는 +Y 뒤쪽).
SHIELD_LOCAL = ((1.0, 0.0, 0.0, 0.0), (0.0, 0.0, 1.0, 0.01701), (0.0, -1.0, 0.0, 0.15589), (0.0, 0.0, 0.0, 1.0))
CM = 0.01   # 리그 단위로 본 '게임 1cm'. run()에서 game_height_m / 몸 키로 다시 잡는다


def log(*a):
    print('[forge]', *a, flush=True)


# ---------------------------------------------------------------- body
class Body:
    def __init__(self, path):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.gltf(filepath=path)
        self.arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
        meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
        self.bodies = [o for o in meshes if any(m.type == 'ARMATURE' for m in o.modifiers)]
        self.body = self.bodies[0]
        self.axe = next((o for o in meshes if o.name.startswith('1H_Axe')), None)
        ad = self.arm.animation_data or self.arm.animation_data_create()
        for t in list(ad.nla_tracks):
            ad.nla_tracks.remove(t)
        self.actions = {}
        for a in bpy.data.actions:
            key = a.name.split('|')[-1]
            self.actions.setdefault(key, a)
        self.dom = []
        self.vmesh = []
        for bo in self.bodies:
            vgn = [g.name for g in bo.vertex_groups]
            for v in bo.data.vertices:
                best, bw = None, -1
                for g in v.groups:
                    if g.weight > bw:
                        bw, best = g.weight, vgn[g.group]
                self.dom.append(best)
                self.vmesh.append(bo.name)
        self.dom = np.array(self.dom, dtype=object)
        self.vmesh = np.array(self.vmesh, dtype=object)
        # 기준 자세 = 'T-Pose' 동작의 첫 프레임. 이 리그는 바인드 자세(아마추어 rest)에서 메시가
        # 2.2m로 커 있고 동작이 1.65m로 맞추므로, rest 대신 실제 동작 자세를 기준으로 삼는다.
        self.ref_action = next((n for n in ('T-Pose', 'Unarmed_Pose', 'Idle') if n in self.actions), None)
        self.arm.data.pose_position = 'POSE'
        self.set_rest(True)
        self.ref_mats = {pb.name: (self.arm.matrix_world @ pb.matrix).copy() for pb in self.arm.pose.bones}
        self.rest = self.world_verts()
        self.landmarks = self._landmarks()

    # pose control
    def set_rest(self, rest):
        if rest:
            if self.ref_action:
                self.set_anim(self.ref_action, self.frames(self.ref_action)[0])
            else:
                self.arm.data.pose_position = 'REST'
        bpy.context.view_layer.update()

    def set_anim(self, name, frame):
        a = self.find_action(name)
        ad = self.arm.animation_data
        ad.action = a
        try:
            if getattr(a, 'slots', None) and len(a.slots):
                ad.action_slot = a.slots[0]
        except Exception:
            pass
        bpy.context.scene.frame_set(int(frame))

    def find_action(self, name):
        if name in self.actions:
            return self.actions[name]
        for k, a in self.actions.items():
            if k.startswith(name):
                return a
        raise KeyError('동작 없음: ' + name)

    def frames(self, name):
        a = self.find_action(name)
        return int(a.frame_range[0]), int(a.frame_range[1])

    def world_verts(self):
        dg = bpy.context.evaluated_depsgraph_get()
        parts = []
        for bo in self.bodies:
            ev = bo.evaluated_get(dg)
            me = ev.to_mesh()
            n = len(me.vertices)
            co = np.empty(n * 3, dtype=np.float64)
            me.vertices.foreach_get('co', co)
            ev.to_mesh_clear()
            co = co.reshape(-1, 3)
            M = np.array(bo.matrix_world)
            parts.append(co @ M[:3, :3].T + M[:3, 3])
        return np.concatenate(parts, axis=0) if len(parts) > 1 else parts[0]

    def bone_rest(self, bone):
        return self.ref_mats[bone]

    def bone_pose(self, bone):
        return self.arm.matrix_world @ self.arm.pose.bones[bone].matrix

    def body_bvh(self, bones=None):
        """기준 자세 몸 표면 BVH. bones를 주면 그 뼈가 주인인 정점으로만 된 면만."""
        key = tuple(sorted(bones)) if bones else None
        if not hasattr(self, '_bvh'): self._bvh = {}
        if key in self._bvh: return self._bvh[key]
        polys = []
        off = 0
        for bo in self.bodies:
            for p in bo.data.polygons:
                polys.append([vi + off for vi in p.vertices])
            off += len(bo.data.vertices)
        if bones:
            ok = np.isin(self.dom, list(bones))
            polys = [p for p in polys if ok[p].any()]
        t = BVHTree.FromPolygons([Vector(v) for v in self.rest], polys)
        self._bvh[key] = t
        return t

    def verts_of(self, bones, skip_meshes=None):
        mask = np.isin(self.dom, list(bones))
        if skip_meshes:
            mask &= ~np.isin(self.vmesh, list(skip_meshes))
        return self.rest[mask]

    def _landmarks(self):
        L = {}
        def bz(b): return self.bone_rest(b).translation
        head = self.verts_of(['head'])
        chest = self.verts_of(['chest'])
        spine = self.verts_of(['spine'])
        hips = self.verts_of(['hips'])
        uarm = self.verts_of(['upperarm.l'])
        uleg = self.verts_of(['upperleg.l', 'upperleg.r'])
        L['head_top'] = float(head[:, 2].max())
        L['head_bottom'] = float(head[:, 2].min())
        L['head_center'] = float((L['head_top'] + L['head_bottom']) / 2)
        L['head_front'] = float(head[:, 1].min())           # 얼굴 앞(가장 -Y)
        L['head_back'] = float(head[:, 1].max())
        L['head_half_width'] = float(head[:, 0].max())
        L['neck'] = float(bz('head').z)
        L['chest_top'] = float(chest[:, 2].max())
        L['shoulder'] = float(bz('upperarm.l').z)
        L['shoulder_x'] = float(bz('upperarm.l').x)
        L['arm_half_thick'] = float((uarm[:, 2].max() - uarm[:, 2].min()) / 2) if len(uarm) else 0.06
        L['spine'] = float(bz('spine').z)
        L['chest_bone'] = float(bz('chest').z)
        L['hips'] = float(bz('hips').z)
        L['torso_front'] = float(np.concatenate([chest, spine])[:, 1].min())
        L['torso_back'] = float(np.concatenate([chest, spine])[:, 1].max())
        L['torso_half_width'] = float(np.concatenate([chest, spine])[:, 0].max())
        L['crotch'] = float(uleg[:, 2].max()) if len(uleg) else L['hips'] - 0.1
        L['hips_bottom'] = float(hips[:, 2].min())
        L['height'] = float(self.rest[:, 2].max())
        return {k: round(v, 4) for k, v in L.items()}


def val(x, L):
    """숫자(m) 또는 '기준점±cm'."""
    if isinstance(x, (int, float)):
        return float(x)
    s = str(x).replace(' ', '')
    neg = s.startswith('-')          # "-shoulder_x-14" = -(shoulder_x) - 14cm
    if neg:
        s = s[1:]
    for op in ('+', '-'):
        i = s.rfind(op)
        if i > 0:
            return (-1 if neg else 1) * L[s[:i]] + (1 if op == '+' else -1) * float(s[i + 1:]) * CM
    return (-1 if neg else 1) * L[s]


# ---------------------------------------------------------------- mesh helpers
def bm_from_points(pts):
    bm = bmesh.new()
    for p in pts:
        bm.verts.new(p)
    res = bmesh.ops.convex_hull(bm, input=bm.verts)
    junk = {g for g in res['geom_interior'] + res['geom_unused'] if isinstance(g, bmesh.types.BMVert)}
    bmesh.ops.delete(bm, geom=list(junk), context='VERTS')
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def obj_from_bm(name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def apply_mods(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = ob.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev)
    ob.modifiers.clear()
    old = ob.data
    ob.data = me
    bpy.data.meshes.remove(old)


def edit_bm(ob, fn):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    fn(bm)
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()


def tri_count(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


# ---------------------------------------------------------------- ops (part 만들기)
def op_hull(part, a, B, L):
    bones = a['bones']
    pts = B.verts_of(bones, skip_meshes=a.get('skip_meshes'))
    if 'z_min' in a: pts = pts[pts[:, 2] >= val(a['z_min'], L)]
    if 'z_max' in a: pts = pts[pts[:, 2] <= val(a['z_max'], L)]
    if 'x_min' in a: pts = pts[pts[:, 0] >= val(a['x_min'], L)]
    if 'x_max' in a: pts = pts[pts[:, 0] <= val(a['x_max'], L)]
    if len(pts) < 8:
        raise ValueError(f'hull: 고른 몸 정점이 {len(pts)}개뿐 — bones/범위를 넓혀라')
    if 'mirror_x' in a and a['mirror_x']:
        m = pts.copy(); m[:, 0] *= -1; pts = np.concatenate([pts, m])
    ob = obj_from_bm(part['name'], bm_from_points([Vector(p) for p in pts]))
    return ob


def op_box(part, a, B, L):
    c = Vector([val(v, L) for v in a['center']])
    s = Vector(a['size_cm']) * CM
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * s.x, v.co.y * s.y, v.co.z * s.z)) + c
    return obj_from_bm(part['name'], bm)


def op_import(part, a, B, L):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=a['path'])
    new = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
    for o in bpy.data.objects:
        if o not in before and o.type != 'MESH':
            bpy.data.objects.remove(o)
    bm = bmesh.new()
    for o in new:
        tmp = bmesh.new(); tmp.from_mesh(o.data); tmp.transform(o.matrix_world)
        me = bpy.data.meshes.new('t'); tmp.to_mesh(me); tmp.free(); bm.from_mesh(me); bpy.data.meshes.remove(me)
    mats = [m for o in new for m in o.data.materials if m]
    for o in new:
        bpy.data.objects.remove(o)
    if a.get('origin_at_bone'):
        # 파일 좌표가 '붙을 뼈 = 원점' 기준(완성된 방어구 GLB)이면 기준 자세 뼈 위치로 옮겨 놓는다
        bm.transform(Matrix.Translation(B.bone_rest(part['bone']).translation))
    ob = obj_from_bm(part['name'], bm)
    for m in mats[:1]:
        ob.data.materials.append(m)
    if a.get('drop_floaters', True):
        def f(bm):
            # glTF는 UV 경계에서 정점을 나눠 두므로 먼저 붙인다(UV는 면 모서리별이라 유지됨)
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
            # 가장 큰 덩어리 기준 면적 비율 이하 조각 삭제
            bm.faces.ensure_lookup_table()
            seen, islands = set(), []
            for fa in bm.faces:
                if fa.index in seen: continue
                stack, isl = [fa], []
                seen.add(fa.index)
                while stack:
                    x = stack.pop(); isl.append(x)
                    for e in x.edges:
                        for y in e.link_faces:
                            if y.index not in seen:
                                seen.add(y.index); stack.append(y)
                islands.append(isl)
            area = [sum(x.calc_area() for x in i) for i in islands]
            big = max(area)
            kill = [fa for i, ar in zip(islands, area) if ar < big * a.get('floater_ratio', 0.02) for fa in i]
            bmesh.ops.delete(bm, geom=kill, context='FACES')
            log(f'  import: 조각 {sum(1 for ar in area if ar < big * a.get("floater_ratio", 0.02))}개 제거')
        edit_bm(ob, f)
    return ob


def op_remesh(ob, a, B, L):
    m = ob.modifiers.new('remesh', 'REMESH')
    m.mode = 'VOXEL'
    m.voxel_size = a.get('cm', 1.0) * CM
    apply_mods(ob)


def op_smooth(ob, a, B, L):
    def f(bm):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=a.get('factor', 0.5),
                              use_axis_x=True, use_axis_y=True, use_axis_z=True)
    for _ in range(a.get('iter', 5)):
        edit_bm(ob, f)


def op_inflate(ob, a, B, L):
    d = a['cm'] * CM
    def f(bm):
        bm.normal_update()
        for v in bm.verts:
            v.co += v.normal * d
    edit_bm(ob, f)


def op_scale(ob, a, B, L):
    s = a.get('xyz', [a.get('k', 1.0)] * 3)
    def f(bm):
        c = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
        for v in bm.verts:
            v.co = c + Vector(((v.co - c).x * s[0], (v.co - c).y * s[1], (v.co - c).z * s[2]))
    edit_bm(ob, f)


AX = {'above': ((0, 0, 1), 2), 'below': ((0, 0, -1), 2), 'front': ((0, -1, 0), 1),
      'back': ((0, 1, 0), 1), 'left': ((1, 0, 0), 0), 'right': ((-1, 0, 0), 0)}


def op_cut(ob, a, B, L):
    """keep: above|below|front|back|left|right 쪽만 남김. at: 그 축의 값.
    keep_zone(선택): {x_abs_cm: float, y_max: val} — 이 영역 정점/면은 자르지 않고 보존(예: 투구 코 보호대)."""
    no, axis = AX[a['keep']]
    co = [0.0, 0.0, 0.0]
    co[axis] = val(a['at'], L)
    kz = a.get('keep_zone')
    def f(bm):
        if kz:
            x_abs = kz.get('x_abs_cm', 0.0) * CM
            y_max = val(kz['y_max'], L) if 'y_max' in kz else 1e9
            def protected(v):
                return abs(v.co.x) <= x_abs and v.co.y <= y_max
            geom = [v for v in bm.verts if not protected(v)]
            geom += [e for e in bm.edges if not all(protected(v) for v in e.verts)]
            geom += [fa for fa in bm.faces if not all(protected(v) for v in fa.verts)]
        else:
            geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no, clear_inner=True)
    edit_bm(ob, f)


def op_cutout(ob, a, B, L):
    """상자 안에 중심이 든 면을 지운다(얼굴 창, 겨드랑이 홈 등). center: [x,y,z], size_cm: [x,y,z]."""
    c = Vector([val(v, L) for v in a['center']])
    h = Vector(a['size_cm']) * CM / 2
    def f(bm):
        kill = [fa for fa in bm.faces if all(abs((fa.calc_center_median() - c)[i]) <= h[i] for i in range(3))]
        bmesh.ops.delete(bm, geom=kill, context='FACES')
    edit_bm(ob, f)


def op_mirror_copy(ob, a, B, L):
    def f(bm):
        res = bmesh.ops.duplicate(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:])
        vs = [g for g in res['geom'] if isinstance(g, bmesh.types.BMVert)]
        for v in vs: v.co.x *= -1
        bmesh.ops.reverse_faces(bm, faces=[g for g in res['geom'] if isinstance(g, bmesh.types.BMFace)])
    edit_bm(ob, f)


def op_decimate(ob, a, B, L):
    t = tri_count(ob)
    target = a['tris']
    if t > target:
        m = ob.modifiers.new('dec', 'DECIMATE')
        m.ratio = target / t
        apply_mods(ob)


def op_solidify(ob, a, B, L):
    m = ob.modifiers.new('solid', 'SOLIDIFY')
    m.thickness = a['cm'] * CM
    m.offset = 1.0            # 법선 바깥쪽으로 두께 → 안쪽 면 = 몸과 간격 그대로
    m.use_rim = True
    m.use_even_offset = False   # True면 뾰족한 모서리에서 가시가 튀어나옴
    m.use_quality_normals = True
    apply_mods(ob)


def op_scale_to(ob, a, B, L):
    """무기: axis 방향 길이를 length_m 로."""
    i = 'xyz'.index(a.get('axis', 'z'))
    co = np.array([v.co[:] for v in ob.data.vertices])
    want = a['length_cm'] * CM if 'length_cm' in a else a['length_m']   # length_cm = 게임 cm (권장)
    k = want / (co[:, i].max() - co[:, i].min())
    ob.data.transform(Matrix.Scale(k, 4))


def op_rotate(ob, a, B, L):
    r = [math.radians(d) for d in a.get('deg', [0, 0, 0])]
    from mathutils import Euler
    ob.data.transform(Euler(r).to_matrix().to_4x4())


def op_origin_frac(ob, a, B, L):
    """무기: 경계상자의 비율 위치(0~1)를 원점으로 (예: 쥐는 자리 [0.5,0.5,0.22])."""
    co = np.array([v.co[:] for v in ob.data.vertices])
    lo, hi = co.min(0), co.max(0)
    p = lo + (hi - lo) * np.array(a['frac'])
    ob.data.transform(Matrix.Translation(Vector(-p)))


def op_move(ob, a, B, L):
    """메쉬를 게임 cm만큼 이동. cm: [x,y,z]"""
    d = Vector(a['cm']) * CM
    ob.data.transform(Matrix.Translation(d))


def op_fit_around(ob, a, B, L):
    """들여온 메쉬(TRELLIS 투구 등)를 고른 몸 부위의 경계상자 + 간격에 맞춰 놓는다.
    bones, z_min/z_max(선택), gap_cm(기본 2), uniform(기본 true: 비율 유지, 가장 큰 배율 사용),
    anchor: center | bottom | top (기본 center) — 어느 면을 맞출지."""
    pts = B.verts_of(a['bones'], skip_meshes=a.get('skip_meshes'))
    if 'z_min' in a: pts = pts[pts[:, 2] >= val(a['z_min'], L)]
    if 'z_max' in a: pts = pts[pts[:, 2] <= val(a['z_max'], L)]
    g = a.get('gap_cm', 2.0) * CM
    tlo, thi = pts.min(0) - g, pts.max(0) + g
    co = np.array([v.co[:] for v in ob.data.vertices])
    lo, hi = co.min(0), co.max(0)
    k = (thi - tlo) / np.maximum(hi - lo, 1e-9)
    if a.get('uniform', True):
        k = np.full(3, k.max())
    ob.data.transform(Matrix.Diagonal(Vector(list(k) + [1.0])))
    co = co * k
    lo, hi = co.min(0), co.max(0)
    t = (tlo + thi) / 2 - (lo + hi) / 2
    anc = a.get('anchor', 'center')
    if anc == 'bottom': t[2] = tlo[2] - lo[2]
    if anc == 'top': t[2] = thi[2] - hi[2]
    ob.data.transform(Matrix.Translation(Vector(t)))
    log(f'  fit_around: 배율 {np.round(k, 3).tolist()}')


def op_push_out(ob, a, B, L):
    """몸(고른 뼈 부분)에 gap_cm보다 가깝거나 몸 안에 있는 파츠 정점을 몸 표면 + gap 위치로 밀어낸다.
    bones, gap_cm(기본 2), iter(밀기·다듬기 반복, 기본 3), smooth(다듬기 세기, 기본 0.3),
    against: hull(기본, 고른 부위의 볼록 껍질 기준) | surface(몸 표면 그대로, 오목한 곳까지 따라감)."""
    g = a.get('gap_cm', 2.0) * CM
    if a.get('against', 'hull') == 'hull':
        # 고른 부위 정점의 볼록 껍질(삐죽 머리·손가락 사이까지 덮음, 법선 방향이 확실함)
        bm0 = bm_from_points([Vector(p) for p in B.verts_of(a.get('bones') or [ob.get('forge_bone')], skip_meshes=a.get('skip_meshes'))])
        bvh = BVHTree.FromBMesh(bm0); bm0.free()
    else:
        bvh = B.body_bvh(a.get('bones'))
    moved_total = 0
    for it in range(a.get('iter', 3)):
        moved = []
        def f(bm):
            for v in bm.verts:
                loc, n, _, d = bvh.find_nearest(v.co)
                if loc is None: continue
                s_ = (v.co - loc).dot(n)
                if s_ < g:
                    v.co = loc + n * g
                    moved.append(v.index)
            if a.get('smooth', 0.3) > 0 and it < a.get('iter', 3) - 1:
                bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=a.get('smooth', 0.3),
                                      use_axis_x=True, use_axis_y=True, use_axis_z=True)
        edit_bm(ob, f)
        moved_total = len(moved)
    log(f'  push_out: 마지막 회차에 밀린 정점 {moved_total}개')


OPS = {k[3:]: v for k, v in globals().items() if k.startswith('op_')}
BUILDERS = {'hull', 'box', 'import'}


# ---------------------------------------------------------------- color / finish
def finish(ob, part):
    for p in ob.data.polygons:
        p.use_smooth = True
    me = ob.data
    if not me.uv_layers:
        uv = me.uv_layers.new(name='UVMap')
        for l in uv.data:
            l.uv = (0.5, 0.5)
    if 'color' in part or not me.materials:
        hexs = part.get('color', '#8a6a4a').lstrip('#')
        rgb = [int(hexs[i:i + 2], 16) / 255 for i in (0, 2, 4)]
        lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in rgb]
        img = bpy.data.images.new(part['name'] + '_tex', 512, 512)
        img.pixels.foreach_set(np.tile(np.array(rgb + [1.0], dtype=np.float32), 512 * 512))
        img.pack()
        mat = bpy.data.materials.new(part['name'] + '_mat')
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes['Principled BSDF']
        tex = mat.node_tree.nodes.new('ShaderNodeTexImage')
        tex.image = img
        mat.node_tree.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
        bsdf.inputs['Roughness'].default_value = 0.9
        bsdf.inputs['Metallic'].default_value = 0.0
        me.materials.clear()
        me.materials.append(mat)


# ---------------------------------------------------------------- placement / rigid follow / skinned follow
class Placed:
    is_skinned = False

    def __init__(self, ob, bone, B, rest_world=None):
        self.ob, self.bone, self.B = ob, bone, B
        B.set_rest(True)
        if rest_world is None:
            # 원점 = 붙을 뼈 위치, 회전 없음 (지시서 4-1)
            p = B.bone_rest(bone).translation.copy()
            ob.data.transform(Matrix.Translation(-p))
            rest_world = Matrix.Translation(p)
        ob.matrix_world = rest_world
        self.rest_world = rest_world.copy()
        self.inv_bone_rest = B.bone_rest(bone).inverted()
        bm = bmesh.new(); bm.from_mesh(ob.data)
        self.bvh = BVHTree.FromBMesh(bm)
        co = np.array([v.co[:] for v in ob.data.vertices])
        self.lo, self.hi = co.min(0) - 1e-4, co.max(0) + 1e-4
        bm.free()

    def matrix_at_pose(self):
        return self.B.bone_pose(self.bone) @ self.inv_bone_rest @ self.rest_world

    def inside_count(self, world, M, skip_mask=None):
        Mi = np.array(M.inverted())
        loc = world @ Mi[:3, :3].T + Mi[:3, 3]
        cand = np.all((loc >= self.lo) & (loc <= self.hi), axis=1)
        if skip_mask is not None:
            cand &= ~skip_mask
        idx = np.nonzero(cand)[0]
        hits = []
        for i in idx:
            o = Vector(loc[i]); n = 0; guard = 0
            while guard < 64:
                h = self.bvh.ray_cast(o, RAY_DIR)
                if h[0] is None: break
                n += 1; o = h[0] + RAY_DIR * 1e-5; guard += 1
            if n % 2 == 1:
                hits.append(i)
        return hits

    def gaps(self, world):
        Mi = np.array(self.rest_world.inverted())
        loc = world @ Mi[:3, :3].T + Mi[:3, 3]
        near = np.all((loc >= self.lo - 0.06) & (loc <= self.hi + 0.06), axis=1)
        d = []
        for p in loc[near]:
            r = self.bvh.find_nearest(Vector(p), 0.06)
            if r[0] is not None:
                d.append(r[3])
        return np.array(d)


def apply_skin_to_armature(ob, B, part):
    """Bind equipment mesh to B.arm (41-bone armature) via either rigid skin_bone or skin_from_body Data Transfer."""
    prev_pose_pos = B.arm.data.pose_position
    B.arm.data.pose_position = 'REST'
    bpy.context.view_layer.update()

    # Keep mesh in world rest coords matching B.arm (Identity)
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    ob.vertex_groups.clear()

    skin_bone = part.get('skin_bone')
    sfb = part.get('skin_from_body')

    if skin_bone:
        vg = ob.vertex_groups.new(name=skin_bone)
        vg.add(list(range(len(ob.data.vertices))), 1.0, 'REPLACE')
    else:
        cfg = sfb if isinstance(sfb, dict) else {}
        src_name = cfg.get('source', 'Body')
        src_ob = bpy.data.objects.get(src_name) or B.body
        dt = ob.modifiers.new('SkinTransfer', 'DATA_TRANSFER')
        dt.object = src_ob
        dt.use_vert_data = True
        dt.data_types_verts = {'VGROUP_WEIGHTS'}
        dt.vert_mapping = cfg.get('mapping', 'POLYINTERP_NEAREST')
        bpy.ops.object.select_all(action='DESELECT')
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.datalayout_transfer(modifier=dt.name)
        bpy.ops.object.modifier_apply(modifier=dt.name)

        only_bones = set(cfg['only_bones']) if cfg.get('only_bones') else None
        excl_bones = set(cfg['exclude_bones']) if cfg.get('exclude_bones') else set()
        fallback = cfg.get('fallback_bone') or part.get('bone') or (next(iter(only_bones)) if only_bones else 'chest')
        if fallback not in ob.vertex_groups:
            ob.vertex_groups.new(name=fallback)
        vgn = [g.name for g in ob.vertex_groups]
        fb_idx = ob.vertex_groups[fallback].index

        # Filter, limit to top-4 influences, and normalize every vertex
        n_verts = len(ob.data.vertices)
        per_g = {g.name: [] for g in ob.vertex_groups}
        for v in ob.data.vertices:
            pairs = []
            for g in v.groups:
                gn = vgn[g.group]
                if only_bones is not None and gn not in only_bones:
                    continue
                if gn in excl_bones:
                    continue
                if g.weight > 1e-5:
                    pairs.append((gn, float(g.weight)))
            if not pairs:
                pairs = [(fallback, 1.0)]
            else:
                pairs.sort(key=lambda t: -t[1])
                pairs = pairs[:4]
                s = sum(w for _, w in pairs)
                pairs = [(gn, w / s) for gn, w in pairs]
            for gn, w in pairs:
                per_g[gn].append((v.index, w))

        # Rewrite clean normalized weights
        ob.vertex_groups.clear()
        for gn, items in per_g.items():
            if not items:
                continue
            vg = ob.vertex_groups.new(name=gn)
            for vi, w in items:
                vg.add([vi], w, 'REPLACE')

    # Parent to B.arm and attach Armature modifier
    ob.parent = B.arm
    ob.matrix_parent_inverse = Matrix.Identity(4)
    ob.matrix_world = Matrix.Identity(4)
    for m in list(ob.modifiers):
        if m.type == 'ARMATURE':
            ob.modifiers.remove(m)
    am = ob.modifiers.new('Armature', 'ARMATURE')
    am.object = B.arm

    B.arm.data.pose_position = prev_pose_pos
    bpy.context.view_layer.update()
    used = sorted({g.name for g in ob.vertex_groups})
    log(f'  skin({ob.name}): bones={used}')
    return used


class SkinnedPlaced:
    is_skinned = True

    def __init__(self, ob, bone, B, part):
        self.ob, self.bone, self.B = ob, bone, B
        self.skin_bones_used = apply_skin_to_armature(ob, B, part)
        B.set_rest(True)
        self.rest_world = Matrix.Identity(4)
        self.bvh, self.lo, self.hi = self._eval_bvh()

    def _eval_bvh(self):
        dg = bpy.context.evaluated_depsgraph_get()
        ev = self.ob.evaluated_get(dg)
        me = ev.to_mesh()
        bm = bmesh.new()
        bm.from_mesh(me)
        ev.to_mesh_clear()
        bmesh.ops.transform(bm, matrix=self.ob.matrix_world, verts=bm.verts)
        bvh = BVHTree.FromBMesh(bm)
        co = np.array([v.co[:] for v in bm.verts])
        lo, hi = co.min(0) - 1e-4, co.max(0) + 1e-4
        bm.free()
        return bvh, lo, hi

    def matrix_at_pose(self):
        return Matrix.Identity(4)

    def inside_count(self, world, M, skip_mask=None):
        bvh, lo, hi = self._eval_bvh()
        cand = np.all((world >= lo) & (world <= hi), axis=1)
        if skip_mask is not None:
            cand &= ~skip_mask
        idx = np.nonzero(cand)[0]
        hits = []
        for i in idx:
            o = Vector(world[i]); n = 0; guard = 0
            while guard < 64:
                h = bvh.ray_cast(o, RAY_DIR)
                if h[0] is None: break
                n += 1; o = h[0] + RAY_DIR * 1e-5; guard += 1
            if n % 2 == 1:
                hits.append(i)
        return hits

    def gaps(self, world):
        near = np.all((world >= self.lo - 0.06) & (world <= self.hi + 0.06), axis=1)
        d = []
        for p in world[near]:
            r = self.bvh.find_nearest(Vector(p), 0.06)
            if r[0] is not None:
                d.append(r[3])
        return np.array(d)


# ---------------------------------------------------------------- render
def setup_render(res):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE_NEXT'
    try: sc.eevee.taa_render_samples = 16
    except Exception: pass
    sc.render.resolution_x = sc.render.resolution_y = res
    sc.render.film_transparent = False
    w = bpy.data.worlds.new('w'); w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (0.62, 0.6, 0.57, 1)
    w.node_tree.nodes['Background'].inputs[1].default_value = 0.9
    sc.world = w
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 3.0
    sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(35))
    sc.collection.objects.link(sun)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    cam.data.lens = 70
    sc.collection.objects.link(cam)
    sc.camera = cam
    return cam


VIEWS = {'game50': (50, 30, 5.4), 'front': (6, 0, 5.2), 'side': (6, 90, 5.2), 'back': (6, 180, 5.2), 'back45': (45, 165, 5.4)}


def place_cam(cam, view, target):
    el, az, d = VIEWS[view]
    e, a = math.radians(el), math.radians(az)
    # 앞 = -Y. az 0 = 정면, 90 = 캐릭터 왼쪽(+X)
    pos = Vector((math.sin(a) * math.cos(e) * d, -math.cos(a) * math.cos(e) * d, math.sin(e) * d)) + target
    cam.location = pos
    cam.rotation_euler = (target - pos).to_track_quat('-Z', 'Y').to_euler()


def compose(paths, cols, out):
    imgs = [bpy.data.images.load(p) for p in paths]
    w, h = imgs[0].size
    rows = (len(imgs) + cols - 1) // cols
    sheet = np.ones((rows * h, cols * w, 4), dtype=np.float32)
    for k, im in enumerate(imgs):
        a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
        r, c = k // cols, k % cols
        rr = rows - 1 - r   # Blender 이미지는 아래에서 위로
        sheet[rr * h:(rr + 1) * h, c * w:(c + 1) * w] = a
    out_img = bpy.data.images.new('sheet', cols * w, rows * h)
    out_img.pixels.foreach_set(sheet.ravel())
    out_img.filepath_raw = out
    out_img.file_format = 'PNG'
    out_img.save()
    for im in imgs:
        bpy.data.images.remove(im)


# ---------------------------------------------------------------- run
def where(B, idx, P, M):
    """뚫린 몸 정점이 어디인지: 주인 뼈별 개수, 파츠 원점(뼈) 기준 중심 위치(게임 cm, 위=+z 앞=-y 왼=+x)."""
    if not len(idx):
        return None
    idx = np.array(idx)
    bones, cnt = np.unique(B.dom[idx], return_counts=True)
    w = B.world_verts() if B.arm.data.pose_position == 'POSE' else B.rest
    Mi = np.array(M.inverted())
    loc = w[idx] @ Mi[:3, :3].T + Mi[:3, 3]
    c = loc.mean(0) / CM
    return {'bones': {str(b): int(n) for b, n in sorted(zip(bones, cnt), key=lambda t: -t[1])},
            'center_cm_from_origin': [round(float(x), 1) for x in c],
            'z_range_cm_from_origin': [round(float(loc[:, 2].min() / CM), 1), round(float(loc[:, 2].max() / CM), 1)]}


def run(recipe_path):
    t0 = time.time()
    R = json.load(open(recipe_path, encoding='utf-8'))
    out = R.get('out') or os.path.join(os.path.dirname(recipe_path), 'out')
    os.makedirs(out, exist_ok=True)
    B = Body(R['body'])
    L = B.landmarks
    global CM
    gh = R.get('game_height_m', 1.65)
    CM = 0.01 * L['height'] / gh
    log(f'몸 키 {L["height"]} (리그 단위) = 게임 {gh}m → 레시피의 cm는 게임 cm (1cm = 리그 {CM:.5f})')
    log('기준점', json.dumps(L, ensure_ascii=False))
    report = {'recipe': os.path.basename(recipe_path), 'body': R['body'], 'landmarks': L, 'game_height_m': gh, 'rig_units_per_game_cm': round(CM, 6),
              'parts': {}, 'warnings': [], 'files': {}}
    placed = {}
    skip_masks = {}
    for part in R['parts']:
        name = part['name']
        ops = part['ops']
        if ops[0]['op'] not in BUILDERS:
            raise ValueError(f'{name}: 첫 op는 {sorted(BUILDERS)} 중 하나여야 함')
        ob = OPS[ops[0]['op']](part, ops[0], B, L)
        for o in ops[1:]:
            OPS[o['op']](ob, o, B, L)
        finish(ob, part)
        bone = part['bone']
        if part.get('shield'):
            # 방패: 왼손 handslot.l, KayKit 방패와 같은 상대 위치·축
            bone = part['bone'] = 'handslot.l'
            placed[name] = Placed(ob, bone, B, B.bone_rest(bone) @ Matrix(SHIELD_LOCAL))
        elif part.get('weapon'):
            # 무기: 원래 1H_Axe 자리(handslot.r 아래)에 원점·방향을 맞춘다
            rest_world = B.axe.matrix_world.copy() if B.axe else B.bone_rest(bone)
            placed[name] = Placed(ob, bone, B, rest_world)
        elif part.get('skin_from_body') or part.get('skin_bone'):
            # 스킨된 방어구/투구: 41뼈 armature에 skin
            placed[name] = SkinnedPlaced(ob, bone, B, part)
        else:
            placed[name] = Placed(ob, bone, B)
        tris = tri_count(ob)
        B.set_rest(True)
        sk = part.get('skip_bones') or (SHIELD_SKIP if part.get('shield') else WEAPON_SKIP if part.get('weapon') else None)
        sm = np.isin(B.dom, list(sk)) if sk else np.zeros(len(B.dom), dtype=bool)
        if part.get('skip_meshes'):
            sm |= np.isin(B.vmesh, list(part['skip_meshes']))
        skip_masks[name] = sm if sm.any() else None
        hits0 = placed[name].inside_count(B.rest, placed[name].rest_world, skip_masks[name])
        g = placed[name].gaps(B.rest[~skip_masks[name]] if skip_masks[name] is not None else B.rest)
        info = {'bone': bone, 'tris': tris,
                'skinned': bool(placed[name].is_skinned),
                'size_cm': [round(float(x) / CM, 1) for x in (placed[name].hi - placed[name].lo)],
                'rest_inside': len(hits0),
                'rest_where': where(B, hits0, placed[name], placed[name].rest_world),
                'gap_cm': {'min': round(float(g.min()) / CM, 2) if len(g) else None,
                           'p10': round(float(np.percentile(g, 10)) / CM, 2) if len(g) else None,
                           'near_body_verts': int(len(g))}}
        if placed[name].is_skinned:
            info['skin_bones_used'] = placed[name].skin_bones_used
        report['parts'][name] = info
        log(f'{name}: 삼각형 {tris}, 크기 {info["size_cm"]}cm, 쉰자세 뚫림 {info["rest_inside"]}, 간격 {info["gap_cm"]}')
        budget = part.get('tris_max')
        if budget and tris > budget:
            report['warnings'].append(f'{name}: 삼각형 {tris} > 상한 {budget}')
        gmin = info['gap_cm']['min']
        if not part.get('weapon') and not part.get('shield') and gmin is not None and gmin < part.get('gap_min_cm', 1.5) and info['rest_inside'] == 0:
            report['warnings'].append(f'{name}: 몸과 가장 가까운 간격 {gmin}cm < {part.get("gap_min_cm", 1.5)}cm')

    # ---- 동작 뚫림 검사
    chk = R.get('check', {})
    anims = chk.get('anims', 'pass')
    names = PASS_ANIMS if anims == 'pass' else (sorted(B.actions) if anims == 'all' else anims)
    has_shield = any(p.get('shield') for p in R['parts'])
    if has_shield and anims == 'pass':
        names = names + [a for a in BLOCK_ANIMS if a not in names]
    names = [n for n in names if any(k.startswith(n) for k in B.actions)]
    step = int(chk.get('step', 5))
    B.set_rest(False)
    clip = {n: {} for n in placed}
    worst_where = {}
    for an in names:
        f0, f1 = B.frames(an)
        for f in range(f0, f1 + 1, step):
            B.set_anim(an, f)
            w = B.world_verts()
            for n, P in placed.items():
                M = P.matrix_at_pose()
                hits = P.inside_count(w, M, skip_masks[n])
                c = len(hits)
                cur = clip[n].get(an)
                if cur is None or c > cur[0]:
                    clip[n][an] = (c, f)
                    if c and (n not in worst_where or c > worst_where[n][0]):
                        worst_where[n] = (c, an, f, where(B, hits, P, M))
    for n in placed:
        report['parts'][n]['clip'] = {an: {'max': c, 'frame': f} for an, (c, f) in clip[n].items()}
        bad = {an: v for an, v in report['parts'][n]['clip'].items() if v['max'] > 0 and (an in PASS_ANIMS or an in BLOCK_ANIMS)}
        if n in worst_where:
            c, an, f, wh = worst_where[n]
            report['parts'][n]['worst'] = {'anim': an, 'frame': f, 'count': c, 'where': wh}
        report['parts'][n]['clip_pass_fail'] = sorted(bad, key=lambda k: -bad[k]['max'])
        if bad:
            worst = max(bad, key=lambda k: bad[k]['max'])
            report['warnings'].append(f'{n}: 통과 기준 동작 {len(bad)}개에서 뚫림 (최악 {worst} {bad[worst]["max"]}점, 프레임 {bad[worst]["frame"]})')
        log(f'{n}: 뚫림 ' + ', '.join(f'{an} {c}@{f}' for an, (c, f) in clip[n].items() if c) or f'{n}: 뚫림 0')

    # ---- 렌더
    rd = R.get('render')
    if rd is not None:
        cam = setup_render(rd.get('res', 360))
        if B.axe: B.axe.hide_render = not rd.get('show_axe', False)
        for hm in rd.get('hide_meshes', []):
            ho = bpy.data.objects.get(hm)
            if ho: ho.hide_render = True
        target = Vector((0, 0, L['height'] * 0.55))
        poses = rd.get('poses', [['Idle', 1], ['Jump_Idle', 'mid'], ['1H_Melee_Attack_Chop', 'mid']])
        views = rd.get('views', ['game50', 'front', 'side'])
        paths = []
        worst = {}
        for n in placed:
            c = report['parts'][n]['clip']
            if c:
                an = max(c, key=lambda k: c[k]['max'])
                if c[an]['max'] > 0:
                    worst[n] = (an, c[an]['frame'])
        exp = []
        for an, fr in poses:
            if an == 'worst':          # ["worst", "<파츠 이름>" 또는 "all"]
                for n in (worst if fr == 'all' else [fr]):
                    if n in worst: exp.append(list(worst[n]) + [n])
            else:
                exp.append([an, fr, None])
        poses = exp
        for an, fr, why in poses:
            if an == 'rest':
                B.set_rest(True)
            else:
                B.set_rest(False)
                f0, f1 = B.frames(an)
                fr = (f0 + f1) // 2 if fr == 'mid' else int(fr)
                # 검사에서 최악 프레임을 렌더하고 싶으면 'worst'
                B.set_anim(an, fr)
            for P in placed.values():
                if not P.is_skinned:
                    P.ob.matrix_world = P.matrix_at_pose() if an != 'rest' else P.rest_world
            for v in views:
                place_cam(cam, v, target)
                p = os.path.join(out, f'_r_{an}_{fr}_{v}.png')
                bpy.context.scene.render.filepath = p
                bpy.ops.render.render(write_still=True)
                paths.append(p)
        sheet = os.path.join(out, R.get('name', 'forge') + '_sheet.png')
        compose(paths, len(views), sheet)
        for p in paths:
            try: os.remove(p)
            except OSError: pass
        report['files']['sheet'] = sheet
        report['files']['sheet_layout'] = {'rows': [f'{a} {f}' + (f' (최악: {w})' if w else '') for a, f, w in poses], 'cols': views}
        B.set_rest(True)
        for P in placed.values():
            if not P.is_skinned:
                P.ob.matrix_world = P.rest_world

    # ---- 내보내기 (스킨 파츠가 있으면 41뼈 armature 포함 스킨 glb, 아니면 강체 파츠만)
    ex = R.get('export')
    if ex:
        any_skinned = any(P.is_skinned for P in placed.values())
        bpy.ops.object.select_all(action='DESELECT')
        part_by_name = {pt['name']: pt for pt in R['parts']}
        if any_skinned:
            B.arm.data.pose_position = 'REST'
            if B.arm.animation_data:
                B.arm.animation_data.action = None
            keep_obs = {P.ob for P in placed.values()}
            for o in list(bpy.data.objects):
                if o.type == 'MESH' and o not in keep_obs:
                    bpy.data.objects.remove(o, do_unlink=True)
            bpy.context.view_layer.update()
            B.arm.select_set(True)
            bpy.context.view_layer.objects.active = B.arm
            for n, P in placed.items():
                P.ob.select_set(True)
            p = os.path.join(out, ex)
            bpy.ops.export_scene.gltf(filepath=p, use_selection=True, export_format='GLB',
                                      export_animations=False, export_skins=True,
                                      export_def_bones=False)
            report['files']['glb'] = p
            report['export_skinned'] = True
            report['armature_bones'] = len(B.arm.data.bones)
            log(f'스킨 GLB 내보내기 완료: {p} (뼈 {len(B.arm.data.bones)}개, 메시 {sorted(o.name for o in keep_obs)})')
        else:
            for n, P in placed.items():
                pt = part_by_name.get(n, {})
                if pt.get('weapon') or pt.get('shield'):
                    P.ob.matrix_world = Matrix.Identity(4)
                P.ob.select_set(True)
            p = os.path.join(out, ex)
            bpy.ops.export_scene.gltf(filepath=p, use_selection=True, export_format='GLB',
                                      export_animations=False, export_skins=False)
            report['files']['glb'] = p
    report['seconds'] = round(time.time() - t0, 1)
    rp = os.path.join(out, R.get('name', 'forge') + '_report.json')
    json.dump(report, open(rp, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    log('경고', len(report['warnings']), '개')
    for w in report['warnings']:
        log('  !', w)
    log('보고서', rp, f'({report["seconds"]}s)')


def main():
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    if argv and argv[0] == '--landmarks':
        B = Body(argv[1])
        print(json.dumps(B.landmarks, ensure_ascii=False, indent=1))
        print('동작', len(B.actions), '개:', ', '.join(sorted(B.actions)))
        return
    run(argv[0])


main()
