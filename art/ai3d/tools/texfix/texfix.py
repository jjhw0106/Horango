"""
texfix — GLB 텍스처 보정 도구 (Blender 없이, numpy만)  2026-12-17
quality_plan 2절 2번(정면 원화 투영 굽기)·3번(그늘 빼기·팔레트 맞춤)을 구현한다.

  python texfix.py in.glb out.glb --concept front.png [--project 1.0] [--delight 1.0] [--palette 0.7] [--report r.json]

순서: project → delight → palette (주는 옵션만 실행). 메시·뼈·동작·재질은 그대로, Base Color 텍스처 그림만 바꾼다.
좌표: glTF(위 = +Y, 정면 = +Z). 원화는 정면(+Z 쪽에서 본) 그림이라고 가정한다.
"""
import argparse, io, json, struct, sys
import numpy as np
from PIL import Image

# ------------------------------------------------------------------ GLB 읽기/쓰기
CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}


def read_glb(path):
    b = open(path, 'rb').read()
    assert b[:4] == b'glTF'
    jl = struct.unpack('<I', b[12:16])[0]
    J = json.loads(b[20:20 + jl])
    o = 20 + jl
    bl = struct.unpack('<I', b[o:o + 4])[0]
    BIN = b[o + 8:o + 8 + bl]
    return J, BIN


def view_bytes(J, BIN, vi):
    v = J['bufferViews'][vi]
    s = v.get('byteOffset', 0)
    return BIN[s:s + v['byteLength']]


def accessor(J, BIN, ai):
    a = J['accessors'][ai]
    v = J['bufferViews'][a['bufferView']]
    dt = np.dtype(CT[a['componentType']])
    n, k = a['count'], NC[a['type']]
    stride = v.get('byteStride', 0) or dt.itemsize * k
    base = v.get('byteOffset', 0) + a.get('byteOffset', 0)
    raw = np.frombuffer(BIN, dtype=np.uint8, count=stride * (n - 1) + dt.itemsize * k, offset=base)
    out = np.lib.stride_tricks.as_strided(raw, shape=(n, dt.itemsize * k), strides=(stride, 1)).copy()
    arr = out.view(dt).reshape(n, k)
    if a.get('normalized') and dt.kind in 'iu':
        arr = arr.astype(np.float32) / np.iinfo(dt).max
    return arr.astype(np.float64) if dt.kind == 'f' or a.get('normalized') else arr


