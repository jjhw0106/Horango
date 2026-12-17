"""
Commercial-safe local TRELLIS.2 Image-to-3D runner (RTX 6000 Ada / WSL2).

Guarantees:
- Never downloads or loads briaai/RMBG-2.0 (CC BY-NC 4.0).
- Never imports NVlabs/nvdiffrast or NVlabs/nvdiffrec (Non-Commercial).
- Uses only MIT/BSD/Apache + Meta DINOv3 License components.
- Measures actual GPU peak VRAM via nvidia-smi polling and exact elapsed seconds.
"""

import argparse
import json
import os
import subprocess
import sys
import threading
import time

# Default to RTX 6000 Ada (GPU 1) if not explicitly overridden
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


class NvidiaSmiVramMonitor:
    """Poll actual GPU VRAM usage via nvidia-smi in a background thread."""

    def __init__(self, gpu_index: int = 1, interval: float = 0.25):
        self.gpu_index = gpu_index
        self.interval = interval
        self.peak_mib = 0
        self.samples = []
        self._stop = threading.Event()
        self._thread = None

    def _query_once(self) -> int:
        try:
            out = subprocess.check_output(
                [
                    "nvidia-smi",
                    f"--id={self.gpu_index}",
                    "--query-gpu=memory.used",
                    "--format=csv,noheader,nounits",
                ],
                text=True,
                stderr=subprocess.DEVNULL,
            ).strip()
            return int(out.splitlines()[0].strip())
        except Exception:
            return 0

    def _loop(self):
        while not self._stop.is_set():
            val = self._query_once()
            if val > 0:
                self.samples.append(val)
                if val > self.peak_mib:
                    self.peak_mib = val
            self._stop.wait(self.interval)

    def start(self):
        val = self._query_once()
        if val > 0:
            self.peak_mib = val
            self.samples.append(val)
        self._thread = threading.Thread(target=self._loop, daemon=True)
        self._thread.start()

    def stop(self) -> int:
        self._stop.set()
        if self._thread is not None:
            self._thread.join(timeout=2.0)
        return self.peak_mib


