#!/usr/bin/env python3
"""
Procedural low-poly stylized boat and skin atlas generator for Float Market.

Generates:
  1. Assets/_Game/Art/Models/Boat_Small/Boat_Small.obj (+ .mtl)
  2. Assets/_Game/Art/Models/Mother_Boat/Mother_Boat.obj (+ .mtl)
  3. 16 palette-atlas PNG textures (512x512, 4x4 grid) in
     Assets/_Game/Resources/Textures/BoatSkins/ for the 4 shop themes:
       boat_default, boat_pastel, boat_lacquer, boat_lantern

Run from repository root:
  python tools/boat_gen/generate_boats.py
"""

from __future__ import annotations

import math
import os
from collections import Counter
from dataclasses import dataclass, field
from typing import Dict, List, Sequence, Tuple

import numpy as np
from PIL import Image, ImageDraw

Vec3 = Tuple[float, float, float]
Tri = Tuple[int, int, int]

# ---------------------------------------------------------------------------
# 4x4 Palette Atlas Layout (512x512 -> sixteen 128x128 solid color cells)
# Every UV sits dead-center inside its 128x128 cell so ASTC 8x8 block
# compression and mipmapping never bleed neighboring colors.
# ---------------------------------------------------------------------------
ATLAS_SLOTS: Dict[str, Tuple[int, int]] = {
    "hull_primary": (0, 0),
    "hull_keel": (1, 0),
    "hull_stripe": (2, 0),
    "bow_cap": (3, 0),
    "gunwale_wood": (0, 1),
    "deck_light": (1, 1),
    "deck_dark": (2, 1),
    "inner_wall": (3, 1),
    "canopy_a": (0, 2),
    "canopy_b": (1, 2),
    "canopy_rib": (2, 2),
    "cabin_shadow": (3, 2),
    "metal_dark": (0, 3),
    "metal_brass": (1, 3),
    "accent_light": (2, 3),
    "accent_ink": (3, 3),
}


def slot_uv(slot_name: str) -> Tuple[float, float]:
    col, row = ATLAS_SLOTS[slot_name]
    u = (col + 0.5) / 4.0
    v = 1.0 - (row + 0.5) / 4.0
    return (u, v)


def hex_rgb(hx: str) -> Tuple[int, int, int]:
    h = hx.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16))


