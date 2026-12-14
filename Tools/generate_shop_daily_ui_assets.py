#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Generates Unity-authored Prefabs and Scenes for Float Market v0.2.0 Shop & Daily Rewards:
  - Assets/_Game/Prefabs/UI/ShopItemCard.prefab (+ .meta GUID a14b82e49f014c89b31f7c2d9a01005f)
  - Assets/_Game/Prefabs/UI/Panel_DailyRewards.prefab (+ .meta GUID a14b82e49f014c89b31f7c2d9a010060)
  - Assets/Scenes/Shop.unity (Scene-authored hierarchy + ShopSceneController + 18 itemIcons + cardPrefab)
  - Assets/Scenes/MainMenu.unity (enlarged Panel_CoinCounter + icon_coin + Panel_DailyRewards PrefabInstance)

Run from repository root:
  python Tools/generate_shop_daily_ui_assets.py
"""

from pathlib import Path
import re

ROOT = Path(__file__).resolve().parent.parent

# Project & Engine GUIDs (verified from Assets/ and Packages/)
GUID_CARD_PREFAB = "a14b82e49f014c89b31f7c2d9a01005f"
GUID_DAILY_PREFAB = "a14b82e49f014c89b31f7c2d9a010060"
GUID_COIN_FLY_PREFAB = "a14b82e49f014c89b31f7c2d9a010062"

GUID_TMP = "f4688fdb7df04437aeb418b961361dc5"
GUID_IMAGE = "fe87c0e1cc204ed48ad3b37840f39efc"
GUID_BUTTON = "4e29b1a8efbd4b44bb3f3716e73f07ff"
GUID_HLG = "30649d3a9faa99c48a7b1166b86bf2a0"
GUID_VLG = "59f8146938fff824cb5fd77236b75775"
GUID_GLG = "8a8695521f0d02e499659fee002a26c2"
GUID_CSF = "3245ec927659c4140ac4f8d17403cc18"
GUID_LE = "306cc8c2b49d7114eaa3623786fc2126"
GUID_RECTMASK = "3312d7739989d2b4e91e6319e9a96d76"
GUID_SCROLLRECT = "1aa08ab6e0800fa44ae55d278d1423e3"

GUID_SAFE_AREA = "d2c5f38d048f7f44c8dbc695583c9989"
GUID_BTN_PUNCH = "5814ee24f8415054a8c01f2296a70c09"
GUID_STAGE3D = "a14b82e49f014c89b31f7c2d9a01001f"
GUID_CARD_VIEW = "a14b82e49f014c89b31f7c2d9a010020"
GUID_SHOP_CTRL = "a14b82e49f014c89b31f7c2d9a010021"
GUID_DAILY_POPUP = "a14b82e49f014c89b31f7c2d9a010022"
GUID_DAILY_SLOT = "a14b82e49f014c89b31f7c2d9a01005e"
GUID_COIN_FLY_SCRIPT = "a14b82e49f014c89b31f7c2d9a010061"
GUID_RADIO_PREFAB = "7bac455180e654f4b975d0302d378ca4"
GUID_RADIO_SCRIPT = "6a5c900ba7488ef489a1029b92490459"

GUID_FONT_BALOO = "1e3e43e65441bda44bdb80162f2bfe04"
MAT_FONT_BALOO_ID = "7762962030375370590"

SPR_ROUNDED_RECT = "a14b82e49f014c89b31f7c2d9a010009"
SPR_HEADER_BAMBOO = "45daea6d770a1954c920b38d97d6e9c3"
SPR_POPUP_BAMBOO = "13fd76c2f05bb7949abad69eeefb8b83"
SPR_BTN_GREEN = "085852cbb213c6f409638f4587be1663"
SPR_BTN_AMBER = "435dd1473a450ac4bbc93e307d197bc4"
SPR_BTN_CREAM = "d6ac0d35d86cbeb49afd9f66ad90369c"
SPR_BTN_HUD_SLOT = "c51eec5e4914ae649bcc4bc5c07e8076"
SPR_BTN_CIRCLE_RED = "a14b82e49f014c89b31f7c2d9a010036"
SPR_ICON_COIN = "a14b82e49f014c89b31f7c2d9a010032"
SPR_ICON_CLOSE = "a14b82e49f014c89b31f7c2d9a010033"
SPR_ICON_CHECK = "a14b82e49f014c89b31f7c2d9a010034"
SPR_ICON_FREEZE = "a14b82e49f014c89b31f7c2d9a010035"
SPR_ICON_STREAK = "a14b82e49f014c89b31f7c2d9a010063"
SPR_ICON_HOME = "12be48356efd31b4a9a32e0256823479"
SPR_ICON_TIDE = "c319f266d213b39429389b8f5894fc47"
SPR_ICON_LOTUS = "a14b82e49f014c89b31f7c2d9a010041"
SPR_ICON_CHEST = "a14b82e49f014c89b31f7c2d9a010049"

MAT_BOAT_RED = "ea6aaa0d97abf194897cd4c4c14f705d"
MAT_BOAT_YELLOW = "64e4f01e411f0904ab8768adfa836c03"
MAT_BOAT_BLUE = "62de095e477274044922fea91295c6ba"

SHOP_ITEM_ICONS = [
    ("river_default", "a14b82e49f014c89b31f7c2d9a010038"),
    ("river_sunset", "a14b82e49f014c89b31f7c2d9a010039"),
    ("river_alluvial", "a14b82e49f014c89b31f7c2d9a01003a"),
    ("river_lantern_night", "a14b82e49f014c89b31f7c2d9a01003b"),
    ("boat_default", "a14b82e49f014c89b31f7c2d9a01003c"),
    ("boat_pastel", "a14b82e49f014c89b31f7c2d9a01003d"),
    ("boat_lacquer", "a14b82e49f014c89b31f7c2d9a01003e"),
    ("boat_lantern", "a14b82e49f014c89b31f7c2d9a01003f"),
    ("prop_fruit_default", "a14b82e49f014c89b31f7c2d9a010040"),
    ("prop_lotus", "a14b82e49f014c89b31f7c2d9a010041"),
    ("prop_lantern", "a14b82e49f014c89b31f7c2d9a010042"),
    ("prop_apricot", "a14b82e49f014c89b31f7c2d9a010043"),
    ("prop_dragon_prow", "a14b82e49f014c89b31f7c2d9a010044"),
    ("vfx_default", "a14b82e49f014c89b31f7c2d9a010045"),
    ("vfx_jade", "a14b82e49f014c89b31f7c2d9a010046"),
    ("vfx_apricot_petal", "a14b82e49f014c89b31f7c2d9a010047"),
    ("vfx_firefly", "a14b82e49f014c89b31f7c2d9a010048"),
    ("perk_streak_freeze", "a14b82e49f014c89b31f7c2d9a010035"),
]

INK_DARK = (0.1764706, 0.12941177, 0.09411765, 1.0)
INK_MUTED = (0.388, 0.314, 0.259, 1.0)
WHITE = (1.0, 1.0, 1.0, 1.0)


class YamlBuilder:
    """Deterministic Unity YAML builder with sequential local fileIDs."""

    def __init__(self, start_id: int):
        self._next_id = start_id
        self.blocks = []

    def alloc(self) -> int:
        fid = self._next_id
        self._next_id += 1
        return fid

    def add(self, block: str) -> None:
        self.blocks.append(block.rstrip("\n"))

    def emit_node(
        self,
        name: str,
        parent_rt: int = 0,
        active: int = 1,
        anchor_min=(0.5, 0.5),
        anchor_max=(0.5, 0.5),
        pos=(0, 0),
        size=(100, 100),
        pivot=(0.5, 0.5),
        extra_components=None,
    ):
        """Creates a GameObject + RectTransform (+ optional UI components queued later)."""
        go_id = self.alloc()
        rt_id = self.alloc()
        node = {
            "go": go_id,
            "rt": rt_id,
            "name": name,
            "parent_rt": parent_rt,
            "active": active,
            "anchor_min": anchor_min,
            "anchor_max": anchor_max,
            "pos": pos,
            "size": size,
            "pivot": pivot,
            "children": [],
            "components": [("224", rt_id)] + (extra_components or []),
        }
        return node

    def flush_nodes(self, nodes):
        for n in nodes:
            comp_lines = "\n".join(f"  - component: {{fileID: {cid}}}" for _, cid in n["components"])
            self.add(
                f"""--- !u!1 &{n['go']}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
{comp_lines}
  m_Layer: 5
  m_Name: {n['name']}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: {n['active']}"""
            )
            child_lines = (
                "\n".join(f"  - {{fileID: {c}}}" for c in n["children"])
                if n["children"]
                else ""
            )
            children_yaml = f"  m_Children:\n{child_lines}" if child_lines else "  m_Children: []"
            self.add(
                f"""--- !u!224 &{n['rt']}
