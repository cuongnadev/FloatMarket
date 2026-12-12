using System;
using System.Collections.Generic;
using System.IO;
using GheGame.Game.Board;
using GheGame.Game.Gameplay;
using GheGame.Game.Tutorial;
using GheGame.Game.UI;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GheGame.Editor
{
  /// <summary>
  /// One-click Editor tool migrating Float Market to Portrait layout (Phases 2-7):
  /// - Syncs Portrait PlayerSettings (Android + resizable PC window 540x960).
  /// - Updates CanvasScaler (1080x1920 Expand) &amp; SafeAreaFitter across Boot, MainMenu, and Gameplay scenes.
  /// - Rebuilds TopHudBar, BottomHudBar, Panel_StatusToast, Btn_ResetCamera, and attaches PortraitCameraController.
  /// - Rebuilds &amp; re-attaches Radio_SystemUI.prefab inside MainMenu &amp; Gameplay SafeAreas.
  /// - Supports one-click verification builds for Windows Standalone &amp; Android APK.
  /// </summary>
  public static class PortraitMigrationEditor
  {
    private const string BootScenePath = "Assets/Scenes/Boot.unity";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";

    private const string MainMenuPortraitArtPath = "Assets/_Game/Art/Sprites/UI/MainMenu_KeyArt_Portrait.png";
    private const string LevelSelectPortraitArtPath = "Assets/_Game/Art/Sprites/UI/LevelSelect_Map_Portrait.png";
    private const string SpotlightShaderPath = "Assets/_Game/Art/Shaders/TutorialSpotlight.shader";
    private const string HandSpritePath = "Assets/_Game/Art/Sprites/UI/Sliced/tutorial_hand.png";
    private const string CaptureSessionKey = "FloatMarket_PendingScreenshot11";

    private static readonly Vector2 PortraitReferenceRes = new Vector2(1080f, 1920f);
    private const int UiLayer = 5;

    [MenuItem("Float Market/Portrait/1. Apply Portrait Layout (All Scenes & Prefabs)", priority = 100)]
    public static void ApplyPortraitMigrationMenu()
    {
      if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        return;

      ApplyPortraitMigrationBatch();
    }

    public static void ApplyPortraitMigrationBatch()
    {
      string originalScenePath = SceneManager.GetActiveScene().path;

      ApplyPortraitPlayerSettings();
      MigrateBootScene();
      MigrateMainMenuScene();
      MigrateGameplayScene();
      RadioPrefabBuilderEditor.BuildAllPrefabsAndAttach();

      if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
      {
        EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
      }

      AssetDatabase.SaveAssets();
      AssetDatabase.Refresh();
      Debug.Log("[PortraitMigrationEditor] Completed Portrait migration for ProjectSettings, Boot, MainMenu, Gameplay, and Radio UI!");
    }

    [MenuItem("Float Market/Portrait/2. Build PC (Windows) & Android APK", priority = 101)]
    public static void BuildPcAndAndroidMenu()
    {
      List<string> scenes = new List<string>();
      EditorBuildSettingsScene[] configured = EditorBuildSettings.scenes;
      for (int i = 0; i < configured.Length; i++)
      {
        if (configured[i].enabled && !string.IsNullOrEmpty(configured[i].path))
        {
          scenes.Add(configured[i].path);
        }
      }

      if (scenes.Count == 0)
      {
        scenes.Add(BootScenePath);
        scenes.Add(MainMenuScenePath);
        scenes.Add(GameplayScenePath);
      }

      string[] scenePaths = scenes.ToArray();
      Directory.CreateDirectory("Builds/Portrait/PC");
      Directory.CreateDirectory("Builds/Portrait/Android");

      var pcOptions = new BuildPlayerOptions
      {
        scenes = scenePaths,
        locationPathName = "Builds/Portrait/PC/FloatMarket.exe",
        target = BuildTarget.StandaloneWindows64,
        options = BuildOptions.None
      };

      BuildReport pcReport = BuildPipeline.BuildPlayer(pcOptions);
      if (pcReport.summary.result == BuildResult.Succeeded)
      {
        Debug.Log($"[PortraitMigrationEditor] PC Build SUCCEEDED: {pcOptions.locationPathName} ({pcReport.summary.totalSize / (1024f * 1024f):F2} MB, {pcReport.summary.totalTime.TotalSeconds:F1}s)");
      }
      else
      {
        Debug.LogError($"[PortraitMigrationEditor] PC Build FAILED: {pcReport.summary.result} (Errors={pcReport.summary.totalErrors})");
      }

      if (BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
      {
        var androidOptions = new BuildPlayerOptions
        {
          scenes = scenePaths,
          locationPathName = "Builds/Portrait/Android/FloatMarket_Portrait.apk",
          target = BuildTarget.Android,
          options = BuildOptions.None
        };

        BuildReport androidReport = BuildPipeline.BuildPlayer(androidOptions);
        if (androidReport.summary.result == BuildResult.Succeeded)
        {
          Debug.Log($"[PortraitMigrationEditor] Android APK SUCCEEDED: {androidOptions.locationPathName} ({androidReport.summary.totalSize / (1024f * 1024f):F2} MB, {androidReport.summary.totalTime.TotalSeconds:F1}s)");
        }
        else
        {
          Debug.LogError($"[PortraitMigrationEditor] Android Build FAILED: {androidReport.summary.result} (Errors={androidReport.summary.totalErrors})");
        }
      }
      else
      {
        Debug.LogWarning("[PortraitMigrationEditor] Unity Editor lacks Android Build Support module — install it via Unity Hub to build APKs.");
      }
    }

    // ==================== PLAYER SETTINGS ====================

    private static void ApplyPortraitPlayerSettings()
    {
      PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
      PlayerSettings.allowedAutorotateToPortrait = true;
      PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
      PlayerSettings.allowedAutorotateToLandscapeLeft = false;
      PlayerSettings.allowedAutorotateToLandscapeRight = false;

      PlayerSettings.defaultScreenWidth = 540;
      PlayerSettings.defaultScreenHeight = 960;
      PlayerSettings.defaultIsNativeResolution = false;
      PlayerSettings.resizableWindow = true;
      PlayerSettings.fullScreenMode = FullScreenMode.Windowed;

      UnityEngine.Object[] psAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
      if (psAssets != null && psAssets.Length > 0)
      {
        var so = new SerializedObject(psAssets[0]);
        SetIntProp(so, "androidDefaultWindowWidth", 1080);
        SetIntProp(so, "androidDefaultWindowHeight", 1920);
        SetIntProp(so, "androidMinimumWindowWidth", 300);
        SetIntProp(so, "androidMinimumWindowHeight", 400);
        so.ApplyModifiedPropertiesWithoutUndo();
      }
    }

    // ==================== BOOT SCENE ====================

    private static void MigrateBootScene()
    {
      if (!File.Exists(BootScenePath)) return;
      Scene scene = EditorSceneManager.OpenScene(BootScenePath, OpenSceneMode.Single);

      GameObject canvasGo = FindRootObject(scene, "Canvas");
      if (canvasGo == null)
      {
        Debug.LogWarning($"[PortraitMigrationEditor] Canvas not found in {BootScenePath}.");
        return;
      }

      ConfigurePortraitCanvasScaler(canvasGo);

      Transform overlay = canvasGo.transform.Find("BootOverlay");
      Transform safeParent = overlay != null ? overlay : canvasGo.transform;
      RectTransform safeRt = EnsureSafeAreaChild(safeParent, conformX: false, conformY: true);

      Transform logo = FindDescendant(safeParent, "Boot_Logo");
      if (logo is RectTransform logoRt)
      {
        logoRt.SetParent(safeRt, worldPositionStays: false);
        logoRt.anchorMin = new Vector2(0.5f, 0.5f);
        logoRt.anchorMax = new Vector2(0.5f, 0.5f);
        logoRt.pivot = new Vector2(0.5f, 0.5f);
        logoRt.anchoredPosition = Vector2.zero;
        logoRt.sizeDelta = new Vector2(826f, 461f);
        EditorUtility.SetDirty(logoRt);
      }

      EditorSceneManager.MarkSceneDirty(scene);
      EditorSceneManager.SaveScene(scene);
    }

    // ==================== MAIN MENU SCENE ====================

    private static void MigrateMainMenuScene()
    {
      if (!File.Exists(MainMenuScenePath)) return;
      Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);

      GameObject canvasGo = FindRootObject(scene, "Canvas");
      if (canvasGo == null)
      {
        Debug.LogWarning($"[PortraitMigrationEditor] Canvas not found in {MainMenuScenePath}.");
        return;
      }

      ConfigurePortraitCanvasScaler(canvasGo);

      // 1. Keep Bg_KeyArt directly under Canvas (edge-to-edge full screen without distortion via AspectRatioFitter)
      Transform bgKeyArt = FindDescendant(canvasGo.transform, "Bg_KeyArt");
      if (bgKeyArt is RectTransform bgRt)
      {
        bgRt.SetParent(canvasGo.transform, worldPositionStays: false);
        bgRt.SetAsFirstSibling();
        StretchFull(bgRt);

        AssetDatabase.ImportAsset(MainMenuPortraitArtPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        Sprite keyPortrait = AssetDatabase.LoadAssetAtPath<Sprite>(MainMenuPortraitArtPath);
        if (keyPortrait != null)
        {
          var bgImg = bgRt.GetComponent<Image>();
          if (bgImg != null)
          {
            bgImg.sprite = keyPortrait;
            bgImg.preserveAspect = false;
            EditorUtility.SetDirty(bgImg);
          }

          var fitter = bgRt.GetComponent<AspectRatioFitter>() ?? bgRt.gameObject.AddComponent<AspectRatioFitter>();
          fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
          fitter.aspectRatio = keyPortrait.rect.width / Mathf.Max(1f, keyPortrait.rect.height);
          EditorUtility.SetDirty(fitter);
        }
        EditorUtility.SetDirty(bgRt);
      }

      // 2. SafeArea for Main Menu controls
      RectTransform safeRt = EnsureSafeAreaChild(canvasGo.transform, conformX: false, conformY: true);
      if (bgKeyArt != null)
      {
        safeRt.SetSiblingIndex(1);
      }

      Transform logo = FindDescendant(canvasGo.transform, "Logo_Game");
      if (logo is RectTransform logoRt)
      {
        logoRt.SetParent(safeRt, worldPositionStays: false);
        logoRt.anchorMin = new Vector2(0.5f, 1f);
        logoRt.anchorMax = new Vector2(0.5f, 1f);
        logoRt.pivot = new Vector2(0.5f, 0.5f);
        logoRt.anchoredPosition = new Vector2(0f, -340f);
        logoRt.sizeDelta = new Vector2(860f, 480f);
        EditorUtility.SetDirty(logoRt);
      }

      Transform btnPlay = FindDescendant(canvasGo.transform, "Btn_Play");
      if (btnPlay is RectTransform playRt)
      {
        playRt.SetParent(safeRt, worldPositionStays: false);
        playRt.anchorMin = new Vector2(0.5f, 0f);
        playRt.anchorMax = new Vector2(0.5f, 0f);
        playRt.pivot = new Vector2(0.5f, 0.5f);
        playRt.anchoredPosition = new Vector2(0f, 420f);
        playRt.sizeDelta = new Vector2(540f, 128f);
        EditorUtility.SetDirty(playRt);
      }

      Transform btnLevels = FindDescendant(canvasGo.transform, "Btn_Levels");
      if (btnLevels is RectTransform levelsRt)
      {
        levelsRt.SetParent(safeRt, worldPositionStays: false);
        levelsRt.anchorMin = new Vector2(0.5f, 0f);
        levelsRt.anchorMax = new Vector2(0.5f, 0f);
        levelsRt.pivot = new Vector2(0.5f, 0.5f);
        levelsRt.anchoredPosition = new Vector2(0f, 260f);
        levelsRt.sizeDelta = new Vector2(540f, 120f);
        EditorUtility.SetDirty(levelsRt);
      }

      Transform btnSettings = FindDescendant(canvasGo.transform, "Btn_Settings");
      if (btnSettings is RectTransform settingsBtnRt)
      {
        settingsBtnRt.SetParent(safeRt, worldPositionStays: false);
        settingsBtnRt.anchorMin = new Vector2(1f, 1f);
        settingsBtnRt.anchorMax = new Vector2(1f, 1f);
        settingsBtnRt.pivot = new Vector2(0.5f, 0.5f);
        settingsBtnRt.anchoredPosition = new Vector2(-74f, -74f);
        settingsBtnRt.sizeDelta = new Vector2(108f, 108f);
        EditorUtility.SetDirty(settingsBtnRt);
      }

      // 3. Place Panel_LevelSelect directly under Canvas so its map backdrop fills behind notches/gesture bars,
      // confining only Btn_CloseLevels + Grid_Levels inside SafeArea_Levels
      Transform panelLevelSelect = FindDescendant(canvasGo.transform, "Panel_LevelSelect");
      if (panelLevelSelect is RectTransform levelPanelRt)
      {
        levelPanelRt.SetParent(canvasGo.transform, worldPositionStays: false);
        StretchFull(levelPanelRt);

        AssetDatabase.ImportAsset(LevelSelectPortraitArtPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        Sprite mapPortrait = AssetDatabase.LoadAssetAtPath<Sprite>(LevelSelectPortraitArtPath);
        var panelBgImg = levelPanelRt.GetComponent<Image>();
        if (panelBgImg != null && mapPortrait != null)
        {
          panelBgImg.sprite = null;
          panelBgImg.color = new Color(0.949f, 0.831f, 0.573f, 1f); // #F2D492 sand-matched fallback tint
          panelBgImg.raycastTarget = true;
          EditorUtility.SetDirty(panelBgImg);
        }

        if (mapPortrait != null)
        {
          Transform mapBgTr = levelPanelRt.Find("Bg_LevelMap");
          GameObject mapBgGo = mapBgTr != null ? mapBgTr.gameObject : new GameObject("Bg_LevelMap", typeof(RectTransform));
          mapBgGo.layer = UiLayer;
          var mapBgRt = mapBgGo.GetComponent<RectTransform>();
          if (mapBgRt.parent != levelPanelRt) mapBgRt.SetParent(levelPanelRt, false);
          mapBgRt.SetAsFirstSibling();
          StretchFull(mapBgRt);

          var mapImg = mapBgGo.GetComponent<Image>() ?? mapBgGo.AddComponent<Image>();
          mapImg.sprite = mapPortrait;
          mapImg.color = Color.white;
          mapImg.raycastTarget = false;
          mapImg.preserveAspect = false;

          var mapFitter = mapBgGo.GetComponent<AspectRatioFitter>() ?? mapBgGo.AddComponent<AspectRatioFitter>();
          mapFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
          mapFitter.aspectRatio = mapPortrait.rect.width / Mathf.Max(1f, mapPortrait.rect.height);

          EditorUtility.SetDirty(mapBgGo);
        }

        RectTransform safeLevelsRt = EnsureNamedSafeAreaChild(levelPanelRt, "SafeArea_Levels", conformX: false, conformY: true);

        Transform btnCloseLevels = FindDescendant(levelPanelRt, "Btn_CloseLevels");
        if (btnCloseLevels is RectTransform closeLvRt)
        {
          closeLvRt.SetParent(safeLevelsRt, worldPositionStays: false);
          closeLvRt.anchorMin = new Vector2(0f, 1f);
          closeLvRt.anchorMax = new Vector2(0f, 1f);
          closeLvRt.pivot = new Vector2(0.5f, 0.5f);
          closeLvRt.anchoredPosition = new Vector2(78f, -86f);
          closeLvRt.sizeDelta = new Vector2(108f, 108f);
          EditorUtility.SetDirty(closeLvRt);
        }

        Transform gridLevels = FindDescendant(levelPanelRt, "Grid_Levels");
        if (gridLevels is RectTransform gridRt)
        {
          gridRt.SetParent(safeLevelsRt, worldPositionStays: false);
          gridRt.anchorMin = new Vector2(0.5f, 0.5f);
          gridRt.anchorMax = new Vector2(0.5f, 0.5f);
          gridRt.pivot = new Vector2(0.5f, 0.5f);
          gridRt.anchoredPosition = new Vector2(0f, -45f);
          gridRt.sizeDelta = new Vector2(860f, 1180f);

          var grid = gridRt.GetComponent<GridLayoutGroup>();
          if (grid != null)
          {
            grid.cellSize = new Vector2(226f, 152f);
            grid.spacing = new Vector2(36f, 24f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.MiddleCenter;
            EditorUtility.SetDirty(grid);
          }
          EditorUtility.SetDirty(gridRt);
        }

        EditorUtility.SetDirty(levelPanelRt);
      }

      // 4. Keep Panel_Settings directly under Canvas on top so backdrop dim covers outer SafeArea 100%
      Transform panelSettings = FindDescendant(canvasGo.transform, "Panel_Settings");
      if (panelSettings is RectTransform settingsPanelRt)
      {
        settingsPanelRt.SetParent(canvasGo.transform, worldPositionStays: false);
        StretchFull(settingsPanelRt);
        settingsPanelRt.SetAsLastSibling();

        Transform boxSettings = FindDescendant(settingsPanelRt, "Box_Settings");
        if (boxSettings is RectTransform boxRt)
        {
          boxRt.anchorMin = new Vector2(0.5f, 0.5f);
          boxRt.anchorMax = new Vector2(0.5f, 0.5f);
          boxRt.pivot = new Vector2(0.5f, 0.5f);
          boxRt.anchoredPosition = Vector2.zero;
          boxRt.sizeDelta = new Vector2(860f, 620f);
          EditorUtility.SetDirty(boxRt);
        }

        EditorUtility.SetDirty(settingsPanelRt);
      }

      EditorSceneManager.MarkSceneDirty(scene);
      EditorSceneManager.SaveScene(scene);
    }

    // ==================== GAMEPLAY SCENE ====================

    private static void MigrateGameplayScene()
    {
      if (!File.Exists(GameplayScenePath)) return;
      Scene scene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);

      GameObject hudCanvasGo = FindRootObject(scene, "HUD_Canvas");
      if (hudCanvasGo == null)
      {
        Debug.LogWarning($"[PortraitMigrationEditor] HUD_Canvas not found in {GameplayScenePath}.");
        return;
      }

      ConfigurePortraitCanvasScaler(hudCanvasGo);

      RectTransform safeRt = EnsureSafeAreaChild(hudCanvasGo.transform, conformX: true, conformY: true);

      // Remove legacy 3-tab Guide button and obsolete guide/hand components
      Transform legacyGuideBtn = FindDescendant(hudCanvasGo.transform, "Btn_Guide");
      if (legacyGuideBtn != null)
      {
        UnityEngine.Object.DestroyImmediate(legacyGuideBtn.gameObject);
      }
      RemoveLegacyComponentByName(hudCanvasGo, "GameGuideController");
      RemoveLegacyComponentByName(hudCanvasGo, "TutorialHandController");

      // Enable Soft Shadows on Directional Light in Gameplay
      GameObject dirLightGo = FindRootObject(scene, "Directional Light");
      if (dirLightGo != null && dirLightGo.TryGetComponent(out Light dirLight))
      {
        dirLight.shadows = LightShadows.Soft;
        EditorUtility.SetDirty(dirLight);
      }

      // 1. Larger TopHudBar for comfortable mobile touch targets (110x110 buttons; Hint takes far top-right)
      RectTransform topBar = EnsureBarChild(safeRt, "TopHudBar", isTop: true, height: 148f, insetY: 14f, sideMargin: 16f);

      SetChildRect(safeRt, topBar, "Btn_Home", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(55f, 4f), new Vector2(110f, 110f));
      SetChildRect(safeRt, topBar, "Btn_Reset", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(175f, 4f), new Vector2(110f, 110f));
      SetChildRect(safeRt, topBar, "Btn_Undo", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(295f, 4f), new Vector2(110f, 110f));
      SetChildRect(safeRt, topBar, "Btn_Redo", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(415f, 4f), new Vector2(110f, 110f));
      SetChildRect(safeRt, topBar, "Panel_LevelBadge", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-320f, 4f), new Vector2(240f, 104f));
      SetChildRect(safeRt, topBar, "Btn_Hint", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-55f, 10f), new Vector2(110f, 110f));

      // 2. Elevated BottomHudBar with prominent 280x280 Play button clearing SafeArea notches and neighboring bars
      RectTransform bottomBar = EnsureBarChild(safeRt, "BottomHudBar", isTop: false, height: 304f, insetY: 32f, sideMargin: 16f);

      SetChildRect(safeRt, bottomBar, "Panel_BudgetBar", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(239f, 79f), new Vector2(454f, 134f));
      Transform budgetPanelTr = FindDescendant(bottomBar, "Panel_BudgetBar");
      if (budgetPanelTr is RectTransform budgetPanelRt)
      {
        if (budgetPanelRt.TryGetComponent(out Image budgetBgImg))
        {
          budgetBgImg.type = Image.Type.Sliced;
          budgetBgImg.pixelsPerUnitMultiplier = 2.45f;
          EditorUtility.SetDirty(budgetBgImg);
        }
        SetChildRect(budgetPanelRt, budgetPanelRt, "Txt_BudgetCount", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-136f, 0f), new Vector2(116f, 86f));
        SetChildRect(budgetPanelRt, budgetPanelRt, "Btn_ModePlace", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(16f, 0f), new Vector2(82f, 82f));
        SetChildRect(budgetPanelRt, budgetPanelRt, "Btn_ModeErase", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(138f, 0f), new Vector2(82f, 82f));
      }

      SetChildRect(safeRt, bottomBar, "Panel_AnchorBar", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(609f, 79f), new Vector2(254f, 134f));
      Transform anchorPanelTr = FindDescendant(bottomBar, "Panel_AnchorBar");
      if (anchorPanelTr is RectTransform anchorPanelRt)
      {
        if (anchorPanelRt.TryGetComponent(out Image anchorBgImg))
        {
          anchorBgImg.type = Image.Type.Sliced;
          anchorBgImg.pixelsPerUnitMultiplier = 2.45f;
          EditorUtility.SetDirty(anchorBgImg);
        }
        SetChildRect(anchorPanelRt, anchorPanelRt, "Txt_AnchorCount", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-48f, 0f), new Vector2(86f, 86f));
        SetChildRect(anchorPanelRt, anchorPanelRt, "Btn_ModeAnchor", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(46f, 0f), new Vector2(80f, 80f));
      }

      SetChildRect(safeRt, bottomBar, "Panel_TideGauge", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(239f, 225f), new Vector2(454f, 134f));
      Transform tidePanelTr = FindDescendant(bottomBar, "Panel_TideGauge");
      TideProgressBarView tideBarView = null;
      if (tidePanelTr is RectTransform tidePanelRt)
      {
        if (tidePanelRt.TryGetComponent(out Image tideBgImg))
        {
          tideBgImg.type = Image.Type.Sliced;
          tideBgImg.pixelsPerUnitMultiplier = 2.45f;
          EditorUtility.SetDirty(tideBgImg);
        }
        SetChildRect(tidePanelRt, tidePanelRt, "Icon_Tide", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(50f, -48f), new Vector2(38f, 38f));
        SetChildRect(tidePanelRt, tidePanelRt, "Txt_Tide", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(-23f, -28f), new Vector2(-200f, 40f));
        tideBarView = tidePanelRt.GetComponent<TideProgressBarView>() ?? tidePanelRt.gameObject.AddComponent<TideProgressBarView>();
        EditorUtility.SetDirty(tidePanelRt.gameObject);
      }
      SetChildRect(safeRt, bottomBar, "Btn_PlayStop", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-156f, 152f), new Vector2(280f, 280f));
      SetChildRect(safeRt, bottomBar, "Btn_FastForward", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-371f, 225f), new Vector2(118f, 112f));

      Button resetCamBtn = EnsureCameraUtilityButton(bottomBar, "Btn_ResetCamera", new Vector2(-96f, 354f), new Vector2(98f, 98f));
      Button panCamBtn = EnsureCameraUtilityButton(bottomBar, "Btn_PanCamera", new Vector2(-206f, 354f), new Vector2(98f, 98f));

      // 3. Anchor Panel_StatusToast directly below TopHudBar inside SafeArea
      Transform toastTr = FindDescendant(safeRt, "Panel_StatusToast");
      if (toastTr is RectTransform toastRt)
      {
        toastRt.SetParent(safeRt, worldPositionStays: false);
        toastRt.anchorMin = new Vector2(0.5f, 1f);
        toastRt.anchorMax = new Vector2(0.5f, 1f);
        toastRt.pivot = new Vector2(0.5f, 1f);
        toastRt.anchoredPosition = new Vector2(0f, -172f);
        EditorUtility.SetDirty(toastRt);
      }

      // Keep Panel_Victory on top of all other HUD layers
      Transform panelVictory = FindDescendant(safeRt, "Panel_Victory");
      if (panelVictory != null)
      {
        panelVictory.SetAsLastSibling();
        EditorUtility.SetDirty(panelVictory);
      }

      // 4. Wire BoardBuilder3D, PortraitCameraController, PathDrawerInput, and GameplayHUDController references
      GameObject boardGo = FindRootObject(scene, "BoardBuilder");
      PortraitCameraController camCtrl = null;
      if (boardGo != null)
      {
        var boardBuilder = boardGo.GetComponent<BoardBuilder3D>();
        var runner = boardGo.GetComponent<GameplayRunner>();
        var pathDrawer = boardGo.GetComponent<PathDrawerInput>();

        camCtrl = boardGo.GetComponent<PortraitCameraController>();
        if (camCtrl == null) camCtrl = boardGo.AddComponent<PortraitCameraController>();

        if (camCtrl != null)
        {
          var camSo = new SerializedObject(camCtrl);
          SetObjectProp(camSo, "board", boardBuilder);
          SetObjectProp(camSo, "runner", runner);
          SetObjectProp(camSo, "pathDrawer", pathDrawer);
          camSo.ApplyModifiedPropertiesWithoutUndo();
          EditorUtility.SetDirty(camCtrl);
        }

        if (pathDrawer != null)
        {
          var pdSo = new SerializedObject(pathDrawer);
          SetObjectProp(pdSo, "cameraController", camCtrl);
          pdSo.ApplyModifiedPropertiesWithoutUndo();
          EditorUtility.SetDirty(pathDrawer);
        }

        if (boardBuilder != null)
        {
          var bbSo = new SerializedObject(boardBuilder);
          SetBoolProp(bbSo, "rotateBoard90CCW", true);
          SetFloatProp(bbSo, "cameraPitch", 46f);
          SetFloatProp(bbSo, "cameraYaw", 12f);
          SetFloatProp(bbSo, "marginVertical", 0.45f);
          SetFloatProp(bbSo, "marginHorizontal", 0.42f);
          SetFloatProp(bbSo, "badgeHeadroomWorldY", 1.25f);
          SetFloatProp(bbSo, "fallbackTopHudPx", 168f);
          SetFloatProp(bbSo, "fallbackBottomHudPx", 336f);
          SetObjectProp(bbSo, "topHudBar", topBar);
          SetObjectProp(bbSo, "bottomHudBar", bottomBar);
          SetObjectProp(bbSo, "cameraController", camCtrl);
          bbSo.ApplyModifiedPropertiesWithoutUndo();
          EditorUtility.SetDirty(boardBuilder);
        }
      }

      var hudCtrl = hudCanvasGo.GetComponent<GameplayHUDController>();
      if (hudCtrl != null)
      {
        var hudSo = new SerializedObject(hudCtrl);
        SetFloatProp(hudSo, "maxToastTextWidth", 660f);
        SetObjectProp(hudSo, "cameraController", camCtrl);
        SetObjectProp(hudSo, "btnResetCamera", resetCamBtn);
        SetObjectProp(hudSo, "btnPanCamera", panCamBtn);
        if (tideBarView != null) SetObjectProp(hudSo, "tideProgressBar", tideBarView);
        hudSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(hudCtrl);
      }

      // Wire data-driven TutorialManager on HUD_Canvas
      TutorialManager tutMgr = hudCanvasGo.GetComponent<TutorialManager>() ?? hudCanvasGo.AddComponent<TutorialManager>();
      if (tutMgr != null && boardGo != null)
      {
        Shader spotShader = AssetDatabase.LoadAssetAtPath<Shader>(SpotlightShaderPath);
        Sprite handSpr = AssetDatabase.LoadAssetAtPath<Sprite>(HandSpritePath);
        var tutSo = new SerializedObject(tutMgr);
        SetObjectProp(tutSo, "board", boardGo.GetComponent<BoardBuilder3D>());
        SetObjectProp(tutSo, "pathDrawer", boardGo.GetComponent<PathDrawerInput>());
        SetObjectProp(tutSo, "runner", boardGo.GetComponent<GameplayRunner>());
        SetObjectProp(tutSo, "hud", hudCtrl);
        SetObjectProp(tutSo, "hintController", boardGo.GetComponent<HintGhostController>());
        SetObjectProp(tutSo, "cameraController", camCtrl);
        SetObjectProp(tutSo, "hudCanvas", hudCanvasGo.GetComponent<Canvas>());
        SetObjectProp(tutSo, "spotlightShader", spotShader);
        SetObjectProp(tutSo, "handSprite", handSpr);
        tutSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(tutMgr);
      }

      EditorSceneManager.MarkSceneDirty(scene);
      EditorSceneManager.SaveScene(scene);
    }

    [InitializeOnLoadMethod]
    private static void RegisterScreenshotHook()
    {
      EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
      EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
    }

    [MenuItem("Float Market/Visual/Capture Level 1-1 Screenshot", priority = 120)]
    public static void CaptureLevel11ScreenshotMenu()
    {
      Directory.CreateDirectory("docs/images");
      string outPath = Path.GetFullPath("docs/images/shadow_after_1-1.png");

      if (EditorApplication.isPlaying)
      {
        ScreenCapture.CaptureScreenshot(outPath);
        Debug.Log($"[FloatMarket] Captured Play Mode screenshot to: {outPath}");
        return;
      }

      if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        return;

      if (SceneManager.GetActiveScene().path != GameplayScenePath)
      {
        EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);
      }

      GameSession.SelectLevel(0);
      SessionState.SetBool(CaptureSessionKey, true);
      EditorApplication.isPlaying = true;
    }

    private static void HandlePlayModeStateChanged(PlayModeStateChange state)
    {
      if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(CaptureSessionKey, false))
      {
        SessionState.SetBool(CaptureSessionKey, false);
        double triggerAt = EditorApplication.timeSinceStartup + 1.25;
        EditorApplication.CallbackFunction waitAndCapture = null;
        waitAndCapture = () =>
        {
          if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < triggerAt)
            return;

          EditorApplication.update -= waitAndCapture;
          Directory.CreateDirectory("docs/images");
          string outPath = Path.GetFullPath("docs/images/shadow_after_1-1.png");
          ScreenCapture.CaptureScreenshot(outPath);
          Debug.Log($"[FloatMarket] Captured Level 1-1 visual comparison screenshot: {outPath}");
        };
        EditorApplication.update += waitAndCapture;
      }
    }

    private static void RemoveLegacyComponentByName(GameObject go, string typeName)
    {
      if (go == null) return;
      Component[] comps = go.GetComponents<Component>();
      for (int i = comps.Length - 1; i >= 0; i--)
      {
        if (comps[i] != null && comps[i].GetType().Name == typeName)
        {
          UnityEngine.Object.DestroyImmediate(comps[i]);
        }
      }
    }

    // ==================== SCENE / UI UTILITIES ====================

    private static void ConfigurePortraitCanvasScaler(GameObject canvasGo)
    {
      var scaler = canvasGo.GetComponent<CanvasScaler>();
      if (scaler == null) return;
      scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
      scaler.referenceResolution = PortraitReferenceRes;
      scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
      EditorUtility.SetDirty(scaler);
    }

    private static RectTransform EnsureSafeAreaChild(Transform parent, bool conformX, bool conformY)
    {
      return EnsureNamedSafeAreaChild(parent, "SafeArea", conformX, conformY);
    }

    private static RectTransform EnsureNamedSafeAreaChild(Transform parent, string name, bool conformX, bool conformY)
    {
      Transform existing = parent.Find(name);
      GameObject safeGo;
      RectTransform rt;
      if (existing != null)
      {
        safeGo = existing.gameObject;
        rt = safeGo.GetComponent<RectTransform>();
        if (rt == null) rt = safeGo.AddComponent<RectTransform>();
      }
      else
      {
        safeGo = new GameObject(name, typeof(RectTransform));
        safeGo.layer = UiLayer;
        rt = safeGo.GetComponent<RectTransform>();
        rt.SetParent(parent, worldPositionStays: false);
      }

      StretchFull(rt);

      var fitter = safeGo.GetComponent<SafeAreaFitter>();
      if (fitter == null) fitter = safeGo.AddComponent<SafeAreaFitter>();
      var so = new SerializedObject(fitter);
      SetBoolProp(so, "conformX", conformX);
      SetBoolProp(so, "conformY", conformY);
      so.ApplyModifiedPropertiesWithoutUndo();

      EditorUtility.SetDirty(safeGo);
      return rt;
    }

    private static RectTransform EnsureBarChild(RectTransform safeRt, string name, bool isTop, float height, float insetY, float sideMargin)
    {
      Transform existing = safeRt.Find(name);
      GameObject go;
      RectTransform rt;
      if (existing != null)
      {
        go = existing.gameObject;
        rt = go.GetComponent<RectTransform>();
        if (rt == null) rt = go.AddComponent<RectTransform>();
      }
      else
      {
        go = new GameObject(name, typeof(RectTransform));
        go.layer = UiLayer;
        rt = go.GetComponent<RectTransform>();
        rt.SetParent(safeRt, worldPositionStays: false);
      }

      float yAnchor = isTop ? 1f : 0f;
      rt.anchorMin = new Vector2(0f, yAnchor);
      rt.anchorMax = new Vector2(1f, yAnchor);
      rt.pivot = new Vector2(0.5f, yAnchor);
      rt.anchoredPosition = new Vector2(0f, isTop ? -insetY : insetY);
      rt.sizeDelta = new Vector2(-sideMargin * 2f, height);

      EditorUtility.SetDirty(go);
      return rt;
    }

    private static void SetChildRect(
      Transform searchRoot,
      RectTransform targetParent,
      string objectName,
      Vector2 anchorMin,
      Vector2 anchorMax,
      Vector2 pivot,
      Vector2 anchoredPos,
      Vector2 sizeDelta)
    {
      Transform tr = FindDescendant(searchRoot, objectName);
      if (!(tr is RectTransform rt)) return;

      rt.SetParent(targetParent, worldPositionStays: false);
      rt.anchorMin = anchorMin;
      rt.anchorMax = anchorMax;
      rt.pivot = pivot;
      rt.anchoredPosition = anchoredPos;
      rt.sizeDelta = sizeDelta;
      EditorUtility.SetDirty(rt);
    }

    private static Button EnsureCameraUtilityButton(RectTransform bottomBar, string name, Vector2 pos, Vector2 size)
    {
      Transform existing = FindDescendant(bottomBar, name);
      GameObject go;
      RectTransform rt;
      Image img;
      Button btn;
      if (existing != null)
      {
        go = existing.gameObject;
        rt = go.GetComponent<RectTransform>() ?? go.AddComponent<RectTransform>();
        img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
        btn = go.GetComponent<Button>() ?? go.AddComponent<Button>();
      }
      else
      {
        go = new GameObject(name, typeof(RectTransform));
        go.layer = UiLayer;
        rt = go.GetComponent<RectTransform>();
        rt.SetParent(bottomBar, worldPositionStays: false);
        img = go.AddComponent<Image>();
        btn = go.AddComponent<Button>();
        go.AddComponent<UIButtonPunch>();
      }

      rt.anchorMin = new Vector2(1f, 0f);
      rt.anchorMax = new Vector2(1f, 0f);
      rt.pivot = new Vector2(0.5f, 0.5f);
      rt.anchoredPosition = pos;
      rt.sizeDelta = size;

      img.color = Color.white;
      img.raycastTarget = true;
      btn.transition = Selectable.Transition.None;
      if (go.GetComponent<UIButtonPunch>() == null) go.AddComponent<UIButtonPunch>();
      go.SetActive(false);

      EditorUtility.SetDirty(go);
      return btn;
    }

    private static void StretchFull(RectTransform rt)
    {
      rt.anchorMin = Vector2.zero;
      rt.anchorMax = Vector2.one;
      rt.pivot = new Vector2(0.5f, 0.5f);
      rt.offsetMin = Vector2.zero;
      rt.offsetMax = Vector2.zero;
    }

    private static GameObject FindRootObject(Scene scene, string exactName)
    {
      GameObject[] roots = scene.GetRootGameObjects();
      for (int i = 0; i < roots.Length; i++)
      {
        if (roots[i].name == exactName) return roots[i];
      }
      return null;
    }

    private static Transform FindDescendant(Transform root, string exactName)
    {
      if (root == null) return null;
      if (root.name == exactName) return root;
      for (int i = 0; i < root.childCount; i++)
      {
        Transform found = FindDescendant(root.GetChild(i), exactName);
        if (found != null) return found;
      }
      return null;
    }

    private static void SetBoolProp(SerializedObject so, string propName, bool value)
    {
      SerializedProperty p = so.FindProperty(propName);
      if (p != null) p.boolValue = value;
    }

    private static void SetIntProp(SerializedObject so, string propName, int value)
    {
      SerializedProperty p = so.FindProperty(propName);
      if (p != null) p.intValue = value;
    }

    private static void SetFloatProp(SerializedObject so, string propName, float value)
    {
      SerializedProperty p = so.FindProperty(propName);
      if (p != null) p.floatValue = value;
    }

    private static void SetObjectProp(SerializedObject so, string propName, UnityEngine.Object value)
    {
      SerializedProperty p = so.FindProperty(propName);
      if (p != null) p.objectReferenceValue = value;
    }
  }
}