# ---------------------------------------------------------------------------
# Curated Palettes per Theme & Boat (contrasted cleanly against #1E6B73 water)
# ---------------------------------------------------------------------------
PALETTES: Dict[str, Dict[str, str]] = {
    # ---------------- DEFAULT (Vibrant Mekong Floating Market) ----------------
    "boat_default_boat1": {
        "hull_primary": "#E8473B",   # Vibrant Mekong Red
        "hull_keel": "#9E2A22",      # Deep Brick Lower Hull
        "hull_stripe": "#FFF4D6",    # Crisp Cream Sheer Stripe
        "bow_cap": "#F05848",        # Bright Red Foredeck Apron (readable as Boat 1)
        "gunwale_wood": "#8B5A3C",   # Rich Teak Gunwale Trim
        "deck_light": "#E8C382",     # Sunlit Bamboo Floor Slats
        "deck_dark": "#B57B4C",      # Warm Wooden Benches
        "inner_wall": "#D43B30",     # Painted Inner Coaming (pops from 46deg camera)
        "canopy_a": "#E8473B",
        "canopy_b": "#FFF4D6",
        "canopy_rib": "#6E4229",
        "cabin_shadow": "#4A2C1D",
        "metal_dark": "#3A4450",     # Outboard Motor Slate
        "metal_brass": "#F5BC38",    # Brass Cap & Trim
        "accent_light": "#FFF8E6",
        "accent_ink": "#2D2118",
    },
    "boat_default_boat2": {
        "hull_primary": "#FFC93C",   # Sunny Marigold Yellow
        "hull_keel": "#C48414",      # Rich Amber Keel
        "hull_stripe": "#FFF8E8",    # Crisp Ivory Sheer Stripe
        "bow_cap": "#FFD859",        # Bright Yellow Foredeck Apron (readable as Boat 2)
        "gunwale_wood": "#8B5A3C",
        "deck_light": "#E8C382",
        "deck_dark": "#B57B4C",
        "inner_wall": "#EBB228",     # Warm Marigold Inner Coaming
        "canopy_a": "#FFC93C",
        "canopy_b": "#FFF8E8",
        "canopy_rib": "#6E4229",
        "cabin_shadow": "#4A2C1D",
        "metal_dark": "#3A4450",
        "metal_brass": "#F5BC38",
        "accent_light": "#FFFDF2",
        "accent_ink": "#2D2118",
    },
    "boat_default_boat3": {
        "hull_primary": "#3D7BD1",   # Bright Cobalt Blue (distinct from #1E6B73 teal water)
        "hull_keel": "#214987",      # Deep Navy Lower Hull
        "hull_stripe": "#FFF4D6",    # High-Contrast Cream Stripe
        "bow_cap": "#5798EB",        # Bright Sky-Cobalt Foredeck Apron (readable as Boat 3)
        "gunwale_wood": "#8B5A3C",
        "deck_light": "#E8C382",
        "deck_dark": "#B57B4C",
        "inner_wall": "#3168B8",     # Painted Cobalt Inner Coaming
        "canopy_a": "#3D7BD1",
        "canopy_b": "#FFF4D6",
        "canopy_rib": "#6E4229",
        "cabin_shadow": "#4A2C1D",
        "metal_dark": "#3A4450",
        "metal_brass": "#F5BC38",
        "accent_light": "#FFF8E6",
        "accent_ink": "#2D2118",
    },
    "boat_default_mother": {
        "hull_primary": "#945E3E",   # Warm Mekong Teak Hull
        "hull_keel": "#5E3722",      # Deep Mahogany Waterline
        "hull_stripe": "#FFC93C",    # Bright Gold Wholesale Rub-Rail
        "bow_cap": "#E8473B",        # Festive Red Prow Apron
        "gunwale_wood": "#704228",   # Sturdy Dark Timber Gunwale
        "deck_light": "#E3BA78",     # Clean Foredeck Planks
        "deck_dark": "#B37B49",      # Deck Battens & Threshold
        "inner_wall": "#875336",     # Coaming Inner Wall
        "canopy_a": "#E8473B",       # Iconic Red Canopy Bands
        "canopy_b": "#FFD859",       # Iconic Butter-Gold Canopy Bands
        "canopy_rib": "#5C331D",     # Dark Wood Canopy Arches
        "cabin_shadow": "#382016",   # Deep Cabin Interior
        "metal_dark": "#3A4450",     # Helm Console Metal
        "metal_brass": "#FFC93C",    # Bollard & Wheel Brass
        "accent_light": "#FFEFA8",   # Warm Cabin Window Glow
        "accent_ink": "#2D2118",
    },

    # ---------------- PASTEL (Sakura, Snow-White & Pearl-Birch) ----------------
    "boat_pastel_boat1": {
        "hull_primary": "#FF7AA2",   # Sakura Pink
        "hull_keel": "#D14D78",
        "hull_stripe": "#FFFFFF",    # Crisp Snow-White Rim
        "bow_cap": "#FF9EBB",
        "gunwale_wood": "#ECC7BD",   # Pale Rose-Birch
        "deck_light": "#FFF5EB",     # Cream-Ivory Deck
        "deck_dark": "#ECC7BD",      # Pale Rose-Birch Benches
        "inner_wall": "#EB6590",
        "canopy_a": "#FF7AA2",
        "canopy_b": "#FFFFFF",
        "canopy_rib": "#BA687A",
        "cabin_shadow": "#784A58",
        "metal_dark": "#8FA4B5",     # Pearl-Silver Motor
        "metal_brass": "#FFE680",    # Soft Champagne Cap
        "accent_light": "#FFFAD1",
        "accent_ink": "#2D2118",
    },
    "boat_pastel_boat2": {
        "hull_primary": "#FFE670",   # Vanilla Lemon
        "hull_keel": "#D6B438",
        "hull_stripe": "#FFFFFF",
        "bow_cap": "#FFF099",
        "gunwale_wood": "#ECC7BD",
        "deck_light": "#FFF5EB",
        "deck_dark": "#ECC7BD",
        "inner_wall": "#F2D24B",
        "canopy_a": "#FFE670",
        "canopy_b": "#FFFFFF",
        "canopy_rib": "#BA687A",
        "cabin_shadow": "#784A58",
        "metal_dark": "#8FA4B5",
        "metal_brass": "#FFE680",
        "accent_light": "#FFFAD1",
        "accent_ink": "#2D2118",
    },
    "boat_pastel_boat3": {
        "hull_primary": "#45DBC8",   # Ice Seafoam-Mint
        "hull_keel": "#26A396",
        "hull_stripe": "#FFFFFF",
        "bow_cap": "#75EDE0",
        "gunwale_wood": "#ECC7BD",
        "deck_light": "#FFF5EB",
        "deck_dark": "#ECC7BD",
        "inner_wall": "#34C4B2",
        "canopy_a": "#45DBC8",
        "canopy_b": "#FFFFFF",
        "canopy_rib": "#BA687A",
        "cabin_shadow": "#784A58",
        "metal_dark": "#8FA4B5",
        "metal_brass": "#FFE680",
        "accent_light": "#FFFAD1",
        "accent_ink": "#2D2118",
    },
    "boat_pastel_mother": {
        "hull_primary": "#F2DFCE",   # Pearl-Birch Cream Hull
        "hull_keel": "#C49E92",      # Rose-Sandstone Keel
        "hull_stripe": "#5CE0D2",    # Fresh Mint Rub-Rail
        "bow_cap": "#FF7AA2",        # Sakura Pink Bow Apron
        "gunwale_wood": "#E8C7BE",   # Pale Rose-Birch Gunwale
        "deck_light": "#FFF5EB",     # Cream-Ivory Foredeck
        "deck_dark": "#DEC0B8",      # Soft Birch Battens
        "inner_wall": "#E3BEB6",
        "canopy_a": "#FF7AA2",       # Sakura Pink & Seafoam-Mint Canopy
        "canopy_b": "#6EEAD9",
        "canopy_rib": "#BA687A",     # Dusty-Rose Arch Ribs
        "cabin_shadow": "#784A58",
        "metal_dark": "#8FA4B5",
        "metal_brass": "#FFE680",
        "accent_light": "#FFFAD1",
        "accent_ink": "#2D2118",
    },

    # ---------------- LACQUER (Vietnamese Son Mai: Jet Black & 24K Gold) ----------------
    "boat_lacquer_boat1": {
        "hull_primary": "#B81426",   # Imperial Ruby Lacquer
        "hull_keel": "#6E0916",
        "hull_stripe": "#FFD440",    # 24K Imperial Gold Rim
        "bow_cap": "#D92136",
        "gunwale_wood": "#1E1B24",   # Jet Obsidian-Black Lacquer
        "deck_light": "#362F42",     # Dark Polished Ebony Deck
        "deck_dark": "#231E2B",      # Obsidian Benches
        "inner_wall": "#991020",
        "canopy_a": "#B81426",
        "canopy_b": "#FFD440",
        "canopy_rib": "#1E1B24",
        "cabin_shadow": "#120F17",
        "metal_dark": "#1F2029",
        "metal_brass": "#FFD440",
        "accent_light": "#FFE875",
        "accent_ink": "#2D2118",
    },
    "boat_lacquer_boat2": {
        "hull_primary": "#F5BC1E",   # Burnished 24K Gold
        "hull_keel": "#A6750B",
        "hull_stripe": "#FFF2A8",    # Champagne Gold Rim
        "bow_cap": "#FFD84D",
        "gunwale_wood": "#1E1B24",
        "deck_light": "#362F42",
        "deck_dark": "#231E2B",
        "inner_wall": "#D9A014",
        "canopy_a": "#F5BC1E",
        "canopy_b": "#FFF2A8",
        "canopy_rib": "#1E1B24",
        "cabin_shadow": "#120F17",
        "metal_dark": "#1F2029",
        "metal_brass": "#FFD440",
        "accent_light": "#FFF7C2",
        "accent_ink": "#2D2118",
    },
    "boat_lacquer_boat3": {
        "hull_primary": "#1A46B8",   # Royal Sapphire Lacquer
        "hull_keel": "#0E286E",
        "hull_stripe": "#FFD440",    # 24K Gold Inlay Trim
        "bow_cap": "#3266DE",
        "gunwale_wood": "#1E1B24",
        "deck_light": "#362F42",
        "deck_dark": "#231E2B",
        "inner_wall": "#143794",
        "canopy_a": "#1A46B8",
        "canopy_b": "#FFD440",
        "canopy_rib": "#1E1B24",
        "cabin_shadow": "#120F17",
        "metal_dark": "#1F2029",
        "metal_brass": "#FFD440",
        "accent_light": "#FFE875",
        "accent_ink": "#2D2118",
    },
    "boat_lacquer_mother": {
        "hull_primary": "#1F1C26",   # Jet-Black Lacquer Mother Hull
        "hull_keel": "#100E14",
        "hull_stripe": "#FFD440",    # 24K Imperial Gold Rub-Rail
        "bow_cap": "#B81426",        # Imperial Ruby Prow Apron
        "gunwale_wood": "#24202E",
        "deck_light": "#3A3347",     # Ebony Lacquer Foredeck
        "deck_dark": "#1C1824",
        "inner_wall": "#2C2636",
        "canopy_a": "#24202E",       # Obsidian Black & 24K Gold Royal Canopy
        "canopy_b": "#FFD440",
        "canopy_rib": "#8F111F",     # Deep Ruby Lacquer Ribs
        "cabin_shadow": "#120F17",
        "metal_dark": "#1E1F29",
        "metal_brass": "#FFD440",
        "accent_light": "#FFE875",
        "accent_ink": "#2D2118",
    },

    # ---------------- LANTERN (Midnight Violet & Electric Neon) ----------------
    "boat_lantern_boat1": {
        "hull_primary": "#FF4F17",   # Neon Flame Orange
        "hull_keel": "#A82406",
        "hull_stripe": "#FFF04D",    # Neon Gold Rim
        "bow_cap": "#FF7438",
        "gunwale_wood": "#2D1C52",   # Midnight Violet
        "deck_light": "#513885",     # Indigo-Violet Deck
        "deck_dark": "#3D286B",      # Indigo Benches
        "inner_wall": "#DB3B0D",
        "canopy_a": "#FF4F17",
        "canopy_b": "#FFF04D",
        "canopy_rib": "#241242",
        "cabin_shadow": "#160B29",
        "metal_dark": "#1F2340",
        "metal_brass": "#FFE645",
        "accent_light": "#C6FF4D",
        "accent_ink": "#2D2118",
    },
    "boat_lantern_boat2": {
        "hull_primary": "#A8FF2B",   # Electric Neon Lime
        "hull_keel": "#569E0E",
        "hull_stripe": "#F4FFB8",    # Warm Lime-White Rim
        "bow_cap": "#C6FF5E",
        "gunwale_wood": "#2D1C52",
        "deck_light": "#513885",
        "deck_dark": "#3D286B",
        "inner_wall": "#84DB18",
        "canopy_a": "#A8FF2B",
        "canopy_b": "#F4FFB8",
        "canopy_rib": "#241242",
        "cabin_shadow": "#160B29",
        "metal_dark": "#1F2340",
        "metal_brass": "#FFE645",
        "accent_light": "#C6FF4D",
        "accent_ink": "#2D2118",
    },
    "boat_lantern_boat3": {
        "hull_primary": "#00E5FF",   # Electric Neon Cyan
        "hull_keel": "#0087A8",
        "hull_stripe": "#E0FFFF",    # Ice-White Rim
        "bow_cap": "#5CEEFF",
        "gunwale_wood": "#2D1C52",
        "deck_light": "#513885",
        "deck_dark": "#3D286B",
        "inner_wall": "#00BED6",
        "canopy_a": "#00E5FF",
        "canopy_b": "#E0FFFF",
        "canopy_rib": "#241242",
        "cabin_shadow": "#160B29",
        "metal_dark": "#1F2340",
        "metal_brass": "#FFE645",
        "accent_light": "#C6FF4D",
        "accent_ink": "#2D2118",
    },
    "boat_lantern_mother": {
        "hull_primary": "#2E1A54",   # Deep Twilight Violet Hull
        "hull_keel": "#1B0D36",
        "hull_stripe": "#00E5FF",    # Electric Cyan Rub-Rail
        "bow_cap": "#00E5FF",        # Electric Cyan Bow Apron
        "gunwale_wood": "#382266",
        "deck_light": "#513885",     # Luminous Indigo Foredeck
        "deck_dark": "#341E5E",
        "inner_wall": "#402970",
        "canopy_a": "#FF2E88",       # Electric Neon-Magenta & Lantern Gold Canopy
        "canopy_b": "#FFE645",
        "canopy_rib": "#241242",
        "cabin_shadow": "#160B29",
        "metal_dark": "#1F2340",
        "metal_brass": "#FFE645",
        "accent_light": "#C6FF4D",   # Neon-Lime Glowing Cabin Windows
        "accent_ink": "#2D2118",
    },
}


