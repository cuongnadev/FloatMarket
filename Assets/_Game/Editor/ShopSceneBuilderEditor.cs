using System.IO;
using GheGame.Game.Shop;
using GheGame.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GheGame.Editor
{
  /// <summary>
  /// Editor utilities for Float Market v0.2.0 Shop and Daily Rewards setup:
  /// bakes imported .obj 3D props into drop-in prefabs under Resources/Prefabs/Props/,
  /// validates ShopItemCard / Panel_DailyRewards prefab and scene wiring,
  /// and verifies Shop.unity registration in EditorBuildSettings.
  /// </summary>
  public static class ShopSceneBuilderEditor
  {
    private const string ShopScenePath = "Assets/Scenes/Shop.unity";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";
    private const string ShopCardPrefabPath = "Assets/_Game/Prefabs/UI/ShopItemCard.prefab";
    private const string DailyPopupPrefabPath = "Assets/_Game/Prefabs/UI/Panel_DailyRewards.prefab";
    private const string CoinFlyPrefabPath = "Assets/_Game/Prefabs/UI/CoinFly_Overlay.prefab";

    private static readonly (string modelName, string matName)[] PropSpecs =
    {
      ("Pole_Lotus", "Mat_Pole_Lotus"),
      ("Pole_Lantern", "Mat_Pole_Lantern"),
      ("Pole_Apricot", "Mat_Pole_Apricot"),
      ("Prop_DragonProw", "Mat_Prop_DragonProw")
    };

    [MenuItem("Float Market/Shop/1. Bake 3D Prop Prefabs from OBJ", false, 200)]
    public static void BakePropPrefabs()
    {
      string propsDir = "Assets/_Game/Resources/Prefabs/Props";
      if (!Directory.Exists(propsDir))
      {
        Directory.CreateDirectory(propsDir);
      }

      int bakedCount = 0;
      foreach ((string modelName, string matName) in PropSpecs)
      {
        string objPath = $"Assets/_Game/Art/Models/{modelName}/{modelName}.obj";
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
        if (modelAsset == null)
        {
          Debug.LogWarning($"[ShopSceneBuilderEditor] Missing model at {objPath}");
          continue;
        }

        string matPath = $"Assets/_Game/Art/Materials/{matName}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
        instance.name = modelName;

        if (mat != null)
        {
          MeshRenderer[] renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
          for (int i = 0; i < renderers.Length; i++)
          {
            renderers[i].sharedMaterial = mat;
          }
        }

        string prefabPath = $"{propsDir}/{modelName}.prefab";
        PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        Object.DestroyImmediate(instance);
        bakedCount++;
      }

      AssetDatabase.SaveAssets();
      AssetDatabase.Refresh();
      Debug.Log($"[ShopSceneBuilderEditor] Baked {bakedCount}/{PropSpecs.Length} 3D prop prefabs into {propsDir}");
    }

    [MenuItem("Float Market/Shop/2. Verify Shop & Daily Prefab/Scene Wiring", false, 201)]
    public static void VerifyPrefabAndSceneWiring()
    {
      int issues = 0;

      GameObject cardGo = AssetDatabase.LoadAssetAtPath<GameObject>(ShopCardPrefabPath);
      ShopItemCardView cardView = cardGo != null ? cardGo.GetComponent<ShopItemCardView>() : null;
      if (cardView == null)
      {
        Debug.LogError($"[ShopSceneBuilderEditor] Missing ShopItemCardView on {ShopCardPrefabPath}");
        issues++;
      }
      else
      {
        SerializedObject so = new SerializedObject(cardView);
        issues += RequireObjectRef(so, ShopCardPrefabPath, "borderImg", "cardBtn", "cardBgImg", "swatchBgImg", "swatchAccentImg", "swatchIconImg", "tagRoot", "txtTag", "txtName", "txtDesc", "btnAction", "btnActionImg", "actionIconImg", "txtAction");
      }

      GameObject dailyGo = AssetDatabase.LoadAssetAtPath<GameObject>(DailyPopupPrefabPath);
      DailyRewardPopupUI dailyPopup = dailyGo != null ? dailyGo.GetComponent<DailyRewardPopupUI>() : null;
      if (dailyPopup == null)
      {
        Debug.LogError($"[ShopSceneBuilderEditor] Missing DailyRewardPopupUI on {DailyPopupPrefabPath}");
        issues++;
      }
      else
      {
        SerializedObject so = new SerializedObject(dailyPopup);
        issues += RequireObjectRef(so, DailyPopupPrefabPath, "canvasGroup", "boxRt", "btnClose", "txtTitle", "txtWeekBadge", "btnFreezeBadge", "txtFreezeBadge", "txtDateRange", "bannerFreezeSaved", "txtFreezeSaved", "bannerMissedPrompt", "txtMissedPrompt", "btnRecover", "imgRecover", "txtRecover", "btnRestart", "txtRestart", "bannerTampered", "txtTampered", "txtTotalLogins", "txtMilestoneNext", "milestoneFillRt", "claimRowObj", "btnClaim", "imgClaim", "imgClaimCoin", "txtClaim", "toastGo", "txtToast", "sprBtnGreen", "sprBtnCream", "sprIconCoin", "sprIconFreeze", "sprIconLotus", "sprIconChest", "sprIconCheck");
        SerializedProperty slotsProp = so.FindProperty("daySlots");
        if (slotsProp == null || slotsProp.arraySize != 7)
        {
          Debug.LogError($"[ShopSceneBuilderEditor] {DailyPopupPrefabPath} daySlots must have length 7.");
          issues++;
        }
        else
        {
          for (int i = 0; i < 7; i++)
          {
            if (slotsProp.GetArrayElementAtIndex(i).objectReferenceValue == null)
            {
              Debug.LogError($"[ShopSceneBuilderEditor] {DailyPopupPrefabPath} daySlots[{i}] is null.");
              issues++;
            }
          }
        }
      }

      GameObject coinFlyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CoinFlyPrefabPath);
      if (coinFlyPrefab == null)
      {
        Debug.LogError($"[ShopSceneBuilderEditor] Missing prefab: {CoinFlyPrefabPath}");
        issues++;
      }
      else
      {
        CoinFlyVFX coinVfx = coinFlyPrefab.GetComponent<CoinFlyVFX>();
        if (coinVfx == null)
        {
          Debug.LogError($"[ShopSceneBuilderEditor] Missing CoinFlyVFX component on {CoinFlyPrefabPath}");
          issues++;
        }
        else
        {
          SerializedObject coinSo = new SerializedObject(coinVfx);
          issues += RequireObjectRef(coinSo, CoinFlyPrefabPath, "arrivalGlowRt", "arrivalGlowImg", "floatingGainRt", "txtFloatingGain");
          SerializedProperty poolProp = coinSo.FindProperty("coinPool");
          if (poolProp == null || !poolProp.isArray || poolProp.arraySize != 12)
          {
            Debug.LogError($"[ShopSceneBuilderEditor] {CoinFlyPrefabPath} coinPool expected length 12, got {(poolProp != null && poolProp.isArray ? poolProp.arraySize : 0)}");
            issues++;
          }
          else
          {
            for (int i = 0; i < poolProp.arraySize; i++)
            {
              if (poolProp.GetArrayElementAtIndex(i).objectReferenceValue == null)
              {
                Debug.LogError($"[ShopSceneBuilderEditor] {CoinFlyPrefabPath} coinPool[{i}] is null");
                issues++;
              }
            }
          }
        }
      }

      if (!File.Exists(ShopScenePath) || !File.Exists(MainMenuScenePath) || !File.Exists(GameplayScenePath))
      {
        Debug.LogError("[ShopSceneBuilderEditor] Missing MainMenu.unity, Shop.unity, or Gameplay.unity scene file.");
        issues++;
      }
      else if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
      {
        Scene prevScene = SceneManager.GetActiveScene();
        string prevPath = prevScene.path;

        Scene shopScene = EditorSceneManager.OpenScene(ShopScenePath, OpenSceneMode.Single);
        ShopSceneController shopCtrl = Object.FindObjectOfType<ShopSceneController>(true);
        if (shopCtrl == null)
        {
          Debug.LogError($"[ShopSceneBuilderEditor] Missing ShopSceneController in {ShopScenePath}");
          issues++;
        }
        else
        {
          SerializedObject so = new SerializedObject(shopCtrl);
          issues += RequireObjectRef(so, ShopScenePath, "previewStage", "btnBack", "txtTitle", "txtCoins", "txtPreviewLabel", "btnToggleTide", "txtTideToggle", "scrollRect", "gridContent", "cardPrefab", "toastGo", "toastGroup", "txtToast", "sprBtnGreen", "sprBtnAmber", "sprBtnCream", "sprIconCoin", "sprIconCheck", "sprIconFallback");
          SerializedProperty iconsProp = so.FindProperty("itemIcons");
          if (iconsProp == null || iconsProp.arraySize < 18)
          {
            Debug.LogError($"[ShopSceneBuilderEditor] {ShopScenePath} itemIcons must contain all 18 item entries.");
            issues++;
          }
        }

        Scene menuScene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
        MainMenuController menuCtrl = Object.FindObjectOfType<MainMenuController>(true);
        if (menuCtrl == null)
        {
          Debug.LogError($"[ShopSceneBuilderEditor] Missing MainMenuController in {MainMenuScenePath}");
          issues++;
        }
        else
        {
          SerializedObject so = new SerializedObject(menuCtrl);
          issues += RequireObjectRef(so, MainMenuScenePath, "dailyPopup", "txtCoinBalance", "btnStreakBadge", "txtStreakBadge", "imgStreakIcon", "btnShop", "btnDaily", "coinPillRect", "coinFlyVfx");
        }

        Scene gameplayScene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);
        GameplayHUDController hudCtrl = Object.FindObjectOfType<GameplayHUDController>(true);
        if (hudCtrl == null)
        {
          Debug.LogError($"[ShopSceneBuilderEditor] Missing GameplayHUDController in {GameplayScenePath}");
          issues++;
        }
        else
        {
          SerializedObject hudSo = new SerializedObject(hudCtrl);
          issues += RequireObjectRef(hudSo, GameplayScenePath,
            "panelWinCoinBanner", "winCoinBannerGroup", "txtWinCoinAmount",
            "txtWinCoinSub", "winWalletPillRt", "txtWinWalletTotal", "coinFlyVfx");
        }

        if (!string.IsNullOrEmpty(prevPath) && prevPath != shopScene.path && prevPath != menuScene.path && prevPath != gameplayScene.path && File.Exists(prevPath))
        {
          EditorSceneManager.OpenScene(prevPath, OpenSceneMode.Single);
        }
      }

      if (issues == 0)
      {
        Debug.Log("[ShopSceneBuilderEditor] Shop & Daily Prefab/Scene wiring verified cleanly (0 issues).");
      }
      else
      {
        Debug.LogError($"[ShopSceneBuilderEditor] Wiring check found {issues} issue(s).");
      }
    }

    private static int RequireObjectRef(SerializedObject so, string assetLabel, params string[] fieldNames)
    {
      int errs = 0;
      for (int i = 0; i < fieldNames.Length; i++)
      {
        SerializedProperty p = so.FindProperty(fieldNames[i]);
        if (p == null || p.objectReferenceValue == null)
        {
          Debug.LogError($"[ShopSceneBuilderEditor] Missing reference '{fieldNames[i]}' on {assetLabel}");
          errs++;
        }
      }
      return errs;
    }

    [MenuItem("Float Market/Shop/3. Verify Shop & MainMenu Build Setup", false, 202)]
    public static void VerifyBuildSettings()
    {
      EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
      bool found = false;
      for (int i = 0; i < scenes.Length; i++)
      {
        if (scenes[i].path == ShopScenePath)
        {
          found = true;
          if (!scenes[i].enabled)
          {
            scenes[i].enabled = true;
            EditorBuildSettings.scenes = scenes;
          }
          break;
        }
      }

      if (!found && File.Exists(ShopScenePath))
      {
        var updated = new EditorBuildSettingsScene[scenes.Length + 1];
        for (int i = 0; i < scenes.Length; i++) updated[i] = scenes[i];
        updated[scenes.Length] = new EditorBuildSettingsScene(ShopScenePath, true);
        EditorBuildSettings.scenes = updated;
        Debug.Log($"[ShopSceneBuilderEditor] Registered {ShopScenePath} in EditorBuildSettings.");
      }
      else
      {
        Debug.Log($"[ShopSceneBuilderEditor] Build setup verified: {ShopScenePath} registered={found}.");
      }
    }
  }
}
