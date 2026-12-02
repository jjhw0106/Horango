#!/usr/bin/env python3
"""외부 CC0 에셋 원본(00. tools/unity/_assets_download)에서 쓰는 것만 골라 유니티 프로젝트로 복사한다.

    python3 tools/import_assets.py

원본은 받은 그대로 두고(바이러스 검사 완료), 여기서는 복사만 한다. 출처·라이선스는 docs/LICENSES.md.
폴더 정리(2026-12-02, docs/model_workflow.md)에 맞춰 분류 폴더로 나눠 넣는다:
  characters/ creatures/ environment/{trees,rocks,plants,grass,ground,textures}/ buildings/
  equipment/{weapons,armor,textures}/ props/
.gltf 는 텍스처를 같은 분류의 textures/ 폴더에서 읽도록 그림 경로(uri)를 고쳐 넣는다.
새 파일을 넣었으면 모델 목록(Resources/Data/model_catalog.json)에 항목을 추가하고 tools/unity.sh check-models.
"""
import re
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = Path("/mnt/c/workspace/00. tools/unity/_assets_download")
DST = ROOT / "unity/Assets/Game/Resources/Models"

KAYKIT = SRC / "kaykit-adventurers/KayKit-Character-Pack-Adventures-1.0-main/addons/kaykit_character_pack_adventures"
NATURE = SRC / "quaternius-nature-megakit/glTF"
KENNEY = SRC / "kenney/survival-kit/Models/GLB format"

URI = re.compile(r'("uri"\s*:\s*")([^"/]+\.(?:png|jpg|jpeg))(")')


def nature_folder(stem):
    """Quaternius 자연 모델 이름 → environment 아래 하위 폴더."""
    if re.match(r"(CommonTree|Pine|TwistedTree|DeadTree)_", stem):
        return "trees"
    if re.match(r"(Rock_Medium|Pebble_)", stem):
        return "rocks"
    if stem.startswith("Grass_"):
        return "grass"
    if re.match(r"(RockPath_|Petal_)", stem):
        return "ground"
    return "plants"


def copy(src, dst, tex_prefix=None):
    """복사. .gltf 면 그림 경로 앞에 tex_prefix 를 붙인다. 내용이 같으면 건드리지 않음(유니티가 다시 가져오지 않게)."""
    dst.parent.mkdir(parents=True, exist_ok=True)
    if src.suffix == ".gltf" and tex_prefix:
        with open(src, encoding="utf-8", newline="") as fh:
            text = URI.sub(lambda m: m.group(1) + tex_prefix + m.group(2) + m.group(3), fh.read())
        old = None
        if dst.exists():
            with open(dst, encoding="utf-8", newline="") as fh:
                old = fh.read()
        if old != text:
            with open(dst, "w", encoding="utf-8", newline="") as fh:
                fh.write(text)
    elif not dst.exists() or dst.stat().st_size != src.stat().st_size:
        shutil.copy2(src, dst)


def main():
    n = 0
    # Quaternius Stylized Nature MegaKit (무료판 68종) — 텍스처는 environment/textures 하나에 모은다
    for f in sorted(NATURE.glob("*")):
        if f.suffix == ".png":
            copy(f, DST / "environment/textures" / f.name)
        elif f.suffix in (".gltf", ".bin"):
            copy(f, DST / "environment" / nature_folder(f.stem) / f.name, "../textures/")
        else:
            continue
        n += 1
    # KayKit Adventurers — 사람 캐릭터(동작 76개 포함, 텍스처 내장)
    for name in ("Barbarian.glb", "Knight.glb"):
        copy(KAYKIT / "Characters/gltf" / name, DST / "characters" / name)
        n += 1
    # KayKit 손에 드는 장비 — 무기·방패는 equipment, 술잔은 props. 텍스처는 equipment/textures (술잔은 props/textures)
    for f in sorted((KAYKIT / "Textures").glob("*.png")):
        copy(f, DST / "equipment/textures" / f.name)
        n += 1
    copy(KAYKIT / "Textures/barbarian_texture.png", DST / "props/textures/barbarian_texture.png")
    for stem, folder in [("axe_1handed", "equipment/weapons"), ("axe_2handed", "equipment/weapons"), ("dagger", "equipment/weapons"),
                         ("sword_1handed", "equipment/weapons"), ("shield_round", "equipment/armor"),
                         ("shield_round_barbarian", "equipment/armor"), ("mug_full", "props")]:
        prefix = "textures/" if folder == "props" else "../textures/"
        for ext in (".gltf", ".bin"):
            copy(KAYKIT / "Assets/gltf" / (stem + ext), DST / folder / (stem + ext), prefix)
            n += 1
    # Quaternius Animated Dinosaurs
    for f in sorted((SRC / "quaternius-dinosaurs").glob("*.glb")):
        copy(f, DST / "creatures" / f.name)
        n += 1
    # Kenney Survival Kit — 기지 건물. glb가 Textures/colormap.png 를 바깥에서 읽는다 (같은 모양 그대로)
    for name in ("workbench.glb", "workbench-anvil.glb", "chest.glb", "fence-fortified.glb", "fence.glb", "campfire-pit.glb"):
        copy(KENNEY / name, DST / "buildings" / name)
        n += 1
    copy(KENNEY / "Textures/colormap.png", DST / "buildings/Textures/colormap.png")
    n += 1
    print(f"합계 {n}개 → {DST.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
