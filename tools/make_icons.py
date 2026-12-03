#!/usr/bin/env python3
"""제미나이 웹에서 그린 가방 아이콘(마젠타 배경 1024×1024)을 게임용 투명 256×256 PNG로 바꾼다.

    "/mnt/c/workspace/00. tools/crawler_venv/bin/python" tools/make_icons.py [id ...] [--sheet 확인그림.png]
    "/mnt/c/workspace/00. tools/crawler_venv/bin/python" tools/import_agy_art.py      # → Resources/Icons

  conceptArt/ui/icons/<id>.png  (원본, 규칙은 art/gemini_아이콘_작업규칙.md)
    ① 제미나이 ✦ 표시 되돌리기 — 오른쪽 아래 같은 자리에 반투명 흰 별이 덮여 있다. 별이 배경 위에만 있는
       그림들로 별의 투명도 지도를 재고, 모든 그림에서 그 섞임을 거꾸로 풀어 원래 색을 되살린다
       (별이 창 자루 위에 걸친 그림도 자루 색이 돌아온다).
    ② 마젠타 배경 → 투명. 가장자리는 마젠타와 섞인 정도만큼 반투명으로 두고 색에서 마젠타를 빼 준다.
    ③ 물건만 잘라 256×256 가운데에(여백 PAD). 투명한 칸에는 이웃 색을 번지게 칠해 유니티에서 테두리가 검게 안 보이게.
    → art/final/icons/<id>.png
  아이템 id는 게임 데이터(game_data.json Items)와 맞는지 확인한다.
"""
import glob
import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "conceptArt", "ui", "icons")
OUT = os.path.join(ROOT, "art", "final", "icons")
GAME_DATA = os.path.join(ROOT, "unity", "Assets", "Game", "Resources", "Data", "game_data.json")

SIZE, PAD = 256, 6
WM = (864, 944)        # ✦ 표시를 찾는 칸(1024 그림 기준 x·y 같은 범위) — 실제 별은 880~927
M0, M1 = 20, 190       # 마젠타 정도(min(R,B)−G): M0 이하는 물건(불투명), M1 이상은 배경(투명)
EDGE = 3               # 그림 테두리 몇 칸은 무조건 배경(아래쪽 줄에 색이 살짝 다른 마젠타가 있음)


def magenta(a):
    return np.minimum(a[..., 0], a[..., 2]) - a[..., 1]


def border_bg(a):
    """그림 테두리(위·오른쪽 줄)에서 배경 마젠타 색."""
    px = np.concatenate([a[4, :], a[:, -5]])
    return np.median(px, axis=0)


def watermark_alpha(imgs):
    """별이 배경 위에만 있는 그림들로 별의 투명도 지도(흰색 섞임 비율)를 잰다."""
    y0, y1 = WM
    maps = []
    for a in imgs.values():
        box = a[y0:y1, y0:y1]
        if (box[..., 0] > 225).all() and (box[..., 2] > 225).all():  # 물건이 안 걸친 칸
            g_bg = border_bg(a)[1]
            maps.append(np.clip((box[..., 1] - g_bg) / (255.0 - g_bg), 0, 1))
    if not maps:
        sys.exit("✦ 표시를 잴 그림이 없음(모든 그림에서 물건이 오른쪽 아래에 걸침)")
    st = np.stack(maps)
    alpha = np.median(st, axis=0)
    alpha[alpha < 0.02] = 0
    spread = float(np.abs(st - alpha).max())
    return alpha, len(maps), spread


def remove_watermark(a, wa):
    y0, y1 = WM
    box = a[y0:y1, y0:y1]
    k = wa[..., None]
    a[y0:y1, y0:y1] = np.clip((box - k * 255.0) / np.maximum(1 - k, 1e-3), 0, 255)
    return a


def key_out(a):
    """마젠타 배경을 투명으로, 섞인 가장자리는 색을 되살린다 → RGBA float."""
    bg = border_bg(a)
    m = magenta(a)
    alpha = np.clip((M1 - m) / float(M1 - M0), 0, 1)
    alpha[:EDGE, :] = alpha[-EDGE:, :] = 0
    alpha[:, :EDGE] = alpha[:, -EDGE:] = 0
    k = alpha[..., None]
    fg = np.where(k > 0.02, (a - (1 - k) * bg) / np.maximum(k, 0.02), a)
    alpha[alpha <= 0.02] = 0
    return np.dstack([np.clip(fg, 0, 255), alpha * 255])


