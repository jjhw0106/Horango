"""Compose Stage 2 comparison sheet and 6-pose animation check sheet using Pillow."""

import argparse
import os
from PIL import Image, ImageDraw, ImageFont


POSES = [
    ("Idle", "Idle (대기)"),
    ("Walking_A", "Walking_A (걷기)"),
    ("Running_B", "Running_B (달리기)"),
    ("1H_Melee_Attack_Chop", "1H_Melee_Attack_Chop (공격)"),
    ("Dodge_Forward", "Dodge_Forward (대쉬)"),
    ("Jump_Idle", "Jump_Idle (구르기 자세)"),
]


def load_font(size: int):
    for p in (
        "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
    ):
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()


def fit_tile(path: str, w: int, h: int, bg=(210, 214, 218)) -> Image.Image:
    im = Image.open(path).convert("RGB")
    im.thumbnail((w, h), Image.Resampling.LANCZOS)
    canvas = Image.new("RGB", (w, h), bg)
    ox = (w - im.width) // 2
    oy = (h - im.height) // 2
    canvas.paste(im, (ox, oy))
    return canvas


def build_compare_sheet(render_dir: str, concept_path: str, out_path: str, title: str):
    tile = 420
    pad = 12
    lbl_h = 34
    hdr_h = 46

    panels = [
        (concept_path, "Concept Art"),
        (os.path.join(render_dir, "compare_old_front.png"), "Current Survivor (Front)"),
        (os.path.join(render_dir, "compare_old_q50.png"), "Current Survivor (50 deg)"),
        (os.path.join(render_dir, "compare_new_front.png"), "New Tiby SD (Front)"),
        (os.path.join(render_dir, "compare_new_side.png"), "New Tiby SD (Side)"),
        (os.path.join(render_dir, "compare_new_q50.png"), "New Tiby SD (50 deg Game)"),
        (os.path.join(render_dir, "compare_new_q35.png"), "New Tiby SD (35 deg)"),
    ]
    panels = [(p, l) for p, l in panels if os.path.exists(p)]

    n = len(panels)
    W = pad + n * (tile + pad)
    H = hdr_h + lbl_h + tile + pad * 2
    canvas = Image.new("RGB", (W, H), (34, 38, 44))
    draw = ImageDraw.Draw(canvas)
    f_hdr = load_font(22)
    f_lbl = load_font(16)
    draw.text((pad, 10), title, fill=(245, 247, 250), font=f_hdr)

    for i, (p, lbl) in enumerate(panels):
        x = pad + i * (tile + pad)
        y_lbl = hdr_h
        y_img = hdr_h + lbl_h
        is_new = "New Tiby" in lbl
        fill_lbl = (130, 235, 165) if is_new else (220, 224, 230)
        draw.text((x + 6, y_lbl + 6), lbl, fill=fill_lbl, font=f_lbl)
        t = fit_tile(p, tile, tile)
        canvas.paste(t, (x, y_img))
        if is_new:
            draw.rectangle([x, y_img, x + tile - 1, y_img + tile - 1], outline=(100, 220, 145), width=2)

    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    canvas.save(out_path)
    print(f"Saved compare sheet: {out_path} ({W}x{H})")


def build_pose_sheet(render_dir: str, out_path: str, title: str):
    tile = 360
    pad = 12
    lbl_h = 30
    hdr_h = 46

    # 3 rows x 4 cols (2 poses per row: each pose = Front + Side)
    cols = 4
    rows = 3
    W = pad + cols * (tile + pad)
    H = hdr_h + rows * (lbl_h + tile + pad) + pad
    canvas = Image.new("RGB", (W, H), (34, 38, 44))
    draw = ImageDraw.Draw(canvas)
    f_hdr = load_font(22)
    f_lbl = load_font(15)
    draw.text((pad, 10), title, fill=(245, 247, 250), font=f_hdr)

    for idx, (pname, _) in enumerate(POSES):
        r = idx // 2
        c0 = (idx % 2) * 2
        y_lbl = hdr_h + r * (lbl_h + tile + pad)
        y_img = y_lbl + lbl_h
        for j, view in enumerate(("front", "side")):
            x = pad + (c0 + j) * (tile + pad)
            fpath = os.path.join(render_dir, f"pose_{idx:02d}_{pname}_{view}.png")
            lbl = f"{pname} ({view.capitalize()})"
            draw.text((x + 6, y_lbl + 5), lbl, fill=(230, 234, 240), font=f_lbl)
            if os.path.exists(fpath):
                canvas.paste(fit_tile(fpath, tile, tile), (x, y_img))

    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    canvas.save(out_path)
    print(f"Saved pose sheet: {out_path} ({W}x{H})")


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--render-dir", required=True)
    p.add_argument("--concept", required=True)
    p.add_argument("--out-compare", required=True)
    p.add_argument("--out-poses", required=True)
    p.add_argument("--title-prefix", default="Stage 2 Tiby SD Male")
    args = p.parse_args()

    build_compare_sheet(
        args.render_dir,
        args.concept,
        args.out_compare,
        f"{args.title_prefix} — Concept vs Current Survivor_Male_V1 vs New Tiby SD (41-bone Barbarian)",
    )
    build_pose_sheet(
        args.render_dir,
        args.out_poses,
        f"{args.title_prefix} — Animation Pose Check (6 Key Poses, Mid-Frame, 1H_Axe Visible)",
    )


if __name__ == "__main__":
    main()
