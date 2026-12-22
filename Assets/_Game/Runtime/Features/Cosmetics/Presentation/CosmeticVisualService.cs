using GheGame.Contracts.Cosmetics;
using GheGame.Game.Economy;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>Implements ICosmeticVisualService using CosmeticThemeApplier, ShopPropMeshFactory, and BoatNumberBadge.</summary>
  public sealed class CosmeticVisualService : ICosmeticVisualService
  {
    public void ApplyRiverTheme(
      RiverThemeSpec spec,
      Material matWater,
      Material matBankSand,
      Camera targetCam,
      Light dirLight,
      out Color cameraBgColor)
    {
      CosmeticThemeApplier.ApplyRiverTheme(spec, matWater, matBankSand, targetCam, dirLight, out cameraBgColor);
    }

    public Material GetOrCreateBoatMaterial(string skinId, BoatSkinSpec spec, int boatNumber, Material fallbackMat)
    {
      return CosmeticThemeApplier.GetOrCreateBoatMaterial(skinId, spec, boatNumber, fallbackMat);
    }

    public void ApplyMotherMaterial(Transform motherRoot, string skinId, BoatSkinSpec spec)
    {
      CosmeticThemeApplier.ApplyMotherMaterial(motherRoot, skinId, spec);
    }

    public void AttachSmallBoatProp(
      Transform boatRoot,
      string propId,
      BoatPropSpec spec,
      string goods,
      GameObject defaultWatermelonPrefab,
      GameObject defaultPineapplePrefab,
      Vector3 localOffset,
      float localScale)
    {
      CosmeticThemeApplier.AttachSmallBoatProp(
        boatRoot, propId, spec, goods, defaultWatermelonPrefab, defaultPineapplePrefab, localOffset, localScale);
    }

    public void AttachMotherBoatProp(Transform motherRoot, string propId, BoatPropSpec spec)
    {
      CosmeticThemeApplier.AttachMotherBoatProp(motherRoot, propId, spec);
    }

    public IBoatBadgeHandle AttachBoatBadge(Transform boatRoot, int boatNumber)
    {
      return BoatNumberBadge.Attach(boatRoot, boatNumber);
    }

    public void AttachMotherGoalBadge(Transform motherRoot)
    {
      BoatNumberBadge.AttachMotherGoal(motherRoot);
    }

    public void ClearMaterialCache()
    {
      CosmeticThemeApplier.ClearMaterialCache();
      ShopPropMeshFactory.ClearMaterialCache();
    }
  }
}
