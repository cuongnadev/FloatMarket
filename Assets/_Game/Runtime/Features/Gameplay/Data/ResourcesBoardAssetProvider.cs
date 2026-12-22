using GheGame.Contracts.Assets;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>Loads 3D board prefabs, sprites, and textures from Resources behind IBoardAssetProvider.</summary>
  public sealed class ResourcesBoardAssetProvider : IBoardAssetProvider
  {
    public Texture2D LoadCurrentArrowTexture() => Resources.Load<Texture2D>("Sprites/Board/tex_current_arrow");
    public GameObject LoadBoatPrefab() => Resources.Load<GameObject>("Prefabs/Boat");
    public GameObject LoadMotherPrefab() => Resources.Load<GameObject>("Prefabs/Mother");
    public GameObject LoadBankPrefab() => Resources.Load<GameObject>("Prefabs/Bank_Palm");
    public GameObject LoadBankDecorPrefab() => Resources.Load<GameObject>("Prefabs/Bank_RiverDecor");
    public GameObject LoadHyacinthPrefab() => Resources.Load<GameObject>("Prefabs/Hyacinth");
    public GameObject LoadBellPrefab() => Resources.Load<GameObject>("Prefabs/Bell");
    public GameObject LoadGatePrefab() => Resources.Load<GameObject>("Prefabs/Gate");
    public GameObject LoadCulvertPrefab() => Resources.Load<GameObject>("Prefabs/Culvert");
    public GameObject LoadAnchorPrefab() => Resources.Load<GameObject>("Prefabs/Anchor");
    public GameObject LoadPoleWatermelonPrefab() => Resources.Load<GameObject>("Prefabs/Pole_Watermelon");
    public GameObject LoadPolePineapplePrefab() => Resources.Load<GameObject>("Prefabs/Pole_Pineapple");
    public Sprite LoadWaterGridSprite() => Resources.Load<Sprite>("Sprites/Board/tile_water_grid");
    public Sprite LoadPlayerStraightSprite() => Resources.Load<Sprite>("Sprites/Board/track_player_straight");
    public Sprite LoadPlayerCurveSprite() => Resources.Load<Sprite>("Sprites/Board/track_player_curve");
    public Sprite LoadPlayerSwitchSprite() => Resources.Load<Sprite>("Sprites/Board/track_player_switch");
    public Sprite LoadFixedStraightSprite() => Resources.Load<Sprite>("Sprites/Board/track_fixed_straight");
    public Sprite LoadFixedCurveSprite() => Resources.Load<Sprite>("Sprites/Board/track_fixed_curve");
    public Sprite LoadMergeTSprite() => Resources.Load<Sprite>("Sprites/Board/track_merge_t");
    public Sprite LoadAlertCurrentSprite() => Resources.Load<Sprite>("Sprites/HUD/alert_current");
    public Sprite LoadAlertGateSprite() => Resources.Load<Sprite>("Sprites/HUD/alert_gate");
  }
}
