"""
Generates crisp, high-resolution (4x supersampled -> Lanczos downsampled) UI sprites
and matching Unity Sprite TextureImporter .meta files in Float Market's cohesive
#2D2118 dark-ink cartoon style:
  - Sliced HUD/Popup icons: icon_coin, icon_close, icon_check, icon_freeze, btn_circle_red
  - All 18 distinct Shop catalog item icons + Week 2+ Sunday treasure chest icon
"""

import math
import os
from PIL import Image, ImageDraw, ImageFilter

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SLICED_DIR = os.path.join(REPO, "Assets", "_Game", "Art", "Sprites", "UI", "Sliced")
SHOP_DIR = os.path.join(REPO, "Assets", "_Game", "Art", "Sprites", "UI", "Shop")

INK = (45, 33, 24, 255)        # #2D2118
INK_SOFT = (66, 48, 35, 255)
CREAM = (255, 249, 232, 255)
WHITE = (255, 255, 255, 255)

S = 4  # 4x supersampling (256 -> 1024px canvas)
W = 256 * S
H = 256 * S
CX = W // 2
CY = H // 2


SPRITE_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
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
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 0
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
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
    maxTextureSize: 2048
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
    maxTextureSize: 2048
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
    maxTextureSize: 2048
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
    maxTextureSize: 2048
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
    spriteID: {sprite_id}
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

FOLDER_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def new_canvas(size_px=256):
    im = Image.new("RGBA", (size_px * S, size_px * S), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)


def finish(im, size_px=256):
    return im.resize((size_px, size_px), Image.Resampling.LANCZOS)


def draw_star_poly(d, cx, cy, r_outer, r_inner, points=4, rot_deg=-90, fill=WHITE, outline=None, width=0):
    pts = []
    for i in range(points * 2):
        ang = math.radians(rot_deg + i * (180.0 / points))
        r = r_outer if i % 2 == 0 else r_inner
        pts.append((cx + math.cos(ang) * r, cy + math.sin(ang) * r))
    d.polygon(pts, fill=fill)
    if outline and width > 0:
        d.line(pts + [pts[0]], fill=outline, width=width, joint="curve")


def stroke_capsule(d, p0, p1, width, color):
    d.line([p0, p1], fill=color, width=width)
    r = width // 2
    for x, y in (p0, p1):
        d.ellipse([x - r, y - r, x + r, y + r], fill=color)


def apply_ink_outline(im, radius_px=22, ink_color=INK):
    """Creates a clean uniform bold #2D2118 silhouette behind any icon layer."""
    alpha = im.split()[3]
    dilated = alpha.filter(ImageFilter.MaxFilter(radius_px * 2 + 1))
    outline_layer = Image.new("RGBA", im.size, ink_color)
    outline_layer.putalpha(dilated)
    outline_layer.alpha_composite(im)
    return outline_layer


# ==================== SLICED / HUD ICONS ====================

def make_icon_coin():
    im, d = new_canvas()
    # Slight 3D coin thickness at bottom
    r = 376
    d.ellipse([CX - r, CY - r + 42, CX + r, CY + r + 42], fill=(196, 114, 16, 255), outline=INK, width=44)
    # Main front coin face
    d.ellipse([CX - r, CY - r - 14, CX + r, CY + r - 14], fill=(255, 204, 42, 255), outline=INK, width=44)
    # Inner stepped rim
    r2 = 286
    d.ellipse([CX - r2, CY - r2 - 14, CX + r2, CY + r2 - 14], fill=(240, 158, 22, 255), outline=(176, 102, 12, 255), width=16)
    r3 = 250
    d.ellipse([CX - r3, CY - r3 - 14, CX + r3, CY + r3 - 14], fill=(255, 214, 62, 255))
    # Specular arc highlight top-left
    d.arc([CX - 332, CY - 346, CX + 332, CY + 318], start=205, end=295, fill=(255, 248, 178, 255), width=32)
    # Stamped lotus-star emblem in center (coin rim motif)
    draw_star_poly(d, CX, CY - 14, 168, 72, points=4, rot_deg=-90, fill=(255, 244, 168, 255), outline=(188, 112, 16, 255), width=14)
    d.ellipse([CX - 54, CY - 68, CX + 54, CY + 40], fill=(255, 218, 80, 255), outline=(188, 112, 16, 255), width=12)
    return finish(im)


