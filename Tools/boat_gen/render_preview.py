#!/usr/bin/env python3
"""
Vectorized orthographic cel-shaded + toon-outline preview renderer for Float Market boats.
Simulates Unity's OBJ importer (X-mirror + winding flip), Boat.prefab Y=+90deg transform,
and Portrait camera angle (Pitch 46deg, Yaw 12deg) over #1E6B73 Mekong river water.

Outputs 3 preview PNGs into docs/preview/:
  - docs/preview/boat_small_preview.png
  - docs/preview/mother_boat_preview.png
  - docs/preview/boat_skins_overview.png
"""

from __future__ import annotations

import math
import os
from typing import List, Sequence, Tuple

import numpy as np
from PIL import Image, ImageDraw, ImageFont


WATER_BG = (0x1E, 0x6B, 0x73)
WATER_LIGHT = (0x26, 0x78, 0x80)
SAND_ACCENT = (0xE5, 0xC3, 0x8E)
PANEL_BG = (0xF7, 0xEC, 0xCC)
INK_COL = np.array([0x2D, 0x21, 0x18], dtype=np.float32)


def load_obj_unity_space(obj_path: str, prefab_rot_y_deg: float = 0.0):
    """Loads OBJ and converts to Unity space: x_u = -x_obj, winding flipped, plus prefab Y rot."""
    vs, vts, vns = [], [], []
    faces = []
    with open(obj_path, "r", encoding="utf-8") as f:
        for line in f:
            s = line.strip()
            if not s:
                continue
            if s.startswith("v "):
                _, x, y, z = s.split()
                vs.append([-float(x), float(y), float(z)])
            elif s.startswith("vt "):
                _, u, v = s.split()
                vts.append([float(u), float(v)])
            elif s.startswith("vn "):
                _, nx, ny, nz = s.split()
                vns.append([-float(nx), float(ny), float(nz)])
            elif s.startswith("f "):
                toks = s.split()[1:]
                corners = []
                for tk in toks:
                    a, b, c = tk.split("/")
                    corners.append((int(a) - 1, int(b) - 1, int(c) - 1))
                # Flip winding because X was mirrored
                faces.append((corners[0], corners[2], corners[1]))

    V = np.array(vs, dtype=np.float32)
    VT = np.array(vts, dtype=np.float32)
    VN = np.array(vns, dtype=np.float32)

    if abs(prefab_rot_y_deg) > 1e-4:
        # Left-handed Unity Y rotation: (+Z -> +X for +90deg)
        th = math.radians(prefab_rot_y_deg)
        c, s = math.cos(th), math.sin(th)
        R = np.array([[c, 0.0, s], [0.0, 1.0, 0.0], [-s, 0.0, c]], dtype=np.float32)
        V = V @ R.T
        VN = VN @ R.T

    return V, VT, VN, faces


def rot_y_lh(deg: float) -> np.ndarray:
    th = math.radians(deg)
    c, s = math.cos(th), math.sin(th)
    return np.array([[c, 0.0, s], [0.0, 1.0, 0.0], [-s, 0.0, c]], dtype=np.float32)


def camera_basis_from_pitch_yaw(pitch_deg: float, yaw_deg: float):
    """Matches Unity Transform.Euler(pitch, yaw, 0) in left-handed world (+X right, +Y up, +Z fwd)."""
    p = math.radians(pitch_deg)
    y = math.radians(yaw_deg)
    # In Unity Euler(pitch, yaw, 0): Rx(pitch) followed by Ry(yaw) in LH coords
    cp, sp = math.cos(p), math.sin(p)
    cy, sy = math.cos(y), math.sin(y)
    # Forward axis (+Z rotated by Rx(p) then Ry(y))
    fwd = np.array([sy * cp, -sp, cy * cp], dtype=np.float32)
    right = np.array([cy, 0.0, -sy], dtype=np.float32)
    up = np.cross(fwd, right)  # LH: fwd x right = cam_up? Check: fwd=(0,0,1), right=(1,0,0) -> (0,1,0) YES
    up /= np.linalg.norm(up)
    return right, up, fwd


