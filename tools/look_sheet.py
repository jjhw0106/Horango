"""
화면 실험 비교 시트: tools/unity.sh look 이 찍은 unity/Build/look/*.png 를 한 장씩 모은다.
    "/mnt/c/workspace/00. tools/crawler_venv/bin/python" tools/look_sheet.py unity/Build/look
결과: sheet_pc.png(카메라 A·B·C × 툰 끔·캐릭터·전부), sheet_phone.png(같은 표, 휴대폰 세로), sheet_close.png(가까이)
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

FONTS = Path(__file__).resolve().parent.parent / "unity/Assets/Game/Resources/Fonts"
VIEWS = [("A", "A 지금 50°·21m"), ("B", "B 40°·17m"), ("C", "C 35°·15m")]
MODES = [("off", "툰 끔 (지금)"), ("actors", "캐릭터·공룡·무기만 툰"), ("all", "배경까지 툰")]
BG = (32, 32, 34)
FG = (240, 240, 235)


def font(size, bold=True):
    try:
        return ImageFont.truetype(str(FONTS / ("NanumGothic-Bold.ttf" if bold else "NanumGothic-Regular.ttf")), size)
    except OSError:
        return ImageFont.load_default()


def grid(folder: Path, prefix: str, cell_w: int, cell_h: int, out: Path, title: str):
    head_w, head_h, pad = 190, 46, 8
    W = head_w + len(MODES) * (cell_w + pad) + pad
    H = 60 + head_h + len(VIEWS) * (cell_h + pad) + pad
    sheet = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(sheet)
    d.text((pad + 4, 14), title, font=font(26), fill=FG)
    for c, (_, label) in enumerate(MODES):
        d.text((head_w + pad + c * (cell_w + pad) + 6, 60 + 10), label, font=font(22), fill=FG)
    for r, (v, vlabel) in enumerate(VIEWS):
        y = 60 + head_h + pad + r * (cell_h + pad)
        d.text((pad + 4, y + cell_h // 2 - 14), vlabel, font=font(20), fill=FG)
        for c, (m, _) in enumerate(MODES):
            p = folder / f"{prefix}_{v}_{m}.png"
            x = head_w + pad + c * (cell_w + pad)
            if p.exists():
                sheet.paste(Image.open(p).convert("RGB").resize((cell_w, cell_h), Image.LANCZOS), (x, y))
            else:
                d.text((x + 10, y + 10), "사진 없음", font=font(18), fill=(230, 90, 90))
    sheet.save(out)
    print("[look]", out)


def close_row(folder: Path, out: Path):
    size, pad = 640, 8
    W = len(MODES) * (size + pad) + pad
    sheet = Image.new("RGB", (W, size + 60 + pad), BG)
    d = ImageDraw.Draw(sheet)
    for c, (m, label) in enumerate(MODES):
        x = pad + c * (size + pad)
        d.text((x + 6, 16), label, font=font(24), fill=FG)
        p = folder / f"close_{m}.png"
        if p.exists():
            sheet.paste(Image.open(p).convert("RGB").resize((size, size), Image.LANCZOS), (x, 60))
    sheet.save(out)
    print("[look]", out)


def main():
    folder = Path(sys.argv[1] if len(sys.argv) > 1 else "unity/Build/look")
    grid(folder, "pc", 640, 360, folder / "sheet_pc.png", "PC 화면 (16:9) — 카메라 3안 × 툰 3단계")
    grid(folder, "phone", 300, 650, folder / "sheet_phone.png", "휴대폰 세로 — 카메라 3안 × 툰 3단계")
    close_row(folder, folder / "sheet_close.png")


if __name__ == "__main__":
    main()