def node_mats(J):
    def local(n):
        if 'matrix' in n:
            return np.array(n['matrix'], dtype=float).reshape(4, 4).T
        T = np.eye(4); T[:3, 3] = n.get('translation', [0, 0, 0])
        x, y, z, w = n.get('rotation', [0, 0, 0, 1])
        R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                      [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                      [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
        M = np.eye(4); M[:3, :3] = R * np.array(n.get('scale', [1, 1, 1]))
        return T @ M
    W = {}
    def walk(i, P):
        W[i] = P @ local(J['nodes'][i])
        for c in J['nodes'][i].get('children', []):
            walk(c, W[i])
    for r in J['scenes'][J.get('scene', 0)]['nodes']:
        walk(r, np.eye(4))
    return W


def load(path):
    """메시 하나(텍스처 있는 것들)를 월드 좌표로 합쳐서 돌려준다. 스킨 메시는 바인드 자세 그대로."""
    J, BIN = read_glb(path)
    W = node_mats(J)
    Vs, Ns, UVs, Fs, mats = [], [], [], [], set()
    off = 0
    for ni, n in enumerate(J['nodes']):
        if 'mesh' not in n:
            continue
        M = np.eye(4) if 'skin' in n else W.get(ni, np.eye(4))
        for pr in J['meshes'][n['mesh']]['primitives']:
            at = pr['attributes']
            if 'TEXCOORD_0' not in at or 'material' not in pr:
                continue
            mat = J['materials'][pr['material']]
            if 'baseColorTexture' not in mat.get('pbrMetallicRoughness', {}):
                continue
            mats.add(pr['material'])
            V = accessor(J, BIN, at['POSITION'])
            N = accessor(J, BIN, at['NORMAL']) if 'NORMAL' in at else None
            UV = accessor(J, BIN, at['TEXCOORD_0'])
            F = accessor(J, BIN, pr['indices']).reshape(-1, 3) if 'indices' in pr else np.arange(len(V)).reshape(-1, 3)
            V = V @ M[:3, :3].T + M[:3, 3]
            if N is None:
                N = np.zeros_like(V)
                fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
                for k in range(3):
                    np.add.at(N, F[:, k], fn)
            else:
                N = N @ M[:3, :3].T
            N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-12
            Vs.append(V); Ns.append(N); UVs.append(UV); Fs.append(F + off); off += len(V)
    if not Vs:
        raise SystemExit('Base Color 텍스처가 있는 메시가 없음')
    if len(mats) > 1:
        print('[texfix] 경고: 텍스처 재질이 여러 개 — 첫 재질 텍스처만 고친다', file=sys.stderr)
    mat = J['materials'][sorted(mats)[0]]
    ti = mat['pbrMetallicRoughness']['baseColorTexture']['index']
    img_i = J['textures'][ti]['source']
    im = Image.open(io.BytesIO(view_bytes(J, BIN, J['images'][img_i]['bufferView']))).convert('RGBA')
    return dict(J=J, BIN=BIN, img_i=img_i, tex=np.asarray(im).astype(np.float64),
                V=np.concatenate(Vs), N=np.concatenate(Ns), UV=np.concatenate(UVs), F=np.concatenate(Fs))


def save(m, tex, path):
    J, BIN = m['J'], m['BIN']
    buf = io.BytesIO()
    Image.fromarray(np.clip(tex, 0, 255).astype(np.uint8)).save(buf, 'PNG', optimize=True)
    target = J['images'][m['img_i']]['bufferView']
    J['images'][m['img_i']]['mimeType'] = 'image/png'
    out = bytearray()
    for i, v in enumerate(J['bufferViews']):
        data = buf.getvalue() if i == target else view_bytes(J, BIN, i)
        while len(out) % 4: out += b'\0'
        v['byteOffset'] = len(out); v['byteLength'] = len(data); v['buffer'] = 0
        out += data
    while len(out) % 4: out += b'\0'
    J['buffers'] = [{'byteLength': len(out)}]
    js = json.dumps(J, separators=(',', ':')).encode()
    js += b' ' * ((4 - len(js) % 4) % 4)
    total = 12 + 8 + len(js) + 8 + len(out)
    with open(path, 'wb') as f:
        f.write(struct.pack('<4sII', b'glTF', 2, total))
        f.write(struct.pack('<I4s', len(js), b'JSON')); f.write(js)
        f.write(struct.pack('<I4s', len(out), b'BIN\0')); f.write(out)


# ------------------------------------------------------------------ 래스터화
def raster_uv(m):
    """텍스처의 각 텍셀이 어느 3D 위치·법선인지. 반환: idx(텍셀 y,x), P(위치), N(법선)."""
    H, W = m['tex'].shape[:2]
    UV, F, V, N = m['UV'], m['F'], m['V'], m['N']
    uvp = np.stack([UV[:, 0] * W - 0.5, UV[:, 1] * H - 0.5], 1)  # glTF UV: v는 아래로
    ys, xs, ps, ns = [], [], [], []
    own = np.full((H, W), -1, np.int64)
    for fi, (a, b, c) in enumerate(F):
        t = uvp[[a, b, c]]
        x0, y0 = np.floor(t.min(0)).astype(int); x1, y1 = np.ceil(t.max(0)).astype(int)
        x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, W - 1), min(y1, H - 1)
        if x1 < x0 or y1 < y0:
            continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        p = np.stack([gx.ravel(), gy.ravel()], 1).astype(float)
        d = (t[1, 1] - t[2, 1]) * (t[0, 0] - t[2, 0]) + (t[2, 0] - t[1, 0]) * (t[0, 1] - t[2, 1])
        if abs(d) < 1e-12:
            continue
        l0 = ((t[1, 1] - t[2, 1]) * (p[:, 0] - t[2, 0]) + (t[2, 0] - t[1, 0]) * (p[:, 1] - t[2, 1])) / d
        l1 = ((t[2, 1] - t[0, 1]) * (p[:, 0] - t[2, 0]) + (t[0, 0] - t[2, 0]) * (p[:, 1] - t[2, 1])) / d
        l2 = 1 - l0 - l1
        ok = (l0 >= -0.02) & (l1 >= -0.02) & (l2 >= -0.02)
        if not ok.any():
            continue
        L = np.stack([l0, l1, l2], 1)[ok]
        px = p[ok].astype(int)
        free = own[px[:, 1], px[:, 0]] < 0
        px, L = px[free], L[free]
        own[px[:, 1], px[:, 0]] = fi
        ys.append(px[:, 1]); xs.append(px[:, 0])
        ps.append(L @ V[[a, b, c]]); nn = L @ N[[a, b, c]]
        ns.append(nn / (np.linalg.norm(nn, axis=1, keepdims=True) + 1e-12))
    return np.concatenate(ys), np.concatenate(xs), np.concatenate(ps), np.concatenate(ns)


def front_depth(m, res=768):
    """정면(+Z에서 -Z로) 정사영 깊이 버퍼. 반환: depth(가까울수록 큼), 변환 정보."""
    V, F = m['V'], m['F']
    lo, hi = V.min(0), V.max(0)
    span = max(hi[0] - lo[0], hi[1] - lo[1]) * 1.02
    k = res / span
    cx, cy = (lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2
    X = (V[:, 0] - cx) * k + res / 2
    Y = res / 2 - (V[:, 1] - cy) * k
    Z = V[:, 2]
    D = np.full((res, res), -np.inf)
    for a, b, c in F:
        t = np.array([[X[a], Y[a]], [X[b], Y[b]], [X[c], Y[c]]]); z = np.array([Z[a], Z[b], Z[c]])
        x0, y0 = np.floor(t.min(0)).astype(int); x1, y1 = np.ceil(t.max(0)).astype(int)
        x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, res - 1), min(y1, res - 1)
        if x1 < x0 or y1 < y0: continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        p = np.stack([gx.ravel(), gy.ravel()], 1)
        d = (t[1, 1] - t[2, 1]) * (t[0, 0] - t[2, 0]) + (t[2, 0] - t[1, 0]) * (t[0, 1] - t[2, 1])
        if abs(d) < 1e-12: continue
        l0 = ((t[1, 1] - t[2, 1]) * (p[:, 0] - t[2, 0]) + (t[2, 0] - t[1, 0]) * (p[:, 1] - t[2, 1])) / d
        l1 = ((t[2, 1] - t[0, 1]) * (p[:, 0] - t[2, 0]) + (t[0, 0] - t[2, 0]) * (p[:, 1] - t[2, 1])) / d
        l2 = 1 - l0 - l1
        ok = (l0 >= 0) & (l1 >= 0) & (l2 >= 0)
        if not ok.any(): continue
        zz = l0[ok] * z[0] + l1[ok] * z[1] + l2[ok] * z[2]
        px = (p[ok] - 0.5).astype(int)
        cur = D[px[:, 1], px[:, 0]]
        np.maximum.at(D, (px[:, 1], px[:, 0]), zz)
    return D, dict(k=k, cx=cx, cy=cy, res=res, zspan=hi[2] - lo[2])


# ------------------------------------------------------------------ 색 공간
def srgb2lab(rgb):
    c = rgb / 255.0
    c = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    M = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]])
    xyz = c @ M.T / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 0.008856, np.cbrt(xyz), 7.787 * xyz + 16 / 116)
    return np.stack([116 * f[:, 1] - 16, 500 * (f[:, 0] - f[:, 1]), 200 * (f[:, 1] - f[:, 2])], 1)