def generate_atlas_png(palette: Dict[str, str], out_path: str) -> None:
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    img = Image.new("RGB", (512, 512), (255, 255, 255))
    draw = ImageDraw.Draw(img)
    for slot_name, (col, row) in ATLAS_SLOTS.items():
        rgb = hex_rgb(palette[slot_name])
        x0, y0 = col * 128, row * 128
        draw.rectangle([x0, y0, x0 + 127, y0 + 127], fill=rgb)
    img.save(out_path, format="PNG", optimize=True)


# ---------------------------------------------------------------------------
# Watertight Low-Poly Mesh Builder (builds in right-handed geometry space,
# verifies manifold closedness & positive signed volume per solid part).
# ---------------------------------------------------------------------------
@dataclass
class FaceRecord:
    verts: Tuple[int, int, int]
    uv: Tuple[float, float]
    smooth_group: int  # 0 = flat face normal; >0 = smooth vertex normal inside group


@dataclass
class SolidPart:
    name: str
    positions: List[np.ndarray] = field(default_factory=list)
    faces: List[FaceRecord] = field(default_factory=list)

    def add_vertex(self, x: float, y: float, z: float) -> int:
        self.positions.append(np.array([float(x), float(y), float(z)], dtype=np.float64))
        return len(self.positions) - 1

    def add_tri(self, i0: int, i1: int, i2: int, slot: str, smooth_group: int = 0) -> None:
        if i0 == i1 or i1 == i2 or i2 == i0:
            return
        p0, p1, p2 = self.positions[i0], self.positions[i1], self.positions[i2]
        cross = np.cross(p1 - p0, p2 - p0)
        if np.linalg.norm(cross) < 1e-11:
            return
        self.faces.append(FaceRecord((i0, i1, i2), slot_uv(slot), smooth_group))

    def add_quad(self, i0: int, i1: int, i2: int, i3: int, slot: str, smooth_group: int = 0) -> None:
        # CCW quad i0->i1->i2->i3 split along shortest diagonal for cleaner shading
        d02 = np.linalg.norm(self.positions[i2] - self.positions[i0])
        d13 = np.linalg.norm(self.positions[i3] - self.positions[i1])
        if d02 <= d13:
            self.add_tri(i0, i1, i2, slot, smooth_group)
            self.add_tri(i0, i2, i3, slot, smooth_group)
        else:
            self.add_tri(i0, i1, i3, slot, smooth_group)
            self.add_tri(i1, i2, i3, slot, smooth_group)

    def add_beveled_box(
        self,
        cx: float,
        cy: float,
        cz: float,
        sx: float,
        sy: float,
        sz: float,
        slot: str,
        top_slot: str | None = None,
        taper_top_x: float = 1.0,
        taper_top_z: float = 1.0,
        shift_top_x: float = 0.0,
        shift_top_z: float = 0.0,
    ) -> None:
        """Watertight hexahedron centered in X/Z with y in [cy - sy/2, cy + sy/2]."""
        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        tx, tz = hx * taper_top_x, hz * taper_top_z
        # Bottom ring (y-) CCW when viewed from bottom: (-,-), (+,-), (+,+), (-,+)
        b0 = self.add_vertex(cx - hx, cy - hy, cz - hz)
        b1 = self.add_vertex(cx + hx, cy - hy, cz - hz)
        b2 = self.add_vertex(cx + hx, cy - hy, cz + hz)
        b3 = self.add_vertex(cx - hx, cy - hy, cz + hz)
        # Top ring (y+)
        t0 = self.add_vertex(cx + shift_top_x - tx, cy + hy, cz + shift_top_z - tz)
        t1 = self.add_vertex(cx + shift_top_x + tx, cy + hy, cz + shift_top_z - tz)
        t2 = self.add_vertex(cx + shift_top_x + tx, cy + hy, cz + shift_top_z + tz)
        t3 = self.add_vertex(cx + shift_top_x - tx, cy + hy, cz + shift_top_z + tz)

        # Outward CCW faces (right-handed: cross(v1-v0, v2-v0) points outward)
        self.add_quad(b0, b1, b2, b3, slot)
        self.add_quad(t3, t2, t1, t0, top_slot or slot)
        self.add_quad(b0, t0, t1, b1, slot)  # -Z face (outward -Z)
        self.add_quad(b1, t1, t2, b2, slot)  # +X face (outward +X)
        self.add_quad(b2, t2, t3, b3, slot)  # +Z face (outward +Z)
        self.add_quad(b3, t3, t0, b0, slot)  # -X face (outward -X)

    def add_frustum(
        self,
        p_bot: Vec3,
        p_top: Vec3,
        rx_bot: float,
        rz_bot: float,
        rx_top: float,
        rz_top: float,
        sides: int,
        side_slot: str,
        cap_slot: str | None = None,
        smooth_group: int = 0,
        yaw_offset: float = 0.0,
    ) -> None:
        """Watertight oriented prism/cylinder along axis p_bot -> p_top."""
        pb = np.array(p_bot, dtype=np.float64)
        pt = np.array(p_top, dtype=np.float64)
        axis = pt - pb
        L = np.linalg.norm(axis)
        if L < 1e-8:
            return
        fwd = axis / L
        ref = np.array([1.0, 0.0, 0.0]) if abs(fwd[1]) > 0.9 else np.array([0.0, 1.0, 0.0])
        u = np.cross(ref, fwd)
        u /= np.linalg.norm(u)
        v = np.cross(fwd, u)  # (u, v, fwd) is right-handed

        ring_b = []
        ring_t = []
        for s in range(sides):
            ang = yaw_offset + (2.0 * math.pi * s) / sides
            ca, sa = math.cos(ang), math.sin(ang)
            off_b = u * (ca * rx_bot) + v * (sa * rz_bot)
            off_t = u * (ca * rx_top) + v * (sa * rz_top)
            ring_b.append(self.add_vertex(*(pb + off_b)))
            ring_t.append(self.add_vertex(*(pt + off_t)))

        for s in range(sides):
            sn = (s + 1) % sides
            # (u x v = fwd), so going s -> s+1 on top is CCW around +fwd
            self.add_quad(ring_b[s], ring_b[sn], ring_t[sn], ring_t[s], side_slot, smooth_group)

        cb = self.add_vertex(*pb)
        ct = self.add_vertex(*pt)
        cslot = cap_slot or side_slot
        for s in range(sides):
            sn = (s + 1) % sides
            self.add_tri(cb, ring_b[sn], ring_b[s], cslot, 0)
            self.add_tri(ct, ring_t[s], ring_t[sn], cslot, 0)

    def ensure_outward_volume(self) -> float:
        """Flips winding if signed volume is negative; returns positive volume."""
        vol = self.signed_volume()
        if vol < 0:
            self.faces = [
                FaceRecord((f.verts[0], f.verts[2], f.verts[1]), f.uv, f.smooth_group)
                for f in self.faces
            ]
            vol = -vol
        return vol

    def signed_volume(self) -> float:
        vol6 = 0.0
        for f in self.faces:
            p0 = self.positions[f.verts[0]]
            p1 = self.positions[f.verts[1]]
            p2 = self.positions[f.verts[2]]
            vol6 += float(np.dot(p0, np.cross(p1, p2)))
        return vol6 / 6.0

    def manifold_report(self) -> Tuple[int, int, int]:
        """Returns (open_boundary_edges, non_manifold_edges, flipped_edges)."""
        directed = Counter()
        undirected = Counter()
        for f in self.faces:
            v0, v1, v2 = f.verts
            for a, b in ((v0, v1), (v1, v2), (v2, v0)):
                directed[(a, b)] += 1
                key = (min(a, b), max(a, b))
                undirected[key] += 1
        boundary = sum(1 for c in undirected.values() if c == 1)
        non_manifold = sum(1 for c in undirected.values() if c != 2)
        flipped = sum(1 for (a, b), c in directed.items() if c > 1 or directed[(b, a)] != 1)
        return boundary, non_manifold, flipped


