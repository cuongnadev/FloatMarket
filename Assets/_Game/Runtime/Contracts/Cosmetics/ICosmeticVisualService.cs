#if UNITY_5_3_OR_NEWER
using GheGame.Game.Economy;
using UnityEngine;

namespace GheGame.Contracts.Cosmetics
{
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

    void ApplyBoatSkin(GameObject boatGo, int boatNumber, string skinId, BoatSkinSpec spec);
    void ApplyMotherSkin(GameObject motherGo, string skinId, BoatSkinSpec spec);
    void ApplyBoatProp(GameObject boatGo, string propId, BoatPropSpec spec);
    void ApplyMotherProp(GameObject motherGo, string propId, BoatPropSpec spec);
    void CreateOrUpdateBoatBadge(GameObject boatGo, int boatNumber);
    void ClearMaterialCache();
  }
}
#endif
