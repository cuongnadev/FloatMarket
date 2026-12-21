using GheGame.Game.Economy;

namespace GheGame.Contracts.Cosmetics
{
  /// <summary>Applies wake VFX styling from economy specs without cross-feature VFX refs.</summary>
  public interface IWakeVfxService
  {
    void ApplyWakeVfxSpec(WakeVfxSpec spec);
  }
}
