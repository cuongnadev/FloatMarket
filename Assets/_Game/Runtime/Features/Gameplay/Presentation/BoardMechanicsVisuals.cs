using System.Collections.Generic;
using GheGame.Core;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>
  /// Manages 3D board visuals and zero-GC animations for v0.3.0 mechanics:
  /// - Water Hyacinth rosettes bobbing, parting wide with bank/yaw, sinking, and shrinking out.
  /// - Oriented scrolling Swift Current quad decals with surge pulse feedback.
  /// - Floating Bell buoys (forward-tilting damped pendulum swing + dual-coded channel badge).
  /// - Double-leaf Stone Arch River Gates (0.70s symmetric forward swing + red/green status lamps + Bell link lines).
  /// - Arched Culvert tunnels (oriented to OpenSide + dual-coded pair badge).
  /// </summary>
  public sealed partial class BoardMechanicsVisuals : MonoBehaviour
  {
    private const float HyacinthClearDuration = 0.62f;
    private const float HyacinthPartDistance = 0.58f;
    private const float HyacinthPartYawDeg = 22f;
    private const float HyacinthPartRollDeg = 16f;
    private const float HyacinthSinkDepth = 0.075f;

    private const float CurrentPulseDuration = 0.28f;

    [Header("Configurable Bell & Gate Timing")]
    [SerializeField] private float bellSwingDuration = 1.25f;
    [SerializeField] private float bellTiltAngleDeg = 34f;
    [SerializeField] private float gateTweenDuration = 0.70f;

    private static readonly Color Channel0Color = new Color(1.00f, 0.42f, 0.21f, 1f); // #FF6B35 Orange Circle
    private static readonly Color Channel1Color = new Color(0.61f, 0.36f, 0.90f, 1f); // #9B5DE5 Purple Diamond
    private static readonly Color Pair0Color = new Color(0.00f, 0.76f, 0.66f, 1f);    // #00C2A8 Teal Circle
    private static readonly Color Pair1Color = new Color(1.00f, 0.36f, 0.66f, 1f);    // #FF5CA8 Lotus Pink Star
    private static readonly Color LampClosedColor = new Color(0.90f, 0.22f, 0.27f, 1f); // #E63946
    private static readonly Color LampOpenColor = new Color(0.22f, 0.83f, 0.33f, 1f);   // #38D353

    private struct HyacinthEntry
    {
      public Cell Cell;
      public Transform Root;
      public Transform Left;
      public Transform Right;
      public Vector3 RootBasePos;
      public Vector3 LeftBaseLocalPos;
      public Vector3 RightBaseLocalPos;
      public Quaternion LeftBaseLocalRot;
      public Quaternion RightBaseLocalRot;
      public float BobPhase;
      public bool Clearing;
      public bool Cleared;
      public float Elapsed;
    }

    private struct CurrentEntry
    {
      public Cell Cell;
      public Transform Quad;
      public Vector3 BaseScale;
      public bool Pulsing;
      public float Elapsed;
    }

    private struct BellEntry
    {
      public Cell Cell;
      public int ChannelId;
      public Dir ForwardDir;
      public float PushSign;
      public Transform Body;
      public Quaternion BodyBaseRot;
      public bool Ringing;
      public float Elapsed;
    }

    private struct GateEntry
    {
      public Cell Cell;
      public int ChannelId;
      public Dir ForwardDir;
      public float OpenDirSign;
      public bool InitialOpen;
      public Transform LeafLeftPivot;
      public Quaternion LeafLeftBaseRot;
      public Transform LeafRightPivot;
      public Quaternion LeafRightBaseRot;
      public Transform BarrierPivot;
      public Quaternion BarrierBaseRot;
      public Renderer LampLeft;
      public Renderer LampRight;
      public float OpenBlend;   // 0 = closed, 1 = open
      public float TargetBlend;
    }

    private readonly List<HyacinthEntry> _hyacinths = new List<HyacinthEntry>(8);
    private readonly Dictionary<Cell, int> _hyacinthLookup = new Dictionary<Cell, int>(8);

    private readonly List<CurrentEntry> _currents = new List<CurrentEntry>(8);
    private readonly Dictionary<Cell, int> _currentLookup = new Dictionary<Cell, int>(8);

    private readonly List<BellEntry> _bells = new List<BellEntry>(4);
    private readonly Dictionary<Cell, int> _bellLookup = new Dictionary<Cell, int>(4);

    private readonly List<GateEntry> _gates = new List<GateEntry>(4);
    private readonly Dictionary<Cell, int> _gateLookup = new Dictionary<Cell, int>(4);

    private readonly List<Material> _instanceMaterials = new List<Material>(4);

    private bool _hasActiveCurrentPulses;
    private bool _hasActiveBells;
    private bool _hasActiveGates;

    private Material _fallbackLeafMat;
    private Material _fallbackFlowerMat;
    private Material _fallbackWoodMat;
    private Material _fallbackBambooMat;
    private Material _fallbackBrassMat;
    private Material _fallbackBrickMat;
    private Material _fallbackMossMat;
    private Material _fallbackDarkMat;
    private Material _badgeCh0Mat;
    private Material _badgeCh1Mat;
    private Material _badgePair0Mat;
    private Material _badgePair1Mat;
    private Material _lampClosedMat;
    private Material _lampOpenMat;
    private Material _linkMatCh0;
    private Material _linkMatCh1;
    private Texture2D _dashTex;

    private void Update()
    {
      float dt = Time.deltaTime;
      float now = Time.time;

      if (_hyacinths.Count > 0) UpdateHyacinths(dt, now);
      if (_hasActiveCurrentPulses) UpdateCurrentPulses(dt);
      if (_hasActiveBells) UpdateBells(dt);
      if (_hasActiveGates) UpdateGates(dt);
    }

    private void UpdateHyacinths(float dt, float now)
    {
      for (int i = 0; i < _hyacinths.Count; i++)
      {
        HyacinthEntry entry = _hyacinths[i];
        if (entry.Cleared) continue;

        if (!entry.Clearing)
        {
          if (entry.Root != null)
          {
            float bob = Mathf.Sin(now * 2.1f + entry.BobPhase) * 0.008f;
            entry.Root.position = entry.RootBasePos + new Vector3(0f, bob, 0f);
          }
          continue;
        }

        entry.Elapsed += dt;
        float t = Mathf.Clamp01(entry.Elapsed / HyacinthClearDuration);

        // Phase 1 [0..0.45]: wide visible parting + outward bank/yaw while holding scale near 1.0
        // Phase 2 [0.45..1.0]: drift slightly further, sink under the water, and shrink to 0
        float partT = Mathf.Clamp01(t / 0.45f);
        float partEase = 1f - (1f - partT) * (1f - partT);
        float driftExtra = t > 0.45f ? (t - 0.45f) / 0.55f : 0f;
        float offset = HyacinthPartDistance * (partEase + 0.22f * driftExtra);
        float yaw = HyacinthPartYawDeg * (partEase + 0.15f * driftExtra);
        float roll = HyacinthPartRollDeg * partEase;

        float fadeT = t <= 0.45f ? 0f : Mathf.Clamp01((t - 0.45f) / 0.55f);
        float fadeEase = fadeT * fadeT;
        float scale = t <= 0.45f ? Mathf.Lerp(1f, 0.94f, t / 0.45f) : Mathf.Lerp(0.94f, 0f, fadeEase);
        float sinkY = -HyacinthSinkDepth * fadeEase;

        if (entry.Root != null)
        {
          entry.Root.position = entry.RootBasePos + new Vector3(0f, sinkY, 0f);
        }
        if (entry.Left != null)
        {
          entry.Left.localPosition = entry.LeftBaseLocalPos + new Vector3(-offset, 0f, 0f);
          entry.Left.localRotation = entry.LeftBaseLocalRot * Quaternion.Euler(0f, -yaw, roll);
          entry.Left.localScale = Vector3.one * scale;
        }
        if (entry.Right != null)
        {
          entry.Right.localPosition = entry.RightBaseLocalPos + new Vector3(offset, 0f, 0f);
          entry.Right.localRotation = entry.RightBaseLocalRot * Quaternion.Euler(0f, yaw, -roll);
          entry.Right.localScale = Vector3.one * scale;
        }

        if (t >= 1f)
        {
          entry.Clearing = false;
          entry.Cleared = true;
          if (entry.Root != null) entry.Root.gameObject.SetActive(false);
        }

        _hyacinths[i] = entry;
      }
    }

    private void UpdateCurrentPulses(float dt)
    {
      bool any = false;
      for (int i = 0; i < _currents.Count; i++)
      {
        CurrentEntry entry = _currents[i];
        if (!entry.Pulsing) continue;

        entry.Elapsed += dt;
        float t = Mathf.Clamp01(entry.Elapsed / CurrentPulseDuration);
        float bump = Mathf.Sin(t * Mathf.PI) * 0.24f;
        if (entry.Quad != null)
        {
          entry.Quad.localScale = entry.BaseScale * (1f + bump);
        }

        if (t >= 1f)
        {
          entry.Pulsing = false;
          if (entry.Quad != null) entry.Quad.localScale = entry.BaseScale;
        }
        else
        {
          any = true;
        }
        _currents[i] = entry;
      }
      _hasActiveCurrentPulses = any;
    }

    private void UpdateBells(float dt)
    {
      bool any = false;
      float dur = Mathf.Max(0.2f, bellSwingDuration);
      for (int i = 0; i < _bells.Count; i++)
      {
        BellEntry entry = _bells[i];
        if (!entry.Ringing) continue;

        entry.Elapsed += dt;
        float t = Mathf.Clamp01(entry.Elapsed / dur);
        // Forward push tilt in boat travel direction, then damped pendulum oscillation decaying to 0
        float angle = bellTiltAngleDeg * Mathf.Sin(t * Mathf.PI * 4.5f) * Mathf.Exp(-t * 3.2f) * (1f - t);
        if (entry.Body != null)
        {
          // Negative local X rotation sends hanging -Y toward +Z (ForwardDir)
          entry.Body.localRotation = entry.BodyBaseRot * Quaternion.Euler(-entry.PushSign * angle, 0f, 0f);
        }

        if (t >= 1f)
        {
          entry.Ringing = false;
          if (entry.Body != null) entry.Body.localRotation = entry.BodyBaseRot;
        }
        else
        {
          any = true;
        }
        _bells[i] = entry;
      }
      _hasActiveBells = any;
    }

    private void UpdateGates(float dt)
    {
      bool any = false;
      float speed = 1f / Mathf.Max(0.05f, gateTweenDuration);
      for (int i = 0; i < _gates.Count; i++)
      {
        GateEntry entry = _gates[i];
        if (Mathf.Abs(entry.OpenBlend - entry.TargetBlend) <= 0.004f)
        {
          if (entry.OpenBlend != entry.TargetBlend)
          {
            entry.OpenBlend = entry.TargetBlend;
            ApplyGatePose(ref entry);
            _gates[i] = entry;
          }
          continue;
        }

        entry.OpenBlend = Mathf.MoveTowards(entry.OpenBlend, entry.TargetBlend, dt * speed);
        ApplyGatePose(ref entry);
        _gates[i] = entry;
        any = true;
      }
      _hasActiveGates = any;
    }

    private void ApplyGatePose(ref GateEntry entry)
    {
      float eased = entry.OpenBlend * entry.OpenBlend * (3f - 2f * entry.OpenBlend);
      float swingAngle = entry.OpenDirSign * eased * 85f;
      if (entry.LeafLeftPivot != null || entry.LeafRightPivot != null)
      {
        // Double-leaf doors meet at centerline x=0 when closed and part forward along +Z (boat travel direction).
        if (entry.LeafLeftPivot != null)
        {
          entry.LeafLeftPivot.localRotation = entry.LeafLeftBaseRot * Quaternion.Euler(0f, -swingAngle, 0f);
        }
        if (entry.LeafRightPivot != null)
        {
          entry.LeafRightPivot.localRotation = entry.LeafRightBaseRot * Quaternion.Euler(0f, swingAngle, 0f);
        }
      }
      else if (entry.BarrierPivot != null)
      {
        // Legacy single-leaf fallback
        entry.BarrierPivot.localRotation = entry.BarrierBaseRot * Quaternion.Euler(0f, -swingAngle, 0f);
      }

      bool showOpen = entry.TargetBlend >= 0.5f;
      Material lampMat = showOpen ? _lampOpenMat : _lampClosedMat;
      if (lampMat != null)
      {
        if (entry.LampLeft != null) entry.LampLeft.sharedMaterial = lampMat;
        if (entry.LampRight != null) entry.LampRight.sharedMaterial = lampMat;
      }
    }

    private void OnDestroy()
    {
      DestroySafe(_fallbackLeafMat);
      DestroySafe(_fallbackFlowerMat);
      DestroySafe(_fallbackWoodMat);
      DestroySafe(_fallbackBambooMat);
      DestroySafe(_fallbackBrassMat);
      DestroySafe(_fallbackBrickMat);
      DestroySafe(_fallbackMossMat);
      DestroySafe(_fallbackDarkMat);
      DestroySafe(_badgeCh0Mat);
      DestroySafe(_badgeCh1Mat);
      DestroySafe(_badgePair0Mat);
      DestroySafe(_badgePair1Mat);
      DestroySafe(_lampClosedMat);
      DestroySafe(_lampOpenMat);
      DestroySafe(_linkMatCh0);
      DestroySafe(_linkMatCh1);
      DestroySafe(_dashTex);
      for (int i = 0; i < _instanceMaterials.Count; i++)
      {
        DestroySafe(_instanceMaterials[i]);
      }
      _instanceMaterials.Clear();
    }

    private static void DestroySafe(Object obj)
    {
      if (obj != null) Destroy(obj);
    }

    public void ResetForNewBoard()
    {
      _hyacinths.Clear();
      _hyacinthLookup.Clear();
      _currents.Clear();
      _currentLookup.Clear();
      _bells.Clear();
      _bellLookup.Clear();
      _gates.Clear();
      _gateLookup.Clear();
      _hasActiveCurrentPulses = false;
      _hasActiveBells = false;
      _hasActiveGates = false;
    }

    public void SpawnHyacinth(Cell cell, Tile tile, Transform parent, GameObject prefabHyacinth)
    {
      Dir axis = tile != null && (tile.HasSide(Dir.N) || tile.HasSide(Dir.S)) ? Dir.N : Dir.E;
      Vector3 axisWorld = GridCoords.DirToWorldVector(axis);
      float yaw = Mathf.Atan2(axisWorld.x, axisWorld.z) * Mathf.Rad2Deg;
      Vector3 worldPos = GridCoords.CellToWorld(cell, -0.025f);
      Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

      GameObject rootGo = prefabHyacinth != null
        ? Instantiate(prefabHyacinth, worldPos, rot, parent)
        : CreateFallbackHyacinth(worldPos, rot, parent);

      rootGo.name = $"Hyacinth_{cell.X}_{cell.Y}";

      Transform left = FindDescendant(rootGo.transform, "Cluster_Left");
      Transform right = FindDescendant(rootGo.transform, "Cluster_Right");

      if (left == null && right == null && rootGo.transform.childCount >= 2)
      {
        left = rootGo.transform.GetChild(0);
        right = rootGo.transform.GetChild(1);
      }

      int idx = _hyacinths.Count;
      _hyacinths.Add(new HyacinthEntry
      {
        Cell = cell,
        Root = rootGo.transform,
        Left = left,
        Right = right,
        RootBasePos = worldPos,
        LeftBaseLocalPos = left != null ? left.localPosition : Vector3.zero,
        RightBaseLocalPos = right != null ? right.localPosition : Vector3.zero,
        LeftBaseLocalRot = left != null ? left.localRotation : Quaternion.identity,
        RightBaseLocalRot = right != null ? right.localRotation : Quaternion.identity,
        BobPhase = cell.X * 1.37f + cell.Y * 2.13f,
        Clearing = false,
        Cleared = false,
        Elapsed = 0f
      });
      _hyacinthLookup[cell] = idx;
    }

    public void SpawnCurrent(Cell cell, Dir flowDir, Transform parent, Material matWaterCurrent)
    {
      GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
      quad.name = $"CurrentFlow_{cell.X}_{cell.Y}";
      quad.transform.SetParent(parent, false);
      quad.transform.position = GridCoords.CellToWorld(cell, -0.038f);

      Vector3 flowWorld = GridCoords.DirToWorldVector(flowDir);
      float quadYaw = Mathf.Atan2(flowWorld.x, flowWorld.z) * Mathf.Rad2Deg;
      quad.transform.rotation = Quaternion.Euler(90f, quadYaw, 0f);
      Vector3 baseScale = new Vector3(0.92f, 0.92f, 1f);
      quad.transform.localScale = baseScale;

      Collider col = quad.GetComponent<Collider>();
      if (col != null) Destroy(col);

      Renderer rend = quad.GetComponent<Renderer>();
      if (rend != null && matWaterCurrent != null)
      {
        rend.sharedMaterial = matWaterCurrent;
      }

      _currentLookup[cell] = _currents.Count;
      _currents.Add(new CurrentEntry
      {
        Cell = cell,
        Quad = quad.transform,
        BaseScale = baseScale,
        Pulsing = false,
        Elapsed = 0f
      });
    }

    public void PulseCurrentVisual(Cell cell)
    {
      if (!_currentLookup.TryGetValue(cell, out int idx)) return;
      if (idx < 0 || idx >= _currents.Count) return;

      CurrentEntry entry = _currents[idx];
      entry.Pulsing = true;
      entry.Elapsed = 0f;
      _currents[idx] = entry;
      _hasActiveCurrentPulses = true;
    }

    public void SpawnBell(Cell cell, Tile tile, Transform parent, GameObject prefabBell)
    {
      Dir axis = tile != null && (tile.HasSide(Dir.N) || tile.HasSide(Dir.S)) ? Dir.N : Dir.E;
      Vector3 axisWorld = GridCoords.DirToWorldVector(axis);
      float yaw = Mathf.Atan2(axisWorld.x, axisWorld.z) * Mathf.Rad2Deg;
      Vector3 worldPos = GridCoords.CellToWorld(cell, -0.030f);
      Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

      GameObject rootGo = prefabBell != null
        ? Instantiate(prefabBell, worldPos, rot, parent)
        : CreateFallbackBell(worldPos, rot, parent);
      rootGo.name = $"Bell_{cell.X}_{cell.Y}_Ch{tile.ChannelId}";

      Transform body = FindDescendant(rootGo.transform, "Bell_Body");
      AttachChannelBadge(rootGo.transform, tile.ChannelId, new Vector3(0f, 0.62f, 0f), 0.16f);

      _bellLookup[cell] = _bells.Count;
      _bells.Add(new BellEntry
      {
        Cell = cell,
        ChannelId = tile.ChannelId,
        ForwardDir = axis,
        PushSign = 1f,
        Body = body,
        BodyBaseRot = body != null ? body.localRotation : Quaternion.identity,
        Ringing = false,
        Elapsed = 0f
      });
    }

    public void RingBellVisual(Cell cell, Dir travelDir)
    {
      if (!_bellLookup.TryGetValue(cell, out int idx)) return;
      if (idx < 0 || idx >= _bells.Count) return;

      BellEntry entry = _bells[idx];
      entry.PushSign = (travelDir == entry.ForwardDir) ? 1f : -1f;
      entry.Ringing = true;
      entry.Elapsed = 0f;
      _bells[idx] = entry;
      _hasActiveBells = true;
    }

    public void SpawnGate(Cell cell, Tile tile, Transform parent, GameObject prefabGate)
    {
      EnsureBadgeMaterials();
      Dir axis = tile != null && (tile.HasSide(Dir.N) || tile.HasSide(Dir.S)) ? Dir.N : Dir.E;
      Vector3 axisWorld = GridCoords.DirToWorldVector(axis);
      float yaw = Mathf.Atan2(axisWorld.x, axisWorld.z) * Mathf.Rad2Deg;
      Vector3 worldPos = GridCoords.CellToWorld(cell, -0.030f);
      Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

      GameObject rootGo = prefabGate != null
        ? Instantiate(prefabGate, worldPos, rot, parent)
        : CreateFallbackGate(worldPos, rot, parent);
      rootGo.name = $"Gate_{cell.X}_{cell.Y}_Ch{tile.ChannelId}";

      Transform leafLeft = FindDescendant(rootGo.transform, "Gate_LeafLeft");
      Transform leafRight = FindDescendant(rootGo.transform, "Gate_LeafRight");
      Transform barrier = FindDescendant(rootGo.transform, "Gate_Barrier");
      AttachChannelBadge(rootGo.transform, tile.ChannelId, new Vector3(-0.43f, 0.62f, 0.08f), 0.13f);
      AttachChannelBadge(rootGo.transform, tile.ChannelId, new Vector3(0.43f, 0.62f, 0.08f), 0.13f);

      Renderer lampLeft = AttachStatusLamp(rootGo.transform, new Vector3(-0.43f, 0.42f, 0.155f), tile.InitialOpen);
      Renderer lampRight = AttachStatusLamp(rootGo.transform, new Vector3(0.43f, 0.42f, 0.155f), tile.InitialOpen);

      GateEntry entry = new GateEntry
      {
        Cell = cell,
        ChannelId = tile.ChannelId,
        ForwardDir = axis,
        OpenDirSign = 1f,
        InitialOpen = tile.InitialOpen,
        LeafLeftPivot = leafLeft,
        LeafLeftBaseRot = leafLeft != null ? leafLeft.localRotation : Quaternion.identity,
        LeafRightPivot = leafRight,
        LeafRightBaseRot = leafRight != null ? leafRight.localRotation : Quaternion.identity,
        BarrierPivot = barrier,
        BarrierBaseRot = barrier != null ? barrier.localRotation : Quaternion.identity,
        LampLeft = lampLeft,
        LampRight = lampRight,
        OpenBlend = tile.InitialOpen ? 1f : 0f,
        TargetBlend = tile.InitialOpen ? 1f : 0f
      };
      ApplyGatePose(ref entry);
      _gateLookup[cell] = _gates.Count;
      _gates.Add(entry);
    }

    public void SetGateStates(bool[] openByChannel, bool instant)
    {
      if (openByChannel == null) return;
      bool any = false;
      for (int i = 0; i < _gates.Count; i++)
      {
        GateEntry entry = _gates[i];
        bool isOpen = entry.ChannelId >= 0 && entry.ChannelId < openByChannel.Length && openByChannel[entry.ChannelId];
        float target = isOpen ? 1f : 0f;
        entry.TargetBlend = target;
        if (instant)
        {
          entry.OpenBlend = target;
        }
        else if (Mathf.Abs(entry.OpenBlend - target) > 0.004f)
        {
          any = true;
        }
        ApplyGatePose(ref entry);
        _gates[i] = entry;
      }
      if (any) _hasActiveGates = true;
    }

    public void SetGateCellOpen(Cell cell, bool open)
    {
      if (!_gateLookup.TryGetValue(cell, out int idx)) return;
      if (idx < 0 || idx >= _gates.Count) return;

      GateEntry entry = _gates[idx];
      float target = open ? 1f : 0f;
      if (Mathf.Approximately(entry.TargetBlend, target)) return;

      entry.TargetBlend = target;
      ApplyGatePose(ref entry);
      _gates[idx] = entry;
      _hasActiveGates = true;
    }

    public void BuildBellGateLinks(Transform parent)
    {
      if (_bells.Count == 0 || _gates.Count == 0) return;
      EnsureLinkMaterials();

      for (int bi = 0; bi < _bells.Count; bi++)
      {
        BellEntry bell = _bells[bi];
        Vector3 start = GridCoords.CellToWorld(bell.Cell, -0.036f);
        Material mat = bell.ChannelId == 1 ? _linkMatCh1 : _linkMatCh0;

        for (int gi = 0; gi < _gates.Count; gi++)
        {
          GateEntry gate = _gates[gi];
          if (gate.ChannelId != bell.ChannelId) continue;

          Vector3 end = GridCoords.CellToWorld(gate.Cell, -0.036f);
          float dist = Vector3.Distance(start, end);

          var go = new GameObject($"Link_Ch{bell.ChannelId}_{bell.Cell.X}_{bell.Cell.Y}_{gate.Cell.X}_{gate.Cell.Y}");
          go.transform.SetParent(parent, false);
          var lr = go.AddComponent<LineRenderer>();
          lr.useWorldSpace = true;
          lr.positionCount = 2;
          lr.SetPosition(0, start);
          lr.SetPosition(1, end);
          lr.startWidth = 0.055f;
          lr.endWidth = 0.055f;
          lr.textureMode = LineTextureMode.Tile;
          lr.sharedMaterial = mat;
          Material instMat = lr.material;
          instMat.mainTextureScale = new Vector2(Mathf.Max(2f, dist * 3.0f), 1f);
          _instanceMaterials.Add(instMat);
          lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
          lr.receiveShadows = false;
          lr.alignment = LineAlignment.TransformZ;
          go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }
      }
    }

    public void SpawnCulvert(Cell cell, Tile tile, Transform parent, GameObject prefabCulvert)
    {
      Dir openSide = tile != null && tile.OpenSide.HasValue ? tile.OpenSide.Value : Dir.E;
      Vector3 openWorld = GridCoords.DirToWorldVector(openSide);
      float yaw = Mathf.Atan2(openWorld.x, openWorld.z) * Mathf.Rad2Deg;
      Vector3 worldPos = GridCoords.CellToWorld(cell, -0.035f);
      Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

      GameObject rootGo = prefabCulvert != null
        ? Instantiate(prefabCulvert, worldPos, rot, parent)
        : CreateFallbackCulvert(worldPos, rot, parent);
      rootGo.name = $"Culvert_{cell.X}_{cell.Y}_P{tile.PairId}";

      AttachPairBadge(rootGo.transform, tile.PairId, new Vector3(0f, 0.78f, 0.34f), 0.19f);
    }

    public void ClearHyacinthVisual(Cell cell)
    {
      if (!_hyacinthLookup.TryGetValue(cell, out int idx)) return;
      if (idx < 0 || idx >= _hyacinths.Count) return;

      HyacinthEntry entry = _hyacinths[idx];
      if (entry.Cleared || entry.Clearing) return;

      entry.Clearing = true;
      entry.Elapsed = 0f;
      _hyacinths[idx] = entry;
    }

    public void ResetAllMechanics()
    {
      _hasActiveCurrentPulses = false;
      _hasActiveBells = false;
      _hasActiveGates = false;

      for (int i = 0; i < _hyacinths.Count; i++)
      {
        HyacinthEntry entry = _hyacinths[i];
        entry.Clearing = false;
        entry.Cleared = false;
        entry.Elapsed = 0f;

        if (entry.Root != null)
        {
          entry.Root.gameObject.SetActive(true);
          entry.Root.position = entry.RootBasePos;
        }
        if (entry.Left != null)
        {
          entry.Left.localPosition = entry.LeftBaseLocalPos;
          entry.Left.localRotation = entry.LeftBaseLocalRot;
          entry.Left.localScale = Vector3.one;
        }
        if (entry.Right != null)
        {
          entry.Right.localPosition = entry.RightBaseLocalPos;
          entry.Right.localRotation = entry.RightBaseLocalRot;
          entry.Right.localScale = Vector3.one;
        }
        _hyacinths[i] = entry;
      }

      for (int i = 0; i < _currents.Count; i++)
      {
        CurrentEntry entry = _currents[i];
        entry.Pulsing = false;
        entry.Elapsed = 0f;
        if (entry.Quad != null) entry.Quad.localScale = entry.BaseScale;
        _currents[i] = entry;
      }

      for (int i = 0; i < _bells.Count; i++)
      {
        BellEntry entry = _bells[i];
        entry.Ringing = false;
        entry.Elapsed = 0f;
        if (entry.Body != null) entry.Body.localRotation = entry.BodyBaseRot;
        _bells[i] = entry;
      }

      for (int i = 0; i < _gates.Count; i++)
      {
        GateEntry entry = _gates[i];
        float init = entry.InitialOpen ? 1f : 0f;
        entry.OpenBlend = init;
        entry.TargetBlend = init;
        ApplyGatePose(ref entry);
        _gates[i] = entry;
      }
    }

  }
}
