"""
Verify a rigged character GLB against Barbarian.glb and the original static character GLB.

Usage:
    python3 verify_rig.py \
        --barbarian path/to/Barbarian.glb \
        --original path/to/survivor_male_v1.glb \
        --rigged path/to/survivor_male_v1_rigged.glb \
        --name survivor_male_v1
"""

import argparse
import json
import struct
import sys


KAYKIT_DELETED = [
    "Barbarian_ArmLeft",
    "Barbarian_ArmRight",
    "Barbarian_Body",
    "Barbarian_Head",
    "Barbarian_LegLeft",
    "Barbarian_LegRight",
    "Barbarian_Hat",
    "Barbarian_Cape",
    "1H_Axe_Offhand",
    "Barbarian_Round_Shield",
    "2H_Axe",
    "Mug",
    "Icosphere",
]


def load_glb_json(path: str) -> dict:
    with open(path, "rb") as f:
        magic, version, length = struct.unpack("<4sII", f.read(12))
        if magic != b"glTF":
            raise ValueError(f"Not a valid GLB: {path}")
        clen, ctype = struct.unpack("<I4s", f.read(8))
        if ctype != b"JSON":
            raise ValueError(f"First chunk is not JSON in {path}")
        return json.loads(f.read(clen).decode("utf-8"))


def build_parent_map(nodes: list) -> dict:
    parent = {}
    for i, n in enumerate(nodes):
        for c in n.get("children", []):
            parent[c] = i
    return parent


def get_skin_joints_and_parents(gltf: dict) -> list:
    nodes = gltf.get("nodes", [])
    parent = build_parent_map(nodes)
    skins = gltf.get("skins", [])
    if not skins:
        return []
    joints = skins[0].get("joints", [])
    out = []
    for ji in joints:
        p_idx = parent.get(ji)
        p_name = nodes[p_idx].get("name") if p_idx is not None else None
        out.append((nodes[ji].get("name"), p_name))
    return out