def build_lofted_shell(
    name: str,
    stations: Sequence[dict],
    band_slots: Sequence[str],
    smooth_bands: Sequence[int],
    cap_slot_start: str,
    cap_slot_end: str,
) -> SolidPart:
    """
    Lofts a closed hull U-section cross-section across stations along Z (or X).
    Each station dict defines symmetric half-widths & Y heights for 13 points:
      0: outer keel center (x=0, y=y_keel)
      1..6: starboard side from bilge -> upper_hull -> stripe -> gunwale_out -> gunwale_in -> floor_side
      7..12: port side mirrored
    """
    part = SolidPart(name)
    rings: List[List[int]] = []

    for st in stations:
        z = st["z"]
        # Key profile points (half-width, y) from bottom keel up starboard side, around rim, down to inner floor
        pts_half = [
            (0.0, st["y_keel"]),                 # 0: keel center
            (st["w_bilge"], st["y_bilge"]),      # 1: bilge starboard
            (st["w_hull"], st["y_hull"]),        # 2: upper hull flank (just below stripe)
            (st["w_stripe"], st["y_stripe"]),    # 3: top of accent stripe
            (st["w_gun_out"], st["y_gun"]),      # 4: outer gunwale lip
            (st["w_gun_in"], st["y_gun"]),       # 5: inner gunwale rim
            (st["w_floor"], st["y_floor"]),      # 6: inner deck floor starboard
        ]
        ring = []
        # Add 0..6
        for hw, yy in pts_half:
            ring.append(part.add_vertex(hw, yy, z))
        # Add mirrored 6..1 -> indices 7..12
        for idx in range(6, 0, -1):
            hw, yy = pts_half[idx]
            ring.append(part.add_vertex(-hw, yy, z))
        rings.append(ring)

    # Ring length = 13:
    # Edge segments around perimeter (13 edges from k -> (k+1)%13):
    #   0: 0->1   (keel stb)
    #   1: 1->2   (hull primary stb)
    #   2: 2->3   (stripe stb)
    #   3: 3->4   (gunwale outer bevel stb)
    #   4: 4->5   (gunwale top stb)
    #   5: 5->6   (inner wall stb)
    #   6: 6->7   (inner floor center)
    #   7: 7->8   (inner wall port)
    #   8: 8->9   (gunwale top port)
    #   9: 9->10  (gunwale outer bevel port)
    #  10: 10->11 (stripe port)
    #  11: 11->12 (hull primary port)
    #  12: 12->0  (keel port)
    for si in range(len(rings) - 1):
        r0 = rings[si]
        r1 = rings[si + 1]
        for k in range(13):
            kn = (k + 1) % 13
            part.add_quad(r0[k], r0[kn], r1[kn], r1[k], band_slots[k], smooth_bands[k])

    # Cap start (min Z -> outward normal -Z) & cap end (max Z -> outward normal +Z)
    def add_u_cap(ring: List[int], outward_neg_z: bool, slot: str) -> None:
        # Triangulate the non-convex U-polygon cleanly by bridging outer-to-inner pairs
        # Outer points left-to-right: 12, 11, 10, 9 (gun_out_port) .. 0 .. 1, 2, 3, 4
        # Inner points left-to-right: 8 (gun_in_port), 7 (floor_port), 6 (floor_stb), 5 (gun_in_stb)
        tris_cw_from_pos_z = [
            (0, 12, 7), (7, 12, 11), (7, 11, 10), (7, 10, 9), (7, 9, 8),
            (0, 7, 6),
            (0, 6, 1), (6, 1, 2), (6, 2, 3), (6, 3, 4), (6, 4, 5),
        ]
        # Let's determine exact geometric normal and orient every tri along outward Z
        want_sign = -1.0 if outward_neg_z else 1.0
        for a, b, c in tris_cw_from_pos_z:
            ia, ib, ic = ring[a], ring[b], ring[c]
            pa, pb, pc = part.positions[ia], part.positions[ib], part.positions[ic]
            nz = float(np.cross(pb - pa, pc - pa)[2])
            if abs(nz) < 1e-11:
                continue
            if (nz > 0 and want_sign > 0) or (nz < 0 and want_sign < 0):
                part.add_tri(ia, ib, ic, slot, 0)
            else:
                part.add_tri(ia, ic, ib, slot, 0)

    add_u_cap(rings[0], outward_neg_z=True, slot=cap_slot_start)
    add_u_cap(rings[-1], outward_neg_z=False, slot=cap_slot_end)
    part.ensure_outward_volume()
    return part


