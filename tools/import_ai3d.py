#!/usr/bin/env python3
"""6000 PC 납품(장비·몬스터·건물·소품 glb)을 게임에 가져온다.

  python3 tools/import_ai3d.py [--ref origin/ai3d-equipment-a2] [--include id,id] [--exclude id,id] [--dry]

- <ref>:art/ai3d/equipment/<id>/<id>.glb 를 Resources/Models/equipment/ai3d/<id>.glb 로 복사(내용이 다를 때만)
- model_catalog.json 에 equipment.<id> 줄이 없으면 끝에 끼워 넣는다(글 그대로 끼움 — 파일 모양 유지)
- 지표(_metrics.json)가 없거나 WIP_*.md 에 이름이 적힌 것은 건너뛴다(--include 로 강제)
- 몬스터·건물·소품(art/ai3d/creatures|buildings|props)은 <종류>.<id> 로 넣는다. 크기(size_m)·쓰는 곳(used_by)은 넣은 뒤 손으로 채운다.
- game_data 아이템이 아닌 장비(보스 무기 등)는 --include 로 이름을 적어야 들어온다.
- 끝나면 tools/shrink_textures.py 가 이어서 돈다(glb 안 텍스처를 꺼내 빌드에서 압축되게).
"""
import argparse, json, os, re, subprocess, sys, datetime

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import shrink_textures

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
KINDS = ("equipment", "creatures", "buildings", "props", "effects")
MODELS = "unity/Assets/Game/Resources/Models"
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
    ap.add_argument("--exclude", default="", help="가져오지 않을 id(쉼표) — 이쪽에서 다듬은 모델을 원본으로 덮지 않게")
    ap.add_argument("--dry", action="store_true")
    a = ap.parse_args()
    force = set(x for x in a.include.split(",") if x)
    skip = set(x for x in a.exclude.split(",") if x)

    s = re.sub(r"^\s*//.*$", "", open(os.path.join(ROOT, DATA), encoding="utf-8").read(), flags=re.M)
    data = json.loads(s)
    items = {i["Id"]: i for i in data["Items"]}
    cat = open(os.path.join(ROOT, CAT), encoding="utf-8").read()
    today = datetime.date.today().isoformat()
    commit = (git("rev-parse", "--short", a.ref) or "").strip()
    human_anims = json.dumps(next(m for m in json.loads(cat)["models"] if m["id"] == "characters.barbarian")["anims"])

    for kind in KINDS:
        SRC = f"art/ai3d/{kind}"
        names = (git("ls-tree", "-r", "--name-only", a.ref, SRC) or "").splitlines()
        ids = sorted({n.split("/")[3] for n in names if n.endswith(".glb") and n.split("/")[3] + ".glb" == n.split("/")[-1]})
        wip = "".join(git("show", f"{a.ref}:{n}") or "" for n in names if "/WIP_" in n)
        for i in ids:
            if i in skip: continue
            has_metrics = f"{SRC}/{i}/{i}_metrics.json" in names
            if i not in force and (not has_metrics or i in wip):
                print(f"건너뜀  {kind}.{i}  (미검증 — 지표 없음 또는 WIP 목록)")
                continue
            if kind == "equipment" and i not in items and i not in force:
                print(f"건너뜀  {kind}.{i}  (game_data 에 없는 아이템 — 쓰려면 --include)")
                continue
            blob = git("show", f"{a.ref}:{SRC}/{i}/{i}.glb", binary=True)
            dst = os.path.join(ROOT, MODELS, kind, "ai3d", i + ".glb")
            same = shrink_textures.same_as_source(blob, dst)   # 텍스처를 꺼낸 뒤의 모습과도 견준다
            new_cat = f'"id": "{kind}.{i}"' not in cat
            if same and not new_cat:
                continue
            print(f"{'새로' if new_cat else '교체'}    {kind}.{i}  ({len(blob)//1024} KB)")
            if a.dry:
                continue
            if not same:
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                open(dst, "wb").write(blob)
            if new_cat:
                it = items.get(i, {})
                slot = it.get("Slot", "Weapon")
                worn = kind == "equipment" and slot in ("Head", "Body")
                rigged = worn or kind == "creatures"
                attach = '"armature"' if worn else '"handslot.l"' if slot == "Offhand" else '"handslot.r"'
                if kind == "creatures": attach = '"1H_Axe", "handslot.r", "handslot.l"'
                if kind in ("buildings", "props"): attach = ""
                used = f'"Items:{i}"' if i in items else ""
                block = f''',
    {{
      "id": "{kind}.{i}",
      "category": "{kind}",
      "sub": "ai3d",
      "group": "",
      "name_ko": "{it.get('Name', i)}",
      "path": "{kind}/ai3d/{i}",
      "size_m": {{}},
      "rigged": {"true" if rigged else "false"},
      "anims": {human_anims if kind == "creatures" else "[]"},
      "attach": [{attach}],
      "source": "원화 → TRELLIS.2(MIT){' + KayKit Adventurers 뼈대·동작(CC0)' if kind == 'creatures' else ''}, 모델링PC {a.ref.split('/')[-1]} {commit}(art/ai3d/{kind})",
      "used_by": [{used}],
      "notes": "{today} 들여옴(import_ai3d.py)"
    }}'''
                tail = "\n  ]\n}"
                assert cat.rstrip().endswith(tail.strip()) and cat.count(tail) == 1, "목록 끝 모양이 예상과 다름"
                cat = cat.replace(tail, block + tail)
    if not a.dry:
        open(os.path.join(ROOT, CAT), "w", encoding="utf-8").write(cat)
        # 새로 들어온 glb 안 텍스처를 꺼내 빌드에서 압축되게 한다 (docs/model_workflow.md '텍스처 용량')
        print("\n── 텍스처 처리 (tools/shrink_textures.py) ──")
        shrink_textures.main([])


if __name__ == "__main__":
    main()