RectTransform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {n['go']}}}
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 0, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
{children_yaml}
  m_Father: {{fileID: {n['parent_rt']}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
  m_AnchorMin: {{x: {n['anchor_min'][0]}, y: {n['anchor_min'][1]}}}
  m_AnchorMax: {{x: {n['anchor_max'][0]}, y: {n['anchor_max'][1]}}}
  m_AnchoredPosition: {{x: {n['pos'][0]}, y: {n['pos'][1]}}}
  m_SizeDelta: {{x: {n['size'][0]}, y: {n['size'][1]}}}
  m_Pivot: {{x: {n['pivot'][0]}, y: {n['pivot'][1]}}}"""
            )

    def add_canvas_renderer(self, go_id: int) -> int:
        cr_id = self.alloc()
        self.add(
            f"""--- !u!222 &{cr_id}
CanvasRenderer:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_CullTransparentMesh: 1"""
        )
        return cr_id

    def add_canvas_group(self, go_id: int, alpha: float = 1.0, interactable: int = 1, blocks_raycasts: int = 1) -> int:
        cg_id = self.alloc()
        self.add(
            f"""--- !u!225 &{cg_id}
CanvasGroup:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 1
  m_Alpha: {alpha}
  m_Interactable: {interactable}
  m_BlocksRaycasts: {blocks_raycasts}
  m_IgnoreParentGroups: 0"""
        )
        return cg_id

    def add_image(
        self,
        go_id: int,
        sprite_guid: str = None,
        color=WHITE,
        img_type: int = 0,
        ppu: float = 1.0,
        preserve_aspect: int = 0,
        raycast: int = 0,
    ) -> int:
        img_id = self.alloc()
        spr_ref = f"{{fileID: 21300000, guid: {sprite_guid}, type: 3}}" if sprite_guid else "{fileID: 0}"
        self.add(
            f"""--- !u!114 &{img_id}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_IMAGE}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_Material: {{fileID: 0}}
  m_Color: {{r: {color[0]}, g: {color[1]}, b: {color[2]}, a: {color[3]}}}
  m_RaycastTarget: {raycast}
  m_RaycastPadding: {{x: 0, y: 0, z: 0, w: 0}}
  m_Maskable: 1
  m_OnCullStateChanged:
    m_PersistentCalls:
      m_Calls: []
  m_Sprite: {spr_ref}
  m_Type: {img_type}
  m_PreserveAspect: {preserve_aspect}
  m_FillCenter: 1
  m_FillMethod: 4
  m_FillAmount: 1
  m_FillClockwise: 1
  m_FillOrigin: 0
  m_UseSpriteMesh: 0
  m_PixelsPerUnitMultiplier: {ppu}"""
        )
        return img_id

    def add_button(self, go_id: int, target_graphic_id: int = 0, transition: int = 1, interactable: int = 1) -> int:
        btn_id = self.alloc()
        tg = f"{{fileID: {target_graphic_id}}}" if target_graphic_id else "{fileID: 0}"
        self.add(
            f"""--- !u!114 &{btn_id}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_BUTTON}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_Navigation:
    m_Mode: 3
    m_WrapAround: 0
    m_SelectOnUp: {{fileID: 0}}
    m_SelectOnDown: {{fileID: 0}}
    m_SelectOnLeft: {{fileID: 0}}
    m_SelectOnRight: {{fileID: 0}}
  m_Transition: {transition}
  m_Colors:
    m_NormalColor: {{r: 1, g: 1, b: 1, a: 1}}
    m_HighlightedColor: {{r: 0.9607843, g: 0.9607843, b: 0.9607843, a: 1}}
    m_PressedColor: {{r: 0.85, g: 0.82, b: 0.78, a: 1}}
    m_SelectedColor: {{r: 0.9607843, g: 0.9607843, b: 0.9607843, a: 1}}
    m_DisabledColor: {{r: 0.78431374, g: 0.78431374, b: 0.78431374, a: 0.5019608}}
    m_ColorMultiplier: 1
    m_FadeDuration: 0.1
  m_SpriteState:
    m_HighlightedSprite: {{fileID: 0}}
    m_PressedSprite: {{fileID: 0}}
    m_SelectedSprite: {{fileID: 0}}
    m_DisabledSprite: {{fileID: 0}}
  m_AnimationTriggers:
    m_NormalTrigger: Normal
    m_HighlightedTrigger: Highlighted
    m_PressedTrigger: Pressed
    m_SelectedTrigger: Selected
    m_DisabledTrigger: Disabled
  m_Interactable: {interactable}
  m_TargetGraphic: {tg}
  m_OnClick:
    m_PersistentCalls:
      m_Calls: []"""
        )
        return btn_id

    def add_punch(self, go_id: int, hover: float = 1.03, press: float = 0.94, speed: float = 18.0) -> int:
        pid = self.alloc()
        self.add(
            f"""--- !u!114 &{pid}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_BTN_PUNCH}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  hoverScale: {hover}
  pressScale: {press}
  smoothSpeed: {speed}"""
        )
        return pid

    def add_tmp(
        self,
        go_id: int,
        text: str,
        size: float,
        min_size: float = None,
        max_size: float = None,
        color=INK_DARK,
        bold: bool = True,
        h_align: int = 2,
        v_align: int = 512,
        wrap: int = 0,
        line_spacing: float = 0,
        overflow: int = 0,
    ) -> int:
        tid = self.alloc()
        if min_size is None:
            min_size = max(12.0, round(size * 0.72, 1))
        if max_size is None:
            max_size = size
        auto_sz = 1 if min_size < max_size else 0
        weight = 700 if bold else 400
        style = 1 if bold else 0
        r_i = int(round(color[0] * 255))
        g_i = int(round(color[1] * 255))
        b_i = int(round(color[2] * 255))
        a_i = int(round(color[3] * 255))
        rgba32 = (a_i << 24) | (b_i << 16) | (g_i << 8) | r_i
        escaped = text.replace("\\", "\\\\").replace('"', '\\"')
        self.add(
            f"""--- !u!114 &{tid}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_TMP}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_Material: {{fileID: 0}}
  m_Color: {{r: 1, g: 1, b: 1, a: 1}}
  m_RaycastTarget: 0
  m_RaycastPadding: {{x: 0, y: 0, z: 0, w: 0}}
  m_Maskable: 1
  m_OnCullStateChanged:
    m_PersistentCalls:
      m_Calls: []
  m_text: "{escaped}"
  m_isRightToLeft: 0
  m_fontAsset: {{fileID: 11400000, guid: {GUID_FONT_BALOO}, type: 2}}
  m_sharedMaterial: {{fileID: {MAT_FONT_BALOO_ID}, guid: {GUID_FONT_BALOO}, type: 2}}
  m_fontSharedMaterials: []
  m_fontMaterial: {{fileID: 0}}
  m_fontMaterials: []
  m_fontColor32:
    serializedVersion: 2
    rgba: {rgba32}
  m_fontColor: {{r: {color[0]}, g: {color[1]}, b: {color[2]}, a: {color[3]}}}
  m_enableVertexGradient: 0
  m_colorMode: 3
  m_fontColorGradient:
    topLeft: {{r: 1, g: 1, b: 1, a: 1}}
    topRight: {{r: 1, g: 1, b: 1, a: 1}}
    bottomLeft: {{r: 1, g: 1, b: 1, a: 1}}
    bottomRight: {{r: 1, g: 1, b: 1, a: 1}}
  m_fontColorGradientPreset: {{fileID: 0}}
  m_spriteAsset: {{fileID: 0}}
  m_tintAllSprites: 0
  m_StyleSheet: {{fileID: 0}}
  m_TextStyleHashCode: -1183493901
  m_overrideHtmlColors: 0
  m_faceColor:
    serializedVersion: 2
    rgba: 4294967295
  m_fontSize: {size}
  m_fontSizeBase: {size}
  m_fontWeight: {weight}
  m_enableAutoSizing: {auto_sz}
  m_fontSizeMin: {min_size}
  m_fontSizeMax: {max_size}
  m_fontStyle: {style}
  m_HorizontalAlignment: {h_align}
  m_VerticalAlignment: {v_align}
  m_textAlignment: 65535
  m_characterSpacing: 0
  m_wordSpacing: 0
  m_lineSpacing: {line_spacing}
  m_lineSpacingMax: 0
  m_paragraphSpacing: 0
  m_charWidthMaxAdj: 0
  m_enableWordWrapping: {wrap}
  m_wordWrappingRatios: 0.4
  m_overflowMode: {overflow}
  m_linkedTextComponent: {{fileID: 0}}
  parentLinkedComponent: {{fileID: 0}}
  m_enableKerning: 1
  m_enableExtraPadding: 0
  checkPaddingRequired: 0
  m_isRichText: 1
  m_parseCtrlCharacters: 1
  m_isOrthographic: 1
  m_isCullingEnabled: 0
  m_horizontalMapping: 0
  m_verticalMapping: 0
  m_uvLineOffset: 0
  m_geometrySortingOrder: 0
  m_IsTextObjectScaleStatic: 0
  m_VertexBufferAutoSizeReduction: 0
  m_useMaxVisibleDescender: 1
  m_pageToDisplay: 1
  m_margin: {{x: 0, y: 0, z: 0, w: 0}}
  m_isUsingLegacyAnimationComponent: 0
  m_isVolumetricText: 0
  m_hasFontAssetChanged: 0
  m_baseMaterial: {{fileID: 0}}
  m_maskOffset: {{x: 0, y: 0, z: 0, w: 0}}"""
        )
        return tid

    def add_hlg(self, go_id: int, spacing=10, alignment=4, pad=(0, 0, 0, 0), ctrl_w=1, ctrl_h=1, exp_w=0, exp_h=0) -> int:
        lid = self.alloc()
        self.add(
            f"""--- !u!114 &{lid}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_HLG}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_Padding:
    m_Left: {pad[0]}
    m_Right: {pad[1]}
    m_Top: {pad[2]}
    m_Bottom: {pad[3]}
  m_ChildAlignment: {alignment}
  m_Spacing: {spacing}
  m_ChildForceExpandWidth: {exp_w}
  m_ChildForceExpandHeight: {exp_h}
  m_ChildControlWidth: {ctrl_w}
  m_ChildControlHeight: {ctrl_h}
  m_ChildScaleWidth: 0
  m_ChildScaleHeight: 0
  m_ReverseArrangement: 0"""
        )
        return lid

    def add_vlg(self, go_id: int, spacing=10, alignment=1, pad=(0, 0, 4, 4), ctrl_w=1, ctrl_h=1, exp_w=1, exp_h=0) -> int:
        lid = self.alloc()
        self.add(
            f"""--- !u!114 &{lid}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_VLG}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_Padding:
    m_Left: {pad[0]}
    m_Right: {pad[1]}
    m_Top: {pad[2]}
    m_Bottom: {pad[3]}
  m_ChildAlignment: {alignment}
  m_Spacing: {spacing}
  m_ChildForceExpandWidth: {exp_w}
  m_ChildForceExpandHeight: {exp_h}
  m_ChildControlWidth: {ctrl_w}
  m_ChildControlHeight: {ctrl_h}
  m_ChildScaleWidth: 0
  m_ChildScaleHeight: 0
  m_ReverseArrangement: 0"""
        )
        return lid

    def add_glg(self, go_id: int, cell=(256, 215), spacing=(20, 16), constraint_count=3, alignment=4, pad=(0, 0, 0, 0)) -> int:
        gid = self.alloc()
        self.add(
            f"""--- !u!114 &{gid}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_GLG}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_Padding:
    m_Left: {pad[0]}
    m_Right: {pad[1]}
    m_Top: {pad[2]}
    m_Bottom: {pad[3]}
  m_ChildAlignment: {alignment}
  m_StartCorner: 0
  m_StartAxis: 0
  m_CellSize: {{x: {cell[0]}, y: {cell[1]}}}
  m_Spacing: {{x: {spacing[0]}, y: {spacing[1]}}}
  m_Constraint: 1
  m_ConstraintCount: {constraint_count}"""
        )
        return gid

    def add_layout_element(self, go_id: int, min_w=-1, min_h=-1, pref_w=-1, pref_h=-1, flex_w=-1, flex_h=-1) -> int:
        eid = self.alloc()
        self.add(
            f"""--- !u!114 &{eid}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_LE}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_IgnoreLayout: 0
  m_MinWidth: {min_w}
  m_MinHeight: {min_h}
  m_PreferredWidth: {pref_w}
  m_PreferredHeight: {pref_h}
  m_FlexibleWidth: {flex_w}
  m_FlexibleHeight: {flex_h}
  m_LayoutPriority: 1"""
        )
        return eid

    def add_csf(self, go_id: int, h_fit=0, v_fit=2) -> int:
        cid = self.alloc()
        self.add(
            f"""--- !u!114 &{cid}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_CSF}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_HorizontalFit: {h_fit}
  m_VerticalFit: {v_fit}"""
        )
        return cid

    def add_rectmask(self, go_id: int) -> int:
        rid = self.alloc()
        self.add(
            f"""--- !u!114 &{rid}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_RECTMASK}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_Padding: {{x: 0, y: 0, z: 0, w: 0}}
  m_Softness: {{x: 0, y: 0}}"""
        )
        return rid

    def add_scrollrect(self, go_id: int, content_rt: int, viewport_rt: int) -> int:
        sid = self.alloc()
        self.add(
            f"""--- !u!114 &{sid}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_SCROLLRECT}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_Content: {{fileID: {content_rt}}}
  m_Horizontal: 0
  m_Vertical: 1
  m_MovementType: 1
  m_Elasticity: 0.1
  m_Inertia: 1
  m_DecelerationRate: 0.135
  m_ScrollSensitivity: 24
  m_Viewport: {{fileID: {viewport_rt}}}
  m_HorizontalScrollbar: {{fileID: 0}}
  m_VerticalScrollbar: {{fileID: 0}}
  m_HorizontalScrollbarVisibility: 0
  m_VerticalScrollbarVisibility: 0
  m_HorizontalScrollbarSpacing: 0
  m_VerticalScrollbarSpacing: 0
  m_OnValueChanged:
    m_PersistentCalls:
      m_Calls: []"""
        )
        return sid


def link(parent, child):
    parent["children"].append(child["rt"])


def _sort_yaml_blocks_by_file_id(blocks):
    def _key(blk: str) -> int:
        m = re.match(r"--- !u!\d+ &(-?\d+)", blk)
        return int(m.group(1)) if m else 0

    return sorted(blocks, key=_key)


def _assert_no_blank_lines(label: str, text: str) -> None:
    blanks = [i + 1 for i, line in enumerate(text.splitlines()) if line.strip() == ""]
    if blanks:
        raise AssertionError(f"{label} contains blank line(s) at {blanks[:10]}")


def write_prefab_meta(path: Path, guid: str) -> None:
    meta = f"""fileFormatVersion: 2
guid: {guid}
PrefabImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    path.with_suffix(".prefab.meta").write_text(meta, encoding="utf-8")


