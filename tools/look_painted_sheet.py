#!/usr/bin/env python3
"""화면 방식 비교 시트: 지금 화면(classic)과 그림 세상(painted)을 자리마다 나란히 놓는다.
   python look_painted_sheet.py <unity/Build/look_painted>  →  sheet_pc.png, sheet_phone.png"""
import os
import sys
from PIL import Image, ImageDraw, ImageFont

SPOTS = [("camp", "마을"), ("forest", "숲"), ("rocks", "바위 언덕")]
STYLES = [("classic", "지금 화면"), ("painted", "그림 세상 (시험)")]
FONT = "/mnt/c/Windows/Fonts/malgunbd.ttf"


def font(size):
    try:
        return ImageFont.truetype(FONT, size)
    except OSError:
        return ImageFont.load_default()


def sheet(folder, device, cell_w):
    rows = []
    for spot, spot_name in SPOTS:
        cells = []
        for style, style_name in STYLES:
            path = os.path.join(folder, f"{spot}_{style}_{device}.png")
            if not os.path.exists(path):
                continue
            im = Image.open(path).convert("RGB")
            im = im.resize((cell_w, round(im.height * cell_w / im.width)), Image.LANCZOS)
            d = ImageDraw.Draw(im)
            label = f"{spot_name} · {style_name}"
            f = font(26)
            box = d.textbbox((0, 0), label, font=f)
            d.rectangle((0, 0, box[2] + 24, box[3] + 20), fill=(0, 0, 0))
            d.text((12, 8), label, font=f, fill=(255, 235, 170))
            cells.append(im)
        if cells:
            rows.append(cells)
    if not rows:
        return None
    gap = 8
    w = max(sum(c.width for c in r) + gap * (len(r) - 1) for r in rows)
    h = sum(max(c.height for c in r) for r in rows) + gap * (len(rows) - 1)
    out = Image.new("RGB", (w, h), (20, 20, 20))
    y = 0
    for r in rows:
        x = 0
        for c in r:
            out.paste(c, (x, y))
            x += c.width + gap
        y += max(c.height for c in r) + gap
    path = os.path.join(folder, f"sheet_{device}.png")
    out.save(path)
    return path


if __name__ == "__main__":
    folder = sys.argv[1]
    for device, cell_w in (("pc", 1200), ("phone", 540)):
        p = sheet(folder, device, cell_w)
        print("[look-painted]", p or f"{device}: 사진 없음")
