#if UNITY_5_3_OR_NEWER
using GheGame.Game.Economy;
using UnityEngine;

namespace GheGame.Contracts.Cosmetics
{
  public interface IBoatBadgeHandle
  {
    void SetWaitCount(int waitTicks);
    void SetVisible(bool visible);
  }

  /// <summary>
  /// Shared 3D cosmetic rendering contract so Shop and Gameplay consume Cosmetics
  /// without direct Feature-to-Feature references.
  /// </summary>
  public interface ICosmeticVisualService
  {
    void ApplyRiverTheme(
      RiverThemeSpec spec,
      Material matWater,
      Material matBankSand,
      Camera targetCam,
      Light dirLight,
      out Color cameraBgColor);

    Material GetOrCreateBoatMaterial(string skinId, BoatSkinSpec spec, int boatNumber, Material fallbackMat);
    void ApplyMotherMaterial(Transform motherRoot, string skinId, BoatSkinSpec spec);
    void AttachSmallBoatProp(
      Transform boatRoot,
      string propId,
      BoatPropSpec spec,
      string goods,
      GameObject defaultWatermelonPrefab,
      GameObject defaultPineapplePrefab,
      Vector3 localOffset,
      float localScale);
    void AttachMotherBoatProp(Transform motherRoot, string propId, BoatPropSpec spec);
    IBoatBadgeHandle AttachBoatBadge(Transform boatRoot, int boatNumber);
    void AttachMotherGoalBadge(Transform motherRoot);
    void ClearMaterialCache();
  }
}
#endif
