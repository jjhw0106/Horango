"""
Verify Stage 2 SD rigged GLB against Barbarian.glb:
- 41 bones: exact names, parents, and order in EVERY skin
- 41 bones: joint local translation delta vs Barbarian.glb (cm)
- 76 animations: exact names
- 1H_Axe under handslot.r
- Separate Hair node present
- Zero leftover KayKit body/prop nodes
- Budget: tris <= 8000, materials <= 3, images <= 2
- Smooth normals across UV seams / material boundaries (min dot product at shared 3D positions)
"""

import argparse
import json
import math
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


def load_glb(path: str):
    with open(path, "rb") as f:
        magic, version, length = struct.unpack("<4sII", f.read(12))
        if magic != b"glTF":
            raise ValueError(f"Not a valid GLB: {path}")
        jlen, jtype = struct.unpack("<I4s", f.read(8))
        if jtype != b"JSON":
            raise ValueError(f"First chunk not JSON: {path}")
        gltf = json.loads(f.read(jlen).decode("utf-8"))
        blen, btype = struct.unpack("<I4s", f.read(8))
        bin_data = f.read(blen)
    return gltf, bin_data


def build_parent_map(nodes: list) -> dict:
    parent = {}
    for i, n in enumerate(nodes):
        for c in n.get("children", []):
            parent[c] = i
    return parent


def get_skin_joints_and_parents(gltf: dict, skin_idx: int = 0) -> list:
    nodes = gltf.get("nodes", [])
    parent = build_parent_map(nodes)
    skins = gltf.get("skins", [])
    if skin_idx >= len(skins):
        return []
    out = []
    for ji in skins[skin_idx].get("joints", []):
        pi = parent.get(ji)
        pname = nodes[pi].get("name") if pi is not None else None
        out.append((nodes[ji].get("name"), pname))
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
        if prim.get("mode", 4) != 4:
            continue
        if "indices" in prim:
            total_tris += accessors[prim["indices"]]["count"] // 3
        elif "POSITION" in prim.get("attributes", {}):
            total_tris += accessors[prim["attributes"]["POSITION"]]["count"] // 3
    return total_tris


