"""
Commercial-safe preprocessing and GLB export helpers for TRELLIS.2.

Avoids non-commercial dependencies:
- Replaces briaai/RMBG-2.0 (CC BY-NC 4.0) with edge flood-fill + largest-component
  matting tailored to Horango's solid #D9D9D9 concept art background.
- Replaces NVlabs/nvdiffrast (NVIDIA Source Code License, non-commercial) in
  o_voxel.postprocess.to_glb() with a pure OpenCV + PyTorch 2D UV triangle
  barycentric rasterizer (Apache-2.0 / BSD-3 / MIT stack only).
"""

from typing import Dict, Tuple, Union
import cv2
import numpy as np
import torch
from PIL import Image
import trimesh
import trimesh.visual
from tqdm import tqdm


def remove_solid_bg(
    pil_img: Image.Image,
    tol: int = 20,
    min_component_ratio: float = 0.01,
    feather_px: int = 1,
) -> Image.Image:
    """
    Remove a solid uniform background (e.g. #D9D9D9 in Horango conceptArt)
    via border flood-fill and remove disconnected corner watermarks (e.g. Gemini sparkle).

    Returns an RGBA PIL Image.
    """
    rgb = np.array(pil_img.convert("RGB"), dtype=np.uint8)
    h, w = rgb.shape[:2]

    # Sample 4 corner patches (10x10) to estimate background color robustly
    corners = np.concatenate(
        [
            rgb[:10, :10].reshape(-1, 3),
            rgb[:10, -10:].reshape(-1, 3),
            rgb[-10:, :10].reshape(-1, 3),
            rgb[-10:, -10:].reshape(-1, 3),
        ],
        axis=0,
    )
    bg_color = np.median(corners, axis=0).astype(np.float32)

    # Distance from estimated background color (Chebyshev / L_inf norm)
    diff = np.max(np.abs(rgb.astype(np.float32) - bg_color[None, None, :]), axis=-1)
    is_bg_candidate = (diff <= tol).astype(np.uint8)

    # Flood-fill only from image border pixels that match background
    bg_mask = np.zeros((h + 2, w + 2), dtype=np.uint8)
    work = is_bg_candidate.copy()
    for x in range(w):
        if work[0, x] == 1 and bg_mask[1, x + 1] == 0:
            cv2.floodFill(work, bg_mask, (x, 0), 2)
        if work[h - 1, x] == 1 and bg_mask[h, x + 1] == 0:
            cv2.floodFill(work, bg_mask, (x, h - 1), 2)
    for y in range(h):
        if work[y, 0] == 1 and bg_mask[y + 1, 1] == 0:
            cv2.floodFill(work, bg_mask, (0, y), 2)
        if work[y, w - 1] == 1 and bg_mask[y + 1, w] == 0:
            cv2.floodFill(work, bg_mask, (w - 1, y), 2)

    fg_mask = (bg_mask[1:-1, 1:-1] == 0).astype(np.uint8)

    # Also remove enclosed interior background holes (e.g. between tree branches,
    # ribcage bones, bowstring & arm) using a tight achromatic match to bg_color.
    # Horango #D9D9D9 background has near-zero chroma (max-min <= 8) and brightness ~217,
    # distinct from warm bones (#EDE3CC, chroma ~33) and darker rocks (#8E8C78).
    chroma = rgb.max(axis=-1).astype(np.int16) - rgb.min(axis=-1).astype(np.int16)
    interior_bg = ((fg_mask == 1) & (diff <= min(12, tol)) & (chroma <= 8)).astype(np.uint8)
    n_holes, hole_labels, hole_stats, _ = cv2.connectedComponentsWithStats(interior_bg, connectivity=8)
    for lbl_idx in range(1, n_holes):
        if int(hole_stats[lbl_idx, cv2.CC_STAT_AREA]) >= 25:
            fg_mask[hole_labels == lbl_idx] = 0

    # Connected-component filter: drop small disconnected artifacts like corner watermarks
    num_labels, labels, stats, _ = cv2.connectedComponentsWithStats(fg_mask, connectivity=8)
    if num_labels > 1:
        areas = stats[1:, cv2.CC_STAT_AREA]
        max_area = int(areas.max())
        keep = np.zeros_like(fg_mask)
        for lbl_idx in range(1, num_labels):
            area = int(stats[lbl_idx, cv2.CC_STAT_AREA])
            if area >= max(64, int(max_area * min_component_ratio)):
                keep[labels == lbl_idx] = 1
        fg_mask = keep

    # Slight 1-px erosion on edge alpha to suppress #D9D9D9 anti-aliasing halo
    alpha = (fg_mask * 255).astype(np.uint8)
    if feather_px > 0:
        kernel = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (3, 3))
        eroded = cv2.erode(fg_mask, kernel, iterations=feather_px)
        border = (fg_mask > 0) & (eroded == 0)
        # Scale border alpha smoothly by distance from bg_color
        border_alpha = np.clip((diff[border] - tol * 0.6) / max(1.0, tol * 1.4), 0.0, 1.0)
        alpha[border] = (border_alpha * 255).astype(np.uint8)

    rgba = np.dstack([rgb, alpha])
    return Image.fromarray(rgba, mode="RGBA")