# ---------------------------------------------------------------------------
# Boat_Small Geometry (OBJ local coords: +Z = Bow, -Z = Stern, Y = Up)
# Matches Boat.prefab's Y=+90deg rotation -> parent +X = Bow
# ---------------------------------------------------------------------------
def build_boat_small() -> List[SolidPart]:
    parts: List[SolidPart] = []

    # 1. Main Watertight Stylized Sampan Hull (z in [-0.39, +0.50])
    # Slightly plump cartoon beam, bold rocker, curved gunwales, pointed bow nose
    hull_stations = [
        {  # 0: Stern transom (-0.39)
            "z": -0.390, "y_keel": 0.014, "w_bilge": 0.115, "y_bilge": 0.052,
            "w_hull": 0.145, "y_hull": 0.132, "w_stripe": 0.154, "y_stripe": 0.168,
            "w_gun_out": 0.166, "w_gun_in": 0.134, "y_gun": 0.194,
            "w_floor": 0.105, "y_floor": 0.072,
        },
        {  # 1: Aft quarter (-0.28)
            "z": -0.280, "y_keel": 0.004, "w_bilge": 0.145, "y_bilge": 0.044,
            "w_hull": 0.172, "y_hull": 0.126, "w_stripe": 0.180, "y_stripe": 0.162,
            "w_gun_out": 0.190, "w_gun_in": 0.156, "y_gun": 0.188,
            "w_floor": 0.125, "y_floor": 0.068,
        },
        {  # 2: Mid-aft (-0.12)
            "z": -0.120, "y_keel": 0.000, "w_bilge": 0.156, "y_bilge": 0.040,
            "w_hull": 0.180, "y_hull": 0.124, "w_stripe": 0.186, "y_stripe": 0.160,
            "w_gun_out": 0.194, "w_gun_in": 0.160, "y_gun": 0.186,
            "w_floor": 0.130, "y_floor": 0.066,
        },
        {  # 3: Mid-fore (+0.08)
            "z": 0.080, "y_keel": 0.000, "w_bilge": 0.152, "y_bilge": 0.042,
            "w_hull": 0.176, "y_hull": 0.126, "w_stripe": 0.183, "y_stripe": 0.162,
            "w_gun_out": 0.191, "w_gun_in": 0.157, "y_gun": 0.188,
            "w_floor": 0.126, "y_floor": 0.068,
        },
        {  # 4: Fore quarter (+0.24)
            "z": 0.240, "y_keel": 0.008, "w_bilge": 0.128, "y_bilge": 0.052,
            "w_hull": 0.154, "y_hull": 0.136, "w_stripe": 0.162, "y_stripe": 0.172,
            "w_gun_out": 0.170, "w_gun_in": 0.138, "y_gun": 0.198,
            "w_floor": 0.104, "y_floor": 0.080,
        },
        {  # 5: Bow shoulder (+0.37)
            "z": 0.370, "y_keel": 0.026, "w_bilge": 0.082, "y_bilge": 0.072,
            "w_hull": 0.105, "y_hull": 0.152, "w_stripe": 0.112, "y_stripe": 0.188,
            "w_gun_out": 0.118, "w_gun_in": 0.090, "y_gun": 0.214,
            "w_floor": 0.062, "y_floor": 0.102,
        },
        {  # 6: Bow taper (+0.45)
            "z": 0.450, "y_keel": 0.056, "w_bilge": 0.042, "y_bilge": 0.098,
            "w_hull": 0.056, "y_hull": 0.174, "w_stripe": 0.060, "y_stripe": 0.206,
            "w_gun_out": 0.064, "w_gun_in": 0.044, "y_gun": 0.232,
            "w_floor": 0.024, "y_floor": 0.128,
        },
        {  # 7: Bow stem (+0.50)
            "z": 0.500, "y_keel": 0.088, "w_bilge": 0.015, "y_bilge": 0.125,
            "w_hull": 0.022, "y_hull": 0.190, "w_stripe": 0.024, "y_stripe": 0.220,
            "w_gun_out": 0.026, "w_gun_in": 0.014, "y_gun": 0.244,
            "w_floor": 0.008, "y_floor": 0.156,
        },
    ]

    band_slots = [
        "hull_keel",     # 0->1
        "hull_primary",  # 1->2
        "hull_stripe",   # 2->3
        "hull_primary",  # 3->4 (outer upper rim flange - pops color from overhead camera)
        "hull_stripe",   # 4->5 (crisp bright rim framing the boat from above!)
        "inner_wall",    # 5->6 (bold boat color lining cockpit walls)
        "deck_light",    # 6->7 (warm bamboo floor)
        "inner_wall",    # 7->8
        "hull_stripe",   # 8->9
        "hull_primary",  # 9->10
        "hull_stripe",   # 10->11
        "hull_primary",  # 11->12
        "hull_keel",     # 12->0
    ]
    # Smooth outer hull flanks & gunwale outer curve (group 1), flat inner deck/walls (0)
    smooth_bands = [1, 1, 1, 1, 0, 0, 0, 0, 0, 1, 1, 1, 1]
    parts.append(
        build_lofted_shell(
            "SmallHull",
            hull_stations,
            band_slots,
            smooth_bands,
            cap_slot_start="hull_primary",
            cap_slot_end="bow_cap",
        )
    )

    # 2. Raised Bow Foredeck Nose Cap (bung mui) at z in [+0.31, +0.485]
    # Tucked strictly inside gunwale_in so zero side poke-through, cleanly welcomes Prop_DragonTrim at (0, 0.11, +0.42)
    bow_cap = SolidPart("BowForedeckCap")
    c_stations = [
        (0.310, 0.135, 0.104, 0.196, 0.096, 0.198),
        (0.380, 0.148, 0.076, 0.210, 0.068, 0.212),
        (0.450, 0.168, 0.036, 0.226, 0.028, 0.228),
        (0.488, 0.188, 0.012, 0.240, 0.008, 0.240),
    ]
    cap_rings = []
    for zz, yb, wb, yt, wt, ym in c_stations:
        pts = [
            bow_cap.add_vertex(-wb, yb, zz),
            bow_cap.add_vertex(wb, yb, zz),
            bow_cap.add_vertex(wt, yt, zz),
            bow_cap.add_vertex(0.0, ym + 0.010, zz),
            bow_cap.add_vertex(-wt, yt, zz),
        ]
        cap_rings.append(pts)
    for si in range(len(cap_rings) - 1):
        r0, r1 = cap_rings[si], cap_rings[si + 1]
        bow_cap.add_quad(r0[0], r0[1], r1[1], r1[0], "inner_wall")
        bow_cap.add_quad(r0[1], r0[2], r1[2], r1[1], "hull_stripe")
        bow_cap.add_quad(r0[2], r0[3], r1[3], r1[2], "bow_cap")
        bow_cap.add_quad(r0[3], r0[4], r1[4], r1[3], "bow_cap")
        bow_cap.add_quad(r0[4], r0[0], r1[0], r1[4], "hull_stripe")
    for ring, rev in ((cap_rings[0], True), (cap_rings[-1], False)):
        if rev:
            bow_cap.add_tri(ring[0], ring[2], ring[1], "gunwale_wood")
            bow_cap.add_tri(ring[0], ring[3], ring[2], "bow_cap")
            bow_cap.add_tri(ring[0], ring[4], ring[3], "bow_cap")
        else:
            bow_cap.add_tri(ring[0], ring[1], ring[2], "gunwale_wood")
            bow_cap.add_tri(ring[0], ring[2], ring[3], "bow_cap")
            bow_cap.add_tri(ring[0], ring[3], ring[4], "bow_cap")
    bow_cap.ensure_outward_volume()
    parts.append(bow_cap)

    # 3. Interior Deck Planks, Wooden Thwart Benches & Colored Rear Apron (zero poke-through!)
    interior = SolidPart("SmallInterior")
    # Painted stern deck apron / helmsman platform (z in [-0.372, -0.230], width 0.210 -> +/-0.105 strictly inside w_floor!)
    # Seats Pole_* cleanly at Boat root (-0.32, 0.14, 0.08) -> OBJ (-0.08, 0.14, -0.32)
    interior.add_beveled_box(
        0.0, 0.118, -0.302, 0.206, 0.068, 0.136, "gunwale_wood", top_slot="bow_cap",
        taper_top_x=1.06, taper_top_z=1.0,
    )
    # Two warm wooden transverse thwart benches + bright signature seat cushion pads
    interior.add_beveled_box(
        0.0, 0.136, -0.020, 0.240, 0.032, 0.072, "gunwale_wood", top_slot="deck_dark"
    )
    interior.add_beveled_box(
        0.0, 0.144, 0.190, 0.198, 0.032, 0.066, "gunwale_wood", top_slot="deck_dark"
    )
    # Bright colored seat cushion strips on center & fore benches (boosts overhead boat color separation)
    interior.add_beveled_box(
        0.0, 0.158, -0.020, 0.145, 0.014, 0.052, "hull_primary", top_slot="bow_cap"
    )
    interior.add_beveled_box(
        0.0, 0.166, 0.190, 0.118, 0.014, 0.046, "hull_primary", top_slot="bow_cap"
    )
    # Two center bamboo floorboard runners strictly inside sunken well
    for sx in (-0.042, 0.042):
        interior.add_beveled_box(
            sx, 0.078, -0.020, 0.052, 0.016, 0.360, "deck_dark", top_slot="deck_light"
        )
    parts.append(interior)

    # 4. Compact Cartoon Outboard Motor at Stern (z in [-0.500, -0.375])
    motor = SolidPart("OutboardMotor")
    # Clamp & mounting bracket hugging transom (-0.390)
    motor.add_beveled_box(0.0, 0.175, -0.400, 0.078, 0.068, 0.052, "metal_dark")
    # Lower shaft & skeg dipping to waterline
    motor.add_beveled_box(
        0.0, 0.095, -0.435, 0.034, 0.135, 0.048, "metal_dark",
        taper_top_x=1.15, taper_top_z=1.15,
    )
    # Beveled motor hood cowling (top y=0.295)
    motor.add_beveled_box(
        0.0, 0.238, -0.448, 0.104, 0.092, 0.102, "metal_dark",
        taper_top_x=0.84, taper_top_z=0.84,
    )
    # Brass top cap highlight (clear overhead stern marker, top y=0.312)
    motor.add_beveled_box(
        0.0, 0.296, -0.448, 0.076, 0.026, 0.074, "metal_brass",
        taper_top_x=0.78, taper_top_z=0.78,
    )
    # Short angled tiller handle extending forward into helm area
    motor.add_frustum(
        (0.0, 0.215, -0.415),
        (-0.028, 0.235, -0.320),
        0.014, 0.014, 0.011, 0.011,
        sides=6, side_slot="metal_dark", cap_slot="metal_brass",
    )
    parts.append(motor)

    return parts


