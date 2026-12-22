using System;
using System.Collections.Generic;
using GheGame.Contracts.Audio;
using GheGame.Contracts.Gameplay;
using GheGame.Core;
using GheGame.Game.Board;
using UnityEngine;

namespace GheGame.Game.Gameplay
{
  /// <summary>
  /// Visual Hint Path Booster v2:
  /// - Renders glowing golden dotted waypoints with soft aura and animated flow arrows for 3-way merges.
  /// - Automatically clears each ghost tile with a golden ripple as soon as the player places the matching channel/Anchor.
  /// - First 3 levels (1-1..1-3) offer free hints; later levels consume 1 charge and award +1 upon unlocking a new level.
  /// </summary>
  public class HintGhostController : MonoBehaviour
  {
    private sealed class GhostPieceEntry
    {
      public PlacedPiece Target;
      public GameObject Visual;
      public SpriteRenderer Renderer;
      public int OrderIndex;
    }

    private sealed class GhostAnchorEntry
    {
      public Cell Cell;
      public GameObject Visual;
      public Vector3 BasePos;
      public Vector3 BaseScale;
    }

    [SerializeField] private BoardBuilder3D board;
    [SerializeField] private PathDrawerInput pathDrawer;
    [SerializeField] private GameplayRunner runner;
    [SerializeField] private int piecesPerReveal = 2;

    public event Action OnHintStateChanged;

    public bool HasActiveGhosts => _activePieceGhosts.Count > 0 || _activeAnchorGhosts.Count > 0;

    private Transform _ghostRoot;
    private readonly Dictionary<Cell, GhostPieceEntry> _activePieceGhosts = new Dictionary<Cell, GhostPieceEntry>();
    private readonly Dictionary<Cell, GhostAnchorEntry> _activeAnchorGhosts = new Dictionary<Cell, GhostAnchorEntry>();
    private readonly List<Cell> _cleanupBuffer = new List<Cell>(8);

    private static Sprite _sprGuideStraight;
    private static Sprite _sprGuideCurve;
    private static Sprite _sprGuideMerge;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      _sprGuideStraight = null;
      _sprGuideCurve = null;
      _sprGuideMerge = null;
    }

    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropShadowTint = Shader.PropertyToID("_ShadowTint");
    private static readonly int PropUseTexture = Shader.PropertyToID("_UseTexture");
    private static readonly int PropOutlineWidth = Shader.PropertyToID("_OutlineWidth");

    private Material _ghostSpriteMat;
    private Material _ghostAnchorMat;

    private bool _hiddenForRun;
    private float _boostFlashTimer;
    private int _spawnSequence;

    private ILevelProgressionService _progressionService;
    private IAudioService _audio;

    public void InitializeServices(ILevelProgressionService progression, IAudioService audio)
    {
      _progressionService = progression;
      _audio = audio;
    }

    private void Awake()
    {
      _ghostRoot = new GameObject("HintGhosts_Root").transform;
      _ghostRoot.SetParent(transform, false);

      Shader spriteShader = GheGame.Core.Unity.ShaderRegistry.Find("Sprites/Default");
      if (spriteShader != null)
      {
        _ghostSpriteMat = new Material(spriteShader);
      }

      Shader toon = GheGame.Core.Unity.ShaderRegistry.Find("FloatMarket/ToonOutline");
      if (toon != null)
      {
        _ghostAnchorMat = new Material(toon);
        _ghostAnchorMat.SetColor(PropBaseColor, new Color(1.00f, 0.86f, 0.30f, 1f));
        _ghostAnchorMat.SetColor(PropShadowTint, new Color(0.86f, 0.62f, 0.14f, 1f));
        _ghostAnchorMat.SetFloat(PropUseTexture, 0f);
        _ghostAnchorMat.SetFloat(PropOutlineWidth, 0.014f);
      }

      if (_sprGuideStraight == null) _sprGuideStraight = CreateDottedGuideSprite(256, GuideShape.Straight);
      if (_sprGuideCurve == null) _sprGuideCurve = CreateDottedGuideSprite(256, GuideShape.Curve);
      if (_sprGuideMerge == null) _sprGuideMerge = CreateDottedGuideSprite(256, GuideShape.Merge);
    }

