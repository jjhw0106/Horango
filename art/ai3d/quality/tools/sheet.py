import os
import json, sys, numpy as np
from PIL import Image, ImageDraw, ImageFont
H = os.environ.get("HORANGO", "/mnt/c/workspace/02. programming/00. my-project/Horango/"); R = os.environ.get("QA_RENDERS", "/mnt/c/Users/Public/qa_r/")
cfg = json.load(open(sys.argv[1])); M = json.load(open(sys.argv[2])); out = sys.argv[3]; rows = sys.argv[4].split(',')
F = ImageFont.truetype("/mnt/c/Windows/Fonts/malgunbd.ttf", 20); f = ImageFont.truetype("/mnt/c/Windows/Fonts/malgun.ttf", 17)
C = 240; W = 4 * C + 330; head = 40
img = Image.new("RGB", (W, head + len(rows) * (C + 10)), (238, 238, 236)); d = ImageDraw.Draw(img)
for i, t in enumerate(["원화(정면)", "3D 색만(빛 없음) 정면", "3D 색만 옆", "3D 형태(법선) 정면", "측정값"]):
    d.text((i * C + 8, 8), t, font=F, fill=(30, 30, 30))
def tile(p):
    im = Image.open(p).convert("RGBA"); bg = Image.new("RGBA", im.size, (205, 205, 200, 255)); bg.alpha_composite(im)
    im = bg.convert("RGB"); im.thumbnail((C - 8, C - 8)); return im
for r, base in enumerate(rows):
    y = head + r * (C + 10); rid = base.lower(); m = M[base]
    cells = [(cfg[rid]["front_image"] if os.path.isabs(cfg[rid]["front_image"]) else H + cfg[rid]["front_image"]) if rid in cfg else None, R + f"{base}_front_albedo.png", R + f"{base}_side_albedo.png", R + f"{base}_front_normal.png"]
    for c, p in enumerate(cells):
        if p: t = tile(p); img.paste(t, (c * C + (C - t.width) // 2, y + (C - t.height) // 2))
        else: d.text((c * C + 20, y + C // 2), "(원화 없음 · CC0 기준)", font=f, fill=(90, 90, 90))
    lines = [base, f"삼각형 {m['tris']}  텍스처 {m['tex']}px"]
    if "iou" in m:
        lines += [f"실루엣 일치 {m['iou']:.2f}", f"팔레트 차이 ΔE {m['pal_de']}", f"밝기 차 {m['dL']:+}  채도 차 {m['dChroma']:+}", f"선명도(원화=1) {m['sharp_ratio']}"]
    lines += [f"구운 그늘 지표 {m['shade_corr']:+.2f}"]
    for k, t in enumerate(lines): d.text((4 * C + 10, y + 8 + k * 27), t, font=F if k == 0 else f, fill=(20, 20, 20))
img.save(out); print(out, img.size)
