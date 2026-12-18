#!/usr/bin/env python3
"""캐릭터 glb 다듬기 — 뼈대·동작은 그대로 두고 살갗 텍스처와 면만 손본다.

  crawler_venv/bin/python tools/polish_character.py <in.glb> <out.glb> [--no-mesh] [--no-tex] [--preview dir]

1) 텍스처: 몸(머리 제외)의 살색을 한 톤으로 편다. 가는 선(배꼽·근육선)은 남기고 넓은 얼룩만 없앤다.
2) 면: 살갗 메시를 한 번 쪼개(삼각형 4배) 부드럽게 다듬고 법선을 새로 계산한다. 머리는 약하게.
glb의 나머지(뼈·동작·다른 메시)는 바이트 그대로 둔다 — 새 데이터는 버퍼 끝에 덧붙인다.
"""
import argparse, io, json, struct, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

CT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


class Glb:
    def __init__(self, path):
        b = open(path, "rb").read()
        n = struct.unpack("<I", b[12:16])[0]
        self.j = json.loads(b[20:20 + n])
        m = struct.unpack("<I", b[20 + n:24 + n])[0]
        self.bin = bytearray(b[28 + n:28 + n + m])

    def read(self, ai):
        a = self.j["accessors"][ai]; bv = self.j["bufferViews"][a["bufferView"]]
        dt = np.dtype(CT[a["componentType"]]); nc = NC[a["type"]]
        off = bv.get("byteOffset", 0) + a.get("byteOffset", 0); stride = bv.get("byteStride", 0) or dt.itemsize * nc
        if stride == dt.itemsize * nc:
            arr = np.frombuffer(self.bin, dt, a["count"] * nc, off).reshape(a["count"], nc)
        else:
            arr = np.stack([np.frombuffer(self.bin, dt, nc, off + i * stride) for i in range(a["count"])])
        arr = arr.astype(np.float64 if dt.kind == "f" else np.int64)
        if a.get("normalized"):
            arr = arr / float(np.iinfo(dt).max)
        return arr

    def add(self, arr, ctype, atype, target=None, minmax=False, normalized=False):
        while len(self.bin) % 4: self.bin.append(0)
        data = np.ascontiguousarray(arr, dtype=CT[ctype]).tobytes()
        bv = {"buffer": 0, "byteOffset": len(self.bin), "byteLength": len(data)}
        if target: bv["target"] = target
        self.bin += data
        self.j["bufferViews"].append(bv)
        acc = {"bufferView": len(self.j["bufferViews"]) - 1, "componentType": ctype, "count": len(arr), "type": atype}
        if normalized: acc["normalized"] = True
        if minmax:
            acc["min"] = [float(x) for x in np.min(arr, 0)]; acc["max"] = [float(x) for x in np.max(arr, 0)]
        self.j["accessors"].append(acc)
        return len(self.j["accessors"]) - 1

    def image(self, i):
        bv = self.j["bufferViews"][self.j["images"][i]["bufferView"]]
        o = bv.get("byteOffset", 0)
        return Image.open(io.BytesIO(bytes(self.bin[o:o + bv["byteLength"]])))

    def set_image(self, i, img):
        buf = io.BytesIO(); img.save(buf, "PNG", optimize=True); data = buf.getvalue()
        while len(self.bin) % 4: self.bin.append(0)
        self.j["bufferViews"].append({"buffer": 0, "byteOffset": len(self.bin), "byteLength": len(data)})
        self.bin += data
        self.j["images"][i]["bufferView"] = len(self.j["bufferViews"]) - 1
        self.j["images"][i]["mimeType"] = "image/png"

    def save(self, path):
        while len(self.bin) % 4: self.bin.append(0)
        self.j["buffers"][0]["byteLength"] = len(self.bin)
        js = json.dumps(self.j, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
        js += b" " * (-len(js) % 4)
        total = 12 + 8 + len(js) + 8 + len(self.bin)
        with open(path, "wb") as f:
            f.write(struct.pack("<4sII", b"glTF", 2, total)); f.write(struct.pack("<I4s", len(js), b"JSON")); f.write(js)
            f.write(struct.pack("<I4s", len(self.bin), b"BIN\0")); f.write(self.bin)


def skin_prims(g):
    """살갗 텍스처를 쓰는, 뼈에 묶인 메시 조각들."""
    out = []
    for m in g.j["meshes"]:
        for p in m["primitives"]:
            mat = g.j["materials"][p["material"]]
            if "baseColorTexture" in mat.get("pbrMetallicRoughness", {}) and "JOINTS_0" in p["attributes"]:
                out.append(p)
    return out


def head_weight(g, p):
    skin = g.j["skins"][0]
    heads = {k for k, n in enumerate(skin["joints"]) if g.j["nodes"][n]["name"].lower() in ("head", "neck")}
    J = g.read(p["attributes"]["JOINTS_0"]).astype(int); W = g.read(p["attributes"]["WEIGHTS_0"])
    return (W * np.isin(J, list(heads))).sum(1)


# ───────── 텍스처 ─────────
KEEP = 0.7
def polish_texture(g, preview=None):
    prims = skin_prims(g)
    ti = g.j["materials"][prims[0]["material"]]["pbrMetallicRoughness"]["baseColorTexture"]["index"]
    ii = g.j["textures"][ti]["source"]
    img = g.image(ii).convert("RGBA"); Wd, Ht = img.size
    head = Image.new("L", (Wd, Ht), 0); d = ImageDraw.Draw(head)
    for p in prims:
        uv = g.read(p["attributes"]["TEXCOORD_0"]); hw = head_weight(g, p); idx = g.read(p["indices"]).reshape(-1, 3).astype(int)
        for t in idx:
            if hw[t].max() > 0.35:
                d.polygon([(uv[k][0] * Wd, uv[k][1] * Ht) for k in t], fill=255, outline=255)
    head = np.asarray(head.filter(ImageFilter.MaxFilter(9))) > 0
    src = np.asarray(img).astype(np.float64)[..., :3] / 255.0

    # 옷(반바지): 베이지색 삼각형이 있는 높이 띠 안의, 팔이 아닌 삼각형 전부 — 그늘진 옷 조각도 같이 잡힌다
    skinj = g.j["skins"][0]["joints"]
    armj = [k for k, n in enumerate(skinj) if any(w in g.j["nodes"][n]["name"].lower() for w in ("arm", "hand", "wrist", "shoulder", "finger"))]
    cloth = Image.new("L", (Wd, Ht), 0); dc = ImageDraw.Draw(cloth); info = []
    for p in prims:
        P = g.read(p["attributes"]["POSITION"]); uv = g.read(p["attributes"]["TEXCOORD_0"]); idx = g.read(p["indices"]).reshape(-1, 3).astype(int)
        J = g.read(p["attributes"]["JOINTS_0"]).astype(int); W = g.read(p["attributes"]["WEIGHTS_0"])
        armw = (W * np.isin(J, armj)).sum(1)
        cu = uv[idx].mean(1); px = np.clip((cu * [Wd, Ht]).astype(int), 0, [Wd - 1, Ht - 1]); c = src[px[:, 1], px[:, 0]]
        ch = np.degrees(np.arctan2(np.sqrt(3) * (c[:, 1] - c[:, 2]), 2 * c[:, 0] - c[:, 1] - c[:, 2]))
        cs = (c.max(1) - c.min(1)) / np.maximum(c.max(1), 1e-6)
        info.append((P, uv, idx, armw, (ch >= 32.5) & (cs < 0.4) & (c.max(1) > 0.6)))
    seedY = np.concatenate([P[idx[seed]][..., 1].ravel() for P, uv, idx, armw, seed in info if seed.any()] or [np.zeros(0)])
    if len(seedY) > 30:
        y0, y1 = np.percentile(seedY, [4, 96])
        for P, uv, idx, armw, seed in info:
            cy = P[idx][..., 1].mean(1)
            for t in idx[(cy > y0) & (cy < y1) & (armw[idx].max(1) < 0.5)]:
                dc.polygon([(uv[k][0] * Wd, uv[k][1] * Ht) for k in t], fill=255, outline=255)
        print(f"옷으로 본 높이 띠 {y0:.2f}~{y1:.2f}m")
    cloth = np.asarray(cloth.filter(ImageFilter.MaxFilter(5))) > 0

    # 살갗 면 고르기(3D): 또렷한 살색이 찍힌 면에서 출발해 이웃 면으로 번지게 — 살 한가운데의 어두운 얼룩은 살로,
    # 가죽옷처럼 색만 비슷한 곳은 옷으로 남는다. 옷 입은 캐릭터에서 옷이 살색으로 바뀌는 사고를 막는다.
    sh = np.degrees(np.arctan2(np.sqrt(3) * (src[..., 1] - src[..., 2]), 2 * src[..., 0] - src[..., 1] - src[..., 2]))
    smx = src.max(2); ssat = (smx - src.min(2)) / np.maximum(smx, 1e-6)
    clear = (smx > 0.7) & (sh > 4) & (sh < 31.5) & (ssat > 0.2) & (ssat < 0.6) & (src[..., 0] > src[..., 1]) & (src[..., 1] > src[..., 2])
    region = Image.new("L", (Wd, Ht), 0); dr = ImageDraw.Draw(region); nskin = ntri = 0
    for p in prims:
        P = g.read(p["attributes"]["POSITION"]); uv = g.read(p["attributes"]["TEXCOORD_0"]); idx = g.read(p["indices"]).reshape(-1, 3).astype(int)
        bary = np.array([[1/3, 1/3, 1/3], [0.6, 0.2, 0.2], [0.2, 0.6, 0.2], [0.2, 0.2, 0.6]])
        pts = np.einsum("sk,tkc->tsc", bary, uv[idx]); px = np.clip((pts * [Wd, Ht]).astype(int), 0, [Wd - 1, Ht - 1])
        tv = clear[px[..., 1], px[..., 0]].mean(1)
        _, wid = np.unique(np.round(P, 3), axis=0, return_inverse=True); wid = wid.ravel(); WT = wid[idx]; nw = wid.max() + 1
        for _ in range(4):                                   # 면 → 점 → 면으로 번갈아 평균
            vs = np.zeros(nw); vc = np.zeros(nw)
            for k in range(3): np.add.at(vs, WT[:, k], tv); np.add.at(vc, WT[:, k], 1)
            tv = 0.5 * tv + 0.5 * (vs / np.maximum(vc, 1))[WT].mean(1)
        ok = tv > 0.5
        nskin += int(ok.sum()); ntri += len(idx)
        for t in idx[ok]:
            dr.polygon([(uv[k][0] * Wd, uv[k][1] * Ht) for k in t], fill=255, outline=255)
    region = np.asarray(region) > 0
    print(f"살갗으로 본 면 {nskin}/{ntri}")

    a = np.asarray(img).astype(np.float64); rgb = a[..., :3] / 255.0
    mx = rgb.max(2); mn = rgb.min(2); sat = (mx - mn) / np.maximum(mx, 1e-6)
    R, G, B = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    hue = np.degrees(np.arctan2(np.sqrt(3) * (G - B), 2 * R - G - B))
    # 살색은 색상 20~30도, 베이지색 옷은 33도 이상 — 옷은 건드리지 않는다
    skin = (R > G) & (G > B) & (sat > 0.2) & (mx > 0.25) & (hue < 31.5) & ~head & ~cloth & region
    L = mx
    if skin.sum() < 2000:
        print('텍스처: 살갗이 거의 없어 건드리지 않음'); return
    base = np.median(rgb[skin & (L > np.percentile(L[skin], 85))], axis=0)     # 밝은 쪽 살색
    # 가는 어두운 선만 남기기: 선을 메운 값(닫기)과 견준 비율
    def filt(arr, f): return np.asarray(Image.fromarray((np.clip(arr, 0, 1) * 255).astype(np.uint8)).filter(f)).astype(np.float64) / 255.0
    grown = filt(np.where(skin, L, 0), ImageFilter.MaxFilter(9))
    valid = filt(skin.astype(float), ImageFilter.MaxFilter(9)) > 0.5
    closed = filt(np.where(valid, grown, 1.0), ImageFilter.MinFilter(9))
    r = np.clip(L / np.maximum(closed, 1e-3), 0.5, 1.0)
    r = np.where(r > 0.9, 1.0, r)                                                # 옅은 얼룩은 버림
    r = filt(r, ImageFilter.GaussianBlur(0.6))
    out = rgb.copy()
    flat = base[None, None, :] * r[..., None]
    # 원래 그림은 대부분 살리고, 넓게 어두운 얼룩(잘못 구워진 그늘)만 살색으로 끌어올린다
    blotch = np.clip((0.82 - closed / L[skin].max()) / 0.2, 0, 1)[..., None] if False else np.clip((0.8 * base.max() - closed) / (0.25 * base.max()), 0, 1)[..., None]
    keep = KEEP * (1 - blotch)
    out[skin] = (keep * rgb + (1 - keep) * flat)[skin]
    # 살색 조각 가장자리(텍스처 이음매)가 어두운 바탕을 빨아들이지 않게 바깥으로 조금 번지게
    res = np.dstack([out, a[..., 3:] / 255.0])
    new = Image.fromarray((np.clip(res, 0, 1) * 255).astype(np.uint8), "RGBA")
    g.set_image(ii, new)
    if preview:
        img.convert("RGB").save(f"{preview}/tex_before.png"); new.convert("RGB").save(f"{preview}/tex_after.png")
        Image.fromarray(((skin * 255).astype(np.uint8))).save(f"{preview}/tex_skinmask.png")
    print(f"텍스처: 살색 {skin.mean():.0%} 영역을 한 톤으로({[int(x*255) for x in base]}), 머리 영역 {head.mean():.0%}은 그대로")


# ───────── 면 ─────────
def polish_mesh(g, iters=2, border_strength=0.0):
    for p in skin_prims(g):
        at = p["attributes"]
        P = g.read(at["POSITION"]); UV = g.read(at["TEXCOORD_0"]); J = g.read(at["JOINTS_0"]).astype(int); Wt = g.read(at["WEIGHTS_0"])
        T = g.read(p["indices"]).reshape(-1, 3).astype(int); hw = head_weight(g, p)
        nj = int(J.max()) + 1
        dense = np.zeros((len(P), nj)); np.add.at(dense, (np.arange(len(P))[:, None], J), Wt)
        # 한 번 쪼개기: 변마다 가운데 점
        edges = {}; nP, nUV, nD, nH = [P], [UV], [dense], [hw]; extra = []
        def mid(a, b):
            k = (a, b) if a < b else (b, a)
            if k not in edges:
                edges[k] = len(P) + len(extra); extra.append(k)
            return edges[k]
        nT = []
        for a, b, c in T:
            ab, bc, ca = mid(a, b), mid(b, c), mid(c, a)
            nT += [(a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca)]
        E = np.array(extra)
        P2 = np.vstack([P, (P[E[:, 0]] + P[E[:, 1]]) / 2]); UV2 = np.vstack([UV, (UV[E[:, 0]] + UV[E[:, 1]]) / 2])
        D2 = np.vstack([dense, (dense[E[:, 0]] + dense[E[:, 1]]) / 2]); H2 = np.concatenate([hw, (hw[E[:, 0]] + hw[E[:, 1]]) / 2])
        T2 = np.array(nT)
        # 같은 자리의 점(텍스처 이음매로 갈라진 점)을 하나로 보고 다듬기
        _, wid = np.unique(np.round(P2, 5), axis=0, return_inverse=True); wid = wid.ravel(); nw = wid.max() + 1
        WT = wid[T2]
        Pw = np.zeros((nw, 3)); cnt = np.zeros(nw); np.add.at(Pw, wid, P2); np.add.at(cnt, wid, 1); Pw /= cnt[:, None]
        Hw = np.zeros(nw); np.maximum.at(Hw, wid, H2)
        e = np.vstack([WT[:, [0, 1]], WT[:, [1, 2]], WT[:, [2, 0]]]); e.sort(1)
        ue, ec = np.unique(e, axis=0, return_counts=True)
        border = np.zeros(nw, bool); border[ue[ec == 1].ravel()] = True          # 열린 가장자리는 고정
        deg = np.zeros(nw); np.add.at(deg, ue[:, 0], 1); np.add.at(deg, ue[:, 1], 1)
        strength = np.where(Hw > 0.35, 0.25, 1.0) * np.where(border, border_strength, 1.0)
        strength = strength[:, None]
        def lap(X):
            S = np.zeros_like(X); np.add.at(S, ue[:, 0], X[ue[:, 1]]); np.add.at(S, ue[:, 1], X[ue[:, 0]])
            return S / np.maximum(deg, 1)[:, None] - X
        for _ in range(iters):                                                   # Taubin: 줄어들지 않게 번갈아
            Pw = Pw + 0.5 * strength * lap(Pw)
            Pw = Pw - 0.53 * strength * lap(Pw)
        P3 = Pw[wid]
        # 법선: 넓이 가중, 같은 자리 점끼리 합침
        fn = np.cross(P3[T2[:, 1]] - P3[T2[:, 0]], P3[T2[:, 2]] - P3[T2[:, 0]])
        Nw = np.zeros((nw, 3))
        for k in range(3): np.add.at(Nw, WT[:, k], fn)
        Nw /= np.maximum(np.linalg.norm(Nw, axis=1), 1e-12)[:, None]
        N3 = Nw[wid]
        # 뼈 무게: 큰 것 4개만
        top = np.argsort(-D2, 1)[:, :4]; w4 = np.take_along_axis(D2, top, 1); w4 /= np.maximum(w4.sum(1), 1e-12)[:, None]
        top = np.where(w4 > 0, top, 0)
        jct = g.j["accessors"][at["JOINTS_0"]]["componentType"]
        at["POSITION"] = g.add(P3, 5126, "VEC3", 34962, minmax=True)
        at["NORMAL"] = g.add(N3, 5126, "VEC3", 34962)
        at["TEXCOORD_0"] = g.add(UV2, 5126, "VEC2", 34962)
        at["JOINTS_0"] = g.add(top, jct, "VEC4", 34962)
        at["WEIGHTS_0"] = g.add(w4, 5126, "VEC4", 34962)
        p["indices"] = g.add(T2.reshape(-1, 1), 5125 if len(P3) > 65535 else 5123, "SCALAR", 34963)
        for extra_attr in [k for k in at if k not in ("POSITION", "NORMAL", "TEXCOORD_0", "JOINTS_0", "WEIGHTS_0")]:
            del at[extra_attr]
        p.pop("targets", None)
        print(f"면: 삼각형 {len(T)} → {len(T2)}, 점 {len(P)} → {len(P3)}, 가장자리 점 {int(border.sum())}")


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--no-mesh", action="store_true"); ap.add_argument("--no-tex", action="store_true"); ap.add_argument("--preview")
    ap.add_argument("--border", type=float, default=0.0, help="열린 가장자리 점을 다듬는 세기(0=고정). 조각난 메시는 0.5쯤")
    a = ap.parse_args()
    g = Glb(a.src)
    if not a.no_tex: polish_texture(g, a.preview)
    if not a.no_mesh: polish_mesh(g, border_strength=a.border)
    g.save(a.dst)


if __name__ == "__main__":
    main()
