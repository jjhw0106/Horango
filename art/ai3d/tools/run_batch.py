"""
Reusable commercial-safe batch 3D generation & Blender cleanup pipeline for Horango.

Reads asset list & settings from art/ai3d/tools/assets_config.json:
1. Loads TRELLIS.2-4B once on RTX 6000 Ada (GPU 1), skipping non-commercial RMBG-2.0 / nvdiffrast / nvdiffrec.
2. Removes #D9D9D9 solid background & corner watermark cleanly via remove_solid_bg().
3. Exports raw high-poly GLB to C:\\workspace\\00. tools\\work\\raw\\ (kept outside git repo).
4. Runs Blender 4.5.17 headless to normalize height/origin (Z=0), decimate to target triangles,
   strip Metallic/Roughness maps, keep single Base Color texture, export cleaned GLB, and render 4 views.
5. Composes side-by-side comparison PNG (Concept Front | 3D Front | Side | Back | Quarter 45°).
6. Saves per-asset and aggregate exact measured metrics JSON.
"""

import argparse
from concurrent.futures import ThreadPoolExecutor
import json
import os
import subprocess
import sys
import threading
import time

os.environ.setdefault("CUDA_DEVICE_ORDER", "PCI_BUS_ID")
os.environ.setdefault("CUDA_VISIBLE_DEVICES", "1")
os.environ.setdefault("PYTORCH_CUDA_ALLOC_CONF", "expandable_segments:True")
os.environ.setdefault("HF_HOME", "/mnt/c/workspace/00. tools/hf_cache")

TOOLS_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(TOOLS_DIR, "..", "..", ".."))
TRELLIS_REPO = "/mnt/c/workspace/00. tools/TRELLIS.2"
BLENDER_EXE = "/mnt/c/workspace/00. tools/blender-4.5.17-windows-x64/blender.exe"
WORK_ROOT = "/mnt/c/workspace/00. tools/work"

for p in (TRELLIS_REPO, TOOLS_DIR):
    if p not in sys.path:
        sys.path.insert(0, p)

from PIL import Image
import torch

from commercial_safe_export import remove_solid_bg, to_glb_commercial
from run_trellis2 import NvidiaSmiVramMonitor, load_commercial_safe_pipeline


def wsl_to_win(path: str) -> str:
    ap = os.path.abspath(path)
    if ap.startswith("/mnt/") and len(ap) > 6 and ap[6] == "/":
        drive = ap[5].upper()
        rest = ap[7:].replace("/", "\\")
        return f"{drive}:\\{rest}"
    return ap


def run_blender_cleanup(
    raw_glb: str,
    out_glb: str,
    render_dir: str,
    stats_json: str,
    height_m: float,
    target_tris: int,
    tex_size: int,
    rot_z: float = 0.0,
    render_res: int = 768,
    samples: int = 32,
):
    script_win = wsl_to_win(os.path.join(TOOLS_DIR, "blender_cleanup_render.py"))
    cmd = [
        BLENDER_EXE,
        "--background",
        "--python",
        script_win,
        "--",
        "--input",
        wsl_to_win(raw_glb),
        "--output-glb",
        wsl_to_win(out_glb),
        "--render-dir",
        wsl_to_win(render_dir),
        "--height-m",
        str(height_m),
        "--target-tris",
        str(target_tris),
        "--tex-size",
        str(tex_size),
        "--rot-z",
        str(rot_z),
        "--render-res",
        str(render_res),
        "--samples",
        str(samples),
        "--stats-json",
        wsl_to_win(stats_json),
    ]
    subprocess.run(cmd, check=True, stdin=subprocess.DEVNULL)
    with open(stats_json, "r", encoding="utf-8") as f:
        return json.load(f)


