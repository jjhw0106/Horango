"""
Automated BVH odd-even ray-parity clipping checker for Horango Stage 6 rigid armor equipment.

Mounts rigid armor parts from one or more armor GLBs onto Survivor_Male_V1's exact bones:
  - Helmet           -> head
  - Armor_Chest      -> chest
  - Armor_Shoulder.l -> upperarm.l
  - Armor_Shoulder.r -> upperarm.r
  - Armor_Waist      -> hips

Steps through ALL 76 animations every N frames (default 5) and counts:
  1) Body vertices strictly inside each closed armor part mesh (BVH 3-ray majority odd-even parity)
  2) Armor part vertices strictly inside the deformed body mesh (BVH 3-ray majority odd-even parity)
Armor-vs-armor overlaps are intentionally ignored per spec Section 4-2.

Usage (Blender 4.5.17 LTS headless):
    blender.exe -b --python-exit-code 1 --python equip_clip_check.py -- \
        --body path/to/v1_rigged.glb \
        --armor path/to/hide_helmet.glb[,path/to/hide_armor.glb] \
        --step 5 \
        --report-json path/to/clip_report.json \
        --report-md path/to/clip_table.md
"""

import argparse
import json
import os
import sys
import time

import bpy
import bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree


PART_TO_BONE = {
    "Helmet": "head",
    "Armor_Chest": "chest",
    "Armor_Shoulder.l": "upperarm.l",
    "Armor_Shoulder.r": "upperarm.r",
    "Armor_Waist": "hips",
}

MANDATORY_ACTIONS = [
    "Idle",
    "Walking_A",
    "Running_A",
    "Running_B",
    "1H_Melee_Attack_Chop",
    "1H_Melee_Attack_Slice_Horizontal",
    "1H_Melee_Attack_Stab",
    "1H_Ranged_Shoot",
    "PickUp",
    "Hit_A",
    "Death_A",
    "Jump_Idle",
]

# Three non-axis-aligned unit ray directions for robust 2-of-3 majority odd-even parity
RAY_DIRS = [
    Vector((0.731, 0.521, 0.440)).normalized(),
    Vector((-0.412, 0.803, -0.431)).normalized(),
    Vector((0.219, -0.355, 0.909)).normalized(),
]


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--body", required=True, help="Rigged body GLB (e.g. v1_rigged.glb)")
    p.add_argument("--armor", required=True, help="Comma-separated armor GLB path(s)")
    p.add_argument("--body-mesh-name", default="survivor_male_v1", help="Body mesh object name")
    p.add_argument("--step", type=int, default=5, help="Frame step interval (spec: 5)")
    p.add_argument("--actions", default="", help="Optional comma-separated action subset (empty = all 76)")
    p.add_argument(
        "--armor-space",
        choices=["world_rest", "bone_local"],
        default="bone_local",
        help="'bone_local': part origin at bone head in rest-world orientation; 'world_rest': already positioned on rest body",
    )
    p.add_argument("--report-json", required=True)
    p.add_argument("--report-md", default="")
    return p.parse_args(argv)


def ray_parity_inside(bvh: BVHTree, pt: Vector, ray_dir: Vector, max_hits: int = 32) -> bool:
    """Count intersections along ray_dir from pt using epsilon advance; odd => inside."""
    eps = 1e-4
    origin = pt + ray_dir * eps
    hits = 0
    for _ in range(max_hits):
        loc, _norm, idx, _dist = bvh.ray_cast(origin, ray_dir)
        if idx is None:
            break
        hits += 1
        origin = loc + ray_dir * eps
    return (hits % 2) == 1


def point_inside_bvh(bvh: BVHTree, pt: Vector) -> bool:
    votes = 0
    for rdir in RAY_DIRS:
        if ray_parity_inside(bvh, pt, rdir):
            votes += 1
            if votes >= 2:
                return True
    return False


def bbox_from_pts(pts):
    if not pts:
        z = Vector((0.0, 0.0, 0.0))
        return z, z
    return (
        Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))),
        Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts))),
    )


def in_bbox(p: Vector, mn: Vector, mx: Vector, pad: float = 1e-4) -> bool:
    return (
        mn.x - pad <= p.x <= mx.x + pad
        and mn.y - pad <= p.y <= mx.y + pad
        and mn.z - pad <= p.z <= mx.z + pad
    )


def build_closed_bvh_from_eval_mesh(eval_obj):
    """Build world-space BVHTree & vertex list from an evaluated mesh object (closing small boundary holes in temp bm)."""
    me = eval_obj.to_mesh()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.transform(bm, matrix=eval_obj.matrix_world, verts=bm.verts[:])
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    # Seal any minor UV-seam / open boundary loops in the temporary copy so odd-even parity is reliable
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-4)
    bnd = [e for e in bm.edges if len(e.link_faces) == 1]
    if bnd:
        bmesh.ops.holes_fill(bm, edges=bnd, sides=0)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
    pts = [v.co.copy() for v in bm.verts]
    bvh = BVHTree.FromBMesh(bm)
    bm.free()
    eval_obj.to_mesh_clear()
    return bvh, pts


