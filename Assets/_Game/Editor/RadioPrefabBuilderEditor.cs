using System;
using GheGame.Game.Audio;
using GheGame.Game.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GheGame.Editor
{
  /// <summary>
  /// One-click Editor builder generating real Radio UI prefabs (RadioSlot_Item &amp; Radio_SystemUI)
  /// with a spinning vinyl-disc toggle button, attaching cleanly into Gameplay.unity &amp; MainMenu.unity.
  /// </summary>
  public static class RadioPrefabBuilderEditor
  {
    private const string PrefabsUiFolder = "Assets/_Game/Prefabs/UI";
    private const string SlotPrefabPath = "Assets/_Game/Prefabs/UI/RadioSlot_Item.prefab";
    private const string SystemPrefabPath = "Assets/_Game/Prefabs/UI/Radio_SystemUI.prefab";

    private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";

    private const string FontPath = "Assets/_Game/Art/Fonts/Baloo2-Bold SDF.asset";
    private const string RadioSpriteDir = "Assets/_Game/Art/Sprites/UI/Radio";
    private const string SlicedSpriteDir = "Assets/_Game/Art/Sprites/UI/Sliced";

    private static readonly Color ColorDarkWood = new Color(0.176f, 0.129f, 0.094f, 1f);    // #2D2118
    private static readonly Color ColorCreamFill = new Color(0.984f, 0.949f, 0.855f, 0.99f); // #FBF2DA
    private static readonly Color ColorCreamWarm = new Color(0.984f, 0.941f, 0.820f, 1f);    // #FBF0D1
    private static readonly Color ColorTealAccent = new Color(0.102f, 0.522f, 0.561f, 1f);   // #1A858F
    private static readonly Color ColorAmberAccent = new Color(0.941f, 0.678f, 0.161f, 1f);  // #F0AD29
    private static readonly Color ColorGoldAccent = new Color(0.961f, 0.745f, 0.247f, 1f);   // #F5BE3F
    private static readonly Color ColorGreenAccent = new Color(0.180f, 0.678f, 0.412f, 1f);  // #2EAD69
    private static readonly Color ColorActiveGold = new Color(1.000f, 0.839f, 0.220f, 1f);   // #FFD638
    private static readonly Color ColorRedButton = new Color(0.840f, 0.300f, 0.240f, 1f);

    private sealed class UiAssets
    {
      public TMP_FontAsset Font;
      public Sprite WheelBg;
      public Sprite CircleWhite;
      public Sprite RingWhite;
      public Sprite PillWhite;
      public Sprite IconNote;
      public Sprite IconPlus;
      public Sprite IconPlay;
      public Sprite IconPause;
      public Sprite PopupBamboo;
      public Sprite HeaderBamboo;
      public Sprite BtnGreen;
      public Sprite BtnAmber;
      public Sprite BtnRed;
      public Sprite BtnCream;
    }

    private static int _uiLayer = 5;

    [MenuItem("Float Market/UI/Build Radio Prefabs & Attach To Scenes", priority = 10)]
    public static void BuildPrefabsAndAttachMenu()
    {
      if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        return;

      BuildAllPrefabsAndAttach();
    }

    /// <summary>Non-interactive entry point (used by PortraitMigrationEditor or batch builds) to create Radio prefabs and attach to both scenes.</summary>
    public static void BuildAllPrefabsAndAttach()
    {
      if (!TryBuildBothPrefabs(out GameObject systemPrefabAsset))
        return;

      string originalScenePath = SceneManager.GetActiveScene().path;
      AttachToGameplayScene(systemPrefabAsset);
      AttachToMainMenuScene(systemPrefabAsset);

      if (!string.IsNullOrEmpty(originalScenePath) && FileExistsAsset(originalScenePath))
      {
        EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
      }

      AssetDatabase.SaveAssets();
      AssetDatabase.Refresh();
      Debug.Log("[RadioPrefabBuilderEditor] Done! Created RadioSlot_Item.prefab & Radio_SystemUI.prefab and attached to Gameplay + MainMenu.");
    }

    [MenuItem("Float Market/UI/Rebuild Radio Prefabs Only", priority = 11)]
    public static void RebuildPrefabsOnlyMenu()
    {
      if (TryBuildBothPrefabs(out _))
      {
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[RadioPrefabBuilderEditor] Created/updated both Prefabs under Assets/_Game/Prefabs/UI/.");
      }
    }

    private static bool TryBuildBothPrefabs(out GameObject systemPrefabAsset)
    {
      systemPrefabAsset = null;
      _uiLayer = LayerMask.NameToLayer("UI");
      if (_uiLayer < 0) _uiLayer = 5;

      if (!LoadAssets(out UiAssets assets))
        return false;

      EnsureFolder("Assets/_Game", "Prefabs");
      EnsureFolder("Assets/_Game/Prefabs", "UI");

      GameObject slotPrefabAsset = BuildAndSaveSlotPrefab(assets);
      if (slotPrefabAsset == null) return false;

      systemPrefabAsset = BuildAndSaveSystemPrefab(assets, slotPrefabAsset);
      return systemPrefabAsset != null;
    }

    // ==================== STEP A: RadioSlot_Item.prefab ====================

    private static GameObject BuildAndSaveSlotPrefab(UiAssets assets)
    {
      GameObject root = CreateUiObject("RadioSlot_Item", null);
      RectTransform rootRt = root.GetComponent<RectTransform>();
      rootRt.anchorMin = new Vector2(0.5f, 0.5f);
      rootRt.anchorMax = new Vector2(0.5f, 0.5f);
      rootRt.pivot = new Vector2(0.5f, 0.5f);
      rootRt.anchoredPosition = Vector2.zero;
      rootRt.sizeDelta = new Vector2(114f, 114f);

      UIButtonPunch punch = root.AddComponent<UIButtonPunch>();
      RadioSlotItemView itemView = root.AddComponent<RadioSlotItemView>();

      Image activeImg = CreateImage("ActiveHighlight", root.transform, assets.CircleWhite, ColorActiveGold, raycast: false);
      StretchFull(activeImg.rectTransform, -8f, -8f, -8f, -8f);
      activeImg.gameObject.SetActive(false);

      Image bgImg = CreateImage("BgCircle", root.transform, assets.CircleWhite, ColorTealAccent, raycast: true);
      StretchFull(bgImg.rectTransform);

      Image ringImg = CreateImage("BorderRing", root.transform, assets.RingWhite, ColorDarkWood, raycast: false);
      StretchFull(ringImg.rectTransform);

      Image iconImg = CreateImage("Icon", root.transform, assets.IconNote, Color.white, raycast: false);
      iconImg.preserveAspect = true;
      iconImg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
      iconImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
      iconImg.rectTransform.anchoredPosition = new Vector2(0f, 15f);
      iconImg.rectTransform.sizeDelta = new Vector2(44f, 44f);

      TMP_Text badgeTxt = CreateTmp("BadgeText", root.transform, assets.Font, "1", 26f, FontStyles.Bold, Color.white);
      badgeTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
      badgeTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
      badgeTxt.rectTransform.anchoredPosition = new Vector2(0f, -26f);
      badgeTxt.rectTransform.sizeDelta = new Vector2(88f, 34f);

      var so = new SerializedObject(itemView);
      so.FindProperty("rootRect").objectReferenceValue = rootRt;
      so.FindProperty("bgImage").objectReferenceValue = bgImg;
      so.FindProperty("ringImage").objectReferenceValue = ringImg;
      so.FindProperty("iconImage").objectReferenceValue = iconImg;
      so.FindProperty("badgeText").objectReferenceValue = badgeTxt;
      so.FindProperty("activeHighlight").objectReferenceValue = activeImg.gameObject;
      so.FindProperty("buttonPunch").objectReferenceValue = punch;
      so.ApplyModifiedPropertiesWithoutUndo();

      GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, SlotPrefabPath);
      UnityEngine.Object.DestroyImmediate(root);
      return savedPrefab;
    }

    // ==================== STEP B: Radio_SystemUI.prefab ====================

    private static GameObject BuildAndSaveSystemPrefab(UiAssets assets, GameObject slotPrefabAsset)
    {
      GameObject root = CreateUiObject("Radio_SystemUI", null);
      StretchFull(root.GetComponent<RectTransform>());
      RadioWheelUI radioUi = root.AddComponent<RadioWheelUI>();

      // --- GROUP 1: Rotating Vinyl Disc Floating Button (104x104 preserving #2D2118 dark wood rim around 94x94 DiscFace) ---
      Image floatingOuter = CreateImage("Btn_RadioFloating", root.transform, assets.CircleWhite, ColorDarkWood, raycast: true);
      RectTransform floatingRt = floatingOuter.rectTransform;
      floatingRt.anchorMin = new Vector2(1f, 1f);
      floatingRt.anchorMax = new Vector2(1f, 1f);
      floatingRt.pivot = new Vector2(0.5f, 0.5f);
      floatingRt.anchoredPosition = new Vector2(-68f, -68f);
      floatingRt.sizeDelta = new Vector2(104f, 104f);

      AddShadow(floatingOuter.gameObject, -5f);
      Button floatingBtn = floatingOuter.gameObject.AddComponent<Button>();
      floatingBtn.transition = Selectable.Transition.None;
      floatingOuter.gameObject.AddComponent<UIButtonPunch>();

      Image waveImg = CreateImage("WaveRing", floatingOuter.transform, assets.RingWhite, new Color(ColorTealAccent.r, ColorTealAccent.g, ColorTealAccent.b, 0.55f), raycast: false);
      StretchFull(waveImg.rectTransform);

      Image discFace = CreateImage("DiscFace", floatingOuter.transform, assets.CircleWhite, ColorCreamWarm, raycast: false);
      discFace.rectTransform.anchoredPosition = Vector2.zero;
      discFace.rectTransform.sizeDelta = new Vector2(94f, 94f);

      GameObject spinnerGo = CreateUiObject("DiscSpinner", floatingOuter.transform);
      RectTransform spinnerRt = spinnerGo.GetComponent<RectTransform>();
      spinnerRt.sizeDelta = new Vector2(84f, 84f);

      Image innerTeal = CreateImage("InnerTealDisc", spinnerGo.transform, assets.CircleWhite, ColorTealAccent, raycast: false);
      innerTeal.rectTransform.sizeDelta = new Vector2(80f, 80f);

      Image goldGroove = CreateImage("GoldGrooveRing", spinnerGo.transform, assets.RingWhite, new Color(ColorGoldAccent.r, ColorGoldAccent.g, ColorGoldAccent.b, 0.80f), raycast: false);
      goldGroove.rectTransform.sizeDelta = new Vector2(74f, 74f);

      Image spinDot = CreateImage("SpinDot", spinnerGo.transform, assets.CircleWhite, new Color(1f, 0.90f, 0.48f, 1f), raycast: false);
      spinDot.rectTransform.anchoredPosition = new Vector2(0f, 31f);
      spinDot.rectTransform.sizeDelta = new Vector2(9f, 9f);

      Image noteIcon = CreateImage("Icon_MusicNote", spinnerGo.transform, assets.IconNote, new Color(1f, 0.976f, 0.918f, 1f), raycast: false);
      noteIcon.preserveAspect = true;
      noteIcon.rectTransform.sizeDelta = new Vector2(44f, 44f);

      Image playDotRim = CreateImage("PlayDotRim", floatingOuter.transform, assets.CircleWhite, ColorDarkWood, raycast: false);
      playDotRim.rectTransform.anchorMin = new Vector2(1f, 0f);
      playDotRim.rectTransform.anchorMax = new Vector2(1f, 0f);
      playDotRim.rectTransform.anchoredPosition = new Vector2(-14f, 14f);
      playDotRim.rectTransform.sizeDelta = new Vector2(24f, 24f);

      Image playDot = CreateImage("PlayDot", playDotRim.transform, assets.CircleWhite, ColorGreenAccent, raycast: false);
      playDot.rectTransform.sizeDelta = new Vector2(18f, 18f);

      // --- GROUP 2: 640x640 Wheel + 344x344 Center Hub & Fixed 8-Slot Pool ---
      Image wheelBgImg = CreateImage("Panel_RadioWheel", root.transform, assets.WheelBg, Color.white, raycast: true);
      RectTransform wheelRt = wheelBgImg.rectTransform;
      wheelRt.anchorMin = new Vector2(1f, 1f);
      wheelRt.anchorMax = new Vector2(1f, 1f);
      wheelRt.pivot = new Vector2(0.5f, 0.5f);
      wheelRt.anchoredPosition = new Vector2(-540f, -680f);
      wheelRt.sizeDelta = new Vector2(640f, 640f);

      CanvasGroup wheelGroup = wheelBgImg.gameObject.AddComponent<CanvasGroup>();
      wheelGroup.alpha = 0f;
      wheelGroup.interactable = false;
      wheelGroup.blocksRaycasts = false;
      AddShadow(wheelBgImg.gameObject, -7f);

      Image orbitTrack = CreateImage("OrbitTrack", wheelRt, assets.RingWhite, new Color(0.949f, 0.863f, 0.620f, 0.27f), raycast: false);
      orbitTrack.rectTransform.sizeDelta = new Vector2(482f, 482f);

      Image centerHub = CreateImage("CenterHub", wheelRt, assets.CircleWhite, ColorCreamFill, raycast: true);
      centerHub.rectTransform.sizeDelta = new Vector2(344f, 344f);

      Image hubBorder = CreateImage("HubBorder", centerHub.transform, assets.RingWhite, ColorDarkWood, raycast: false);
      StretchFull(hubBorder.rectTransform);

      TMP_Text txtWheelHeader = CreateTmp("Txt_Header", centerHub.transform, assets.Font, "RIVER RADIO", 19f, FontStyles.Bold, ColorTealAccent);
      txtWheelHeader.rectTransform.anchoredPosition = new Vector2(0f, 114f);
      txtWheelHeader.rectTransform.sizeDelta = new Vector2(200f, 28f);

      TMP_Text txtCenterTitle = CreateTmp("Txt_SongTitle", centerHub.transform, assets.Font, "Senbazuru", 27f, FontStyles.Bold, ColorDarkWood);
      txtCenterTitle.rectTransform.anchoredPosition = new Vector2(0f, 66f);
      txtCenterTitle.rectTransform.sizeDelta = new Vector2(264f, 58f);
      txtCenterTitle.enableAutoSizing = true;
      txtCenterTitle.fontSizeMin = 20f;
      txtCenterTitle.fontSizeMax = 27f;
      txtCenterTitle.enableWordWrapping = true;
      txtCenterTitle.overflowMode = TextOverflowModes.Ellipsis;

      // Crisp 9-slice pill Play/Pause button with uniform ink border + separate Fill layer
      Image ppBorderImg = CreateImage("Btn_RadioPlayPause", centerHub.transform, assets.PillWhite, ColorDarkWood, raycast: true);
      ppBorderImg.type = Image.Type.Sliced;
      ppBorderImg.pixelsPerUnitMultiplier = 1.33f;
      ppBorderImg.rectTransform.anchoredPosition = new Vector2(0f, 8f);
      ppBorderImg.rectTransform.sizeDelta = new Vector2(224f, 48f);
      Button ppBtn = ppBorderImg.gameObject.AddComponent<Button>();
      ppBorderImg.gameObject.AddComponent<UIButtonPunch>();

      Image ppFillBg = CreateImage("FillBg", ppBorderImg.transform, assets.PillWhite, ColorTealAccent, raycast: false);
      ppFillBg.type = Image.Type.Sliced;
      ppFillBg.pixelsPerUnitMultiplier = 1.52f;
      StretchFull(ppFillBg.rectTransform, 3f, 3f, 3f, 3f);

      Image ppIcon = CreateImage("Icon", ppBorderImg.transform, assets.IconPause, Color.white, raycast: false);
      ppIcon.preserveAspect = true;
      ppIcon.rectTransform.anchoredPosition = new Vector2(-74f, 0f);
      ppIcon.rectTransform.sizeDelta = new Vector2(22f, 22f);

      TMP_Text txtPlayPauseLabel = CreateTmp("Txt_PlayPauseLabel", ppBorderImg.transform, assets.Font, "Đang phát", 22f, FontStyles.Bold, Color.white);
      StretchFull(txtPlayPauseLabel.rectTransform, 44f, 12f, 0f, 0f);
      txtPlayPauseLabel.overflowMode = TextOverflowModes.Ellipsis;

      // 9-slice pill Slider fitted inside y=-48 chord (>= 26px from left rim) + 36x36 circular Handle
      GameObject sliderGo = CreateUiObject("Slider_WheelBgm", centerHub.transform);
      RectTransform sliderRt = sliderGo.GetComponent<RectTransform>();
      sliderRt.anchoredPosition = new Vector2(-32f, -48f);
      sliderRt.sizeDelta = new Vector2(166f, 36f);

      Image sliderTrackBorder = CreateImage("TrackBorder", sliderGo.transform, assets.PillWhite, ColorDarkWood, raycast: false);
      sliderTrackBorder.type = Image.Type.Sliced;
      sliderTrackBorder.pixelsPerUnitMultiplier = 3.15f;
      SetAnchorBox(sliderTrackBorder.rectTransform, 0f, 0.22f, 1f, 0.78f, 0f, 0f, 0f, 0f);

      Image sliderBg = CreateImage("Background", sliderGo.transform, assets.PillWhite, new Color(0.871f, 0.796f, 0.659f, 1f), raycast: false);
      sliderBg.type = Image.Type.Sliced;
      sliderBg.pixelsPerUnitMultiplier = 4.45f;
      SetAnchorBox(sliderBg.rectTransform, 0f, 0.22f, 1f, 0.78f, 3f, 3f, 3f, 3f);

      GameObject fillArea = CreateUiObject("Fill Area", sliderGo.transform);
      SetAnchorBox(fillArea.GetComponent<RectTransform>(), 0f, 0.22f, 1f, 0.78f, 3f, 3f, 3f, 3f);

      Image fillImg = CreateImage("Fill", fillArea.transform, assets.PillWhite, ColorTealAccent, raycast: false);
      fillImg.type = Image.Type.Sliced;
      fillImg.pixelsPerUnitMultiplier = 4.45f;
      StretchFull(fillImg.rectTransform);

      GameObject handleArea = CreateUiObject("Handle Slide Area", sliderGo.transform);
      StretchFull(handleArea.GetComponent<RectTransform>(), 18f, 18f, 0f, 0f);

      Image handleImg = CreateImage("Handle", handleArea.transform, assets.CircleWhite, ColorAmberAccent, raycast: true);
      handleImg.rectTransform.sizeDelta = new Vector2(36f, 0f);

      Image handleRing = CreateImage("HandleRing", handleImg.transform, assets.RingWhite, ColorDarkWood, raycast: false);
      StretchFull(handleRing.rectTransform);

      Slider sliderBgm = sliderGo.AddComponent<Slider>();
      sliderBgm.fillRect = fillImg.rectTransform;
      sliderBgm.handleRect = handleImg.rectTransform;
      sliderBgm.targetGraphic = handleImg;
      sliderBgm.minValue = 0f;
      sliderBgm.maxValue = 1f;
      sliderBgm.value = 0.8f;

      TMP_Text txtBgmPct = CreateTmp("Txt_VolPct", centerHub.transform, assets.Font, "80%", 21f, FontStyles.Bold, ColorDarkWood);
      txtBgmPct.rectTransform.anchoredPosition = new Vector2(88f, -48f);
      txtBgmPct.rectTransform.sizeDelta = new Vector2(64f, 36f);

      TMP_Text txtHoldHint = CreateTmp("Txt_HoldHint", centerHub.transform, assets.Font, "Nhấn giữ ô để quản lý", 19f, FontStyles.Bold, new Color(0.36f, 0.27f, 0.19f, 1f));
      txtHoldHint.rectTransform.anchoredPosition = new Vector2(0f, -98f);
      txtHoldHint.rectTransform.sizeDelta = new Vector2(196f, 48f);
      txtHoldHint.enableWordWrapping = true;
      txtHoldHint.enableAutoSizing = true;
      txtHoldHint.fontSizeMin = 15f;
      txtHoldHint.fontSizeMax = 19f;
      txtHoldHint.overflowMode = TextOverflowModes.Overflow;

      // SlotsContainer: Pre-arrange 8 RadioSlot_Item Prefab instances around radius 236px
      GameObject slotsContainer = CreateUiObject("SlotsContainer", wheelRt);
      RectTransform slotsRt = slotsContainer.GetComponent<RectTransform>();
      StretchFull(slotsRt);

      const float orbitRadius = 236f;
      float stepAngle = 360f / RadioService.WheelSlotCount;
      for (int i = 0; i < RadioService.WheelSlotCount; i++)
      {
        GameObject slotInst = (GameObject)PrefabUtility.InstantiatePrefab(slotPrefabAsset, slotsRt);
        slotInst.name = $"Slot_{i}";
        float rad = (90f - i * stepAngle) * Mathf.Deg2Rad;
        RectTransform sRt = slotInst.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0.5f, 0.5f);
        sRt.anchorMax = new Vector2(0.5f, 0.5f);
        sRt.pivot = new Vector2(0.5f, 0.5f);
        sRt.anchoredPosition = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * orbitRadius;
      }

      // --- GROUP 3: Panel_RadioModals (4 Bamboo Modals) ---
      Image modalBackdropImg = CreateImage("Panel_RadioModals", root.transform, null, new Color(0.06f, 0.04f, 0.03f, 0.65f), raycast: true);
      StretchFull(modalBackdropImg.rectTransform);
      Button modalBackdropBtn = modalBackdropImg.gameObject.AddComponent<Button>();
      modalBackdropBtn.transition = Selectable.Transition.None;

      // 3.1 Box_SlotActions
      Image contextBoxImg = CreateImage("Box_SlotActions", modalBackdropImg.transform, assets.PopupBamboo, Color.white, raycast: true);
      contextBoxImg.rectTransform.sizeDelta = new Vector2(560f, 580f);
      AddShadow(contextBoxImg.gameObject, -7f);

      TMP_Text txtContextTitle = CreateTmp("Title", contextBoxImg.transform, assets.Font, "Tùy chọn bài nhạc", 28f, FontStyles.Bold, ColorDarkWood);
      txtContextTitle.rectTransform.anchoredPosition = new Vector2(0f, 168f);
      txtContextTitle.rectTransform.sizeDelta = new Vector2(380f, 56f);
      txtContextTitle.enableAutoSizing = true;
      txtContextTitle.fontSizeMin = 20f;
      txtContextTitle.fontSizeMax = 28f;
      txtContextTitle.enableWordWrapping = false;
      txtContextTitle.overflowMode = TextOverflowModes.Ellipsis;

      GameObject colGo = CreateUiObject("BtnColumn", contextBoxImg.transform);
      StretchFull(colGo.GetComponent<RectTransform>(), 112f, 112f, 158f, 86f);
      VerticalLayoutGroup vlg = colGo.AddComponent<VerticalLayoutGroup>();
      vlg.spacing = 16f;
      vlg.childAlignment = TextAnchor.MiddleCenter;
      vlg.childControlWidth = true;
      vlg.childControlHeight = true;
      vlg.childForceExpandWidth = true;
      vlg.childForceExpandHeight = false;

      (Button btnToggleHide, TMP_Text txtToggleHide) = CreateLayoutButton("Btn_ToggleHide", colGo.transform, assets.BtnAmber, assets.Font, "Ẩn khỏi bánh xe", 68f, 25f, ColorDarkWood);
      (Button btnRename, TMP_Text txtRename) = CreateLayoutButton("Btn_Rename", colGo.transform, assets.BtnGreen, assets.Font, "Đổi tên", 68f, 25f, Color.white);
      (Button btnReplace, TMP_Text txtReplace) = CreateLayoutButton("Btn_Replace", colGo.transform, assets.BtnAmber, assets.Font, "Thay file khác", 68f, 25f, ColorDarkWood);
      (Button btnDelete, TMP_Text txtDelete) = CreateLayoutButton("Btn_Delete", colGo.transform, assets.BtnRed, assets.Font, "Xóa bài nhạc", 68f, 25f, Color.white);
      (Button btnCtxCancel, TMP_Text txtCtxCancel) = CreateLayoutButton("Btn_Cancel", colGo.transform, assets.BtnCream, assets.Font, "Hủy", 68f, 25f, ColorDarkWood);
      contextBoxImg.gameObject.SetActive(false);

      // 3.2 Box_RenameTrack
      Image renameBoxImg = CreateImage("Box_RenameTrack", modalBackdropImg.transform, assets.PopupBamboo, Color.white, raycast: true);
      renameBoxImg.rectTransform.sizeDelta = new Vector2(720f, 460f);
      AddShadow(renameBoxImg.gameObject, -7f);

      TMP_Text txtRenameHeader = CreateTmp("Title", renameBoxImg.transform, assets.Font, "Đặt tên bài nhạc", 28f, FontStyles.Bold, ColorDarkWood);
      txtRenameHeader.rectTransform.anchoredPosition = new Vector2(0f, 124f);
      txtRenameHeader.rectTransform.sizeDelta = new Vector2(500f, 54f);

      Image inputBgImg = CreateImage("Input_TrackName", renameBoxImg.transform, assets.PillWhite, ColorDarkWood, raycast: true);
      inputBgImg.type = Image.Type.Sliced;
      inputBgImg.pixelsPerUnitMultiplier = 0.88f;
      inputBgImg.rectTransform.anchoredPosition = new Vector2(0f, 24f);
      inputBgImg.rectTransform.sizeDelta = new Vector2(488f, 76f);

      Image inputFillBg = CreateImage("InputFillBg", inputBgImg.transform, assets.PillWhite, new Color(1f, 0.992f, 0.961f, 1f), raycast: false);
      inputFillBg.type = Image.Type.Sliced;
      inputFillBg.pixelsPerUnitMultiplier = 0.94f;
      StretchFull(inputFillBg.rectTransform, 4f, 4f, 4f, 4f);

      GameObject textAreaGo = CreateUiObject("Text Area", inputBgImg.transform);
      StretchFull(textAreaGo.GetComponent<RectTransform>(), 34f, 34f, 10f, 10f);
      textAreaGo.AddComponent<RectMask2D>();

      TMP_Text txtPlaceholder = CreateTmp("Placeholder", textAreaGo.transform, assets.Font, "Nhập tên bài...", 25f, FontStyles.Italic, new Color(0.54f, 0.47f, 0.39f, 0.78f));
      txtPlaceholder.alignment = TextAlignmentOptions.MidlineLeft;
      StretchFull(txtPlaceholder.rectTransform);

      TMP_Text txtInputVal = CreateTmp("Text", textAreaGo.transform, assets.Font, string.Empty, 26f, FontStyles.Bold, ColorDarkWood);
      txtInputVal.alignment = TextAlignmentOptions.MidlineLeft;
      StretchFull(txtInputVal.rectTransform);

      TMP_InputField inputRename = inputBgImg.gameObject.AddComponent<TMP_InputField>();
      inputRename.targetGraphic = inputFillBg;
      inputRename.transition = Selectable.Transition.None;
      inputRename.textViewport = textAreaGo.GetComponent<RectTransform>();
      inputRename.textComponent = txtInputVal;
      inputRename.placeholder = txtPlaceholder;
      inputRename.selectionColor = new Color(0.102f, 0.520f, 0.560f, 0.28f);
      inputRename.customCaretColor = true;
      inputRename.caretColor = ColorTealAccent;
      inputRename.caretWidth = 3;
      inputRename.characterLimit = 36;

      (Button btnRenameSave, TMP_Text txtRenameSave) = CreateModalButton("Btn_Save", renameBoxImg.transform, assets.BtnGreen, assets.Font, new Vector2(-122f, -96f), new Vector2(218f, 68f), "Lưu", 25f, Color.white);
      (Button btnRenameCancel, TMP_Text txtRenameCancel) = CreateModalButton("Btn_Cancel", renameBoxImg.transform, assets.BtnRed, assets.Font, new Vector2(122f, -96f), new Vector2(218f, 68f), "Hủy", 25f, Color.white);
      renameBoxImg.gameObject.SetActive(false);

      // 3.3 Box_ConfirmDelete
      Image confirmBoxImg = CreateImage("Box_ConfirmDelete", modalBackdropImg.transform, assets.PopupBamboo, Color.white, raycast: true);
      confirmBoxImg.rectTransform.sizeDelta = new Vector2(680f, 460f);
      AddShadow(confirmBoxImg.gameObject, -7f);

      TMP_Text txtConfirmTitle = CreateTmp("Title", confirmBoxImg.transform, assets.Font, "Xác nhận xóa", 28f, FontStyles.Bold, ColorRedButton);
      txtConfirmTitle.rectTransform.anchoredPosition = new Vector2(0f, 122f);
      txtConfirmTitle.rectTransform.sizeDelta = new Vector2(460f, 54f);

      TMP_Text txtConfirmBody = CreateTmp("Body", confirmBoxImg.transform, assets.Font, "Xóa bài nhạc này khỏi máy?", 23f, FontStyles.Normal, ColorDarkWood);
      txtConfirmBody.rectTransform.anchoredPosition = new Vector2(0f, 26f);
      txtConfirmBody.rectTransform.sizeDelta = new Vector2(460f, 104f);
      txtConfirmBody.enableWordWrapping = true;

      (Button btnConfirmOk, TMP_Text txtConfirmOk) = CreateModalButton("Btn_ConfirmDel", confirmBoxImg.transform, assets.BtnRed, assets.Font, new Vector2(-122f, -96f), new Vector2(218f, 68f), "Xóa", 25f, Color.white);
      (Button btnConfirmCancel, TMP_Text txtConfirmCancel) = CreateModalButton("Btn_CancelDel", confirmBoxImg.transform, assets.BtnGreen, assets.Font, new Vector2(122f, -96f), new Vector2(218f, 68f), "Hủy", 25f, Color.white);
      confirmBoxImg.gameObject.SetActive(false);

      // 3.4 Box_ReplaceFull
      Image replaceBoxImg = CreateImage("Box_ReplaceFull", modalBackdropImg.transform, assets.PopupBamboo, Color.white, raycast: true);
      replaceBoxImg.rectTransform.sizeDelta = new Vector2(640f, 620f);
      AddShadow(replaceBoxImg.gameObject, -7f);

      TMP_Text txtReplaceTitle = CreateTmp("Title", replaceBoxImg.transform, assets.Font, "Đã đủ 3 bài nhạc riêng", 27f, FontStyles.Bold, ColorDarkWood);
      txtReplaceTitle.rectTransform.anchoredPosition = new Vector2(0f, 190f);
      txtReplaceTitle.rectTransform.sizeDelta = new Vector2(440f, 54f);
      txtReplaceTitle.enableAutoSizing = true;
      txtReplaceTitle.fontSizeMin = 20f;
      txtReplaceTitle.fontSizeMax = 27f;

      TMP_Text txtReplaceDesc = CreateTmp("Desc", replaceBoxImg.transform, assets.Font, "Chọn 1 ô bên dưới để thay bằng bài mới:", 21f, FontStyles.Normal, ColorDarkWood);
      txtReplaceDesc.rectTransform.anchoredPosition = new Vector2(0f, 134f);
      txtReplaceDesc.rectTransform.sizeDelta = new Vector2(440f, 54f);
      txtReplaceDesc.enableWordWrapping = true;

      Button[] repButtons = new Button[RadioService.MaxCustomSlots];
      TMP_Text[] repLabels = new TMP_Text[RadioService.MaxCustomSlots];
      for (int i = 0; i < RadioService.MaxCustomSlots; i++)
      {
        (repButtons[i], repLabels[i]) = CreateModalButton(
          $"Btn_PickReplace_{i}",
          replaceBoxImg.transform,
          assets.BtnAmber,
          assets.Font,
          new Vector2(0f, 54f - i * 74f),
          new Vector2(380f, 62f),
          $"Ô {i + 1}",
          23f,
          ColorDarkWood);
      }

      (Button btnReplaceCancel, TMP_Text txtReplaceCancel) = CreateModalButton("Btn_CancelRep", replaceBoxImg.transform, assets.BtnRed, assets.Font, new Vector2(0f, -182f), new Vector2(220f, 64f), "Hủy", 24f, Color.white);
      replaceBoxImg.gameObject.SetActive(false);

      modalBackdropImg.gameObject.SetActive(false);

      // --- GROUP 4: Panel_RadioToast (MainMenu fallback Toast placed below Top SafeArea) ---
      Image toastImg = CreateImage("Panel_RadioToast", root.transform, assets.HeaderBamboo, Color.white, raycast: false);
      toastImg.rectTransform.anchorMin = new Vector2(0.5f, 1f);
      toastImg.rectTransform.anchorMax = new Vector2(0.5f, 1f);
      toastImg.rectTransform.pivot = new Vector2(0.5f, 1f);
      toastImg.rectTransform.anchoredPosition = new Vector2(0f, -172f);
      toastImg.rectTransform.sizeDelta = new Vector2(860f, 94f);
      AddShadow(toastImg.gameObject, -4f);

      TMP_Text txtToast = CreateTmp("Txt_Toast", toastImg.transform, assets.Font, string.Empty, 24f, FontStyles.Bold, ColorDarkWood);
      StretchFull(txtToast.rectTransform, 64f, 64f, 16f, 16f);
      txtToast.enableWordWrapping = true;
      txtToast.overflowMode = TextOverflowModes.Ellipsis;
      toastImg.gameObject.SetActive(false);

      // --- Bind all Serialized references into RadioWheelUI ---
      var so = new SerializedObject(radioUi);
      so.FindProperty("floatingButton").objectReferenceValue = floatingBtn;
      so.FindProperty("floatingBtnRect").objectReferenceValue = floatingRt;
      so.FindProperty("floatingIconRect").objectReferenceValue = spinnerRt;
      so.FindProperty("floatingPlayDotImg").objectReferenceValue = playDot;
      so.FindProperty("floatingWaveImg").objectReferenceValue = waveImg;
      so.FindProperty("floatingWaveRect").objectReferenceValue = waveImg.rectTransform;
      so.FindProperty("spinIconWhenPlaying").boolValue = true;
      so.FindProperty("iconSpinSpeed").floatValue = 38f;

      so.FindProperty("wheelRect").objectReferenceValue = wheelRt;
      so.FindProperty("wheelBgImage").objectReferenceValue = wheelBgImg;
      so.FindProperty("wheelGroup").objectReferenceValue = wheelGroup;
      so.FindProperty("slotsContainer").objectReferenceValue = slotsRt;
      so.FindProperty("slotPrefab").objectReferenceValue = slotPrefabAsset.GetComponent<RadioSlotItemView>();
      so.FindProperty("autoArrangeSlots").boolValue = true;
      so.FindProperty("wheelDiameter").floatValue = 640f;
      so.FindProperty("orbitRadius").floatValue = orbitRadius;
      so.FindProperty("longPressDuration").floatValue = 0.45f;

      so.FindProperty("txtWheelHeader").objectReferenceValue = txtWheelHeader;
      so.FindProperty("txtCenterTitle").objectReferenceValue = txtCenterTitle;
      so.FindProperty("btnPlayPause").objectReferenceValue = ppBtn;
      so.FindProperty("btnPlayPauseImg").objectReferenceValue = ppFillBg;
      so.FindProperty("imgPlayPauseIcon").objectReferenceValue = ppIcon;
      so.FindProperty("txtPlayPauseLabel").objectReferenceValue = txtPlayPauseLabel;
      so.FindProperty("sprPlayIcon").objectReferenceValue = assets.IconPlay;
      so.FindProperty("sprPauseIcon").objectReferenceValue = assets.IconPause;
      so.FindProperty("sliderBgm").objectReferenceValue = sliderBgm;
      so.FindProperty("txtBgmPct").objectReferenceValue = txtBgmPct;
      so.FindProperty("txtHoldHint").objectReferenceValue = txtHoldHint;

      so.FindProperty("sprSlotNoteIcon").objectReferenceValue = assets.IconNote;
      so.FindProperty("sprSlotPlusIcon").objectReferenceValue = assets.IconPlus;

      so.FindProperty("modalBackdrop").objectReferenceValue = modalBackdropImg.gameObject;
      so.FindProperty("modalBackdropButton").objectReferenceValue = modalBackdropBtn;
      so.FindProperty("contextBox").objectReferenceValue = contextBoxImg.gameObject;
      so.FindProperty("txtContextTitle").objectReferenceValue = txtContextTitle;
      so.FindProperty("btnActionToggleHide").objectReferenceValue = btnToggleHide;
      so.FindProperty("txtActionToggleHide").objectReferenceValue = txtToggleHide;
      so.FindProperty("btnActionRename").objectReferenceValue = btnRename;
      so.FindProperty("txtActionRename").objectReferenceValue = txtRename;
      so.FindProperty("btnActionReplace").objectReferenceValue = btnReplace;
      so.FindProperty("txtActionReplace").objectReferenceValue = txtReplace;
      so.FindProperty("btnActionDelete").objectReferenceValue = btnDelete;
      so.FindProperty("txtActionDelete").objectReferenceValue = txtDelete;
      so.FindProperty("btnActionCancel").objectReferenceValue = btnCtxCancel;
      so.FindProperty("txtActionCancel").objectReferenceValue = txtCtxCancel;

      so.FindProperty("renameBox").objectReferenceValue = renameBoxImg.gameObject;
      so.FindProperty("txtRenameHeader").objectReferenceValue = txtRenameHeader;
      so.FindProperty("inputRename").objectReferenceValue = inputRename;
      so.FindProperty("txtRenamePlaceholder").objectReferenceValue = txtPlaceholder;
      so.FindProperty("btnRenameSave").objectReferenceValue = btnRenameSave;
      so.FindProperty("txtRenameSave").objectReferenceValue = txtRenameSave;
      so.FindProperty("btnRenameCancel").objectReferenceValue = btnRenameCancel;
      so.FindProperty("txtRenameCancel").objectReferenceValue = txtRenameCancel;

      so.FindProperty("confirmBox").objectReferenceValue = confirmBoxImg.gameObject;
      so.FindProperty("txtConfirmTitle").objectReferenceValue = txtConfirmTitle;
      so.FindProperty("txtConfirmBody").objectReferenceValue = txtConfirmBody;
      so.FindProperty("btnConfirmOk").objectReferenceValue = btnConfirmOk;
      so.FindProperty("txtConfirmOk").objectReferenceValue = txtConfirmOk;
      so.FindProperty("btnConfirmCancel").objectReferenceValue = btnConfirmCancel;
      so.FindProperty("txtConfirmCancel").objectReferenceValue = txtConfirmCancel;

      so.FindProperty("replaceBox").objectReferenceValue = replaceBoxImg.gameObject;
      so.FindProperty("txtReplaceTitle").objectReferenceValue = txtReplaceTitle;
      so.FindProperty("txtReplaceDesc").objectReferenceValue = txtReplaceDesc;
      SerializedProperty repBtnArr = so.FindProperty("replaceSlotButtons");
      SerializedProperty repLblArr = so.FindProperty("replaceSlotLabels");
      repBtnArr.arraySize = RadioService.MaxCustomSlots;
      repLblArr.arraySize = RadioService.MaxCustomSlots;
      for (int i = 0; i < RadioService.MaxCustomSlots; i++)
      {
        repBtnArr.GetArrayElementAtIndex(i).objectReferenceValue = repButtons[i];
        repLblArr.GetArrayElementAtIndex(i).objectReferenceValue = repLabels[i];
      }
      so.FindProperty("btnReplaceCancel").objectReferenceValue = btnReplaceCancel;
      so.FindProperty("txtReplaceCancel").objectReferenceValue = txtReplaceCancel;

      so.FindProperty("fallbackToastGo").objectReferenceValue = toastImg.gameObject;
      so.FindProperty("fallbackToastText").objectReferenceValue = txtToast;
      so.ApplyModifiedPropertiesWithoutUndo();

      GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, SystemPrefabPath);
      UnityEngine.Object.DestroyImmediate(root);
      return savedPrefab;
    }

    // ==================== STEP C: ATTACH TO GAMEPLAY & MAINMENU SCENES ====================

    private static void AttachToGameplayScene(GameObject systemPrefabAsset)
    {
      Scene scene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);
      GameObject hudCanvasGo = FindRootObjectByName(scene, "HUD_Canvas");
      if (hudCanvasGo == null)
      {
        Debug.LogError("[RadioPrefabBuilderEditor] HUD_Canvas not found in Gameplay.unity.");
        return;
      }

      Transform safeArea = hudCanvasGo.transform.Find("SafeArea");
      Transform parentTarget = safeArea != null ? safeArea : hudCanvasGo.transform;

      RemoveExistingChildrenByName(parentTarget, "Radio_SystemUI");
      RemoveExistingChildrenByName(parentTarget, "Btn_RadioFloating");

      GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(systemPrefabAsset, parentTarget);
      instance.name = "Radio_SystemUI";
      Transform victoryPanel = parentTarget.Find("Panel_Victory");
      if (victoryPanel != null) instance.transform.SetSiblingIndex(victoryPanel.GetSiblingIndex());
      else instance.transform.SetAsLastSibling();

      Transform btnFloating = instance.transform.Find("Btn_RadioFloating");
      if (btnFloating is RectTransform btnRt)
      {
        btnRt.anchoredPosition = new Vector2(-68f, -234f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(btnRt);
      }

      Transform wheel = instance.transform.Find("Panel_RadioWheel");
      if (wheel is RectTransform wheelRt)
      {
        wheelRt.anchoredPosition = new Vector2(-540f, -680f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(wheelRt);
      }
      EditorUtility.SetDirty(instance);

      GameplayHUDController hudCtrl = hudCanvasGo.GetComponent<GameplayHUDController>();
      if (hudCtrl != null)
      {
        var so = new SerializedObject(hudCtrl);
        so.FindProperty("radioWheel").objectReferenceValue = instance.GetComponent<RadioWheelUI>();
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(hudCtrl);
      }

      EditorSceneManager.MarkSceneDirty(scene);
      bool ok = EditorSceneManager.SaveScene(scene);
      Debug.Log($"[RadioPrefabBuilderEditor] Attached Radio_SystemUI to {GameplayScenePath} (parent={parentTarget.name}, saved={ok}).");
    }

    private static void AttachToMainMenuScene(GameObject systemPrefabAsset)
    {
      Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
      GameObject canvasGo = FindRootObjectByName(scene, "Canvas");
      if (canvasGo == null)
      {
        Debug.LogError("[RadioPrefabBuilderEditor] Canvas not found in MainMenu.unity.");
        return;
      }

      // Remove stale instances anywhere to avoid duplicates
      RemoveExistingChildrenByName(canvasGo.transform, "Radio_SystemUI");
      Transform mainSafeArea = canvasGo.transform.Find("SafeArea");
      if (mainSafeArea != null) RemoveExistingChildrenByName(mainSafeArea, "Radio_SystemUI");
      Transform existingRadioSafe = canvasGo.transform.Find("SafeArea_Radio");
      if (existingRadioSafe != null) RemoveExistingChildrenByName(existingRadioSafe, "Radio_SystemUI");

      // Use a dedicated SafeArea_Radio under Canvas (between Panel_LevelSelect and Panel_Settings)
      // so the Radio button stays visible across both MainMenu and Level Select while clearing notches and staying behind Settings.
      Transform parentTarget;
      Transform setPanel = canvasGo.transform.Find("Panel_Settings");
      if (canvasGo.transform.Find("Panel_LevelSelect") != null && setPanel != null)
      {
        GameObject radioSafeGo = existingRadioSafe != null ? existingRadioSafe.gameObject : new GameObject("SafeArea_Radio", typeof(RectTransform));
        radioSafeGo.layer = _uiLayer;
        var radioSafeRt = radioSafeGo.GetComponent<RectTransform>();
        if (radioSafeRt.parent != canvasGo.transform) radioSafeRt.SetParent(canvasGo.transform, false);
        StretchFull(radioSafeRt);

        var fitter = radioSafeGo.GetComponent<SafeAreaFitter>() ?? radioSafeGo.AddComponent<SafeAreaFitter>();
        fitter.SetConformAxes(false, true);
        var fSo = new SerializedObject(fitter);
        fSo.FindProperty("conformX").boolValue = false;
        fSo.FindProperty("conformY").boolValue = true;
        fSo.ApplyModifiedPropertiesWithoutUndo();

        radioSafeRt.SetSiblingIndex(setPanel.GetSiblingIndex());
        parentTarget = radioSafeRt;
      }
      else
      {
        parentTarget = mainSafeArea != null ? mainSafeArea : canvasGo.transform;
      }

      GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(systemPrefabAsset, parentTarget);
      instance.name = "Radio_SystemUI";
      Transform victoryPanel = parentTarget.Find("Panel_Victory");
      if (victoryPanel != null) instance.transform.SetSiblingIndex(victoryPanel.GetSiblingIndex());
      else instance.transform.SetAsLastSibling();

      Transform btnFloating = instance.transform.Find("Btn_RadioFloating");
      if (btnFloating is RectTransform btnRt)
      {
        btnRt.anchoredPosition = new Vector2(-74f, -200f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(btnRt);
      }

      Transform wheel = instance.transform.Find("Panel_RadioWheel");
      if (wheel is RectTransform wheelRt)
      {
        wheelRt.anchoredPosition = new Vector2(-540f, -680f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(wheelRt);
      }
      EditorUtility.SetDirty(instance);

      MainMenuController menuCtrl = UnityEngine.Object.FindObjectOfType<MainMenuController>(true);
      if (menuCtrl != null)
      {
        var so = new SerializedObject(menuCtrl);
        so.FindProperty("radioWheel").objectReferenceValue = instance.GetComponent<RadioWheelUI>();
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(menuCtrl);
      }

      EditorSceneManager.MarkSceneDirty(scene);
      bool ok = EditorSceneManager.SaveScene(scene);
      Debug.Log($"[RadioPrefabBuilderEditor] Attached Radio_SystemUI to {MainMenuScenePath} (saved={ok}).");
    }

    // ==================== ASSET & UI UTILITIES ====================

    private static bool LoadAssets(out UiAssets assets)
    {
      assets = new UiAssets
      {
        Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath),
        WheelBg = LoadSprite($"{RadioSpriteDir}/radio_wheel_bg.png", requireReadable: true),
        CircleWhite = LoadSprite($"{RadioSpriteDir}/radio_circle_white.png"),
        RingWhite = LoadSprite($"{RadioSpriteDir}/radio_ring_white.png"),
        PillWhite = LoadSprite($"{RadioSpriteDir}/radio_pill_white.png", spriteBorder: new Vector4(32f, 0f, 32f, 0f)),
        IconNote = LoadSprite($"{RadioSpriteDir}/radio_icon_note.png"),
        IconPlus = LoadSprite($"{RadioSpriteDir}/radio_icon_plus.png"),
        IconPlay = LoadSprite($"{SlicedSpriteDir}/icon_play.png"),
        IconPause = LoadSprite($"{SlicedSpriteDir}/icon_pause.png"),
        PopupBamboo = LoadSprite($"{SlicedSpriteDir}/panel_popup_bamboo.png"),
        HeaderBamboo = LoadSprite($"{SlicedSpriteDir}/panel_header_bamboo.png"),
        BtnGreen = LoadSprite($"{SlicedSpriteDir}/btn_green.png"),
        BtnAmber = LoadSprite($"{SlicedSpriteDir}/btn_amber.png"),
        BtnRed = LoadSprite($"{SlicedSpriteDir}/btn_red.png"),
        BtnCream = LoadSprite($"{SlicedSpriteDir}/btn_cream.png")
      };

      if (assets.Font == null || assets.WheelBg == null || assets.CircleWhite == null ||
          assets.RingWhite == null || assets.PillWhite == null || assets.IconNote == null ||
          assets.IconPlus == null || assets.PopupBamboo == null || assets.HeaderBamboo == null || assets.BtnCream == null)
      {
        Debug.LogError("[RadioPrefabBuilderEditor] Missing Font or source Sprites under Assets/_Game/Art/. Verify generated assets.");
        return false;
      }
      return true;
    }

    private static Sprite LoadSprite(string path, bool requireReadable = false, Vector4? spriteBorder = null)
    {
      TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
      if (imp != null)
      {
        bool dirty = false;
        if (imp.textureType != TextureImporterType.Sprite)
        {
          imp.textureType = TextureImporterType.Sprite;
          imp.spriteImportMode = SpriteImportMode.Single;
          imp.mipmapEnabled = false;
          imp.alphaIsTransparency = true;
          dirty = true;
        }
        if (requireReadable && !imp.isReadable)
        {
          imp.isReadable = true;
          dirty = true;
        }
        if (spriteBorder.HasValue && imp.spriteBorder != spriteBorder.Value)
        {
          imp.spriteBorder = spriteBorder.Value;
          dirty = true;
        }
        if (dirty) imp.SaveAndReimport();
      }
      return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static GameObject CreateUiObject(string name, Transform parent)
    {
      var go = new GameObject(name);
      go.layer = _uiLayer;
      var rt = go.AddComponent<RectTransform>();
      if (parent != null) rt.SetParent(parent, false);
      rt.anchorMin = new Vector2(0.5f, 0.5f);
      rt.anchorMax = new Vector2(0.5f, 0.5f);
      rt.pivot = new Vector2(0.5f, 0.5f);
      return go;
    }

    private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color, bool raycast)
    {
      GameObject go = CreateUiObject(name, parent);
      Image img = go.AddComponent<Image>();
      img.sprite = sprite;
      img.type = Image.Type.Simple;
      img.color = color;
      img.raycastTarget = raycast;
      return img;
    }

    private static TMP_Text CreateTmp(
      string name,
      Transform parent,
      TMP_FontAsset font,
      string text,
      float fontSize,
      FontStyles style,
      Color color)
    {
      GameObject go = CreateUiObject(name, parent);
      var tmp = go.AddComponent<TextMeshProUGUI>();
      if (font != null) tmp.font = font;
      tmp.text = text;
      tmp.fontSize = fontSize;
      tmp.fontStyle = style;
      tmp.color = color;
      tmp.alignment = TextAlignmentOptions.Center;
      tmp.raycastTarget = false;
      return tmp;
    }

    private static (Button, TMP_Text) CreateLayoutButton(
      string name,
      Transform parent,
      Sprite bgSprite,
      TMP_FontAsset font,
      string label,
      float height,
      float fontSize,
      Color textColor)
    {
      Image img = CreateImage(name, parent, bgSprite, Color.white, raycast: true);
      var le = img.gameObject.AddComponent<LayoutElement>();
      le.minHeight = height;
      le.preferredHeight = height;

      Button btn = img.gameObject.AddComponent<Button>();
      img.gameObject.AddComponent<UIButtonPunch>();

      TMP_Text txt = CreateTmp("Label", img.transform, font, label, fontSize, FontStyles.Bold, textColor);
      StretchFull(txt.rectTransform, 14f, 14f, 4f, 4f);
      return (btn, txt);
    }

    private static (Button, TMP_Text) CreateModalButton(
      string name,
      Transform parent,
      Sprite bgSprite,
      TMP_FontAsset font,
      Vector2 pos,
      Vector2 size,
      string label,
      float fontSize,
      Color textColor)
    {
      Image img = CreateImage(name, parent, bgSprite, Color.white, raycast: true);
      img.rectTransform.anchoredPosition = pos;
      img.rectTransform.sizeDelta = size;

      Button btn = img.gameObject.AddComponent<Button>();
      img.gameObject.AddComponent<UIButtonPunch>();

      TMP_Text txt = CreateTmp("Label", img.transform, font, label, fontSize, FontStyles.Bold, textColor);
      StretchFull(txt.rectTransform, 14f, 14f, 4f, 4f);
      return (btn, txt);
    }

    private static void StretchFull(RectTransform rt, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
    {
      SetAnchorBox(rt, 0f, 0f, 1f, 1f, left, right, top, bottom);
    }

    private static void SetAnchorBox(
      RectTransform rt,
      float minX,
      float minY,
      float maxX,
      float maxY,
      float left,
      float right,
      float top,
      float bottom)
    {
      rt.anchorMin = new Vector2(minX, minY);
      rt.anchorMax = new Vector2(maxX, maxY);
      rt.offsetMin = new Vector2(left, bottom);
      rt.offsetMax = new Vector2(-right, -top);
    }

    private static void AddShadow(GameObject go, float offsetY)
    {
      var sh = go.AddComponent<Shadow>();
      sh.effectColor = new Color(0.10f, 0.06f, 0.04f, 0.36f);
      sh.effectDistance = new Vector2(0f, offsetY);
      sh.useGraphicAlpha = true;
    }

    private static void EnsureFolder(string parent, string child)
    {
      string full = $"{parent}/{child}";
      if (!AssetDatabase.IsValidFolder(full))
      {
        AssetDatabase.CreateFolder(parent, child);
      }
    }

    private static bool FileExistsAsset(string assetPath)
    {
      return System.IO.File.Exists(assetPath);
    }

    private static GameObject FindRootObjectByName(Scene scene, string name)
    {
      GameObject[] roots = scene.GetRootGameObjects();
      for (int i = 0; i < roots.Length; i++)
      {
        if (roots[i].name == name) return roots[i];
      }
      return null;
    }

    private static void RemoveExistingChildrenByName(Transform parent, string targetName)
    {
      for (int i = parent.childCount - 1; i >= 0; i--)
      {
        Transform child = parent.GetChild(i);
        if (child.name == targetName)
        {
          UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
      }
    }
  }
}
