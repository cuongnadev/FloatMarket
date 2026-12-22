using GheGame.Contracts.Assets;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>Loads boat skin textures and prop prefabs from Resources behind ICosmeticAssetProvider.</summary>
  public sealed class ResourcesCosmeticAssetProvider : ICosmeticAssetProvider
  {
    public Texture2D LoadBoatSkinTexture(string texturePrefix, int boatNumber)
    {
      if (string.IsNullOrEmpty(texturePrefix)) return null;
      return Resources.Load<Texture2D>($"{texturePrefix}_boat{boatNumber}");
    }

    public Texture2D LoadMotherSkinTexture(string texturePrefix)
    {
      if (string.IsNullOrEmpty(texturePrefix)) return null;
      return Resources.Load<Texture2D>($"{texturePrefix}_mother");
    }

    public GameObject LoadPropPrefab(string propKey)
    {
      if (string.IsNullOrEmpty(propKey)) return null;
      return Resources.Load<GameObject>("Prefabs/Props/" + propKey);
    }
  }
}