def make_icon_close():
    im, d = new_canvas()
    # Draw white rounded X first, then wrap uniform #2D2118 outline
    fg, fd = new_canvas()
    m = 250
    p1 = (CX - m, CY - m)
    p2 = (CX + m, CY + m)
    p3 = (CX - m, CY + m)
    p4 = (CX + m, CY - m)
    stroke_capsule(fd, p1, p2, 138, (255, 248, 236, 255))
    stroke_capsule(fd, p3, p4, 138, (255, 248, 236, 255))
    # Subtle inner highlight lines
    stroke_capsule(fd, (CX - m, CY - m - 10), (CX + m, CY + m - 10), 60, WHITE)
    out = apply_ink_outline(fg, radius_px=28, ink_color=INK)
    return finish(out)


def make_icon_check():
    im, d = new_canvas()
    fg, fd = new_canvas()
    p0 = (220, 535)
    p1 = (430, 745)
    p2 = (805, 310)
    stroke_capsule(fd, p0, p1, 148, (46, 186, 94, 255))
    stroke_capsule(fd, p1, p2, 148, (46, 186, 94, 255))
    # Highlight stripe
    stroke_capsule(fd, (p0[0] + 10, p0[1] - 24), (p1[0], p1[1] - 24), 52, (134, 234, 152, 255))
    stroke_capsule(fd, (p1[0], p1[1] - 24), (p2[0] - 12, p2[1] - 18), 52, (134, 234, 152, 255))
    out = apply_ink_outline(fg, radius_px=26, ink_color=INK)
    return finish(out)


def make_icon_freeze():
    im, d = new_canvas()
    # Gold collar ring at top
    d.ellipse([CX - 90, 92, CX + 90, 232], outline=INK, width=48)
    d.ellipse([CX - 86, 96, CX + 86, 228], outline=(245, 188, 56, 255), width=26)

    # Heraldic protective shield body (icy azure with golden rim)
    shield = [
        (CX, 165),
        (CX + 300, 260),
        (CX + 265, 590),
        (CX, 905),
        (CX - 265, 590),
        (CX - 300, 260),
    ]
    d.polygon(shield, fill=(245, 188, 56, 255))
    d.line(shield + [shield[0]], fill=INK, width=44, joint="curve")

    inner = [
        (CX, 215),
        (CX + 245, 295),
        (CX + 215, 570),
        (CX, 845),
        (CX - 215, 570),
        (CX - 245, 295),
    ]
    d.polygon(inner, fill=(66, 178, 245, 255), outline=(35, 118, 188, 255), width=14)
    # Left facet gloss
    d.polygon([inner[0], inner[5], inner[4], inner[3]], fill=(104, 206, 255, 255))

    # Crisp 6-point ice crystal / frost emblem in center
    ccy = 515
    for k in range(3):
        ang = math.radians(k * 60 + 30)
        dx, dy = math.cos(ang) * 165, math.sin(ang) * 165
        stroke_capsule(d, (CX - dx, ccy - dy), (CX + dx, ccy + dy), 36, WHITE)
    draw_star_poly(d, CX, ccy, 96, 44, points=6, rot_deg=0, fill=(224, 250, 255, 255))
    d.ellipse([CX - 32, ccy - 32, CX + 32, ccy + 32], fill=(42, 148, 226, 255))
    return finish(im)


def make_btn_circle_red():
    size = 128
    im, d = new_canvas(size)
    pad = 14 * S
    w = size * S
    # Dark ink border disc
    d.ellipse([pad - 12, pad - 12, w - pad + 12, w - pad + 12], fill=INK)
    # Bottom darker red bevel
    d.ellipse([pad + 18, pad + 30, w - pad - 18, w - pad - 6], fill=(166, 38, 26, 255))
    # Main vibrant red body
    d.ellipse([pad + 18, pad + 16, w - pad - 18, w - pad - 24], fill=(228, 64, 44, 255))
    # Inner lighter top dome
    d.ellipse([pad + 36, pad + 24, w - pad - 36, w - pad - 52], fill=(242, 88, 64, 255))
    # Specular shine pill top-left
    d.pieslice([pad + 68, pad + 56, pad + 190, pad + 148], 180, 320, fill=(255, 182, 168, 220))
    return finish(im, size)


