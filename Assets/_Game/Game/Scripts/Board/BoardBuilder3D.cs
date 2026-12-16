using System.Collections;
using System.Collections.Generic;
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
  /// coconut palm forest, 2-state tide water grid, dual-tone rippling waterway lanes with buoys/stakes,
  /// wooden bridges, animated sand shoals, 3D Anchors, boats, number badges, fruit poles, dock markers, and GOAL banner),
  /// framing the orthographic camera between the Portrait Top and Bottom HUD bars.
  /// </summary>
  public class BoardBuilder3D : MonoBehaviour
  {
    /// <summary>Standard world Y elevation so both small boats and the Mother Boat sit flush on the river channel.</summary>
    public const float BoatWaterY = -0.040f;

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
    public bool HasTideObstacles { get; private set; }

    private Transform _waterPlane;
    private readonly List<Transform> _shoalSands = new List<Transform>();
    private readonly List<SpriteRenderer> _waterTileRenderers = new List<SpriteRenderer>();
    private readonly Dictionary<int, DockSlotMarker> _dockMarkers = new Dictionary<int, DockSlotMarker>();
    private readonly Dictionary<int, BoatNumberBadge> _boatBadges = new Dictionary<int, BoatNumberBadge>(4);
    private readonly HashSet<Cell> _boatStartCells = new HashSet<Cell>();
    private readonly Vector3[] _uiCorners = new Vector3[4];
    private Coroutine _tideAnimRoutine;
    private Transform _boardRoot;
    private Transform _dynamicRoot;
    private AmbientBoardMotion _ambientMotion;
    private float _currentTideLerp = 1f;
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

    private static readonly int PropTideLerp = Shader.PropertyToID("_TideLerp");
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropShadowTint = Shader.PropertyToID("_ShadowTint");
    private static readonly int PropUseTexture = Shader.PropertyToID("_UseTexture");
    private static readonly int PropOutlineWidth = Shader.PropertyToID("_OutlineWidth");
    private static readonly int PropCastShadowStrength = Shader.PropertyToID("_CastShadowStrength");
    private static readonly int PropCastShadowSoftness = Shader.PropertyToID("_CastShadowSoftness");

    private Material _matWater;
    private Material _matWaterLane;
    private Material _matShoal;
    private Material _matBankSand;

    private GameObject _prefabBoat;
    private GameObject _prefabMother;
    private GameObject _prefabBank;
    private GameObject _prefabBridge;
    private GameObject _prefabAnchor;
    private GameObject _prefabPoleWatermelon;
    private GameObject _prefabPolePineapple;

    private Sprite _sprWaterGrid;
    private Sprite _sprWaterHigh;
    private Sprite _sprWaterLow;
    private Sprite _sprPlayerStraight;
    private Sprite _sprPlayerCurve;
    private Sprite _sprPlayerSwitch;
    private Sprite _sprFixedStraight;
    private Sprite _sprFixedCurve;
    private Sprite _sprMergeT;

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
      string idToLoad = useSessionLevel ? GameSession.CurrentLevelId : levelId;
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
      if (_matShoal != null) Destroy(_matShoal);
      if (_matBankSand != null) Destroy(_matBankSand);
    }

    private void InitMaterialsAndPrefabs()
    {
      Shader toonShader = Shader.Find("FloatMarket/ToonOutline");
      if (toonShader == null)
      {
        GameLog.Error("[BoardBuilder3D] Shader 'FloatMarket/ToonOutline' not found!");
        toonShader = Shader.Find("Universal Render Pipeline/Lit");
      }

      Shader waterShader = Shader.Find("FloatMarket/ToonWater");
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

      Shader laneShader = Shader.Find("FloatMarket/WaterLane");
      if (laneShader != null)
      {
        _matWaterLane = new Material(laneShader);
      }

      _matShoal = CreateFlatToonMat(toonShader, "#E5C38E", "#C4A06C", 0f);
      _matBankSand = CreateFlatToonMat(toonShader, "#E5C38E", "#C8A46E", 0f);
      ApplySoftCastShadowProperties(_matShoal);
      ApplySoftCastShadowProperties(_matBankSand);

      _prefabBoat = Resources.Load<GameObject>("Prefabs/Boat");
      _prefabMother = Resources.Load<GameObject>("Prefabs/Mother");
      _prefabBank = Resources.Load<GameObject>("Prefabs/Bank_Palm");
      _prefabBridge = Resources.Load<GameObject>("Prefabs/Bridge");
      _prefabAnchor = Resources.Load<GameObject>("Prefabs/Anchor");
      _prefabPoleWatermelon = Resources.Load<GameObject>("Prefabs/Pole_Watermelon");
      _prefabPolePineapple = Resources.Load<GameObject>("Prefabs/Pole_Pineapple");

      _sprWaterGrid = Resources.Load<Sprite>("Sprites/Board/tile_water_grid");
      _sprWaterHigh = Resources.Load<Sprite>("Sprites/Board/tile_water_high") ?? _sprWaterGrid;
      _sprWaterLow = Resources.Load<Sprite>("Sprites/Board/tile_water_low") ?? _sprWaterGrid;
      _sprPlayerStraight = Resources.Load<Sprite>("Sprites/Board/track_player_straight");
      _sprPlayerCurve = Resources.Load<Sprite>("Sprites/Board/track_player_curve");
      _sprPlayerSwitch = Resources.Load<Sprite>("Sprites/Board/track_player_switch");
      _sprFixedStraight = Resources.Load<Sprite>("Sprites/Board/track_fixed_straight");
      _sprFixedCurve = Resources.Load<Sprite>("Sprites/Board/track_fixed_curve");
      _sprMergeT = Resources.Load<Sprite>("Sprites/Board/track_merge_t");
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
      MotherTransform = null;
      HasTideObstacles = false;
      _waterPlane = null;
      _shoalSands.Clear();
      _waterTileRenderers.Clear();
      if (_tideAnimRoutine != null) { StopCoroutine(_tideAnimRoutine); _tideAnimRoutine = null; }

      GridCoords.Rotate90CCW = rotateBoard90CCW;
      if (cameraController == null) cameraController = GetComponent<PortraitCameraController>();
      if (_mainCam == null) _mainCam = Camera.main;
      if (_cachedDirLight == null) _cachedDirLight = FindObjectOfType<Light>();

      ShopService shop = EconomyServiceBridge.Shop;
      RiverThemeSpec riverTheme = shop.GetEquippedRiverTheme();
      CosmeticThemeApplier.ApplyRiverTheme(
        riverTheme,
        _matWater,
        _matShoal,
        _matBankSand,
        _mainCam,
        _cachedDirLight,
        out _activeCameraBgColor);

      _activeBoatSkinId = EconomyServiceBridge.Economy.EquippedBoatSkin;
      _activeBoatSkin = shop.GetEquippedBoatSkin();
      _activePropId = EconomyServiceBridge.Economy.EquippedBoatProp;
      _activePropSpec = shop.GetEquippedBoatProp();
      GameplayVFX.ApplyWakeVfxSpec(shop.GetEquippedWakeVfx());

      CurrentLevel = LevelIO.LoadFromResources(id);
      _boardRoot = new GameObject("BoardRoot_" + CurrentLevel.Id).transform;
      _ambientMotion = _boardRoot.gameObject.AddComponent<AmbientBoardMotion>();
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

      for (int i = 0; i < CurrentLevel.Boats.Count; i++)
      {
        SpawnBoat(CurrentLevel.Boats[i]);
      }

      SetupCamera(CurrentLevel);
      bool startHigh = Simulation.IsHighTide(0, CurrentLevel.TidePeriod, CurrentLevel.TideHigh);
      SetTideVisual(startHigh, instant: true);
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
      if (_boatBadges.TryGetValue(boatN, out BoatNumberBadge badge) && badge != null)
      {
        badge.SetWaitCount(waitTicks);
      }
    }

    private void BuildWaterBackdrop(int width, int height)
    {
      GameObject water = GameObject.CreatePrimitive(PrimitiveType.Cube);
      water.name = "RiverWaterPlane";
      water.transform.SetParent(_boardRoot, false);
      water.transform.position = GridCoords.GridPointToWorld((width - 1) * 0.5f, (height - 1) * 0.5f, -0.56f);
      water.transform.localScale = new Vector3(90f, 1f, 90f);
      water.GetComponent<Renderer>().sharedMaterial = _matWater;
      _waterPlane = water.transform;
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
      var rng = new System.Random(level.Id != null ? level.Id.GetHashCode() : 42);
      int marginWest = 5;
      int marginEast = 12;
      int marginSide = 6;

      for (int y = -marginSide; y < h + marginSide; y++)
      {
        for (int x = -marginWest; x < w + marginEast; x++)
        {
          if (x >= 0 && x < w && y >= 0 && y < h) continue;
          if (y == exitRowY && x >= w) continue;
          if (rng.NextDouble() > 0.55) continue;

          float jitterX = (float)(rng.NextDouble() * 0.44 - 0.22);
          float jitterY = (float)(rng.NextDouble() * 0.44 - 0.22);
          float rotY = (float)(rng.NextDouble() * 360.0);
          float scale = bankScale * (float)(0.85 + rng.NextDouble() * 0.50);

          Vector3 pos = GridCoords.GridPointToWorld(x + jitterX, y + jitterY, 0.01f);
          GameObject palm = Instantiate(_prefabBank, pos, Quaternion.Euler(0f, rotY, 0f), _boardRoot);
          palm.transform.localScale = Vector3.one * scale;
          palm.name = $"OuterPalm_{x}_{y}";
          _ambientMotion?.RegisterPalm(palm.transform);
        }
      }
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
      slab.GetComponent<Renderer>().sharedMaterial = _matBankSand;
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
          sand.GetComponent<Renderer>().sharedMaterial = _matBankSand;
          Destroy(sand.GetComponent<Collider>());

          bool spawnPalm = ((cell.X * 19 + cell.Y * 31) % 7) < 3;
          if (spawnPalm && _prefabBank != null)
          {
            float rotY = ((cell.X * 73 + cell.Y * 37) & 3) * 90f;
            GameObject bank = Instantiate(_prefabBank, pos + Vector3.up * 0.01f, Quaternion.Euler(0f, rotY, 0f), _boardRoot);
            bank.transform.localScale = Vector3.one * bankScale;
            bank.name = $"BankPalm_{cell.X}_{cell.Y}";
            _ambientMotion?.RegisterPalm(bank.transform);
          }
          break;

        case TileKind.Empty:
          SpawnWaterTileMarker(cell, isShoal: false, "Empty");
          break;

        case TileKind.Channel:
        case TileKind.Merge:
          SpawnWaterTileMarker(cell, isShoal: false, "ChannelBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot, tile.MergeOut);
          break;

        case TileKind.Shoal:
          SpawnWaterTileMarker(cell, isShoal: true, "Shoal");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot);
          HasTideObstacles = true;
          break;

        case TileKind.Bridge:
          SpawnWaterTileMarker(cell, isShoal: false, "BridgeBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot);
          HasTideObstacles = true;
          if (_prefabBridge != null)
          {
            bool isVertical = tile.HasSide(Dir.N) || tile.HasSide(Dir.S);
            float bridgeRotY = GridCoords.GridYawToWorldYaw(isVertical ? 0f : 90f);
            Instantiate(_prefabBridge, pos + Vector3.up * 0.05f, Quaternion.Euler(0f, bridgeRotY, 0f), _boardRoot);
          }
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
            CosmeticThemeApplier.ApplyMotherMaterial(mother.transform, _activeBoatSkinId, _activeBoatSkin);
            CosmeticThemeApplier.AttachMotherBoatProp(mother.transform, _activePropId, _activePropSpec);
            BoatNumberBadge.AttachMotherGoal(mother.transform);
            _ambientMotion?.RegisterBoat(mother.transform);
          }
          break;
      }
    }

    private void SpawnWaterTileMarker(Cell cell, bool isShoal, string prefix)
    {
      if (isShoal)
      {
        GameObject shoal = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shoal.name = $"ShoalSand_{cell.X}_{cell.Y}";
        shoal.transform.SetParent(_boardRoot, false);
        shoal.transform.position = GridCoords.CellToWorld(cell, -0.0645f);
        shoal.transform.localScale = new Vector3(0.96f, 0.003f, 0.96f);
        shoal.GetComponent<Renderer>().sharedMaterial = _matShoal;
        Destroy(shoal.GetComponent<Collider>());
        _shoalSands.Add(shoal.transform);
      }

      Sprite initialSpr = _sprWaterHigh != null ? _sprWaterHigh : _sprWaterGrid;
      if (initialSpr == null) return;

      var go = new GameObject($"{prefix}_{cell.X}_{cell.Y}");
      go.transform.SetParent(_boardRoot, false);
      go.transform.position = GridCoords.CellToWorld(cell, -0.048f);
      go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

      var sr = go.AddComponent<SpriteRenderer>();
      sr.sprite = initialSpr;
      sr.sortingOrder = 0;
      _waterTileRenderers.Add(sr);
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

      Material boatMat = CosmeticThemeApplier.GetOrCreateBoatMaterial(
        _activeBoatSkinId,
        _activeBoatSkin,
        boatDef.N,
        GetBoatMaterial(boatDef.N));
      if (boatMat != null)
      {
        MeshRenderer mr = boat.GetComponentInChildren<MeshRenderer>();
        if (mr != null) mr.sharedMaterial = boatMat;
      }

      CosmeticThemeApplier.AttachSmallBoatProp(
        boat.transform,
        _activePropId,
        _activePropSpec,
        boatDef.Goods,
        _prefabPoleWatermelon,
        _prefabPolePineapple,
        poleLocalOffset,
        poleLocalScale);

      BoatTransforms[boatDef.N] = boat.transform;
      BoatNumberBadge badge = BoatNumberBadge.Attach(boat.transform, boatDef.N);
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

          SetBoatWaitCount(b.N, 0);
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

          // Reserve overhead clearance above Mother Boat (GOAL banner), bridges, and small boats so they never clip the Top HUD
          if (t.Kind == TileKind.Mother || t.Kind == TileKind.Bridge || _boatStartCells.Contains(new Cell(x, y)))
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

    public void SetTideVisual(bool isHighTide, bool instant = false)
    {
      if (_tideAnimRoutine != null)
      {
        StopCoroutine(_tideAnimRoutine);
        _tideAnimRoutine = null;
      }

      Sprite targetSprite = isHighTide ? _sprWaterHigh : _sprWaterLow;
      if (targetSprite != null)
      {
        for (int i = 0; i < _waterTileRenderers.Count; i++)
        {
          if (_waterTileRenderers[i] != null)
            _waterTileRenderers[i].sprite = targetSprite;
        }
      }

      float targetTideLerp = isHighTide ? 1f : 0f;
      float targetWaterY = isHighTide ? -0.560f : -0.568f;
      float targetShoalY = isHighTide ? -0.0645f : -0.0465f;
      Color targetColor = isHighTide
        ? new Color(0.122f, 0.369f, 0.412f, 1f)
        : new Color(0.275f, 0.604f, 0.580f, 1f);

      if (instant)
      {
        ApplyTideState(targetWaterY, targetShoalY, targetColor, targetTideLerp);
      }
      else if (gameObject.activeInHierarchy)
      {
        _tideAnimRoutine = StartCoroutine(AnimateTideRoutine(targetWaterY, targetShoalY, targetColor, targetTideLerp));
      }
    }

    private IEnumerator AnimateTideRoutine(float targetWaterY, float targetShoalY, Color targetColor, float targetTideLerp)
    {
      float startWaterY = _waterPlane != null ? _waterPlane.position.y : targetWaterY;
      float startShoalY = _shoalSands.Count > 0 && _shoalSands[0] != null ? _shoalSands[0].position.y : targetShoalY;
      float startTideLerp = _currentTideLerp;
      Color startColor = (_matWater != null && _matWater.HasProperty(PropBaseColor))
        ? _matWater.GetColor(PropBaseColor)
        : targetColor;

      float duration = 0.38f;
      float elapsed = 0f;
      while (elapsed < duration)
      {
        elapsed += Time.deltaTime;
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
        ApplyTideState(
          Mathf.Lerp(startWaterY, targetWaterY, t),
          Mathf.Lerp(startShoalY, targetShoalY, t),
          Color.Lerp(startColor, targetColor, t),
          Mathf.Lerp(startTideLerp, targetTideLerp, t));
        yield return null;
      }

      ApplyTideState(targetWaterY, targetShoalY, targetColor, targetTideLerp);
      _tideAnimRoutine = null;
    }

    private void ApplyTideState(float waterY, float shoalY, Color waterColor, float tideLerp)
    {
      _currentTideLerp = tideLerp;

      if (_waterPlane != null)
      {
        Vector3 p = _waterPlane.position;
        p.y = waterY;
        _waterPlane.position = p;
      }

      if (_matWater != null)
      {
        if (_matWater.HasProperty(PropTideLerp))
        {
          _matWater.SetFloat(PropTideLerp, tideLerp);
        }
        else if (_matWater.HasProperty(PropBaseColor))
        {
          _matWater.SetColor(PropBaseColor, waterColor);
        }
      }

      for (int i = 0; i < _shoalSands.Count; i++)
      {
        if (_shoalSands[i] == null) continue;
        Vector3 p = _shoalSands[i].position;
        p.y = shoalY;
        _shoalSands[i].position = p;
      }
    }
  }
}