# ---------------------------------------------------------------------------
# Mother_Boat Geometry
# Built in intuitive Unity-aligned coords:
#   +X = Bow (toward GOAL, Prop_DragonProw at (+0.45, 0.13, 0))
#   -X = Stern (toward small boats, stern-port prop at (-0.38, 0.16, +0.12))
#   +Y = Up, Z = Port (+Z) / Starboard (-Z)
# Exported with x_obj = -x_u and reversed winding so Unity's OBJ X-flip
# brings it back cleanly into +X = Bow!
# ---------------------------------------------------------------------------
def build_mother_boat() -> List[SolidPart]:
    parts: List[SolidPart] = []

    # 1. Watertight Wholesale Barge Hull (x_u in [-0.49, +0.50])
    # First construct along local Z, then map (x, y, z) -> (z, y, x) into Unity coords!
    hull_stations_z = [
        {  # 0: Rounded Stern Transom (x_u = -0.490)
            "z": -0.490, "y_keel": 0.018, "w_bilge": 0.098, "y_bilge": 0.058,
            "w_hull": 0.126, "y_hull": 0.134, "w_stripe": 0.134, "y_stripe": 0.166,
            "w_gun_out": 0.145, "w_gun_in": 0.116, "y_gun": 0.190,
            "w_floor": 0.092, "y_floor": 0.118,
        },
        {  # 1: Aft Stern Platform (-0.400) -> supports (-0.38, 0.16, +0.12) cleanly!
            "z": -0.400, "y_keel": 0.005, "w_bilge": 0.130, "y_bilge": 0.048,
            "w_hull": 0.156, "y_hull": 0.128, "w_stripe": 0.164, "y_stripe": 0.160,
            "w_gun_out": 0.174, "w_gun_in": 0.142, "y_gun": 0.184,
            "w_floor": 0.115, "y_floor": 0.118,
        },
        {  # 2: Cabin Rear (-0.310)
            "z": -0.310, "y_keel": 0.000, "w_bilge": 0.144, "y_bilge": 0.042,
            "w_hull": 0.168, "y_hull": 0.122, "w_stripe": 0.175, "y_stripe": 0.154,
            "w_gun_out": 0.184, "w_gun_in": 0.150, "y_gun": 0.178,
            "w_floor": 0.124, "y_floor": 0.110,
        },
        {  # 3: Cabin Mid (-0.120)
            "z": -0.120, "y_keel": 0.000, "w_bilge": 0.146, "y_bilge": 0.040,
            "w_hull": 0.170, "y_hull": 0.120, "w_stripe": 0.176, "y_stripe": 0.152,
            "w_gun_out": 0.185, "w_gun_in": 0.152, "y_gun": 0.176,
            "w_floor": 0.126, "y_floor": 0.110,
        },
        {  # 4: Cabin Front (+0.080)
            "z": 0.080, "y_keel": 0.000, "w_bilge": 0.142, "y_bilge": 0.042,
            "w_hull": 0.166, "y_hull": 0.122, "w_stripe": 0.173, "y_stripe": 0.154,
            "w_gun_out": 0.182, "w_gun_in": 0.149, "y_gun": 0.178,
            "w_floor": 0.124, "y_floor": 0.115,
        },
        {  # 5: Open Foredeck Mid (+0.230)
            "z": 0.230, "y_keel": 0.004, "w_bilge": 0.128, "y_bilge": 0.048,
            "w_hull": 0.152, "y_hull": 0.128, "w_stripe": 0.159, "y_stripe": 0.160,
            "w_gun_out": 0.168, "w_gun_in": 0.136, "y_gun": 0.184,
            "w_floor": 0.110, "y_floor": 0.116,
        },
        {  # 6: Bow Shoulder (+0.360)
            "z": 0.360, "y_keel": 0.018, "w_bilge": 0.094, "y_bilge": 0.064,
            "w_hull": 0.116, "y_hull": 0.142, "w_stripe": 0.123, "y_stripe": 0.174,
            "w_gun_out": 0.130, "w_gun_in": 0.102, "y_gun": 0.198,
            "w_floor": 0.078, "y_floor": 0.122,
        },
        {  # 7: Bow Taper (+0.450)
            "z": 0.450, "y_keel": 0.048, "w_bilge": 0.046, "y_bilge": 0.094,
            "w_hull": 0.062, "y_hull": 0.168, "w_stripe": 0.066, "y_stripe": 0.198,
            "w_gun_out": 0.072, "w_gun_in": 0.050, "y_gun": 0.218,
            "w_floor": 0.034, "y_floor": 0.136,
        },
        {  # 8: Prow Tip (+0.500)
            "z": 0.500, "y_keel": 0.082, "w_bilge": 0.016, "y_bilge": 0.124,
            "w_hull": 0.024, "y_hull": 0.188, "w_stripe": 0.026, "y_stripe": 0.214,
            "w_gun_out": 0.028, "w_gun_in": 0.015, "y_gun": 0.234,
            "w_floor": 0.010, "y_floor": 0.156,
        },
    ]

    band_slots = [
        "hull_keel", "hull_primary", "hull_stripe", "gunwale_wood", "gunwale_wood",
        "inner_wall", "deck_light", "inner_wall", "gunwale_wood", "gunwale_wood",
        "hull_stripe", "hull_primary", "hull_keel",
    ]
    smooth_bands = [1, 1, 1, 1, 0, 0, 0, 0, 0, 1, 1, 1, 1]
    hull_z = build_lofted_shell(
        "MotherHull",
        hull_stations_z,
        band_slots,
        smooth_bands,
        cap_slot_start="hull_primary",
        cap_slot_end="gunwale_wood",
    )
    # Rotate (x, y, z) -> (z, y, -x) so length aligns with +X (Bow) in Unity space
    hull = SolidPart("MotherHull")
    for p in hull_z.positions:
        hull.add_vertex(p[2], p[1], -p[0])
    hull.faces = list(hull_z.faces)
    hull.ensure_outward_volume()
    parts.append(hull)

    # 2. Raised Bow Foredeck Apron & Brass Prow Fin (+X in [0.355, 0.492])
    # Welcomes Prop_DragonProw at (+0.45, 0.13, 0) seamlessly
    bow = SolidPart("MotherBowDeck")
    bow_slices = [
        (0.355, 0.124, 0.096, 0.190, 0.086),
        (0.425, 0.140, 0.064, 0.204, 0.054),
        (0.470, 0.160, 0.030, 0.218, 0.022),
        (0.494, 0.180, 0.011, 0.229, 0.008),
    ]
    b_rings = []
    for xx, yb, wb, yt, wt in bow_slices:
        pts = [
            bow.add_vertex(xx, yb, -wb),
            bow.add_vertex(xx, yb, wb),
            bow.add_vertex(xx, yt, wt),
            bow.add_vertex(xx, yt + 0.012, 0.0),
            bow.add_vertex(xx, yt, -wt),
        ]
        b_rings.append(pts)
    for si in range(len(b_rings) - 1):
        r0, r1 = b_rings[si], b_rings[si + 1]
        bow.add_quad(r0[0], r1[0], r1[1], r0[1], "gunwale_wood")
        bow.add_quad(r0[1], r1[1], r1[2], r0[2], "hull_stripe")
        bow.add_quad(r0[2], r1[2], r1[3], r0[3], "bow_cap")
        bow.add_quad(r0[3], r1[3], r1[4], r0[4], "bow_cap")
        bow.add_quad(r0[4], r1[4], r1[0], r0[0], "hull_stripe")
    for ring, back in ((b_rings[0], True), (b_rings[-1], False)):
        if back:
            bow.add_tri(ring[0], ring[1], ring[2], "gunwale_wood")
            bow.add_tri(ring[0], ring[2], ring[3], "bow_cap")
            bow.add_tri(ring[0], ring[3], ring[4], "bow_cap")
        else:
            bow.add_tri(ring[0], ring[2], ring[1], "gunwale_wood")
            bow.add_tri(ring[0], ring[3], ring[2], "bow_cap")
            bow.add_tri(ring[0], ring[4], ring[3], "bow_cap")
    bow.ensure_outward_volume()
    parts.append(bow)

    # Brass stem crest bar right at bow ridge
    bow_fin = SolidPart("MotherBowCrest")
    bow_fin.add_beveled_box(
        0.478, 0.228, 0.0, 0.036, 0.024, 0.022, "metal_brass",
        taper_top_x=0.65, taper_top_z=0.70, shift_top_x=0.008,
    )
    parts.append(bow_fin)

    # 3. Receiving Foredeck Planking, Threshold & Docking Bollards (NO CARGO!)
    foredeck = SolidPart("MotherForedeck")
    # Plank runners on foredeck (+X in [0.10, 0.35])
    for sz in (-0.062, 0.0, 0.062):
        foredeck.add_beveled_box(0.225, 0.123, sz, 0.245, 0.016, 0.038, "deck_dark", top_slot="deck_light")
    # Transverse wooden threshold beam separating cabin & receiving dock
    foredeck.add_beveled_box(0.095, 0.132, 0.0, 0.028, 0.028, 0.270, "deck_dark")
    # 4 sturdy brass-capped docking bollards along receiving gunwales (very readable from above)
    for bx, bz in ((0.165, 0.158), (0.165, -0.158), (0.315, 0.144), (0.315, -0.144)):
        foredeck.add_frustum(
            (bx, 0.165, bz), (bx, 0.228, bz),
            0.022, 0.022, 0.020, 0.020,
            sides=6, side_slot="gunwale_wood", cap_slot="gunwale_wood",
        )
        foredeck.add_frustum(
            (bx, 0.228, bz), (bx, 0.246, bz),
            0.025, 0.025, 0.017, 0.017,
            sides=6, side_slot="metal_brass", cap_slot="metal_brass",
        )
    parts.append(foredeck)

    # 4. Iconic Striped Arched Mekong Canopy Cabin (x_u in [-0.325, +0.085])
    # Solid lower cabin side walls + warm glowing windows + dark interior + 7-stripe roof + 3 wood ribs
    cabin = SolidPart("MotherCabin")

    # Dark interior floor/bulkhead core inside tunnel (recessed slightly from canopy ends so overhang casts shadow)
    cabin.add_beveled_box(-0.120, 0.192, 0.0, 0.340, 0.165, 0.244, "cabin_shadow", top_slot="cabin_shadow")
    # Port & Starboard wooden lower cabin side walls (between hull & canopy eave)
    for side in (-1.0, 1.0):
        cabin.add_beveled_box(-0.120, 0.205, side * 0.144, 0.382, 0.085, 0.032, "gunwale_wood", top_slot="gunwale_wood")
        # Two crisp warm lantern-glow window panels per side
        for wx in (-0.215, -0.025):
            cabin.add_beveled_box(wx, 0.215, side * 0.161, 0.095, 0.044, 0.010, "accent_light", top_slot="gunwale_wood")

    # Arched Striped Canopy Shell (7 alternating stripes from x=-0.325 to x=+0.085)
    # Use thick watertight arch cross-section (7 outer arc points + 7 inner arc points = 14 pts)
    canopy = SolidPart("MotherCanopyRoof")
    x_start, x_end = -0.325, 0.085
    n_stripes = 7
    x_cuts = [x_start + (x_end - x_start) * i / n_stripes for i in range(n_stripes + 1)]
    # Arch angular samples across top: 8 angles from -72 deg to +72 deg -> 9 outer + 9 inner = 18 pts
    # Wait: let's use 7 points per arc (6 quads across arch width) -> crisp round arch, compact tris!
    arc_n = 7
    half_z_base = 0.166
    y_eave = 0.238
    arch_rise = 0.136  # Peak y = 0.238 + 0.136 = 0.374 (outer), rib peak = 0.382!
    thick = 0.022

    # Build arch profile offsets cleanly
    c_rings: List[List[int]] = []
    for xi in x_cuts:
        outer_pts = []
        inner_pts = []
        for k in range(arc_n):
            # Parameter t in [-1, 1] across beam
            t = -1.0 + 2.0 * k / (arc_n - 1)
            ang = t * (math.pi * 0.5)
            zz = math.sin(ang) * half_z_base
            yy = y_eave + math.cos(ang) * arch_rise
            # Inward normal in YZ plane
            nz = math.sin(ang)
            ny = math.cos(ang)
            outer_pts.append((xi, yy, zz))
            inner_pts.append((xi, max(y_eave - 0.01, yy - ny * thick), zz - nz * thick))
        ring = []
        for pt in outer_pts:
            ring.append(canopy.add_vertex(*pt))
        for pt in reversed(inner_pts):
            ring.append(canopy.add_vertex(*pt))
        c_rings.append(ring)

    m = arc_n * 2  # 14 verts per ring
    for si in range(n_stripes):
        stripe_slot = "canopy_a" if (si % 2 == 0) else "canopy_b"
        r0, r1 = c_rings[si], c_rings[si + 1]
        for k in range(m):
            kn = (k + 1) % m
            # k in 0..5 is outer roof arc, 6 is port eave edge, 7..12 is inner ceiling, 13 is stb eave edge
            if k <= arc_n - 2:
                slot = stripe_slot
                sg = 2  # smooth along outer roof arc
            elif k in (arc_n - 1, m - 1):
                slot = stripe_slot
                sg = 0
            else:
                slot = "cabin_shadow"
                sg = 0
            canopy.add_quad(r0[k], r1[k], r1[kn], r0[kn], slot, sg)

    # Cap front & back rim arches
    for idx_ring, slot, flip in ((0, "canopy_rib", False), (-1, "canopy_rib", True)):
        r = c_rings[idx_ring]
        for k in range(arc_n - 1):
            a, b = r[k], r[k + 1]
            c, d = r[m - 2 - k], r[m - 1 - k]
            if not flip:
                canopy.add_quad(a, b, c, d, slot, 0)
            else:
                canopy.add_quad(d, c, b, a, slot, 0)
    canopy.ensure_outward_volume()

    # 3 Raised Dark-Wood Canopy Arch Ribs (rear edge, mid arch, front edge -> breaks silhouette cleanly)
    ribs = SolidPart("MotherCanopyRibs")
    for rx in (-0.318, -0.120, 0.078):
        rib_hw = 0.013
        rib_outer_z = 0.174
        rib_eave = 0.232
        rib_rise = 0.148  # Peak = 0.380
        rib_in_thick = 0.020
        r_pairs = []
        for x_side in (rx - rib_hw, rx + rib_hw):
            out_l, in_l = [], []
            for k in range(arc_n):
                t = -1.0 + 2.0 * k / (arc_n - 1)
                ang = t * (math.pi * 0.5)
                zz = math.sin(ang) * rib_outer_z
                yy = rib_eave + math.cos(ang) * rib_rise
                out_l.append((x_side, yy, zz))
                in_l.append((x_side, yy - math.cos(ang) * rib_in_thick, zz - math.sin(ang) * rib_in_thick))
            ring = [ribs.add_vertex(*p) for p in out_l] + [ribs.add_vertex(*p) for p in reversed(in_l)]
            r_pairs.append(ring)
        ra, rb = r_pairs
        for k in range(m):
            kn = (k + 1) % m
            sg = 3 if k <= arc_n - 2 else 0
            ribs.add_quad(ra[k], rb[k], rb[kn], ra[kn], "canopy_rib", sg)
        for k in range(arc_n - 1):
            ribs.add_quad(ra[k], ra[k + 1], ra[m - 2 - k], ra[m - 1 - k], "canopy_rib", 0)
            ribs.add_quad(rb[m - 1 - k], rb[m - 2 - k], rb[k + 1], rb[k], "canopy_rib", 0)
    ribs.ensure_outward_volume()

    parts.append(cabin)
    parts.append(canopy)
    parts.append(ribs)

    # 5. Stern Helmsman Platform, Wheel Console & Rudder (x_u in [-0.50, -0.33])
    # Kept strictly centered (|z| <= 0.065) so (-0.38, 0.16, +0.12) stays 100% open for props!
    stern = SolidPart("MotherSternHelm")
    # Aft deck plinth (flat top y=0.140, x in [-0.47, -0.33])
    stern.add_beveled_box(-0.405, 0.128, 0.0, 0.135, 0.024, 0.250, "deck_dark", top_slot="deck_light")
    # Helmsman wooden console pedestal
    stern.add_beveled_box(
        -0.385, 0.180, 0.0, 0.066, 0.088, 0.095, "gunwale_wood",
        top_slot="deck_dark", taper_top_x=0.82, taper_top_z=0.88,
    )
    # Helm brass rim wheel hub & wheel disk (tilted slightly aft for readability)
    stern.add_frustum(
        (-0.398, 0.215, 0.0), (-0.435, 0.232, 0.0),
        0.048, 0.048, 0.048, 0.048,
        sides=8, side_slot="metal_brass", cap_slot="gunwale_wood",
    )
    # Wheel center brass boss
    stern.add_frustum(
        (-0.432, 0.231, 0.0), (-0.452, 0.240, 0.0),
        0.016, 0.016, 0.012, 0.012,
        sides=6, side_slot="metal_brass", cap_slot="metal_brass",
    )
    # Chunky stern rudder post & blade protruding cleanly behind stern transom
    stern.add_beveled_box(-0.478, 0.085, 0.0, 0.044, 0.140, 0.024, "gunwale_wood", top_slot="metal_brass")
    parts.append(stern)

    return parts