def _bezier_pts(p0, p1, p2, p3, steps=24):
    pts = []
    for i in range(steps + 1):
        t = i / steps
        mt = 1.0 - t
        x = mt**3 * p0[0] + 3 * mt**2 * t * p1[0] + 3 * mt * t**2 * p2[0] + t**3 * p3[0]
        y = mt**3 * p0[1] + 3 * mt**2 * t * p1[1] + 3 * mt * t**2 * p2[1] + t**3 * p3[1]
        pts.append((x, y))
    return pts


def make_icon_streak():
    im, d = new_canvas()
    # Warm fiery outer flame silhouette with smooth circular-joint #2D2118 ink outline
    outer_pts = []
    outer_pts += _bezier_pts((CX + 16, 146), (CX + 118, 275), (CX + 348, 425), (CX + 306, 665))
    outer_pts += _bezier_pts((CX + 306, 665), (CX + 276, 825), (CX + 150, 902), (CX, 902))[1:]
    outer_pts += _bezier_pts((CX, 902), (CX - 178, 902), (CX - 315, 795), (CX - 308, 610))[1:]
    outer_pts += _bezier_pts((CX - 308, 610), (CX - 300, 465), (CX - 210, 370), (CX - 158, 298))[1:]
    outer_pts += _bezier_pts((CX - 158, 298), (CX - 132, 368), (CX - 94, 400), (CX - 62, 362))[1:]
    outer_pts += _bezier_pts((CX - 62, 362), (CX - 12, 275), (CX - 20, 198), (CX + 16, 146))[1:]

    # Round-capped circular-joint dark outline (no box-filter flat tips)
    ink_w = 72
    ink_r = ink_w // 2
    for idx in range(len(outer_pts)):
        p0 = outer_pts[idx]
        p1 = outer_pts[(idx + 1) % len(outer_pts)]
        d.line([p0, p1], fill=INK, width=ink_w)
        d.ellipse([p0[0] - ink_r, p0[1] - ink_r, p0[0] + ink_r, p0[1] + ink_r], fill=INK)
    d.polygon(outer_pts, fill=(242, 86, 28, 255))

    # Left/top flame highlight gradient ribbon
    mid_pts = []
    mid_pts += _bezier_pts((CX + 10, 295), (CX + 115, 420), (CX + 235, 520), (CX + 205, 695))
    mid_pts += _bezier_pts((CX + 205, 695), (CX + 180, 815), (CX + 92, 875), (CX, 875))[1:]
    mid_pts += _bezier_pts((CX, 875), (CX - 118, 875), (CX - 210, 790), (CX - 205, 650))[1:]
    mid_pts += _bezier_pts((CX - 205, 650), (CX - 195, 510), (CX - 70, 415), (CX + 10, 295))[1:]
    d.polygon(mid_pts, fill=(255, 178, 38, 255))

    # Inner bright golden-cream core flame
    core_pts = []
    core_pts += _bezier_pts((CX - 6, 470), (CX + 62, 555), (CX + 128, 635), (CX + 106, 745))
    core_pts += _bezier_pts((CX + 106, 745), (CX + 90, 825), (CX + 44, 855), (CX, 855))[1:]
    core_pts += _bezier_pts((CX, 855), (CX - 66, 855), (CX - 118, 800), (CX - 112, 710))[1:]
    core_pts += _bezier_pts((CX - 112, 710), (CX - 104, 610), (CX - 48, 540), (CX - 6, 470))[1:]
    d.polygon(core_pts, fill=(255, 240, 148, 255))

    return finish(im)


# ==================== 18 SHOP CATALOG ICONS + CHEST ====================

def draw_badge_circle(d, base_col, rim_col, inner_col=None):
    r = 408
    d.ellipse([CX - r, CY - r, CX + r, CY + r], fill=base_col, outline=INK, width=40)
    r2 = 344
    d.ellipse([CX - r2, CY - r2, CX + r2, CY + r2], fill=inner_col or base_col, outline=rim_col, width=16)


