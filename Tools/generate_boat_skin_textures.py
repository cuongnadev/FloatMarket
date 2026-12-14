"""
Generates 16 UV-accurate 512x512 painted textures in Assets/_Game/Resources/Textures/BoatSkins/
derived directly from Boat_Small's and Mother_Boat's original Tripo albedo maps.
Preserves wood plank ambient shading, metallic outboard motors, conical straw hats,
and awning details while re-painting outer hulls and trims into 4 vibrant Boat Skin themes:
  - boat_default_{boat1,boat2,boat3,mother}.png  (Classic Mekong Timber)
  - boat_pastel_{boat1,boat2,boat3,mother}.png   (Spring Pastel)
  - boat_lacquer_{boat1,boat2,boat3,mother}.png  (Royal Lacquer)
  - boat_lantern_{boat1,boat2,boat3,mother}.png  (Night Market Glow)
"""

import os
import numpy as np
from PIL import Image

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SMALL_TEX_SRC = os.path.join(
    REPO, "Assets", "_Game", "Art", "Models", "Boat_Small",
    "tripo_material_f10f963e-c34f-4d28-9f17-700219850dd8.png"
)
MOTHER_TEX_SRC = os.path.join(
    REPO, "Assets", "_Game", "Art", "Models", "Mother_Boat",
    "tripo_material_d974c107-9ab0-475c-840d-0889212c6921.png"
)
RESOURCES_TEX_DIR = os.path.join(REPO, "Assets", "_Game", "Resources", "Textures")
SKINS_DIR = os.path.join(RESOURCES_TEX_DIR, "BoatSkins")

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
    wrapU: 0
    wrapV: 0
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


def hex_rgb01(h):
    h = h.lstrip("#")
    return np.array([int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)], dtype=np.float32) / 255.0