# ---------------------------------------------------------------------------
# Normal Calculation & OBJ / MTL Exporter
# ---------------------------------------------------------------------------
def compute_face_corner_normals(part: SolidPart) -> List[Tuple[np.ndarray, np.ndarray, np.ndarray]]:
    """Computes smooth group normals on curved regions and crisp flat normals elsewhere."""
    face_norms: List[np.ndarray] = []
    for f in part.faces:
        p0, p1, p2 = (part.positions[i] for i in f.verts)
        n = np.cross(p1 - p0, p2 - p0)
        ln = np.linalg.norm(n)
        face_norms.append(n / ln if ln > 1e-12 else np.array([0.0, 1.0, 0.0]))

    # Accumulate smooth normals per (vertex_index, smooth_group)
    accum: Dict[Tuple[int, int], np.ndarray] = {}
    for fi, f in enumerate(part.faces):
        if f.smooth_group <= 0:
            continue
        area_weighted = np.cross(
            part.positions[f.verts[1]] - part.positions[f.verts[0]],
            part.positions[f.verts[2]] - part.positions[f.verts[0]],
        )
        for vi in f.verts:
            key = (vi, f.smooth_group)
            if key not in accum:
                accum[key] = area_weighted.copy()
            else:
                accum[key] += area_weighted

    smooth_lookup: Dict[Tuple[int, int], np.ndarray] = {}
    for key, vec in accum.items():
        ln = np.linalg.norm(vec)
        if ln > 1e-12:
            smooth_lookup[key] = vec / ln

    out: List[Tuple[np.ndarray, np.ndarray, np.ndarray]] = []
    for fi, f in enumerate(part.faces):
        fn = face_norms[fi]
        if f.smooth_group <= 0:
            out.append((fn, fn, fn))
        else:
            ns = tuple(smooth_lookup.get((vi, f.smooth_group), fn) for vi in f.verts)
            out.append(ns)  # type: ignore[arg-type]
    return out


