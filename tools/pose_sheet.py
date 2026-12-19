#!/usr/bin/env python3
"""자세 사진(tools/unity.sh pose-shots)을 한 장으로 모은다: 가로 = 동작, 세로 = 방향(뒤·왼쪽·앞·오른쪽).
   pose_sheet.py <unity/Build/pose 폴더> <이름(tag)> [<이름2> …]  →  sheet_<이름>.png  (이름을 둘 주면 위아래로 나란히 = 전후 비교)"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw

POSES = ["Idle", "Walking_A", "Running_A", "Running_B", "Blocking", "Block_Hit", "Block_Attack", "1H_Melee_Attack_Chop"]
SIDES = ["back", "left", "front", "right"]


def main():
    folder = Path(sys.argv[1])
    for tag in sys.argv[2:]:
        first = Image.open(folder / f"{tag}_{POSES[0]}_{SIDES[0]}.png")
        w, h = first.size
        sheet = Image.new("RGB", (w * len(POSES), (h + 18) * len(SIDES)), (20, 20, 24))
        draw = ImageDraw.Draw(sheet)
        for r, side in enumerate(SIDES):
            for c, pose in enumerate(POSES):
                f = folder / f"{tag}_{pose}_{side}.png"
                if f.exists():
                    sheet.paste(Image.open(f), (c * w, r * (h + 18) + 18))
                draw.text((c * w + 4, r * (h + 18) + 3), f"{tag} {pose} / {side}", fill=(230, 230, 230))
        out = folder / f"sheet_{tag}.png"
        sheet.save(out)
        print(out)


if __name__ == "__main__":
    main()
