using GheGame.Game.Board;
using GheGame.Game.Economy;
using GheGame.Game.Gameplay;
using UnityEngine;

namespace GheGame.Game.Shop
{
  /// <summary>
  /// Renders an animated 3D Mekong floating market diorama in the upper viewport of Shop.unity.
  /// Shares CosmeticThemeApplier directly with BoardBuilder3D so previewing any River Theme,
  /// Boat Skin, 3D Boat Prop, or Wake VFX produces a 1:1 preview of in-game appearance.
  /// </summary>
  public sealed class ShopPreviewStage3D : MonoBehaviour
  {
    [Header("Fallback Boat Hull Materials")]
    [SerializeField] private Material matBoatRed;
    [SerializeField] private Material matBoatYellow;
    [SerializeField] private Material matBoatBlue;

    [Header("Framing")]
    [SerializeField] private float cameraPitch = 44f;
    [SerializeField] private float cameraYaw = 10f;
    [SerializeField] private float stageOrthoSize = 2.95f;
    [SerializeField] private float bottomOverlayFrac = 0.54f;
    [SerializeField] private float topBarFrac = 0.085f;

    public bool IsHighTide { get; private set; } = true;

    private Camera _cam;
    private Light _dirLight;
    private Transform _stageRoot;
    private Transform _motherTransform;
    private readonly Transform[] _smallBoats = new Transform[3];
    private readonly Vector3[] _smallBoatBasePos = new Vector3[3];
    private Transform _shoalSand;
    private readonly Transform[] _palms = new Transform[4];
    private readonly Vector3[] _palmBaseScale = new Vector3[4];

    private static readonly int PropTideLerp = Shader.PropertyToID("_TideLerp");
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropShadowTint = Shader.PropertyToID("_ShadowTint");
    private static readonly int PropUseTexture = Shader.PropertyToID("_UseTexture");
    private static readonly int PropOutlineWidth = Shader.PropertyToID("_OutlineWidth");

    private Material _matWater;
    private Material _matWaterLane;
    private Material _matShoal;
    private Material _matBankSand;

    private GameObject _prefabPoleWatermelon;
    private GameObject _prefabPolePineapple;
    private Sprite _sprWaterLane;

    private RiverThemeSpec _currentRiver;
    private BoatSkinSpec _currentBoatSkin;
    private string _currentBoatSkinId = EconomyDefaults.BoatDefaultId;
    private string _currentPropId = EconomyDefaults.PropDefaultId;
    private BoatPropSpec _currentPropSpec;
    private WakeVfxSpec _currentVfx;
    private Color _bgColor = new Color(0.165f, 0.420f, 0.455f, 1f);

    private float _currentTideLerp = 1f;
    private float _targetTideLerp = 1f;
    private float _wakeTimer;
    private float _sparkTimer;
    private bool _showAmbientSparkles;
    private int _lastScreenW;
    private int _lastScreenH;
    private bool _built;

    public void ConfigureFallbackMaterials(Material red, Material yellow, Material blue)
    {
      if (matBoatRed == null) matBoatRed = red;
      if (matBoatYellow == null) matBoatYellow = yellow;
      if (matBoatBlue == null) matBoatBlue = blue;
    }

    private void Start()
    {
      EnsureBuilt();
    }

    private void OnDestroy()
    {
      if (_matWater != null) Destroy(_matWater);
      if (_matWaterLane != null) Destroy(_matWaterLane);
      if (_matShoal != null) Destroy(_matShoal);
      if (_matBankSand != null) Destroy(_matBankSand);
    }

    private void Update()
    {
      if (!_built) return;

      if (Screen.width != _lastScreenW || Screen.height != _lastScreenH)
      {
        FrameCamera();
      }

      float now = Time.unscaledTime;
      for (int i = 0; i < _smallBoats.Length; i++)
      {
        Transform tr = _smallBoats[i];
        if (tr == null) continue;
        Vector3 basePos = _smallBoatBasePos[i];
        float phase = now * 2.2f + i * 1.4f;
        tr.position = new Vector3(basePos.x, basePos.y + Mathf.Sin(phase) * 0.016f, basePos.z);
        tr.rotation = Quaternion.Euler(Mathf.Sin(phase * 0.8f) * 2.2f, -90f, Mathf.Cos(phase) * 1.8f);
      }

      if (_motherTransform != null)
      {
        float mPhase = now * 1.6f;
        _motherTransform.position = new Vector3(-0.08f, -0.040f + Mathf.Sin(mPhase) * 0.012f, 1.02f);
        _motherTransform.rotation = Quaternion.Euler(0f, -90f, Mathf.Sin(mPhase) * 1.2f);
      }

      for (int i = 0; i < _palms.Length; i++)
      {
        if (_palms[i] == null) continue;
        float sway = Mathf.Sin(now * 1.4f + i * 1.1f) * 2.5f;
        _palms[i].localRotation = Quaternion.Euler(sway, 40f * i, sway * 0.5f);
      }

      if (!Mathf.Approximately(_currentTideLerp, _targetTideLerp))
      {
        _currentTideLerp = Mathf.MoveTowards(_currentTideLerp, _targetTideLerp, Time.unscaledDeltaTime * 3.0f);
        ApplyTideLerp(_currentTideLerp);
      }

      _wakeTimer += Time.unscaledDeltaTime;
      if (_wakeTimer >= 0.48f)
      {
        _wakeTimer = 0f;
        SpawnStageWakes();
      }

      if (_showAmbientSparkles)
      {
        _sparkTimer += Time.unscaledDeltaTime;
        if (_sparkTimer >= 0.72f)
        {
          _sparkTimer = 0f;
          SpawnStageAmbientVfx();
        }
      }
    }