def count_node_mesh_tris(gltf: dict, node_name: str) -> int:
    nodes = gltf.get("nodes", [])
    meshes = gltf.get("meshes", [])
    accessors = gltf.get("accessors", [])
    node = next((n for n in nodes if n.get("name") == node_name), None)
    if node is None or "mesh" not in node:
        return -1
    mesh = meshes[node["mesh"]]
    total_tris = 0
    for prim in mesh.get("primitives", []):
        mode = prim.get("mode", 4)  # 4 = TRIANGLES
        if mode != 4:
            continue
        if "indices" in prim:
            cnt = accessors[prim["indices"]]["count"]
            total_tris += cnt // 3
        elif "POSITION" in prim.get("attributes", {}):
            cnt = accessors[prim["attributes"]["POSITION"]]["count"]
            total_tris += cnt // 3
    return total_tris


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--barbarian", required=True)
    p.add_argument("--original", required=True)
    p.add_argument("--rigged", required=True)
    p.add_argument("--name", required=True)
    p.add_argument("--removed-floaters-tris", type=int, default=0)
    args = p.parse_args()

    barb = load_glb_json(args.barbarian)
    orig = load_glb_json(args.original)
    rig = load_glb_json(args.rigged)

    failures = []

    # 1. Bones & parents & order
    barb_joints = get_skin_joints_and_parents(barb)
    rig_joints = get_skin_joints_and_parents(rig)
    bones_exact = barb_joints == rig_joints
    if not bones_exact:
        failures.append(
            f"Joints mismatch: barb={len(barb_joints)} rig={len(rig_joints)}"
        )
        for i in range(max(len(barb_joints), len(rig_joints))):
            bj = barb_joints[i] if i < len(barb_joints) else None
            rj = rig_joints[i] if i < len(rig_joints) else None
            if bj != rj:
                print(f"  [DIFF joint {i}] barb={bj} vs rig={rj}")

    # 2. Animations (76)
    barb_anims = sorted(a.get("name", "") for a in barb.get("animations", []))
    rig_anims = sorted(a.get("name", "") for a in rig.get("animations", []))
    anims_exact = barb_anims == rig_anims
    if not anims_exact:
        missing = sorted(set(barb_anims) - set(rig_anims))
        extra = sorted(set(rig_anims) - set(barb_anims))
        failures.append(
            f"Animations mismatch: barb={len(barb_anims)} rig={len(rig_anims)} "
            f"missing={missing[:5]} extra={extra[:5]}"
        )

    # 3. 1H_Axe under handslot.r
    rig_nodes = rig.get("nodes", [])
    rig_parents = build_parent_map(rig_nodes)
    barb_nodes = barb.get("nodes", [])
    barb_parents = build_parent_map(barb_nodes)

    def find_node(nodes, parents, name):
        for i, n in enumerate(nodes):
            if n.get("name") == name:
                pi = parents.get(i)
                pname = nodes[pi].get("name") if pi is not None else None
                return n, pname
        return None, None

    axe_r, axe_parent_r = find_node(rig_nodes, rig_parents, "1H_Axe")
    axe_b, axe_parent_b = find_node(barb_nodes, barb_parents, "1H_Axe")
    axe_ok = axe_r is not None and axe_parent_r == "handslot.r" and "mesh" in axe_r
    if not axe_ok:
        failures.append(f"1H_Axe invalid: node={axe_r is not None}, parent={axe_parent_r}")

    # 4. Deleted KayKit meshes absent
    rig_node_names = {n.get("name") for n in rig_nodes}
    leftover = [m for m in KAYKIT_DELETED if m in rig_node_names]
    if leftover:
        failures.append(f"Leftover KayKit nodes: {leftover}")

    # 5. Body mesh triangle count matches original (minus removed floating fragments)
    orig_tris = count_node_mesh_tris(orig, args.name)
    if orig_tris < 0:
        # Some static GLBs have mesh node named 'geometry_0'
        orig_nodes = orig.get("nodes", [])
        mesh_nodes = [n.get("name") for n in orig_nodes if "mesh" in n]
        if mesh_nodes:
            orig_tris = sum(count_node_mesh_tris(orig, mn) for mn in mesh_nodes)
    rig_tris = count_node_mesh_tris(rig, args.name)
    expected_tris = orig_tris - args.removed_floaters_tris
    tris_ok = expected_tris > 0 and expected_tris == rig_tris
    if not tris_ok:
        failures.append(
            f"Triangle count mismatch: orig={orig_tris} (-{args.removed_floaters_tris} floaters -> {expected_tris}) rig={rig_tris}"
        )

    # 6. Textures count == 1
    rig_imgs = len(rig.get("images", []))
    imgs_ok = rig_imgs == 1
    if not imgs_ok:
        failures.append(f"Expected 1 image texture, got {rig_imgs}")

    print("=== RIG VERIFICATION SUMMARY ===")
    print(f"| 항목 | 기준 (Barbarian/원본) | 결과 ({args.name}_rigged) | 판정 |")
    print("|---|---|---|---|")
    print(f"| 뼈 개수·이름·순서·부모 | {len(barb_joints)}개 | {len(rig_joints)}개 | {'PASS' if bones_exact else 'FAIL'} |")
    print(f"| 애니메이션 개수·이름 | {len(barb_anims)}개 | {len(rig_anims)}개 | {'PASS' if anims_exact else 'FAIL'} |")
    print(f"| 1H_Axe 부모·메시 | parent={axe_parent_b} | parent={axe_parent_r} | {'PASS' if axe_ok else 'FAIL'} |")
    print(f"| KayKit 불필요 메시 제거 | 0개 잔존 | {len(leftover)}개 잔존 | {'PASS' if not leftover else 'FAIL'} |")
    print(f"| 본체 삼각형 수 | {orig_tris:,} | {rig_tris:,} | {'PASS' if tris_ok else 'FAIL'} |")
    print(f"| 텍스처 이미지 수 | 1장 | {rig_imgs}장 | {'PASS' if imgs_ok else 'FAIL'} |")

    if axe_r and axe_b:
        print(f"\n1H_Axe local T: barb={axe_b.get('translation')} | rig={axe_r.get('translation')}")
        print(f"1H_Axe local R: barb={axe_b.get('rotation')} | rig={axe_r.get('rotation')}")

    if failures:
        print("\nFAILURES:")
        for f in failures:
            print(" -", f)
        sys.exit(1)
    print("\nALL CHECKS PASSED.")


if __name__ == "__main__":
    main()