def lab2srgb(lab):
    fy = (lab[:, 0] + 16) / 116; fx = fy + lab[:, 1] / 500; fz = fy - lab[:, 2] / 200
    f = np.stack([fx, fy, fz], 1)
    xyz = np.where(f ** 3 > 0.008856, f ** 3, (f - 16 / 116) / 7.787) * np.array([0.95047, 1.0, 1.08883])
    Mi = np.array([[3.2406, -1.5372, -0.4986], [-0.9689, 1.8758, 0.0415], [0.0557, -0.2040, 1.0570]])
    c = np.clip(xyz @ Mi.T, 0, 1)
    c = np.where(c <= 0.0031308, 12.92 * c, 1.055 * c ** (1 / 2.4) - 0.055)
    return c * 255


def kmeans(X, k, it=15, seed=0, w=None):
    rng = np.random.default_rng(seed)
    S = X[rng.choice(len(X), min(len(X), 20000), replace=False)]
    C = S[rng.choice(len(S), k, replace=False)]
    for _ in range(it):
        lab = ((S[:, None] - C[None]) ** 2).sum(-1).argmin(1)
        C = np.array([S[lab == j].mean(0) if (lab == j).any() else C[j] for j in range(k)])
    full = np.concatenate([((X[i:i + 200000, None] - C[None]) ** 2).sum(-1).argmin(1) for i in range(0, len(X), 200000)])
    return C, full