    public void EnsureBuilt()
    {
      if (_built) return;
      _built = true;

      _cam = Camera.main;
      _dirLight = FindObjectOfType<Light>();
      InitMaterials();
      BuildDiorama();
      FrameCamera();
      ApplyTideLerp(1f);
    }

    public void PreviewLoadout(
      RiverThemeSpec river,
      string boatSkinId,
      BoatSkinSpec boatSkin,
      string propId,
      BoatPropSpec propSpec,
      WakeVfxSpec vfx)
    {
      EnsureBuilt();

      _currentRiver = river ?? new RiverThemeSpec();
      _currentBoatSkinId = string.IsNullOrEmpty(boatSkinId) ? EconomyDefaults.BoatDefaultId : boatSkinId;
      _currentBoatSkin = boatSkin ?? new BoatSkinSpec();
      _currentPropId = string.IsNullOrEmpty(propId) ? EconomyDefaults.PropDefaultId : propId;
      _currentPropSpec = propSpec ?? new BoatPropSpec();
      _currentVfx = vfx ?? new WakeVfxSpec();

      CosmeticThemeApplier.ApplyRiverTheme(
        _currentRiver,
        _matWater,
        _matShoal,
        _matBankSand,
        _cam,
        _dirLight,
        out _bgColor);

      ApplyBoatsVisuals();
      GameplayVFX.ApplyWakeVfxSpec(_currentVfx);
      _showAmbientSparkles = !string.IsNullOrEmpty(_currentVfx.particleShape) &&
        !string.Equals(_currentVfx.particleShape, "star", System.StringComparison.Ordinal);
    }

    public void SetShowAmbientVfx(bool enabled)
    {
      _showAmbientSparkles = enabled;
    }

    public void SetHighTide(bool highTide)
    {
      EnsureBuilt();
      IsHighTide = highTide;
      _targetTideLerp = highTide ? 1f : 0f;
    }

    public bool ToggleTide()
    {
      SetHighTide(!IsHighTide);
      return IsHighTide;
    }

    public void TriggerPreviewCelebration()
    {
      EnsureBuilt();
      if (_smallBoats[1] != null)
      {
        GameplayVFX.PlayDockCelebration(_smallBoats[1], _motherTransform);
      }
      SpawnStageWakes();
    }

    private void InitMaterials()
    {
      Shader toonShader = Shader.Find("FloatMarket/ToonOutline") ?? Shader.Find("Universal Render Pipeline/Lit");
      Shader waterShader = Shader.Find("FloatMarket/ToonWater");
      _matWater = waterShader != null
        ? new Material(waterShader)
        : new Material(toonShader);

      Shader laneShader = Shader.Find("FloatMarket/WaterLane");
      if (laneShader != null) _matWaterLane = new Material(laneShader);

      _matShoal = CreateToonMat(toonShader, "#E5C38E", "#C4A06C");
      _matBankSand = CreateToonMat(toonShader, "#E5C38E", "#C8A46E");

      _prefabPoleWatermelon = Resources.Load<GameObject>("Prefabs/Pole_Watermelon");
      _prefabPolePineapple = Resources.Load<GameObject>("Prefabs/Pole_Pineapple");
      _sprWaterLane = Resources.Load<Sprite>("Sprites/Board/track_player_straight");
    }