def load_commercial_safe_pipeline(model_path: str, dinov3_override: str = "", low_vram: bool = False):
    """
    Load Trellis2ImageTo3DPipeline while completely disabling briaai/RMBG-2.0.
    On 48GB RTX 6000 Ada, low_vram=False keeps models resident for fastest inference.
    """
    import trellis2.pipelines.rembg as rembg_mod
    from trellis2.pipelines import Trellis2ImageTo3DPipeline

    # Disable non-commercial BiRefNet/RMBG-2.0 loading completely
    rembg_mod.BiRefNet = lambda *args, **kwargs: None

    if dinov3_override:
        from trellis2.modules import image_feature_extractor

        orig_dinov3 = image_feature_extractor.DinoV3FeatureExtractor

        class _LocalDinoV3(orig_dinov3):
            def __init__(self, model_name: str, image_size=512):
                super().__init__(dinov3_override, image_size=image_size)

        image_feature_extractor.DinoV3FeatureExtractor = _LocalDinoV3

    pipeline = Trellis2ImageTo3DPipeline.from_pretrained(model_path)
    pipeline.low_vram = low_vram
    pipeline.cuda()
    return pipeline


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--image", required=True, help="Input PNG image path")
    parser.add_argument("--output-glb", required=True, help="Output raw GLB path")
    parser.add_argument("--model", default="microsoft/TRELLIS.2-4B", help="HF repo ID or local path")
    parser.add_argument("--dinov3", default="", help="Optional local path for DINOv3 weights")
    parser.add_argument("--seed", type=int, default=42)
    parser.add_argument(
        "--pipeline-type",
        default="1024_cascade",
        choices=["512", "1024", "1024_cascade", "1536_cascade"],
    )
    parser.add_argument("--texture-size", type=int, default=2048)
    parser.add_argument("--decimation-target", type=int, default=100000)
    parser.add_argument("--remesh", action="store_true", default=True)
    parser.add_argument("--no-remesh", action="store_false", dest="remesh")
    parser.add_argument("--remesh-project", type=float, default=0.0)
    parser.add_argument("--remove-bg", action="store_true", default=True)
    parser.add_argument("--no-remove-bg", action="store_false", dest="remove_bg")
    parser.add_argument("--bg-tol", type=int, default=20)
    parser.add_argument("--save-preproc", default="", help="Optional path to save RGBA preprocessed image")
    parser.add_argument("--low-vram", action="store_true", default=False)
    parser.add_argument("--gpu-index", type=int, default=1, help="Physical GPU index for nvidia-smi monitoring")
    parser.add_argument("--metrics-json", default="", help="Optional path to write timing & VRAM JSON")
    args = parser.parse_args()

    monitor = NvidiaSmiVramMonitor(gpu_index=args.gpu_index, interval=0.25)
    monitor.start()

    t0 = time.perf_counter()
    pipeline = load_commercial_safe_pipeline(args.model, dinov3_override=args.dinov3, low_vram=args.low_vram)
    t_load = time.perf_counter() - t0

    raw_img = Image.open(args.image)
    if args.remove_bg:
        if raw_img.mode == "RGBA" and not (raw_img.getextrema()[3][0] == 255):
            rgba_img = raw_img
        else:
            rgba_img = remove_solid_bg(raw_img, tol=args.bg_tol)
    else:
        rgba_img = raw_img.convert("RGBA")

    if args.save_preproc:
        os.makedirs(os.path.dirname(os.path.abspath(args.save_preproc)), exist_ok=True)
        rgba_img.save(args.save_preproc)

    t1 = time.perf_counter()
    mesh = pipeline.run(
        rgba_img,
        seed=args.seed,
        preprocess_image=True,
        pipeline_type=args.pipeline_type,
    )[0]
    t_infer = time.perf_counter() - t1

    t2 = time.perf_counter()
    glb = to_glb_commercial(
        vertices=mesh.vertices,
        faces=mesh.faces,
        attr_volume=mesh.attrs,
        coords=mesh.coords,
        attr_layout=mesh.layout,
        voxel_size=mesh.voxel_size,
        aabb=[[-0.5, -0.5, -0.5], [0.5, 0.5, 0.5]],
        decimation_target=args.decimation_target,
        texture_size=args.texture_size,
        remesh=args.remesh,
        remesh_band=1,
        remesh_project=args.remesh_project,
        verbose=True,
    )
    os.makedirs(os.path.dirname(os.path.abspath(args.output_glb)), exist_ok=True)
    glb.export(args.output_glb)
    t_export = time.perf_counter() - t2

    peak_vram_mib = monitor.stop()
    torch_peak_mib = round(torch.cuda.max_memory_allocated() / (1024 * 1024), 1)

    metrics = {
        "image": args.image,
        "output_glb": args.output_glb,
        "seed": args.seed,
        "pipeline_type": args.pipeline_type,
        "texture_size": args.texture_size,
        "decimation_target": args.decimation_target,
        "remesh": args.remesh,
        "remove_bg": args.remove_bg,
        "load_seconds": round(t_load, 2),
        "infer_seconds": round(t_infer, 2),
        "export_seconds": round(t_export, 2),
        "total_gen_seconds": round(t_infer + t_export, 2),
        "peak_vram_nvidia_smi_mib": peak_vram_mib,
        "peak_vram_torch_alloc_mib": torch_peak_mib,
        "raw_vertices": int(len(glb.vertices)),
        "raw_faces": int(len(glb.faces)),
        "glb_size_bytes": os.path.getsize(args.output_glb),
    }
    print("TRELLIS2_METRICS_JSON=" + json.dumps(metrics, ensure_ascii=False))
    if args.metrics_json:
        os.makedirs(os.path.dirname(os.path.abspath(args.metrics_json)), exist_ok=True)
        with open(args.metrics_json, "w", encoding="utf-8") as f:
            json.dump(metrics, f, indent=2, ensure_ascii=False)


if __name__ == "__main__":
    main()