def draw_waves(d, y_positions, color, amp=26, thick=28):
    for wy in y_positions:
        pts = []
        for i in range(19):
            t = i / 18.0
            x = 220 + t * (W - 440)
            y = wy + math.sin(t * math.pi * 2.5) * amp
            pts.append((x, y))
        d.line(pts, fill=color, width=thick, joint="curve")


def draw_stylized_boat(d, hull_main, hull_dark, deck_col, trim_col, cx=CX, cy=CY + 45, scale=1.0):
    fg, fd = new_canvas()
    def pt(x, y):
        return (cx + x * scale, cy + y * scale)

    # Outer hull
    hull = [
        pt(-280, -30),
        pt(160, -30),
        pt(310, -105),
        pt(225, 110),
        pt(-230, 110),
        pt(-300, 15),
    ]
    fd.polygon(hull, fill=hull_main)
    # Lower hull shadow stripe
    hull_bot = [
        pt(-260, 42),
        pt(255, 42),
        pt(225, 110),
        pt(-230, 110),
    ]
    fd.polygon(hull_bot, fill=hull_dark)
    # Trim band
    fd.line([pt(-282, 26), pt(268, 26)], fill=trim_col, width=max(12, int(24 * scale)))
    # Wooden deck & canopy cabin
    deck = [
        pt(-210, -30),
        pt(185, -30),
        pt(245, -75),
        pt(-170, -75),
    ]
    fd.polygon(deck, fill=deck_col)
    # Cozy arched bamboo cabin roof
    cabin = [
        pt(-145, -62),
        pt(65, -62),
        pt(35, -165),
        pt(-115, -165),
    ]
    fd.polygon(cabin, fill=trim_col, outline=INK_SOFT, width=max(8, int(14 * scale)))
    # Cabin side ribs
    fd.line([pt(-65, -65), pt(-52, -162)], fill=INK_SOFT, width=max(6, int(10 * scale)))
    fd.line([pt(-5, -65), pt(2, -162)], fill=INK_SOFT, width=max(6, int(10 * scale)))
    # Outboard motor / rudder
    fd.line([pt(-265, -12), pt(-345, -80)], fill=INK, width=max(10, int(20 * scale)))
    out = apply_ink_outline(fg, radius_px=max(14, int(22 * scale)), ink_color=INK)
    d.bitmap((0, 0), out) if False else None
    return out


def make_river_icon(bg, deep, ripple, accent_kind):
    im, d = new_canvas()
    draw_badge_circle(d, bg, deep, bg)
    if accent_kind == "sun_morning":
        d.pieslice([CX - 200, 210, CX + 200, 610], 180, 360, fill=(255, 232, 112, 255))
        draw_waves(d, [555, 650, 745], ripple, amp=24, thick=28)
    elif accent_kind == "sunset":
        d.pieslice([CX - 220, 200, CX + 220, 640], 180, 360, fill=(255, 168, 92, 255))
        d.pieslice([CX - 140, 280, CX + 140, 560], 180, 360, fill=(255, 224, 148, 255))
        draw_waves(d, [560, 655, 750], ripple, amp=24, thick=28)
    elif accent_kind == "alluvial":
        # Rich split river current
        d.chord([CX - 340, CY - 340, CX + 340, CY + 340], 0, 180, fill=(176, 128, 72, 255))
        draw_waves(d, [470, 580, 690], ripple, amp=28, thick=30)
        # Sprout leaves
        d.ellipse([CX - 70, 260, CX + 50, 355], fill=(102, 198, 86, 255), outline=INK, width=16)
    elif accent_kind == "night":
        # Twinkling stars + warm floating lotus candle
        for sx, sy, sr in [(330, 300, 34), (710, 330, 28), (585, 230, 22)]:
            draw_star_poly(d, sx, sy, sr, sr * 0.4, points=4, fill=(255, 240, 150, 255))
        draw_waves(d, [615, 725], ripple, amp=20, thick=22)
        # Glowing floating lantern blossom
        d.ellipse([CX - 125, 445, CX + 125, 595], fill=(255, 212, 86, 120))
        d.polygon([(CX - 105, 520), (CX - 55, 440), (CX, 495), (CX + 55, 440), (CX + 105, 520), (CX, 575)], fill=(255, 142, 74, 255), outline=INK, width=18)
        d.ellipse([CX - 28, 465, CX + 28, 525], fill=(255, 245, 160, 255))
    return finish(im)


