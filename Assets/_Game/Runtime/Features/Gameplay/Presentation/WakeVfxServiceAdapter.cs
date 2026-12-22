using GheGame.Contracts.Cosmetics;
using GheGame.Game.Economy;
using UnityEngine;

namespace GheGame.Game.Gameplay
{
  /// <summary>Implements IWakeVfxService delegating to GameplayVFX.</summary>
  public sealed class WakeVfxServiceAdapter : IWakeVfxService
  {
    public void ApplyWakeVfxSpec(WakeVfxSpec spec) => GameplayVFX.ApplyWakeVfxSpec(spec);
    public void PlayDockCelebration(Transform boat, Transform mother) => GameplayVFX.PlayDockCelebration(boat, mother);
    public void SpawnWaterRipple(Vector3 pos, float maxScale = 0.62f, float duration = 0.42f, float alpha = 0.55f) =>
      GameplayVFX.SpawnWaterRipple(pos, maxScale, duration, alpha);
    public void SpawnAmbientBurst(Vector3 pos, int count = 2) => GameplayVFX.SpawnAmbientBurst(pos, count);
  }
}