# ------------------------------------------------------------------ 원화
def concept_mask(path, tol=26):
    from collections import deque
    a = np.asarray(Image.open(path).convert('RGBA')).astype(int)
    if (a[..., 3] < 250).mean() > 0.05:
        return a[..., 3] > 128, a[..., :3].astype(float)
    rgb = a[..., :3]; h, w = rgb.shape[:2]
    bg = np.median(np.concatenate([rgb[0], rgb[-1], rgb[:, 0], rgb[:, -1]]), 0)
    near = np.abs(rgb - bg).max(-1) <= tol
    seen = np.zeros((h, w), bool); dq = deque()
    for y in range(h):
        for x in (0, w - 1):
            if near[y, x] and not seen[y, x]: seen[y, x] = True; dq.append((y, x))
    for x in range(w):
        for y in (0, h - 1):
            if near[y, x] and not seen[y, x]: seen[y, x] = True; dq.append((y, x))
    while dq:
        y, x = dq.popleft()
        for yy, xx in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
            if 0 <= yy < h and 0 <= xx < w and near[yy, xx] and not seen[yy, xx]:
                seen[yy, xx] = True; dq.append((yy, xx))
    m = ~seen
    # 가장 큰 덩어리만(반짝이 표시 등 작은 조각 제거)
    from scipy import ndimage
    lab, n = ndimage.label(m)
    if n > 1:
        sz = ndimage.sum(m, lab, range(1, n + 1)); m = lab == (1 + int(np.argmax(sz)))
        m = ndimage.binary_fill_holes(m)
    return m, rgb.astype(float)


def erode(m, r):
    from scipy import ndimage
    return ndimage.binary_erosion(m, iterations=r) if r > 0 else m


# ------------------------------------------------------------------ 1) 정면 투영
def op_project(m, tex, ras, concept, strength=1.0, facing_min=0.35, edge_px=4, report=None):
    ys, xs, P, N = ras
    D, fr = front_depth(m)
    res = fr['res']
    mm = np.isfinite(D)
    cm, crgb = concept_mask(concept)
    # 원화 마스크 → 모델 정면 마스크로 배율·이동 맞추기(바운딩박스 + IoU 미세 탐색)
    def bbox(a):
        yy, xx = np.nonzero(a); return yy.min(), yy.max(), xx.min(), xx.max()
    my0, my1, mx0, mx1 = bbox(mm); cy0, cy1, cx0, cx1 = bbox(cm)
    s0 = (my1 - my0) / max(cy1 - cy0, 1)          # 높이 기준
    best = None
    small = 192 / res
    from scipy import ndimage
    mm_s = ndimage.zoom(mm.astype(float), small, order=0) > 0.5
    for ds in np.linspace(0.92, 1.08, 9):
        s = s0 * ds
        for dx in np.linspace(-0.04, 0.04, 9):
            for dy in np.linspace(-0.03, 0.03, 7):
                # 모델 픽셀(u,v) → 원화 픽셀: c = (u - ox)/s
                ox = mx0 + (mx1 - mx0) / 2 - s * (cx0 + (cx1 - cx0) / 2) + dx * res
                oy = my1 - s * cy1 + dy * res
                gy, gx = np.nonzero(mm_s | True)
                u = (gx + 0.5) / small; v = (gy + 0.5) / small
                cxp = ((u - ox) / s).astype(int); cyp = ((v - oy) / s).astype(int)
                inside = (cxp >= 0) & (cxp < cm.shape[1]) & (cyp >= 0) & (cyp < cm.shape[0])
                cmv = np.zeros(len(u), bool); cmv[inside] = cm[cyp[inside], cxp[inside]]
                a = mm_s.ravel(); iou = (a & cmv).sum() / max((a | cmv).sum(), 1)
                if best is None or iou > best[0]:
                    best = (iou, s, ox, oy)
    iou, s, ox, oy = best
    cm_e = erode(cm, edge_px)
    # 텍셀 → 정면 픽셀
    u = (P[:, 0] - fr['cx']) * fr['k'] + res / 2
    v = res / 2 - (P[:, 1] - fr['cy']) * fr['k']
    ui = np.clip(u.astype(int), 0, res - 1); vi = np.clip(v.astype(int), 0, res - 1)
    vis = P[:, 2] >= D[vi, ui] - 0.01 * fr['zspan']
    face = np.clip((N[:, 2] - facing_min) / (1 - facing_min), 0, 1) ** 0.7
    cxp = (u - ox) / s; cyp = (v - oy) / s
    ci = np.clip(cxp.astype(int), 0, cm.shape[1] - 1); cj = np.clip(cyp.astype(int), 0, cm.shape[0] - 1)
    inc = (cxp >= 0) & (cxp < cm.shape[1]) & (cyp >= 0) & (cyp < cm.shape[0]) & cm_e[cj, ci]
    w = face * vis * inc * strength
    # 쌍선형 표본
    x0 = np.clip(np.floor(cxp).astype(int), 0, cm.shape[1] - 2); y0 = np.clip(np.floor(cyp).astype(int), 0, cm.shape[0] - 2)
    fx = np.clip(cxp - x0, 0, 1)[:, None]; fy = np.clip(cyp - y0, 0, 1)[:, None]
    col = (crgb[y0, x0] * (1 - fx) * (1 - fy) + crgb[y0, x0 + 1] * fx * (1 - fy) +
           crgb[y0 + 1, x0] * (1 - fx) * fy + crgb[y0 + 1, x0 + 1] * fx * fy)
    t = tex[ys, xs, :3]
    tex[ys, xs, :3] = t * (1 - w[:, None]) + col * w[:, None]
    if report is not None:
        report['project'] = {'align_iou': round(float(iou), 3), 'texels_changed': int((w > 0.05).sum()),
                             'texels_total': int(len(w)), 'mean_weight': round(float(w.mean()), 3)}
    return tex