def make_boat_icon(hull_main, hull_dark, deck_col, trim_col):
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    # Soft water shadow ripple underneath boat
    d.ellipse([180, 560, 844, 710], fill=(220, 246, 250, 160))
    boat_img = draw_stylized_boat(d, hull_main, hull_dark, deck_col, trim_col, cx=CX + 15, cy=CY + 20, scale=1.06)
    im.alpha_composite(boat_img)
    return finish(im)


def make_prop_fruit():
    fg, fd = new_canvas()
    # Angled bamboo pole
    stroke_capsule(fd, (310, 880), (540, 180), 46, (108, 172, 74, 255))
    stroke_capsule(fd, (450, 360), (775, 265), 34, (132, 194, 88, 255))
    # Striped green watermelon hanging right
    wx, wy, wr = 710, 525, 165
    fd.line([(705, 285), (wx, wy - wr)], fill=(120, 82, 42, 255), width=18)
    fd.ellipse([wx - wr, wy - wr, wx + wr, wy + wr], fill=(56, 162, 72, 255))
    fd.arc([wx - 110, wy - wr, wx + 20, wy + wr], 90, 270, fill=(28, 98, 42, 255), width=32)
    fd.arc([wx - 20, wy - wr, wx + 110, wy + wr], -90, 90, fill=(28, 98, 42, 255), width=32)
    # Golden pineapple hanging left
    px, py = 360, 620
    fd.line([(450, 360), (px, py - 110)], fill=(120, 82, 42, 255), width=16)
    fd.polygon([(px, py - 195), (px - 72, py - 85), (px + 72, py - 85)], fill=(68, 168, 72, 255))
    fd.ellipse([px - 95, py - 115, px + 95, py + 125], fill=(246, 184, 42, 255))
    return finish(apply_ink_outline(fg, radius_px=24, ink_color=INK))


def make_prop_lotus():
    fg, fd = new_canvas()
    # Bamboo stalk
    stroke_capsule(fd, (CX, 900), (CX, 540), 52, (74, 152, 68, 255))
    # Emerald lily pad collar
    fd.ellipse([CX - 260, 510, CX + 260, 650], fill=(76, 176, 78, 255), outline=(42, 118, 48, 255), width=14)
    # Outer pink lotus petals
    petals = [
        [(CX, 555), (CX - 285, 385), (CX - 150, 250)],
        [(CX, 555), (CX + 285, 385), (CX + 150, 250)],
        [(CX, 560), (CX - 210, 235), (CX - 45, 190)],
        [(CX, 560), (CX + 210, 235), (CX + 45, 190)],
    ]
    for p in petals:
        fd.polygon(p, fill=(238, 110, 158, 255))
    # Center layered petals
    fd.ellipse([CX - 135, 220, CX + 135, 565], fill=(248, 138, 178, 255))
    fd.polygon([(CX - 115, 495), (CX, 145), (CX + 115, 495)], fill=(255, 168, 202, 255))
    # Golden stamen crown
    fd.ellipse([CX - 62, 310, CX + 62, 395], fill=(255, 214, 72, 255))
    return finish(apply_ink_outline(fg, radius_px=24, ink_color=INK))


def make_prop_lantern():
    fg, fd = new_canvas()
    # Dark wood mast + hook
    stroke_capsule(fd, (295, 900), (295, 175), 48, (112, 72, 42, 255))
    stroke_capsule(fd, (295, 185), (615, 185), 40, (112, 72, 42, 255))
    fd.line([(605, 185), (605, 305)], fill=(245, 188, 56, 255), width=20)
    # Red glowing lantern body
    lx, ly = 605, 515
    fd.ellipse([lx - 215, ly - 175, lx + 215, ly + 175], fill=(228, 50, 36, 255))
    # Inner glowing warm core & vertical bamboo ribs
    fd.ellipse([lx - 135, ly - 155, lx + 135, ly + 155], fill=(246, 86, 52, 255))
    fd.arc([lx - 125, ly - 170, lx + 125, ly + 170], 70, 290, fill=(255, 198, 66, 255), width=14)
    fd.arc([lx - 125, ly - 170, lx + 125, ly + 170], -110, 110, fill=(255, 198, 66, 255), width=14)
    # Gold end caps & tassel
    fd.rounded_rectangle([lx - 105, ly - 210, lx + 105, ly - 145], radius=22, fill=(246, 188, 48, 255))
    fd.rounded_rectangle([lx - 105, ly + 145, lx + 105, ly + 210], radius=22, fill=(246, 188, 48, 255))
    fd.polygon([(lx - 45, ly + 205), (lx + 45, ly + 205), (lx + 72, 890), (lx - 72, 890)], fill=(242, 168, 36, 255))
    return finish(apply_ink_outline(fg, radius_px=24, ink_color=INK))


