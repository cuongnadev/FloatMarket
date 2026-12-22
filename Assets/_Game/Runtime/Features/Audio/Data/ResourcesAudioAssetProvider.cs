using GheGame.Contracts.Assets;
using UnityEngine;

namespace GheGame.Game.Audio
{
  /// <summary>Loads AudioLibrary and fallback audio clips from Resources.</summary>
  public sealed class ResourcesAudioAssetProvider : IAudioAssetProvider
  {
    public T LoadAudioCatalog<T>() where T : ScriptableObject
    {
      return Resources.Load<T>("AudioLibrary");
    }

    public AudioClip LoadFallbackAudioClip(string clipName)
    {
      if (string.IsNullOrEmpty(clipName)) return null;
      return Resources.Load<AudioClip>("Audio/" + clipName);
    }
  }
}