    private void OnDestroy()
    {
      if (_ghostSpriteMat != null) Destroy(_ghostSpriteMat);
      if (_ghostAnchorMat != null) Destroy(_ghostAnchorMat);
    }

    private void OnEnable()
    {
      if (pathDrawer != null) pathDrawer.OnBoardEdited += SyncGhostsWithPlayerBoard;
      if (runner != null)
      {
        runner.OnLevelLoaded += ClearAllGhosts;
        runner.OnRunStateChanged += HandleRunStateChanged;
      }
    }

    private void OnDisable()
    {
      if (pathDrawer != null) pathDrawer.OnBoardEdited -= SyncGhostsWithPlayerBoard;
      if (runner != null)
      {
        runner.OnLevelLoaded -= ClearAllGhosts;
        runner.OnRunStateChanged -= HandleRunStateChanged;
      }
    }

    private void Update()
    {
      if (_hiddenForRun || (_activePieceGhosts.Count == 0 && _activeAnchorGhosts.Count == 0))
        return;

      if (_boostFlashTimer > 0f)
        _boostFlashTimer = Mathf.Max(0f, _boostFlashTimer - Time.unscaledDeltaTime);

      float now = Time.unscaledTime;
      float flashBonus = _boostFlashTimer > 0f ? 0.25f : 0f;

      foreach (var kv in _activePieceGhosts)
      {
        GhostPieceEntry e = kv.Value;
        if (e.Renderer == null) continue;

        float wave = 0.5f + 0.5f * Mathf.Sin(now * 4.8f - e.OrderIndex * 0.65f);
        float alpha = Mathf.Clamp01(Mathf.Lerp(0.55f, 0.98f, wave) + flashBonus);
        e.Renderer.color = new Color(1f, 1f, 1f, alpha);
      }

      foreach (var kv in _activeAnchorGhosts)
      {
        GhostAnchorEntry a = kv.Value;
        if (a.Visual == null) continue;
        float bob = Mathf.Sin(now * 5.2f) * 0.07f;
        float sc = 1f + Mathf.Sin(now * 4.5f) * 0.08f;
        a.Visual.transform.position = a.BasePos + Vector3.up * (0.14f + bob);
        a.Visual.transform.localScale = a.BaseScale * sc;
      }
    }

    public bool TryRevealNextHint(out string statusMessage)
    {
      statusMessage = string.Empty;
      return RevealHintInternal(piecesPerReveal, consumeBooster: true, allowAudio: true);
    }

    /// <summary>Reveals up to maxPieces missing solution pieces (or an Anchor ghost) free for idle tutorial gentle hints.</summary>
    public bool RevealGentleTutorialHint(int maxPieces = 1)
    {
      if (HasActiveGhosts)
      {
        _boostFlashTimer = 0.65f;
        return true;
      }
      return RevealHintInternal(Mathf.Max(1, maxPieces), consumeBooster: false, allowAudio: false);
    }