# ------------------------------------------------------------------ 2) 그늘 빼기
def op_delight(m, tex, ras, strength=1.0, k=6, report=None):
    """같은 색끼리(a·b 묶음) 밝기를 '위를 향함(법선 y)'에 회귀해서, 위가 밝고 아래가 어두운 성분을 뺀다."""
    ys, xs, P, N = ras
    lab = srgb2lab(tex[ys, xs, :3])
    C, cl = kmeans(lab[:, 1:], k)
    up = N[:, 1]
    removed = []
    for j in range(k):
        sel = cl == j
        if sel.sum() < 200: continue
        x = up[sel]; y = lab[sel, 0]
        vx = x.var()
        if vx < 1e-4: continue
        b = ((x - x.mean()) * (y - y.mean())).mean() / vx
        if b <= 0: continue                     # 위가 더 어두운 건 그늘이 아니라 원래 색일 가능성 → 건드리지 않음
        lab[sel, 0] = y - strength * b * (x - x.mean())
        removed.append(round(float(b), 1))
    tex[ys, xs, :3] = lab2srgb(lab)
    if report is not None:
        report['delight'] = {'slopes_removed_L_per_up': removed}
    return tex


# ------------------------------------------------------------------ 3) 팔레트 맞춤
def op_palette(m, tex, ras, concept, strength=0.7, k=6, max_shift=25.0, report=None):
    ys, xs, P, N = ras
    cm, crgb = concept_mask(concept)
    cl_ = srgb2lab(crgb[erode(cm, 3)])
    cl_ = cl_[cl_[:, 0] > 12]                    # 원화 외곽선(아주 어두운 선) 제외
    Cc, labc = kmeans(cl_, k, seed=1)
    wc = np.bincount(labc, minlength=k) / len(labc)
    lab = srgb2lab(tex[ys, xs, :3])
    Ct, labt = kmeans(lab, k, seed=2)
    shifts = []
    for j in range(k):
        sel = labt == j
        if not sel.any(): continue
        d = np.sqrt(((Cc - Ct[j]) ** 2).sum(1))
        tgt = int(np.argmin(d))
        sh = Cc[tgt] - Ct[j]
        n = np.linalg.norm(sh)
        if n > max_shift: sh *= max_shift / n
        lab[sel] += strength * sh
        shifts.append({'from': np.round(Ct[j], 1).tolist(), 'to': np.round(Cc[tgt], 1).tolist(), 'dE': round(float(d[tgt]), 1)})
    tex[ys, xs, :3] = lab2srgb(lab)
    if report is not None:
        report['palette'] = {'cluster_shifts': shifts}
    return tex