def _rasterize_uv_positions(
    out_vertices: torch.Tensor,
    out_faces: torch.Tensor,
    out_uvs: torch.Tensor,
    texture_size: int,
) -> Tuple[torch.Tensor, torch.Tensor]:
    """
    Commercial-safe 2D UV triangle rasterizer replacing NVlabs/nvdiffrast.

    Uses OpenCV non-antialiased convex polygon fill (24-bit encoded face ID)
    + vectorized PyTorch barycentric coordinate evaluation on GPU.

    Returns:
        mask: (H, W) bool tensor on CUDA
        valid_pos: (K, 3) float32 tensor on CUDA of interpolated 3D positions
    """
    device = out_vertices.device
    num_faces = int(out_faces.shape[0])
    if num_faces >= (1 << 24) - 1:
        raise ValueError(f"Too many faces for 24-bit face ID encoding: {num_faces}")

    uvs_np = out_uvs.detach().cpu().numpy()
    faces_np = out_faces.detach().cpu().numpy()

    # Map normalized UV [0, 1] -> pixel coords [0, texture_size]
    # Matches nvdiffrast NDC [-1, 1] -> pixel [0, texture_size] where v=0 is row 0
    tri_uv_px = uvs_np[faces_np] * float(texture_size)  # (F, 3, 2)

    # Encode (face_id + 1) into 3-channel uint8 image for exact cv2.fillConvexPoly
    canvas = np.zeros((texture_size, texture_size, 3), dtype=np.uint8)
    tri_int = np.round(tri_uv_px).astype(np.int32)

    # Rasterize every UV triangle with 24-bit face_id + 1
    for fid in range(num_faces):
        code = fid + 1
        color = (code & 0xFF, (code >> 8) & 0xFF, (code >> 16) & 0xFF)
        cv2.fillConvexPoly(canvas, tri_int[fid], color, lineType=cv2.LINE_8)

    fid_map = (
        canvas[:, :, 0].astype(np.int32)
        | (canvas[:, :, 1].astype(np.int32) << 8)
        | (canvas[:, :, 2].astype(np.int32) << 16)
    )

    fid_t = torch.from_numpy(fid_map).to(device=device, dtype=torch.int64)
    mask = fid_t > 0
    ys, xs = torch.nonzero(mask, as_tuple=True)
    fids = fid_t[ys, xs] - 1  # (K,)

    # Pixel center coordinates in normalized [0, 1] UV space
    px_u = (xs.float() + 0.5) / float(texture_size)
    px_v = (ys.float() + 0.5) / float(texture_size)

    # Fetch triangle UVs and 3D vertices on GPU
    f_verts = out_faces[fids].long()  # (K, 3)
    uv0 = out_uvs[f_verts[:, 0]]
    uv1 = out_uvs[f_verts[:, 1]]
    uv2 = out_uvs[f_verts[:, 2]]

    # 2D barycentric coordinates
    v0 = uv1 - uv0
    v1 = uv2 - uv0
    v2 = torch.stack([px_u, px_v], dim=-1) - uv0

    denom = v0[:, 0] * v1[:, 1] - v1[:, 0] * v0[:, 1]
    safe_denom = torch.where(denom.abs() > 1e-12, denom, torch.ones_like(denom))
    b1 = (v2[:, 0] * v1[:, 1] - v1[:, 0] * v2[:, 1]) / safe_denom
    b2 = (v0[:, 0] * v2[:, 1] - v2[:, 0] * v0[:, 1]) / safe_denom
    b0 = 1.0 - b1 - b2

    # Clamp boundary pixels slightly outside due to integer raster rounding
    degenerate = denom.abs() <= 1e-12
    b0 = torch.where(degenerate, torch.full_like(b0, 1.0 / 3.0), b0.clamp(0.0, 1.0))
    b1 = torch.where(degenerate, torch.full_like(b1, 1.0 / 3.0), b1.clamp(0.0, 1.0))
    b2 = torch.where(degenerate, torch.full_like(b2, 1.0 / 3.0), b2.clamp(0.0, 1.0))
    bsum = (b0 + b1 + b2).clamp(min=1e-8)
    b0, b1, b2 = b0 / bsum, b1 / bsum, b2 / bsum

    p0 = out_vertices[f_verts[:, 0]]
    p1 = out_vertices[f_verts[:, 1]]
    p2 = out_vertices[f_verts[:, 2]]
    valid_pos = b0[:, None] * p0 + b1[:, None] * p1 + b2[:, None] * p2

    return mask, valid_pos