    private bool RevealHintInternal(int maxRevealCount, bool consumeBooster, bool allowAudio)
    {
      if (board == null || board.CurrentLevel == null || pathDrawer == null) return false;
      if (runner != null && runner.IsRunning) return false;

      Placement sol = board.CurrentLevel.Solution;
      bool hasSolution = sol != null && ((sol.Pieces != null && sol.Pieces.Count > 0) || (sol.Anchors != null && sol.Anchors.Count > 0));
      if (!hasSolution) return false;

      SyncGhostsWithPlayerBoard();

      var nextPieces = new List<PlacedPiece>();
      if (sol.Pieces != null)
      {
        for (int i = 0; i < sol.Pieces.Count; i++)
        {
          PlacedPiece p = sol.Pieces[i];
          if (!pathDrawer.MatchesSolutionPiece(p) && !_activePieceGhosts.ContainsKey(p.Pos))
          {
            nextPieces.Add(p);
          }
        }
      }

      var nextAnchors = new List<Cell>();
      if (sol.Anchors != null)
      {
        for (int i = 0; i < sol.Anchors.Count; i++)
        {
          Cell a = sol.Anchors[i];
          if (!pathDrawer.HasAnchorAt(a) && !_activeAnchorGhosts.ContainsKey(a))
          {
            nextAnchors.Add(a);
          }
        }
      }

      if (nextPieces.Count == 0 && nextAnchors.Count == 0)
      {
        _boostFlashTimer = 0.65f;
        if (allowAudio) _audio?.PlayButtonClick();
        return true;
      }

      if (consumeBooster && (_progressionService == null || !_progressionService.TryConsumeHintBooster()))
      {
        if (allowAudio)
        {
          _audio?.PlayBudgetEmpty();
          HapticFeedback.ErrorBuzz();
        }
        OnHintStateChanged?.Invoke();
        return false;
      }

      int revealedCount = 0;
      int limit = Mathf.Max(1, maxRevealCount);

      for (int i = 0; i < nextPieces.Count && revealedCount < limit; i++)
      {
        SpawnPieceGhost(nextPieces[i]);
        revealedCount++;
      }

      if (revealedCount < limit && nextAnchors.Count > 0)
      {
        SpawnAnchorGhost(nextAnchors[0]);
        revealedCount++;
      }

      _boostFlashTimer = 0.55f;
      if (allowAudio)
      {
        _audio?.PlayDock();
        HapticFeedback.LightTap();
      }

      OnHintStateChanged?.Invoke();
      return revealedCount > 0;
    }

    public void ClearAllGhosts()
    {
      foreach (var kv in _activePieceGhosts)
      {
        if (kv.Value.Visual != null) Destroy(kv.Value.Visual);
      }
      foreach (var kv in _activeAnchorGhosts)
      {
        if (kv.Value.Visual != null) Destroy(kv.Value.Visual);
      }
      _activePieceGhosts.Clear();
      _activeAnchorGhosts.Clear();
      _hiddenForRun = false;
      _spawnSequence = 0;
      OnHintStateChanged?.Invoke();
    }

    private void HandleRunStateChanged(bool isRunning)
    {
      _hiddenForRun = isRunning;
      if (_ghostRoot != null)
      {
        _ghostRoot.gameObject.SetActive(!isRunning);
      }
    }

    private void SyncGhostsWithPlayerBoard()
    {
      if (pathDrawer == null) return;

      _cleanupBuffer.Clear();
      foreach (var kv in _activePieceGhosts)
      {
        if (pathDrawer.MatchesSolutionPiece(kv.Value.Target))
        {
          _cleanupBuffer.Add(kv.Key);
        }
      }
      for (int i = 0; i < _cleanupBuffer.Count; i++)
      {
        Cell c = _cleanupBuffer[i];
        if (_activePieceGhosts.TryGetValue(c, out GhostPieceEntry entry))
        {
          if (entry.Visual != null) Destroy(entry.Visual);
          _activePieceGhosts.Remove(c);
          GameplayVFX.SpawnWaterRipple(GridCoords.CellToWorld(c, -0.041f), maxScale: 1.2f, duration: 0.36f, alpha: 0.82f, tint: new Color(1f, 0.88f, 0.32f, 0.85f), sortingOrder: 6);
        }
      }

      _cleanupBuffer.Clear();
      foreach (var kv in _activeAnchorGhosts)
      {
        if (pathDrawer.HasAnchorAt(kv.Key))
        {
          _cleanupBuffer.Add(kv.Key);
        }
      }
      for (int i = 0; i < _cleanupBuffer.Count; i++)
      {
        Cell c = _cleanupBuffer[i];
        if (_activeAnchorGhosts.TryGetValue(c, out GhostAnchorEntry entry))
        {
          if (entry.Visual != null) Destroy(entry.Visual);
          _activeAnchorGhosts.Remove(c);
          GameplayVFX.SpawnWaterRipple(GridCoords.CellToWorld(c, -0.041f), maxScale: 1.35f, duration: 0.42f, alpha: 0.88f, tint: new Color(1f, 0.88f, 0.32f, 0.90f), sortingOrder: 6);
        }
      }
    }

