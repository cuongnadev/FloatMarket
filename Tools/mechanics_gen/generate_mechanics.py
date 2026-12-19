"""Procedural stylized asset generator for Float Market v0.3.0 Mechanics Overhaul.

Exports SEPARATE watertight .obj files per moving part so Unity's OBJ importer
preserves individual child Transforms (Cluster_Left/Right, Bell_Base/Body, Gate_Posts/Barrier):
  1. Assets/_Game/Art/Models/Hyacinth/Hyacinth_Left.obj & Hyacinth_Right.obj (+ tex_hyacinth_atlas.png)
     Eichhornia crassipes style rosettes (<= 700 tris total).
  2. Assets/_Game/Art/Models/Bell/Bell_Base.obj & Bell_Body.obj (+ tex_bell_gate_atlas.png)
     Bell_Body hangs downward from hinge origin (0, 0, 0) for clean crossbar pendulum swing.
  3. Assets/_Game/Art/Models/Gate/Gate_Posts.obj & Gate_Barrier.obj (shares tex_bell_gate_atlas.png)
     Gate_Barrier spans x in [0, +0.80] from hinge origin (0, 0, 0) for clean boom lift.
  4. Assets/_Game/Art/Models/Culvert/Culvert.obj (+ tex_culvert_atlas.png)
  5. Scrolling arrow, fail alert icons, and WAV SFX.
"""

import math
import os
import random
import struct
import wave
from PIL import Image, ImageDraw, ImageFilter


ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MODELS_DIR = os.path.join(ROOT, "Assets", "_Game", "Art", "Models")
HYACINTH_DIR = os.path.join(MODELS_DIR, "Hyacinth")
BELL_DIR = os.path.join(MODELS_DIR, "Bell")
GATE_DIR = os.path.join(MODELS_DIR, "Gate")
CULVERT_DIR = os.path.join(MODELS_DIR, "Culvert")
BOARD_SPR_DIR = os.path.join(ROOT, "Assets", "_Game", "Resources", "Sprites", "Board")
HUD_SPR_DIR = os.path.join(ROOT, "Assets", "_Game", "Resources", "Sprites", "HUD")
SFX_DIR = os.path.join(ROOT, "Assets", "Audio", "SFX")


def ensure_dirs():
    for d in (HYACINTH_DIR, BELL_DIR, GATE_DIR, CULVERT_DIR, BOARD_SPR_DIR, HUD_SPR_DIR, SFX_DIR):
        os.makedirs(d, exist_ok=True)


def cell_uv_center(col, row):
    u = (col + 0.5) / 4.0
    v = 1.0 - (row + 0.5) / 4.0
    return (u, v)


def write_atlas_4x4(out_path, palette, bg_rgb):
    img = Image.new("RGBA", (512, 512), bg_rgb + (255,))
    draw = ImageDraw.Draw(img)
    for idx, (main_rgb, edge_rgb) in enumerate(palette):
        col = idx % 4
        row = idx // 4
        x0, y0 = col * 128, row * 128
        draw.rectangle([x0, y0, x0 + 127, y0 + 127], fill=edge_rgb + (255,))
        draw.rectangle([x0 + 10, y0 + 10, x0 + 117, y0 + 117], fill=main_rgb + (255,))
    img.save(out_path, "PNG")


# Eichhornia crassipes palette matching 3D Warehouse reference
HYACINTH_PALETTE = [
    # Row 0: glossy dark-emerald leaves, fresh green, lime-yellow bulbous floats, flower stalk
    ((34, 118, 42), (24, 90, 30)),      # (0,0) Deep glossy emerald leaf blade
    ((56, 148, 54), (38, 116, 38)),     # (1,0) Mid emerald leaf highlight / stem
    ((136, 184, 52), (108, 152, 38)),   # (2,0) Lime-yellow bulbous petiole float
    ((176, 208, 66), (144, 176, 48)),   # (3,0) Bright yellow-lime rosette crown / bulb tip
    # Row 1: lavender-lilac petals, violet edge, blue-violet eye, golden-yellow throat dot
    ((208, 148, 240), (178, 112, 218)), # (0,1) Main lilac-pink blossom petal
    ((158, 92, 212), (126, 66, 180)),   # (1,1) Deeper purple petal back/shadow
    ((74, 108, 224), (54, 80, 186)),    # (2,1) Royal-blue blossom eye spot
    ((250, 216, 68), (226, 184, 42)),   # (3,1) Golden-yellow center spot
]

BELL_GATE_PALETTE = [
    ((154, 102, 56), (118, 76, 40)),    # (0,0) Teak timber
    ((196, 152, 86), (158, 118, 62)),   # (1,0) Bamboo barrier bar
    ((66, 52, 44), (44, 34, 28)),       # (2,0) Dark iron cap/strap
    ((240, 228, 202), (206, 190, 160)), # (3,0) Cream float buoy
    ((214, 168, 64), (176, 130, 42)),   # (0,1) Burnished brass bell
    ((244, 206, 98), (210, 168, 64)),   # (1,1) Bright gold rim / latch
    ((124, 86, 36), (92, 62, 24)),      # (2,1) Dark bronze clapper
    ((238, 238, 244), (198, 202, 212)), # (3,1) Neutral badge plate
    # Row 2 & 3: Double-leaf stone arch gatehouse palette
    ((154, 148, 134), (114, 108, 96)),  # (0,2) Aged river stone block
    ((184, 178, 162), (144, 138, 124)), # (1,2) Dressed arch voussoir stone
    ((218, 210, 194), (178, 170, 154)), # (2,2) Pale limestone keystone
    ((168, 94, 68), (128, 66, 46)),     # (3,2) Warm terracotta brick trim
    ((66, 142, 58), (44, 104, 38)),     # (0,3) Lush mossy turf
    ((98, 176, 68), (70, 136, 48)),     # (1,3) Sunlit moss crest
    ((30, 26, 30), (18, 15, 20)),       # (2,3) Deep shadowed soffit/recess
    ((78, 54, 38), (52, 34, 24)),       # (3,3) Dark weathered iron-wood stile
]

