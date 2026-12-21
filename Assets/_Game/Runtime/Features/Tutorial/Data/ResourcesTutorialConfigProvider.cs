using GheGame.Contracts.Tutorial;
using TMPro;
using UnityEngine;

namespace GheGame.Game.Tutorial
{
  /// <summary>Loads tutorial JSON config and font from Resources behind ITutorialConfigProvider.</summary>
  public sealed class ResourcesTutorialConfigProvider : ITutorialConfigProvider
  {
    public string LoadTutorialConfigJson()
    {
      TextAsset asset = Resources.Load<TextAsset>(TutorialConfigLoader.DefaultResourcePath);
      return asset != null ? asset.text : null;
    }

    public TMP_FontAsset LoadGameFont()
    {
      return Resources.Load<TMP_FontAsset>("Baloo2-Bold SDF");
    }
  }
}