    private void SpawnPieceGhost(PlacedPiece piece)
    {
      ResolveOrientation(piece.Sides, piece.MergeOut, out Sprite spr, out float rotY, out bool flipY);
      if (spr == null) return;

      var go = new GameObject($"HintGuide_{piece.Pos.X}_{piece.Pos.Y}");
      go.transform.SetParent(_ghostRoot, false);
      go.transform.position = GridCoords.CellToWorld(piece.Pos, -0.0425f);
      go.transform.rotation = Quaternion.Euler(90f, rotY, 0f);

      var sr = go.AddComponent<SpriteRenderer>();
      sr.sprite = spr;
      if (_ghostSpriteMat != null) sr.sharedMaterial = _ghostSpriteMat;
      sr.flipY = flipY;
      sr.sortingOrder = 3;
      sr.color = Color.white;

      GameplayVFX.PopTrack(go.transform);
      GameplayVFX.SpawnWaterRipple(GridCoords.CellToWorld(piece.Pos, -0.041f), maxScale: 1.25f, duration: 0.40f, alpha: 0.78f, tint: new Color(1f, 0.90f, 0.40f, 0.85f), sortingOrder: 5);

      _activePieceGhosts[piece.Pos] = new GhostPieceEntry
      {
        Target = piece,
        Visual = go,
        Renderer = sr,
        OrderIndex = _spawnSequence++
      };
    }

    private void SpawnAnchorGhost(Cell cell)
    {
      GameObject anchorGo = board.SpawnAnchorVisual(cell);
      if (anchorGo == null) return;

      anchorGo.name = $"HintAnchorGhost_{cell.X}_{cell.Y}";
      anchorGo.transform.SetParent(_ghostRoot, true);

      if (_ghostAnchorMat != null)
      {
        MeshRenderer[] renderers = anchorGo.GetComponentsInChildren<MeshRenderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
          renderers[i].sharedMaterial = _ghostAnchorMat;
        }
      }

      GameplayVFX.SpawnWaterRipple(GridCoords.CellToWorld(cell, -0.041f), maxScale: 1.45f, duration: 0.50f, alpha: 0.90f, tint: new Color(1f, 0.85f, 0.28f, 0.90f), sortingOrder: 5);