    private void BuildDiorama()
    {
      _stageRoot = new GameObject("ShopPreviewStageRoot").transform;

      // Wide river plane so viewport never shows gaps on tall/wide Portrait ratios
      GameObject water = GameObject.CreatePrimitive(PrimitiveType.Cube);
      water.name = "StageRiverPlane";
      water.transform.SetParent(_stageRoot, false);
      water.transform.position = new Vector3(0f, -0.56f, 0.25f);
      water.transform.localScale = new Vector3(45f, 1f, 45f);
      water.GetComponent<Renderer>().sharedMaterial = _matWater;
      Destroy(water.GetComponent<Collider>());

      // Left and right warm sand banks framing the river channel
      SpawnBankSlab("StageBank_Left", new Vector3(-2.65f, -0.02f, 0.2f), new Vector3(2.8f, 0.14f, 18f));
      SpawnBankSlab("StageBank_Right", new Vector3(2.55f, -0.02f, 0.2f), new Vector3(2.8f, 0.14f, 18f));

      // Shoal patch so High/Low Tide preview shows both water shimmer & emerging sand bar
      GameObject shoal = GameObject.CreatePrimitive(PrimitiveType.Cube);
      shoal.name = "StageShoal";
      shoal.transform.SetParent(_stageRoot, false);
      shoal.transform.position = new Vector3(0.75f, -0.0645f, 0.72f);
      shoal.transform.localScale = new Vector3(0.95f, 0.004f, 0.95f);
      shoal.GetComponent<Renderer>().sharedMaterial = _matShoal;
      Destroy(shoal.GetComponent<Collider>());
      _shoalSand = shoal.transform;

      // Subtle guide waterway lanes aligned North-South behind Mother Boat (matching BoardBuilder3D Y=90)
      if (_sprWaterLane != null)
      {
        for (int s = 0; s < 3; s++)
        {
          var lane = new GameObject($"StageLane_{s}");
          lane.transform.SetParent(_stageRoot, false);
          lane.transform.position = new Vector3(-0.08f, -0.044f, (s - 1) * 0.95f + 0.12f);
          lane.transform.rotation = Quaternion.Euler(90f, 90f, 0f);
          var sr = lane.AddComponent<SpriteRenderer>();
          sr.sprite = _sprWaterLane;
          if (_matWaterLane != null) sr.sharedMaterial = _matWaterLane;
          sr.sortingOrder = 1;
        }
      }

      // Lush flanking palm trees
      GameObject palmPrefab = Resources.Load<GameObject>("Prefabs/Bank_Palm");
      if (palmPrefab != null)
      {
        Vector3[] palmPos =
        {
          new Vector3(-1.42f, 0.04f, 1.32f),
          new Vector3(-1.55f, 0.04f, -0.22f),
          new Vector3(1.36f, 0.04f, 1.18f),
          new Vector3(1.48f, 0.04f, -0.35f)
        };
        for (int i = 0; i < palmPos.Length; i++)
        {
          GameObject p = Instantiate(palmPrefab, palmPos[i], Quaternion.Euler(0f, 40f * i, 0f), _stageRoot);
          p.transform.localScale = Vector3.one * (0.92f + (i % 2) * 0.14f);
          _palms[i] = p.transform;
          _palmBaseScale[i] = p.transform.localScale;
        }
      }

      // Mother Boat at river north
      GameObject motherPrefab = Resources.Load<GameObject>("Prefabs/Mother");
      if (motherPrefab != null)
      {
        GameObject mother = Instantiate(motherPrefab, new Vector3(-0.08f, -0.040f, 1.02f), Quaternion.Euler(0f, -90f, 0f), _stageRoot);
        mother.name = "StageMotherBoat";
        mother.transform.localScale = Vector3.one * 1.18f;
        _motherTransform = mother.transform;
        BoatNumberBadge.AttachMotherGoal(mother.transform);
      }

      // Three small trader boats fanned naturally on the foreground river
      GameObject boatPrefab = Resources.Load<GameObject>("Prefabs/Boat");
      if (boatPrefab != null)
      {
        Vector3[] positions =
        {
          new Vector3(-0.74f, -0.040f, -0.10f),
          new Vector3(-0.02f, -0.040f, -0.32f),
          new Vector3(0.70f, -0.040f, -0.08f)
        };
        for (int i = 0; i < 3; i++)
        {
          GameObject boat = Instantiate(boatPrefab, positions[i], Quaternion.Euler(0f, -90f, 0f), _stageRoot);
          boat.name = $"StageBoat_{i + 1}";
          boat.transform.localScale = Vector3.one * 0.94f;
          _smallBoats[i] = boat.transform;
          _smallBoatBasePos[i] = positions[i];
          BoatNumberBadge.Attach(boat.transform, i + 1);
        }
      }
    }