CULVERT_PALETTE = [
    ((154, 148, 134), (114, 108, 96)),  # (0,0) Aged river stone block
    ((184, 178, 162), (144, 138, 124)), # (1,0) Dressed arch voussoir stone
    ((22, 20, 26), (12, 10, 16)),       # (2,0) Deep dark tunnel cavity
    ((168, 94, 68), (128, 66, 46)),     # (3,0) Warm terracotta brick trim
    ((66, 142, 58), (44, 104, 38)),     # (0,1) Lush mossy turf mound
    ((98, 176, 68), (70, 136, 48)),     # (1,1) Sunlit moss crest
    ((112, 82, 54), (82, 58, 36)),      # (2,1) Earthy shoulder
    ((216, 208, 192), (176, 168, 152)), # (3,1) Carved pale limestone keystone
]


def vec_cross(a, b):
    return (
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    )


def vec_dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


class SubMeshBuilder:
    def __init__(self, name):
        self.name = name
        self.verts = []
        self.uvs = []
        self.faces = []

    def add_oriented_box(self, cx, cy, cz, sx, sy, sz, uv_col, uv_row, yaw=0.0, pitch=0.0, roll=0.0):
        """Watertight box rotated by roll (local Z), pitch (local X), then yaw (world Y)."""
        uv_idx = len(self.uvs)
        self.uvs.append(cell_uv_center(uv_col, uv_row))
        base = len(self.verts)
        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        cr, sr = math.cos(roll), math.sin(roll)
        cp, sp = math.cos(pitch), math.sin(pitch)
        cy_, sy_ = math.cos(yaw), math.sin(yaw)

        def xform(lx, ly, lz):
            rx = lx * cr - ly * sr
            ry = lx * sr + ly * cr
            py = ry * cp - lz * sp
            pz = ry * sp + lz * cp
            return (cx + rx * cy_ + pz * sy_, cy + py, cz - rx * sy_ + pz * cy_)

        corners = [
            (-hx, -hy, -hz), (hx, -hy, -hz), (hx, -hy, hz), (-hx, -hy, hz),
            (-hx,  hy, -hz), (hx,  hy, -hz), (hx,  hy, hz), (-hx,  hy, hz),
        ]
        for lx, ly, lz in corners:
            self.verts.append(xform(lx, ly, lz))

        tris = [
            (0, 1, 2), (0, 2, 3),
            (4, 6, 5), (4, 7, 6),
            (0, 4, 5), (0, 5, 1),
            (1, 5, 6), (1, 6, 2),
            (2, 6, 7), (2, 7, 3),
            (3, 7, 4), (3, 4, 0),
        ]
        start_f = len(self.faces)
        for a, b, c in tris:
            self.faces.append((base + a, base + b, base + c, uv_idx))
        self._ensure_positive_volume(start_f, len(self.faces))

    def add_box(self, cx, cy, cz, sx, sy, sz, uv_col, uv_row, yaw=0.0):
        self.add_oriented_box(cx, cy, cz, sx, sy, sz, uv_col, uv_row, yaw=yaw, pitch=0.0)

    def add_prism_disk(self, cx, cy, cz, rx, rz, h_bottom, h_top, dome_h, sides, uv_col, uv_row, yaw=0.0, top_scale=0.94):
        uv_idx = len(self.uvs)
        self.uvs.append(cell_uv_center(uv_col, uv_row))
        base = len(self.verts)
        cs, sn = math.cos(yaw), math.sin(yaw)

        def rot(lx, ly, lz):
            return (cx + lx * cs - lz * sn, cy + ly, cz + lx * sn + lz * cs)

        for i in range(sides):
            ang = 2.0 * math.pi * i / sides
            self.verts.append(rot(math.cos(ang) * rx, h_bottom, math.sin(ang) * rz))
        for i in range(sides):
            ang = 2.0 * math.pi * i / sides
            self.verts.append(rot(math.cos(ang) * rx * top_scale, h_top, math.sin(ang) * rz * top_scale))

        bottom_center = len(self.verts)
        self.verts.append(rot(0.0, h_bottom, 0.0))
        top_center = len(self.verts)
        self.verts.append(rot(0.0, h_top + dome_h, 0.0))

        start_f = len(self.faces)
        for i in range(sides):
            j = (i + 1) % sides
            bi, bj = base + i, base + j
            ti, tj = base + sides + i, base + sides + j
            self.faces.append((top_center, tj, ti, uv_idx))
            self.faces.append((bottom_center, bi, bj, uv_idx))
            self.faces.append((bi, ti, tj, uv_idx))
            self.faces.append((bi, tj, bj, uv_idx))
        self._ensure_positive_volume(start_f, len(self.faces))

    def add_spindle_bulb(self, cx, cy, cz, rx, ry, rz, uv_col, uv_row, yaw=0.0, pitch=0.0):
        """Watertight 8-tri bulbous petiole float oriented outward along yaw and tilted by pitch."""
        uv_idx = len(self.uvs)
        self.uvs.append(cell_uv_center(uv_col, uv_row))
        base = len(self.verts)
        cp, sp = math.cos(pitch), math.sin(pitch)
        cy_, sy_ = math.cos(yaw), math.sin(yaw)

        def xform(lx, ly, lz):
            py = ly * cp - lz * sp
            pz = ly * sp + lz * cp
            return (cx + lx * cy_ + pz * sy_, cy + py, cz - lx * sy_ + pz * cy_)

        pts = [
            (0.0,  0.0,  rz),       # 0 forward tip
            ( rx,  0.0,  0.0),      # 1 +x
            (0.0,  ry,   0.0),      # 2 top
            (-rx,  0.0,  0.0),      # 3 -x
            (0.0, -ry * 0.72, 0.0), # 4 bottom
            (0.0,  0.0, -rz * 0.8), # 5 back tip
        ]
        for lx, ly, lz in pts:
            self.verts.append(xform(lx, ly, lz))

        tris = [
            (0, 1, 2), (0, 2, 3), (0, 3, 4), (0, 4, 1),
            (5, 2, 1), (5, 3, 2), (5, 4, 3), (5, 1, 4),
        ]
        start_f = len(self.faces)
        for a, b, c in tris:
            self.faces.append((base + a, base + b, base + c, uv_idx))
        self._ensure_positive_volume(start_f, len(self.faces))

    def add_tilted_leaf_blade(self, cx, cy, cz, width, length, thickness, yaw, pitch, cup_h, uv_col, uv_row):
        """Watertight cupped spoon-shaped Eichhornia leaf blade tilted upward/outward (16 tris)."""
        uv_idx = len(self.uvs)
        self.uvs.append(cell_uv_center(uv_col, uv_row))
        base = len(self.verts)
        cp, sp = math.cos(pitch), math.sin(pitch)
        cy_, sy_ = math.cos(yaw), math.sin(yaw)

        def xform(lx, ly, lz):
            py = ly * cp - lz * sp
            pz = ly * sp + lz * cp
            return (cx + lx * cy_ + pz * sy_, cy + py, cz - lx * sy_ + pz * cy_)

        # 5-point cupped leaf outline (base, mid-left, tip, mid-right, back-center)
        ring = [
            (0.0,             cup_h * 0.35, -length * 0.12), # 0 stem base
            (-width * 0.56,   cup_h * 0.90,  length * 0.42), # 1 left lobe
            (-width * 0.34,   cup_h * 0.70,  length * 0.88), # 2 front-left
            (0.0,             cup_h * 0.30,  length * 1.00), # 3 rounded tip
            ( width * 0.34,   cup_h * 0.70,  length * 0.88), # 4 front-right
            ( width * 0.56,   cup_h * 0.90,  length * 0.42), # 5 right lobe
        ]
        n = len(ring)
        for lx, ly, lz in ring:
            self.verts.append(xform(lx, ly - thickness * 0.5, lz))
        for lx, ly, lz in ring:
            self.verts.append(xform(lx, ly + thickness * 0.5, lz))
        bot_c = len(self.verts)
        self.verts.append(xform(0.0, -thickness * 0.55, length * 0.46))
        top_c = len(self.verts)
        self.verts.append(xform(0.0,  thickness * 0.55, length * 0.46))

        start_f = len(self.faces)
        for i in range(n):
            j = (i + 1) % n
            bi, bj = base + i, base + j
            ti, tj = base + n + i, base + n + j
            self.faces.append((top_c, tj, ti, uv_idx))
            self.faces.append((bot_c, bi, bj, uv_idx))
            self.faces.append((bi, ti, tj, uv_idx))
            self.faces.append((bi, tj, bj, uv_idx))
        self._ensure_positive_volume(start_f, len(self.faces))

    def _ensure_positive_volume(self, start_f, end_f):
        vol = 0.0
        for fi in range(start_f, end_f):
            i0, i1, i2, _ = self.faces[fi]
            a, b, c = self.verts[i0], self.verts[i1], self.verts[i2]
            vol += vec_dot(a, vec_cross(b, c)) / 6.0
        if vol < 0.0:
            for fi in range(start_f, end_f):
                i0, i1, i2, u = self.faces[fi]
                self.faces[fi] = (i0, i2, i1, u)

    def verify_watertight(self):
        edge_counts = {}
        directed = {}
        for i0, i1, i2, _ in self.faces:
            for u, v in ((i0, i1), (i1, i2), (i2, i0)):
                k = (min(u, v), max(u, v))
                edge_counts[k] = edge_counts.get(k, 0) + 1
                directed[(u, v)] = directed.get((u, v), 0) + 1
        open_edges = sum(1 for c in edge_counts.values() if c < 2)
        non_manifold = sum(1 for c in edge_counts.values() if c > 2)
        flipped = sum(1 for u, v in directed if (v, u) not in directed)
        return open_edges, non_manifold, flipped, len(self.faces)