# ---------------------------------------------------------------------------
# 1. ShopItemCard.prefab
# ---------------------------------------------------------------------------
def _emit_shop_item_card_prefab_clean() -> int:
    b = YamlBuilder(810001001)
    nodes = []

    def make(name, parent=0, active=1, amin=(0.5, 0.5), amax=(0.5, 0.5), pos=(0, 0), size=(100, 100), piv=(0.5, 0.5)):
        n = b.emit_node(name, parent, active, amin, amax, pos, size, piv)
        if parent:
            pass
        nodes.append(n)
        return n

    def add_c(n, cid, kind="114"):
        n["components"].append((kind, cid))
        return cid

    root = make("ShopItemCard", 0, 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (472, 316))
    add_c(root, b.add_canvas_renderer(root["go"]), "222")
    border_img = add_c(root, b.add_image(root["go"], SPR_ROUNDED_RECT, (0.82, 0.71, 0.54, 1.0), 1, 1.5, 0, 1))
    card_btn = add_c(root, b.add_button(root["go"], border_img, transition=0, interactable=1))
    add_c(root, b.add_punch(root["go"], hover=1.02, press=0.97, speed=18))
    view_id = b.alloc()
    add_c(root, view_id)

    body = make("CardBody", root["rt"], 1, (0, 0), (1, 1), (0, 0), (-10, -10))
    link(root, body)
    add_c(body, b.add_canvas_renderer(body["go"]), "222")
    card_bg_img = add_c(body, b.add_image(body["go"], SPR_ROUNDED_RECT, (1.0, 0.985, 0.945, 1.0), 1, 1.5, 0, 0))

    swatch = make("SwatchPanel", body["rt"], 1, (0, 1), (1, 1), (0, -12), (-24, 96), (0.5, 1))
    link(body, swatch)
    add_c(swatch, b.add_canvas_renderer(swatch["go"]), "222")
    swatch_bg_img = add_c(swatch, b.add_image(swatch["go"], SPR_ROUNDED_RECT, (0.25, 0.55, 0.62, 0.24), 1, 1.8, 0, 0))

    sw_icon = make("SwatchIcon", swatch["rt"], 1, (0, 0.5), (0, 0.5), (58, 0), (80, 80))
    link(swatch, sw_icon)
    add_c(sw_icon, b.add_canvas_renderer(sw_icon["go"]), "222")
    swatch_icon_img = add_c(sw_icon, b.add_image(sw_icon["go"], None, WHITE, 0, 1.0, 1, 0))

    sw_dot = make("SwatchAccentDot", swatch["rt"], 1, (1, 0.5), (1, 0.5), (-42, 0), (42, 42))
    link(swatch, sw_dot)
    add_c(sw_dot, b.add_canvas_renderer(sw_dot["go"]), "222")
    swatch_accent_img = add_c(sw_dot, b.add_image(sw_dot["go"], SPR_ROUNDED_RECT, WHITE, 1, 2.0, 0, 0))

    tag_root = make("TagBadge", body["rt"], 0, (1, 1), (1, 1), (-10, -8), (176, 34), (1, 1))
    link(body, tag_root)
    add_c(tag_root, b.add_canvas_renderer(tag_root["go"]), "222")
    add_c(tag_root, b.add_image(tag_root["go"], SPR_ROUNDED_RECT, (0.969, 0.737, 0.149, 1.0), 1, 2.0, 0, 0))

    tag_txt_node = make("Txt_Tag", tag_root["rt"], 1, (0, 0), (1, 1), (0, 0), (-12, -4))
    link(tag_root, tag_txt_node)
    add_c(tag_txt_node, b.add_canvas_renderer(tag_txt_node["go"]), "222")
    txt_tag = add_c(tag_txt_node, b.add_tmp(tag_txt_node["go"], "Qua Ngay 7", 20, 15, 20, INK_DARK, True, 2, 512, 0))

    name_node = make("Txt_Name", body["rt"], 1, (0, 1), (1, 1), (0, -116), (-24, 38), (0.5, 1))
    link(body, name_node)
    add_c(name_node, b.add_canvas_renderer(name_node["go"]), "222")
    txt_name = add_c(name_node, b.add_tmp(name_node["go"], "Item Name", 28, 20, 28, INK_DARK, True, 2, 512, 0))

    desc_node = make("Txt_Desc", body["rt"], 1, (0, 1), (1, 1), (0, -158), (-26, 62), (0.5, 1))
    link(body, desc_node)
    add_c(desc_node, b.add_canvas_renderer(desc_node["go"]), "222")
    txt_desc = add_c(desc_node, b.add_tmp(desc_node["go"], "Description line", 21, 16, 21, INK_MUTED, False, 2, 256, 1, -4))

    btn_node = make("Btn_Action", body["rt"], 1, (0.5, 0), (0.5, 0), (0, 14), (410, 76), (0.5, 0))
    link(body, btn_node)
    add_c(btn_node, b.add_canvas_renderer(btn_node["go"]), "222")
    btn_action_img = add_c(btn_node, b.add_image(btn_node["go"], SPR_BTN_GREEN, WHITE, 1, 1.80, 0, 1))
    btn_action = add_c(btn_node, b.add_button(btn_node["go"], btn_action_img, transition=1, interactable=1))
    add_c(btn_node, b.add_punch(btn_node["go"], hover=1.03, press=0.93, speed=18))

    act_row = make("ActionContent", btn_node["rt"], 1, (0, 0), (1, 1), (0, 0), (-24, 0))
    link(btn_node, act_row)
    add_c(act_row, b.add_hlg(act_row["go"], spacing=10, alignment=4, pad=(0, 0, 0, 0), ctrl_w=1, ctrl_h=1, exp_w=0, exp_h=0))

    act_icon = make("Icon_Action", act_row["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (36, 36))
    link(act_row, act_icon)
    add_c(act_icon, b.add_canvas_renderer(act_icon["go"]), "222")
    action_icon_img = add_c(act_icon, b.add_image(act_icon["go"], SPR_ICON_COIN, WHITE, 0, 1.0, 1, 0))
    add_c(act_icon, b.add_layout_element(act_icon["go"], min_w=36, min_h=36, pref_w=36, pref_h=36, flex_w=0, flex_h=0))

    act_txt = make("Txt_Action", act_row["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (240, 48))
    link(act_row, act_txt)
    add_c(act_txt, b.add_canvas_renderer(act_txt["go"]), "222")
    txt_action = add_c(act_txt, b.add_tmp(act_txt["go"], "250 Xu", 27, 20, 27, WHITE, True, 2, 512, 0))
    add_c(act_txt, b.add_layout_element(act_txt["go"], min_w=-1, min_h=44, pref_w=-1, pref_h=48, flex_w=0, flex_h=0))

    b.add(
        f"""--- !u!114 &{view_id}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {root['go']}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_CARD_VIEW}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  borderImg: {{fileID: {border_img}}}
  cardBtn: {{fileID: {card_btn}}}
  cardBgImg: {{fileID: {card_bg_img}}}
  swatchBgImg: {{fileID: {swatch_bg_img}}}
  swatchAccentImg: {{fileID: {swatch_accent_img}}}
  swatchIconImg: {{fileID: {swatch_icon_img}}}
  tagRoot: {{fileID: {tag_root['go']}}}
  txtTag: {{fileID: {txt_tag}}}
  txtName: {{fileID: {txt_name}}}
  txtDesc: {{fileID: {txt_desc}}}
  btnAction: {{fileID: {btn_action}}}
  btnActionImg: {{fileID: {btn_action_img}}}
  actionIconImg: {{fileID: {action_icon_img}}}
  txtAction: {{fileID: {txt_action}}}"""
    )

    # Emit blocks sorted by ascending fileID to match Unity-native serialization order
    header_b = YamlBuilder(999999)
    header_b.flush_nodes(nodes)
    full_yaml = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n" + "\n".join(_sort_yaml_blocks_by_file_id(header_b.blocks + b.blocks)) + "\n"
    _assert_no_blank_lines("ShopItemCard.prefab", full_yaml)
    out_path = ROOT / "Assets/_Game/Prefabs/UI/ShopItemCard.prefab"
    out_path.write_text(full_yaml, encoding="utf-8")
    write_prefab_meta(out_path, GUID_CARD_PREFAB)
    return view_id


# ---------------------------------------------------------------------------
# 2. Panel_DailyRewards.prefab
# ---------------------------------------------------------------------------
def build_daily_rewards_prefab():
    b = YamlBuilder(820001001)
    nodes = []

    def make(name, parent=0, active=1, amin=(0.5, 0.5), amax=(0.5, 0.5), pos=(0, 0), size=(100, 100), piv=(0.5, 0.5)):
        n = b.emit_node(name, parent, active, amin, amax, pos, size, piv)
        nodes.append(n)
        return n

    def add_c(n, cid, kind="114"):
        n["components"].append((kind, cid))
        return cid

    root = make("Panel_DailyRewards", 0, 1, (0, 0), (1, 1), (0, 0), (0, 0))
    add_c(root, b.add_canvas_renderer(root["go"]), "222")
    root_cg = add_c(root, b.add_canvas_group(root["go"], 1.0, 1, 1), "225")
    add_c(root, b.add_image(root["go"], None, (0.06, 0.09, 0.11, 0.72), 0, 1.0, 0, 1))
    popup_id = b.alloc()
    add_c(root, popup_id)

    box = make("PopupBox", root["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (960, 1100))
    link(root, box)
    add_c(box, b.add_canvas_renderer(box["go"]), "222")
    add_c(box, b.add_image(box["go"], SPR_POPUP_BAMBOO, WHITE, 1, 1.35, 0, 1))

    # Inside bamboo parchment (border ~68px each side -> 76px inset horizontally, 70px vertically)
    content = make("ContentRoot", box["rt"], 1, (0, 0), (1, 1), (0, 0), (-152, -140))
    link(box, content)
    add_c(content, b.add_vlg(content["go"], spacing=10, alignment=1, pad=(0, 0, 4, 4), ctrl_w=1, ctrl_h=1, exp_w=1, exp_h=0))

    # 1. HeaderStrip (132px)
    hdr = make("HeaderStrip", content["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (808, 132))
    link(content, hdr)
    add_c(hdr, b.add_layout_element(hdr["go"], min_h=132, pref_h=132))

    ribbon = make("HeaderRibbon", hdr["rt"], 1, (0.5, 1), (0.5, 1), (0, 0), (720, 80), (0.5, 1))
    link(hdr, ribbon)
    add_c(ribbon, b.add_canvas_renderer(ribbon["go"]), "222")
    add_c(ribbon, b.add_image(ribbon["go"], SPR_HEADER_BAMBOO, WHITE, 1, 2.8, 0, 0))

    title_n = make("Txt_Title", ribbon["rt"], 1, (0, 0), (1, 1), (0, 0), (-108, -14))
    link(ribbon, title_n)
    add_c(title_n, b.add_canvas_renderer(title_n["go"]), "222")
    txt_title = add_c(title_n, b.add_tmp(title_n["go"], "CHO SOM MOI NGAY", 40, 28, 40, INK_DARK, True, 2, 512, 0))

    sub_row = make("SubHeaderRow", hdr["rt"], 1, (0, 0), (1, 0), (0, 2), (-16, 46), (0.5, 0))
    link(hdr, sub_row)

    wk_badge = make("WeekBadge", sub_row["rt"], 1, (0, 0.5), (0, 0.5), (185, 0), (370, 46))
    link(sub_row, wk_badge)
    add_c(wk_badge, b.add_canvas_renderer(wk_badge["go"]), "222")
    add_c(wk_badge, b.add_image(wk_badge["go"], SPR_ROUNDED_RECT, (0.96, 0.87, 0.67, 1.0), 1, 2.0, 0, 0))
    wk_txt_n = make("Txt_WeekBadge", wk_badge["rt"], 1, (0, 0), (1, 1), (0, 0), (-16, -2))
    link(wk_badge, wk_txt_n)
    add_c(wk_txt_n, b.add_canvas_renderer(wk_txt_n["go"]), "222")
    txt_week_badge = add_c(wk_txt_n, b.add_tmp(wk_txt_n["go"], "Tuan 1", 23, 17, 23, (0.37, 0.24, 0.09, 1.0), True, 2, 512, 0))

    fr_badge = make("FreezeBadge", sub_row["rt"], 1, (1, 0.5), (1, 0.5), (-298, 0), (196, 46))
    link(sub_row, fr_badge)
    add_c(fr_badge, b.add_canvas_renderer(fr_badge["go"]), "222")
    fr_img = add_c(fr_badge, b.add_image(fr_badge["go"], SPR_ROUNDED_RECT, (0.86, 0.94, 0.99, 1.0), 1, 2.0, 0, 1))
    btn_freeze_badge = add_c(fr_badge, b.add_button(fr_badge["go"], fr_img, 1, 1))
    add_c(fr_badge, b.add_punch(fr_badge["go"], 1.03, 0.94, 18))
    fr_ic_n = make("Icon_FreezeBadge", fr_badge["rt"], 1, (0, 0.5), (0, 0.5), (26, 0), (30, 30))
    link(fr_badge, fr_ic_n)
    add_c(fr_ic_n, b.add_canvas_renderer(fr_ic_n["go"]), "222")
    add_c(fr_ic_n, b.add_image(fr_ic_n["go"], SPR_ICON_FREEZE, WHITE, 0, 1.0, 1, 0))
    fr_txt_n = make("Txt_FreezeBadge", fr_badge["rt"], 1, (0, 0), (1, 1), (18, 0), (-48, -2))
    link(fr_badge, fr_txt_n)
    add_c(fr_txt_n, b.add_canvas_renderer(fr_txt_n["go"]), "222")
    txt_freeze_badge = add_c(fr_txt_n, b.add_tmp(fr_txt_n["go"], "Bua: 0/3", 23, 17, 23, (0.09, 0.35, 0.56, 1.0), True, 2, 512, 0))

    dr_txt_n = make("Txt_DateRange", sub_row["rt"], 1, (1, 0.5), (1, 0.5), (-94, 0), (188, 46))
    link(sub_row, dr_txt_n)
    add_c(dr_txt_n, b.add_canvas_renderer(dr_txt_n["go"]), "222")
    txt_date_range = add_c(dr_txt_n, b.add_tmp(dr_txt_n["go"], "14/12 - 20/12", 25, 19, 25, INK_MUTED, True, 4, 512, 0))

    # 2A. Freeze Banner (92px)
    ban_freeze = make("Banner_FreezeSaved", content["rt"], 0, (0.5, 0.5), (0.5, 0.5), (0, 0), (808, 92))
    link(content, ban_freeze)
    add_c(ban_freeze, b.add_canvas_renderer(ban_freeze["go"]), "222")
    add_c(ban_freeze, b.add_image(ban_freeze["go"], SPR_ROUNDED_RECT, (0.86, 0.94, 0.99, 1.0), 1, 1.8, 0, 0))
    add_c(ban_freeze, b.add_layout_element(ban_freeze["go"], min_h=92, pref_h=92))
    fr_txt_n = make("Txt_FreezeSaved", ban_freeze["rt"], 1, (0, 0), (1, 1), (0, 0), (-24, -10))
    link(ban_freeze, fr_txt_n)
    add_c(fr_txt_n, b.add_canvas_renderer(fr_txt_n["go"]), "222")
    txt_freeze_saved = add_c(fr_txt_n, b.add_tmp(fr_txt_n["go"], "Streak Freeze saved you!", 25, 18, 25, (0.09, 0.35, 0.56, 1.0), True, 2, 512, 1))

    # 2B. Missed Prompt Banner (158px)
    ban_missed = make("Banner_MissedPrompt", content["rt"], 0, (0.5, 0.5), (0.5, 0.5), (0, 0), (808, 158))
    link(content, ban_missed)
    add_c(ban_missed, b.add_canvas_renderer(ban_missed["go"]), "222")
    add_c(ban_missed, b.add_image(ban_missed["go"], SPR_ROUNDED_RECT, (0.99, 0.94, 0.86, 1.0), 1, 1.8, 0, 0))
    add_c(ban_missed, b.add_layout_element(ban_missed["go"], min_h=158, pref_h=158))

    ms_txt_n = make("Txt_MissedPrompt", ban_missed["rt"], 1, (0, 1), (1, 1), (0, -8), (-24, 64), (0.5, 1))
    link(ban_missed, ms_txt_n)
    add_c(ms_txt_n, b.add_canvas_renderer(ms_txt_n["go"]), "222")
    txt_missed_prompt = add_c(ms_txt_n, b.add_tmp(ms_txt_n["go"], "Missed yesterday?", 25, 18, 25, (0.43, 0.22, 0.08, 1.0), True, 2, 512, 1))

    rec_btn_n = make("Btn_Recover", ban_missed["rt"], 1, (0.5, 0), (0.5, 0), (-136, 12), (360, 68), (0.5, 0))
    link(ban_missed, rec_btn_n)
    add_c(rec_btn_n, b.add_canvas_renderer(rec_btn_n["go"]), "222")
    img_recover = add_c(rec_btn_n, b.add_image(rec_btn_n["go"], SPR_BTN_GREEN, WHITE, 1, 2.01, 0, 1))
    btn_recover = add_c(rec_btn_n, b.add_button(rec_btn_n["go"], img_recover, 1, 1))
    add_c(rec_btn_n, b.add_punch(rec_btn_n["go"], 1.03, 0.93, 18))
    rec_txt_n = make("Txt_Recover", rec_btn_n["rt"], 1, (0, 0), (1, 1), (0, 0), (-20, -4))
    link(rec_btn_n, rec_txt_n)
    add_c(rec_txt_n, b.add_canvas_renderer(rec_txt_n["go"]), "222")
    txt_recover = add_c(rec_txt_n, b.add_tmp(rec_txt_n["go"], "Bu 80 Xu", 26, 19, 26, WHITE, True, 2, 512, 0))

    rst_btn_n = make("Btn_Restart", ban_missed["rt"], 1, (0.5, 0), (0.5, 0), (192, 12), (260, 68), (0.5, 0))
    link(ban_missed, rst_btn_n)
    add_c(rst_btn_n, b.add_canvas_renderer(rst_btn_n["go"]), "222")
    img_restart = add_c(rst_btn_n, b.add_image(rst_btn_n["go"], SPR_BTN_CREAM, WHITE, 1, 2.01, 0, 1))
    btn_restart = add_c(rst_btn_n, b.add_button(rst_btn_n["go"], img_restart, 1, 1))
    add_c(rst_btn_n, b.add_punch(rst_btn_n["go"], 1.03, 0.93, 18))
    rst_txt_n = make("Txt_Restart", rst_btn_n["rt"], 1, (0, 0), (1, 1), (0, 0), (-20, -4))
    link(rst_btn_n, rst_txt_n)
    add_c(rst_txt_n, b.add_canvas_renderer(rst_txt_n["go"]), "222")
    txt_restart = add_c(rst_txt_n, b.add_tmp(rst_txt_n["go"], "Tu dau", 26, 19, 26, INK_DARK, True, 2, 512, 0))

    # 2C. Clock Tampered Banner (92px)
    ban_tamp = make("Banner_Tampered", content["rt"], 0, (0.5, 0.5), (0.5, 0.5), (0, 0), (808, 92))
    link(content, ban_tamp)
    add_c(ban_tamp, b.add_canvas_renderer(ban_tamp["go"]), "222")
    add_c(ban_tamp, b.add_image(ban_tamp["go"], SPR_ROUNDED_RECT, (0.99, 0.91, 0.87, 1.0), 1, 1.8, 0, 0))
    add_c(ban_tamp, b.add_layout_element(ban_tamp["go"], min_h=92, pref_h=92))
    tm_txt_n = make("Txt_Tampered", ban_tamp["rt"], 1, (0, 0), (1, 1), (0, 0), (-24, -10))
    link(ban_tamp, tm_txt_n)
    add_c(tm_txt_n, b.add_canvas_renderer(tm_txt_n["go"]), "222")
    txt_tampered = add_c(tm_txt_n, b.add_tmp(tm_txt_n["go"], "Clock tampered", 25, 18, 25, (0.62, 0.18, 0.14, 1.0), True, 2, 512, 1))

    # 3. Mon-Sat Calendar Grid (468px height = 2 rows * 226 + 16 spacing)
    grid = make("CalendarRows_1To6", content["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (808, 468))
    link(content, grid)
    add_c(grid, b.add_glg(grid["go"], cell=(256, 226), spacing=(20, 16), constraint_count=3, alignment=4))
    add_c(grid, b.add_layout_element(grid["go"], min_h=468, pref_h=468))

    slot_ids = []
    for idx in range(6):
        day_n = idx + 1
        sn = make(f"Slot_Day{day_n}", grid["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (256, 226))
        link(grid, sn)
        add_c(sn, b.add_canvas_renderer(sn["go"]), "222")
        f_img = add_c(sn, b.add_image(sn["go"], SPR_ROUNDED_RECT, (0.80, 0.68, 0.48, 1.0), 1, 1.5, 0, 1))
        s_btn = add_c(sn, b.add_button(sn["go"], f_img, transition=0, interactable=0))
        s_comp = b.alloc()
        add_c(sn, s_comp)
        slot_ids.append(s_comp)

        fl = make("Fill", sn["rt"], 1, (0, 0), (1, 1), (0, 0), (-8, -8))
        link(sn, fl)
        add_c(fl, b.add_canvas_renderer(fl["go"]), "222")
        fl_img = add_c(fl, b.add_image(fl["go"], SPR_ROUNDED_RECT, (1.0, 0.985, 0.935, 1.0), 1, 1.6, 0, 0))

        wd = make("Txt_WeekdayDate", fl["rt"], 1, (0, 1), (1, 1), (0, -8), (-16, 38), (0.5, 1))
        link(fl, wd)
        add_c(wd, b.add_canvas_renderer(wd["go"]), "222")
        wd_t = add_c(wd, b.add_tmp(wd["go"], f"T{day_n+1}", 26, 20, 26, INK_DARK, True, 2, 512, 0))

        em = make("Img_Emblem", fl["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 22), (70, 70))
        link(fl, em)
        add_c(em, b.add_canvas_renderer(em["go"]), "222")
        em_img = add_c(em, b.add_image(em["go"], SPR_ICON_COIN, WHITE, 0, 1.0, 1, 0))

        info_b = make("InfoBadge", fl["rt"], 0, (1, 1), (1, 1), (-18, -18), (34, 34), (0.5, 0.5))
        link(fl, info_b)
        add_c(info_b, b.add_canvas_renderer(info_b["go"]), "222")
        add_c(info_b, b.add_image(info_b["go"], SPR_ROUNDED_RECT, (0.867, 0.941, 0.984, 1.0), 1, 2.0, 0, 0))
        info_txt_n = make("Txt_Q", info_b["rt"], 1, (0, 0), (1, 1), (0, 0), (-4, -2))
        link(info_b, info_txt_n)
        add_c(info_txt_n, b.add_canvas_renderer(info_txt_n["go"]), "222")
        add_c(info_txt_n, b.add_tmp(info_txt_n["go"], "?", 22, 16, 22, (0.078, 0.357, 0.549, 1.0), True, 2, 512, 0))

        ck = make("Img_CheckIcon", fl["rt"], 0, (1, 1), (1, 1), (-18, -18), (38, 38), (0.5, 0.5))
        link(fl, ck)
        add_c(ck, b.add_canvas_renderer(ck["go"]), "222")
        ck_img = add_c(ck, b.add_image(ck["go"], SPR_ICON_CHECK, WHITE, 0, 1.0, 1, 0))

        rw = make("Txt_Reward", fl["rt"], 1, (0, 0), (1, 0), (0, 34), (-16, 58), (0.5, 0))
        link(fl, rw)
        add_c(rw, b.add_canvas_renderer(rw["go"]), "222")
        rw_t = add_c(rw, b.add_tmp(rw["go"], "60 Xu", 30, 20, 30, INK_DARK, True, 2, 512, 1, -6))

        st = make("Txt_Status", fl["rt"], 1, (0, 0), (1, 0), (0, 6), (-14, 28), (0.5, 0))
        link(fl, st)
        add_c(st, b.add_canvas_renderer(st["go"]), "222")
        st_t = add_c(st, b.add_tmp(st["go"], "Sap toi", 23, 17, 23, INK_MUTED, True, 2, 512, 0))

        b.add(
            f"""--- !u!114 &{s_comp}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {sn['go']}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_DAILY_SLOT}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  frameImg: {{fileID: {f_img}}}
  fillImg: {{fileID: {fl_img}}}
  txtWeekdayDate: {{fileID: {wd_t}}}
  txtReward: {{fileID: {rw_t}}}
  txtStatus: {{fileID: {st_t}}}
  imgEmblem: {{fileID: {em_img}}}
  imgCheckIcon: {{fileID: {ck_img}}}
  badgeObj: {{fileID: 0}}
  txtBadge: {{fileID: 0}}
  slotBtn: {{fileID: {s_btn}}}
  infoHintBadge: {{fileID: {info_b['go']}}}"""
        )

    # 4. Sunday Day 7 Grand Card (138px)
    s7 = make("Slot_Day7_Sunday", content["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (808, 138))
    link(content, s7)
    add_c(s7, b.add_canvas_renderer(s7["go"]), "222")
    s7_f_img = add_c(s7, b.add_image(s7["go"], SPR_ROUNDED_RECT, (0.88, 0.64, 0.14, 1.0), 1, 1.5, 0, 1))
    s7_btn = add_c(s7, b.add_button(s7["go"], s7_f_img, transition=0, interactable=0))
    add_c(s7, b.add_layout_element(s7["go"], min_h=138, pref_h=138))
    s7_comp = b.alloc()
    add_c(s7, s7_comp)
    slot_ids.append(s7_comp)

    s7_fl = make("Fill", s7["rt"], 1, (0, 0), (1, 1), (0, 0), (-8, -8))
    link(s7, s7_fl)
    add_c(s7_fl, b.add_canvas_renderer(s7_fl["go"]), "222")
    s7_fl_img = add_c(s7_fl, b.add_image(s7_fl["go"], SPR_ROUNDED_RECT, (1.0, 0.97, 0.87, 1.0), 1, 1.6, 0, 0))

    s7_em = make("Img_Emblem", s7_fl["rt"], 1, (0, 0.5), (0, 0.5), (70, 0), (96, 96))
    link(s7_fl, s7_em)
    add_c(s7_em, b.add_canvas_renderer(s7_em["go"]), "222")
    s7_em_img = add_c(s7_em, b.add_image(s7_em["go"], SPR_ICON_LOTUS, WHITE, 0, 1.0, 1, 0))

    s7_wd = make("Txt_WeekdayDate", s7_fl["rt"], 1, (0, 1), (1, 1), (-60, -10), (-384, 34), (0.5, 1))
    link(s7_fl, s7_wd)
    add_c(s7_wd, b.add_canvas_renderer(s7_wd["go"]), "222")
    s7_wd_t = add_c(s7_wd, b.add_tmp(s7_wd["go"], "CN", 26, 20, 26, (0.37, 0.24, 0.09, 1.0), True, 1, 512, 0))

    s7_rw = make("Txt_Reward", s7_fl["rt"], 1, (0, 0.5), (1, 0.5), (28, -2), (-208, 44))
    link(s7_fl, s7_rw)
    add_c(s7_rw, b.add_canvas_renderer(s7_rw["go"]), "222")
    s7_rw_t = add_c(s7_rw, b.add_tmp(s7_rw["go"], "Cay Beo Hoa Sen + 250 Xu", 32, 22, 32, INK_DARK, True, 1, 512, 0))

    s7_st = make("Txt_Status", s7_fl["rt"], 1, (0, 0), (1, 0), (28, 8), (-208, 32), (0.5, 0))
    link(s7_fl, s7_st)
    add_c(s7_st, b.add_canvas_renderer(s7_st["go"]), "222")
    s7_st_t = add_c(s7_st, b.add_tmp(s7_st["go"], "Sap toi", 23, 17, 23, INK_MUTED, True, 1, 512, 0))

    s7_badge = make("Badge_Sunday", s7_fl["rt"], 1, (1, 1), (1, 1), (-12, -10), (232, 38), (1, 1))
    link(s7_fl, s7_badge)
    add_c(s7_badge, b.add_canvas_renderer(s7_badge["go"]), "222")
    add_c(s7_badge, b.add_image(s7_badge["go"], SPR_ROUNDED_RECT, (0.969, 0.737, 0.149, 1.0), 1, 2.0, 0, 0))
    s7_bd_txt = make("Txt_Badge", s7_badge["rt"], 1, (0, 0), (1, 1), (0, 0), (-12, -2))
    link(s7_badge, s7_bd_txt)
    add_c(s7_bd_txt, b.add_canvas_renderer(s7_bd_txt["go"]), "222")
    s7_bd_t = add_c(s7_bd_txt, b.add_tmp(s7_bd_txt["go"], "Quà Chủ Nhật", 22, 16, 22, INK_DARK, True, 2, 512, 0))

    s7_ck = make("Img_CheckIcon", s7_fl["rt"], 0, (1, 0.5), (1, 0.5), (-32, -8), (44, 44))
    link(s7_fl, s7_ck)
    add_c(s7_ck, b.add_canvas_renderer(s7_ck["go"]), "222")
    s7_ck_img = add_c(s7_ck, b.add_image(s7_ck["go"], SPR_ICON_CHECK, WHITE, 0, 1.0, 1, 0))

    b.add(
        f"""--- !u!114 &{s7_comp}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {s7['go']}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_DAILY_SLOT}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  frameImg: {{fileID: {s7_f_img}}}
  fillImg: {{fileID: {s7_fl_img}}}
  txtWeekdayDate: {{fileID: {s7_wd_t}}}
  txtReward: {{fileID: {s7_rw_t}}}
  txtStatus: {{fileID: {s7_st_t}}}
  imgEmblem: {{fileID: {s7_em_img}}}
  imgCheckIcon: {{fileID: {s7_ck_img}}}
  badgeObj: {{fileID: {s7_badge['go']}}}
  txtBadge: {{fileID: {s7_bd_t}}}
  slotBtn: {{fileID: {s7_btn}}}
  infoHintBadge: {{fileID: 0}}"""
    )

    # 5. MilestoneBar (82px)
    ms_bar = make("MilestoneBar", content["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (808, 82))
    link(content, ms_bar)
    add_c(ms_bar, b.add_canvas_renderer(ms_bar["go"]), "222")
    add_c(ms_bar, b.add_image(ms_bar["go"], SPR_ROUNDED_RECT, (0.985, 0.96, 0.89, 1.0), 1, 1.8, 0, 0))
    add_c(ms_bar, b.add_layout_element(ms_bar["go"], min_h=82, pref_h=82))

    tot_n = make("Txt_TotalLogins", ms_bar["rt"], 1, (0, 1), (0.5, 1), (8, -8), (-20, 34), (0.5, 1))
    link(ms_bar, tot_n)
    add_c(tot_n, b.add_canvas_renderer(tot_n["go"]), "222")
    txt_total_logins = add_c(tot_n, b.add_tmp(tot_n["go"], "Tong ngay: 0", 24, 18, 24, INK_DARK, True, 1, 512, 0))

    nxt_n = make("Txt_MilestoneNext", ms_bar["rt"], 1, (0.5, 1), (1, 1), (-8, -8), (-20, 34), (0.5, 1))
    link(ms_bar, nxt_n)
    add_c(nxt_n, b.add_canvas_renderer(nxt_n["go"]), "222")
    txt_milestone_next = add_c(nxt_n, b.add_tmp(nxt_n["go"], "Moc 14 ngay: +150 Xu", 24, 18, 24, (0.09, 0.44, 0.20, 1.0), True, 4, 512, 0))

    trk = make("Track", ms_bar["rt"], 1, (0, 0), (1, 0), (0, 12), (-32, 20), (0.5, 0))
    link(ms_bar, trk)
    add_c(trk, b.add_canvas_renderer(trk["go"]), "222")
    add_c(trk, b.add_image(trk["go"], SPR_ROUNDED_RECT, (0.89, 0.84, 0.74, 1.0), 1, 2.0, 0, 0))

    fill_bar = make("MilestoneFill", trk["rt"], 1, (0, 0), (0.04, 1), (0, 0), (0, 0))
    link(trk, fill_bar)
    add_c(fill_bar, b.add_canvas_renderer(fill_bar["go"]), "222")
    add_c(fill_bar, b.add_image(fill_bar["go"], SPR_ROUNDED_RECT, (0.18, 0.70, 0.40, 1.0), 1, 2.0, 0, 0))

    # 6. ClaimRow (90px)
    claim_row = make("ClaimRow", content["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (808, 90))
    link(content, claim_row)
    add_c(claim_row, b.add_layout_element(claim_row["go"], min_h=90, pref_h=90))

    btn_claim_n = make("Btn_Claim", claim_row["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (580, 90))
    link(claim_row, btn_claim_n)
    add_c(btn_claim_n, b.add_canvas_renderer(btn_claim_n["go"]), "222")
    img_claim = add_c(btn_claim_n, b.add_image(btn_claim_n["go"], SPR_BTN_GREEN, WHITE, 1, 1.52, 0, 1))
    btn_claim = add_c(btn_claim_n, b.add_button(btn_claim_n["go"], img_claim, 1, 1))
    add_c(btn_claim_n, b.add_punch(btn_claim_n["go"], 1.03, 0.93, 18))

    cl_hlg_n = make("ClaimContent", btn_claim_n["rt"], 1, (0, 0), (1, 1), (0, 0), (-32, 0))
    link(btn_claim_n, cl_hlg_n)
    add_c(cl_hlg_n, b.add_hlg(cl_hlg_n["go"], spacing=12, alignment=4, pad=(0, 0, 0, 0), ctrl_w=1, ctrl_h=1, exp_w=0, exp_h=0))

    cl_coin = make("Icon_ClaimCoin", cl_hlg_n["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (48, 48))
    link(cl_hlg_n, cl_coin)
    add_c(cl_coin, b.add_canvas_renderer(cl_coin["go"]), "222")
    img_claim_coin = add_c(cl_coin, b.add_image(cl_coin["go"], SPR_ICON_COIN, WHITE, 0, 1.0, 1, 0))
    add_c(cl_coin, b.add_layout_element(cl_coin["go"], min_w=48, min_h=48, pref_w=48, pref_h=48, flex_w=0, flex_h=0))

    cl_txt = make("Txt_Claim", cl_hlg_n["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (410, 60))
    link(cl_hlg_n, cl_txt)
    add_c(cl_txt, b.add_canvas_renderer(cl_txt["go"]), "222")
    txt_claim = add_c(cl_txt, b.add_tmp(cl_txt["go"], "NHAN QUA HOM NAY", 34, 24, 34, WHITE, True, 2, 512, 0))
    add_c(cl_txt, b.add_layout_element(cl_txt["go"], min_w=-1, min_h=52, pref_w=-1, pref_h=58, flex_w=0, flex_h=0))

    # Top-Right Bamboo Corner Circular Red Close Button (sibling of ContentRoot under PopupBox)
    btn_close_n = make("Btn_Close", box["rt"], 1, (1, 1), (1, 1), (-48, -48), (86, 86))
    link(box, btn_close_n)
    add_c(btn_close_n, b.add_canvas_renderer(btn_close_n["go"]), "222")
    close_img = add_c(btn_close_n, b.add_image(btn_close_n["go"], SPR_BTN_CIRCLE_RED, WHITE, 0, 1.0, 1, 1))
    btn_close = add_c(btn_close_n, b.add_button(btn_close_n["go"], close_img, 1, 1))
    add_c(btn_close_n, b.add_punch(btn_close_n["go"], 1.06, 0.90, 18))

    ic_close_n = make("Icon_Close", btn_close_n["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (42, 42))
    link(btn_close_n, ic_close_n)
    add_c(ic_close_n, b.add_canvas_renderer(ic_close_n["go"]), "222")
    add_c(ic_close_n, b.add_image(ic_close_n["go"], SPR_ICON_CLOSE, WHITE, 0, 1.0, 1, 0))

    # Toast inside PopupBox bottom (wide + wrapped so Streak Shield tip reads crisply)
    toast_n = make("ToastBanner", box["rt"], 0, (0.5, 0), (0.5, 0), (0, 20), (740, 78), (0.5, 0))
    link(box, toast_n)
    add_c(toast_n, b.add_canvas_renderer(toast_n["go"]), "222")
    add_c(toast_n, b.add_image(toast_n["go"], SPR_ROUNDED_RECT, (0.176, 0.129, 0.094, 0.95), 1, 1.8, 0, 0))
    toast_txt_n = make("Txt_Toast", toast_n["rt"], 1, (0, 0), (1, 1), (0, 0), (-26, -10))
    link(toast_n, toast_txt_n)
    add_c(toast_txt_n, b.add_canvas_renderer(toast_txt_n["go"]), "222")
    txt_toast = add_c(toast_txt_n, b.add_tmp(toast_txt_n["go"], "", 25, 18, 25, WHITE, True, 2, 512, 1, -4))

    slots_yaml = "\n".join(f"  - {{fileID: {sid}}}" for sid in slot_ids)
    b.add(
        f"""--- !u!114 &{popup_id}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {root['go']}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_DAILY_POPUP}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  canvasGroup: {{fileID: {root_cg}}}
  boxRt: {{fileID: {box['rt']}}}
  btnClose: {{fileID: {btn_close}}}
  txtTitle: {{fileID: {txt_title}}}
  txtWeekBadge: {{fileID: {txt_week_badge}}}
  btnFreezeBadge: {{fileID: {btn_freeze_badge}}}
  txtFreezeBadge: {{fileID: {txt_freeze_badge}}}
  txtDateRange: {{fileID: {txt_date_range}}}
  bannerFreezeSaved: {{fileID: {ban_freeze['go']}}}
  txtFreezeSaved: {{fileID: {txt_freeze_saved}}}
  bannerMissedPrompt: {{fileID: {ban_missed['go']}}}
  txtMissedPrompt: {{fileID: {txt_missed_prompt}}}
  btnRecover: {{fileID: {btn_recover}}}
  imgRecover: {{fileID: {img_recover}}}
  txtRecover: {{fileID: {txt_recover}}}
  btnRestart: {{fileID: {btn_restart}}}
  txtRestart: {{fileID: {txt_restart}}}
  bannerTampered: {{fileID: {ban_tamp['go']}}}
  txtTampered: {{fileID: {txt_tampered}}}
  daySlots:
{slots_yaml}
  txtTotalLogins: {{fileID: {txt_total_logins}}}
  txtMilestoneNext: {{fileID: {txt_milestone_next}}}
  milestoneFillRt: {{fileID: {fill_bar['rt']}}}
  claimRowObj: {{fileID: {claim_row['go']}}}
  btnClaim: {{fileID: {btn_claim}}}
  imgClaim: {{fileID: {img_claim}}}
  imgClaimCoin: {{fileID: {img_claim_coin}}}
  txtClaim: {{fileID: {txt_claim}}}
  toastGo: {{fileID: {toast_n['go']}}}
  txtToast: {{fileID: {txt_toast}}}
  sprBtnGreen: {{fileID: 21300000, guid: {SPR_BTN_GREEN}, type: 3}}
  sprBtnCream: {{fileID: 21300000, guid: {SPR_BTN_CREAM}, type: 3}}
  sprIconCoin: {{fileID: 21300000, guid: {SPR_ICON_COIN}, type: 3}}
  sprIconFreeze: {{fileID: 21300000, guid: {SPR_ICON_FREEZE}, type: 3}}
  sprIconLotus: {{fileID: 21300000, guid: {SPR_ICON_LOTUS}, type: 3}}
  sprIconChest: {{fileID: 21300000, guid: {SPR_ICON_CHEST}, type: 3}}
  sprIconCheck: {{fileID: 21300000, guid: {SPR_ICON_CHECK}, type: 3}}"""
    )

    header_b = YamlBuilder(999999)
    header_b.flush_nodes(nodes)
    full_yaml = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n" + "\n".join(_sort_yaml_blocks_by_file_id(header_b.blocks + b.blocks)) + "\n"
    _assert_no_blank_lines("Panel_DailyRewards.prefab", full_yaml)
    out_path = ROOT / "Assets/_Game/Prefabs/UI/Panel_DailyRewards.prefab"
    out_path.write_text(full_yaml, encoding="utf-8")
    write_prefab_meta(out_path, GUID_DAILY_PREFAB)
    return root["go"], root["rt"], popup_id


# ---------------------------------------------------------------------------
# 3. Assets/Scenes/Shop.unity
# ---------------------------------------------------------------------------
def build_shop_scene(card_view_file_id: int) -> None:
    b = YamlBuilder(100020001)
    nodes = []

    def make(name, parent=0, active=1, amin=(0.5, 0.5), amax=(0.5, 0.5), pos=(0, 0), size=(100, 100), piv=(0.5, 0.5)):
        n = b.emit_node(name, parent, active, amin, amax, pos, size, piv)
        nodes.append(n)
        return n

    def add_c(n, cid, kind="114"):
        n["components"].append((kind, cid))
        return cid

    CANVAS_RT = 100004002
    SAFEAREA_RT = 100005002
    RADIO_SAFE_RT = 100006002

    # Bottom CatalogDock directly under ShopCanvas so parchment bleeds behind mobile gesture bar cleanly
    dock = make("CatalogDock", CANVAS_RT, 1, (0, 0), (1, 0.54), (0, 0), (0, 0))
    add_c(dock, b.add_canvas_renderer(dock["go"]), "222")
    add_c(dock, b.add_image(dock["go"], None, (0.985, 0.96, 0.895, 0.988), 0, 1.0, 0, 1))

    div = make("TopDivider", dock["rt"], 1, (0, 1), (1, 1), (0, 0), (0, 6), (0.5, 1))
    link(dock, div)
    add_c(div, b.add_canvas_renderer(div["go"]), "222")
    add_c(div, b.add_image(div["go"], None, (0.43, 0.30, 0.18, 1.0), 0, 1.0, 0, 0))

    # ScrollView BEFORE DockHeaderBg & TabsBar so tabs always render strictly on top of scroll viewport
    scroll_n = make("CatalogScroll", dock["rt"], 1, (0, 0), (1, 1), (0, -57), (-28, -130))
    link(dock, scroll_n)
    add_c(scroll_n, b.add_canvas_renderer(scroll_n["go"]), "222")
    add_c(scroll_n, b.add_image(scroll_n["go"], None, (0, 0, 0, 0.001), 0, 1.0, 0, 1))

    vp_n = make("Viewport", scroll_n["rt"], 1, (0, 0), (1, 1), (0, 0), (0, 0))
    link(scroll_n, vp_n)
    add_c(vp_n, b.add_rectmask(vp_n["go"]))

    grid_n = make("Content", vp_n["rt"], 1, (0, 1), (1, 1), (0, 0), (0, 680), (0.5, 1))
    link(vp_n, grid_n)
    add_c(grid_n, b.add_glg(grid_n["go"], cell=(472, 316), spacing=(24, 20), constraint_count=2, alignment=1, pad=(8, 8, 8, 36)))
    add_c(grid_n, b.add_csf(grid_n["go"], h_fit=0, v_fit=2))
    scroll_id = add_c(scroll_n, b.add_scrollrect(scroll_n["go"], grid_n["rt"], vp_n["rt"]))

    # Opaque header backdrop above CatalogScroll (defense-in-depth visual shield behind TabsBar)
    hdr_bg = make("DockHeaderBg", dock["rt"], 1, (0, 1), (1, 1), (0, -6), (0, 114), (0.5, 1))
    link(dock, hdr_bg)
    add_c(hdr_bg, b.add_canvas_renderer(hdr_bg["go"]), "222")
    add_c(hdr_bg, b.add_image(hdr_bg["go"], None, (0.985, 0.96, 0.895, 1.0), 0, 1.0, 0, 0))

    # TabsBar
    tabs_bar = make("TabsBar", dock["rt"], 1, (0, 1), (1, 1), (0, -20), (-36, 88), (0.5, 1))
    link(dock, tabs_bar)
    add_c(tabs_bar, b.add_hlg(tabs_bar["go"], spacing=12, alignment=4, pad=(0, 0, 0, 0), ctrl_w=1, ctrl_h=1, exp_w=1, exp_h=1))

    tab_specs = [
        ("Tab_River", "Dong Song", SPR_BTN_GREEN, WHITE),
        ("Tab_Boat", "Ghe Thuyen", SPR_BTN_CREAM, INK_DARK),
        ("Tab_Prop", "Cay Beo", SPR_BTN_CREAM, INK_DARK),
        ("Tab_Vfx", "Hieu Ung", SPR_BTN_CREAM, INK_DARK),
    ]
    tab_btns, tab_imgs, tab_txts = [], [], []
    for t_name, t_label, t_spr, t_col in tab_specs:
        tn = make(t_name, tabs_bar["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (220, 88))
        link(tabs_bar, tn)
        add_c(tn, b.add_canvas_renderer(tn["go"]), "222")
        ti = add_c(tn, b.add_image(tn["go"], t_spr, WHITE, 1, 1.56, 0, 1))
        tb = add_c(tn, b.add_button(tn["go"], ti, 1, 1))
        add_c(tn, b.add_punch(tn["go"], 1.03, 0.94, 18))
        tt_n = make("Txt_Label", tn["rt"], 1, (0, 0), (1, 1), (0, 0), (-16, -6))
        link(tn, tt_n)
        add_c(tt_n, b.add_canvas_renderer(tt_n["go"]), "222")
        tt = add_c(tt_n, b.add_tmp(tt_n["go"], t_label, 25, 18, 25, t_col, True, 2, 512, 0))
        tab_btns.append(tb)
        tab_imgs.append(ti)
        tab_txts.append(tt)

    # Stage Overlay Strip floating right above CatalogDock
    prev_badge = make("PreviewBadge", dock["rt"], 1, (0, 1), (0, 1), (22, 14), (560, 68), (0, 0))
    link(dock, prev_badge)
    add_c(prev_badge, b.add_canvas_renderer(prev_badge["go"]), "222")
    add_c(prev_badge, b.add_image(prev_badge["go"], SPR_BTN_CREAM, (1.0, 0.985, 0.93, 0.95), 1, 2.0, 0, 0))
    prev_lbl_n = make("Txt_PreviewLabel", prev_badge["rt"], 1, (0, 0), (1, 1), (0, 0), (-36, -8))
    link(prev_badge, prev_lbl_n)
    add_c(prev_lbl_n, b.add_canvas_renderer(prev_lbl_n["go"]), "222")
    txt_preview_label = add_c(prev_lbl_n, b.add_tmp(prev_lbl_n["go"], "Xem thu:", 25, 18, 25, INK_DARK, True, 1, 512, 0))

    tide_btn_n = make("Btn_ToggleTide", dock["rt"], 1, (1, 1), (1, 1), (-22, 14), (336, 68), (1, 0))
    link(dock, tide_btn_n)
    add_c(tide_btn_n, b.add_canvas_renderer(tide_btn_n["go"]), "222")
    tide_img = add_c(tide_btn_n, b.add_image(tide_btn_n["go"], SPR_BTN_CREAM, WHITE, 1, 2.0, 0, 1))
    btn_toggle_tide = add_c(tide_btn_n, b.add_button(tide_btn_n["go"], tide_img, 1, 1))
    add_c(tide_btn_n, b.add_punch(tide_btn_n["go"], 1.03, 0.93, 18))

    tide_row = make("TideContent", tide_btn_n["rt"], 1, (0, 0), (1, 1), (0, 0), (-24, 0))
    link(tide_btn_n, tide_row)
    add_c(tide_row, b.add_hlg(tide_row["go"], spacing=10, alignment=4, pad=(0, 0, 0, 0), ctrl_w=1, ctrl_h=1, exp_w=0, exp_h=0))
    tide_ic = make("Icon_Tide", tide_row["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (38, 38))
    link(tide_row, tide_ic)
    add_c(tide_ic, b.add_canvas_renderer(tide_ic["go"]), "222")
    add_c(tide_ic, b.add_image(tide_ic["go"], SPR_ICON_TIDE, WHITE, 0, 1.0, 1, 0))
    add_c(tide_ic, b.add_layout_element(tide_ic["go"], min_w=38, min_h=38, pref_w=38, pref_h=38, flex_w=0, flex_h=0))
    tide_txt_n = make("Txt_TideToggle", tide_row["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (220, 44))
    link(tide_row, tide_txt_n)
    add_c(tide_txt_n, b.add_canvas_renderer(tide_txt_n["go"]), "222")
    txt_tide_toggle = add_c(tide_txt_n, b.add_tmp(tide_txt_n["go"], "Con Nuoc Lon", 25, 18, 25, INK_DARK, True, 2, 512, 0))
    add_c(tide_txt_n, b.add_layout_element(tide_txt_n["go"], min_w=-1, min_h=40, pref_w=-1, pref_h=44, flex_w=0, flex_h=0))

    # TopBar + Toast under SafeArea
    top_bar = make("TopBar", SAFEAREA_RT, 1, (0, 1), (1, 1), (0, -14), (-32, 98), (0.5, 1))
    add_c(top_bar, b.add_canvas_renderer(top_bar["go"]), "222")

    btn_back_n = make("Btn_Back", top_bar["rt"], 1, (0, 0.5), (0, 0.5), (50, 0), (92, 92))
    link(top_bar, btn_back_n)
    add_c(btn_back_n, b.add_canvas_renderer(btn_back_n["go"]), "222")
    back_img = add_c(btn_back_n, b.add_image(btn_back_n["go"], SPR_BTN_HUD_SLOT, WHITE, 0, 1.0, 1, 1))
    btn_back = add_c(btn_back_n, b.add_button(btn_back_n["go"], back_img, 1, 1))
    add_c(btn_back_n, b.add_punch(btn_back_n["go"], 1.05, 0.90, 18))
    home_ic = make("Icon_Home", btn_back_n["rt"], 1, (0.5, 0.5), (0.5, 0.5), (0, 0), (50, 50))
    link(btn_back_n, home_ic)
    add_c(home_ic, b.add_canvas_renderer(home_ic["go"]), "222")
    add_c(home_ic, b.add_image(home_ic["go"], SPR_ICON_HOME, WHITE, 0, 1.0, 1, 0))

    title_bar = make("Header_Title", top_bar["rt"], 1, (0.5, 0.5), (0.5, 0.5), (-108, 0), (512, 86))
    link(top_bar, title_bar)
    add_c(title_bar, b.add_canvas_renderer(title_bar["go"]), "222")
    add_c(title_bar, b.add_image(title_bar["go"], SPR_HEADER_BAMBOO, WHITE, 1, 2.8, 0, 0))
    title_t_n = make("Txt_Title", title_bar["rt"], 1, (0, 0), (1, 1), (0, 0), (-98, -14))
    link(title_bar, title_t_n)
    add_c(title_t_n, b.add_canvas_renderer(title_t_n["go"]), "222")
    txt_title = add_c(title_t_n, b.add_tmp(title_t_n["go"], "CHO NOI THU CONG", 34, 22, 34, INK_DARK, True, 2, 512, 0))

    coin_panel = make("Panel_ShopCoins", top_bar["rt"], 1, (1, 0.5), (1, 0.5), (-158, 0), (308, 94))
    link(top_bar, coin_panel)
    add_c(coin_panel, b.add_canvas_renderer(coin_panel["go"]), "222")
    add_c(coin_panel, b.add_image(coin_panel["go"], SPR_HEADER_BAMBOO, (1.0, 0.985, 0.94, 1.0), 1, 2.6, 0, 0))
    coin_ic = make("Icon_ShopCoin", coin_panel["rt"], 1, (0, 0.5), (0, 0.5), (60, 0), (54, 54))
    link(coin_panel, coin_ic)
    add_c(coin_ic, b.add_canvas_renderer(coin_ic["go"]), "222")
    add_c(coin_ic, b.add_image(coin_ic["go"], SPR_ICON_COIN, WHITE, 0, 1.0, 1, 0))
    coin_txt_n = make("Txt_Coins", coin_panel["rt"], 1, (0, 0), (1, 1), (28, 0), (-128, -20))
    link(coin_panel, coin_txt_n)
    add_c(coin_txt_n, b.add_canvas_renderer(coin_txt_n["go"]), "222")
    txt_coins = add_c(coin_txt_n, b.add_tmp(coin_txt_n["go"], "0", 40, 22, 40, INK_DARK, True, 2, 512, 0))

    toast_n = make("ToastBanner", SAFEAREA_RT, 0, (0.5, 0), (0.5, 0), (0, 42), (720, 74), (0.5, 0))
    add_c(toast_n, b.add_canvas_renderer(toast_n["go"]), "222")
    toast_cg = add_c(toast_n, b.add_canvas_group(toast_n["go"], 0.0, 0, 0), "225")
    add_c(toast_n, b.add_image(toast_n["go"], SPR_ROUNDED_RECT, (0.176, 0.129, 0.094, 0.95), 1, 1.8, 0, 0))
    toast_txt_n = make("Txt_Toast", toast_n["rt"], 1, (0, 0), (1, 1), (0, 0), (-32, -10))
    link(toast_n, toast_txt_n)
    add_c(toast_txt_n, b.add_canvas_renderer(toast_txt_n["go"]), "222")
    txt_toast = add_c(toast_txt_n, b.add_tmp(toast_txt_n["go"], "", 26, 18, 26, WHITE, True, 2, 512, 0))

    # Preserve base Shop.unity cleanly & make re-runs idempotent
    shop_path = ROOT / "Assets/Scenes/Shop.unity"
    orig = shop_path.read_text(encoding="utf-8")

    # Strip any prior 100020xxx blocks before SceneRoots
    orig = re.sub(
        r"--- !u![0-9]+ &10002[0-9]+.*?(?=--- !u!1660057539 &9223372036854775807)",
        "",
        orig,
        flags=re.DOTALL,
    )

    # Update Main Camera orthographic size + ShopPreviewStage fields + ShopCanvas child ordering (idempotent)
    orig = re.sub(r"orthographic size: [0-9.]+", "orthographic size: 2.95", orig, count=1)
    orig = re.sub(r"stageOrthoSize: [0-9.]+", "stageOrthoSize: 2.95", orig, count=1)
    orig = re.sub(r"bottomOverlayFrac: [0-9.]+", "bottomOverlayFrac: 0.54", orig, count=1)
    orig = re.sub(r"topBarFrac: [0-9.]+", "topBarFrac: 0.085", orig, count=1)

    # Normalize ShopCanvas & SafeArea m_Children idempotently with zero blank lines
    orig = re.sub(
        r"(--- !u!224 &100004002.*?m_Children:\n)(?:  - \{fileID: [0-9]+\}\n)+\n*",
        f"\\1  - {{fileID: {dock['rt']}}}\n  - {{fileID: {SAFEAREA_RT}}}\n  - {{fileID: {RADIO_SAFE_RT}}}\n",
        orig,
        count=1,
        flags=re.DOTALL,
    )
    orig = re.sub(
        r"(--- !u!224 &100005002.*?)(?:m_Children: \[\]\n|m_Children:\n(?:  - \{fileID: [0-9]+\}\n)+)\n*",
        f"\\1m_Children:\n  - {{fileID: {top_bar['rt']}}}\n  - {{fileID: {toast_n['rt']}}}\n",
        orig,
        count=1,
        flags=re.DOTALL,
    )

    # Replace ShopSceneController block
    ctrl_pattern = re.compile(
        r"--- !u!114 &100004006\nMonoBehaviour:.*?(?=\n--- !u!)",
        re.DOTALL,
    )
    tab_btns_y = "\n".join(f"  - {{fileID: {x}}}" for x in tab_btns)
    tab_imgs_y = "\n".join(f"  - {{fileID: {x}}}" for x in tab_imgs)
    tab_txts_y = "\n".join(f"  - {{fileID: {x}}}" for x in tab_txts)
    icons_y = "\n".join(
        f"  - itemId: {iid}\n    icon: {{fileID: 21300000, guid: {iguid}, type: 3}}"
        for iid, iguid in SHOP_ITEM_ICONS
    )
    new_ctrl = f"""--- !u!114 &100004006
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 100004001}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_SHOP_CTRL}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  previewStage: {{fileID: 100003003}}
  radioWheel: {{fileID: 100007002}}
  mainMenuSceneName: MainMenu
  btnBack: {{fileID: {btn_back}}}
  txtTitle: {{fileID: {txt_title}}}
  txtCoins: {{fileID: {txt_coins}}}
  txtPreviewLabel: {{fileID: {txt_preview_label}}}
  btnToggleTide: {{fileID: {btn_toggle_tide}}}
  txtTideToggle: {{fileID: {txt_tide_toggle}}}
  tabButtons:
{tab_btns_y}
  tabImages:
{tab_imgs_y}
  tabTexts:
{tab_txts_y}
  scrollRect: {{fileID: {scroll_id}}}
  gridContent: {{fileID: {grid_n['rt']}}}
  cardPrefab: {{fileID: {card_view_file_id}, guid: {GUID_CARD_PREFAB}, type: 3}}
  toastGo: {{fileID: {toast_n['go']}}}
  toastGroup: {{fileID: {toast_cg}}}
  txtToast: {{fileID: {txt_toast}}}
  sprBtnGreen: {{fileID: 21300000, guid: {SPR_BTN_GREEN}, type: 3}}
  sprBtnAmber: {{fileID: 21300000, guid: {SPR_BTN_AMBER}, type: 3}}
  sprBtnCream: {{fileID: 21300000, guid: {SPR_BTN_CREAM}, type: 3}}
  sprIconCoin: {{fileID: 21300000, guid: {SPR_ICON_COIN}, type: 3}}
  sprIconCheck: {{fileID: 21300000, guid: {SPR_ICON_CHECK}, type: 3}}
  sprIconFallback: {{fileID: 21300000, guid: {SPR_ICON_COIN}, type: 3}}
  itemIcons:
{icons_y}"""

    orig, count = ctrl_pattern.subn(new_ctrl, orig, count=1)
    assert count == 1, "Failed to update ShopSceneController in Shop.unity"

    # Also update RadioWheel anchor offset cleanly on 100007001 (-200 so it clears taller TopBar)
    orig = orig.replace("value: -196\n      objectReference: {fileID: 0}", "value: -200\n      objectReference: {fileID: 0}")

    header_b = YamlBuilder(999999)
    header_b.flush_nodes(nodes)
    injected = "\n".join(_sort_yaml_blocks_by_file_id(header_b.blocks + b.blocks)) + "\n"
    orig = orig.replace("--- !u!1660057539 &9223372036854775807", injected + "--- !u!1660057539 &9223372036854775807", 1)
    _assert_no_blank_lines("Shop.unity", orig)
    shop_path.write_text(orig, encoding="utf-8")


# ---------------------------------------------------------------------------
# 3B. CoinFly_Overlay.prefab (Reusable Coin Burst Pool)
# ---------------------------------------------------------------------------
def build_coin_fly_overlay_prefab():
    b = YamlBuilder(830001001)
    nodes = []

    def make(name, parent=0, active=1, amin=(0.5, 0.5), amax=(0.5, 0.5), pos=(0, 0), size=(100, 100), piv=(0.5, 0.5)):
        n = b.emit_node(name, parent, active, amin, amax, pos, size, piv)
        nodes.append(n)
        return n

    def add_c(n, cid, kind="114"):
        n["components"].append((kind, cid))
        return cid

    root = make("CoinFly_Overlay", 0, 1, (0, 0), (1, 1), (0, 0), (0, 0))
    ctrl_id = b.alloc()
    add_c(root, ctrl_id)

    glow_n = make("ArrivalGlow", root["rt"], 0, (0.5, 0.5), (0.5, 0.5), (0, 0), (96, 96))
    link(root, glow_n)
    add_c(glow_n, b.add_canvas_renderer(glow_n["go"]), "222")
    glow_img = add_c(glow_n, b.add_image(glow_n["go"], SPR_ROUNDED_RECT, (1.0, 0.878, 0.302, 0.72), 1, 2.0, 0, 0))

    coin_rts = []
    for i in range(12):
        cn = make(f"Coin_{i}", root["rt"], 0, (0.5, 0.5), (0.5, 0.5), (0, 0), (56, 56))
        link(root, cn)
        add_c(cn, b.add_canvas_renderer(cn["go"]), "222")
        add_c(cn, b.add_image(cn["go"], SPR_ICON_COIN, WHITE, 0, 1.0, 1, 0))
        coin_rts.append(cn["rt"])

    gain_n = make("Txt_FloatingGain", root["rt"], 0, (0.5, 0.5), (0.5, 0.5), (0, 0), (260, 68))
    link(root, gain_n)
    add_c(gain_n, b.add_canvas_renderer(gain_n["go"]), "222")
    txt_gain = add_c(gain_n, b.add_tmp(gain_n["go"], "+100", 46, 30, 46, (1.0, 0.878, 0.302, 1.0), True, 2, 512, 0))

    pool_yaml = "\n".join(f"  - {{fileID: {rt}}}" for rt in coin_rts)
    b.add(
        f"""--- !u!114 &{ctrl_id}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {root['go']}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_COIN_FLY_SCRIPT}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  coinPool:
{pool_yaml}
  arrivalGlowRt: {{fileID: {glow_n['rt']}}}
  arrivalGlowImg: {{fileID: {glow_img}}}
  floatingGainRt: {{fileID: {gain_n['rt']}}}
  txtFloatingGain: {{fileID: {txt_gain}}}"""
    )

    header_b = YamlBuilder(999999)
    header_b.flush_nodes(nodes)
    full_yaml = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n" + "\n".join(_sort_yaml_blocks_by_file_id(header_b.blocks + b.blocks)) + "\n"
    _assert_no_blank_lines("CoinFly_Overlay.prefab", full_yaml)
    out_path = ROOT / "Assets/_Game/Prefabs/UI/CoinFly_Overlay.prefab"
    out_path.write_text(full_yaml, encoding="utf-8")
    write_prefab_meta(out_path, GUID_COIN_FLY_PREFAB)
    return root["go"], root["rt"], ctrl_id


def make_full_stretch_prefab_inst_yaml(inst_id: int, comp_id: int, rt_id: int, parent_rt: int, target_rt: int, target_go: int, target_ctrl: int, name: str, prefab_guid: str, script_guid: str, active: int = 1) -> str:
    return f"""--- !u!1001 &{inst_id}
PrefabInstance:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_Modification:
    serializedVersion: 3
    m_TransformParent: {{fileID: {parent_rt}}}
    m_Modifications:
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_Pivot.x
      value: 0.5
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_Pivot.y
      value: 0.5
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_AnchorMax.x
      value: 1
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_AnchorMax.y
      value: 1
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_AnchorMin.x
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_AnchorMin.y
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_SizeDelta.x
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_SizeDelta.y
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_LocalPosition.x
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_LocalPosition.y
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_LocalPosition.z
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_LocalRotation.w
      value: 1
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_LocalRotation.x
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_LocalRotation.y
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_LocalRotation.z
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_AnchoredPosition.x
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_AnchoredPosition.y
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_LocalEulerAnglesHint.x
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_LocalEulerAnglesHint.y
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_LocalEulerAnglesHint.z
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_go}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_Name
      value: {name}
      objectReference: {{fileID: 0}}
    - target: {{fileID: {target_go}, guid: {prefab_guid}, type: 3}}
      propertyPath: m_IsActive
      value: {active}
      objectReference: {{fileID: 0}}
    m_RemovedComponents: []
    m_RemovedGameObjects: []
    m_AddedGameObjects: []
    m_AddedComponents: []
  m_SourcePrefab: {{fileID: 100100000, guid: {prefab_guid}, type: 3}}
--- !u!114 &{comp_id} stripped
MonoBehaviour:
  m_CorrespondingSourceObject: {{fileID: {target_ctrl}, guid: {prefab_guid}, type: 3}}
  m_PrefabInstance: {{fileID: {inst_id}}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 0}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {script_guid}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
--- !u!224 &{rt_id} stripped
RectTransform:
  m_CorrespondingSourceObject: {{fileID: {target_rt}, guid: {prefab_guid}, type: 3}}
  m_PrefabInstance: {{fileID: {inst_id}}}
  m_PrefabAsset: {{fileID: 0}}
"""


# ---------------------------------------------------------------------------
# 4. Assets/Scenes/MainMenu.unity
# ---------------------------------------------------------------------------
def update_mainmenu_scene(daily_root_go: int, daily_root_rt: int, daily_popup_comp: int, fly_go: int, fly_rt: int, fly_ctrl: int) -> None:
    mm_path = ROOT / "Assets/Scenes/MainMenu.unity"
    txt = mm_path.read_text(encoding="utf-8")

    # A. Lower Logo_Game slightly (-340 -> -366) to clear enlarged coin pill
    txt = txt.replace(
        "  m_GameObject: {fileID: 1567394306}\n  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_LocalPosition: {x: 0, y: 0, z: 0}\n  m_LocalScale: {x: 1, y: 1, z: 1}\n  m_ConstrainProportionsScale: 0\n  m_Children: []\n  m_Father: {fileID: 127165680}\n  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}\n  m_AnchorMin: {x: 0.5, y: 1}\n  m_AnchorMax: {x: 0.5, y: 1}\n  m_AnchoredPosition: {x: 0, y: -340}",
        "  m_GameObject: {fileID: 1567394306}\n  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_LocalPosition: {x: 0, y: 0, z: 0}\n  m_LocalScale: {x: 1, y: 1, z: 1}\n  m_ConstrainProportionsScale: 0\n  m_Children: []\n  m_Father: {fileID: 127165680}\n  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}\n  m_AnchorMin: {x: 0.5, y: 1}\n  m_AnchorMax: {x: 0.5, y: 1}\n  m_AnchoredPosition: {x: 0, y: -366}",
        1,
    )

    # B. Enlarge Panel_CoinCounter (320x98), Icon_Coin (56x56 with icon_coin.png), Txt_CoinBalance (42pt Bold)
    txt = txt.replace(
        "  m_GameObject: {fileID: 2100001001}\n  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_LocalPosition: {x: 0, y: 0, z: 0}\n  m_LocalScale: {x: 1, y: 1, z: 1}\n  m_ConstrainProportionsScale: 0\n  m_Children:\n  - {fileID: 2100001006}\n  - {fileID: 2100001010}\n  m_Father: {fileID: 127165680}\n  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}\n  m_AnchorMin: {x: 0, y: 1}\n  m_AnchorMax: {x: 0, y: 1}\n  m_AnchoredPosition: {x: 154, y: -56}\n  m_SizeDelta: {x: 248, y: 84}",
        "  m_GameObject: {fileID: 2100001001}\n  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_LocalPosition: {x: 0, y: 0, z: 0}\n  m_LocalScale: {x: 1, y: 1, z: 1}\n  m_ConstrainProportionsScale: 0\n  m_Children:\n  - {fileID: 2100001006}\n  - {fileID: 2100001010}\n  m_Father: {fileID: 127165680}\n  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}\n  m_AnchorMin: {x: 0, y: 1}\n  m_AnchorMax: {x: 0, y: 1}\n  m_AnchoredPosition: {x: 186, y: -62}\n  m_SizeDelta: {x: 320, y: 98}",
        1,
    )
    txt = txt.replace(
        "  m_GameObject: {fileID: 2100001001}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n  m_Script: {fileID: 11500000, guid: fe87c0e1cc204ed48ad3b37840f39efc, type: 3}\n  m_Name: \n  m_EditorClassIdentifier: \n  m_Material: {fileID: 0}\n  m_Color: {r: 1, g: 1, b: 1, a: 1}\n  m_RaycastTarget: 1\n  m_RaycastPadding: {x: 0, y: 0, z: 0, w: 0}\n  m_Maskable: 1\n  m_OnCullStateChanged:\n    m_PersistentCalls:\n      m_Calls: []\n  m_Sprite: {fileID: 21300000, guid: 45daea6d770a1954c920b38d97d6e9c3, type: 3}\n  m_Type: 1\n  m_PreserveAspect: 0\n  m_FillCenter: 1\n  m_FillMethod: 4\n  m_FillAmount: 1\n  m_FillClockwise: 1\n  m_FillOrigin: 0\n  m_UseSpriteMesh: 0\n  m_PixelsPerUnitMultiplier: 2.8",
        "  m_GameObject: {fileID: 2100001001}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n  m_Script: {fileID: 11500000, guid: fe87c0e1cc204ed48ad3b37840f39efc, type: 3}\n  m_Name: \n  m_EditorClassIdentifier: \n  m_Material: {fileID: 0}\n  m_Color: {r: 1, g: 1, b: 1, a: 1}\n  m_RaycastTarget: 1\n  m_RaycastPadding: {x: 0, y: 0, z: 0, w: 0}\n  m_Maskable: 1\n  m_OnCullStateChanged:\n    m_PersistentCalls:\n      m_Calls: []\n  m_Sprite: {fileID: 21300000, guid: 45daea6d770a1954c920b38d97d6e9c3, type: 3}\n  m_Type: 1\n  m_PreserveAspect: 0\n  m_FillCenter: 1\n  m_FillMethod: 4\n  m_FillAmount: 1\n  m_FillClockwise: 1\n  m_FillOrigin: 0\n  m_UseSpriteMesh: 0\n  m_PixelsPerUnitMultiplier: 2.5",
        1,
    )
    txt = txt.replace(
        "  m_GameObject: {fileID: 2100001007}\n  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_LocalPosition: {x: 0, y: 0, z: 0}\n  m_LocalScale: {x: 1, y: 1, z: 1}\n  m_ConstrainProportionsScale: 0\n  m_Children: []\n  m_Father: {fileID: 2100001002}\n  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}\n  m_AnchorMin: {x: 0, y: 0.5}\n  m_AnchorMax: {x: 0, y: 0.5}\n  m_AnchoredPosition: {x: 58, y: 0}\n  m_SizeDelta: {x: 34, y: 34}",
        "  m_GameObject: {fileID: 2100001007}\n  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_LocalPosition: {x: 0, y: 0, z: 0}\n  m_LocalScale: {x: 1, y: 1, z: 1}\n  m_ConstrainProportionsScale: 0\n  m_Children: []\n  m_Father: {fileID: 2100001002}\n  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}\n  m_AnchorMin: {x: 0, y: 0.5}\n  m_AnchorMax: {x: 0, y: 0.5}\n  m_AnchoredPosition: {x: 64, y: 0}\n  m_SizeDelta: {x: 56, y: 56}",
        1,
    )
    txt = txt.replace(
        f"""  m_GameObject: {{fileID: 2100001007}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_IMAGE}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_Material: {{fileID: 0}}
  m_Color: {{r: 0.961, g: 0.737, b: 0.141, a: 1}}
  m_RaycastTarget: 0
  m_RaycastPadding: {{x: 0, y: 0, z: 0, w: 0}}
  m_Maskable: 1
  m_OnCullStateChanged:
    m_PersistentCalls:
      m_Calls: []
  m_Sprite: {{fileID: 21300000, guid: {SPR_ROUNDED_RECT}, type: 3}}
  m_Type: 1
  m_PreserveAspect: 1
  m_FillCenter: 1
  m_FillMethod: 4
  m_FillAmount: 1
  m_FillClockwise: 1
  m_FillOrigin: 0
  m_UseSpriteMesh: 0
  m_PixelsPerUnitMultiplier: 1""",
        f"""  m_GameObject: {{fileID: 2100001007}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {GUID_IMAGE}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_Material: {{fileID: 0}}
  m_Color: {{r: 1, g: 1, b: 1, a: 1}}
  m_RaycastTarget: 0
  m_RaycastPadding: {{x: 0, y: 0, z: 0, w: 0}}
  m_Maskable: 1
  m_OnCullStateChanged:
    m_PersistentCalls:
      m_Calls: []
  m_Sprite: {{fileID: 21300000, guid: {SPR_ICON_COIN}, type: 3}}
  m_Type: 0
  m_PreserveAspect: 1
  m_FillCenter: 1
  m_FillMethod: 4
  m_FillAmount: 1
  m_FillClockwise: 1
  m_FillOrigin: 0
  m_UseSpriteMesh: 0
  m_PixelsPerUnitMultiplier: 1""",
        1,
    )
    txt = txt.replace(
        "  m_GameObject: {fileID: 2100001011}\n  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_LocalPosition: {x: 0, y: 0, z: 0}\n  m_LocalScale: {x: 1, y: 1, z: 1}\n  m_ConstrainProportionsScale: 0\n  m_Children: []\n  m_Father: {fileID: 2100001002}\n  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}\n  m_AnchorMin: {x: 0, y: 0}\n  m_AnchorMax: {x: 1, y: 1}\n  m_AnchoredPosition: {x: 18, y: 0}\n  m_SizeDelta: {x: -116, y: -22}",
        "  m_GameObject: {fileID: 2100001011}\n  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_LocalPosition: {x: 0, y: 0, z: 0}\n  m_LocalScale: {x: 1, y: 1, z: 1}\n  m_ConstrainProportionsScale: 0\n  m_Children: []\n  m_Father: {fileID: 2100001002}\n  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}\n  m_AnchorMin: {x: 0, y: 0}\n  m_AnchorMax: {x: 1, y: 1}\n  m_AnchoredPosition: {x: 29, y: 0}\n  m_SizeDelta: {x: -134, y: -20}",
        1,
    )
    txt = txt.replace(
        "  m_fontSize: 28\n  m_fontSizeBase: 28\n  m_fontWeight: 700\n  m_enableAutoSizing: 1\n  m_fontSizeMin: 18\n  m_fontSizeMax: 28",
        "  m_fontSize: 42\n  m_fontSizeBase: 42\n  m_fontWeight: 700\n  m_enableAutoSizing: 1\n  m_fontSizeMin: 24\n  m_fontSizeMax: 42",
        1,
    )

    # C. Replace old Panel_DailyRewards / CoinFly_Overlay stripped refs idempotently
    DAILY_INST = 2100002001
    DAILY_COMP = 2100002002
    DAILY_RT = 2100002003
    FLY_INST = 2100003001
    FLY_COMP = 2100003002
    FLY_RT = 2100003003

    # Remove any prior injection if script is re-run
    txt = re.sub(
        r"--- !u!1001 &2100002001.*?--- !u!224 &2100002003.*?m_PrefabAsset: \{fileID: 0\}\n",
        "",
        txt,
        flags=re.DOTALL,
    )
    txt = re.sub(
        r"--- !u!1001 &2100003001.*?--- !u!224 &2100003003.*?m_PrefabAsset: \{fileID: 0\}\n",
        "",
        txt,
        flags=re.DOTALL,
    )
    txt = re.sub(
        r"--- !u![0-9]+ &2100004[0-9]+.*?(?=--- !u!1660057539 &9223372036854775807)",
        "",
        txt,
        flags=re.DOTALL,
    )
    txt = txt.replace("  - {fileID: 2100002003}\n", "")
    txt = txt.replace("  - {fileID: 2100003003}\n", "")
    txt = txt.replace("  - {fileID: 2100004002}\n", "")
    for fld in ["btnStreakBadge", "txtStreakBadge", "imgStreakIcon"]:
        txt = re.sub(rf"  {fld}: \{{fileID: [0-9]+\}}\n", "", txt)

    # Build Panel_StreakBadge directly under Panel_CoinCounter inside SafeArea
    sb = YamlBuilder(2100004001)
    s_nodes = []

    def s_make(name, parent=0, active=1, amin=(0.5, 0.5), amax=(0.5, 0.5), pos=(0, 0), size=(100, 100), piv=(0.5, 0.5)):
        n = sb.emit_node(name, parent, active, amin, amax, pos, size, piv)
        s_nodes.append(n)
        return n

    def s_add_c(n, cid, kind="114"):
        n["components"].append((kind, cid))
        return cid

    SAFEAREA_MM_RT = 127165680
    streak_panel = s_make("Panel_StreakBadge", SAFEAREA_MM_RT, 1, (0, 1), (0, 1), (162, -155), (272, 68), (0.5, 0.5))
    s_add_c(streak_panel, sb.add_canvas_renderer(streak_panel["go"]), "222")
    s_bg = s_add_c(streak_panel, sb.add_image(streak_panel["go"], SPR_ROUNDED_RECT, (0.831, 0.478, 0.141, 1.0), 1, 1.6, 0, 1))
    btn_streak_badge = s_add_c(streak_panel, sb.add_button(streak_panel["go"], s_bg, 1, 1))
    s_add_c(streak_panel, sb.add_punch(streak_panel["go"], 1.04, 0.94, 18))

    s_fill = s_make("Fill", streak_panel["rt"], 1, (0, 0), (1, 1), (0, 0), (-8, -8))
    link(streak_panel, s_fill)
    s_add_c(s_fill, sb.add_canvas_renderer(s_fill["go"]), "222")
    s_add_c(s_fill, sb.add_image(s_fill["go"], SPR_ROUNDED_RECT, (1.0, 0.965, 0.875, 1.0), 1, 1.8, 0, 0))

    s_ic = s_make("Icon_Streak", s_fill["rt"], 1, (0, 0.5), (0, 0.5), (34, 0), (44, 44))
    link(s_fill, s_ic)
    s_add_c(s_ic, sb.add_canvas_renderer(s_ic["go"]), "222")
    img_streak_icon = s_add_c(s_ic, sb.add_image(s_ic["go"], SPR_ICON_STREAK, WHITE, 0, 1.0, 1, 0))

    s_txt_n = s_make("Txt_StreakBadge", s_fill["rt"], 1, (0, 0), (1, 1), (26, 0), (-70, -8))
    link(s_fill, s_txt_n)
    s_add_c(s_txt_n, sb.add_canvas_renderer(s_txt_n["go"]), "222")
    txt_streak_badge = s_add_c(s_txt_n, sb.add_tmp(s_txt_n["go"], "Chuoi: 0 ngay", 26, 18, 26, (0.290, 0.145, 0.043, 1.0), True, 2, 512, 0))

    txt = txt.replace(
        "  - {fileID: 2100001002}\n  - {fileID: 2100001022}\n",
        f"  - {{fileID: 2100001002}}\n  - {{fileID: {streak_panel['rt']}}}\n  - {{fileID: 2100001022}}\n",
        1,
    )

    # Update Canvas children order cleanly (Panel_DailyRewards before SafeArea_Radio, CoinFly_Overlay last on top)
    txt = txt.replace(
        "  m_Children:\n  - {fileID: 1609657798}\n  - {fileID: 127165680}\n  - {fileID: 407221014}\n  - {fileID: 277661180}\n  - {fileID: 1153215503}",
        f"  m_Children:\n  - {{fileID: 1609657798}}\n  - {{fileID: 127165680}}\n  - {{fileID: 407221014}}\n  - {{fileID: 277661180}}\n  - {{fileID: {DAILY_RT}}}\n  - {{fileID: 1153215503}}\n  - {{fileID: {FLY_RT}}}",
        1,
    )

    # Wire coinPillRect, streak badge, dailyPopup, coinFlyVfx on MainMenuController cleanly
    txt = re.sub(r"  coinPillRect: \{fileID: [0-9]+\}\n", "", txt)
    txt = re.sub(r"  coinFlyVfx: \{fileID: [0-9]+\}\n", "", txt)
    txt = txt.replace(
        "  btnCoinPill: {fileID: 2100001004}\n",
        "  btnCoinPill: {fileID: 2100001004}\n  coinPillRect: {fileID: 2100001002}\n",
        1,
    )
    txt = txt.replace(
        "  txtCoinBalance: {fileID: 2100001009}\n",
        f"  txtCoinBalance: {{fileID: 2100001009}}\n  btnStreakBadge: {{fileID: {btn_streak_badge}}}\n  txtStreakBadge: {{fileID: {txt_streak_badge}}}\n  imgStreakIcon: {{fileID: {img_streak_icon}}}\n",
        1,
    )

    old_block_pattern = re.compile(
        r"  dailyFontAsset:.*?(?=  radioWheel:)",
        re.DOTALL,
    )
    if old_block_pattern.search(txt):
        txt = old_block_pattern.sub(f"  dailyPopup: {{fileID: {DAILY_COMP}}}\n  coinFlyVfx: {{fileID: {FLY_COMP}}}\n", txt, count=1)
    else:
        txt = re.sub(
            r"  dailyPopup: \{fileID: [0-9]+\}\n",
            f"  dailyPopup: {{fileID: {DAILY_COMP}}}\n  coinFlyVfx: {{fileID: {FLY_COMP}}}\n",
            txt,
            count=1,
        )

    # Insert Panel_StreakBadge + PrefabInstances + stripped refs right before SceneRoots
    streak_header_b = YamlBuilder(999999)
    streak_header_b.flush_nodes(s_nodes)
    streak_yaml = "\n".join(_sort_yaml_blocks_by_file_id(streak_header_b.blocks + sb.blocks)) + "\n"
    prefab_inst_yaml = (
        make_full_stretch_prefab_inst_yaml(DAILY_INST, DAILY_COMP, DAILY_RT, 604698838, daily_root_rt, daily_root_go, daily_popup_comp, "Panel_DailyRewards", GUID_DAILY_PREFAB, GUID_DAILY_POPUP, active=0)
        + make_full_stretch_prefab_inst_yaml(FLY_INST, FLY_COMP, FLY_RT, 604698838, fly_rt, fly_go, fly_ctrl, "CoinFly_Overlay", GUID_COIN_FLY_PREFAB, GUID_COIN_FLY_SCRIPT, active=1)
    )
    txt = txt.replace("--- !u!1660057539 &9223372036854775807", streak_yaml + prefab_inst_yaml + "--- !u!1660057539 &9223372036854775807", 1)
    _assert_no_blank_lines("MainMenu.unity", txt)
    mm_path.write_text(txt, encoding="utf-8")


# ---------------------------------------------------------------------------
# 5. Assets/Scenes/Gameplay.unity (Win Coin Banner & CoinFly_Overlay)
# ---------------------------------------------------------------------------
def update_gameplay_scene(fly_go: int, fly_rt: int, fly_ctrl: int) -> None:
    gp_path = ROOT / "Assets/Scenes/Gameplay.unity"
    txt = gp_path.read_text(encoding="utf-8")

    # Strip any prior 2100010xxx / 2100011xxx injections idempotently
    txt = re.sub(
        r"--- !u![0-9]+ &210001[01][0-9]+.*?(?=--- !u!1660057539 &9223372036854775807)",
        "",
        txt,
        flags=re.DOTALL,
    )
    txt = re.sub(r"  - \{fileID: 210001[01][0-9]+\}\n", "", txt)
    for fld in ["panelWinCoinBanner", "winCoinBannerGroup", "txtWinCoinAmount", "txtWinCoinSub", "winWalletPillRt", "txtWinWalletTotal", "coinFlyVfx"]:
        txt = re.sub(rf"  {fld}: \{{fileID: [0-9]+\}}\n", "", txt)

    b = YamlBuilder(2100010001)
    nodes = []

    def make(name, parent=0, active=1, amin=(0.5, 0.5), amax=(0.5, 0.5), pos=(0, 0), size=(100, 100), piv=(0.5, 0.5)):
        n = b.emit_node(name, parent, active, amin, amax, pos, size, piv)
        nodes.append(n)
        return n

    def add_c(n, cid, kind="114"):
        n["components"].append((kind, cid))
        return cid

    SAFEAREA_RT = 1484198853
    CANVAS_RT = 313937505

    banner = make("Panel_WinCoinBanner", SAFEAREA_RT, 0, (0.5, 1), (0.5, 1), (0, -184), (720, 134), (0.5, 1))
    add_c(banner, b.add_canvas_renderer(banner["go"]), "222")
    banner_cg = add_c(banner, b.add_canvas_group(banner["go"], 1.0, 0, 0), "225")
    add_c(banner, b.add_image(banner["go"], SPR_ROUNDED_RECT, (0.898, 0.663, 0.141, 1.0), 1, 1.5, 0, 0))

    fill = make("BannerFill", banner["rt"], 1, (0, 0), (1, 1), (0, 0), (-10, -10))
    link(banner, fill)
    add_c(fill, b.add_canvas_renderer(fill["go"]), "222")
    add_c(fill, b.add_image(fill["go"], SPR_ROUNDED_RECT, (1.0, 0.976, 0.910, 1.0), 1, 1.6, 0, 0))

    win_ic = make("Icon_WinCoin", fill["rt"], 1, (0, 0.5), (0, 0.5), (56, 0), (64, 64))
    link(fill, win_ic)
    add_c(win_ic, b.add_canvas_renderer(win_ic["go"]), "222")
    add_c(win_ic, b.add_image(win_ic["go"], SPR_ICON_COIN, WHITE, 0, 1.0, 1, 0))

    amt_n = make("Txt_WinCoinAmount", fill["rt"], 1, (0, 1), (1, 1), (-81, -16), (-362, 52), (0.5, 1))
    link(fill, amt_n)
    add_c(amt_n, b.add_canvas_renderer(amt_n["go"]), "222")
    txt_amt = add_c(amt_n, b.add_tmp(amt_n["go"], "+40 Xu", 40, 26, 40, (0.761, 0.400, 0.047, 1.0), True, 1, 512, 0))

    sub_n = make("Txt_WinCoinSub", fill["rt"], 1, (0, 0), (1, 0), (-81, 16), (-362, 36), (0.5, 0))
    link(fill, sub_n)
    add_c(sub_n, b.add_canvas_renderer(sub_n["go"]), "222")
    txt_sub = add_c(sub_n, b.add_tmp(sub_n["go"], "Thuong hoan thanh man!", 23, 17, 23, (0.094, 0.435, 0.200, 1.0), True, 1, 512, 0))

    wallet = make("WalletPill", fill["rt"], 1, (1, 0.5), (1, 0.5), (-128, 0), (226, 76))
    link(fill, wallet)
    add_c(wallet, b.add_canvas_renderer(wallet["go"]), "222")
    add_c(wallet, b.add_image(wallet["go"], SPR_ROUNDED_RECT, (0.960, 0.886, 0.702, 1.0), 1, 1.8, 0, 0))

    w_ic = make("Icon_WalletCoin", wallet["rt"], 1, (0, 0.5), (0, 0.5), (36, 0), (44, 44))
    link(wallet, w_ic)
    add_c(w_ic, b.add_canvas_renderer(w_ic["go"]), "222")
    add_c(w_ic, b.add_image(w_ic["go"], SPR_ICON_COIN, WHITE, 0, 1.0, 1, 0))

    w_tot_n = make("Txt_WalletTotal", wallet["rt"], 1, (0, 0), (1, 1), (26, 0), (-76, -10))
    link(wallet, w_tot_n)
    add_c(w_tot_n, b.add_canvas_renderer(w_tot_n["go"]), "222")
    txt_wtot = add_c(w_tot_n, b.add_tmp(w_tot_n["go"], "0", 34, 20, 34, INK_DARK, True, 2, 512, 0))

    FLY_INST = 2100011001
    FLY_COMP = 2100011002
    FLY_RT = 2100011003

    # Add Panel_WinCoinBanner under SafeArea (before Radio 288603388) and CoinFly_Overlay last under Canvas
    txt = txt.replace(
        "  - {fileID: 253710914}\n  - {fileID: 288603388}\n  m_Father: {fileID: 313937505}",
        f"  - {{fileID: 253710914}}\n  - {{fileID: {banner['rt']}}}\n  - {{fileID: 288603388}}\n  m_Father: {{fileID: 313937505}}",
        1,
    )
    txt = txt.replace(
        "  - {fileID: 1484198853}\n  - {fileID: 1682667522}\n  m_Father: {fileID: 0}",
        f"  - {{fileID: 1484198853}}\n  - {{fileID: 1682667522}}\n  - {{fileID: {FLY_RT}}}\n  m_Father: {{fileID: 0}}",
        1,
    )

    txt = txt.replace(
        "  maxToastTextWidth: 660\n",
        f"""  maxToastTextWidth: 660
  panelWinCoinBanner: {{fileID: {banner['go']}}}
  winCoinBannerGroup: {{fileID: {banner_cg}}}
  txtWinCoinAmount: {{fileID: {txt_amt}}}
  txtWinCoinSub: {{fileID: {txt_sub}}}
  winWalletPillRt: {{fileID: {wallet['rt']}}}
  txtWinWalletTotal: {{fileID: {txt_wtot}}}
  coinFlyVfx: {{fileID: {FLY_COMP}}}
""",
        1,
    )

    header_b = YamlBuilder(999999)
    header_b.flush_nodes(nodes)
    injected = (
        "\n".join(_sort_yaml_blocks_by_file_id(header_b.blocks + b.blocks))
        + "\n"
        + make_full_stretch_prefab_inst_yaml(FLY_INST, FLY_COMP, FLY_RT, CANVAS_RT, fly_rt, fly_go, fly_ctrl, "CoinFly_Overlay", GUID_COIN_FLY_PREFAB, GUID_COIN_FLY_SCRIPT, active=1)
    )
    txt = txt.replace("--- !u!1660057539 &9223372036854775807", injected + "--- !u!1660057539 &9223372036854775807", 1)
    _assert_no_blank_lines("Gameplay.unity", txt)
    gp_path.write_text(txt, encoding="utf-8")


def main() -> None:
    card_view_id = _emit_shop_item_card_prefab_clean()
    daily_go, daily_rt, daily_popup = build_daily_rewards_prefab()
    fly_go, fly_rt, fly_ctrl = build_coin_fly_overlay_prefab()
    build_shop_scene(card_view_id)
    update_mainmenu_scene(daily_go, daily_rt, daily_popup, fly_go, fly_rt, fly_ctrl)
    update_gameplay_scene(fly_go, fly_rt, fly_ctrl)
    print(
        f"Generated ShopItemCard.prefab (view={card_view_id}), "
        f"Panel_DailyRewards.prefab (go={daily_go}, rt={daily_rt}, ctrl={daily_popup}), "
        f"CoinFly_Overlay.prefab (go={fly_go}, rt={fly_rt}, ctrl={fly_ctrl}), "
        f"updated Shop.unity, MainMenu.unity, Gameplay.unity."
    )


if __name__ == "__main__":
    main()
