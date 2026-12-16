using System;
using System.Collections.Generic;
using GheGame.Game.Economy;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>
  /// Shared zero-GC cosmetic pipeline consumed identically by BoardBuilder3D (Gameplay)
  /// and ShopPreviewStage3D (Shop Live 3D Stage). Applies River Themes, Boat Skins,
  /// and 3D Boat/Mother Props without touching GheGame.Core logic.
  /// </summary>
  public static class CosmeticThemeApplier
  {
    private const string PropInstanceName = "CosmeticProp";
    private const string OriginalMotherKey = "__original_mother__";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticCache()
    {
      CachedBoatMaterials.Clear();
      CachedMotherMaterials.Clear();
    }

    /// <summary>Destroys runtime-cloned boat and mother materials and clears static lookup caches.</summary>
    public static void ClearMaterialCache()
    {
      foreach (var kv in CachedBoatMaterials)
      {
        if (kv.Value != null) UnityEngine.Object.Destroy(kv.Value);
      }
      CachedBoatMaterials.Clear();

      foreach (var kv in CachedMotherMaterials)
      {
        if (!string.Equals(kv.Key, OriginalMotherKey, StringComparison.Ordinal) && kv.Value != null)
        {
          UnityEngine.Object.Destroy(kv.Value);
        }
      }
      CachedMotherMaterials.Clear();
    }

    private static readonly int PropHighDeepColor = Shader.PropertyToID("_HighDeepColor");
    private static readonly int PropHighShallowColor = Shader.PropertyToID("_HighShallowColor");
    private static readonly int PropLowDeepColor = Shader.PropertyToID("_LowDeepColor");
    private static readonly int PropLowShallowColor = Shader.PropertyToID("_LowShallowColor");
    private static readonly int PropSandBedColor = Shader.PropertyToID("_SandBedColor");
    private static readonly int PropRippleColor = Shader.PropertyToID("_RippleColor");
    private static readonly int PropSparkleColor = Shader.PropertyToID("_SparkleColor");
    private static readonly int PropShadowTint = Shader.PropertyToID("_ShadowTint");
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
    private static readonly int PropUseTexture = Shader.PropertyToID("_UseTexture");

    private static readonly Dictionary<string, Material> CachedBoatMaterials =
      new Dictionary<string, Material>(24, StringComparer.Ordinal);

    private static readonly Dictionary<string, Material> CachedMotherMaterials =
      new Dictionary<string, Material>(8, StringComparer.Ordinal);

    public static void ApplyRiverTheme(
      RiverThemeSpec spec,
      Material matWater,
      Material matShoal,
      Material matBankSand,
      Camera cam,
      Light dirLight,
      out Color resolvedBgColor)
    {
      spec ??= new RiverThemeSpec();

      resolvedBgColor = ParseColor(spec.cameraBgHex, new Color(0.165f, 0.420f, 0.455f, 1f));
      if (cam != null)
      {
        cam.backgroundColor = resolvedBgColor;
      }

      if (matWater != null)
      {
        SetColorIfHas(matWater, PropHighDeepColor, ParseColor(spec.highDeepHex, new Color(0.105f, 0.355f, 0.405f, 1f)));
        SetColorIfHas(matWater, PropHighShallowColor, ParseColor(spec.highShallowHex, new Color(0.148f, 0.448f, 0.498f, 1f)));
        SetColorIfHas(matWater, PropLowDeepColor, ParseColor(spec.lowDeepHex, new Color(0.215f, 0.520f, 0.490f, 1f)));
        SetColorIfHas(matWater, PropLowShallowColor, ParseColor(spec.lowShallowHex, new Color(0.315f, 0.640f, 0.575f, 1f)));
        SetColorIfHas(matWater, PropSandBedColor, ParseColor(spec.sandBedHex, new Color(0.785f, 0.695f, 0.485f, 1f)));
        SetColorIfHas(matWater, PropRippleColor, ParseColor(spec.rippleHex, new Color(0.780f, 0.955f, 0.960f, 1f)));
        SetColorIfHas(matWater, PropSparkleColor, ParseColor(spec.sparkleHex, new Color(0.980f, 0.990f, 0.920f, 1f)));
        SetColorIfHas(matWater, PropShadowTint, ParseColor(spec.shadowTintHex, new Color(0.600f, 0.720f, 0.760f, 1f)));
      }

      if (matShoal != null)
      {
        SetColorIfHas(matShoal, PropBaseColor, ParseColor(spec.shoalBaseHex, new Color(0.898f, 0.765f, 0.557f, 1f)));
        SetColorIfHas(matShoal, PropShadowTint, ParseColor(spec.shoalShadowHex, new Color(0.769f, 0.627f, 0.424f, 1f)));
      }

      if (matBankSand != null)
      {
        SetColorIfHas(matBankSand, PropBaseColor, ParseColor(spec.bankSandBaseHex, new Color(0.898f, 0.765f, 0.557f, 1f)));
        SetColorIfHas(matBankSand, PropShadowTint, ParseColor(spec.bankSandShadowHex, new Color(0.784f, 0.643f, 0.431f, 1f)));
      }

      if (dirLight != null)
      {
        dirLight.color = ParseColor(spec.lightColorHex, new Color(1f, 0.992f, 0.969f, 1f));
      }
    }

    public static Material GetOrCreateBoatMaterial(
      string skinId,
      BoatSkinSpec spec,
      int boatN,
      Material fallbackMat)
    {
      string effectiveId = string.IsNullOrEmpty(skinId) ? EconomyDefaults.BoatDefaultId : skinId;
      string cacheKey = $"{effectiveId}_{boatN}";
      if (CachedBoatMaterials.TryGetValue(cacheKey, out Material cached) && cached != null)
      {
        return cached;
      }

      Texture2D skinTex = null;
      if (spec != null && !string.IsNullOrEmpty(spec.texturePrefix))
      {
        skinTex = Resources.Load<Texture2D>($"{spec.texturePrefix}_boat{boatN}");
      }

      if (skinTex == null &&
          (spec == null || string.Equals(effectiveId, EconomyDefaults.BoatDefaultId, StringComparison.Ordinal)))
      {
        return fallbackMat;
      }

      string baseHex = "#D93829";
      string shadowHex = "#8F6A5E";
      if (spec != null)
      {
        switch (boatN)
        {
          case 1:
            baseHex = spec.boat1BaseHex;
            shadowHex = spec.boat1ShadowHex;
            break;
          case 2:
            baseHex = spec.boat2BaseHex;
            shadowHex = spec.boat2ShadowHex;
            break;
          default:
            baseHex = spec.boat3BaseHex;
            shadowHex = spec.boat3ShadowHex;
            break;
        }
      }

      Material clone = fallbackMat != null
        ? new Material(fallbackMat)
        : new Material(Shader.Find("FloatMarket/ToonOutline") ?? Shader.Find("Universal Render Pipeline/Lit"));
      clone.name = $"Mat_BoatSkin_{cacheKey}";
      SetColorIfHas(clone, PropShadowTint, ParseColor(shadowHex, new Color(0.68f, 0.58f, 0.54f, 1f)));

      if (skinTex != null)
      {
        if (clone.HasProperty(PropMainTex)) clone.SetTexture(PropMainTex, skinTex);
        if (clone.HasProperty(PropUseTexture)) clone.SetFloat(PropUseTexture, 1f);
        SetColorIfHas(clone, PropBaseColor, Color.white);
      }
      else
      {
        if (clone.HasProperty(PropUseTexture)) clone.SetFloat(PropUseTexture, 0f);
        SetColorIfHas(clone, PropBaseColor, ParseColor(baseHex, Color.white));
      }

      CachedBoatMaterials[cacheKey] = clone;
      return clone;
    }

    public static void ApplyMotherMaterial(
      Transform motherRoot,
      string skinId,
      BoatSkinSpec spec)
    {
      if (motherRoot == null) return;
      MeshRenderer mr = motherRoot.GetComponentInChildren<MeshRenderer>();
      if (mr == null) return;

      Material currentMat = mr.sharedMaterial;
      if (currentMat == null) return;

      if (!CachedMotherMaterials.TryGetValue(OriginalMotherKey, out Material defaultMat) || defaultMat == null)
      {
        defaultMat = currentMat;
        CachedMotherMaterials[OriginalMotherKey] = defaultMat;
      }

      string effectiveId = string.IsNullOrEmpty(skinId) ? EconomyDefaults.BoatDefaultId : skinId;
      Texture2D skinTex = (spec != null && !string.IsNullOrEmpty(spec.texturePrefix))
        ? Resources.Load<Texture2D>($"{spec.texturePrefix}_mother")
        : null;

      if (skinTex == null &&
          (spec == null || string.Equals(effectiveId, EconomyDefaults.BoatDefaultId, StringComparison.Ordinal)))
      {
        mr.sharedMaterial = defaultMat;
        return;
      }

      if (!CachedMotherMaterials.TryGetValue(effectiveId, out Material tintedMat) || tintedMat == null)
      {
        tintedMat = new Material(defaultMat) { name = $"Mat_Mother_{effectiveId}" };
        SetColorIfHas(tintedMat, PropShadowTint, ParseColor(spec != null ? spec.motherShadowHex : "#997A6E", new Color(0.68f, 0.58f, 0.54f, 1f)));
        if (skinTex != null)
        {
          if (tintedMat.HasProperty(PropMainTex)) tintedMat.SetTexture(PropMainTex, skinTex);
          if (tintedMat.HasProperty(PropUseTexture)) tintedMat.SetFloat(PropUseTexture, 1f);
          SetColorIfHas(tintedMat, PropBaseColor, Color.white);
        }
        else
        {
          SetColorIfHas(tintedMat, PropBaseColor, ParseColor(spec != null ? spec.motherBaseHex : "#FFFFFF", Color.white));
        }
        CachedMotherMaterials[effectiveId] = tintedMat;
      }

      mr.sharedMaterial = tintedMat;
    }

    public static void AttachSmallBoatProp(
      Transform boatRoot,
      string propId,
      BoatPropSpec spec,
      string goods,
      GameObject defaultWatermelonPrefab,
      GameObject defaultPineapplePrefab,
      Vector3 poleLocalOffset,
      float poleLocalScale)
    {
      if (boatRoot == null) return;
      ClearExistingProp(boatRoot);

      string key = spec != null && !string.IsNullOrEmpty(spec.propKey) ? spec.propKey : "fruit_default";
      if (string.Equals(key, "fruit_default", StringComparison.Ordinal))
      {
        SpawnDefaultFruitPole(boatRoot, goods, defaultWatermelonPrefab, defaultPineapplePrefab, poleLocalOffset, poleLocalScale, PropInstanceName);
        return;
      }

      if (string.Equals(propId, "prop_dragon_prow", StringComparison.Ordinal) ||
          string.Equals(key, "Prop_DragonProw", StringComparison.Ordinal))
      {
        // Mount standard fruit pole + golden dragon crest trim on the small boat bow (clear of BoatNumberBadge)
        var holder = new GameObject(PropInstanceName);
        holder.transform.SetParent(boatRoot, false);
        SpawnDefaultFruitPole(holder.transform, goods, defaultWatermelonPrefab, defaultPineapplePrefab, poleLocalOffset, poleLocalScale, "FruitPole");

        GameObject trim = ShopPropMeshFactory.SpawnProp("Prop_DragonTrim", holder.transform, "BowTrim");
        if (trim != null)
        {
          trim.transform.localPosition = new Vector3(0.42f, 0.11f, 0f);
          trim.transform.localScale = Vector3.one * 0.72f;
        }
        return;
      }

      GameObject prop = ShopPropMeshFactory.SpawnProp(key, boatRoot, PropInstanceName);
      if (prop != null)
      {
        prop.transform.localPosition = poleLocalOffset;
        prop.transform.localScale = Vector3.one * poleLocalScale;
      }
      else
      {
        SpawnDefaultFruitPole(boatRoot, goods, defaultWatermelonPrefab, defaultPineapplePrefab, poleLocalOffset, poleLocalScale, PropInstanceName);
      }
    }

    public static void AttachMotherBoatProp(
      Transform motherRoot,
      string propId,
      BoatPropSpec spec)
    {
      if (motherRoot == null) return;
      ClearExistingProp(motherRoot);

      string key = spec != null && !string.IsNullOrEmpty(spec.propKey) ? spec.propKey : "fruit_default";
      if (string.Equals(key, "fruit_default", StringComparison.Ordinal))
      {
        return;
      }

      GameObject prop = ShopPropMeshFactory.SpawnProp(key, motherRoot, PropInstanceName);
      if (prop == null) return;

      if (string.Equals(propId, "prop_dragon_prow", StringComparison.Ordinal) ||
          string.Equals(key, "Prop_DragonProw", StringComparison.Ordinal))
      {
        // Mount directly onto the bow (+X) below Badge_MotherGoal so the ĐÍCH/GOAL badge remains 100% readable
        prop.transform.localPosition = new Vector3(0.45f, 0.13f, 0f);
        prop.transform.localScale = Vector3.one * 0.62f;
      }
      else
      {
        // Mount accent pole on the stern-port gunwale away from Badge_MotherGoal
        prop.transform.localPosition = new Vector3(-0.38f, 0.16f, 0.12f);
        prop.transform.localScale = Vector3.one * 0.46f;
      }
    }

    private static void SpawnDefaultFruitPole(
      Transform parent,
      string goods,
      GameObject watermelonPrefab,
      GameObject pineapplePrefab,
      Vector3 offset,
      float scale,
      string objName)
    {
      GameObject prefab = string.Equals(goods, "pineapple", StringComparison.OrdinalIgnoreCase)
        ? pineapplePrefab
        : watermelonPrefab;
      if (prefab == null) return;

      GameObject pole = UnityEngine.Object.Instantiate(prefab, parent, false);
      pole.name = objName;
      pole.transform.localPosition = offset;
      pole.transform.localScale = Vector3.one * scale;
    }

    private static void ClearExistingProp(Transform parent)
    {
      for (int i = parent.childCount - 1; i >= 0; i--)
      {
        Transform child = parent.GetChild(i);
        if (child != null && string.Equals(child.name, PropInstanceName, StringComparison.Ordinal))
        {
          child.gameObject.SetActive(false);
          child.SetParent(null);
          UnityEngine.Object.Destroy(child.gameObject);
        }
      }
    }

    public static Color ParseColor(string hex, Color fallback)
    {
      if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color col))
      {
        return col;
      }
      return fallback;
    }

    private static void SetColorIfHas(Material mat, int propId, Color col)
    {
      if (mat != null && mat.HasProperty(propId))
      {
        mat.SetColor(propId, col);
      }
    }
  }
}