# ------------------------------------------------------------------ 4) 외곽선 자국 제거 (--deline)
def op_deline(m, tex, ras, l_drop=15.0, radius=5, max_width=3, report=None):
    """
    주변보다 L이 낮고 폭이 좁은 어두운 선(2D 원화 외곽선에서 온 측면 세로줄 및 목/턱 밑 얇은 선 등)을
    찾아 같은 UV 섬 안의 깨끗한 이웃 색(중간값/보간)으로 채운다.
    정면을 보는 면(N.z > 0.5: 눈·눈썹·입·반바지 허리선 등 의도한 선)은 보호한다.
    """
    from scipy import ndimage
    ys, xs, P, N = ras
    H, W = tex.shape[:2]
    sc = max(1, int(round(H / 1024.0)))
    r = max(2, int(round(radius * sc)))
    mw = max(2, int(round(max_width * sc)))

    valid = np.zeros((H, W), bool)
    valid[ys, xs] = True
    nz = np.zeros((H, W), float)
    nz[ys, xs] = N[:, 2]
    ny = np.zeros((H, W), float)
    ny[ys, xs] = N[:, 1]

    lab_all = srgb2lab(tex[ys, xs, :3])
    L = np.zeros((H, W), float)
    L[ys, xs] = lab_all[:, 0]

    # UV 섬 번호 부여 (섬 밖으로 색이 번지지 않도록)
    isl_map, _ = ndimage.label(valid)

    # 유효 텍셀 밖을 가장 가까운 유효 텍셀 L로 채워 경계 왜곡 방지
    idx_v = ndimage.distance_transform_edt(~valid, return_distances=False, return_indices=True)
    L_pad = L[idx_v[0], idx_v[1]]

    # 정면을 보는 면(N.z > 0.5)은 눈·눈썹·입·반바지 허리선 보호를 위해 제외
    protect_front = nz > 0.5

    # (A) 일반 가는 선 검출 (반경 r, 폭 <= mw, L 강하 >= l_drop)
    L_close = ndimage.grey_closing(L_pad, size=2 * r + 1)
    dark_a = valid & (~protect_front) & ((L_close - L) >= l_drop)
    core_a = ndimage.binary_erosion(dark_a, iterations=max(1, (mw + 1) // 2 + 1))
    wide_a = ndimage.binary_dilation(core_a, iterations=max(1, (mw + 1) // 2 + 2))
    thin_a = dark_a & (~wide_a)

    # (B) 측면 실루엣 윤곽선 리본(|N.z| < 0.42) 및 턱/목 밑 접힘선(N.y < -0.35 & N.z < 0.45):
    #     2D 정면 원화의 외곽선이 3D 측면 둘레에 띠 형태로 투영된 경우 폭이 UV상 ~8~12px(1024 기준)에 달함
    r_rim = max(r * 2, 13 * sc)
    L_close_rim = ndimage.grey_closing(L_pad, size=2 * r_rim + 1)
    rim_zone = (np.abs(nz) < 0.42) | ((ny < -0.35) & (nz < 0.45))
    dark_b = valid & (~protect_front) & rim_zone & ((L_close_rim - L) >= max(10.0, l_drop * 0.72))
    # 반폭 13*sc 초과인 큰 어두운 영역(바지 그림자 등) 제외
    core_b = ndimage.binary_erosion(dark_b, iterations=12 * sc)
    wide_b = ndimage.binary_dilation(core_b, iterations=14 * sc)
    thin_b = dark_b & (~wide_b)

    mask = thin_a | thin_b
    # 안티앨리어싱 번짐 테두리(2*sc px)까지 깨끗이 포함 (단, 정면 보호 유지)
    if mask.any():
        mask = ndimage.binary_dilation(mask, iterations=2 * sc) & valid & (~protect_front) & (
            ((L_close_rim - L) >= max(6.0, l_drop * 0.40)) | mask
        )

    # 같은 UV 섬 안의 깨끗한(clean) 화소로 채우기 (거리변환 기반 이웃 + 섬 내 반경 중간값 정돈)
    clean = valid & (~mask)
    ty, tx = np.nonzero(mask)
    filled = 0
    if len(ty):
        rgb = tex[..., :3].copy()
        # 1차: 가장 가까운 clean 화소로 즉시 채우고, 같은 섬이 아니면 섬 내 검색
        _, (ny_i, nx_i) = ndimage.distance_transform_edt(~clean, return_distances=True, return_indices=True)
        same_isl = isl_map[ny_i[ty, tx], nx_i[ty, tx]] == isl_map[ty, tx]
        # 같은 섬인 픽셀은 nearest clean 주변 반경 내 clean 중간값으로 부드럽게 보정
        # 빠른 처리를 위해 먼저 nearest clean을 채워 둔 뒤, clean 마스크 위에서 Gaussian 평활 혼합
        pad_c = np.zeros_like(rgb)
        pad_c[clean] = rgb[clean]
        # clean 영역만 가중 평균 (정규화 합성곱: 선 바깥 깨끗한 피부/옷 색을 양쪽에서 매끄럽게 보간)
        w_clean = clean.astype(np.float64)
        sig = max(2.5, 4.5 * sc)
        # 섬 단위 경계 유출 방지를 위해 nearest-same-island와 정규화 합성곱을 결합
        num = np.stack([ndimage.gaussian_filter(pad_c[..., c], sigma=sig) for c in range(3)], axis=-1)
        den = ndimage.gaussian_filter(w_clean, sigma=sig)[..., None]
        for y, x, ok_same in zip(ty, tx, same_isl):
            if ok_same:
                if den[y, x, 0] > 0.08:
                    # 양쪽 clean 색의 매끄러운 보간(75%) + 가장 가까운 clean 색(25%)
                    rgb[y, x] = 0.75 * (num[y, x] / den[y, x, 0]) + 0.25 * tex[ny_i[y, x], nx_i[y, x], :3]
                else:
                    rgb[y, x] = tex[ny_i[y, x], nx_i[y, x], :3]
                filled += 1
            else:
                # 드물게 가장 가까운 clean이 다른 UV 섬일 경우 같은 섬 내에서 직접 중간값 검색
                isl = isl_map[y, x]
                pr = r_rim + 6 * sc
                y0, y1 = max(0, y - pr), min(H, y + pr + 1)
                x0, x1 = max(0, x - pr), min(W, x + pr + 1)
                mk = clean[y0:y1, x0:x1] & (isl_map[y0:y1, x0:x1] == isl)
                if mk.any():
                    rgb[y, x] = np.median(tex[y0:y1, x0:x1, :3][mk], axis=0)
                    filled += 1
        tex[..., :3] = rgb

    if report is not None:
        report['deline'] = {
            'scale': sc,
            'radius_px': r,
            'rim_radius_px': r_rim,
            'max_width_px': mw,
            'l_drop': l_drop,
            'texels_detected': int(len(ty)),
            'texels_filled': int(filled),
        }
    return tex


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('inp'); ap.add_argument('out')
    ap.add_argument('--concept')
    ap.add_argument('--project', type=float, default=0.0)
    ap.add_argument('--delight', type=float, default=0.0)
    ap.add_argument('--palette', type=float, default=0.0)
    ap.add_argument('--deline', action='store_true', default=False)
    ap.add_argument('--deline-l', type=float, default=15.0)
    ap.add_argument('--deline-radius', type=int, default=5)
    ap.add_argument('--deline-width', type=int, default=3)
    ap.add_argument('--report')
    a = ap.parse_args()
    m = load(a.inp)
    tex = m['tex'].copy()
    ras = raster_uv(m)
    rep = {'input': a.inp, 'concept': a.concept, 'texture': list(tex.shape[:2]), 'texels': int(len(ras[0]))}
    if a.project > 0:
        tex = op_project(m, tex, ras, a.concept, a.project, report=rep)
    if a.delight > 0:
        tex = op_delight(m, tex, ras, a.delight, report=rep)
    if a.palette > 0:
        tex = op_palette(m, tex, ras, a.concept, a.palette, report=rep)
    if a.deline:
        tex = op_deline(m, tex, ras, l_drop=a.deline_l, radius=a.deline_radius, max_width=a.deline_width, report=rep)
    save(m, tex, a.out)
    rep['output'] = a.out
    print(json.dumps(rep, ensure_ascii=False))
    if a.report:
        json.dump(rep, open(a.report, 'w'), ensure_ascii=False, indent=1)


if __name__ == '__main__':
    main()
