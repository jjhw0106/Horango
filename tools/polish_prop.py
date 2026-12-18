#!/usr/bin/env python3
"""소품·장비 glb의 텍스처 얼룩 정리 — 메시는 건드리지 않는다(날·모서리가 뭉개지지 않게).

  crawler_venv/bin/python tools/polish_prop.py <in.glb> <out.glb> --hue 60 170 [--keep 0.3] [--offhue]

--hue lo hi : 정리할 색상 범위(도). 잎은 60~170, 가죽·나무는 10~45.
  그 범위 안에서 넓게 어두운 얼룩(구워진 그늘)만 주변 밝기로 끌어올린다. 가는 선은 남긴다.
--offhue    : 범위 밖의 흐린 색 얼룩(가죽 위 회청색 등)을 범위 안 대표색으로 덮는다. 쇠 장식이 있는 모델엔 쓰지 말 것.
"""
import argparse, sys, os
import numpy as np
from PIL import Image, ImageFilter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from polish_character import Glb


def filt(arr, f):
    return np.asarray(Image.fromarray((np.clip(arr, 0, 1) * 255).astype(np.uint8)).filter(f)).astype(np.float64) / 255.0


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("dst")
    ap.add_argument("--hue", nargs=2, type=float, required=True); ap.add_argument("--keep", type=float, default=0.3)
    ap.add_argument("--offhue", action="store_true"); ap.add_argument("--preview")
    a = ap.parse_args()
    g = Glb(a.src)
    for ii in range(len(g.j.get("images", []))):
        used = [m for m in g.j["materials"] if g.j["textures"][m.get("pbrMetallicRoughness", {}).get("baseColorTexture", {}).get("index", -1)]["source"] == ii] if g.j.get("textures") else []
        if not any("baseColorTexture" in m.get("pbrMetallicRoughness", {}) and g.j["textures"][m["pbrMetallicRoughness"]["baseColorTexture"]["index"]]["source"] == ii for m in g.j["materials"]):
            continue
        img = g.image(ii).convert("RGBA"); arr = np.asarray(img).astype(np.float64) / 255.0; rgb = arr[..., :3]
        R, G, B = rgb[..., 0], rgb[..., 1], rgb[..., 2]
        mx = rgb.max(2); sat = (mx - rgb.min(2)) / np.maximum(mx, 1e-6)
        hue = np.degrees(np.arctan2(np.sqrt(3) * (G - B), 2 * R - G - B)) % 360
        cls = (hue >= a.hue[0]) & (hue <= a.hue[1]) & (sat > 0.15) & (mx > 0.06)
        if cls.sum() < 2000: continue
        out = rgb.copy()
        base = np.percentile(mx[cls], 70)
        grown = filt(np.where(cls, mx, 0), ImageFilter.MaxFilter(9))
        valid = filt(cls.astype(float), ImageFilter.MaxFilter(9)) > 0.5
        closed = filt(np.where(valid, grown, 1.0), ImageFilter.MinFilter(9))            # 가는 선을 메운 밝기
        low = filt(closed, ImageFilter.GaussianBlur(6))
        blotch = np.clip((0.8 * base - low) / (0.3 * base), 0, 1)                         # 넓게 어두운 정도
        gain = 1 + (1 - a.keep) * blotch * (np.clip(0.9 * base / np.maximum(low, 0.03), 1, 3.0) - 1)
        out[cls] = np.clip(rgb * gain[..., None], 0, 1)[cls]
        n_off = 0
        if a.offhue:
            ref = np.median(rgb[cls & (mx > np.percentile(mx[cls], 40))], axis=0); refL = ref.max()
            off = ~cls & (mx > 0.2) & (sat < 0.22)
            off = filt(off.astype(float), ImageFilter.MedianFilter(7)) > 0.5               # 작은 점(징·하이라이트)은 남김
            shade = np.clip(mx / np.maximum(np.median(mx[off]) if off.any() else 1, 1e-3), 0.7, 1.2)[..., None]
            out[off] = np.clip(ref[None, None, :] * shade, 0, 1)[off]; n_off = int(off.sum())
        new = Image.fromarray((np.dstack([out, arr[..., 3:]]) * 255).astype(np.uint8), "RGBA")
        g.set_image(ii, new)
        if a.preview:
            img.convert("RGB").save(f"{a.preview}/prop_before.png"); new.convert("RGB").save(f"{a.preview}/prop_after.png")
        print(f"{os.path.basename(a.src)}: 범위 안 {cls.mean():.0%}, 어두운 얼룩 {(blotch[cls] > 0.5).mean():.0%} 끌어올림, 범위 밖 덮음 {n_off}px")
    g.save(a.dst)


if __name__ == "__main__":
    main()