def run_compare_sheet(concept_png: str, render_dir: str, out_png: str, title: str):
    cmd = [
        sys.executable,
        os.path.join(TOOLS_DIR, "make_compare_sheet.py"),
        "--concept",
        concept_png,
        "--render-dir",
        render_dir,
        "--output",
        out_png,
        "--title",
        title,
    ]
    subprocess.run(cmd, check=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--config", default=os.path.join(TOOLS_DIR, "assets_config.json"))
    parser.add_argument("--only", nargs="*", default=None, help="Optional subset of asset IDs to run")
    parser.add_argument("--skip-existing", action="store_true", default=False)
    parser.add_argument("--model", default="microsoft/TRELLIS.2-4B")
    parser.add_argument("--dinov3", default="")
    parser.add_argument("--low-vram", action="store_true", default=False)
    parser.add_argument("--gpu-index", type=int, default=1)
    parser.add_argument("--raw-decimation", type=int, default=0, help="If >0, override per-asset CuMesh decimation target; 0 uses asset target_tris directly before UV baking (best UV quality)")
    parser.add_argument("--raw-tex-size", type=int, default=1024)
    parser.add_argument("--rot-z", type=float, default=0.0)
    parser.add_argument("--blender-workers", type=int, default=4, help="Parallel CPU workers for Blender cleanup/render")
    parser.add_argument("--results-json", default=os.path.join(WORK_ROOT, "batch_results.json"))
    args = parser.parse_args()

    with open(args.config, "r", encoding="utf-8") as f:
        cfg = json.load(f)

    assets = cfg["assets"]
    if args.only:
        only_set = set(args.only)
        assets = [a for a in assets if a["id"] in only_set]

    # Load previous results if resuming
    results_map = {}
    if os.path.exists(args.results_json):
        try:
            prev = json.load(open(args.results_json, "r", encoding="utf-8"))
            for r in prev.get("results", []):
                results_map[r["id"]] = r
        except Exception:
            pass

    t_load0 = time.perf_counter()
    pipeline = load_commercial_safe_pipeline(args.model, dinov3_override=args.dinov3, low_vram=args.low_vram)
    load_seconds = round(time.perf_counter() - t_load0, 2)
    print(f"[BATCH] Pipeline loaded in {load_seconds}s. Targets: {len(assets)}, Blender workers: {args.blender_workers}", flush=True)

    lock = threading.Lock()
    futures = []

    def _save_results():
        with lock:
            with open(args.results_json, "w", encoding="utf-8") as f:
                json.dump(
                    {"load_seconds": load_seconds, "results": list(results_map.values())},
                    f,
                    indent=2,
                    ensure_ascii=False,
                )

    def _postprocess_asset(asset, concept_png, raw_glb, out_glb, render_dir, compare_png, stats_json, gen_info):
        aid = asset["id"]
        cat = asset["category"]
        t2 = time.perf_counter()
        bstats = run_blender_cleanup(
            raw_glb=raw_glb,
            out_glb=out_glb,
            render_dir=render_dir,
            stats_json=stats_json,
            height_m=asset["height_m"],
            target_tris=asset["target_tris"],
            tex_size=asset.get("tex_size", 1024),
            rot_z=asset.get("rot_z", args.rot_z),
        )
        t_blender = time.perf_counter() - t2

        title = (
            f"{aid} ({asset['name_ko']}) | "
            f"{bstats['final_triangles']} tris | "
            f"H={bstats['dimensions_m'][2]:.2f}m | "
            f"tex={asset.get('tex_size', 1024)}px | seed={asset.get('seed', 42)}"
        )
        run_compare_sheet(concept_png, render_dir, compare_png, title)

        rec = {
            "id": aid,
            "name_ko": asset["name_ko"],
            "category": cat,
            "group": asset["group"],
            "seed": asset.get("seed", 42),
            "pipeline_type": asset.get("pipeline_type", "1024_cascade"),
            "height_target_m": asset["height_m"],
            "dimensions_m": bstats["dimensions_m"],
            "bbox_min": bstats["bbox_min"],
            "raw_triangles": bstats["raw_triangles"],
            "final_triangles": bstats["final_triangles"],
            "tri_range": [asset["tri_min"], asset["tri_max"]],
            "tex_size": asset.get("tex_size", 1024),
            "glb_path": os.path.relpath(out_glb, REPO_ROOT).replace("\\", "/"),
            "glb_size_kb": round(bstats["glb_size_bytes"] / 1024.0, 1),
            "compare_png": os.path.relpath(compare_png, REPO_ROOT).replace("\\", "/"),
            "infer_seconds": gen_info["infer_seconds"],
            "export_seconds": gen_info["export_seconds"],
            "blender_seconds": round(t_blender, 2),
            "total_seconds": round(gen_info["infer_seconds"] + gen_info["export_seconds"] + t_blender, 2),
            "peak_vram_nvidia_smi_mib": gen_info["peak_vram_nvidia_smi_mib"],
            "peak_vram_torch_alloc_mib": gen_info["peak_vram_torch_alloc_mib"],
        }
        with lock:
            results_map[aid] = rec
        _save_results()
        print(
            f"[DONE] {aid}: {rec['final_triangles']} tris, H={rec['dimensions_m'][2]}m, "
            f"gen={gen_info['infer_seconds']+gen_info['export_seconds']:.1f}s blender={t_blender:.1f}s "
            f"peakVRAM={gen_info['peak_vram_nvidia_smi_mib']}MiB",
            flush=True,
        )
        return rec

    with ThreadPoolExecutor(max_workers=max(1, args.blender_workers)) as pool:
        for idx, asset in enumerate(assets, 1):
            aid = asset["id"]
            cat = asset["category"]
            out_dir = os.path.join(REPO_ROOT, "art", "ai3d", cat, aid)
            out_glb = os.path.join(out_dir, f"{aid}.glb")
            compare_png = os.path.join(out_dir, f"{aid}_compare.png")

            if args.skip_existing and os.path.exists(out_glb) and os.path.exists(compare_png):
                print(f"[{idx}/{len(assets)}] SKIP {aid} (already exists)", flush=True)
                continue

            print(f"[{idx}/{len(assets)}] GPU generating {aid} ({asset['name_ko']})...", flush=True)
            concept_png = os.path.join(REPO_ROOT, asset["front_image"])
            preproc_png = os.path.join(WORK_ROOT, "preproc", f"{aid}_front_rgba.png")
            raw_glb = os.path.join(WORK_ROOT, "raw", f"{aid}_raw.glb")
            render_dir = os.path.join(out_dir, "renders")
            stats_json = os.path.join(WORK_ROOT, "stats", f"{aid}_blender.json")

            os.makedirs(os.path.dirname(preproc_png), exist_ok=True)
            os.makedirs(os.path.dirname(raw_glb), exist_ok=True)
            os.makedirs(os.path.dirname(stats_json), exist_ok=True)
            os.makedirs(out_dir, exist_ok=True)

            rgba = remove_solid_bg(Image.open(concept_png), tol=asset.get("bg_tol", 20))
            rgba.save(preproc_png)

            monitor = NvidiaSmiVramMonitor(gpu_index=args.gpu_index, interval=0.25)
            monitor.start()
            torch.cuda.reset_peak_memory_stats()

            t0 = time.perf_counter()
            mesh = pipeline.run(
                rgba,
                seed=asset.get("seed", 42),
                preprocess_image=True,
                pipeline_type=asset.get("pipeline_type", "1024_cascade"),
            )[0]
            t_infer = time.perf_counter() - t0

            t1 = time.perf_counter()
            cu_target = args.raw_decimation if args.raw_decimation > 0 else asset["target_tris"]
            tex_sz = asset.get("tex_size", args.raw_tex_size)
            glb = to_glb_commercial(
                vertices=mesh.vertices,
                faces=mesh.faces,
                attr_volume=mesh.attrs,
                coords=mesh.coords,
                attr_layout=mesh.layout,
                voxel_size=mesh.voxel_size,
                aabb=[[-0.5, -0.5, -0.5], [0.5, 0.5, 0.5]],
                decimation_target=cu_target,
                texture_size=tex_sz,
                remesh=asset.get("remesh", True),
                remesh_band=1,
                remesh_project=0.0,
                verbose=False,
            )
            glb.export(raw_glb)
            t_export = time.perf_counter() - t1

            peak_vram_mib = monitor.stop()
            torch_peak_mib = round(torch.cuda.max_memory_allocated() / (1024 * 1024), 1)
            del mesh, glb
            torch.cuda.empty_cache()

            gen_info = {
                "infer_seconds": round(t_infer, 2),
                "export_seconds": round(t_export, 2),
                "peak_vram_nvidia_smi_mib": peak_vram_mib,
                "peak_vram_torch_alloc_mib": torch_peak_mib,
            }
            print(
                f"[{idx}/{len(assets)}] GPU done {aid} ({t_infer:.1f}s + {t_export:.1f}s, {peak_vram_mib}MiB) -> queued Blender",
                flush=True,
            )
            futures.append(
                pool.submit(
                    _postprocess_asset,
                    asset,
                    concept_png,
                    raw_glb,
                    out_glb,
                    render_dir,
                    compare_png,
                    stats_json,
                    gen_info,
                )
            )

        # Wait for all parallel Blender cleanup & render jobs to complete
        failed = []
        for fut in futures:
            try:
                fut.result()
            except Exception as e:
                failed.append(str(e))
                print(f"[ERROR] Blender postprocess failed: {e}", flush=True)
        if failed:
            raise RuntimeError(f"{len(failed)} postprocess jobs failed: {failed[:3]}")
    print("BATCH_ALL_DONE=TRUE", flush=True)


if __name__ == "__main__":
    main()
