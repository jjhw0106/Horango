"""
Compose a single side-by-side comparison PNG:
    [Concept Art (Front) | 3D Front | 3D Side | 3D Back | 3D Quarter 45°]
"""

import argparse
import os
from PIL import Image, ImageDraw, ImageFont


def fit_square(img: Image.Image, size: int, bg=(217, 217, 217)) -> Image.Image:
    img = img.convert("RGB")
    w, h = img.size
    scale = min(size / w, size / h)
    nw, nh = max(1, int(round(w * scale))), max(1, int(round(h * scale)))
    resized = img.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGB", (size, size), bg)
    canvas.paste(resized, ((size - nw) // 2, (size - nh) // 2))
    return canvas


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--concept", required=True, help="Concept art front PNG")
    parser.add_argument("--render-dir", required=True, help="Directory containing front/side/back/quarter45.png")
    parser.add_argument("--output", required=True, help="Output comparison PNG path")
    parser.add_argument("--tile-size", type=int, default=512)
    parser.add_argument("--title", default="")
    args = parser.parse_args()

    panels = [
        ("Concept (Front)", args.concept),
        ("3D Front", os.path.join(args.render_dir, "front.png")),
        ("3D Side", os.path.join(args.render_dir, "side.png")),
        ("3D Back", os.path.join(args.render_dir, "back.png")),
        ("3D Quarter (45°)", os.path.join(args.render_dir, "quarter45.png")),
    ]

    tile = args.tile_size
    header_h = 44
    pad = 8
    total_w = len(panels) * tile + (len(panels) + 1) * pad
    total_h = header_h + tile + 2 * pad
    if args.title:
        total_h += 36

    sheet = Image.new("RGB", (total_w, total_h), (242, 242, 242))
    draw = ImageDraw.Draw(sheet)
    font = None
    title_font = None
    for fpath in (
        "/mnt/c/Windows/Fonts/malgunbd.ttf",
        "/usr/share/fonts/truetype/noto/NotoSansCJK-Bold.ttc",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
    ):
        if os.path.exists(fpath):
            try:
                font = ImageFont.truetype(fpath, 20)
                title_font = ImageFont.truetype(fpath, 22)
                break
            except Exception:
                pass
    if font is None:
        font = ImageFont.load_default()
        title_font = font

    y_off = pad
    if args.title:
        draw.text((pad, y_off + 4), args.title, fill=(30, 30, 30), font=title_font)
        y_off += 36

    for idx, (label, path) in enumerate(panels):
        x = pad + idx * (tile + pad)
        draw.text((x + 8, y_off + 8), label, fill=(30, 30, 30), font=font)
        img = fit_square(Image.open(path), tile)
        sheet.paste(img, (x, y_off + header_h))

    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    sheet.save(args.output)
    print(f"Saved comparison sheet: {args.output} ({total_w}x{total_h})")


if __name__ == "__main__":
    main()
