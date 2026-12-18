#!/usr/bin/env python3
"""6000 PC 납품(장비 glb)을 게임에 가져온다.

  python3 tools/import_ai3d.py [--ref origin/ai3d-equipment-a2] [--include id,id] [--dry]

- <ref>:art/ai3d/equipment/<id>/<id>.glb 를 Resources/Models/equipment/ai3d/<id>.glb 로 복사(내용이 다를 때만)
- model_catalog.json 에 equipment.<id> 줄이 없으면 끝에 끼워 넣는다(글 그대로 끼움 — 파일 모양 유지)
- 지표(_metrics.json)가 없거나 WIP_*.md 에 이름이 적힌 것은 건너뛴다(--include 로 강제)
"""
import argparse, json, os, re, subprocess, sys, datetime

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = "art/ai3d/equipment"
DST = "unity/Assets/Game/Resources/Models/equipment/ai3d"
CAT = "unity/Assets/Game/Resources/Data/model_catalog.json"
DATA = "unity/Assets/Game/Resources/Data/game_data.json"


def git(*a, binary=False):
    r = subprocess.run(["git", "-C", ROOT, *a], capture_output=True)
    if r.returncode != 0:
        return None
    return r.stdout if binary else r.stdout.decode("utf-8", "replace")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--ref", default="origin/ai3d-equipment-a2")
    ap.add_argument("--include", default="")
    ap.add_argument("--dry", action="store_true")
    a = ap.parse_args()
    force = set(x for x in a.include.split(",") if x)

    names = (git("ls-tree", "-r", "--name-only", a.ref, SRC) or "").splitlines()
    ids = sorted({n.split("/")[3] for n in names if n.endswith(".glb") and n.split("/")[3] + ".glb" == n.split("/")[-1]})
    wip = "".join(git("show", f"{a.ref}:{n}") or "" for n in names if "/WIP_" in n)
    s = re.sub(r"^\s*//.*$", "", open(os.path.join(ROOT, DATA), encoding="utf-8").read(), flags=re.M)
    items = {i["Id"]: i for i in json.loads(s)["Items"]}
    cat = open(os.path.join(ROOT, CAT), encoding="utf-8").read()
    today = datetime.date.today().isoformat()
    commit = (git("rev-parse", "--short", a.ref) or "").strip()

    for i in ids:
        has_metrics = f"{SRC}/{i}/{i}_metrics.json" in names
        if i not in force and (not has_metrics or i in wip):
            print(f"건너뜀  {i}  (미검증 — 지표 없음 또는 WIP 목록)")
            continue
        if i not in items:
            print(f"건너뜀  {i}  (game_data 에 없는 아이템)")
            continue
        blob = git("show", f"{a.ref}:{SRC}/{i}/{i}.glb", binary=True)
        dst = os.path.join(ROOT, DST, i + ".glb")
        same = os.path.exists(dst) and open(dst, "rb").read() == blob
        new_cat = f'"id": "equipment.{i}"' not in cat
        if same and not new_cat:
            continue
        print(f"{'새로' if new_cat else '교체'}    {i}  ({len(blob)//1024} KB)")
        if a.dry:
            continue
        if not same:
            open(dst, "wb").write(blob)
        if new_cat:
            slot = items[i].get("Slot", "Weapon")
            worn = slot in ("Head", "Body")
            attach = "armature" if worn else ("handslot.l" if slot == "Offhand" else "handslot.r")
            block = f''',
    {{
      "id": "equipment.{i}",
      "category": "equipment",
      "sub": "ai3d",
      "group": "",
      "name_ko": "{items[i]['Name']}",
      "path": "equipment/ai3d/{i}",
      "size_m": {{}},
      "rigged": {"true" if worn else "false"},
      "anims": [],
      "attach": ["{attach}"],
      "source": "원화 → TRELLIS.2(MIT), 모델링PC {a.ref.split('/')[-1]} {commit}(art/ai3d/equipment)",
      "used_by": ["Items:{i}"],
      "notes": "{today} 들여옴(import_ai3d.py)"
    }}'''
            tail = "\n  ]\n}"
            assert cat.rstrip().endswith(tail.strip()) and cat.count(tail) == 1, "목록 끝 모양이 예상과 다름"
            cat = cat.replace(tail, block + tail)
    if not a.dry:
        open(os.path.join(ROOT, CAT), "w", encoding="utf-8").write(cat)


if __name__ == "__main__":
    main()
