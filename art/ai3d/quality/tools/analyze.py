import argparse, json, os, sys, numpy as np
from PIL import Image
from collections import deque
H = os.environ.get("HORANGO", "/mnt/c/workspace/02. programming/00. my-project/Horango/")
R = os.environ.get("QA_RENDERS", "/mnt/c/Users/Public/qa_r/")
ap = argparse.ArgumentParser()
ap.add_argument("cfg")
ap.add_argument("out")
ap.add_argument("--hole-bg", action="store_true", help="Remove enclosed background holes (Lab dE < hole-de from border bg)")
ap.add_argument("--hole-de", type=float, default=6.0, help="Lab dE threshold for --hole-bg (default 6.0)")
args = ap.parse_args()
cfg = json.load(open(args.cfg)); meta = json.load(open(R + "meta.json"))
def srgb2lab(rgb):
    c = rgb / 255.0
    c = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    M = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]])
    xyz = c @ M.T / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 0.008856, np.cbrt(xyz), 7.787 * xyz + 16 / 116)
    return np.stack([116 * f[:, 1] - 16, 500 * (f[:, 0] - f[:, 1]), 200 * (f[:, 1] - f[:, 2])], 1)
def concept_mask(im, tol=24, hole_bg=False, hole_de=6.0):
    a = np.asarray(im.convert("RGBA")).astype(int)
    rgb = a[..., :3]; h, w = rgb.shape[:2]
    bg = np.median(np.concatenate([rgb[0], rgb[-1], rgb[:, 0], rgb[:, -1]]), 0)
    if (a[..., 3] < 250).mean() > 0.05:
        fg = a[..., 3] > 128
    else:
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
        fg = ~seen
    if hole_bg and fg.any():
        bg_lab = srgb2lab(bg[None, :].astype(float))[0]
        fg_lab = srgb2lab(rgb[fg].astype(float))
        de = np.sqrt(((fg_lab - bg_lab) ** 2).sum(1))
        fg_idx = np.flatnonzero(fg)
        fg_flat = fg.ravel()
        fg_flat[fg_idx[de < hole_de]] = False
        fg = fg_flat.reshape(h, w)
    return fg, rgb
def norm_mask(m, S=256):
    ys, xs = np.nonzero(m); m = m[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    h, w = m.shape; k = S / max(h, w)
    im = Image.fromarray((m * 255).astype(np.uint8)).resize((max(1, round(w * k)), max(1, round(h * k))), Image.NEAREST)
    out = np.zeros((S, S), bool); a = np.asarray(im) > 127
    y0 = (S - a.shape[0]) // 2; x0 = (S - a.shape[1]) // 2
    out[y0:y0 + a.shape[0], x0:x0 + a.shape[1]] = a
    return out
def kmeans(X, k=6, it=12, seed=0):
    rng = np.random.default_rng(seed); X = X[rng.choice(len(X), min(len(X), 6000), replace=False)]
    C = X[rng.choice(len(X), k, replace=False)]
    for _ in range(it):
        lab = ((X[:, None] - C[None]) ** 2).sum(-1).argmin(1)
        C = np.array([X[lab == j].mean(0) if (lab == j).any() else C[j] for j in range(k)])
    wts = np.bincount(lab, minlength=k) / len(lab)
    return C, wts
def pal_de(A, B):
    (Ca, wa), (Cb, wb) = kmeans(A), kmeans(B)
    d = np.sqrt(((Ca[:, None] - Cb[None]) ** 2).sum(-1))
    return float((wa * d.min(1)).sum() / 2 + (wb * d.min(0)).sum() / 2)
def grad_energy(gray, mask):
    gy, gx = np.gradient(gray.astype(float))
    g = np.hypot(gx, gy); m = mask.copy()
    m[1:-1, 1:-1] &= mask[:-2, 1:-1] & mask[2:, 1:-1] & mask[1:-1, :-2] & mask[1:-1, 2:]  # 경계 제외
    return float(g[m].mean())
rows = {}
for base, mt in meta.items():
    rid = base.lower()
    r = {"tris": mt["tris"], "tex": mt["images"][0][1] if mt["images"] else 0, "mats": mt["materials"]}
    alb = np.asarray(Image.open(R + f"{base}_front_albedo.png").convert("RGBA")).astype(int)
    m_r = alb[..., 3] > 128; rgb_r = alb[..., :3]
    # baked shading: luminance vs normal.z (front+side)
    L, NZ = [], []
    for v in ("front", "side"):
        a = np.asarray(Image.open(R + f"{base}_{v}_albedo.png").convert("RGBA")).astype(float)
        n = np.asarray(Image.open(R + f"{base}_{v}_normal.png").convert("RGBA")).astype(float)
        mk = (a[..., 3] > 200) & (n[..., 3] > 200)
        L.append((0.2126 * a[..., 0] + 0.7152 * a[..., 1] + 0.0722 * a[..., 2])[mk]); NZ.append((n[..., 2][mk] / 255 * 2 - 1))
    L = np.concatenate(L); NZ = np.concatenate(NZ)
    r["shade_corr"] = round(float(np.corrcoef(L, NZ)[0, 1]), 3)
    lab_r = srgb2lab(rgb_r[m_r].astype(float))
    r["L_mean"] = round(float(lab_r[:, 0].mean()), 1); r["chroma"] = round(float(np.hypot(lab_r[:, 1], lab_r[:, 2]).mean()), 1)
    if rid in cfg:
        fi = cfg[rid]["front_image"]
        cim = Image.open(fi if os.path.isabs(fi) else H + fi)
        use_hole = args.hole_bg or bool(cfg[rid].get("hole_bg", False))
        hole_de = float(cfg[rid].get("hole_de", args.hole_de))
        m_c, rgb_c = concept_mask(cim, cfg[rid].get("bg_tol", 20) + 4, hole_bg=use_hole, hole_de=hole_de)
        r["iou"] = round(float((norm_mask(m_c) & norm_mask(m_r)).sum() / (norm_mask(m_c) | norm_mask(m_r)).sum()), 3)
        lab_c = srgb2lab(rgb_c[m_c].astype(float))
        r["pal_de"] = round(pal_de(lab_c, lab_r), 1)
        r["dL"] = round(float(lab_r[:, 0].mean() - lab_c[:, 0].mean()), 1)
        r["dChroma"] = round(float(np.hypot(lab_r[:, 1], lab_r[:, 2]).mean() - np.hypot(lab_c[:, 1], lab_c[:, 2]).mean()), 1)
        # sharpness: 같은 전경 높이(256px)로 맞춘 뒤 경사 에너지 비
        def at_h(rgb, mk, H=256):
            ys, xs = np.nonzero(mk); c = rgb[ys.min():ys.max() + 1, xs.min():xs.max() + 1]; mm = mk[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
            k = H / c.shape[0]; sz = (max(1, round(c.shape[1] * k)), H)
            g = np.asarray(Image.fromarray(c.astype(np.uint8)).convert("L").resize(sz, Image.BILINEAR)); m2 = np.asarray(Image.fromarray((mm * 255).astype(np.uint8)).resize(sz, Image.NEAREST)) > 127
            return g, m2
        gc, mc = at_h(rgb_c, m_c); gr, mr = at_h(rgb_r, m_r)
        r["sharp_ratio"] = round(grad_energy(gr, mr) / max(grad_energy(gc, mc), 1e-6), 2)
        r["tri_target"] = cfg[rid]["target_tris"]
    rows[base] = r
json.dump(rows, open(args.out, "w"), ensure_ascii=False, indent=1)
for k, v in rows.items(): print(k, v)
