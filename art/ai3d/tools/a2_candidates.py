"""
Batch TRELLIS.2 candidate generator for Horango A2 equipment.

Loads Trellis2ImageTo3DPipeline ONCE (commercial-safe: briaai/RMBG-2.0 disabled,
NVlabs/nvdiffrast & nvdiffrec never imported) and generates 16 candidates per item:
  - 8 seeds (0..7) x 1024_cascade
  - 8 seeds (0..7) x 1536_cascade

Usage:
    /home/user/miniforge3/envs/trellis2/bin/python art/ai3d/tools/a2_candidates.py \
        --items stone_axe,stone_pickaxe,... \
        --concept-root "/mnt/c/workspace/02. programming/00. my-project/Horango/conceptArt/equipment" \
        --work-root "/mnt/c/workspace/00. tools/work/a2"
"""

import argparse
import gc
import json
import os
import sys
import time

os.environ.setdefault("CUDA_DEVICE_ORDER", "PCI_BUS_ID")
os.environ.setdefault("CUDA_VISIBLE_DEVICES", "1")
os.environ.setdefault("PYTORCH_CUDA_ALLOC_CONF", "expandable_segments:True")
os.environ.setdefault("HF_HOME", "/mnt/c/workspace/00. tools/hf_cache")

TRELLIS_REPO = "/mnt/c/workspace/00. tools/TRELLIS.2"
if TRELLIS_REPO not in sys.path:
    sys.path.insert(0, TRELLIS_REPO)

TOOLS_DIR = os.path.dirname(os.path.abspath(__file__))
if TOOLS_DIR not in sys.path:
    sys.path.insert(0, TOOLS_DIR)

from PIL import Image
import torch

from commercial_safe_export import remove_solid_bg, to_glb_commercial
from run_trellis2 import NvidiaSmiVramMonitor, load_commercial_safe_pipeline

DEFAULT_TARGETS = {
    "stone_axe": 700,
    "stone_pickaxe": 700,
    "stone_hammer": 700,
    "stone_sword": 700,
    "stone_spear": 700,
    "wood_bow": 700,
    "wood_shield": 800,
    "hide_helmet": 1000,
    "hide_armor": 2200,
}


def target_tris_for(item_id: str) -> int:
    if item_id in DEFAULT_TARGETS:
        return DEFAULT_TARGETS[item_id]
    if "armor" in item_id:
        return 2200
    if "helmet" in item_id:
        return 1000
    if "shield" in item_id:
        return 800
    return 700


def parse_args():
    p = argparse.ArgumentParser()
    p.add_argument("--items", required=True, help="Comma-separated equipment IDs")
    p.add_argument("--concept-root", required=True, help="Directory containing <id>/<id>_front.png")
    p.add_argument("--work-root", required=True, help="Work root (outputs to <work-root>/<id>/candidates/)")
    p.add_argument("--model", default="microsoft/TRELLIS.2-4B")
    p.add_argument("--dinov3", default="")
    p.add_argument("--seeds", default="0,1,2,3,4,5,6,7")
    p.add_argument("--pipelines", default="1024_cascade,1536_cascade")
    p.add_argument("--texture-size", type=int, default=1024)
    p.add_argument("--bg-tol", type=int, default=20)
    p.add_argument("--remesh", action="store_true", default=False)
    p.add_argument("--low-vram", action="store_true", default=False)
    p.add_argument("--overwrite", action="store_true", default=False)
    p.add_argument("--gpu-index", type=int, default=1)
    return p.parse_args()