def to_glb_commercial(
    vertices: torch.Tensor,
    faces: torch.Tensor,
    attr_volume: torch.Tensor,
    coords: torch.Tensor,
    attr_layout: Dict[str, slice],
    aabb: Union[list, tuple, np.ndarray, torch.Tensor],
    voxel_size: Union[float, list, tuple, np.ndarray, torch.Tensor] = None,
    grid_size: Union[int, list, tuple, np.ndarray, torch.Tensor] = None,
    decimation_target: int = 100000,
    texture_size: int = 2048,
    remesh: bool = True,
    remesh_band: float = 1,
    remesh_project: float = 0.9,
    mesh_cluster_threshold_cone_half_angle_rad: float = np.radians(90.0),
    mesh_cluster_refine_iterations: int = 0,
    mesh_cluster_global_iterations: int = 1,
    mesh_cluster_smooth_strength: int = 1,
    verbose: bool = False,
    use_tqdm: bool = False,
) -> trimesh.Trimesh:
    """
    Drop-in commercial-safe replacement for o_voxel.postprocess.to_glb().
    Uses only MIT/BSD/Apache libraries (cumesh, flex_gemm, opencv, trimesh, torch).
    """
    import cumesh
    from flex_gemm.ops.grid_sample import grid_sample_3d

    if isinstance(aabb, (list, tuple)):
        aabb = np.array(aabb)
    if isinstance(aabb, np.ndarray):
        aabb = torch.tensor(aabb, dtype=torch.float32, device=coords.device)

    if voxel_size is not None:
        if isinstance(voxel_size, float):
            voxel_size = [voxel_size, voxel_size, voxel_size]
        if isinstance(voxel_size, (list, tuple)):
            voxel_size = np.array(voxel_size)
        if isinstance(voxel_size, np.ndarray):
            voxel_size = torch.tensor(voxel_size, dtype=torch.float32, device=coords.device)
        grid_size = ((aabb[1] - aabb[0]) / voxel_size).round().int()
    else:
        assert grid_size is not None
        if isinstance(grid_size, int):
            grid_size = [grid_size, grid_size, grid_size]
        if isinstance(grid_size, (list, tuple)):
            grid_size = np.array(grid_size)
        if isinstance(grid_size, np.ndarray):
            grid_size = torch.tensor(grid_size, dtype=torch.int32, device=coords.device)
        voxel_size = (aabb[1] - aabb[0]) / grid_size

    if use_tqdm:
        pbar = tqdm(total=6, desc="Extracting GLB (commercial-safe)")
    if verbose:
        print(f"Original mesh: {vertices.shape[0]} vertices, {faces.shape[0]} faces")

    vertices = vertices.cuda()
    faces = faces.cuda()

    mesh = cumesh.CuMesh()
    mesh.init(vertices, faces)
    mesh.fill_holes(max_hole_perimeter=3e-2)
    vertices, faces = mesh.read()
    if use_tqdm:
        pbar.update(1)

    bvh = cumesh.cuBVH(vertices, faces)
    if use_tqdm:
        pbar.update(1)

    if not remesh:
        mesh.simplify(decimation_target * 3, verbose=verbose)
        mesh.remove_duplicate_faces()
        mesh.repair_non_manifold_edges()
        mesh.remove_small_connected_components(1e-4)
        mesh.fill_holes(max_hole_perimeter=0.25)
        mesh.simplify(decimation_target, verbose=verbose)
        mesh.remove_duplicate_faces()
        mesh.repair_non_manifold_edges()
        mesh.remove_small_connected_components(1e-4)
        mesh.fill_holes(max_hole_perimeter=0.50)
        mesh.unify_face_orientations()
    else:
        center = aabb.mean(dim=0)
        scale = (aabb[1] - aabb[0]).max().item()
        resolution = grid_size.max().item()
        mesh.init(
            *cumesh.remeshing.remesh_narrow_band_dc(
                vertices,
                faces,
                center=center,
                scale=(resolution + 3 * remesh_band) / resolution * scale,
                resolution=resolution,
                band=remesh_band,
                project_back=remesh_project,
                verbose=verbose,
                bvh=bvh,
            )
        )
        mesh.simplify(decimation_target, verbose=verbose)
        mesh.remove_duplicate_faces()
        mesh.repair_non_manifold_edges()
        mesh.remove_small_connected_components(1e-4)
        mesh.fill_holes(max_hole_perimeter=0.50)
        mesh.unify_face_orientations()

    if verbose:
        print(f"After cleaning/simplifying: {mesh.num_vertices} vertices, {mesh.num_faces} faces")
    if use_tqdm:
        pbar.update(1)

    out_vertices, out_faces, out_uvs, out_vmaps = mesh.uv_unwrap(
        compute_charts_kwargs={
            "threshold_cone_half_angle_rad": mesh_cluster_threshold_cone_half_angle_rad,
            "refine_iterations": mesh_cluster_refine_iterations,
            "global_iterations": mesh_cluster_global_iterations,
            "smooth_strength": mesh_cluster_smooth_strength,
        },
        return_vmaps=True,
        verbose=verbose,
    )
    out_vertices = out_vertices.cuda()
    out_faces = out_faces.cuda()
    out_uvs = out_uvs.cuda()
    out_vmaps = out_vmaps.cuda()
    mesh.compute_vertex_normals()
    out_normals = mesh.read_vertex_normals()[out_vmaps]
    if use_tqdm:
        pbar.update(1)

    # Commercial-safe UV rasterization (no nvdiffrast)
    mask, valid_pos = _rasterize_uv_positions(out_vertices, out_faces, out_uvs, texture_size)

    _, face_id, uvw = bvh.unsigned_distance(valid_pos, return_uvw=True)
    orig_tri_verts = vertices[faces[face_id.long()]]
    valid_pos = (orig_tri_verts * uvw.unsqueeze(-1)).sum(dim=1)

    attrs = torch.zeros(texture_size, texture_size, attr_volume.shape[1], device="cuda")
    attrs[mask] = grid_sample_3d(
        attr_volume,
        torch.cat([torch.zeros_like(coords[:, :1]), coords], dim=-1),
        shape=torch.Size([1, attr_volume.shape[1], *grid_size.tolist()]),
        grid=((valid_pos - aabb[0]) / voxel_size).reshape(1, -1, 3),
        mode="trilinear",
    )
    if use_tqdm:
        pbar.update(1)

    mask_np = mask.cpu().numpy()
    base_color = np.clip(attrs[..., attr_layout["base_color"]].cpu().numpy() * 255, 0, 255).astype(np.uint8)
    metallic = np.clip(attrs[..., attr_layout["metallic"]].cpu().numpy() * 255, 0, 255).astype(np.uint8)
    roughness = np.clip(attrs[..., attr_layout["roughness"]].cpu().numpy() * 255, 0, 255).astype(np.uint8)
    alpha = np.clip(attrs[..., attr_layout["alpha"]].cpu().numpy() * 255, 0, 255).astype(np.uint8)

    mask_inv = (~mask_np).astype(np.uint8)
    base_color = cv2.inpaint(base_color, mask_inv, 8, cv2.INPAINT_TELEA)
    metallic = cv2.inpaint(metallic, mask_inv, 3, cv2.INPAINT_TELEA)[..., None]
    roughness = cv2.inpaint(roughness, mask_inv, 3, cv2.INPAINT_TELEA)[..., None]
    alpha = cv2.inpaint(alpha, mask_inv, 3, cv2.INPAINT_TELEA)[..., None]

    material = trimesh.visual.material.PBRMaterial(
        baseColorTexture=Image.fromarray(np.concatenate([base_color, alpha], axis=-1)),
        baseColorFactor=np.array([255, 255, 255, 255], dtype=np.uint8),
        metallicRoughnessTexture=Image.fromarray(np.concatenate([np.zeros_like(metallic), roughness, metallic], axis=-1)),
        metallicFactor=1.0,
        roughnessFactor=1.0,
        alphaMode="OPAQUE",
        doubleSided=True if not remesh else False,
    )

    vertices_np = out_vertices.cpu().numpy()
    faces_np = out_faces.cpu().numpy()
    uvs_np = out_uvs.cpu().numpy()
    normals_np = out_normals.cpu().numpy()

    vertices_np[:, 1], vertices_np[:, 2] = vertices_np[:, 2], -vertices_np[:, 1]
    normals_np[:, 1], normals_np[:, 2] = normals_np[:, 2], -normals_np[:, 1]
    uvs_np[:, 1] = 1.0 - uvs_np[:, 1]

    textured_mesh = trimesh.Trimesh(
        vertices=vertices_np,
        faces=faces_np,
        vertex_normals=normals_np,
        process=False,
        visual=trimesh.visual.TextureVisuals(uv=uvs_np, material=material),
    )
    if use_tqdm:
        pbar.update(1)
        pbar.close()

    return textured_mesh
