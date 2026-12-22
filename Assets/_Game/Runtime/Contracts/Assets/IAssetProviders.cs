#if UNITY_5_3_OR_NEWER
using UnityEngine;

namespace GheGame.Contracts.Assets
{
  /// <summary>Asset loading contract for 3D board prefabs, sprites, and textures.</summary>
  public interface IBoardAssetProvider
  {
    Texture2D LoadCurrentArrowTexture();
    GameObject LoadBoatPrefab();
    GameObject LoadMotherPrefab();
    GameObject LoadBankPrefab();
    GameObject LoadBankDecorPrefab();
    GameObject LoadHyacinthPrefab();
    GameObject LoadBellPrefab();
    GameObject LoadGatePrefab();
    GameObject LoadCulvertPrefab();
    GameObject LoadAnchorPrefab();
    GameObject LoadPoleWatermelonPrefab();
    GameObject LoadPolePineapplePrefab();
    Sprite LoadWaterGridSprite();
    Sprite LoadPlayerStraightSprite();
    Sprite LoadPlayerCurveSprite();
    Sprite LoadPlayerSwitchSprite();
    Sprite LoadFixedStraightSprite();
    Sprite LoadFixedCurveSprite();
    Sprite LoadMergeTSprite();
    Sprite LoadAlertCurrentSprite();
    Sprite LoadAlertGateSprite();
  }

  /// <summary>Asset loading contract for cosmetic textures and boat prop prefabs.</summary>
  public interface ICosmeticAssetProvider
  {
    Texture2D LoadBoatSkinTexture(string texturePrefix, int boatNumber);
    Texture2D LoadMotherSkinTexture(string texturePrefix);
    GameObject LoadPropPrefab(string propKey);
  }

  /// <summary>Asset loading contract for cloud transition sprites.</summary>
  public interface ICloudTransitionAssetProvider
  {
    Sprite LoadCloudSprite(string resourcePath);
    Texture2D LoadCloudTexture(string resourcePath);
  }

  /// <summary>Asset loading contract for audio clips and catalog assets.</summary>
  public interface IAudioAssetProvider
  {
    T LoadAudioCatalog<T>() where T : ScriptableObject;
    AudioClip LoadFallbackAudioClip(string clipName);
  }
}
#endif