    private void ApplyBoatsVisuals()
    {
      if (_motherTransform != null)
      {
        CosmeticThemeApplier.ApplyMotherMaterial(_motherTransform, _currentBoatSkinId, _currentBoatSkin);
        CosmeticThemeApplier.AttachMotherBoatProp(_motherTransform, _currentPropId, _currentPropSpec);
      }

      string[] goods = { "watermelon", "pineapple", "watermelon" };
      Material[] fallbacks = { matBoatRed, matBoatYellow, matBoatBlue };

      for (int i = 0; i < _smallBoats.Length; i++)
      {
        Transform boat = _smallBoats[i];
        if (boat == null) continue;

        int boatNum = i + 1;
        Material mat = CosmeticThemeApplier.GetOrCreateBoatMaterial(
          _currentBoatSkinId,
          _currentBoatSkin,
          boatNum,
          fallbacks[i]);
        if (mat != null)
        {
          MeshRenderer mr = boat.GetComponentInChildren<MeshRenderer>();
          if (mr != null) mr.sharedMaterial = mat;
        }

        CosmeticThemeApplier.AttachSmallBoatProp(
          boat,
          _currentPropId,
          _currentPropSpec,
          goods[i],
          _prefabPoleWatermelon,
          _prefabPolePineapple,
          new Vector3(-0.32f, 0.14f, 0.08f),
          0.65f);
      }
    }

    private void SpawnStageWakes()
    {
      for (int i = 0; i < _smallBoats.Length; i++)
      {
        Transform tr = _smallBoats[i];
        if (tr == null) continue;
        Vector3 stern = tr.position - Vector3.forward * 0.42f;
        stern.y = -0.042f;
        GameplayVFX.SpawnWaterRipple(stern, maxScale: 0.62f, duration: 0.42f, alpha: 0.55f);
      }
    }

    private void SpawnStageAmbientVfx()
    {
      for (int i = 0; i < _smallBoats.Length; i++)
      {
        Transform tr = _smallBoats[i];
        if (tr == null) continue;
        GameplayVFX.SpawnAmbientBurst(tr.position + Vector3.up * 0.20f, 2);
      }
    }

    private void ApplyTideLerp(float lerp)
    {
      if (_matWater != null && _matWater.HasProperty(PropTideLerp))
      {
        _matWater.SetFloat(PropTideLerp, lerp);
      }
      if (_shoalSand != null)
      {
        float y = Mathf.Lerp(-0.0425f, -0.0645f, lerp);
        Vector3 p = _shoalSand.position;
        p.y = y;
        _shoalSand.position = p;
      }
    }

    private void FrameCamera()
    {
      if (_cam == null) _cam = Camera.main;
      if (_cam == null) return;

      _lastScreenW = Screen.width;
      _lastScreenH = Screen.height;

      _cam.orthographic = true;
      _cam.clearFlags = CameraClearFlags.SolidColor;
      _cam.backgroundColor = _bgColor;
      _cam.transform.rotation = Quaternion.Euler(cameraPitch, cameraYaw, 0f);

      float aspect = Mathf.Max(0.25f, _cam.aspect);
      float usableH = Mathf.Max(0.22f, 1f - topBarFrac - bottomOverlayFrac);
      // Scale orthoSize smoothly so width 3.0 units fits on both 9:16 and 20:9
      float orthoFromWidth = 2.05f / aspect;
      float orthoSize = Mathf.Max(stageOrthoSize, orthoFromWidth);

      float viewportCenterYNorm = bottomOverlayFrac - topBarFrac;
      Vector3 right = _cam.transform.right;
      Vector3 up = _cam.transform.up;
      Vector3 dioramaCenter = new Vector3(0f, 0.25f, 0.45f);

      float centerR = Vector3.Dot(dioramaCenter, right);
      float centerU = Vector3.Dot(dioramaCenter, up);
      float targetU = centerU - viewportCenterYNorm * orthoSize;

      Vector3 focusPoint = dioramaCenter;
      float det = right.x * up.z - right.z * up.x;
      if (Mathf.Abs(det) > 0.0001f)
      {
        float fx = (centerR * up.z - right.z * targetU) / det;
        float fz = (right.x * targetU - centerR * up.x) / det;
        focusPoint = new Vector3(fx, 0f, fz);
      }

      _cam.orthographicSize = orthoSize;
      _cam.transform.position = focusPoint - _cam.transform.forward * 18f;
    }

    private void SpawnBankSlab(string slabName, Vector3 pos, Vector3 scale)
    {
      GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
      slab.name = slabName;
      slab.transform.SetParent(_stageRoot, false);
      slab.transform.position = pos;
      slab.transform.localScale = scale;
      slab.GetComponent<Renderer>().sharedMaterial = _matBankSand;
      Destroy(slab.GetComponent<Collider>());
    }

    private static Material CreateToonMat(Shader shader, string baseHex, string shadowHex)
    {
      var mat = new Material(shader);
      if (ColorUtility.TryParseHtmlString(baseHex, out Color b)) mat.SetColor(PropBaseColor, b);
      if (ColorUtility.TryParseHtmlString(shadowHex, out Color s)) mat.SetColor(PropShadowTint, s);
      if (mat.HasProperty(PropUseTexture)) mat.SetFloat(PropUseTexture, 0f);
      if (mat.HasProperty(PropOutlineWidth)) mat.SetFloat(PropOutlineWidth, 0f);
      return mat;
    }
  }
}