def sample_texture(img_arr: np.ndarray, uv: np.ndarray) -> np.ndarray:
    h, w, _ = img_arr.shape
    u = np.clip(uv[0], 0.0, 0.9999)
    v = np.clip(1.0 - uv[1], 0.0, 0.9999)
    px = int(u * w)
    py = int(v * h)
    return img_arr[py, px].astype(np.float32)


def hex_rgb(hx: str) -> Tuple[int, int, int]:
    h = hx.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16))


def render_meshes_ortho(
    meshes: Sequence[Tuple[np.ndarray, np.ndarray, np.ndarray, list, np.ndarray, float, Tuple[float, float, float], np.ndarray]],
    width: int,
    height: int,
    pitch_deg: float,
    yaw_deg: float,
    ortho_half_height: float,
    look_target: Tuple[float, float, float] = (0.0, 0.14, 0.0),
    bg_rgb: Tuple[int, int, int] = WATER_BG,
    ripple_rgb: Tuple[int, int, int] = WATER_LIGHT,
    bank_rgb: Tuple[int, int, int] | None = None,
    draw_water_ripples: bool = True,
) -> Image.Image:
    """
    Each item in meshes: (V, VT, VN, faces, rot_matrix_world, scale, world_offset, tex_rgb_array)
    """
    cam_r, cam_u, cam_f = camera_basis_from_pitch_yaw(pitch_deg, yaw_deg)
    light_dir = np.array([-0.42, 0.84, -0.35], dtype=np.float32)
    light_dir /= np.linalg.norm(light_dir)

    color_buf = np.zeros((height, width, 3), dtype=np.float32)
    color_buf[:, :, 0] = bg_rgb[0]
    color_buf[:, :, 1] = bg_rgb[1]
    color_buf[:, :, 2] = bg_rgb[2]

    yy, xx = np.mgrid[0:height, 0:width]
    if draw_water_ripples:
        wave = np.sin(xx * 0.045 + yy * 0.028) * np.cos(yy * 0.06 - xx * 0.02)
        mask_w = wave > 0.55
        color_buf[mask_w] = np.array(ripple_rgb, dtype=np.float32)

    if bank_rgb is not None:
        # Angled riverbanks flanking the canal (matching Yaw 12deg camera)
        tilt_x = xx - 0.16 * yy
        bank_mask = (tilt_x < width * 0.07) | (tilt_x > width * 0.77)
        color_buf[bank_mask] = np.array(bank_rgb, dtype=np.float32)

    depth_buf = np.full((height, width), 1e9, dtype=np.float32)
    id_buf = np.zeros((height, width), dtype=np.int32)
    norm_buf = np.zeros((height, width, 3), dtype=np.float32)

    aspect = width / float(height)
    half_w = ortho_half_height * aspect
    tgt = np.array(look_target, dtype=np.float32)

    obj_id = 0
    for V, VT, VN, faces, rot_w, scale, offset, tex_arr in meshes:
        obj_id += 1
        off = np.array(offset, dtype=np.float32)
        Vw = (V * scale) @ rot_w.T + off
        VNw = VN @ rot_w.T

        rel = Vw - tgt
        cam_x = rel @ cam_r
        cam_y = rel @ cam_u
        cam_z = rel @ cam_f  # greater cam_z = farther from camera

        sx = (cam_x / half_w * 0.5 + 0.5) * width
        sy = (0.5 - cam_y / ortho_half_height * 0.5) * height  # y=0 top

        for c0, c1, c2 in faces:
            i0, t0, n0 = c0
            i1, t1, n1 = c1
            i2, t2, n2 = c2

            # Verify outward normal dot cam_f < 0 (faces toward camera)
            vn_avg = (VNw[n0] + VNw[n1] + VNw[n2]) / 3.0
            if float(np.dot(vn_avg, cam_f)) >= 0.05:
                continue

            x0, y0, z0 = sx[i0], sy[i0], cam_z[i0]
            x1, y1, z1 = sx[i1], sy[i1], cam_z[i1]
            x2, y2, z2 = sx[i2], sy[i2], cam_z[i2]

            # 2D bounding box
            minx = max(0, int(math.floor(min(x0, x1, x2))))
            maxx = min(width - 1, int(math.ceil(max(x0, x1, x2))))
            miny = max(0, int(math.floor(min(y0, y1, y2))))
            maxy = min(height - 1, int(math.ceil(max(y0, y1, y2))))
            if minx > maxx or miny > maxy:
                continue

            # Signed screen area (note y goes down; in LH with flipped winding, test area sign via vn_avg)
            denom = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
            if abs(denom) < 1e-6:
                continue

            xs = np.arange(minx, maxx + 1, dtype=np.float32)[None, :] + 0.5
            ys = np.arange(miny, maxy + 1, dtype=np.float32)[:, None] + 0.5
            w0 = ((y1 - y2) * (xs - x2) + (x2 - x1) * (ys - y2)) / denom
            w1 = ((y2 - y0) * (xs - x2) + (x0 - x2) * (ys - y2)) / denom
            w2 = 1.0 - w0 - w1

            inside = (w0 >= -1e-4) & (w1 >= -1e-4) & (w2 >= -1e-4)
            if not np.any(inside):
                continue

            z_pix = w0 * z0 + w1 * z1 + w2 * z2
            sub_d = depth_buf[miny : maxy + 1, minx : maxx + 1]
            hit = inside & (z_pix < sub_d)
            if not np.any(hit):
                continue

            sub_d[hit] = z_pix[hit]
            id_buf[miny : maxy + 1, minx : maxx + 1][hit] = obj_id

            # Interpolate normal
            nx = w0 * VNw[n0, 0] + w1 * VNw[n1, 0] + w2 * VNw[n2, 0]
            ny = w0 * VNw[n0, 1] + w1 * VNw[n1, 1] + w2 * VNw[n2, 1]
            nz = w0 * VNw[n0, 2] + w1 * VNw[n1, 2] + w2 * VNw[n2, 2]
            nlen = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-8
            nx /= nlen
            ny /= nlen
            nz /= nlen

            sub_n = norm_buf[miny : maxy + 1, minx : maxx + 1]
            sub_n[hit, 0] = nx[hit]
            sub_n[hit, 1] = ny[hit]
            sub_n[hit, 2] = nz[hit]

            base_col = sample_texture(tex_arr, VT[t0])
            ndotl = nx * light_dir[0] + ny * light_dir[1] + nz * light_dir[2]
            # Crisp 2-tone toon ramp (warm lit vs soft cool-brown shadow tint)
            lit = 0.80 + 0.25 * (1.0 / (1.0 + np.exp(-24.0 * (ndotl - 0.12))))
            # Slight AO-like boost on top surfaces
            shade = np.clip(lit, 0.72, 1.04)

            sub_c = color_buf[miny : maxy + 1, minx : maxx + 1]
            sub_c[hit, 0] = np.clip(base_col[0] * shade[hit], 0, 255)
            sub_c[hit, 1] = np.clip(base_col[1] * shade[hit], 0, 255)
            sub_c[hit, 2] = np.clip(base_col[2] * shade[hit], 0, 255)

    # Silhouette toon outline (#2D2118) along boat boundary & crisp depth jumps
    fg = id_buf > 0
    outline = np.zeros_like(fg)
    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (1, 1), (-1, 1), (1, -1)):
        shifted_id = np.roll(np.roll(id_buf, dy, axis=0), dx, axis=1)
        shifted_d = np.roll(np.roll(depth_buf, dy, axis=0), dx, axis=1)
        outline |= (id_buf != shifted_id) & ((id_buf > 0) | (shifted_id > 0))
        outline |= fg & (shifted_id == id_buf) & ((shifted_d - depth_buf) > 0.085)

    # Ignore 1-px border wrap artifacts
    outline[0, :] = False
    outline[-1, :] = False
    outline[:, 0] = False
    outline[:, -1] = False

    color_buf[outline] = INK_COL
    return Image.fromarray(color_buf.astype(np.uint8), mode="RGB")


