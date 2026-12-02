#!/usr/bin/env python3
"""모델 점검 결과(report.json)와 썸네일로 분류별 '모아 보기' 그림을 만든다.

    "/mnt/c/workspace/00. tools/crawler_venv/bin/python" tools/model_sheets.py [프로젝트 루트]

tools/unity.sh check-models 가 끝에 알아서 부른다 (Pillow 필요).
결과: unity/Build/model_check/sheet_<분류>.png — 칸마다 썸네일 + 한글 이름 + id.
테두리 색: 빨강 = 문제, 주황 = 경고, 회색 글씨 = 게임에서 안 씀, 파랑 점 = 기준 사진과 달라짐.
"""
import json
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parent.parent
OUT = ROOT / "unity/Build/model_check"
THUMBS = ROOT / "asset_board/thumbs"
FONTS = ROOT / "unity/Assets/Game/Resources/Fonts"

CELL = 192          # 썸네일 크기
LABEL = 44          # 이름표 높이
PAD = 10
COLS = 8
BG = (243, 243, 240)
CHECK = (230, 230, 226)


def font(bold, size):
    try:
        return ImageFont.truetype(str(FONTS / ("NanumGothic-Bold.ttf" if bold else "NanumGothic-Regular.ttf")), size)
    except OSError:
        return ImageFont.load_default()


def checker(w, h, step=12):
    img = Image.new("RGB", (w, h), BG)
    d = ImageDraw.Draw(img)
    for y in range(0, h, step):
        for x in range((y // step) % 2 * step, w, step * 2):
            d.rectangle([x, y, x + step - 1, y + step - 1], fill=CHECK)
    return img


def fit_text(draw, text, fnt, width):
    if draw.textlength(text, font=fnt) <= width:
        return text
    while text and draw.textlength(text + "…", font=fnt) > width:
        text = text[:-1]
    return text + "…"


def sheet(cat_key, cat_name, models):
    rows = (len(models) + COLS - 1) // COLS
    head = 52
    w = PAD + COLS * (CELL + PAD)
    h = head + rows * (CELL + LABEL + PAD) + PAD
    img = Image.new("RGB", (w, h), (255, 255, 255))
    d = ImageDraw.Draw(img)
    probs = sum(1 for m in models if m["problems"])
    d.text((PAD, 14), f"{cat_name} ({cat_key}) · {len(models)}개 · 문제 {probs}", font=font(True, 22), fill=(30, 30, 30))
    f_name, f_id = font(True, 14), font(False, 11)
    tile = checker(CELL, CELL)
    for i, m in enumerate(models):
        x = PAD + (i % COLS) * (CELL + PAD)
        y = head + (i // COLS) * (CELL + LABEL + PAD)
        img.paste(tile, (x, y))
        p = THUMBS / f"{m['id']}.png"
        if p.exists():
            th = Image.open(p).convert("RGBA").resize((CELL, CELL), Image.LANCZOS)
            img.paste(th, (x, y), th)
        else:
            d.text((x + 10, y + CELL // 2 - 8), "사진 없음", font=f_name, fill=(160, 40, 40))
        color = (210, 40, 40) if m["problems"] else (235, 150, 30) if m["warnings"] else (205, 205, 200)
        d.rectangle([x - 1, y - 1, x + CELL, y + CELL + LABEL], outline=color, width=3 if color != (205, 205, 200) else 1)
        if m.get("thumb_changed"):
            d.ellipse([x + CELL - 18, y + 6, x + CELL - 6, y + 18], fill=(40, 110, 230))
        name = m["name_ko"] + ("" if m["used"] else " (안 씀)")
        d.text((x + 5, y + CELL + 5), fit_text(d, name, f_name, CELL - 10), font=f_name,
               fill=(25, 25, 25) if m["used"] else (140, 140, 140))
        d.text((x + 5, y + CELL + 25), fit_text(d, m["id"], f_id, CELL - 10), font=f_id, fill=(110, 110, 110))
    path = OUT / f"sheet_{cat_key}.png"
    img.save(path)
    return path


def main():
    report = json.loads((OUT / "report.json").read_text(encoding="utf-8"))
    cats = report.get("categories") or {}
    made = []
    for key, name in cats.items():
        models = [m for m in report["models"] if m["category"] == key]
        if models:
            made.append(sheet(key, name, models))
    print("[sheets] 모아 보기 %d장: %s" % (len(made), ", ".join(p.name for p in made)))


if __name__ == "__main__":
    main()
