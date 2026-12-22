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
  public class BoardBuilder3D : MonoBehaviour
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
    private readonly Vector3[] _uiCorners = new Vector3[4];
    private Transform _boardRoot;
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

    private GameObject _prefabBoat;
    private GameObject _prefabMother;
    private GameObject _prefabBank;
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

      _matBankSand = CreateFlatToonMat(toonShader, "#E5C38E", "#C8A46E", 0f);
      ApplySoftCastShadowProperties(_matBankSand);

      _prefabBoat = _boardAssets?.LoadBoatPrefab();
      _prefabMother = _boardAssets?.LoadMotherPrefab();
      _prefabBank = _boardAssets?.LoadBankPrefab();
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
    public bool TryGetDockBounds(out Vector3 worldCenter, out float worldRadius)
    {
      if (CurrentLevel == null)
      {
        worldCenter = Vector3.zero;
        worldRadius = 1f;
        return false;
      }

      Bounds bounds = default;
      bool hasAny = false;

      if (CurrentLevel.Mother.HasValue)
      {
        bounds = new Bounds(GridCoords.CellToWorld(CurrentLevel.Mother.Value, 0.25f), Vector3.zero);
        hasAny = true;
      }
      else if (MotherTransform != null)
      {
        bounds = new Bounds(MotherTransform.position + Vector3.up * 0.25f, Vector3.zero);
        hasAny = true;
      }

      if (CurrentLevel.Slots != null)
      {
        for (int i = 0; i < CurrentLevel.Slots.Count; i++)
        {
          Vector3 slotPos = GridCoords.CellToWorld(CurrentLevel.Slots[i].Pos, 0f);
          if (!hasAny)
          {
            bounds = new Bounds(slotPos, Vector3.zero);
            hasAny = true;
          }
          else
          {
            bounds.Encapsulate(slotPos);
          }
        }
      }

      if (!hasAny)
      {
        worldCenter = Vector3.zero;
        worldRadius = 1f;
        return false;
      }

      bounds.Expand(new Vector3(1.1f, 0.8f, 1.1f));
      worldCenter = bounds.center;
      worldRadius = Mathf.Max(0.95f, Mathf.Max(bounds.extents.x, bounds.extents.z));
      return true;
    }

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
      _placedInnerPalmCells.Clear();
      _placedPalmPoints.Clear();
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

    private void BuildWaterBackdrop(int width, int height)
    {
      GameObject water = GameObject.CreatePrimitive(PrimitiveType.Cube);
      water.name = "RiverWaterPlane";
      water.transform.SetParent(_boardRoot, false);
      water.transform.position = GridCoords.GridPointToWorld((width - 1) * 0.5f, (height - 1) * 0.5f, -0.56f);
      water.transform.localScale = new Vector3(90f, 1f, 90f);
      Renderer wr = water.GetComponent<Renderer>();
      wr.sharedMaterial = _matWater;
      wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
      Destroy(water.GetComponent<Collider>());
    }

    private void BuildOuterWorldScenery(Level level)
    {
      int w = level.Width;
      int h = level.Height;

      float gxMin = -0.5f;
      float gxMax = w - 0.5f;
      float gyMin = -0.5f;
      float gyMax = h - 0.5f;
      float pad = 28f;

      SpawnGridSandSlab("OuterSand_North", gxMin - pad, gxMax + pad, gyMin - pad, gyMin);
      SpawnGridSandSlab("OuterSand_South", gxMin - pad, gxMax + pad, gyMax, gyMax + pad);
      SpawnGridSandSlab("OuterSand_West", gxMin - pad, gxMin, gyMin, gyMax);

      int exitRowY = level.Mother.HasValue ? level.Mother.Value.Y : -999;
      if (level.Mother.HasValue && level.Mother.Value.X == w - 1)
      {
        float exitGyMin = exitRowY - 0.5f;
        float exitGyMax = exitRowY + 0.5f;
        SpawnGridSandSlab("OuterSand_EastNorth", gxMax, gxMax + pad, gyMin, exitGyMin);
        SpawnGridSandSlab("OuterSand_EastSouth", gxMax, gxMax + pad, exitGyMax, gyMax);

        for (int exitX = w; exitX < w + 14; exitX++)
        {
          BuildChannelVisual(new Cell(exitX, exitRowY), new[] { Dir.W, Dir.E }, isFixed: true, _boardRoot);
        }
      }
      else
      {
        SpawnGridSandSlab("OuterSand_East", gxMax, gxMax + pad, gyMin, gyMax);
      }

      if (_prefabBank == null) return;
      EnsurePalmMaterials();

      var rng = new System.Random(level.Id != null ? level.Id.GetHashCode() : 42);
      const int maxOuterPalms = 22;
      const float minPalmSpacing = 1.95f;
      const float minPalmSpacingSqr = minPalmSpacing * minPalmSpacing;
      const int marginWest = 3;
      const int marginEast = 6;
      const int marginSide = 4;

      var candidates = new List<Cell>((w + marginWest + marginEast) * (h + marginSide * 2));
      for (int y = -marginSide; y < h + marginSide; y++)
      {
        for (int x = -marginWest; x < w + marginEast; x++)
        {
          if (x >= 0 && x < w && y >= 0 && y < h) continue;
          // Breathable shoreline buffer directly along playable river borders & exit lane
          if (x == -1 && y >= 0 && y < h) continue;
          if (y == -1 && x >= 0 && x < w) continue;
          if (y == h && x >= 0 && x < w) continue;
          if (x >= w && Mathf.Abs(y - exitRowY) <= 1) continue;
          candidates.Add(new Cell(x, y));
        }
      }

      // Deterministic Fisher-Yates shuffle for natural, balanced Mekong grove distribution
      for (int i = candidates.Count - 1; i > 0; i--)
      {
        int j = rng.Next(i + 1);
        Cell tmp = candidates[i];
        candidates[i] = candidates[j];
        candidates[j] = tmp;
      }

      int spawnedCount = 0;
      for (int i = 0; i < candidates.Count && spawnedCount < maxOuterPalms; i++)
      {
        Cell c = candidates[i];
        float px = c.X + (float)(rng.NextDouble() * 0.44 - 0.22);
        float py = c.Y + (float)(rng.NextDouble() * 0.44 - 0.22);
        if (!HasClearPalmSpacing(px, py, minPalmSpacingSqr)) continue;

        float rotY = (float)(rng.NextDouble() * 360.0);
        float tiltX = (float)(rng.NextDouble() * 4.0 + 2.5) * (rng.Next(2) == 0 ? 1f : -1f);
        float tiltZ = (float)(rng.NextDouble() * 4.0 + 2.5) * (rng.Next(2) == 0 ? 1f : -1f);
        float scale = bankScale * (float)(0.84 + rng.NextDouble() * 0.32);

        Vector3 pos = GridCoords.GridPointToWorld(px, py, 0.01f);
        GameObject palm = Instantiate(_prefabBank, pos, Quaternion.Euler(tiltX, rotY, tiltZ), _boardRoot);
        palm.transform.localScale = Vector3.one * scale;
        palm.name = $"OuterPalm_{c.X}_{c.Y}";
        ApplyPalmVisualTuning(palm, _matOuterPalmClean, castShadows: false);

        _placedPalmPoints.Add(new Vector2(px, py));
        _ambientMotion?.RegisterPalm(palm.transform);
        spawnedCount++;
      }
    }

    private void EnsurePalmMaterials()
    {
      if (_matOuterPalmClean != null || _prefabBank == null) return;
      Renderer src = _prefabBank.GetComponentInChildren<Renderer>(true);
      if (src == null || src.sharedMaterial == null) return;

      _matOuterPalmClean = new Material(src.sharedMaterial) { name = "Mat_OuterPalm_NoOutline" };
      if (_matOuterPalmClean.HasProperty(PropOutlineWidth)) _matOuterPalmClean.SetFloat(PropOutlineWidth, 0f);

      _matInnerPalmClean = new Material(src.sharedMaterial) { name = "Mat_InnerPalm_SoftOutline" };
      if (_matInnerPalmClean.HasProperty(PropOutlineWidth)) _matInnerPalmClean.SetFloat(PropOutlineWidth, 0.004f);
    }

    private bool HasClearPalmSpacing(float px, float py, float minSpacingSqr)
    {
      for (int i = 0; i < _placedPalmPoints.Count; i++)
      {
        Vector2 p = _placedPalmPoints[i];
        float dx = px - p.x;
        float dy = py - p.y;
        if (dx * dx + dy * dy < minSpacingSqr) return false;
      }
      return true;
    }

    private static void ApplyPalmVisualTuning(GameObject palm, Material overrideMat, bool castShadows)
    {
      Renderer[] renderers = palm.GetComponentsInChildren<Renderer>(true);
      var shadowMode = castShadows
        ? UnityEngine.Rendering.ShadowCastingMode.On
        : UnityEngine.Rendering.ShadowCastingMode.Off;
      for (int i = 0; i < renderers.Length; i++)
      {
        if (overrideMat != null) renderers[i].sharedMaterial = overrideMat;
        renderers[i].shadowCastingMode = shadowMode;
      }
    }

    private bool HasAdjacentInnerPalm(Cell cell)
    {
      return _placedInnerPalmCells.Contains(new Cell(cell.X + 1, cell.Y))
          || _placedInnerPalmCells.Contains(new Cell(cell.X - 1, cell.Y))
          || _placedInnerPalmCells.Contains(new Cell(cell.X, cell.Y + 1))
          || _placedInnerPalmCells.Contains(new Cell(cell.X, cell.Y - 1));
    }

    private void SpawnGridSandSlab(string slabName, float gxMin, float gxMax, float gyMin, float gyMax)
    {
      Vector3 a = GridCoords.GridPointToWorld(gxMin, gyMin, 0f);
      Vector3 b = GridCoords.GridPointToWorld(gxMax, gyMax, 0f);
      SpawnSandSlab(
        slabName,
        Mathf.Min(a.x, b.x), Mathf.Max(a.x, b.x),
        Mathf.Min(a.z, b.z), Mathf.Max(a.z, b.z));
    }

    private void SpawnSandSlab(string slabName, float xMin, float xMax, float zMin, float zMax)
    {
      float sizeX = xMax - xMin;
      float sizeZ = zMax - zMin;
      if (sizeX <= 0.01f || sizeZ <= 0.01f) return;

      GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
      slab.name = slabName;
      slab.transform.SetParent(_boardRoot, false);
      slab.transform.position = new Vector3((xMin + xMax) * 0.5f, -0.02f, (zMin + zMax) * 0.5f);
      slab.transform.localScale = new Vector3(sizeX, 0.14f, sizeZ);
      Renderer sr = slab.GetComponent<Renderer>();
      sr.sharedMaterial = _matBankSand;
      sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
      Destroy(slab.GetComponent<Collider>());
    }

    private void BuildTile(Cell cell, Tile tile)
    {
      Vector3 pos = GridCoords.CellToWorld(cell, 0f);

      switch (tile.Kind)
      {
        case TileKind.Bank:
          GameObject sand = GameObject.CreatePrimitive(PrimitiveType.Cube);
          sand.name = $"Sand_{cell.X}_{cell.Y}";
          sand.transform.SetParent(_boardRoot, false);
          sand.transform.position = GridCoords.CellToWorld(cell, -0.02f);
          sand.transform.localScale = new Vector3(1.02f, 0.14f, 1.02f);
          Renderer sandRend = sand.GetComponent<Renderer>();
          sandRend.sharedMaterial = _matBankSand;
          sandRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
          Destroy(sand.GetComponent<Collider>());

          bool spawnPalm = ((cell.X * 19 + cell.Y * 31) % 11) < 3 && !HasAdjacentInnerPalm(cell);
          if (spawnPalm && _prefabBank != null)
          {
            EnsurePalmMaterials();
            float rotY = ((cell.X * 73 + cell.Y * 37) & 3) * 90f;
            float tiltX = ((cell.X + cell.Y) % 2 == 0 ? 1f : -1f) * 3.2f;
            GameObject bank = Instantiate(_prefabBank, pos + Vector3.up * 0.01f, Quaternion.Euler(tiltX, rotY, 0f), _boardRoot);
            bank.transform.localScale = Vector3.one * (bankScale * 0.96f);
            bank.name = $"BankPalm_{cell.X}_{cell.Y}";
            ApplyPalmVisualTuning(bank, _matInnerPalmClean, castShadows: true);
            _placedInnerPalmCells.Add(cell);
            _ambientMotion?.RegisterPalm(bank.transform);
          }
          break;

        case TileKind.Empty:
          SpawnWaterTileMarker(cell, "Empty");
          break;

        case TileKind.Channel:
        case TileKind.Merge:
          SpawnWaterTileMarker(cell, "ChannelBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot, tile.MergeOut);
          break;

        case TileKind.Hyacinth:
          SpawnWaterTileMarker(cell, "HyacinthBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot);
          _mechanicsVisuals?.SpawnHyacinth(cell, tile, _boardRoot, _prefabHyacinth);
          break;

        case TileKind.Current:
          SpawnWaterTileMarker(cell, "CurrentBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot);
          if (tile.FlowDir.HasValue)
          {
            _mechanicsVisuals?.SpawnCurrent(cell, tile.FlowDir.Value, _boardRoot, _matWaterCurrent);
          }
          break;

        case TileKind.Bell:
          SpawnWaterTileMarker(cell, "BellBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot);
          _mechanicsVisuals?.SpawnBell(cell, tile, _boardRoot, _prefabBell);
          break;

        case TileKind.Gate:
          SpawnWaterTileMarker(cell, "GateBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot);
          _mechanicsVisuals?.SpawnGate(cell, tile, _boardRoot, _prefabGate);
          break;

        case TileKind.Culvert:
          SpawnWaterTileMarker(cell, "CulvertBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot);
          _mechanicsVisuals?.SpawnCulvert(cell, tile, _boardRoot, _prefabCulvert);
          break;

        case TileKind.Mother:
          BuildChannelVisual(cell, new[] { Dir.W, Dir.E }, isFixed: true, _boardRoot);
          if (_prefabMother != null)
          {
            Quaternion motherRot = Quaternion.Euler(0f, GridCoords.DirToRotationY(Dir.E), 0f);
            GameObject mother = Instantiate(_prefabMother, pos + Vector3.up * BoatWaterY, motherRot, _boardRoot);
            mother.transform.localScale = Vector3.one * motherScale;
            mother.name = "MotherBoat";
            MotherTransform = mother.transform;
            _cosmetics?.ApplyMotherMaterial(mother.transform, _activeBoatSkinId, _activeBoatSkin);
            _cosmetics?.AttachMotherBoatProp(mother.transform, _activePropId, _activePropSpec);
            _cosmetics?.AttachMotherGoalBadge(mother.transform);
            _ambientMotion?.RegisterBoat(mother.transform);
          }
          break;
      }
    }

    private void SpawnWaterTileMarker(Cell cell, string prefix)
    {
      if (_sprWaterGrid == null) return;

      var go = new GameObject($"{prefix}_{cell.X}_{cell.Y}");
      go.transform.SetParent(_boardRoot, false);
      go.transform.position = GridCoords.CellToWorld(cell, -0.048f);
      go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

      var sr = go.AddComponent<SpriteRenderer>();
      sr.sprite = _sprWaterGrid;
      sr.sortingOrder = 0;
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

    private void SpawnBoat(BoatDef boatDef)
    {
      if (_prefabBoat == null) return;

      Vector3 pos = GridCoords.CellToWorld(boatDef.Start, BoatWaterY);
      Quaternion rot = Quaternion.Euler(0f, GridCoords.DirToRotationY(boatDef.Heading), 0f);

      GameObject boat = Instantiate(_prefabBoat, pos, rot, _boardRoot);
      boat.name = $"Boat_{boatDef.N}_{boatDef.Goods}";
      boat.transform.localScale = Vector3.one * boatScale;

      Material boatMat = _cosmetics != null
        ? _cosmetics.GetOrCreateBoatMaterial(
          _activeBoatSkinId,
          _activeBoatSkin,
          boatDef.N,
          GetBoatMaterial(boatDef.N))
        : GetBoatMaterial(boatDef.N);
      if (boatMat != null)
      {
        MeshRenderer mr = boat.GetComponentInChildren<MeshRenderer>();
        if (mr != null) mr.sharedMaterial = boatMat;
      }

      _cosmetics?.AttachSmallBoatProp(
        boat.transform,
        _activePropId,
        _activePropSpec,
        boatDef.Goods,
        _prefabPoleWatermelon,
        _prefabPolePineapple,
        poleLocalOffset,
        poleLocalScale);

      BoatTransforms[boatDef.N] = boat.transform;
      IBoatBadgeHandle badge = _cosmetics?.AttachBoatBadge(boat.transform, boatDef.N);
      if (badge != null) _boatBadges[boatDef.N] = badge;
      _ambientMotion?.RegisterBoat(boat.transform);
    }

    private Material GetBoatMaterial(int boatN)
    {
      switch (boatN)
      {
        case 1: return matBoatRed;
        case 2: return matBoatYellow;
        case 3: return matBoatBlue;
        default: return matBoatRed;
      }
    }

    private GameObject GetPolePrefab(string goods)
    {
      if (string.Equals(goods, "pineapple", System.StringComparison.OrdinalIgnoreCase))
        return _prefabPolePineapple;
      return _prefabPoleWatermelon;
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
    private void SetupCamera(Level level)
    {
      if (_mainCam == null) _mainCam = Camera.main;
      Camera cam = _mainCam;
      if (cam == null || level == null || level.Grid == null) return;

      _lastScreenWidth = Screen.width;
      _lastScreenHeight = Screen.height;
      _lastSafeArea = Screen.safeArea;
      _cameraDirty = false;

      cam.orthographic = true;
      cam.clearFlags = CameraClearFlags.SolidColor;
      cam.backgroundColor = _activeCameraBgColor;

      cam.transform.rotation = Quaternion.Euler(cameraPitch, cameraYaw, 0f);

      Vector3 right = cam.transform.right;
      Vector3 up = cam.transform.up;

      _boatStartCells.Clear();
      if (level.Boats != null)
      {
        for (int i = 0; i < level.Boats.Count; i++) _boatStartCells.Add(level.Boats[i].Start);
      }

      float minR = float.MaxValue;
      float maxR = float.MinValue;
      float minU = float.MaxValue;
      float maxU = float.MinValue;
      float minWorldX = float.MaxValue;
      float maxWorldX = float.MinValue;
      float minWorldZ = float.MaxValue;
      float maxWorldZ = float.MinValue;
      bool foundAny = false;

      for (int y = 0; y < level.Height; y++)
      {
        for (int x = 0; x < level.Width; x++)
        {
          Tile t = level.Grid[x, y];
          if (t == null || t.Kind == TileKind.Bank) continue;

          foundAny = true;
          IncludeBoardQuad(x, y, right, up, ref minR, ref maxR, ref minU, ref maxU, ref minWorldX, ref maxWorldX, ref minWorldZ, ref maxWorldZ);

          // Reserve overhead clearance above Mother Boat (GOAL banner) and small boats so they never clip the Top HUD
          if (t.Kind == TileKind.Mother || _boatStartCells.Contains(new Cell(x, y)))
          {
            IncludePoint(GridCoords.CellToWorld(new Cell(x, y), badgeHeadroomWorldY), right, up, ref minR, ref maxR, ref minU, ref maxU);
          }
        }
      }

      ResolveViewportFractions(out float leftFrac, out float rightFrac, out float bottomFrac, out float topFrac);
      float usableH = Mathf.Max(0.25f, 1f - topFrac - bottomFrac);
      float usableW = Mathf.Max(0.30f, 1f - leftFrac - rightFrac);
      float viewportCenterXNorm = leftFrac - rightFrac;
      float viewportCenterYNorm = bottomFrac - topFrac;
      float aspect = Mathf.Max(0.25f, cam.aspect);

      float orthoSize;
      Vector3 focusPoint;
      Bounds boardBounds;

      if (foundAny)
      {
        float halfW = (maxR - minR) * 0.5f;
        float halfH = (maxU - minU) * 0.5f;

        float orthoFromH = (halfH + marginVertical) / usableH;
        float orthoFromW = (halfW + marginHorizontal) / (aspect * usableW);
        orthoSize = Mathf.Max(minOrthoSize, orthoFromH, orthoFromW);

        float centerR = (minR + maxR) * 0.5f;
        float centerU = (minU + maxU) * 0.5f;
        float targetR = centerR - viewportCenterXNorm * orthoSize * aspect;
        float targetU = centerU - viewportCenterYNorm * orthoSize;

        float det = right.x * up.z - right.z * up.x;
        if (Mathf.Abs(det) > 0.0001f)
        {
          float fx = (targetR * up.z - right.z * targetU) / det;
          float fz = (right.x * targetU - targetR * up.x) / det;
          focusPoint = new Vector3(fx, 0f, fz);
        }
        else
        {
          focusPoint = GridCoords.GridPointToWorld((level.Width - 1) * 0.5f, (level.Height - 1) * 0.5f, 0f);
        }

        boardBounds = new Bounds(
          new Vector3((minWorldX + maxWorldX) * 0.5f, 0f, (minWorldZ + maxWorldZ) * 0.5f),
          new Vector3(Mathf.Max(1f, maxWorldX - minWorldX), 1f, Mathf.Max(1f, maxWorldZ - minWorldZ)));
      }
      else
      {
        float worldW = rotateBoard90CCW ? level.Height : level.Width;
        float worldH = rotateBoard90CCW ? level.Width : level.Height;
        float halfW = (Mathf.Abs(right.x) * worldW + Mathf.Abs(right.z) * worldH) * 0.5f;
        float halfH = (Mathf.Abs(up.x) * worldW + Mathf.Abs(up.z) * worldH) * 0.5f;
        orthoSize = Mathf.Max(minOrthoSize, (halfH + marginVertical) / usableH, (halfW + marginHorizontal) / (aspect * usableW));
        focusPoint = GridCoords.GridPointToWorld((level.Width - 1) * 0.5f, (level.Height - 1) * 0.5f, 0f);
        boardBounds = new Bounds(focusPoint, new Vector3(worldW, 1f, worldH));
      }

      cam.orthographicSize = orthoSize;
      cam.transform.position = focusPoint - cam.transform.forward * 20f;

      if (cameraController != null)
      {
        cameraController.SetBaseFit(cam, focusPoint, orthoSize, boardBounds, viewportCenterXNorm, viewportCenterYNorm);
      }

      foreach (var kv in _dockMarkers)
      {
        if (kv.Value != null) kv.Value.SetCameraYaw(cameraYaw);
      }
    }

    private void IncludeBoardQuad(
      int x,
      int y,
      Vector3 right,
      Vector3 up,
      ref float minR,
      ref float maxR,
      ref float minU,
      ref float maxU,
      ref float minX,
      ref float maxX,
      ref float minZ,
      ref float maxZ)
    {
      Vector3 c00 = GridCoords.GridPointToWorld(x - 0.5f, y - 0.5f, 0f);
      Vector3 c10 = GridCoords.GridPointToWorld(x + 0.5f, y - 0.5f, 0f);
      Vector3 c01 = GridCoords.GridPointToWorld(x - 0.5f, y + 0.5f, 0f);
      Vector3 c11 = GridCoords.GridPointToWorld(x + 0.5f, y + 0.5f, 0f);

      IncludePoint(c00, right, up, ref minR, ref maxR, ref minU, ref maxU);
      IncludePoint(c10, right, up, ref minR, ref maxR, ref minU, ref maxU);
      IncludePoint(c01, right, up, ref minR, ref maxR, ref minU, ref maxU);
      IncludePoint(c11, right, up, ref minR, ref maxR, ref minU, ref maxU);

      if (c00.x < minX) minX = c00.x; if (c00.x > maxX) maxX = c00.x;
      if (c11.x < minX) minX = c11.x; if (c11.x > maxX) maxX = c11.x;
      if (c00.z < minZ) minZ = c00.z; if (c00.z > maxZ) maxZ = c00.z;
      if (c11.z < minZ) minZ = c11.z; if (c11.z > maxZ) maxZ = c11.z;
    }

    private void ResolveViewportFractions(out float leftFrac, out float rightFrac, out float bottomFrac, out float topFrac)
    {
      SafeAreaFitter.GetSafeViewportFractions(out leftFrac, out rightFrac, out bottomFrac, out topFrac);

      float screenH = Mathf.Max(1f, Screen.height);
      if ((topHudBar != null || bottomHudBar != null) && _hudCanvas == null)
      {
        _hudCanvas = topHudBar != null ? topHudBar.GetComponentInParent<Canvas>() : bottomHudBar.GetComponentInParent<Canvas>();
      }

      if ((topHudBar != null && topHudBar.gameObject.activeInHierarchy && topHudBar.rect.height <= 1f) ||
          (bottomHudBar != null && bottomHudBar.gameObject.activeInHierarchy && bottomHudBar.rect.height <= 1f))
      {
        Canvas.ForceUpdateCanvases();
      }

      Camera uiCam = (_hudCanvas != null && _hudCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        ? _hudCanvas.worldCamera
        : null;

      if (topHudBar != null && topHudBar.gameObject.activeInHierarchy && topHudBar.rect.height > 1f)
      {
        topHudBar.GetWorldCorners(_uiCorners);
        float minY = screenH;
        for (int i = 0; i < 4; i++)
        {
          float sy = uiCam != null ? RectTransformUtility.WorldToScreenPoint(uiCam, _uiCorners[i]).y : _uiCorners[i].y;
          if (sy < minY) minY = sy;
        }
        float barTopFrac = Mathf.Clamp01((screenH - minY) / screenH);
        topFrac = Mathf.Max(topFrac, barTopFrac);
      }
      else
      {
        float scale = (_hudCanvas != null && _hudCanvas.scaleFactor > 0.01f) ? _hudCanvas.scaleFactor : (screenH / 1920f);
        topFrac = Mathf.Max(topFrac, (fallbackTopHudPx * scale) / screenH);
      }

      if (bottomHudBar != null && bottomHudBar.gameObject.activeInHierarchy && bottomHudBar.rect.height > 1f)
      {
        bottomHudBar.GetWorldCorners(_uiCorners);
        float maxY = 0f;
        for (int i = 0; i < 4; i++)
        {
          float sy = uiCam != null ? RectTransformUtility.WorldToScreenPoint(uiCam, _uiCorners[i]).y : _uiCorners[i].y;
          if (sy > maxY) maxY = sy;
        }
        float barBottomFrac = Mathf.Clamp01(maxY / screenH);
        bottomFrac = Mathf.Max(bottomFrac, barBottomFrac);
      }
      else
      {
        float scale = (_hudCanvas != null && _hudCanvas.scaleFactor > 0.01f) ? _hudCanvas.scaleFactor : (screenH / 1920f);
        bottomFrac = Mathf.Max(bottomFrac, (fallbackBottomHudPx * scale) / screenH);
      }

      topFrac = Mathf.Clamp(topFrac + hudBoardGapFrac, 0f, 0.40f);
      bottomFrac = Mathf.Clamp(bottomFrac + hudBoardGapFrac, 0f, 0.45f);
    }

    private static void IncludePoint(
      Vector3 pt,
      Vector3 right,
      Vector3 up,
      ref float minR,
      ref float maxR,
      ref float minU,
      ref float maxU)
    {
      float r = Vector3.Dot(pt, right);
      float u = Vector3.Dot(pt, up);
      if (r < minR) minR = r;
      if (r > maxR) maxR = r;
      if (u < minU) minU = u;
      if (u > maxU) maxU = u;
    }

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