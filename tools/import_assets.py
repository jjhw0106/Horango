#!/usr/bin/env python3
"""외부 CC0 에셋 원본(00. tools/unity/_assets_download)에서 쓰는 것만 골라 유니티 프로젝트로 복사한다.

    python3 tools/import_assets.py

원본은 받은 그대로 두고(바이러스 검사 완료), 여기서는 복사만 한다. 출처·라이선스는 docs/LICENSES.md.
"""
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = Path("/mnt/c/workspace/00. tools/unity/_assets_download")
DST = ROOT / "unity/Assets/Game/Resources/Models"

KAYKIT = SRC / "kaykit-adventurers/KayKit-Character-Pack-Adventures-1.0-main/addons/kaykit_character_pack_adventures"

# (원본 폴더, 대상 폴더, 고를 파일 패턴들)
JOBS = [
    # Quaternius Stylized Nature MegaKit (무료판 68종) — glTF는 .gltf + .bin + 텍스처 png를 같은 폴더에 둬야 한다
    (SRC / "quaternius-nature-megakit/glTF", DST / "nature", ["*.gltf", "*.bin", "*.png"]),
    # KayKit Adventurers — 사람 캐릭터(동작 76개 포함)와 손에 드는 장비
    (KAYKIT / "Characters/gltf", DST / "chars", ["Barbarian.glb", "Knight.glb"]),
    (KAYKIT / "Assets/gltf", DST / "gear", ["axe_1handed.*", "axe_2handed.*", "dagger.*", "sword_1handed.*",
                                            "shield_round_barbarian.*", "shield_round.*", "mug_full.*"]),
    (KAYKIT / "Textures", DST / "gear", ["*.png"]),
    # Quaternius Animated Dinosaurs
    (SRC / "quaternius-dinosaurs", DST / "dinos", ["*.glb"]),
    # Kenney Survival Kit — 기지 건물(작업대·모루·상자·울타리). glb가 Textures/colormap.png 를 바깥에서 읽는다
    (SRC / "kenney/survival-kit/Models/GLB format", DST / "build", ["workbench.glb", "workbench-anvil.glb", "chest.glb",
                                                                   "fence-fortified.glb", "fence.glb", "campfire-pit.glb"]),
    (SRC / "kenney/survival-kit/Models/GLB format/Textures", DST / "build/Textures", ["colormap.png"]),
]


def main():
    total = 0
    for src, dst, patterns in JOBS:
        dst.mkdir(parents=True, exist_ok=True)
        n = 0
        for pat in patterns:
            for f in sorted(src.glob(pat)):
                target = dst / f.name
                if not target.exists() or target.stat().st_size != f.stat().st_size:
                    shutil.copy2(f, target)
                n += 1
        print(f"{dst.relative_to(ROOT)}: {n}개")
        total += n
    print(f"합계 {total}개")


if __name__ == "__main__":
    main()
