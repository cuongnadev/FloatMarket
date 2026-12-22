using GheGame.Game.Economy;
#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace GheGame.Contracts.Cosmetics
{
  /// <summary>Applies wake VFX styling and triggers preview/celebration effects without cross-feature VFX refs.</summary>
  public interface IWakeVfxService
  {
    void ApplyWakeVfxSpec(WakeVfxSpec spec);
#if UNITY_5_3_OR_NEWER
    void PlayDockCelebration(Transform boat, Transform mother);
    void SpawnWaterRipple(Vector3 pos, float maxScale = 0.62f, float duration = 0.42f, float alpha = 0.55f);
    void SpawnAmbientBurst(Vector3 pos, int count = 2);
#endif
  }
}