def smoothstep(edge0, edge1, x):
    t = np.clip((x - edge0) / max(1e-5, edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def recolor_small_boat(src_arr, hull_hex, wood_hex, driver_hex, metal_hex):
    """
    Re-paints Small Boat regions cleanly using smooth luminance-preserving zone masks:
      - cream outer hull (bright low-sat cream) -> hull_hex (preserving original AO depth)
      - yellow driver / trim (high-chroma yellow) -> driver_hex
      - gray motor metal (neutral low-sat mid/dark) -> metal_hex
      - brown interior deck planks -> wood_hex
    """
    r, g, b = src_arr[:, :, 0], src_arr[:, :, 1], src_arr[:, :, 2]
    maxc = np.maximum(np.maximum(r, g), b)
    minc = np.minimum(np.minimum(r, g), b)
    sat = np.where(maxc > 1e-5, (maxc - minc) / np.maximum(maxc, 1e-5), 0.0)
    lum = 0.299 * r + 0.587 * g + 0.114 * b

    # Soft masks
    m_hull = smoothstep(0.64, 0.72, lum) * (1.0 - smoothstep(0.30, 0.42, sat))
    m_driver = smoothstep(0.42, 0.56, sat) * smoothstep(0.60, 0.72, r) * smoothstep(0.45, 0.60, g) * (1.0 - smoothstep(0.34, 0.45, b))
    m_metal = (1.0 - smoothstep(0.18, 0.30, sat)) * (1.0 - smoothstep(0.55, 0.68, lum))
    m_wood = np.clip(1.0 - m_hull - m_driver - m_metal, 0.0, 1.0)

    # Preserve local surface luminance detail centered around 1.0 per zone
    lum_hull = np.clip(lum / 0.73, 0.68, 1.18)[..., None]
    lum_wood = np.clip(lum / 0.40, 0.65, 1.25)[..., None]
    lum_driver = np.clip(lum / 0.66, 0.72, 1.18)[..., None]
    lum_metal = np.clip(lum / 0.48, 0.72, 1.20)[..., None]

    out = (
        m_hull[..., None] * hex_rgb01(hull_hex)[None, None, :] * lum_hull
        + m_wood[..., None] * hex_rgb01(wood_hex)[None, None, :] * lum_wood
        + m_driver[..., None] * hex_rgb01(driver_hex)[None, None, :] * lum_driver
        + m_metal[..., None] * hex_rgb01(metal_hex)[None, None, :] * lum_metal
    )
    return (np.clip(out, 0.0, 1.0) * 255.0).astype(np.uint8)


def recolor_mother_boat(src_arr, hull_hex, accent_hex, wood_hex):
    """
    Re-paints Mother Boat regions:
      - red cargo stripes / awning -> hull_hex
      - golden yellow roof / trim bands -> accent_hex
      - brown structural hull & timber -> wood_hex
    """
    r, g, b = src_arr[:, :, 0], src_arr[:, :, 1], src_arr[:, :, 2]
    maxc = np.maximum(np.maximum(r, g), b)
    minc = np.minimum(np.minimum(r, g), b)
    sat = np.where(maxc > 1e-5, (maxc - minc) / np.maximum(maxc, 1e-5), 0.0)
    lum = 0.299 * r + 0.587 * g + 0.114 * b

    m_gold = smoothstep(0.50, 0.62, g) * smoothstep(0.65, 0.78, r) * (1.0 - smoothstep(0.35, 0.48, b))
    m_red = smoothstep(0.18, 0.32, r - g) * smoothstep(0.52, 0.68, r) * (1.0 - m_gold)
    m_wood = np.clip(1.0 - m_gold - m_red, 0.0, 1.0)

    lum_gold = np.clip(lum / 0.62, 0.75, 1.18)[..., None]
    lum_red = np.clip(lum / 0.34, 0.72, 1.25)[..., None]
    lum_wood = np.clip(lum / 0.32, 0.68, 1.26)[..., None]

    out = (
        m_red[..., None] * hex_rgb01(hull_hex)[None, None, :] * lum_red
        + m_gold[..., None] * hex_rgb01(accent_hex)[None, None, :] * lum_gold
        + m_wood[..., None] * hex_rgb01(wood_hex)[None, None, :] * lum_wood
    )
    return (np.clip(out, 0.0, 1.0) * 255.0).astype(np.uint8)


def save_tex(filename, arr_uint8, guid):
    os.makedirs(SKINS_DIR, exist_ok=True)
    path = os.path.join(SKINS_DIR, filename)
    Image.fromarray(arr_uint8, mode="RGB").save(path, format="PNG")
    with open(path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(TEX_META_TEMPLATE.format(guid=guid))
    print(f"Saved {os.path.relpath(path, REPO)} (512x512, guid={guid})")


def main():
    os.makedirs(RESOURCES_TEX_DIR, exist_ok=True)
    os.makedirs(SKINS_DIR, exist_ok=True)
    with open(RESOURCES_TEX_DIR + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(FOLDER_META_TEMPLATE.format(guid="a14b82e49f014c89b31f7c2d9a01004c"))
    with open(SKINS_DIR + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(FOLDER_META_TEMPLATE.format(guid="a14b82e49f014c89b31f7c2d9a01004d"))

    small_src = np.array(Image.open(SMALL_TEX_SRC).convert("RGB").resize((512, 512), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
    mother_src = np.array(Image.open(MOTHER_TEX_SRC).convert("RGB").resize((512, 512), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0

    # (prefix, boat1_hull, boat2_hull, boat3_hull, wood_deck, driver_accent, metal, mother_red, mother_gold, mother_wood, base_guid_int)
    themes = [
        ("boat_default", "#D93829", "#F2B830", "#256DB8", "#8F5A2B", "#E6B838", "#7A828A", "#C42E1B", "#F5BE38", "#7A4524", 0x004e),
        ("boat_pastel",  "#F27B76", "#F7D96D", "#52C4B4", "#D4AE7D", "#FAF2C6", "#9AAAB0", "#F07B75", "#FFF0B0", "#B8845B", 0x0052),
        ("boat_lacquer", "#AD1A22", "#E8AA20", "#1E4B94", "#54301B", "#FFD548", "#8C929C", "#9E1620", "#FFD440", "#4A2616", 0x0056),
        ("boat_lantern", "#FF6329", "#FFE338", "#24AEDB", "#694127", "#FFF38A", "#86949C", "#E84B20", "#FFE154", "#383454", 0x005a),
    ]

    for prefix, b1, b2, b3, wood, driver, metal, m_hull, m_accent, m_wood, gbase in themes:
        for idx, bcol in enumerate((b1, b2, b3), start=1):
            guid = f"a14b82e49f014c89b31f7c2d9a01{gbase + (idx - 1):04x}"
            arr = recolor_small_boat(small_src, bcol, wood, driver, metal)
            save_tex(f"{prefix}_boat{idx}.png", arr, guid)

        m_guid = f"a14b82e49f014c89b31f7c2d9a01{gbase + 3:04x}"
        m_arr = recolor_mother_boat(mother_src, m_hull, m_accent, m_wood)
        save_tex(f"{prefix}_mother.png", m_arr, m_guid)


if __name__ == "__main__":
    main()