def check_smooth_normals_at_seams(gltf: dict, bin_data: bytes, node_name: str):
    """
    Collect all (POSITION, NORMAL) pairs across ALL primitives of `node_name`.
    For vertices sharing the same 3D position (rounded to 1e-4), compute minimum normal dot product.
    Returns (shared_pos_count, min_dot, split_count_below_0_999).
    """
    nodes = gltf.get("nodes", [])
    meshes = gltf.get("meshes", [])
    accessors = gltf.get("accessors", [])
    bvs = gltf.get("bufferViews", [])

    node = next((n for n in nodes if n.get("name") == node_name), None)
    if node is None or "mesh" not in node:
        return 0, 0.0, -1

    def read_vec3_acc(acc_idx):
        acc = accessors[acc_idx]
        bv = bvs[acc["bufferView"]]
        stride = bv.get("byteStride") or 12
        base = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
        out = []
        for i in range(acc["count"]):
            x, y, z = struct.unpack_from("<3f", bin_data, base + i * stride)
            out.append((x, y, z))
        return out

    pos_groups = {}
    mesh = meshes[node["mesh"]]
    for prim in mesh.get("primitives", []):
        attrs = prim.get("attributes", {})
        if "POSITION" not in attrs or "NORMAL" not in attrs:
            continue
        ps = read_vec3_acc(attrs["POSITION"])
        ns = read_vec3_acc(attrs["NORMAL"])
        for p, n in zip(ps, ns):
            key = (round(p[0], 4), round(p[1], 4), round(p[2], 4))
            pos_groups.setdefault(key, []).append(n)

    shared_positions = 0
    min_dot = 1.0
    split_count = 0
    for key, nlist in pos_groups.items():
        if len(nlist) < 2:
            continue
        shared_positions += 1
        n0 = nlist[0]
        l0 = math.sqrt(n0[0] ** 2 + n0[1] ** 2 + n0[2] ** 2) or 1.0
        for nk in nlist[1:]:
            lk = math.sqrt(nk[0] ** 2 + nk[1] ** 2 + nk[2] ** 2) or 1.0
            dot = (n0[0] * nk[0] + n0[1] * nk[1] + n0[2] * nk[2]) / (l0 * lk)
            if dot < min_dot:
                min_dot = dot
            if dot < 0.999:
                split_count += 1
    return shared_positions, min_dot, split_count


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--barbarian", required=True)
    p.add_argument("--rigged", required=True)
    p.add_argument("--name", required=True)
    args = p.parse_args()

    barb, _ = load_glb(args.barbarian)
    rig, rig_bin = load_glb(args.rigged)

    failures = []

    # 1. Bones & parents & order across ALL skins
    barb_joints = get_skin_joints_and_parents(barb, 0)
    skins = rig.get("skins", [])
    bones_exact = len(skins) >= 1
    for si in range(len(skins)):
        rj = get_skin_joints_and_parents(rig, si)
        if rj != barb_joints:
            bones_exact = False
            failures.append(f"Skin[{si}] joints mismatch: barb={len(barb_joints)} rig={len(rj)}")
            for i in range(max(len(barb_joints), len(rj))):
                bj = barb_joints[i] if i < len(barb_joints) else None
                rji = rj[i] if i < len(rj) else None
                if bj != rji:
                    print(f"  [DIFF skin {si} joint {i}] barb={bj} vs rig={rji}")

    # 2. Check joint local translation offsets vs Barbarian.glb
    barb_node_map = {n.get("name"): n for n in barb.get("nodes", [])}
    rig_node_map = {n.get("name"): n for n in rig.get("nodes", [])}
    moved_joints = []
    for bname, _ in barb_joints:
        bt = barb_node_map[bname].get("translation", [0.0, 0.0, 0.0])
        rt = rig_node_map[bname].get("translation", [0.0, 0.0, 0.0])
        dist_cm = math.sqrt(sum((a - b) ** 2 for a, b in zip(bt, rt))) * 100.0
        if dist_cm > 0.05:
            moved_joints.append((bname, round(dist_cm, 3)))

    # 3. Animations (76)
    barb_anims = sorted(a.get("name", "") for a in barb.get("animations", []))
    rig_anims = sorted(a.get("name", "") for a in rig.get("animations", []))
    anims_exact = barb_anims == rig_anims
    if not anims_exact:
        missing = sorted(set(barb_anims) - set(rig_anims))
        extra = sorted(set(rig_anims) - set(barb_anims))
        failures.append(
            f"Animations mismatch: barb={len(barb_anims)} rig={len(rig_anims)} missing={missing[:5]} extra={extra[:5]}"
        )

    # 4. 1H_Axe under handslot.r
    rig_nodes = rig.get("nodes", [])
    rig_parents = build_parent_map(rig_nodes)

    def find_node(nodes, parents, name):
        for i, n in enumerate(nodes):
            if n.get("name") == name:
                pi = parents.get(i)
                pname = nodes[pi].get("name") if pi is not None else None
                return n, pname
        return None, None

    axe_r, axe_parent_r = find_node(rig_nodes, rig_parents, "1H_Axe")
    axe_ok = axe_r is not None and axe_parent_r == "handslot.r" and "mesh" in axe_r
    if not axe_ok:
        failures.append(f"1H_Axe invalid: node={axe_r is not None}, parent={axe_parent_r}")

    # 5. Separate Hair node present
    hair_n, hair_p = find_node(rig_nodes, rig_parents, "Hair")
    hair_ok = hair_n is not None and "mesh" in hair_n and "skin" in hair_n
    if not hair_ok:
        failures.append(f"Hair node invalid: node={hair_n is not None}, parent={hair_p}")

    # 6. Leftover KayKit meshes absent
    rig_node_names = {n.get("name") for n in rig_nodes}
    leftover = [m for m in KAYKIT_DELETED if m in rig_node_names]
    if leftover:
        failures.append(f"Leftover KayKit nodes: {leftover}")

    # 7. Triangles, materials, textures
    body_tris = count_node_mesh_tris(rig, args.name)
    hair_tris = count_node_mesh_tris(rig, "Hair")
    total_char_tris = max(0, body_tris) + max(0, hair_tris)
    tris_ok = 0 < total_char_tris <= 8000
    if not tris_ok:
        failures.append(f"Triangle budget failed: body={body_tris}, hair={hair_tris}, total={total_char_tris}")

    mat_count = len(rig.get("materials", []))
    mat_ok = 0 < mat_count <= 3
    if not mat_ok:
        failures.append(f"Material count > 3: {mat_count}")

    img_count = len(rig.get("images", []))
    img_ok = 1 <= img_count <= 2
    if not img_ok:
        failures.append(f"Image count unexpected: {img_count}")

    # 8. Smooth normals across UV seams / material boundaries
    b_shared, b_mindot, b_splits = check_smooth_normals_at_seams(rig, rig_bin, args.name)
    h_shared, h_mindot, h_splits = check_smooth_normals_at_seams(rig, rig_bin, "Hair")
    normals_ok = b_splits == 0 and h_splits == 0
    if not normals_ok:
        failures.append(f"Split normals detected: body_splits={b_splits} (min_dot={b_mindot:.4f}), hair_splits={h_splits} (min_dot={h_mindot:.4f})")

    rig_root = rig_node_map.get("Rig", {})

    print("=== STAGE 2 SD GLB VERIFICATION ===")
    print(f"| 항목 | 기준 | 결과 ({args.name}) | 판정 |")
    print("|---|---|---|---|")
    print(f"| 뼈 개수·이름·순서·부모 (전 skin) | {len(barb_joints)}개 (skins={len(skins)}) | {len(get_skin_joints_and_parents(rig, 0))}개 | {'PASS' if bones_exact else 'FAIL'} |")
    print(f"| 관절 이동량 (Rig-local) | 0개 (0.0 cm) | {len(moved_joints)}개 이동 | {'PASS' if len(moved_joints) == 0 else 'WARN'} |")
    print(f"| 애니메이션 개수·이름 | {len(barb_anims)}개 | {len(rig_anims)}개 | {'PASS' if anims_exact else 'FAIL'} |")
    print(f"| 1H_Axe 부모·메시 | parent=handslot.r | parent={axe_parent_r} | {'PASS' if axe_ok else 'FAIL'} |")
    print(f"| Hair 분리 오브젝트(스킨) | 존재 (name=Hair) | parent={hair_p}, skin={hair_n.get('skin') if hair_n else None} | {'PASS' if hair_ok else 'FAIL'} |")
    print(f"| KayKit 불필요 메시 제거 | 0개 잔존 | {len(leftover)}개 잔존 | {'PASS' if not leftover else 'FAIL'} |")
    print(f"| 캐릭터 삼각형 수 (몸+Hair) | <= 8,000 | {body_tris:,} + {hair_tris:,} = {total_char_tris:,} | {'PASS' if tris_ok else 'FAIL'} |")
    print(f"| 재질 수 | <= 3 | {mat_count}개 ({[m.get('name') for m in rig.get('materials', [])]}) | {'PASS' if mat_ok else 'FAIL'} |")
    print(f"| 텍스처 이미지 수 | <= 2 | {img_count}장 | {'PASS' if img_ok else 'FAIL'} |")
    print(f"| UV 이음매 법선 연속성 (Body) | 0개 갈라짐 | 공유정점 {b_shared}개, min_dot={b_mindot:.5f}, 갈라짐 {b_splits} | {'PASS' if b_splits == 0 else 'FAIL'} |")
    print(f"| UV 이음매 법선 연속성 (Hair) | 0개 갈라짐 | 공유정점 {h_shared}개, min_dot={h_mindot:.5f}, 갈라짐 {h_splits} | {'PASS' if h_splits == 0 else 'FAIL'} |")
    print(f"\nRig node scale: {rig_root.get('scale')}")
    if moved_joints:
        print("Moved joints:", moved_joints)

    if failures:
        print("\nFAILURES:")
        for f in failures:
            print(" -", f)
        sys.exit(1)
    print("\nALL STAGE 2 CHECKS PASSED.")


if __name__ == "__main__":
    main()