def build_local_armor_data(obj):
    """Pre-extract triangulated, closed local-space mesh data for a rigid armor part."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-4)
    bnd = [e for e in bm.edges if len(e.link_faces) == 1]
    if bnd:
        bmesh.ops.holes_fill(bm, edges=bnd, sides=0)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
    verts = [v.co.copy() for v in bm.verts]
    faces = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    return verts, faces


def attach_armor_part_to_bone(arm_obj, part_obj, bone_name: str, armor_space: str):
    """Compute rigid bind transform so world_matrix(frame) = arm_world @ pose_bone.matrix @ rest_local_mat."""
    bone = arm_obj.data.bones.get(bone_name)
    if bone is None:
        raise RuntimeError(f"Bone '{bone_name}' not found in armature '{arm_obj.name}'")
    rest_bone_world = arm_obj.matrix_world @ bone.matrix_local
    if armor_space == "bone_local":
        # Part origin (0,0,0) maps to bone head; part axes match world rest orientation around bone head
        part_world_rest = Matrix.Translation(rest_bone_world.to_translation()) @ part_obj.matrix_world
    else:
        part_world_rest = part_obj.matrix_world.copy()
    local_in_bone = rest_bone_world.inverted() @ part_world_rest
    return local_in_bone


def main():
    t0 = time.perf_counter()
    args = parse_args()

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=args.body)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm is None:
        raise RuntimeError(f"No armature found in {args.body}")

    body_obj = bpy.data.objects.get(args.body_mesh_name)
    if body_obj is None:
        body_obj = next((o for o in bpy.data.objects if o.type == "MESH" and o.name not in ("1H_Axe", "Icosphere")), None)
    if body_obj is None:
        raise RuntimeError(f"Body mesh not found in {args.body}")

    # Collect body GLB facts directly
    bone_names = [b.name for b in arm.data.bones]
    all_actions = sorted(bpy.data.actions, key=lambda a: a.name)

    # Import armor GLB(s) and match exact part names
    armor_paths = [p.strip() for p in args.armor.split(",") if p.strip()]
    armor_parts = []
    for apath in armor_paths:
        prev = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=apath)
        for obj in bpy.data.objects:
            if obj in prev or obj.type != "MESH":
                continue
            # Handle Blender .001 suffixes if any, while prioritizing exact spec names
            base_name = obj.name.split(".")[0] if obj.name not in PART_TO_BONE else obj.name
            matched_name = obj.name if obj.name in PART_TO_BONE else (base_name if base_name in PART_TO_BONE else None)
            if matched_name is None:
                continue
            bone_name = PART_TO_BONE[matched_name]
            local_in_bone = attach_armor_part_to_bone(arm, obj, bone_name, args.armor_space)
            verts_l, faces_l = build_local_armor_data(obj)
            armor_parts.append(
                {
                    "part": matched_name,
                    "bone": bone_name,
                    "source": apath,
                    "local_in_bone": local_in_bone,
                    "verts_local": verts_l,
                    "faces_local": faces_l,
                    "bvh_local": BVHTree.FromPolygons(verts_l, faces_l, all_triangles=True),
                    "bbox_local": bbox_from_pts(verts_l),
                }
            )

    if not armor_parts:
        raise RuntimeError(f"No spec armor parts ({list(PART_TO_BONE.keys())}) found in {armor_paths}")

    if arm.animation_data:
        for tr in arm.animation_data.nla_tracks:
            tr.mute = True
    else:
        arm.animation_data_create()

    filter_actions = {s.strip() for s in args.actions.split(",") if s.strip()}
    actions_to_check = [a for a in all_actions if not filter_actions or a.name in filter_actions]

    frame_records = []
    action_summary = {}
    total_frames_checked = 0

    for act in actions_to_check:
        arm.animation_data.action = act
        if hasattr(arm.animation_data, "action_slot") and getattr(act, "slots", None):
            arm.animation_data.action_slot = act.slots[0]

        f_start = int(round(act.frame_range[0]))
        f_end = int(round(act.frame_range[1]))
        frames = list(range(f_start, max(f_start, f_end) + 1, max(1, args.step)))
        if f_end not in frames and f_end > f_start:
            frames.append(f_end)

        act_max_total = 0
        act_worst = None

        for fr in frames:
            bpy.context.scene.frame_set(fr)
            bpy.context.view_layer.update()
            depsgraph = bpy.context.evaluated_depsgraph_get()
            body_eval = body_obj.evaluated_get(depsgraph)
            body_bvh, body_pts = build_closed_bvh_from_eval_mesh(body_eval)
            body_min, body_max = bbox_from_pts(body_pts)
            total_frames_checked += 1

            for ap in armor_parts:
                pb = arm.pose.bones[ap["bone"]]
                part_world = arm.matrix_world @ pb.matrix @ ap["local_in_bone"]
                part_world_inv = part_world.inverted()

                # (1) Body vertices inside closed armor part (transform body pts into armor local space!)
                a_min_l, a_max_l = ap["bbox_local"]
                body_in_armor = 0
                for bp in body_pts:
                    pl = part_world_inv @ bp
                    if in_bbox(pl, a_min_l, a_max_l):
                        if point_inside_bvh(ap["bvh_local"], pl):
                            body_in_armor += 1

                # (2) Armor vertices inside closed deformed body mesh
                armor_in_body = 0
                for vl in ap["verts_local"]:
                    pw = part_world @ vl
                    if in_bbox(pw, body_min, body_max):
                        if point_inside_bvh(body_bvh, pw):
                            armor_in_body += 1

                tot = body_in_armor + armor_in_body
                if tot > 0:
                    rec = {
                        "action": act.name,
                        "frame": fr,
                        "part": ap["part"],
                        "bone": ap["bone"],
                        "body_in_armor": body_in_armor,
                        "armor_in_body": armor_in_body,
                        "total_clipped": tot,
                    }
                    frame_records.append(rec)
                    if tot > act_max_total:
                        act_max_total = tot
                        act_worst = rec

        action_summary[act.name] = {
            "frames_checked": len(frames),
            "max_clipped": act_max_total,
            "mandatory": act.name in MANDATORY_ACTIONS,
            "pass": act_max_total == 0,
            "worst": act_worst,
        }

    mandatory_results = {a: action_summary.get(a, {"pass": False, "missing": True}) for a in MANDATORY_ACTIONS}
    mandatory_pass = all(v.get("pass", False) for v in mandatory_results.values())
    elapsed = round(time.perf_counter() - t0, 2)

    out_data = {
        "body": args.body,
        "armor": armor_paths,
        "parts_checked": [{"part": ap["part"], "bone": ap["bone"], "verts": len(ap["verts_local"])} for ap in armor_parts],
        "bone_count": len(bone_names),
        "actions_checked": len(actions_to_check),
        "frames_checked": total_frames_checked,
        "step": args.step,
        "elapsed_seconds": elapsed,
        "mandatory_pass": mandatory_pass,
        "mandatory_results": mandatory_results,
        "clipped_frames_count": len(frame_records),
        "clipped_frames": frame_records,
    }

    os.makedirs(os.path.dirname(os.path.abspath(args.report_json)), exist_ok=True)
    with open(args.report_json, "w", encoding="utf-8") as f:
        json.dump(out_data, f, indent=2, ensure_ascii=False)

    if args.report_md:
        md = [
            f"# 방어구 자동 뚫림 검사 결과 ({', '.join(ap['part'] for ap in armor_parts)})",
            "",
            f"- 검사 동작: `{len(actions_to_check)}`개 / 프레임 간격: `{args.step}` / 총 검사 프레임: `{total_frames_checked}` / 소요: `{elapsed}s`",
            f"- **필수 12동작 판정**: **{'PASS (0 뚫림)' if mandatory_pass else 'FAIL'}**",
            "",
            "## 필수 12동작 요약",
            "| 동작 | 검사 프레임 | 최대 뚫림 정점 수 | 판정 |",
            "|---|---:|---:|:---:|",
        ]
        for a in MANDATORY_ACTIONS:
            s = mandatory_results[a]
            md.append(f"| `{a}` | {s.get('frames_checked', 0)} | {s.get('max_clipped', -1)} | {'PASS' if s.get('pass') else 'FAIL'} |")
        md.append("")
        md.append("## 뚫림 발생 프레임 상세 (전체 76동작 중 0 초과만 표시)")
        if not frame_records:
            md.append("- 전체 검사 동작·프레임에서 뚫림 정점 0개.")
        else:
            md.append("| 동작 | 프레임 | 파츠 | 몸→방어구 | 방어구→몸 | 합계 |")
            md.append("|---|---:|---|---:|---:|---:|")
            for r in frame_records:
                md.append(
                    f"| `{r['action']}` | {r['frame']} | `{r['part']}` | {r['body_in_armor']} | {r['armor_in_body']} | {r['total_clipped']} |"
                )
        os.makedirs(os.path.dirname(os.path.abspath(args.report_md)), exist_ok=True)
        with open(args.report_md, "w", encoding="utf-8") as f:
            f.write("\n".join(md) + "\n")

    print(
        f"CLIP_CHECK_DONE | parts={[ap['part'] for ap in armor_parts]} | actions={len(actions_to_check)} "
        f"| frames={total_frames_checked} | mandatory_pass={mandatory_pass} | clipped_events={len(frame_records)} | {elapsed}s"
    )


if __name__ == "__main__":
    main()