def bleed(rgba, steps=12):
    """투명한 칸의 색을 이웃 물건 색으로 채움(밉맵·확대 때 테두리 번짐 방지)."""
    rgb, a = rgba[..., :3].copy(), rgba[..., 3]
    known = a > 0
    for _ in range(steps):
        acc = np.zeros_like(rgb)
        cnt = np.zeros(a.shape)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            sh_k = np.roll(known, (dy, dx), (0, 1))
            acc += np.roll(rgb, (dy, dx), (0, 1)) * sh_k[..., None]
            cnt += sh_k
        new = (~known) & (cnt > 0)
        rgb[new] = acc[new] / cnt[new][:, None]
        known = known | new
    rgba[..., :3] = rgb
    return rgba


def fit(rgba):
    a = rgba[..., 3]
    ys, xs = np.nonzero(a > 64)                      # 희미한 잡티로 상자가 커지지 않게
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    m = 2
    y0, x0 = max(0, y0 - m), max(0, x0 - m)
    y1, x1 = min(a.shape[0], y1 + m), min(a.shape[1], x1 + m)
    crop = Image.fromarray(rgba[y0:y1, x0:x1].round().astype(np.uint8), "RGBA").convert("RGBa")
    w, h = crop.size
    s = (SIZE - 2 * PAD) / max(w, h)
    nw, nh = max(1, round(w * s)), max(1, round(h * s))
    small = crop.resize((nw, nh), Image.LANCZOS).convert("RGBA")
    out = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    out.paste(small, ((SIZE - nw) // 2, (SIZE - nh) // 2))
    arr = bleed(np.asarray(out).astype(np.float64))
    return Image.fromarray(arr.round().astype(np.uint8), "RGBA"), (x1 - x0, y1 - y0)


def contact_sheet(paths, out_path):
    """확인용: 체크무늬·어두운 칸 위에 아이콘을 늘어놓은 그림."""
    cols, cell = 8, 150
    rows = (len(paths) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * cell, rows * cell * 2), (255, 255, 255))
    d = ImageDraw.Draw(sheet)
    for i, p in enumerate(paths):
        ic = Image.open(p).resize((128, 128), Image.LANCZOS)
        x, y = (i % cols) * cell, (i // cols) * cell * 2
        for yy in range(0, 140, 10):
            for xx in range(0, 140, 10):
                d.rectangle([x + xx, y + yy, x + xx + 9, y + yy + 9], fill=(205, 205, 205) if (xx + yy) // 10 % 2 else (245, 245, 245))
        sheet.paste(ic, (x + 6, y + 6), ic)
        d.rectangle([x, y + cell, x + 139, y + cell + 139], fill=(52, 44, 36))
        sheet.paste(ic, (x + 6, y + cell + 6), ic)
        d.text((x + 4, y + cell * 2 - 12), os.path.basename(p)[:-4], fill=(0, 0, 0))
    sheet.save(out_path)


def main():
    args = sys.argv[1:]
    sheet = None
    if "--sheet" in args:
        i = args.index("--sheet")
        sheet = args[i + 1]
        del args[i:i + 2]
    files = sorted(glob.glob(os.path.join(SRC, "*.png")))
    imgs = {os.path.basename(f)[:-4]: np.asarray(Image.open(f).convert("RGB")).astype(np.float64) for f in files}
    bad = [k for k, a in imgs.items() if a.shape[:2] != (1024, 1024)]
    if bad:
        sys.exit("1024×1024가 아닌 그림: " + ", ".join(bad))
    wa, n, spread = watermark_alpha(imgs)
    print("✦ 투명도 지도: %d장으로 잼, 가장 진한 곳 %.2f, 그림 사이 차이 최대 %.2f" % (n, wa.max(), spread))

    items = {it["Id"] for it in json.load(open(GAME_DATA, encoding="utf-8"))["Items"]}
    unknown = sorted(set(imgs) - items)
    if unknown:
        print("⚠ 게임 아이템에 없는 id(건너뜀):", ", ".join(unknown))
    want = [k for k in sorted(imgs) if k in items and (not args or k in args)]
    os.makedirs(OUT, exist_ok=True)
    done = []
    for k in want:
        a = remove_watermark(imgs[k].copy(), wa)
        icon, (w, h) = fit(key_out(a))
        p = os.path.join(OUT, k + ".png")
        icon.save(p)
        done.append(p)
        print("  %-16s 물건 %4d×%-4d → %s" % (k, w, h, os.path.relpath(p, ROOT)))
    missing = sorted(items - set(imgs) - {os.path.basename(f)[:-4] for f in glob.glob(os.path.join(OUT, "*.png"))})
    print("%d개 만듦. 아이콘이 아직 없는 아이템: %s" % (len(done), ", ".join(missing) or "없음"))
    if sheet:
        contact_sheet(sorted(glob.glob(os.path.join(OUT, "*.png"))), sheet)
        print("확인 그림:", sheet)


if __name__ == "__main__":
    main()