def make_prop_apricot():
    fg, fd = new_canvas()
    # Branching plum wood
    stroke_capsule(fd, (310, 900), (495, 420), 46, (108, 68, 38, 255))
    stroke_capsule(fd, (450, 560), (745, 315), 34, (108, 68, 38, 255))
    stroke_capsule(fd, (490, 445), (305, 255), 32, (108, 68, 38, 255))

    def draw_apricot_bloom(bx, by, rad):
        for k in range(5):
            ang = math.radians(-90 + k * 72)
            px = bx + math.cos(ang) * rad * 0.62
            py = by + math.sin(ang) * rad * 0.62
            fd.ellipse([px - rad * 0.52, py - rad * 0.52, px + rad * 0.52, py + rad * 0.52], fill=(255, 214, 46, 255))
        fd.ellipse([bx - rad * 0.34, by - rad * 0.34, bx + rad * 0.34, by + rad * 0.34], fill=(226, 62, 42, 255))

    draw_apricot_bloom(690, 340, 150)
    draw_apricot_bloom(335, 300, 140)
    draw_apricot_bloom(535, 585, 130)
    return finish(apply_ink_outline(fg, radius_px=24, ink_color=INK))


def make_prop_dragon():
    fg, fd = new_canvas()
    # Crimson mane & horns behind head
    fd.polygon([(400, 320), (195, 165), (320, 415)], fill=(218, 46, 36, 255))
    fd.polygon([(350, 455), (165, 395), (295, 560)], fill=(218, 46, 36, 255))
    # Swept golden dragon neck & snout
    neck = [(265, 860), (470, 860), (540, 560), (790, 495), (765, 325), (490, 290), (325, 490)]
    fd.polygon(neck, fill=(246, 188, 44, 255))
    # Lighter gold belly & jaw highlight
    fd.polygon([(410, 520), (775, 420), (750, 340), (490, 325)], fill=(255, 224, 96, 255))
    # Fierce cute white/dark eye
    fd.ellipse([520, 345, 595, 415], fill=WHITE, outline=INK, width=10)
    fd.ellipse([550, 365, 585, 400], fill=INK)
    # Floating jade-cream dragon pearl in front of snout
    fd.ellipse([785, 215, 925, 355], fill=(255, 248, 206, 255), outline=(196, 152, 48, 255), width=14)
    return finish(apply_ink_outline(fg, radius_px=24, ink_color=INK))


def make_vfx_icon(bg, ring_col, shape_kind):
    im, d = new_canvas()
    draw_badge_circle(d, bg, ring_col, bg)
    # Concentric water rings
    for rx, ry, w in [(260, 145, 22), (165, 92, 18)]:
        d.ellipse([CX - rx, CY + 85 - ry, CX + rx, CY + 85 + ry], outline=ring_col, width=w)
    if shape_kind == "star":
        draw_star_poly(d, CX - 135, 385, 86, 38, points=4, fill=(255, 236, 108, 255), outline=INK, width=14)
        draw_star_poly(d, CX + 135, 340, 104, 46, points=4, fill=(255, 236, 108, 255), outline=INK, width=14)
        draw_star_poly(d, CX, 510, 74, 34, points=4, fill=WHITE, outline=INK, width=12)
    elif shape_kind == "jade":
        draw_star_poly(d, CX - 125, 395, 82, 36, points=4, fill=(148, 255, 226, 255), outline=INK, width=14)
        draw_star_poly(d, CX + 120, 335, 108, 48, points=4, fill=(176, 255, 240, 255), outline=INK, width=14)
    elif shape_kind == "petal":
        for bx, by, rad in [(CX - 125, 415, 110), (CX + 130, 345, 120)]:
            for k in range(5):
                a = math.radians(-90 + k * 72)
                px, py = bx + math.cos(a) * rad * 0.58, by + math.sin(a) * rad * 0.58
                d.ellipse([px - rad * 0.48, py - rad * 0.48, px + rad * 0.48, py + rad * 0.48], fill=(255, 214, 52, 255), outline=INK, width=10)
            d.ellipse([bx - rad * 0.30, by - rad * 0.30, bx + rad * 0.30, by + rad * 0.30], fill=(224, 64, 42, 255))
    elif shape_kind == "firefly":
        for fx, fy, fr in [(365, 395, 76), (650, 330, 92), (515, 495, 68)]:
            d.ellipse([fx - fr - 34, fy - fr - 34, fx + fr + 34, fy + fr + 34], fill=(214, 255, 118, 95))
            d.ellipse([fx - fr, fy - fr, fx + fr, fy + fr], fill=(224, 255, 120, 255), outline=INK, width=16)
    return finish(im)