def paste_panel(canvas: Image.Image, tile: Image.Image, x: int, y: int, label: str, font) -> None:
    canvas.paste(tile, (x, y))
    draw = ImageDraw.Draw(canvas)
    draw.rectangle([x, y, x + tile.width - 1, y + tile.height - 1], outline=(0x2D, 0x21, 0x18), width=3)
    # Clean bottom caption banner
    draw.rectangle([x + 3, y + tile.height - 30, x + tile.width - 4, y + tile.height - 4], fill=(0x2D, 0x21, 0x18))
    draw.text((x + 10, y + tile.height - 24), label, fill=(0xFF, 0xF4, 0xD6), font=font)


def main() -> None:
    repo = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    skins_dir = os.path.join(repo, "Assets", "_Game", "Resources", "Textures", "BoatSkins")
    out_dir = os.path.join(repo, "docs", "preview")
    os.makedirs(out_dir, exist_ok=True)

    small_mesh = load_obj_unity_space(
        os.path.join(repo, "Assets", "_Game", "Art", "Models", "Boat_Small", "Boat_Small.obj"),
        prefab_rot_y_deg=90.0,
    )
    mother_mesh = load_obj_unity_space(
        os.path.join(repo, "Assets", "_Game", "Art", "Models", "Mother_Boat", "Mother_Boat.obj"),
        prefab_rot_y_deg=0.0,
    )

    def load_tex(name: str) -> np.ndarray:
        return np.array(Image.open(os.path.join(skins_dir, f"{name}.png")).convert("RGB"))

    font = ImageFont.load_default()
    # Portrait game direction: local +X -> World +Z (upward on screen) uses RotY(-90)
    rot_up = rot_y_lh(-90.0)

    # -----------------------------------------------------------------------
    # 1. docs/preview/boat_small_preview.png
    # -----------------------------------------------------------------------
    t_b1 = load_tex("boat_default_boat1")
    t_b2 = load_tex("boat_default_boat2")
    t_b3 = load_tex("boat_default_boat3")

    canvas_s = Image.new("RGB", (1120, 620), PANEL_BG)
    # Left: Game camera view (Pitch 46, Yaw 12) of Boats 1, 2, 3 lined up on water
    p_game = render_meshes_ortho(
        [
            (*small_mesh, rot_up, 0.96, (-0.72, 0.0, 0.0), t_b1),
            (*small_mesh, rot_up, 0.96, (0.00, 0.0, 0.0), t_b2),
            (*small_mesh, rot_up, 0.96, (0.72, 0.0, 0.0), t_b3),
        ],
        width=540, height=580, pitch_deg=46.0, yaw_deg=12.0,
        ortho_half_height=1.18, look_target=(0.0, 0.14, 0.0),
    )
    paste_panel(canvas_s, p_game, 16, 20, "Game Camera (Pitch 46 / Yaw 12) - Boat 1, 2, 3", font)

    # Top-right: 3/4 Bow view of Boat 1 (RotY(+42) turns +X bow forward-right toward camera)
    p_bow = render_meshes_ortho(
        [(*small_mesh, rot_y_lh(42.0), 1.0, (0.0, 0.0, 0.0), t_b1)],
        width=530, height=280, pitch_deg=26.0, yaw_deg=0.0,
        ortho_half_height=0.38, look_target=(0.0, 0.14, 0.0),
    )
    paste_panel(canvas_s, p_bow, 572, 20, "Boat_Small 3/4 Bow View (boat_default_boat1)", font)

    # Bottom-right: 3/4 Stern / Outboard Motor view of Boat 3 (RotY(-138) turns -X stern toward camera)
    p_stern = render_meshes_ortho(
        [(*small_mesh, rot_y_lh(-138.0), 1.0, (0.0, 0.0, 0.0), t_b3)],
        width=530, height=280, pitch_deg=26.0, yaw_deg=0.0,
        ortho_half_height=0.38, look_target=(0.0, 0.14, 0.0),
    )
    paste_panel(canvas_s, p_stern, 572, 320, "Boat_Small 3/4 Stern & Motor View (boat_default_boat3)", font)
    canvas_s.save(os.path.join(out_dir, "boat_small_preview.png"))

    # -----------------------------------------------------------------------
    # 2. docs/preview/mother_boat_preview.png
    # -----------------------------------------------------------------------
    t_mo = load_tex("boat_default_mother")
    canvas_m = Image.new("RGB", (1120, 620), PANEL_BG)

    # Left: Game camera view (Pitch 46, Yaw 12) Mother Boat + Boat 1 & 2 behind for real scale
    p_m_game = render_meshes_ortho(
        [
            (*mother_mesh, rot_up, 1.25, (0.0, 0.0, 0.55), t_mo),
            (*small_mesh, rot_up, 0.96, (-0.42, 0.0, -0.58), t_b1),
            (*small_mesh, rot_up, 0.96, (0.42, 0.0, -0.58), t_b2),
        ],
        width=540, height=580, pitch_deg=46.0, yaw_deg=12.0,
        ortho_half_height=1.28, look_target=(0.0, 0.16, 0.05),
    )
    paste_panel(canvas_m, p_m_game, 16, 20, "Game Camera (Pitch 46 / Yaw 12) - Mother 1.25x vs Small 0.96x", font)

    # Top-right: 3/4 Bow & Foredeck Dock View (RotY(+42) turns +X bow toward camera)
    p_m_bow = render_meshes_ortho(
        [(*mother_mesh, rot_y_lh(42.0), 1.0, (0.0, 0.0, 0.0), t_mo)],
        width=530, height=280, pitch_deg=25.0, yaw_deg=0.0,
        ortho_half_height=0.40, look_target=(0.0, 0.16, 0.0),
    )
    paste_panel(canvas_m, p_m_bow, 572, 20, "Mother_Boat 3/4 Bow & Receiving Foredeck (No Cargo)", font)

    # Bottom-right: 3/4 Stern Helm & Striped Canopy View (RotY(-138) turns -X stern toward camera)
    p_m_stern = render_meshes_ortho(
        [(*mother_mesh, rot_y_lh(-138.0), 1.0, (0.0, 0.0, 0.0), t_mo)],
        width=530, height=280, pitch_deg=25.0, yaw_deg=0.0,
        ortho_half_height=0.40, look_target=(0.0, 0.16, 0.0),
    )
    paste_panel(canvas_m, p_m_stern, 572, 320, "Mother_Boat 3/4 Stern Helm & Canopy View", font)
    canvas_m.save(os.path.join(out_dir, "mother_boat_preview.png"))

    # -----------------------------------------------------------------------
    # 3. docs/preview/boat_skins_overview.png (4 themes x 4 boats paired w/ 4 rivers)
    # -----------------------------------------------------------------------
    row_specs = [
        ("boat_default", "river_default", "#1B5B67", "#2A8491", "#E8CA8C"),
        ("boat_pastel",  "river_sunset",  "#59206B", "#B5456D", "#F5A472"),
        ("boat_lacquer", "river_alluvial","#7A4A24", "#AD6F34", "#7FBE5C"),
        ("boat_lantern", "river_lantern_night", "#061326", "#163B6B", "#4A5E7A"),
    ]
    cols = [("boat1", small_mesh, 0.96), ("boat2", small_mesh, 0.96), ("boat3", small_mesh, 0.96), ("mother", mother_mesh, 1.25)]

    tile_w, tile_h = 260, 230
    pad = 14
    canvas_all = Image.new("RGB", (pad + 4 * (tile_w + pad), pad + 4 * (tile_h + pad)), PANEL_BG)

    for r_i, (theme, river_id, w_deep, w_lit, bank_hx) in enumerate(row_specs):
        bg_c = hex_rgb(w_deep)
        rip_c = hex_rgb(w_lit)
        bnk_c = hex_rgb(bank_hx)
        for c_i, (suffix, mesh, scl) in enumerate(cols):
            tex_name = f"{theme}_{suffix}"
            tex = load_tex(tex_name)
            half_h = 0.65 if suffix != "mother" else 0.72
            tile = render_meshes_ortho(
                [(*mesh, rot_y_lh(45.0), scl, (0.0, 0.0, 0.0), tex)],
                width=tile_w, height=tile_h, pitch_deg=44.0, yaw_deg=0.0,
                ortho_half_height=half_h, look_target=(0.0, 0.15, 0.0),
                bg_rgb=bg_c, ripple_rgb=rip_c, bank_rgb=bnk_c,
            )
            paste_panel(
                canvas_all,
                tile,
                pad + c_i * (tile_w + pad),
                pad + r_i * (tile_h + pad),
                f"{tex_name} | {river_id}",
                font,
            )

    canvas_all.save(os.path.join(out_dir, "boat_skins_overview.png"))
    print("Saved previews:")
    for fn in ("boat_small_preview.png", "mother_boat_preview.png", "boat_skins_overview.png"):
        fp = os.path.join(out_dir, fn)
        print(f"  {fp} ({os.path.getsize(fp):,d} B)")


if __name__ == "__main__":
    main()
