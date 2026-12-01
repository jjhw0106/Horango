#!/usr/bin/env python3
"""안티그래비티가 납품한 2D(art/final)를 유니티로 옮긴다. 아이콘 가장자리의 마젠타 번짐도 한 번 더 지운다.

    "/mnt/c/workspace/00. tools/crawler_venv/bin/python" tools/import_agy_art.py

  art/final/icons/<id>.png → unity/Assets/Game/Resources/Icons/<id>.png  (가방·제작 창 아이템 그림)
  art/final/ui/<id>.png    → unity/Assets/Game/Resources/UI/<id>.png     (창 테두리·칸·버튼)
콘셉트 아트(art/final/concept)는 참고용이라 옮기지 않는다.
"""
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
FINAL = ROOT / "art/final"
DST = ROOT / "unity/Assets/Game/Resources"


def despill(path_in: Path, path_out: Path):
    """반투명 가장자리에 남은 마젠타(빨강+파랑이 초록보다 훨씬 큰 색)를 지우거나 눌러 준다."""
    im = np.asarray(Image.open(path_in).convert("RGBA")).astype(np.float32)
    rgb, a = im[..., :3], im[..., 3]
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    magenta = np.minimum(r, b) - g  # 마젠타일수록 큼
    strong = (magenta > 60) & (a < 250)
    a[strong] = 0  # 거의 배경인 픽셀은 투명
    mild = (magenta > 15) & ~strong
    # 약한 번짐은 빨강·파랑을 초록 쪽으로 눌러 색을 되돌림
    k = np.clip(magenta / 120.0, 0, 1)[mild]
    rgb[..., 0][mild] -= (r[mild] - g[mild]) * k * 0.8
    rgb[..., 2][mild] -= (b[mild] - g[mild]) * k * 0.8
    out = np.dstack([np.clip(rgb, 0, 255), a]).astype(np.uint8)
    path_out.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(out, "RGBA").save(path_out)


def main():
    n = 0
    for sub, dst in (("icons", DST / "Icons"), ("ui", DST / "UI")):
        for f in sorted((FINAL / sub).glob("*.png")):
            despill(f, dst / f.name)
            n += 1
            print(f"{sub}/{f.name}")
    print(f"옮김 {n}개")


if __name__ == "__main__":
    main()