def make_chest_coins():
    fg, fd = new_canvas()
    # Open chest lid at back
    fd.rounded_rectangle([225, 210, 795, 465], radius=64, fill=(154, 88, 42, 255), outline=(242, 182, 46, 255), width=26)
    # Overflowing pile of shiny gold coins
    for cx, cy, cr in [(385, 455, 92), (505, 415, 102), (635, 455, 92), (445, 515, 92), (575, 515, 92)]:
        fd.ellipse([cx - cr, cy - cr, cx + cr, cy + cr], fill=(255, 210, 48, 255), outline=(188, 112, 16, 255), width=16)
    # Chest lower box + gold bands
    fd.rounded_rectangle([195, 495, 825, 840], radius=48, fill=(182, 108, 50, 255))
    fd.rounded_rectangle([195, 495, 825, 565], radius=24, fill=(246, 188, 48, 255))
    fd.rectangle([300, 540, 365, 835], fill=(246, 188, 48, 255))
    fd.rectangle([655, 540, 720, 835], fill=(246, 188, 48, 255))
    # Center lock clasp
    fd.rounded_rectangle([460, 505, 560, 640], radius=28, fill=(255, 224, 88, 255), outline=(140, 82, 18, 255), width=12)
    return finish(apply_ink_outline(fg, radius_px=24, ink_color=INK))


def save_sprite(directory, filename, img, guid_hex):
    os.makedirs(directory, exist_ok=True)
    path = os.path.join(directory, filename)
    img.save(path, format="PNG")
    sprite_id = guid_hex[24:] + guid_hex[:8] + guid_hex[8:24]
    meta_path = path + ".meta"
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(SPRITE_META_TEMPLATE.format(guid=guid_hex, sprite_id=sprite_id))
    print(f"Saved {os.path.relpath(path, REPO)} ({img.size[0]}x{img.size[1]}, guid={guid_hex})")


