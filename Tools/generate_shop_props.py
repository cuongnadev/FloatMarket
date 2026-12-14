"""
Generates rich stylized low-poly Wavefront .obj meshes (with UV atlas coordinates,
flat cel normals, and exact Unity group names preserved) PLUS a 512x512 cel-shaded
texture atlas (Assets/_Game/Art/Textures/Tex_ShopProps.png) and updates materials:
  - Pole_Lotus.obj       (bamboo stalk, veined emerald leaf pad, multi-layer ombre pink lotus + gold pod)
  - Pole_Lantern.obj     (carved wood pole, hooked arm, ribbed crimson Koi/Hoi An lantern, gold caps & tassel)
  - Pole_Apricot.obj     (forked plum branch, leaf buds, lush clustered 5-petal golden Tet blossoms & red centers)
  - Prop_DragonProw.obj  (gilded sculpted dragon head, lower jaw, horns, flowing crimson mane, dragon pearl)
"""

import math
import os
from PIL import Image, ImageDraw

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MODELS_ROOT = os.path.join(REPO, "Assets", "_Game", "Art", "Models")
TEXTURES_DIR = os.path.join(REPO, "Assets", "_Game", "Art", "Textures")
MATS_DIR = os.path.join(REPO, "Assets", "_Game", "Art", "Materials")

TEX_GUID = "a14b82e49f014c89b31f7c2d9a01004b"
TEX_FOLDER_GUID = "a14b82e49f014c89b31f7c2d9a01004a"

FOLDER_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

TEX_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 1024
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 0
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 0
  spriteTessellationDetail: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 3
    buildTarget: Standalone
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 3
    buildTarget: WebGL
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 3
    buildTarget: Android
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

MAT_TEMPLATE = """%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {mat_name}
  m_Shader: {{fileID: 4800000, guid: 7258fb9c01518f841a3a78994eb82d4e, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords:
  - _USETEXTURE_ON
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 0
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap: {{}}
  disabledShaderPasses: []
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _MainTex:
        m_Texture: {{fileID: 2800000, guid: {tex_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Ints: []
    m_Floats:
    - _CastShadowSoftness: 0.46
    - _CastShadowStrength: 0.78
    - _OutlineWidth: 0.011
    - _ShadowSmoothness: 0.02
    - _ShadowThreshold: 0.45
    - _UseTexture: 1
    m_Colors:
    - _BaseColor: {{r: 1, g: 1, b: 1, a: 1}}
    - _OutlineColor: {{r: 0.176, g: 0.129, b: 0.094, a: 1}}
    - _ShadowTint: {{r: 0.70, g: 0.60, b: 0.55, a: 1}}
  m_BuildTextureStacks: []
"""

# 4x4 atlas tiles (col, row where row 0 is top of image)
TILE_STALK = (0, 0)
TILE_LEAF = (1, 0)
TILE_PETAL = (2, 0)
TILE_LOTUS_CORE = (3, 0)

TILE_WOOD = (0, 1)
TILE_LANTERN = (1, 1)
TILE_GOLD = (2, 1)
TILE_TASSEL = (3, 1)

TILE_APRICOT = (0, 2)
TILE_STAMEN_RED = (1, 2)
TILE_LEAF_BUD = (2, 2)
TILE_DRAGON_CREST = (3, 2)

TILE_DRAGON_GOLD = (0, 3)
TILE_DRAGON_EYE = (1, 3)
TILE_PEARL = (2, 3)
TILE_IVORY_TEETH = (3, 3)


def lerp_rgb(c0, c1, t):
    t = max(0.0, min(1.0, t))
    return (
        int(c0[0] + (c1[0] - c0[0]) * t),
        int(c0[1] + (c1[1] - c0[1]) * t),
        int(c0[2] + (c1[2] - c0[2]) * t),
    )


