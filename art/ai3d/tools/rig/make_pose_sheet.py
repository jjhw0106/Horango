"""
Stitch 16 pose renders (8 poses x Front & Side) into a 4x4 labeled overview PNG and remove temp dir.

Usage:
    python3 make_pose_sheet.py \
        --temp-dir /tmp/horango_rig_poses \
        --output path/to/survivor_male_v1_poses.png \
        --title "survivor_male_v1_rigged — 8 Poses (Front & Side, EEVEE)"
"""

import argparse
import os
import shutil
from PIL import Image, ImageDraw, ImageFont


POSES = [
    "Idle",
    "Walking_A",
    "Running_B",
    "1H_Melee_Attack_Chop",
    "Dodge_Forward",
    "Jump_Idle",
    "PickUp",
    "Death_A",
]


def load_fonts():
    for fpath in (
        "/mnt/c/Windows/Fonts/malgunbd.ttf",
        "/usr/share/fonts/truetype/noto/NotoSansCJK-Bold.ttc",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
    ):
        if os.path.exists(fpath):
            try:
                return ImageFont.truetype(fpath, 18), ImageFont.truetype(fpath, 24)
            except Exception:
                pass
    f = ImageFont.load_default()
    return f, f


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--temp-dir", required=True)
    p.add_argument("--output", required=True)
    p.add_argument("--tile-size", type=int, default=420)
    p.add_argument("--title", default="8 Poses (Front & Side, EEVEE)")
    p.add_argument("--keep-temp", action="store_true")
    args = p.parse_args()

    tile = args.tile_size
    pad = 8
    label_h = 34
    title_h = 44
    cols = 4  # 2 poses per row (Front | Side | Front | Side)
    rows = 4

    w = cols * tile + (cols + 1) * pad
    h = title_h + rows * (label_h + tile + pad) + pad
    sheet = Image.new("RGB", (w, h), (242, 242, 242))
    draw = ImageDraw.Draw(sheet)
    font, title_font = load_fonts()

    draw.text((pad, 10), args.title, fill=(25, 25, 25), font=title_font)

    for idx, pose in enumerate(POSES):
        r = idx // 2
        c_pair = (idx % 2) * 2
        y_top = title_h + r * (label_h + tile + pad)
        for v_off, vname, vlabel in ((0, "front", "Front"), (1, "side", "Side (R)")):
            col = c_pair + v_off
            x = pad + col * (tile + pad)
            draw.text((x + 6, y_top + 6), f"{pose} ({vlabel})", fill=(30, 30, 30), font=font)
            png_path = os.path.join(args.temp_dir, f"{idx:02d}_{pose}_{vname}.png")
            img = Image.open(png_path).convert("RGB").resize((tile, tile), Image.Resampling.LANCZOS)
            sheet.paste(img, (x, y_top + label_h))

    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    sheet.save(args.output)
    print(f"Saved pose sheet: {args.output} ({w}x{h})")

    if not args.keep_temp and os.path.isdir(args.temp_dir):
        shutil.rmtree(args.temp_dir, ignore_errors=True)


if __name__ == "__main__":
    main()