def main():
    args = parse_args()
    items = [s.strip() for s in args.items.split(",") if s.strip()]
    seeds = [int(s.strip()) for s in args.seeds.split(",") if s.strip()]
    pipelines = [s.strip() for s in args.pipelines.split(",") if s.strip()]

    monitor = NvidiaSmiVramMonitor(gpu_index=args.gpu_index, interval=0.5)
    monitor.start()

    t_load0 = time.perf_counter()
    pipeline = load_commercial_safe_pipeline(args.model, dinov3_override=args.dinov3, low_vram=args.low_vram)
    t_load = round(time.perf_counter() - t_load0, 2)
    print(f"[a2_candidates] Pipeline loaded once in {t_load}s | items={len(items)} | seeds={seeds} | pipelines={pipelines}", flush=True)

    summary = {"load_seconds": t_load, "items": {}}

    for item_id in items:
        img_path = os.path.join(args.concept_root, item_id, f"{item_id}_front.png")
        if not os.path.isfile(img_path):
            raise FileNotFoundError(f"Missing concept art: {img_path}")

        item_dir = os.path.join(args.work_root, item_id)
        cand_dir = os.path.join(item_dir, "candidates")
        os.makedirs(cand_dir, exist_ok=True)

        raw_img = Image.open(img_path)
        if raw_img.mode == "RGBA" and raw_img.getextrema()[3][0] < 255:
            rgba_img = raw_img
        else:
            rgba_img = remove_solid_bg(raw_img, tol=args.bg_tol)
        rgba_img.save(os.path.join(item_dir, "preproc.png"))

        dec_target = target_tris_for(item_id)
        manifest_path = os.path.join(item_dir, "candidates_manifest.json")
        existing = {}
        if os.path.isfile(manifest_path) and not args.overwrite:
            try:
                old = json.load(open(manifest_path, "r", encoding="utf-8"))
                for rec in old.get("candidates", []):
                    existing[rec["name"]] = rec
            except Exception:
                pass

        records = []
        for pipe_type in pipelines:
            tag = pipe_type.split("_")[0]
            for seed in seeds:
                cname = f"{item_id}_{tag}_s{seed}"
                out_glb = os.path.join(cand_dir, f"{cname}.glb")
                if not args.overwrite and os.path.isfile(out_glb) and os.path.getsize(out_glb) > 4096 and cname in existing:
                    records.append(existing[cname])
                    print(f"[a2_candidates] SKIP {cname} (exists)", flush=True)
                    continue

                t0 = time.perf_counter()
                try:
                    mesh = pipeline.run(
                        rgba_img,
                        seed=seed,
                        preprocess_image=True,
                        pipeline_type=pipe_type,
                    )[0]
                    t_infer = time.perf_counter() - t0

                    t1 = time.perf_counter()
                    glb = to_glb_commercial(
                        vertices=mesh.vertices,
                        faces=mesh.faces,
                        attr_volume=mesh.attrs,
                        coords=mesh.coords,
                        attr_layout=mesh.layout,
                        voxel_size=mesh.voxel_size,
                        aabb=[[-0.5, -0.5, -0.5], [0.5, 0.5, 0.5]],
                        decimation_target=dec_target,
                        texture_size=args.texture_size,
                        remesh=args.remesh,
                        remesh_band=1,
                        remesh_project=0.0,
                        verbose=False,
                    )
                    glb.export(out_glb)
                    t_export = time.perf_counter() - t1

                    rec = {
                        "name": cname,
                        "item_id": item_id,
                        "pipeline_type": pipe_type,
                        "seed": seed,
                        "target_tris": dec_target,
                        "texture_size": args.texture_size,
                        "remesh": args.remesh,
                        "infer_seconds": round(t_infer, 2),
                        "export_seconds": round(t_export, 2),
                        "total_seconds": round(t_infer + t_export, 2),
                        "raw_vertices": int(len(glb.vertices)),
                        "raw_faces": int(len(glb.faces)),
                        "glb_size_bytes": os.path.getsize(out_glb),
                        "ok": True,
                    }
                    print(
                        f"[a2_candidates] OK {cname} | tris={rec['raw_faces']} | infer={rec['infer_seconds']}s export={rec['export_seconds']}s | {rec['glb_size_bytes']}B",
                        flush=True,
                    )
                except Exception as e:
                    rec = {
                        "name": cname,
                        "item_id": item_id,
                        "pipeline_type": pipe_type,
                        "seed": seed,
                        "ok": False,
                        "error": f"{type(e).__name__}: {e}",
                    }
                    print(f"[a2_candidates] FAIL {cname}: {rec['error']}", flush=True)
                finally:
                    gc.collect()
                    torch.cuda.empty_cache()

                records.append(rec)
                with open(manifest_path, "w", encoding="utf-8") as f:
                    json.dump(
                        {
                            "item_id": item_id,
                            "concept": img_path,
                            "target_tris": dec_target,
                            "candidates": records,
                        },
                        f,
                        indent=2,
                        ensure_ascii=False,
                    )

        summary["items"][item_id] = {
            "total": len(records),
            "ok": sum(1 for r in records if r.get("ok")),
            "manifest": manifest_path,
        }

    summary["peak_vram_nvidia_smi_mib"] = monitor.stop()
    summary_path = os.path.join(args.work_root, "batch1_gen_summary.json")
    with open(summary_path, "w", encoding="utf-8") as f:
        json.dump(summary, f, indent=2, ensure_ascii=False)
    print(f"[a2_candidates] DONE peak_vram={summary['peak_vram_nvidia_smi_mib']} MiB -> {summary_path}", flush=True)


if __name__ == "__main__":
    main()