def main():
    # Folder .meta for Assets/_Game/Art/Sprites/UI/Shop
    os.makedirs(SHOP_DIR, exist_ok=True)
    with open(SHOP_DIR + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(FOLDER_META_TEMPLATE.format(guid="a14b82e49f014c89b31f7c2d9a010037"))

    # Core Sliced UI Icons
    save_sprite(SLICED_DIR, "icon_coin.png", make_icon_coin(), "a14b82e49f014c89b31f7c2d9a010032")
    save_sprite(SLICED_DIR, "icon_close.png", make_icon_close(), "a14b82e49f014c89b31f7c2d9a010033")
    save_sprite(SLICED_DIR, "icon_check.png", make_icon_check(), "a14b82e49f014c89b31f7c2d9a010034")
    save_sprite(SLICED_DIR, "icon_freeze.png", make_icon_freeze(), "a14b82e49f014c89b31f7c2d9a010035")
    save_sprite(SLICED_DIR, "btn_circle_red.png", make_btn_circle_red(), "a14b82e49f014c89b31f7c2d9a010036")
    save_sprite(SLICED_DIR, "icon_streak.png", make_icon_streak(), "a14b82e49f014c89b31f7c2d9a010063")

    # 4 River Theme icons
    save_sprite(SHOP_DIR, "icon_shop_river_default.png",
                make_river_icon((38, 128, 142, 255), (22, 82, 94, 255), (188, 245, 246, 255), "sun_morning"),
                "a14b82e49f014c89b31f7c2d9a010038")
    save_sprite(SHOP_DIR, "icon_shop_river_sunset.png",
                make_river_icon((98, 74, 128, 255), (62, 46, 86, 255), (255, 212, 160, 255), "sunset"),
                "a14b82e49f014c89b31f7c2d9a010039")
    save_sprite(SHOP_DIR, "icon_shop_river_alluvial.png",
                make_river_icon((64, 128, 108, 255), (104, 72, 42, 255), (248, 224, 166, 255), "alluvial"),
                "a14b82e49f014c89b31f7c2d9a01003a")
    save_sprite(SHOP_DIR, "icon_shop_river_night.png",
                make_river_icon((22, 54, 88, 255), (14, 34, 58, 255), (255, 224, 132, 255), "night"),
                "a14b82e49f014c89b31f7c2d9a01003b")

    # 4 Boat Skin icons
    save_sprite(SHOP_DIR, "icon_shop_boat_default.png",
                make_boat_icon((217, 56, 41, 255), (156, 34, 24, 255), (194, 152, 92, 255), (242, 184, 48, 255)),
                "a14b82e49f014c89b31f7c2d9a01003c")
    save_sprite(SHOP_DIR, "icon_shop_boat_pastel.png",
                make_boat_icon((244, 122, 118, 255), (198, 86, 86, 255), (246, 226, 186, 255), (112, 214, 198, 255)),
                "a14b82e49f014c89b31f7c2d9a01003d")
    save_sprite(SHOP_DIR, "icon_shop_boat_lacquer.png",
                make_boat_icon((176, 24, 32, 255), (116, 14, 18, 255), (104, 62, 34, 255), (246, 186, 40, 255)),
                "a14b82e49f014c89b31f7c2d9a01003e")
    save_sprite(SHOP_DIR, "icon_shop_boat_lantern.png",
                make_boat_icon((246, 98, 42, 255), (176, 56, 24, 255), (42, 158, 198, 255), (255, 226, 78, 255)),
                "a14b82e49f014c89b31f7c2d9a01003f")

    # 5 3D Boat Prop icons
    save_sprite(SHOP_DIR, "icon_shop_prop_fruit.png", make_prop_fruit(), "a14b82e49f014c89b31f7c2d9a010040")
    save_sprite(SHOP_DIR, "icon_shop_prop_lotus.png", make_prop_lotus(), "a14b82e49f014c89b31f7c2d9a010041")
    save_sprite(SHOP_DIR, "icon_shop_prop_lantern.png", make_prop_lantern(), "a14b82e49f014c89b31f7c2d9a010042")
    save_sprite(SHOP_DIR, "icon_shop_prop_apricot.png", make_prop_apricot(), "a14b82e49f014c89b31f7c2d9a010043")
    save_sprite(SHOP_DIR, "icon_shop_prop_dragon.png", make_prop_dragon(), "a14b82e49f014c89b31f7c2d9a010044")

    # 4 Wake VFX icons + Chest icon
    save_sprite(SHOP_DIR, "icon_shop_vfx_foam.png",
                make_vfx_icon((36, 128, 146, 255), (220, 250, 255, 255), "star"),
                "a14b82e49f014c89b31f7c2d9a010045")
    save_sprite(SHOP_DIR, "icon_shop_vfx_jade.png",
                make_vfx_icon((24, 108, 98, 255), (108, 248, 214, 255), "jade"),
                "a14b82e49f014c89b31f7c2d9a010046")
    save_sprite(SHOP_DIR, "icon_shop_vfx_petal.png",
                make_vfx_icon((112, 74, 96, 255), (255, 224, 142, 255), "petal"),
                "a14b82e49f014c89b31f7c2d9a010047")
    save_sprite(SHOP_DIR, "icon_shop_vfx_firefly.png",
                make_vfx_icon((20, 48, 78, 255), (192, 255, 134, 255), "firefly"),
                "a14b82e49f014c89b31f7c2d9a010048")
    save_sprite(SHOP_DIR, "icon_shop_chest_coins.png", make_chest_coins(), "a14b82e49f014c89b31f7c2d9a010049")


if __name__ == "__main__":
    main()
