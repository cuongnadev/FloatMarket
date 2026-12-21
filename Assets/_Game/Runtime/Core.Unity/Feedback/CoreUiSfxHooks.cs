using System;
using UnityEngine;

namespace GheGame.Core.Unity
{
  /// <summary>
  /// Lightweight callback hooks decoupling generic UI/transition widgets in Core.Unity
  /// from game-specific Audio services. Bound at runtime by Composition / AudioManager.
  /// </summary>
  public static class CoreUiSfxHooks
  {
    public static Action PlayButtonClick;
    public static Action PlayCloudWhoosh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetHooks()
    {
      PlayButtonClick = null;
      PlayCloudWhoosh = null;
    }
  }
}
