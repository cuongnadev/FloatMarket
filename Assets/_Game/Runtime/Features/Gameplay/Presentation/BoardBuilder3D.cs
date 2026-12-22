using System.Collections;
using System.Collections.Generic;
using GheGame.Contracts.Assets;
using GheGame.Contracts.Cosmetics;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Gameplay;
using GheGame.Core;
using GheGame.Data;
using GheGame.Game.Economy;
using GheGame.Game.Gameplay;
using GheGame.Game.UI;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>
  /// Loads Level JSON and generates the 3D Mekong board (animated river surface, viewport-filling sand banks,
  /// coconut palm forest, river tile grid, dual-tone rippling waterway lanes with buoys/stakes,
  /// Swift Current flow decals, Water Hyacinth clusters, 3D Anchors, boats, number badges, fruit poles, dock markers, and GOAL banner),
  /// framing the orthographic camera between the Portrait Top and Bottom HUD bars.
  /// </summary>
  public partial class BoardBuilder3D : MonoBehaviour
  {
    /// <summary>Standard world Y elevation so both small boats and the Mother Boat sit flush on the river channel.</summary>
    public const float BoatWaterY = -0.040f;
    /// <summary>Default scrolling speed for Swift Current arrows (configurable in Inspector).</summary>
    public const float DefaultCurrentScrollSpeed = 1.25f;

    [Header("Level Loading")]
    [SerializeField] private bool useSessionLevel = true;
    [SerializeField] private string levelId = "w1-01";

    [Header("Boat Hull Materials (from Art/Materials)")]
    [SerializeField] private Material matBoatRed;
    [SerializeField] private Material matBoatYellow;
    [SerializeField] private Material matBoatBlue;

    [Header("Visual Scale Tuning (Live Editable in Play Mode)")]
    [SerializeField] private float boatScale = 0.96f;
    [SerializeField] private float motherScale = 1.25f;
    [SerializeField] private float bankScale = 1.0f;
    [SerializeField] private float anchorScale = 0.68f;
    [SerializeField] private float currentScrollSpeed = DefaultCurrentScrollSpeed;
    [SerializeField] private Vector3 poleLocalOffset = new Vector3(-0.32f, 0.14f, 0.08f);
    [SerializeField] private float poleLocalScale = 0.65f;

    [Header("Portrait Camera View & Framing")]
    [SerializeField] private bool rotateBoard90CCW = true;
    [SerializeField] private float cameraPitch = 46f;
    [SerializeField] private float cameraYaw = 12f;
    [SerializeField] private float minOrthoSize = 2.30f;
    [SerializeField] private float marginVertical = 0.45f;
    [SerializeField] private float marginHorizontal = 0.42f;
    [SerializeField] private float badgeHeadroomWorldY = 1.25f;

    [Header("Usable Viewport Between Top HUD & Bottom HUD")]
    [SerializeField] private RectTransform topHudBar;
    [SerializeField] private RectTransform bottomHudBar;
    [SerializeField] private PortraitCameraController cameraController;
    [SerializeField] private float fallbackTopHudPx = 168f;
    [SerializeField] private float fallbackBottomHudPx = 312f;
    [SerializeField] private float hudBoardGapFrac = 0.015f;

    public Level CurrentLevel { get; private set; }
    public Dictionary<int, Transform> BoatTransforms { get; } = new Dictionary<int, Transform>();
    public Transform DynamicRoot => _dynamicRoot;
    public Transform MotherTransform { get; private set; }
    public float BoatBaseScale => boatScale;

    private readonly Dictionary<int, DockSlotMarker> _dockMarkers = new Dictionary<int, DockSlotMarker>();
    private readonly Dictionary<int, IBoatBadgeHandle> _boatBadges = new Dictionary<int, IBoatBadgeHandle>(4);
    private readonly HashSet<Cell> _boatStartCells = new HashSet<Cell>();
    private readonly HashSet<Cell> _placedInnerPalmCells = new HashSet<Cell>();
    private readonly List<Vector2> _placedPalmPoints = new List<Vector2>(32);
    private readonly List<Vector2> _placedDecorPoints = new List<Vector2>(24);
    private readonly Vector3[] _uiCorners = new Vector3[4];
    private Transform _boardRoot;
    private Transform _staticSandRoot;
    private Transform _dynamicRoot;
    private AmbientBoardMotion _ambientMotion;
    private BoardMechanicsVisuals _mechanicsVisuals;
    private int _lastScreenWidth;
    private int _lastScreenHeight;
    private Rect _lastSafeArea;
    private bool _cameraDirty;
    private Camera _mainCam;
    private Canvas _hudCanvas;
    private Light _cachedDirLight;

    private string _activeBoatSkinId = EconomyDefaults.BoatDefaultId;
    private BoatSkinSpec _activeBoatSkin;
    private string _activePropId = EconomyDefaults.PropDefaultId;
    private BoatPropSpec _activePropSpec;
    private Color _activeCameraBgColor = new Color(0.165f, 0.420f, 0.455f, 1f);

    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropShadowTint = Shader.PropertyToID("_ShadowTint");
    private static readonly int PropUseTexture = Shader.PropertyToID("_UseTexture");
    private static readonly int PropOutlineWidth = Shader.PropertyToID("_OutlineWidth");
    private static readonly int PropCastShadowStrength = Shader.PropertyToID("_CastShadowStrength");
    private static readonly int PropCastShadowSoftness = Shader.PropertyToID("_CastShadowSoftness");

    private Material _matWater;
    private Material _matWaterLane;
    private Material _matWaterCurrent;
    private Material _matBankSand;
    private Material _matOuterPalmClean;
    private Material _matInnerPalmClean;
    private Material _matOuterDecorClean;

    private GameObject _prefabBoat;
    private GameObject _prefabMother;
    private GameObject _prefabBank;
    private GameObject _prefabBankDecor;
    private GameObject _prefabHyacinth;
    private GameObject _prefabBell;
    private GameObject _prefabGate;
    private GameObject _prefabCulvert;
    private GameObject _prefabAnchor;
    private GameObject _prefabPoleWatermelon;
    private GameObject _prefabPolePineapple;

    private Texture2D _texCurrentArrow;
    private Sprite _sprWaterGrid;
    private Sprite _sprPlayerStraight;
    private Sprite _sprPlayerCurve;
    private Sprite _sprPlayerSwitch;
    private Sprite _sprFixedStraight;
    private Sprite _sprFixedCurve;
    private Sprite _sprMergeT;

    private IEconomyService _economyService;
    private IShopService _shopService;
    private ILevelProgressionService _progressionService;
    private ILevelRepository _levelRepo;
    private IBoardAssetProvider _boardAssets;
    private ICosmeticVisualService _cosmetics;

    public void InitializeServices(
      IEconomyService economy,
      IShopService shop,
      ILevelProgressionService progression,
      ILevelRepository levelRepo,
      IBoardAssetProvider boardAssets,
      ICosmeticVisualService cosmetics,
      Light dirLight)
    {
      _economyService = economy;
      _shopService = shop;
      _progressionService = progression;
      _levelRepo = levelRepo;
      _boardAssets = boardAssets;
      _cosmetics = cosmetics;
      if (dirLight != null) _cachedDirLight = dirLight;
    }

    private void Awake()
    {
      GridCoords.Rotate90CCW = rotateBoard90CCW;
      if (cameraController == null) cameraController = GetComponent<PortraitCameraController>();
      if (_hudCanvas == null)
      {
        if (topHudBar != null) _hudCanvas = topHudBar.GetComponentInParent<Canvas>();
        else if (bottomHudBar != null) _hudCanvas = bottomHudBar.GetComponentInParent<Canvas>();
      }
    }

    private void OnEnable()
    {
      SafeAreaFitter.OnSafeAreaChanged += MarkCameraDirty;
    }

    private void OnDisable()
    {
      SafeAreaFitter.OnSafeAreaChanged -= MarkCameraDirty;
    }

    private void Start()
    {
      InitMaterialsAndPrefabs();
      string idToLoad = useSessionLevel
        ? (_progressionService != null ? _progressionService.CurrentLevelId : levelId)
        : levelId;
      BuildLevel(idToLoad);
    }

    private void Update()
    {
      if (CurrentLevel == null) return;
      if (_cameraDirty ||
          Screen.width != _lastScreenWidth ||
          Screen.height != _lastScreenHeight ||
          Screen.safeArea != _lastSafeArea)
      {
        SetupCamera(CurrentLevel);
      }
    }

    private void MarkCameraDirty()
    {
      _cameraDirty = true;
    }

    public void RefreshCameraFraming()
    {
      if (CurrentLevel != null)
      {
        SetupCamera(CurrentLevel);
      }
    }

    private void OnDestroy()
    {
      if (_matWater != null) Destroy(_matWater);
      if (_matWaterLane != null) Destroy(_matWaterLane);
      if (_matWaterCurrent != null) Destroy(_matWaterCurrent);
      if (_matBankSand != null) Destroy(_matBankSand);
      if (_matOuterPalmClean != null) Destroy(_matOuterPalmClean);
      if (_matInnerPalmClean != null) Destroy(_matInnerPalmClean);
      if (_matOuterDecorClean != null) Destroy(_matOuterDecorClean);
    }

    private void InitMaterialsAndPrefabs()
    {
      Shader toonShader = GheGame.Core.Unity.ShaderRegistry.Find("FloatMarket/ToonOutline");
      if (toonShader == null)
      {
        GameLog.Error("[BoardBuilder3D] Shader 'FloatMarket/ToonOutline' not found!");
        toonShader = GheGame.Core.Unity.ShaderRegistry.Find("Universal Render Pipeline/Lit");
      }

      Shader waterShader = GheGame.Core.Unity.ShaderRegistry.Find("FloatMarket/ToonWater");
      if (waterShader != null)
      {
        _matWater = new Material(waterShader);
        if (ColorUtility.TryParseHtmlString("#9BB5BD", out Color waterShadow))
        {
          _matWater.SetColor(PropShadowTint, waterShadow);
        }
      }
      else
      {
        GameLog.Warn("[BoardBuilder3D] Shader 'FloatMarket/ToonWater' not found, falling back to static flat water.");
        _matWater = CreateFlatToonMat(toonShader, "#1F5E69", "#184A54", 0f);
      }

      Shader laneShader = GheGame.Core.Unity.ShaderRegistry.Find("FloatMarket/WaterLane");
      if (laneShader != null)
      {
        _matWaterLane = new Material(laneShader);
      }

      Shader currentShader = GheGame.Core.Unity.ShaderRegistry.Find("FloatMarket/WaterCurrent");
      if (currentShader != null)
      {
        _matWaterCurrent = new Material(currentShader);
        _texCurrentArrow = _boardAssets?.LoadCurrentArrowTexture();
        if (_texCurrentArrow != null)
        {
          _texCurrentArrow.wrapMode = TextureWrapMode.Repeat;
          _matWaterCurrent.SetTexture("_MainTex", _texCurrentArrow);
        }
        _matWaterCurrent.SetFloat("_ScrollSpeed", currentScrollSpeed);
      }

      _matBankSand = CreateFlatToonMat(toonShader, "#D8AA64", "#B38644", 0f);
      _matBankSand.enableInstancing = true;
      ApplySoftCastShadowProperties(_matBankSand);

      _prefabBoat = _boardAssets?.LoadBoatPrefab();
      _prefabMother = _boardAssets?.LoadMotherPrefab();
      _prefabBank = _boardAssets?.LoadBankPrefab();
      _prefabBankDecor = _boardAssets?.LoadBankDecorPrefab();
      _prefabHyacinth = _boardAssets?.LoadHyacinthPrefab();
      _prefabBell = _boardAssets?.LoadBellPrefab();
      _prefabGate = _boardAssets?.LoadGatePrefab();
      _prefabCulvert = _boardAssets?.LoadCulvertPrefab();
      _prefabAnchor = _boardAssets?.LoadAnchorPrefab();
      _prefabPoleWatermelon = _boardAssets?.LoadPoleWatermelonPrefab();
      _prefabPolePineapple = _boardAssets?.LoadPolePineapplePrefab();

      _sprWaterGrid = _boardAssets?.LoadWaterGridSprite();
      _sprPlayerStraight = _boardAssets?.LoadPlayerStraightSprite();
      _sprPlayerCurve = _boardAssets?.LoadPlayerCurveSprite();
      _sprPlayerSwitch = _boardAssets?.LoadPlayerSwitchSprite();
      _sprFixedStraight = _boardAssets?.LoadFixedStraightSprite();
      _sprFixedCurve = _boardAssets?.LoadFixedCurveSprite();
      _sprMergeT = _boardAssets?.LoadMergeTSprite();
    }

    private static void ApplySoftCastShadowProperties(Material mat)
    {
      if (mat == null) return;
      if (mat.HasProperty(PropCastShadowStrength)) mat.SetFloat(PropCastShadowStrength, 0.78f);
      if (mat.HasProperty(PropCastShadowSoftness)) mat.SetFloat(PropCastShadowSoftness, 0.46f);
    }

    /// <summary>Finds the first grid cell matching a given TileKind in the active level.</summary>
    public bool TryGetFirstTileOfKind(TileKind kind, out Cell cell)
    {
      if (CurrentLevel != null && CurrentLevel.Grid != null)
      {
        for (int y = 0; y < CurrentLevel.Height; y++)
        {
          for (int x = 0; x < CurrentLevel.Width; x++)
          {
            Tile t = CurrentLevel.Grid[x, y];
            if (t != null && t.Kind == kind)
            {
              cell = new Cell(x, y);
              return true;
            }
          }
        }
      }
      cell = default;
      return false;
    }

    /// <summary>Computes the world-space center and approximate radius enclosing dock slots and the Mother Boat.</summary>

    private static Material CreateFlatToonMat(Shader shader, string baseHex, string shadowHex, float outlineWidth)
    {
      var mat = new Material(shader);
      if (ColorUtility.TryParseHtmlString(baseHex, out Color baseCol))
      {
        mat.SetColor(PropBaseColor, baseCol);
      }
      if (ColorUtility.TryParseHtmlString(shadowHex, out Color shadowCol))
      {
        mat.SetColor(PropShadowTint, shadowCol);
      }
      mat.SetFloat(PropUseTexture, 0f);
      mat.SetFloat(PropOutlineWidth, outlineWidth);
      return mat;
    }

    public void BuildLevel(string id)
    {
      if (_boardRoot != null)
      {
        Destroy(_boardRoot.gameObject);
      }
      BoatTransforms.Clear();
      _dockMarkers.Clear();
      _boatBadges.Clear();
      _boatStartCells.Clear();
      _placedInnerPalmCells.Clear();
      _placedPalmPoints.Clear();
      _placedDecorPoints.Clear();
      MotherTransform = null;

      GridCoords.Rotate90CCW = rotateBoard90CCW;
      if (cameraController == null) cameraController = GetComponent<PortraitCameraController>();
      if (_mainCam == null) _mainCam = Camera.main;

      RiverThemeSpec riverTheme = _shopService?.GetEquippedRiverTheme();
      if (_cosmetics != null && riverTheme != null)
      {
        _cosmetics.ApplyRiverTheme(
          riverTheme,
          _matWater,
          _matBankSand,
          _mainCam,
          _cachedDirLight,
          out _activeCameraBgColor);
      }

      _activeBoatSkinId = _economyService != null ? _economyService.EquippedBoatSkin : EconomyDefaults.BoatDefaultId;
      _activeBoatSkin = _shopService?.GetEquippedBoatSkin();
      _activePropId = _economyService != null ? _economyService.EquippedBoatProp : EconomyDefaults.PropDefaultId;
      _activePropSpec = _shopService?.GetEquippedBoatProp();
      GameplayVFX.ApplyWakeVfxSpec(_shopService?.GetEquippedWakeVfx());

      _levelRepo ??= new GheGame.Composition.Providers.ResourcesLevelRepository();
      CurrentLevel = _levelRepo.LoadLevel(id);
      _boardRoot = new GameObject("BoardRoot_" + CurrentLevel.Id).transform;
      _ambientMotion = _boardRoot.gameObject.AddComponent<AmbientBoardMotion>();
      _mechanicsVisuals = _boardRoot.gameObject.AddComponent<BoardMechanicsVisuals>();
      _mechanicsVisuals.ResetForNewBoard();
      _dynamicRoot = new GameObject("DynamicPieces").transform;
      _dynamicRoot.SetParent(_boardRoot, false);

      if (CurrentLevel.Boats != null)
      {
        for (int i = 0; i < CurrentLevel.Boats.Count; i++)
        {
          _boatStartCells.Add(CurrentLevel.Boats[i].Start);
        }
      }

      _staticSandRoot = new GameObject("StaticSand").transform;
      _staticSandRoot.SetParent(_boardRoot, false);

      BuildWaterBackdrop(CurrentLevel.Width, CurrentLevel.Height);
      BuildOuterWorldScenery(CurrentLevel);

      for (int y = 0; y < CurrentLevel.Height; y++)
      {
        for (int x = 0; x < CurrentLevel.Width; x++)
        {
          Cell cell = new Cell(x, y);
          Tile tile = CurrentLevel.Grid[x, y];
          BuildTile(cell, tile);
        }
      }

      if (_staticSandRoot != null)
      {
        StaticBatchingUtility.Combine(_staticSandRoot.gameObject);
      }

      BuildDockSlotMarkers(CurrentLevel);
      _mechanicsVisuals?.BuildBellGateLinks(_boardRoot);

      for (int i = 0; i < CurrentLevel.Boats.Count; i++)
      {
        SpawnBoat(CurrentLevel.Boats[i]);
      }

      SetupCamera(CurrentLevel);
    }

    private void BuildDockSlotMarkers(Level level)
    {
      if (level.Slots == null || level.Boats == null) return;
      int count = Mathf.Min(level.Slots.Count, level.Boats.Count);
      for (int i = 0; i < count; i++)
      {
        int orderN = i + 1;
        DockSlotMarker marker = DockSlotMarker.Attach(_boardRoot, level.Slots[i].Pos, orderN, cameraYaw);
        _dockMarkers[orderN] = marker;
      }
    }

    public void SetDockSlotDocked(int boatOrder, bool docked)
    {
      if (_dockMarkers.TryGetValue(boatOrder, out DockSlotMarker marker) && marker != null)
      {
        marker.SetDocked(docked);
      }
    }

    public void SetBoatWaitCount(int boatN, int waitTicks)
    {
      if (_boatBadges.TryGetValue(boatN, out IBoatBadgeHandle badge) && badge != null)
      {
        badge.SetWaitCount(waitTicks);
      }
    }

    public void SetBoatBadgeVisible(int boatN, bool visible)
    {
      if (_boatBadges.TryGetValue(boatN, out IBoatBadgeHandle badge) && badge != null)
      {
        badge.SetVisible(visible);
      }
    }


    public GameObject BuildChannelVisual(Cell cell, Dir[] sides, bool isFixed, Transform parent, Dir? mergeOut = null)
    {
      var go = new GameObject($"Track_{cell.X}_{cell.Y}");
      go.transform.SetParent(parent, false);
      go.transform.position = GridCoords.CellToWorld(cell, -0.044f);

      Sprite spr;
      float gridYaw = 0f;
      bool flipY = false;

      if (sides != null && sides.Length == 3)
      {
        spr = isFixed ? _sprMergeT : _sprPlayerSwitch;

        Dir trunk = mergeOut ?? GridCoords.FindStraightTrunk(sides);
        Dir straightBranch = trunk.Opp();
        Dir curveBranch = GridCoords.FindRemainingDir(sides, trunk, straightBranch);

        gridYaw = GridCoords.DirToLocalRotationY(trunk);
        Dir defaultCurveSide = GridCoords.RotateDirClockwise(Dir.S, trunk);
        flipY = (curveBranch != defaultCurveSide);
      }
      else if (sides != null && sides.Length == 2)
      {
        bool isStraight = sides[0] == sides[1].Opp();
        if (isStraight)
        {
          spr = isFixed ? _sprFixedStraight : _sprPlayerStraight;
          gridYaw = (sides[0] == Dir.N || sides[0] == Dir.S) ? 90f : 0f;
        }
        else
        {
          spr = isFixed ? _sprFixedCurve : _sprPlayerCurve;
          if (GridCoords.HasDir(sides, Dir.E) && GridCoords.HasDir(sides, Dir.S)) gridYaw = 0f;
          else if (GridCoords.HasDir(sides, Dir.S) && GridCoords.HasDir(sides, Dir.W)) gridYaw = 90f;
          else if (GridCoords.HasDir(sides, Dir.W) && GridCoords.HasDir(sides, Dir.N)) gridYaw = 180f;
          else gridYaw = 270f;
        }
      }
      else
      {
        spr = isFixed ? _sprFixedStraight : _sprPlayerStraight;
      }

      if (spr == null)
      {
        GameLog.Warn("[BoardBuilder3D] Missing Sprite in Resources/Sprites/Board! Verify Texture Type = Sprite (2D and UI).");
        return go;
      }

      float rotY = GridCoords.GridYawToWorldYaw(gridYaw);
      go.transform.rotation = Quaternion.Euler(90f, rotY, 0f);
      var sr = go.AddComponent<SpriteRenderer>();
      sr.sprite = spr;
      if (_matWaterLane != null) sr.sharedMaterial = _matWaterLane;
      sr.flipY = flipY;
      sr.sortingOrder = 1;
      return go;
    }

    /// <summary>Spawns a 3D Anchor prop on a straight channel cell.</summary>
    public GameObject SpawnAnchorVisual(Cell cell)
    {
      if (_prefabAnchor == null)
      {
        GameLog.Warn("[BoardBuilder3D] Missing Resources/Prefabs/Anchor!");
        return null;
      }

      Vector3 pos = GridCoords.CellToWorld(cell, 0.02f);
      GameObject anchor = Instantiate(_prefabAnchor, pos, Quaternion.Euler(0f, 25f, 0f), _dynamicRoot);
      anchor.name = $"Anchor_{cell.X}_{cell.Y}";
      anchor.transform.localScale = Vector3.one * anchorScale;
      return anchor;
    }


    public void ResetBoatsToStart()
    {
      if (CurrentLevel == null) return;

      for (int i = 0; i < CurrentLevel.Boats.Count; i++)
      {
        BoatDef b = CurrentLevel.Boats[i];
        if (BoatTransforms.TryGetValue(b.N, out Transform tr) && tr != null)
        {
          tr.position = GridCoords.CellToWorld(b.Start, BoatWaterY);
          tr.rotation = Quaternion.Euler(0f, GridCoords.DirToRotationY(b.Heading), 0f);
          tr.localScale = Vector3.one * boatScale;

          SetBoatWaitCount(b.N, 0);
          SetBoatBadgeVisible(b.N, true);
        }
      }

      if (MotherTransform != null && CurrentLevel.Mother.HasValue)
      {
        MotherTransform.position = GridCoords.CellToWorld(CurrentLevel.Mother.Value, BoatWaterY);
        MotherTransform.rotation = Quaternion.Euler(0f, GridCoords.DirToRotationY(Dir.E), 0f);
      }

      foreach (var kv in _dockMarkers)
      {
        if (kv.Value != null) kv.Value.SetDocked(false);
      }
    }

    public void SetBoatsIdleBobbing(bool active)
    {
      if (_ambientMotion != null) _ambientMotion.SetBoatsIdleActive(active);
    }

    /// <summary>
    /// Frames the camera around walkable cells (excluding unused outer '#' banks), reserving vertical headroom
    /// for boat badges / GOAL banner and centering within the viewport between Top and Bottom HUDs via 2x2 Cramer's rule.
    /// </summary>

    public void ClearHyacinthVisual(Cell cell)
    {
      _mechanicsVisuals?.ClearHyacinthVisual(cell);
    }

    public void PulseCurrentVisual(Cell cell)
    {
      _mechanicsVisuals?.PulseCurrentVisual(cell);
    }

    public void RingBellVisual(Cell cell, Dir travelDir)
    {
      _mechanicsVisuals?.RingBellVisual(cell, travelDir);
    }

    public void SetGateStates(bool[] openByChannel, bool instant)
    {
      _mechanicsVisuals?.SetGateStates(openByChannel, instant);
    }

    public void SetGateCellOpen(Cell cell, bool open)
    {
      _mechanicsVisuals?.SetGateCellOpen(cell, open);
    }

    public void ResetMechanicsVisuals()
    {
      _mechanicsVisuals?.ResetAllMechanics();
    }
  }
}