def export_obj_and_mtl(
    parts: List[SolidPart],
    obj_path: str,
    mtl_path: str,
    tex_rel_path: str,
    mirror_x_for_unity_obj: bool = False,
) -> dict:
    """
    Writes a clean single-mesh Wavefront OBJ (no 'o' or 'g' groups, single 'usemtl material_0')
    so Unity ModelImporter keeps fileID compatibility with existing Boat.prefab & Mother.prefab.
    """
    os.makedirs(os.path.dirname(obj_path), exist_ok=True)
    mtl_filename = os.path.basename(mtl_path)

    with open(mtl_path, "w", encoding="utf-8", newline="\n") as mf:
        mf.write(
            "# Stylized Float Market material (shared 4x4 palette atlas)\n"
            "newmtl material_0\n"
            "Ka 0.200000 0.200000 0.200000\n"
            "Kd 1.000000 1.000000 1.000000\n"
            "Ks 0.000000 0.000000 0.000000\n"
            "Tr 0.000000\n"
            "illum 2\n"
            "Ns 0.000000\n"
            f"map_Kd {tex_rel_path}\n"
        )

    v_lines: List[str] = []
    vt_lines: List[str] = []
    vn_lines: List[str] = []
    f_lines: List[str] = []

    uv_index: Dict[Tuple[float, float], int] = {}
    all_positions: List[np.ndarray] = []
    total_tris = 0
    nan_count = 0
    part_stats = []

    v_offset = 0
    vn_count = 0

    for part in parts:
        vol = part.ensure_outward_volume()
        b_edges, nm_edges, fl_edges = part.manifold_report()
        corner_norms = compute_face_corner_normals(part)

        part_positions = []
        for p in part.positions:
            x, y, z = float(p[0]), float(p[1]), float(p[2])
            if mirror_x_for_unity_obj:
                x = -x
            if any(math.isnan(c) or math.isinf(c) for c in (x, y, z)):
                nan_count += 1
            v_lines.append(f"v {x:.6f} {y:.6f} {z:.6f}")
            part_positions.append([x, y, z])
            all_positions.append(np.array([x, y, z], dtype=np.float64))

        for fi, f in enumerate(part.faces):
            uv = (round(f.uv[0], 6), round(f.uv[1], 6))
            if uv not in uv_index:
                uv_index[uv] = len(vt_lines) + 1
                vt_lines.append(f"vt {uv[0]:.6f} {uv[1]:.6f}")
            vt_i = uv_index[uv]

            ns = corner_norms[fi]
            idxs = f.verts
            if mirror_x_for_unity_obj:
                # Reverse winding and mirror normal X so OBJ stays right-handed outward CCW
                idxs = (idxs[0], idxs[2], idxs[1])
                ns = (ns[0], ns[2], ns[1])

            tri_refs = []
            for corner_k in range(3):
                n = ns[corner_k]
                nx, ny, nz = float(n[0]), float(n[1]), float(n[2])
                if mirror_x_for_unity_obj:
                    nx = -nx
                vn_count += 1
                vn_lines.append(f"vn {nx:.5f} {ny:.5f} {nz:.5f}")
                vi = v_offset + idxs[corner_k] + 1
                tri_refs.append(f"{vi}/{vt_i}/{vn_count}")
            f_lines.append(f"f {' '.join(tri_refs)}")
            total_tris += 1

        v_offset += len(part.positions)
        part_stats.append((part.name, len(part.faces), vol, b_edges, nm_edges, fl_edges))

    with open(obj_path, "w", encoding="utf-8", newline="\n") as of:
        of.write("# Float Market Procedural Low-Poly Boat Mesh\n")
        of.write(f"mtllib ./{mtl_filename}\n")
        of.write("\n".join(v_lines) + "\n")
        of.write("\n".join(vt_lines) + "\n")
        of.write("\n".join(vn_lines) + "\n")
        of.write("usemtl material_0\n")
        of.write("\n".join(f_lines) + "\n")

    pts = np.array(all_positions)
    return {
        "obj_path": obj_path,
        "obj_bytes": os.path.getsize(obj_path),
        "tris": total_tris,
        "verts": len(all_positions),
        "uvs": len(vt_lines),
        "nan_count": nan_count,
        "min": pts.min(axis=0),
        "max": pts.max(axis=0),
        "size": pts.max(axis=0) - pts.min(axis=0),
        "parts": part_stats,
    }


def main() -> None:
    repo_root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    skins_dir = os.path.join(repo_root, "Assets", "_Game", "Resources", "Textures", "BoatSkins")
    small_dir = os.path.join(repo_root, "Assets", "_Game", "Art", "Models", "Boat_Small")
    mother_dir = os.path.join(repo_root, "Assets", "_Game", "Art", "Models", "Mother_Boat")

    # 1. Generate all 16 512x512 4x4 palette atlas PNGs
    skin_sizes: Dict[str, int] = {}
    for name, pal in PALETTES.items():
        out_png = os.path.join(skins_dir, f"{name}.png")
        generate_atlas_png(pal, out_png)
        skin_sizes[name] = os.path.getsize(out_png)

    # 2. Build & export Boat_Small.obj (+ .mtl)
    small_parts = build_boat_small()
    small_res = export_obj_and_mtl(
        small_parts,
        os.path.join(small_dir, "Boat_Small.obj"),
        os.path.join(small_dir, "Boat_Small.obj.mtl"),
        "../../Resources/Textures/BoatSkins/boat_default_boat1.png",
        mirror_x_for_unity_obj=False,
    )

    # 3. Build & export Mother_Boat.obj (+ .mtl) with Unity OBJ X-mirror compensation
    mother_parts = build_mother_boat()
    mother_res = export_obj_and_mtl(
        mother_parts,
        os.path.join(mother_dir, "Mother_Boat.obj"),
        os.path.join(mother_dir, "Mother_Boat.obj.mtl"),
        "../../Resources/Textures/BoatSkins/boat_default_mother.png",
        mirror_x_for_unity_obj=True,
    )

    # 4. Print comprehensive verification summary
    print("=== MESH GENERATION SUMMARY ===")
    for label, res, limit, old_size in (
        ("Boat_Small", small_res, 600, "0.374 x 0.431 x 1.000 (10,000 tris, 1,356,335 B)"),
        ("Mother_Boat", mother_res, 1500, "1.001 x 0.383 x 0.362 (10,000 tris, 1,360,878 B)"),
    ):
        mn, mx, sz = res["min"], res["max"], res["size"]
        status = "OK" if res["tris"] <= limit and res["nan_count"] == 0 else "FAIL"
        print(f"\n[{status}] {label}:")
        print(f"  Tris: {res['tris']} / {limit} | Verts: {res['verts']} | UVs: {res['uvs']} | Bytes: {res['obj_bytes']:,} B")
        print(f"  Bounds X:[{mn[0]:+.4f}, {mx[0]:+.4f}] Y:[{mn[1]:+.4f}, {mx[1]:+.4f}] Z:[{mn[2]:+.4f}, {mx[2]:+.4f}]")
        print(f"  Size:   {sz[0]:.4f} x {sz[1]:.4f} x {sz[2]:.4f}")
        print(f"  Old:    {old_size}")
        for pname, ptris, pvol, b_ed, nm_ed, fl_ed in res["parts"]:
            print(
                f"    - {pname:18s}: {ptris:4d} tris | vol={pvol:.6f} | open={b_ed} nonman={nm_ed} flipped={fl_ed}"
            )

    print(f"\n=== GENERATED {len(skin_sizes)} SKIN TEXTURES (512x512 PNG) ===")
    total_skin_b = sum(skin_sizes.values())
    for k in sorted(skin_sizes):
        print(f"  {k:24s}: {skin_sizes[k]:6,d} B")
    print(f"  Total BoatSkins size: {total_skin_b:,d} B (~{total_skin_b/1024:.1f} KB)")


if __name__ == "__main__":
    main()