def generate_prop_atlas(out_path):
    """Generates a 512x512 4x4 cel-shaded texture atlas with generous edge padding per tile."""
    size = 512
    tile_px = size // 4
    im = Image.new("RGB", (size, size), (255, 255, 255))
    px = im.load()

    def fill_tile(col, row, fn):
        x0, y0 = col * tile_px, row * tile_px
        for dy in range(tile_px):
            v_norm = 1.0 - (dy / (tile_px - 1))  # 0 bottom of tile, 1 top of tile
            for dx in range(tile_px):
                u_norm = dx / (tile_px - 1)
                px[x0 + dx, y0 + dy] = fn(u_norm, v_norm)

    # Row 0: Bamboo & Lotus
    fill_tile(*TILE_STALK, lambda u, v: (54, 118, 52) if abs(v - 0.5) < 0.08 else lerp_rgb((66, 138, 58), (112, 184, 82), u * 0.5 + 0.35))
    fill_tile(*TILE_LEAF, lambda u, v: lerp_rgb((48, 132, 46), (114, 198, 86), 0.75 - abs(u - 0.5) * 0.7))
    fill_tile(*TILE_PETAL, lambda u, v: lerp_rgb((218, 72, 130), (255, 214, 232), min(1.0, v * 0.92 + 0.08)))
    fill_tile(*TILE_LOTUS_CORE, lambda u, v: lerp_rgb((228, 158, 24), (255, 228, 84), v * 0.65 + 0.2))

    # Row 1: Wood & Lantern & Gold
    fill_tile(*TILE_WOOD, lambda u, v: lerp_rgb((92, 54, 28), (132, 82, 44), 0.5 + 0.45 * math.sin(u * math.pi * 6.0)))
    fill_tile(*TILE_LANTERN, lambda u, v: (246, 196, 62) if (u % 0.25) < 0.055 else lerp_rgb((196, 30, 22), (255, 116, 56), max(0.0, 1.0 - abs(v - 0.5) * 1.9)))
    fill_tile(*TILE_GOLD, lambda u, v: lerp_rgb((216, 144, 22), (255, 220, 86), min(1.0, v * 0.75 + 0.22)))
    fill_tile(*TILE_TASSEL, lambda u, v: lerp_rgb((218, 72, 26), (255, 196, 52), v * 0.75))

    # Row 2: Tet Apricot & Dragon Crest
    fill_tile(*TILE_APRICOT, lambda u, v: lerp_rgb((252, 166, 20), (255, 236, 98), min(1.0, v * 0.9 + 0.1)))
    fill_tile(*TILE_STAMEN_RED, lambda u, v: lerp_rgb((198, 36, 26), (255, 150, 42), v * 0.55))
    fill_tile(*TILE_LEAF_BUD, lambda u, v: lerp_rgb((68, 152, 54), (132, 214, 86), v))
    fill_tile(*TILE_DRAGON_CREST, lambda u, v: lerp_rgb((168, 22, 18), (242, 72, 38), v * 0.8 + 0.1))

    # Row 3: Dragon Scale, Eye, Pearl, Ivory Teeth
    fill_tile(*TILE_DRAGON_GOLD, lambda u, v: lerp_rgb((212, 132, 18), (255, 212, 68), 0.45 + 0.5 * v))
    fill_tile(*TILE_DRAGON_EYE, lambda u, v: (34, 24, 18) if ((u - 0.5) ** 2 + (v - 0.5) ** 2) < 0.08 else (255, 252, 240))
    fill_tile(*TILE_PEARL, lambda u, v: lerp_rgb((186, 232, 218), (255, 250, 224), v * 0.75 + 0.2))
    fill_tile(*TILE_IVORY_TEETH, lambda u, v: (252, 244, 218))

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    im.save(out_path, format="PNG")
    with open(out_path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(TEX_META_TEMPLATE.format(guid=TEX_GUID))
    print(f"Saved Tex_ShopProps.png ({size}x{size}, guid={TEX_GUID})")


def tile_uv(tile, lu=0.5, lv=0.5):
    """Maps local [0..1]x[0..1] within an interior margin inside the 4x4 atlas tile."""
    col, row = tile
    margin = 0.14
    u = (col + margin + lu * (1.0 - 2 * margin)) / 4.0
    v_top = (row + margin + (1.0 - lv) * (1.0 - 2 * margin)) / 4.0
    return (u, 1.0 - v_top)


class ObjBuilder:
    def __init__(self, name: str):
        self.name = name
        self.verts = []
        self.uvs = []
        self.tris = []  # (vi0, vi1, vi2, ti0, ti1, ti2, group_name)

    def _add_v(self, x, y, z):
        self.verts.append((x, y, z))
        return len(self.verts)

    def _add_vt(self, u, v):
        self.uvs.append((u, v))
        return len(self.uvs)

    def add_tri_uv(self, p0, p1, p2, uv0, uv1, uv2, group="default"):
        i0 = self._add_v(*p0)
        i1 = self._add_v(*p1)
        i2 = self._add_v(*p2)
        t0 = self._add_vt(*uv0)
        t1 = self._add_vt(*uv1)
        t2 = self._add_vt(*uv2)
        self.tris.append((i0, i1, i2, t0, t1, t2, group))

    def add_quad_uv(self, p0, p1, p2, p3, uv0, uv1, uv2, uv3, group="default"):
        i0 = self._add_v(*p0)
        i1 = self._add_v(*p1)
        i2 = self._add_v(*p2)
        i3 = self._add_v(*p3)
        t0 = self._add_vt(*uv0)
        t1 = self._add_vt(*uv1)
        t2 = self._add_vt(*uv2)
        t3 = self._add_vt(*uv3)
        self.tris.append((i0, i1, i2, t0, t1, t2, group))
        self.tris.append((i0, i2, i3, t0, t2, t3, group))

    def add_frustum(self, p_bot, r_bot, p_top, r_top, sides=8, group="default", tile=TILE_STALK, cap_ends=True):
        bx, by, bz = p_bot
        tx, ty, tz = p_top
        ring_b, ring_t = [], []
        for s in range(sides):
            ang = 2.0 * math.pi * s / sides
            ca, sa = math.cos(ang), math.sin(ang)
            ring_b.append((bx + ca * r_bot, by, bz + sa * r_bot))
            ring_t.append((tx + ca * r_top, ty, tz + sa * r_top))

        for s in range(sides):
            sn = (s + 1) % sides
            u0 = s / sides
            u1 = (s + 1) / sides
            self.add_quad_uv(
                ring_b[s], ring_t[s], ring_t[sn], ring_b[sn],
                tile_uv(tile, u0, 0.0), tile_uv(tile, u0, 1.0),
                tile_uv(tile, u1, 1.0), tile_uv(tile, u1, 0.0),
                group,
            )

        uc = tile_uv(tile, 0.5, 0.9)
        ub = tile_uv(tile, 0.5, 0.1)
        if cap_ends and r_top > 1e-5:
            for s in range(1, sides - 1):
                self.add_tri_uv(ring_t[0], ring_t[s + 1], ring_t[s], uc, uc, uc, group)
        if cap_ends and r_bot > 1e-5:
            for s in range(1, sides - 1):
                self.add_tri_uv(ring_b[0], ring_b[s], ring_b[s + 1], ub, ub, ub, group)

    def add_oriented_rod(self, a, b, r_a, r_b=None, sides=6, group="default", tile=TILE_WOOD):
        if r_b is None:
            r_b = r_a
        ax, ay, az = a
        bx, by, bz = b
        dx, dy, dz = bx - ax, by - ay, bz - az
        length = math.sqrt(dx * dx + dy * dy + dz * dz)
        if length < 1e-5:
            return
        fx, fy, fz = dx / length, dy / length, dz / length
        ux, uy, uz = (0.0, 1.0, 0.0) if abs(fy) < 0.9 else (1.0, 0.0, 0.0)
        rx = fy * uz - fz * uy
        ry = fz * ux - fx * uz
        rz = fx * uy - fy * ux
        rl = math.sqrt(rx * rx + ry * ry + rz * rz)
        rx, ry, rz = rx / rl, ry / rl, rz / rl
        vx = ry * fz - rz * fy
        vy = rz * fx - rx * fz
        vz = rx * fy - ry * fx

        ring_a, ring_b = [], []
        for s in range(sides):
            ang = 2.0 * math.pi * s / sides
            ca, sa = math.cos(ang), math.sin(ang)
            nx = rx * ca + vx * sa
            ny = ry * ca + vy * sa
            nz = rz * ca + vz * sa
            ring_a.append((ax + nx * r_a, ay + ny * r_a, az + nz * r_a))
            ring_b.append((bx + nx * r_b, by + ny * r_b, bz + nz * r_b))

        for s in range(sides):
            sn = (s + 1) % sides
            u0, u1 = s / sides, (s + 1) / sides
            self.add_quad_uv(
                ring_a[s], ring_b[s], ring_b[sn], ring_a[sn],
                tile_uv(tile, u0, 0.0), tile_uv(tile, u0, 1.0),
                tile_uv(tile, u1, 1.0), tile_uv(tile, u1, 0.0),
                group,
            )
        uc0 = tile_uv(tile, 0.5, 0.1)
        uc1 = tile_uv(tile, 0.5, 0.9)
        for s in range(1, sides - 1):
            self.add_tri_uv(ring_b[0], ring_b[s + 1], ring_b[s], uc1, uc1, uc1, group)
            self.add_tri_uv(ring_a[0], ring_a[s], ring_a[s + 1], uc0, uc0, uc0, group)

    def add_sphere_oct(self, center, rx, ry, rz, sides=10, group="default", tile=TILE_PETAL):
        cx, cy, cz = center
        top = (cx, cy + ry, cz)
        bot = (cx, cy - ry, cz)
        lat_specs = [(-0.72, 0.66, 0.15), (-0.36, 0.93, 0.35), (0.0, 1.0, 0.52), (0.38, 0.90, 0.72), (0.74, 0.62, 0.90)]
        mid_rings = []
        for y_fac, r_fac, lv in lat_specs:
            ring = []
            for s in range(sides):
                ang = 2.0 * math.pi * s / sides
                ring.append((cx + math.cos(ang) * rx * r_fac, cy + ry * y_fac, cz + math.sin(ang) * rz * r_fac))
            mid_rings.append((ring, lv))

        for r_idx in range(len(mid_rings) - 1):
            ra, lva = mid_rings[r_idx]
            rb, lvb = mid_rings[r_idx + 1]
            for s in range(sides):
                sn = (s + 1) % sides
                u0, u1 = s / sides, (s + 1) / sides
                self.add_quad_uv(
                    ra[s], rb[s], rb[sn], ra[sn],
                    tile_uv(tile, u0, lva), tile_uv(tile, u0, lvb),
                    tile_uv(tile, u1, lvb), tile_uv(tile, u1, lva),
                    group,
                )

        r_bot, lv_bot = mid_rings[0]
        r_top, lv_top = mid_rings[-1]
        for s in range(sides):
            sn = (s + 1) % sides
            u0, u1 = s / sides, (s + 1) / sides
            self.add_tri_uv(
                r_top[s], top, r_top[sn],
                tile_uv(tile, u0, lv_top), tile_uv(tile, 0.5, 1.0), tile_uv(tile, u1, lv_top),
                group,
            )
            self.add_tri_uv(
                bot, r_bot[s], r_bot[sn],
                tile_uv(tile, 0.5, 0.0), tile_uv(tile, u0, lv_bot), tile_uv(tile, u1, lv_bot),
                group,
            )

    def export(self, obj_path: str):
        os.makedirs(os.path.dirname(obj_path), exist_ok=True)
        lines = [
            "# Generated by Tools/generate_shop_props.py",
            f"o {self.name}",
        ]
        for x, y, z in self.verts:
            lines.append(f"v {x:.5f} {y:.5f} {z:.5f}")
        for u, v in self.uvs:
            lines.append(f"vt {u:.5f} {v:.5f}")

        for i0, i1, i2, *_ in self.tris:
            p0, p1, p2 = self.verts[i0 - 1], self.verts[i1 - 1], self.verts[i2 - 1]
            ux, uy, uz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
            vx, vy, vz = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
            nx = uy * vz - uz * vy
            ny = uz * vx - ux * vz
            nz = ux * vy - uy * vx
            nl = math.sqrt(nx * nx + ny * ny + nz * nz)
            if nl < 1e-6:
                nx, ny, nz = 0.0, 1.0, 0.0
            else:
                nx, ny, nz = nx / nl, ny / nl, nz / nl
            lines.append(f"vn {nx:.5f} {ny:.5f} {nz:.5f}")

        current_group = None
        for idx, (i0, i1, i2, t0, t1, t2, grp) in enumerate(self.tris, start=1):
            if grp != current_group:
                lines.append(f"g {grp}")
                current_group = grp
            lines.append(f"f {i0}/{t0}/{idx} {i1}/{t1}/{idx} {i2}/{t2}/{idx}")

        with open(obj_path, "w", encoding="utf-8", newline="\n") as f:
            f.write("\n".join(lines) + "\n")
        return len(self.verts), len(self.tris)


def build_pole_lotus():
    b = ObjBuilder("Pole_Lotus")
    # Green bamboo stalk with visible bamboo node rings
    b.add_frustum((0, 0.0, 0), 0.042, (0, 0.72, 0), 0.032, sides=8, group="stalk", tile=TILE_STALK)
    for y_node, r_node in [(0.22, 0.050), (0.48, 0.046)]:
        b.add_frustum((0, y_node, 0), r_node, (0, y_node + 0.035, 0), r_node * 0.96, sides=8, group="stalk", tile=TILE_STALK)

    # Broad emerald lily-pad collar underneath flower
    b.add_frustum((0, 0.66, 0), 0.05, (0, 0.72, 0), 0.245, sides=12, group="leaf", tile=TILE_LEAF)

    # Outer ring of 8 cupped pink ombre lotus petals
    for k in range(8):
        ang = 2.0 * math.pi * k / 8.0
        ca, sa = math.cos(ang), math.sin(ang)
        tip = (ca * 0.25, 0.87, sa * 0.25)
        bl = (math.cos(ang - 0.34) * 0.075, 0.73, math.sin(ang - 0.34) * 0.075)
        br = (math.cos(ang + 0.34) * 0.075, 0.73, math.sin(ang + 0.34) * 0.075)
        mid = (ca * 0.16, 0.78, sa * 0.16)
        uv_base = tile_uv(TILE_PETAL, 0.5, 0.05)
        uv_mid = tile_uv(TILE_PETAL, 0.5, 0.55)
        uv_tip = tile_uv(TILE_PETAL, 0.5, 0.98)
        b.add_tri_uv(bl, tip, mid, uv_base, uv_tip, uv_mid, group="petals")
        b.add_tri_uv(mid, tip, br, uv_mid, uv_tip, uv_base, group="petals")
        b.add_tri_uv(br, tip, bl, uv_base, uv_tip, uv_base, group="petals")

    # Inner upright ring of 6 brighter lotus petals
    for k in range(6):
        ang = 2.0 * math.pi * k / 6.0 + 0.26
        ca, sa = math.cos(ang), math.sin(ang)
        tip = (ca * 0.14, 0.96, sa * 0.14)
        bl = (math.cos(ang - 0.38) * 0.055, 0.76, math.sin(ang - 0.38) * 0.055)
        br = (math.cos(ang + 0.38) * 0.055, 0.76, math.sin(ang + 0.38) * 0.055)
        mid = (ca * 0.10, 0.85, sa * 0.10)
        uv_b = tile_uv(TILE_PETAL, 0.3, 0.22)
        uv_m = tile_uv(TILE_PETAL, 0.5, 0.72)
        uv_t = tile_uv(TILE_PETAL, 0.7, 1.0)
        b.add_tri_uv(bl, tip, mid, uv_b, uv_t, uv_m, group="petals")
        b.add_tri_uv(mid, tip, br, uv_m, uv_t, uv_b, group="petals")
        b.add_tri_uv(br, tip, bl, uv_b, uv_t, uv_b, group="petals")

    # Golden seedpod heart inside the lotus bloom
    b.add_frustum((0, 0.78, 0), 0.045, (0, 0.89, 0), 0.088, sides=8, group="petals", tile=TILE_LOTUS_CORE)
    return b


def build_pole_lantern():
    b = ObjBuilder("Pole_Lantern")
    # Carved hardwood pole + forward curved crane arm
    b.add_frustum((0, 0.0, 0), 0.042, (0, 0.98, 0), 0.030, sides=8, group="pole", tile=TILE_WOOD)
    b.add_oriented_rod((0, 0.92, 0), (0.21, 0.96, 0), 0.028, 0.020, sides=6, group="pole", tile=TILE_WOOD)
    b.add_oriented_rod((0, 0.78, 0), (0.12, 0.94, 0), 0.018, 0.016, sides=6, group="pole", tile=TILE_WOOD)

    # Gold hanging cord, top/bottom imperial gold collars & silky tassel
    b.add_oriented_rod((0.20, 0.96, 0), (0.20, 0.81, 0), 0.014, 0.014, sides=6, group="gold", tile=TILE_GOLD)
    b.add_frustum((0.20, 0.78, 0), 0.086, (0.20, 0.825, 0), 0.056, sides=10, group="gold", tile=TILE_GOLD)
    b.add_frustum((0.20, 0.50, 0), 0.056, (0.20, 0.545, 0), 0.086, sides=10, group="gold", tile=TILE_GOLD)
    b.add_frustum((0.20, 0.36, 0), 0.020, (0.20, 0.50, 0), 0.044, sides=8, group="gold", tile=TILE_TASSEL)

    # Plump glowing crimson silk Hoi An lantern body
    b.add_sphere_oct((0.20, 0.66, 0), 0.168, 0.148, 0.168, sides=12, group="lantern", tile=TILE_LANTERN)
    return b


def build_pole_apricot():
    b = ObjBuilder("Pole_Apricot")
    # Organic gnarled dark wood pole + 3 sculptural branches
    b.add_frustum((0, 0.0, 0), 0.044, (0, 0.70, 0), 0.028, sides=8, group="wood", tile=TILE_WOOD)
    b.add_oriented_rod((0, 0.54, 0), (0.17, 0.86, 0.06), 0.026, 0.014, sides=6, group="wood", tile=TILE_WOOD)
    b.add_oriented_rod((0, 0.62, 0), (-0.14, 0.94, -0.06), 0.024, 0.013, sides=6, group="wood", tile=TILE_WOOD)
    b.add_oriented_rod((0.06, 0.72, 0.02), (0.04, 1.00, -0.04), 0.018, 0.010, sides=6, group="wood", tile=TILE_WOOD)

    blossoms = [
        ((0.00, 0.76, 0.00), 0.112),
        ((0.17, 0.87, 0.06), 0.120),
        ((-0.14, 0.94, -0.06), 0.112),
        ((0.05, 1.01, -0.04), 0.095),
        ((0.12, 0.64, -0.08), 0.088),
        ((-0.09, 0.70, 0.09), 0.086),
    ]
    for center, rad in blossoms:
        cx, cy, cz = center
        for p in range(5):
            ang = 2.0 * math.pi * p / 5.0
            b.add_sphere_oct(
                (cx + math.cos(ang) * rad * 0.58, cy + 0.016, cz + math.sin(ang) * rad * 0.58),
                rad * 0.46, rad * 0.28, rad * 0.46, sides=8, group="blossom", tile=TILE_APRICOT,
            )
        b.add_sphere_oct((cx, cy + 0.032, cz), rad * 0.30, rad * 0.26, rad * 0.30, sides=8, group="center", tile=TILE_STAMEN_RED)

    # Fresh green spring leaf buds tucked on the branches
    b.add_oriented_rod((0.08, 0.74, 0.03), (0.20, 0.80, -0.03), 0.022, 0.006, sides=5, group="center", tile=TILE_LEAF_BUD)
    b.add_oriented_rod((-0.06, 0.80, -0.02), (-0.18, 0.86, 0.04), 0.022, 0.006, sides=5, group="center", tile=TILE_LEAF_BUD)
    return b


def build_prop_dragon_prow():
    b = ObjBuilder("Prop_DragonProw")
    # Swept sculpted imperial gold dragon neck (+X forward)
    b.add_oriented_rod((-0.05, 0.0, 0.0), (0.11, 0.16, 0.0), 0.082, 0.072, sides=8, group="gold", tile=TILE_DRAGON_GOLD)
    b.add_oriented_rod((0.10, 0.15, 0.0), (0.20, 0.30, 0.0), 0.066, 0.056, sides=8, group="gold", tile=TILE_DRAGON_GOLD)
    # Upper snout, brow & lower open jaw
    b.add_sphere_oct((0.23, 0.32, 0.0), 0.110, 0.072, 0.078, sides=10, group="gold", tile=TILE_DRAGON_GOLD)
    b.add_frustum((0.24, 0.27, 0.0), 0.072, (0.35, 0.31, 0.0), 0.046, sides=6, group="gold", tile=TILE_GOLD)
    b.add_frustum((0.22, 0.20, 0.0), 0.052, (0.31, 0.23, 0.0), 0.028, sides=6, group="gold", tile=TILE_GOLD)
    # Expressive dragon eyes (white + ink pupil via TILE_DRAGON_EYE)
    for sz in (-0.072, 0.072):
        b.add_sphere_oct((0.23, 0.36, sz), 0.028, 0.028, 0.018, sides=8, group="gold", tile=TILE_DRAGON_EYE)

    # Twin ruby-crimson dragon horns & flowing flame mane
    b.add_oriented_rod((0.19, 0.37, 0.050), (0.06, 0.52, 0.105), 0.022, 0.006, sides=6, group="crest", tile=TILE_DRAGON_CREST)
    b.add_oriented_rod((0.19, 0.37, -0.050), (0.06, 0.52, -0.105), 0.022, 0.006, sides=6, group="crest", tile=TILE_DRAGON_CREST)
    b.add_oriented_rod((0.15, 0.29, 0.0), (0.01, 0.42, 0.0), 0.032, 0.010, sides=6, group="crest", tile=TILE_DRAGON_CREST)
    b.add_oriented_rod((0.08, 0.20, 0.0), (-0.04, 0.30, 0.0), 0.028, 0.008, sides=6, group="crest", tile=TILE_DRAGON_CREST)

    # Luminous dragon pearl floating ahead of snout
    b.add_sphere_oct((0.40, 0.35, 0.0), 0.044, 0.044, 0.044, sides=10, group="pearl", tile=TILE_PEARL)
    return b


def write_materials():
    os.makedirs(MATS_DIR, exist_ok=True)
    for mat_name in ("Mat_Pole_Lotus", "Mat_Pole_Lantern", "Mat_Pole_Apricot", "Mat_Prop_DragonProw"):
        path = os.path.join(MATS_DIR, f"{mat_name}.mat")
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write(MAT_TEMPLATE.format(mat_name=mat_name, tex_guid=TEX_GUID))
        print(f"Updated textured material {mat_name}.mat -> Tex_ShopProps")


def main():
    os.makedirs(TEXTURES_DIR, exist_ok=True)
    with open(TEXTURES_DIR + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(FOLDER_META_TEMPLATE.format(guid=TEX_FOLDER_GUID))

    generate_prop_atlas(os.path.join(TEXTURES_DIR, "Tex_ShopProps.png"))

    specs = [
        ("Pole_Lotus", build_pole_lotus),
        ("Pole_Lantern", build_pole_lantern),
        ("Pole_Apricot", build_pole_apricot),
        ("Prop_DragonProw", build_prop_dragon_prow),
    ]
    for name, fn in specs:
        obj_path = os.path.join(MODELS_ROOT, name, name + ".obj")
        builder = fn()
        v_count, t_count = builder.export(obj_path)
        print(f"Updated {name}.obj ({v_count} verts, {t_count} tris, multi-tile UVs)")

    write_materials()


if __name__ == "__main__":
    main()