def write_single_obj(mesh, obj_path, mtl_path, mtl_name, atlas_filename, max_tris=360):
    op, nm, fl, tris = mesh.verify_watertight()
    assert op == 0 and nm == 0 and fl == 0, f"{mesh.name} failed topology: open={op} nonman={nm} flipped={fl}"
    assert tris <= max_tris, f"{obj_path} exceeded tri budget: {tris} > {max_tris}"
    print(f"Verified {mesh.name}: tris={tris}, open={op}, nonman={nm}, flipped={fl}")

    with open(mtl_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(
            f"# Float Market Material\nnewmtl {mtl_name}\n"
            f"Ka 0.20 0.20 0.20\nKd 1.00 1.00 1.00\nKs 0.00 0.00 0.00\n"
            f"d 1.0\nillum 2\nmap_Kd {atlas_filename}\n"
        )

    with open(obj_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(f"# Float Market Procedural Mesh\nmtllib {os.path.basename(mtl_path)}\n")
        f.write(f"o {mesh.name}\nusemtl {mtl_name}\n")
        for x, y, z in mesh.verts:
            f.write(f"v {x:.5f} {y:.5f} {z:.5f}\n")
        for u, v in mesh.uvs:
            f.write(f"vt {u:.5f} {v:.5f}\n")
        for i0, i1, i2, uid in mesh.faces:
            f.write(f"f {i0+1}/{uid+1} {i1+1}/{uid+1} {i2+1}/{uid+1}\n")
    print(f"Wrote {obj_path} (tris={tris})")
    return tris


def add_hyacinth_rosette(mesh, ox, oz, scale, base_yaw, with_flower=True):
    """Adds one Eichhornia crassipes rosette: lime bulbous floats, curved stalks, tilted cupped emerald leaves, optional lilac 6-petal flower."""
    # Central rosette crown bulb
    mesh.add_spindle_bulb(ox, 0.030 * scale, oz, 0.048 * scale, 0.036 * scale, 0.048 * scale, 3, 0, yaw=base_yaw)

    # 3 radiating plump lime-yellow bulbous float petioles + rising tilted spoon leaves (3 * (8 + 12 + 24) = 132 tris? Use 24 blade + 8 bulb = 32 tris/leaf * 4 = 128 tris!)
    leaf_specs = [
        (0.0,   0.46, 0.24, 0.22, 0, 0),
        (1.90,  0.54, 0.22, 0.21, 1, 0),
        (3.75,  0.42, 0.23, 0.20, 0, 0),
        (5.15,  0.60, 0.19, 0.18, 1, 0),
    ]
    for ang_off, pitch, w, ln, uvc, uvr in leaf_specs:
        ang = base_yaw + ang_off
        dx, dz = math.sin(ang), math.cos(ang)
        bx = ox + dx * 0.088 * scale
        bz = oz + dz * 0.088 * scale
        # Plump bulbous petiole float sitting right on water surface
        mesh.add_spindle_bulb(bx, 0.028 * scale, bz, 0.056 * scale, 0.042 * scale, 0.092 * scale, 2, 0, yaw=ang, pitch=-0.20)
        # Cupped glossy emerald spoon leaf rising outward from bulb tip
        lx = ox + dx * 0.150 * scale
        lz = oz + dz * 0.150 * scale
        mesh.add_tilted_leaf_blade(lx, 0.046 * scale, lz, w * scale, ln * scale, 0.016 * scale, ang, -pitch, 0.028 * scale, uvc, uvr)

    if with_flower:
        # Slender erect lime flower stalk
        stalk_h = 0.215 * scale
        mesh.add_box(ox, stalk_h * 0.5, oz, 0.028 * scale, stalk_h, 0.028 * scale, 3, 0, yaw=base_yaw)
        fy = stalk_h + 0.02 * scale
        # 5 radiating splayed lilac-violet petals (angled slightly upward like Eichhornia spike)
        for p_idx in range(5):
            pa = base_yaw + 2.0 * math.pi * p_idx / 5.0
            uvc, uvr = (0, 1) if p_idx % 2 == 0 else (1, 1)
            mesh.add_spindle_bulb(
                ox + math.sin(pa) * 0.052 * scale,
                fy + 0.014 * scale,
                oz + math.cos(pa) * 0.052 * scale,
                0.036 * scale, 0.014 * scale, 0.062 * scale,
                uvc, uvr, yaw=pa, pitch=-0.38
            )
        # Iconic blue-and-gold center eye spot crowning the blossom
        mesh.add_spindle_bulb(ox, fy + 0.028 * scale, oz, 0.026 * scale, 0.020 * scale, 0.026 * scale, 2, 1, yaw=base_yaw)
        mesh.add_spindle_bulb(ox, fy + 0.040 * scale, oz, 0.015 * scale, 0.015 * scale, 0.015 * scale, 3, 1, yaw=base_yaw)


def build_hyacinth_assets():
    write_atlas_4x4(os.path.join(HYACINTH_DIR, "tex_hyacinth_atlas.png"), HYACINTH_PALETTE, (34, 118, 42))

    left = SubMeshBuilder("Cluster_Left")
    add_hyacinth_rosette(left, -0.23, -0.02, 0.96, 0.35, with_flower=True)
    add_hyacinth_rosette(left, -0.14,  0.19, 0.72, 2.20, with_flower=False)

    right = SubMeshBuilder("Cluster_Right")
    add_hyacinth_rosette(right, 0.23,  0.03, 0.96, -0.45, with_flower=True)
    add_hyacinth_rosette(right, 0.14, -0.19, 0.72,  1.65, with_flower=False)

    t1 = write_single_obj(
        left,
        os.path.join(HYACINTH_DIR, "Hyacinth_Left.obj"),
        os.path.join(HYACINTH_DIR, "Hyacinth_Left.obj.mtl"),
        "hyacinth_mat",
        "tex_hyacinth_atlas.png",
        max_tris=360,
    )
    t2 = write_single_obj(
        right,
        os.path.join(HYACINTH_DIR, "Hyacinth_Right.obj"),
        os.path.join(HYACINTH_DIR, "Hyacinth_Right.obj.mtl"),
        "hyacinth_mat",
        "tex_hyacinth_atlas.png",
        max_tris=360,
    )
    assert (t1 + t2) <= 700, f"Hyacinth total tris exceeded 700: {t1 + t2}"
    print(f"Hyacinth total tris = {t1 + t2}")


def build_bell_assets():
    write_atlas_4x4(os.path.join(BELL_DIR, "tex_bell_gate_atlas.png"), BELL_GATE_PALETTE, (154, 102, 56))

    base_mesh = SubMeshBuilder("Bell_Base")
    base_mesh.add_box(-0.34, 0.025, 0.0, 0.16, 0.07, 0.44, 0, 0)
    base_mesh.add_box( 0.34, 0.025, 0.0, 0.16, 0.07, 0.44, 0, 0)
    base_mesh.add_box(-0.34, 0.28,  0.0, 0.09, 0.48, 0.09, 0, 0)
    base_mesh.add_box( 0.34, 0.28,  0.0, 0.09, 0.48, 0.09, 0, 0)
    base_mesh.add_box( 0.0,  0.50,  0.0, 0.80, 0.09, 0.12, 1, 0)
    base_mesh.add_box(-0.34, 0.54,  0.0, 0.13, 0.05, 0.13, 2, 0)
    base_mesh.add_box( 0.34, 0.54,  0.0, 0.13, 0.05, 0.13, 2, 0)

    # Bell_Body hangs strictly downward from hinge origin (0, 0, 0) placed at crossbar y=0.48
    bell_body = SubMeshBuilder("Bell_Body")
    bell_body.add_box(0.0, -0.025, 0.0, 0.05, 0.06, 0.05, 2, 0)
    bell_body.add_prism_disk(0.0, -0.14, 0.0, 0.10, 0.10, 0.0, 0.10, 0.022, 8, 1, 1, top_scale=0.68)
    bell_body.add_prism_disk(0.0, -0.26, 0.0, 0.15, 0.15, 0.0, 0.13, 0.015, 8, 0, 1, top_scale=0.68)
    bell_body.add_prism_disk(0.0, -0.29, 0.0, 0.178, 0.178, 0.0, 0.036, 0.008, 8, 1, 1, top_scale=0.88)
    bell_body.add_spindle_bulb(0.0, -0.31, 0.0, 0.048, 0.048, 0.048, 2, 1)

    write_single_obj(
        base_mesh,
        os.path.join(BELL_DIR, "Bell_Base.obj"),
        os.path.join(BELL_DIR, "Bell_Base.obj.mtl"),
        "bell_gate_mat",
        "tex_bell_gate_atlas.png",
        max_tris=200,
    )
    write_single_obj(
        bell_body,
        os.path.join(BELL_DIR, "Bell_Body.obj"),
        os.path.join(BELL_DIR, "Bell_Body.obj.mtl"),
        "bell_gate_mat",
        "tex_bell_gate_atlas.png",
        max_tris=200,
    )


def _build_gate_leaf(name, side_sign):
    """Builds one arched timber door leaf anchored at hinge x=0.
    side_sign = -1 for OBJ left leaf (imports as Unity [0, +0.344] from hinge -0.35),
    side_sign = +1 for OBJ right leaf (imports as Unity [-0.344, 0] from hinge +0.35).
    """
    leaf = SubMeshBuilder(name)
    s = side_sign
    # Main timber plank panel + arched upper crown matching the stone arch soffit
    leaf.add_box(s * 0.172,  0.02,  0.0, 0.344, 0.34, 0.056, 0, 0)
    leaf.add_box(s * 0.225,  0.205, 0.0, 0.238, 0.085, 0.050, 0, 0)
    leaf.add_box(s * 0.280,  0.255, 0.0, 0.125, 0.045, 0.048, 0, 0)
    # Upper & lower horizontal crossbars
    leaf.add_box(s * 0.172,  0.10,  0.0, 0.340, 0.054, 0.072, 1, 0)
    leaf.add_box(s * 0.172, -0.08,  0.0, 0.340, 0.054, 0.072, 1, 0)
    # Dark iron hinge straps at hinge edge (x near 0)
    leaf.add_box(s * 0.055,  0.10,  0.0, 0.100, 0.044, 0.082, 2, 0)
    leaf.add_box(s * 0.055, -0.08,  0.0, 0.100, 0.044, 0.082, 2, 0)
    # Center meeting stile & brass latch boss (meets flush at world x=0 when closed)
    leaf.add_box(s * 0.326,  0.03,  0.0, 0.038, 0.42, 0.074, 3, 3)
    leaf.add_box(s * 0.282,  0.02,  0.0, 0.054, 0.070, 0.094, 1, 1)
    return leaf


def build_gate_assets():
    posts = SubMeshBuilder("Gate_Posts")
    # Stepped river stone plinths & solid piers framing a 0.70m wide x 0.50m+ tall arched opening
    posts.add_box(-0.430, 0.04, 0.0, 0.22, 0.10, 0.34, 0, 2)
    posts.add_box( 0.430, 0.04, 0.0, 0.22, 0.10, 0.34, 0, 2)
    posts.add_box(-0.425, 0.28, 0.0, 0.15, 0.46, 0.28, 0, 2)
    posts.add_box( 0.425, 0.28, 0.0, 0.15, 0.46, 0.28, 0, 2)
    # Terracotta brick trim bands capping piers
    posts.add_box(-0.430, 0.49, 0.0, 0.19, 0.055, 0.31, 3, 2)
    posts.add_box( 0.430, 0.49, 0.0, 0.19, 0.055, 0.31, 3, 2)
    # Dark shadowed soffit & inner reveal liners for crisp depth
    posts.add_box(-0.346, 0.25, 0.0, 0.024, 0.44, 0.22, 2, 3)
    posts.add_box( 0.346, 0.25, 0.0, 0.024, 0.44, 0.22, 2, 3)
    posts.add_box( 0.000, 0.505, -0.01, 0.72, 0.055, 0.22, 2, 3)

    # 5 beveled semicircular stone arch voussoirs + proud pale limestone keystone
    for ang_deg in (-70.0, -35.0, 0.0, 35.0, 70.0):
        ar = math.radians(ang_deg)
        vx = math.sin(ar) * 0.405
        vy = 0.28 + math.cos(ar) * 0.305
        if abs(ang_deg) < 1.0:
            posts.add_oriented_box(vx, vy + 0.018, 0.005, 0.19, 0.20, 0.32, 2, 2, roll=0.0)
        else:
            posts.add_oriented_box(vx, vy, 0.0, 0.18, 0.145, 0.28, 1, 2, roll=-ar)

    # Subtle layered moss turf crowning the stone arch shoulders
    posts.add_prism_disk(-0.36, 0.54, -0.03, 0.14, 0.12, 0.0, 0.06, 0.03, 6, 0, 3, yaw=0.20, top_scale=0.80)
    posts.add_prism_disk( 0.35, 0.54,  0.04, 0.13, 0.11, 0.0, 0.055, 0.025, 6, 1, 3, yaw=-0.35, top_scale=0.80)
    posts.add_prism_disk(-0.14, 0.61, -0.04, 0.13, 0.10, 0.0, 0.045, 0.02, 5, 1, 3, yaw=0.50, top_scale=0.82)
    posts.add_prism_disk( 0.16, 0.60,  0.05, 0.12, 0.09, 0.0, 0.040, 0.02, 5, 0, 3, yaw=-0.15, top_scale=0.82)

    # Double-leaf doors: mirrored in X to counteract Unity's OBJ X -> -X importer flip
    leaf_left = _build_gate_leaf("Gate_LeafLeft", -1.0)
    leaf_right = _build_gate_leaf("Gate_LeafRight", 1.0)

    write_single_obj(
        posts,
        os.path.join(GATE_DIR, "Gate_Posts.obj"),
        os.path.join(GATE_DIR, "Gate_Posts.obj.mtl"),
        "bell_gate_mat",
        "../Bell/tex_bell_gate_atlas.png",
        max_tris=420,
    )
    write_single_obj(
        leaf_left,
        os.path.join(GATE_DIR, "Gate_LeafLeft.obj"),
        os.path.join(GATE_DIR, "Gate_LeafLeft.obj.mtl"),
        "bell_gate_mat",
        "../Bell/tex_bell_gate_atlas.png",
        max_tris=140,
    )
    write_single_obj(
        leaf_right,
        os.path.join(GATE_DIR, "Gate_LeafRight.obj"),
        os.path.join(GATE_DIR, "Gate_LeafRight.obj.mtl"),
        "bell_gate_mat",
        "../Bell/tex_bell_gate_atlas.png",
        max_tris=140,
    )


def build_culvert_assets():
    write_atlas_4x4(os.path.join(CULVERT_DIR, "tex_culvert_atlas.png"), CULVERT_PALETTE, (154, 148, 134))

    shell = SubMeshBuilder("Culvert_Shell")
    # Heavy stone side buttresses + projecting base plinths flanking a 0.62m wide, 0.48m tall interior vault (+Z open mouth)
    shell.add_box(-0.41, 0.04,  0.00, 0.24, 0.12, 0.94, 0, 0)
    shell.add_box( 0.41, 0.04,  0.00, 0.24, 0.12, 0.94, 0, 0)
    shell.add_box(-0.40, 0.25, -0.02, 0.20, 0.48, 0.88, 0, 0)
    shell.add_box( 0.40, 0.25, -0.02, 0.20, 0.48, 0.88, 0, 0)
    # Proud dressed stone portal piers at mouth (+Z)
    shell.add_box(-0.41, 0.24,  0.40, 0.23, 0.50, 0.14, 1, 0)
    shell.add_box( 0.41, 0.24,  0.40, 0.23, 0.50, 0.14, 1, 0)
    # Solid rear masonry wall & deep shadowed interior cavity baffle
    shell.add_box( 0.00, 0.30, -0.40, 1.00, 0.60, 0.16, 3, 0)
    shell.add_box( 0.00, 0.25, -0.18, 0.64, 0.50, 0.14, 2, 0)
    shell.add_box( 0.00, 0.48,  0.04, 0.64, 0.08, 0.68, 2, 0)
    shell.add_box(-0.30, 0.24,  0.08, 0.06, 0.48, 0.62, 2, 0)
    shell.add_box( 0.30, 0.24,  0.08, 0.06, 0.48, 0.62, 2, 0)

    # Vaulted tunnel barrel roof segments + projecting earthen shoulders
    for ang_deg in (-56.0, 0.0, 56.0):
        ar = math.radians(ang_deg)
        vx = math.sin(ar) * 0.36
        vy = 0.27 + math.cos(ar) * 0.32
        shell.add_oriented_box(vx, vy, -0.02, 0.44, 0.14, 0.88, 0, 0, roll=-ar)
    shell.add_box(-0.42, 0.50, -0.08, 0.18, 0.18, 0.78, 2, 1)
    shell.add_box( 0.42, 0.50, -0.08, 0.18, 0.18, 0.78, 2, 1)

    # 5 beveled semicircular stone arch voussoirs around front mouth (+Z = 0.42)
    for ang_deg in (-70.0, -35.0, 0.0, 35.0, 70.0):
        ar = math.radians(ang_deg)
        vx = math.sin(ar) * 0.39
        vy = 0.25 + math.cos(ar) * 0.38
        if abs(ang_deg) < 1.0:
            # Proud pale limestone keystone crowning the arch
            shell.add_oriented_box(vx, vy + 0.02, 0.425, 0.24, 0.20, 0.16, 3, 1, roll=0.0)
        else:
            shell.add_oriented_box(vx, vy, 0.415, 0.22, 0.16, 0.14, 1, 0, roll=-ar)

    # Organic layered mossy turf mound & overhanging moss tufts
    shell.add_prism_disk( 0.00, 0.58, -0.08, 0.50, 0.44, 0.0, 0.12, 0.07, 6, 0, 1, yaw=0.10, top_scale=0.84)
    shell.add_prism_disk(-0.22, 0.65, -0.14, 0.26, 0.22, 0.0, 0.08, 0.05, 6, 1, 1, yaw=0.45, top_scale=0.80)
    shell.add_prism_disk( 0.24, 0.63, -0.02, 0.23, 0.19, 0.0, 0.07, 0.04, 5, 1, 1, yaw=-0.35, top_scale=0.82)
    shell.add_prism_disk( 0.02, 0.69,  0.14, 0.26, 0.18, 0.0, 0.05, 0.03, 5, 0, 1, yaw=0.20, top_scale=0.84)
    shell.add_box(-0.34, 0.56, 0.30, 0.18, 0.10, 0.16, 1, 1, yaw=0.25)
    shell.add_box( 0.32, 0.54, 0.32, 0.16, 0.09, 0.15, 0, 1, yaw=-0.20)

    write_single_obj(
        shell,
        os.path.join(CULVERT_DIR, "Culvert.obj"),
        os.path.join(CULVERT_DIR, "Culvert.obj.mtl"),
        "culvert_mat",
        "tex_culvert_atlas.png",
        max_tris=480,
    )


def build_current_arrow_texture(out_path):
    w, h = 256, 256
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    for x in (22, 234):
        draw.line([(x, 0), (x, h)], fill=(150, 248, 255, 155), width=10)
        draw.line([(x, 0), (x, h)], fill=(242, 255, 255, 210), width=4)
    for x in (48, 208):
        draw.line([(x, 0), (x, 76)], fill=(220, 252, 255, 120), width=4)
        draw.line([(x, 128), (x, 204)], fill=(220, 252, 255, 120), width=4)
    for cy in (42, 128, 214):
        pts_outer = [(128, cy - 30), (204, cy + 16), (184, cy + 32), (128, cy - 4), (72, cy + 32), (52, cy + 16)]
        draw.polygon(pts_outer, fill=(44, 214, 246, 225))
        pts_inner = [(128, cy - 22), (190, cy + 16), (178, cy + 25), (128, cy - 6), (78, cy + 25), (66, cy + 16)]
        draw.polygon(pts_inner, fill=(246, 255, 255, 255))
    img = img.filter(ImageFilter.GaussianBlur(radius=0.6))
    img.save(out_path, "PNG")
    print(f"Wrote {out_path}")


def build_alert_current_icon(out_path):
    img = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    draw.ellipse([14, 14, 242, 242], fill=(217, 56, 41, 255), outline=(65, 34, 24, 255), width=8)
    draw.ellipse([28, 28, 228, 228], fill=(252, 244, 224, 255))
    draw.polygon([(128, 48), (190, 108), (168, 128), (128, 88), (88, 128), (66, 108)], fill=(38, 165, 198, 255))
    draw.polygon([(128, 96), (176, 144), (156, 162), (128, 134), (100, 162), (80, 144)], fill=(54, 188, 218, 255))
    draw.line([(72, 72), (184, 184)], fill=(217, 56, 41, 245), width=20)
    draw.line([(184, 72), (72, 184)], fill=(217, 56, 41, 245), width=20)
    img.save(out_path, "PNG")
    print(f"Wrote {out_path}")


def build_alert_gate_icon(out_path):
    img = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    draw.ellipse([14, 14, 242, 242], fill=(217, 56, 41, 255), outline=(65, 34, 24, 255), width=8)
    draw.ellipse([28, 28, 228, 228], fill=(252, 244, 224, 255))
    draw.rectangle([58, 72, 82, 188], fill=(122, 78, 42, 255), outline=(65, 34, 24, 255), width=4)
    draw.rectangle([174, 72, 198, 188], fill=(122, 78, 42, 255), outline=(65, 34, 24, 255), width=4)
    draw.rectangle([66, 98, 190, 122], fill=(196, 148, 72, 255), outline=(65, 34, 24, 255), width=4)
    draw.rectangle([66, 138, 190, 162], fill=(196, 148, 72, 255), outline=(65, 34, 24, 255), width=4)
    draw.ellipse([104, 106, 152, 154], fill=(217, 56, 41, 255), outline=(65, 34, 24, 255), width=5)
    draw.line([(116, 118), (140, 142)], fill=(252, 244, 224, 255), width=6)
    draw.line([(140, 118), (116, 142)], fill=(252, 244, 224, 255), width=6)
    img.save(out_path, "PNG")
    print(f"Wrote {out_path}")


def write_wav_mono(path, samples, sample_rate=22050):
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sample_rate)
        pcm = bytearray()
        for s in samples:
            val = max(-1.0, min(1.0, s))
            pcm += struct.pack("<h", int(val * 32767.0))
        wf.writeframes(bytes(pcm))
    print(f"Wrote {path} ({len(samples)} samples @ {sample_rate}Hz)")


def build_sfx_current(out_path):
    sr, dur = 22050, 0.28
    n = int(sr * dur)
    rng = random.Random(2026)
    lp = lp2 = phase = 0.0
    samples = []
    for i in range(n):
        u = (i / sr) / dur
        env = math.sin(math.pi * min(1.0, u / 0.22)) if u < 0.22 else math.exp(-(u - 0.22) * 4.0)
        phase += 2.0 * math.pi * (320.0 + 540.0 * (u ** 0.80)) / sr
        white = rng.uniform(-1.0, 1.0)
        lp = lp + 0.25 * (white - lp)
        lp2 = lp2 + 0.14 * (lp - lp2)
        samples.append(((0.42 * math.sin(phase) + 0.18 * math.sin(phase * 1.5)) + (lp - lp2) * 1.3) * env * 0.78)
    write_wav_mono(out_path, samples, sr)


def build_sfx_hyacinth(out_path):
    sr, dur = 22050, 0.28
    n = int(sr * dur)
    rng = random.Random(4242)
    lp = lp2 = phase = 0.0
    samples = []
    for i in range(n):
        u = (i / sr) / dur
        env = min(1.0, u / 0.08) * math.exp(-u * 3.5)
        white = rng.uniform(-1.0, 1.0)
        lp = lp + 0.35 * (white - lp)
        lp2 = lp2 + 0.10 * (lp - lp2)
        phase += 2.0 * math.pi * (300.0 - 140.0 * u) / sr
        samples.append(((lp - lp2) * 0.87 + math.sin(phase) * 0.26 * math.exp(-u * 6.0)) * env * 0.74)
    write_wav_mono(out_path, samples, sr)


def build_sfx_bell(out_path):
    sr, dur = 22050, 0.45
    n = int(sr * dur)
    samples = []
    for i in range(n):
        t = i / sr
        att = min(1.0, t / 0.004)
        s = (
            0.52 * math.sin(2.0 * math.pi * 660.0 * t) * math.exp(-t * 5.2) +
            0.28 * math.sin(2.0 * math.pi * 1324.0 * t) * math.exp(-t * 7.5) +
            0.16 * math.sin(2.0 * math.pi * 1986.0 * t) * math.exp(-t * 11.0) +
            0.12 * math.sin(2.0 * math.pi * 990.0 * t) * math.exp(-t * 8.0)
        )
        samples.append(s * att * 0.80)
    write_wav_mono(out_path, samples, sr)


def build_sfx_gate(out_path):
    sr, dur = 22050, 0.28
    n = int(sr * dur)
    rng = random.Random(5511)
    lp = phase = 0.0
    samples = []
    for i in range(n):
        t = i / sr
        u = t / dur
        phase += 2.0 * math.pi * (180.0 + 75.0 * math.sin(u * math.pi * 2.0)) / sr
        creak = math.sin(phase) * math.exp(-u * 6.5) * 0.35
        thump = math.sin(2.0 * math.pi * 135.0 * t) * (math.exp(-((t - 0.14) ** 2) / 0.0008) if t > 0.09 else 0.0) * 0.65
        white = rng.uniform(-1.0, 1.0)
        lp = lp + 0.18 * (white - lp)
        samples.append((creak + thump + lp * 0.25 * math.exp(-u * 7.0)) * 0.80)
    write_wav_mono(out_path, samples, sr)


def build_sfx_culvert(out_path):
    sr, dur = 22050, 0.30
    n = int(sr * dur)
    rng = random.Random(7733)
    lp = lp2 = phase = 0.0
    samples = []
    for i in range(n):
        t = i / sr
        u = t / dur
        env = math.sin(math.pi * min(1.0, u / 0.15)) if u < 0.15 else math.exp(-(u - 0.15) * 3.8)
        phase += 2.0 * math.pi * (210.0 - 95.0 * u) / sr
        white = rng.uniform(-1.0, 1.0)
        lp = lp + 0.16 * (white - lp)
        lp2 = lp2 + 0.08 * (lp - lp2)
        echo = 0.35 * math.sin(2.0 * math.pi * 145.0 * max(0.0, t - 0.10)) * math.exp(-max(0.0, t - 0.10) * 14.0) if t > 0.10 else 0.0
        samples.append((math.sin(phase) * 0.45 + math.sin(phase * 2.02) * 0.18 + (lp - lp2) * 1.4 + echo) * env * 0.78)
    write_wav_mono(out_path, samples, sr)


def main():
    ensure_dirs()
    build_hyacinth_assets()
    build_bell_assets()
    build_gate_assets()
    build_culvert_assets()
    build_current_arrow_texture(os.path.join(BOARD_SPR_DIR, "tex_current_arrow.png"))
    build_alert_current_icon(os.path.join(HUD_SPR_DIR, "alert_current.png"))
    build_alert_gate_icon(os.path.join(HUD_SPR_DIR, "alert_gate.png"))
    build_sfx_current(os.path.join(SFX_DIR, "sfx_current.wav"))
    build_sfx_hyacinth(os.path.join(SFX_DIR, "sfx_hyacinth.wav"))
    build_sfx_bell(os.path.join(SFX_DIR, "sfx_bell.wav"))
    build_sfx_gate(os.path.join(SFX_DIR, "sfx_gate.wav"))
    build_sfx_culvert(os.path.join(SFX_DIR, "sfx_culvert.wav"))


if __name__ == "__main__":
    main()