      _activeAnchorGhosts[cell] = new GhostAnchorEntry
      {
        Cell = cell,
        Visual = anchorGo,
        BasePos = anchorGo.transform.position,
        BaseScale = anchorGo.transform.localScale
      };
    }

    private enum GuideShape { Straight, Curve, Merge }

    private void ResolveOrientation(Dir[] sides, Dir? mergeOut, out Sprite spr, out float rotY, out bool flipY)
    {
      float gridYaw = 0f;
      flipY = false;

      if (sides != null && sides.Length == 3)
      {
        spr = _sprGuideMerge;
        Dir trunk = mergeOut ?? GridCoords.FindStraightTrunk(sides);
        Dir straightBranch = trunk.Opp();
        Dir curveBranch = GridCoords.FindRemainingDir(sides, trunk, straightBranch);

        gridYaw = GridCoords.DirToLocalRotationY(trunk);
        Dir defaultCurveSide = GridCoords.RotateDirClockwise(Dir.S, trunk);
        flipY = (curveBranch != defaultCurveSide);
        rotY = GridCoords.GridYawToWorldYaw(gridYaw);
        return;
      }

      if (sides != null && sides.Length == 2)
      {
        bool isStraight = sides[0] == sides[1].Opp();
        if (isStraight)
        {
          spr = _sprGuideStraight;
          gridYaw = (sides[0] == Dir.N || sides[0] == Dir.S) ? 90f : 0f;
        }
        else
        {
          spr = _sprGuideCurve;
          if (GridCoords.HasDir(sides, Dir.E) && GridCoords.HasDir(sides, Dir.S)) gridYaw = 0f;
          else if (GridCoords.HasDir(sides, Dir.S) && GridCoords.HasDir(sides, Dir.W)) gridYaw = 90f;
          else if (GridCoords.HasDir(sides, Dir.W) && GridCoords.HasDir(sides, Dir.N)) gridYaw = 180f;
          else gridYaw = 270f;
        }
        rotY = GridCoords.GridYawToWorldYaw(gridYaw);
        return;
      }

      spr = _sprGuideStraight;
      rotY = GridCoords.GridYawToWorldYaw(gridYaw);
    }

    private static Sprite CreateDottedGuideSprite(int size, GuideShape shape)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      var pixels = new Color32[size * size];

      Color auraCol = new Color(1.00f, 0.84f, 0.30f, 1f);
      Color rimCol = new Color(0.96f, 0.68f, 0.14f, 1f);
      Color coreCol = new Color(1.00f, 0.99f, 0.88f, 1f);

      Vector2[] straightDots = { new Vector2(0.17f, 0.50f), new Vector2(0.50f, 0.50f), new Vector2(0.83f, 0.50f) };
      Vector2[] curveDots = { ArcPointES(105f), ArcPointES(135f), ArcPointES(165f) };
      Vector2[] mergeDots = { new Vector2(0.17f, 0.50f), new Vector2(0.48f, 0.50f), ArcPointES(158f), ArcPointES(128f) };

      for (int y = 0; y < size; y++)
      {
        float v = (y + 0.5f) / size;
        for (int x = 0; x < size; x++)
        {
          float u = (x + 0.5f) / size;
          Vector2 uv = new Vector2(u, v);

          float dStraight = Mathf.Abs(v - 0.5f);
          float dCurve = Mathf.Abs(Vector2.Distance(uv, new Vector2(1f, 0f)) - 0.5f);
          float dLane = shape == GuideShape.Straight
            ? dStraight
            : (shape == GuideShape.Curve ? dCurve : Mathf.Min(dStraight, dCurve));

          float auraAlpha = Mathf.SmoothStep(0.19f, 0.0f, dLane) * 0.34f;

          float minDotDist = 99f;
          if (shape == GuideShape.Straight)
          {
            for (int i = 0; i < straightDots.Length; i++)
              minDotDist = Mathf.Min(minDotDist, DistToCapsule(uv, straightDots[i] - new Vector2(0.055f, 0f), straightDots[i] + new Vector2(0.055f, 0f)));
          }
          else if (shape == GuideShape.Curve)
          {
            for (int i = 0; i < curveDots.Length; i++)
              minDotDist = Mathf.Min(minDotDist, Vector2.Distance(uv, curveDots[i]));
          }
          else
          {
            for (int i = 0; i < mergeDots.Length; i++)
              minDotDist = Mathf.Min(minDotDist, Vector2.Distance(uv, mergeDots[i]));

            float chev1 = DistToCapsule(uv, new Vector2(0.71f, 0.61f), new Vector2(0.84f, 0.50f));
            float chev2 = DistToCapsule(uv, new Vector2(0.71f, 0.39f), new Vector2(0.84f, 0.50f));
            minDotDist = Mathf.Min(minDotDist, Mathf.Min(chev1, chev2) * 1.35f);
          }

          float dotRadius = shape == GuideShape.Straight ? 0.048f : 0.068f;
          float outerGlow = Mathf.SmoothStep(dotRadius + 0.055f, dotRadius, minDotDist) * 0.55f;
          float dotBody = Mathf.SmoothStep(dotRadius + 0.012f, dotRadius - 0.008f, minDotDist);
          float dotCore = Mathf.SmoothStep(dotRadius * 0.72f, dotRadius * 0.32f, minDotDist);

          Color c = auraCol;
          float a = auraAlpha;

          float gA = outerGlow;
          a = Mathf.Max(a, gA);
          c = Color.Lerp(c, rimCol, gA);

          if (dotBody > 0.001f)
          {
            Color bodyColor = Color.Lerp(rimCol, coreCol, dotCore);
            c = Color.Lerp(c, bodyColor, dotBody);
            a = Mathf.Max(a, dotBody);
          }

          c.a = Mathf.Clamp01(a);
          pixels[y * size + x] = c;
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static Vector2 ArcPointES(float deg)
    {
      float rad = deg * Mathf.Deg2Rad;
      return new Vector2(1f + 0.5f * Mathf.Cos(rad), 0f + 0.5f * Mathf.Sin(rad));
    }

    private static float DistToCapsule(Vector2 p, Vector2 a, Vector2 b)
    {
      Vector2 pa = p - a;
      Vector2 ba = b - a;
      float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.00001f, Vector2.Dot(ba, ba)));
      return Vector2.Distance(pa, ba * h);
    }
  }
}