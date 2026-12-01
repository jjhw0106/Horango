#!/usr/bin/env python3
"""art/asset_manifest.json(안티그래비티 에셋 주문서)을 만든다. 이미 done 인 항목은 그대로 둔다.

    python3 tools/make_asset_manifest.py
"""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "art/asset_manifest.json"

CONCEPTS = [
    ("concept_island", "small prehistoric island seen from above at an angle: south beach and grassy meadow with a tiny camp (campfire, hide tent), dense forest in the north-west, grey rocky hills in the east, ashen badlands in the north with a distant smoking volcano, a herd of herbivore dinosaurs grazing"),
    ("concept_camp", "close view of the player's base camp: wooden stake fence, log workbench, storage chest, stone-ringed campfire, hide tent, meat drying rack, warm sunset light"),
    ("concept_hunt", "at the forest edge a hunter in primitive leather clothes holds a stone spear facing two small raptors, dynamic but not violent, no blood"),
]

ICONS = [
    # 자원
    ("wood", "two or three short cut wooden logs tied together"),
    ("stone", "two or three rough rounded grey stones"),
    ("fiber", "a bundle of plant fiber stalks tied with a twist"),
    ("flint", "a sharp chipped dark grey flint shard"),
    ("berry", "a cluster of red berries with a few leaves"),
    ("meat_raw", "a cartoon chunk of raw meat on a bone, not gory"),
    ("meat_cooked", "the same cartoon meat on a bone, roasted golden brown"),
    ("hide", "a rolled-up brown animal hide tied with cord"),
    ("bone", "two large white bones crossed"),
    ("raptor_fang", "a single curved sharp ivory fang"),
    ("stego_plate", "a thick pentagon-like dorsal plate with teal and orange pattern"),
    ("trike_horn", "a single big curved horn, ivory with dark tip"),
    ("amber", "a honey-colored amber lump with a tiny insect inside"),
    ("obsidian", "a glassy shiny black-purple obsidian shard"),
    ("lava_core", "a cracked black stone orb with glowing orange light leaking from the cracks, soft glow"),
    ("trex_tooth", "one huge serrated tooth, legendary material feel"),
    # 도구·무기 (stone_axe 가 아이콘 화풍 기준)
    ("stone_axe", "wooden handle with a stone axe head lashed on with cord (STYLE ANCHOR for all icons)"),
    ("stone_pickaxe", "wooden handle with a pointed stone pick head lashed on with cord"),
    ("stone_spear", "long wooden shaft with a flint spearhead lashed on"),
    ("bone_club", "a club made from a large bone with a leather-wrapped grip"),
    ("bone_spear", "a bone shaft spear with a raptor fang tip"),
    ("fang_dagger", "a raptor fang dagger with a leather-wrapped grip"),
    ("obsidian_axe", "axe with a black obsidian blade and horn decoration"),
    ("obsidian_spear", "spear with an obsidian spearhead and teal scale ornaments"),
    ("lava_hammer", "a stone hammer with a glowing lava core embedded, final-tier weapon"),
    # 방어구
    ("hide_helmet", "a simple leather hood"),
    ("hide_armor", "a leather vest with fur shoulder pads"),
    ("bone_helmet", "a helmet decorated with bones and teeth"),
    ("bone_armor", "armor made of bone plates laced together"),
    ("scale_helmet", "a helmet with stegosaurus dorsal plates attached"),
    ("scale_armor", "armor of overlapping teal scales"),
    # 건물
    ("campfire", "a campfire ringed with stones, small flames"),
    ("workbench", "a workbench made of logs with a stone axe on top"),
    ("storage_chest", "a wooden crate tied with rope"),
    ("wood_wall", "one section of pointed wooden log palisade"),
    ("stone_forge", "a forge built of stacked stones with fire inside"),
    ("bone_anvil", "an anvil made of a big flat rock held together with bones"),
]

UI = [
    ("ui_panel", "a wooden frame border around a parchment inner panel; corner ornaments only inside the four 128px corners so it can be 9-sliced"),
    ("ui_slot", "an item slot frame with dark wood border and a translucent dark inner square"),
    ("ui_slot_selected", "the same item slot frame with a glowing golden border"),
    ("ui_button", "a rounded wooden button"),
]


def icon(id_, hint):
    return {
        "id": id_, "category": "icon", "prompt_hint": hint,
        "transparent": True, "bg_mode": "flood", "bg_color": "#FF00FF", "tolerance": 35,
        "defringe": True, "trim": True, "pad": 8, "target_size": "256x256", "pixel_art": False,
        "sheet_group": None, "output_file": f"icons/{id_}.png", "status": "pending", "actual_size": None, "notes": "",
    }


def concept(id_, hint):
    return {
        "id": id_, "category": "background", "prompt_hint": hint,
        "transparent": False, "bg_mode": "none", "trim": False, "target_size": "1920x1080", "pixel_art": False,
        "sheet_group": None, "output_file": f"concept/{id_}.png", "status": "pending", "actual_size": None, "notes": "",
    }


def ui(id_, hint):
    a = icon(id_, hint)
    a.update(category="ui", target_size="512x512", trim=False, pad=0, output_file=f"ui/{id_}.png")
    return a


def main():
    old = {}
    if OUT.exists():
        for a in json.loads(OUT.read_text(encoding="utf-8")).get("assets", []):
            old[a["id"]] = a
    assets = [concept(*c) for c in CONCEPTS] + [icon(*i) for i in ICONS] + [ui(*u) for u in UI]
    assets = [old[a["id"]] if old.get(a["id"], {}).get("status") == "done" else a for a in assets]
    manifest = {
        "project": "PrimalIsle",
        "style_brief": "style_brief.md",
        "output_root": "final",
        "raw_root": "_raw",
        "order_note": "concept_island 와 stone_axe 를 먼저 하나씩 만들어 확정(스타일 기준)한 뒤 나머지를 일괄 생성. 아이콘은 stone_axe 를 레퍼런스로.",
        "assets": assets,
        "sheets": {},
    }
    OUT.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"{OUT}: {len(assets)}개 (pending {sum(a['status'] != 'done' for a in assets)})")


if __name__ == "__main__":
    main()
