#!/usr/bin/env python3
"""장비 원화(회색 배경 정면 그림)로 가방 아이콘(투명 256×256)을 만든다.

    "/mnt/c/workspace/00. tools/crawler_venv/bin/python" tools/make_equipment_icons.py [id ...] [--src <conceptArt/equipment 폴더>] [--sheet 확인.png]

  <src>/<id>/<id>_front.png  (원화, 배경 연한 회색 약 #DDDDDB)
    ① 오른쪽 아래 제미나이 ✦ 표시가 있는 모서리는 배경색으로 덮는다 (물건은 가운데에 있어 안 닿음).
    ② 네 모서리에서 잰 배경색과의 차이로 투명도를 정하고, 가장자리 색에서 배경을 빼 준다(회색 테두리 안 남게).
    ③ 물건만 잘라(가늘고 긴 것은 대각선으로 눕혀) 256×256 가운데에(여백 PAD), 투명한 칸은 물건 평균색으로 채워 유니티에서 테두리가 검게 안 보이게.
    → unity/Assets/Game/Resources/Icons/<id>.png  (게임 아이템 id 와 같은 폴더 이름만)
  원본 폴더 기본값은 저장소의 conceptArt/equipment. 원화가 git 밖(원본 폴더)에만 있으면 --src 로 준다.
"""
import json
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GAME_DATA = os.path.join(ROOT, "unity", "Assets", "Game", "Resources", "Data", "game_data.json")
OUT = os.path.join(ROOT, "unity", "Assets", "Game", "Resources", "Icons")
SIZE, PAD = 256, 10
T0, T1 = 8.0, 34.0   # 배경과의 색 차이: T0 이하 = 투명, T1 이상 = 불투명


def make(src_png):
    im = np.asarray(Image.open(src_png).convert("RGB")).astype(np.float32)
    h, w, _ = im.shape
    k = max(8, min(h, w) // 40)
    corners = np.concatenate([im[:k, :k].reshape(-1, 3), im[:k, -k:].reshape(-1, 3), im[-k:, :k].reshape(-1, 3)])
    bg = np.median(corners, axis=0)
    # ① ✦ 표시 자리(오른쪽 아래 12%)는 배경으로
    im[int(h * 0.88):, int(w * 0.88):] = bg
    # ② 투명도 + 배경 빼기
    diff = np.abs(im - bg).max(axis=2)
    a = np.clip((diff - T0) / (T1 - T0), 0, 1)
    safe = np.maximum(a, 1e-3)[..., None]
    rgb = np.clip((im - (1 - a[..., None]) * bg) / safe, 0, 255)
    ys, xs = np.where(a > 0.15)
    if len(xs) == 0:
        raise ValueError("물건을 못 찾음")
    x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
    rgba = np.dstack([rgb, a * 255])[y0:y1, x0:x1]
    obj = Image.fromarray(rgba.astype(np.uint8), "RGBA")
    # 가늘고 긴 것(창·활·검)은 대각선으로 눕혀 칸을 채운다
    if obj.height > obj.width * 2.2:
        obj = obj.rotate(-45, resample=Image.BICUBIC, expand=True)
        bb = obj.getchannel("A").point(lambda v: 255 if v > 38 else 0).getbbox()
        if bb: obj = obj.crop(bb)
    # ③ 256 가운데에
    s = (SIZE - 2 * PAD) / max(obj.width, obj.height)
    obj = obj.resize((max(1, round(obj.width * s)), max(1, round(obj.height * s))), Image.LANCZOS)
    arr = np.asarray(obj).astype(np.float32)
    mean = (arr[..., :3] * arr[..., 3:4]).sum((0, 1)) / max(1.0, arr[..., 3].sum())
    canvas = np.zeros((SIZE, SIZE, 4), np.float32)
    canvas[..., :3] = mean
    ox, oy = (SIZE - obj.width) // 2, (SIZE - obj.height) // 2
    al = arr[..., 3:4] / 255
    canvas[oy:oy + obj.height, ox:ox + obj.width, :3] = arr[..., :3] * al + mean * (1 - al)
    canvas[oy:oy + obj.height, ox:ox + obj.width, 3] = arr[..., 3]
    return Image.fromarray(np.clip(canvas, 0, 255).astype(np.uint8), "RGBA")


def main(argv):
    src = os.path.join(ROOT, "conceptArt", "equipment")
    sheet = None
    ids = []
    i = 0
    while i < len(argv):
        if argv[i] == "--src": src = argv[i + 1]; i += 2
        elif argv[i] == "--sheet": sheet = argv[i + 1]; i += 2
        else: ids.append(argv[i]); i += 1
    items = {it["Id"] for it in json.load(open(GAME_DATA, encoding="utf-8"))["Items"]}
    if not ids:
        ids = sorted(d for d in os.listdir(src) if os.path.isdir(os.path.join(src, d)) and d in items)
    made = []
    for id_ in ids:
        png = os.path.join(src, id_, id_ + "_front.png")
        if id_ not in items or not os.path.exists(png):
            print("건너뜀:", id_, "(게임 아이템 아님)" if id_ not in items else "(원화 없음)")
            continue
        icon = make(png)
        icon.save(os.path.join(OUT, id_ + ".png"))
        made.append((id_, icon))
        print("아이콘:", id_)
    if sheet and made:
        cols = 9
        rows = (len(made) + cols - 1) // cols
        bgc = Image.new("RGBA", (cols * 140, rows * 140), (60, 45, 35, 255))
        for n, (_, icon) in enumerate(made):
            bgc.alpha_composite(icon.resize((128, 128)), ((n % cols) * 140 + 6, (n // cols) * 140 + 6))
        bgc.save(sheet)
    print(len(made), "개")


if __name__ == "__main__":
    main(sys.argv[1:])
