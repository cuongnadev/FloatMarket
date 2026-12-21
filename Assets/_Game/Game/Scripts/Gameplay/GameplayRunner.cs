using System;
using System.Collections;
using System.Collections.Generic;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Gameplay;
using GheGame.Contracts.Navigation;
using GheGame.Core;
using GheGame.Game.Audio;
using GheGame.Game.Board;
using GheGame.Game.Economy;
using GheGame.Game.Tutorial;
using GheGame.Game.UI;
using UnityEngine;

namespace GheGame.Game.Gameplay
{
  /// <summary>
  /// Plays back the GheGame.Core.Simulation frames with continuous half-tile + circular arc (R=0.5) interpolation,
  /// corner banking, 2x fast-forward support, Swift Current boost playback, Water Hyacinth clearing, Anchor countdown badges,
  /// and the Mother Boat leading all docked boats North out of port upon Victory.
  /// </summary>
  public class GameplayRunner : MonoBehaviour
  {
    [SerializeField] private BoardBuilder3D board;
    [SerializeField] private PathDrawerInput pathDrawer;
    [SerializeField] private float baseTickDuration = 0.42f;

    [Header("Water Glide & Banking Feel (M1)")]
    [SerializeField] private float curveBankAngle = 8.5f;
    [SerializeField] private float movePitchAngle = 2.0f;
    [SerializeField] private float waveBobAmplitude = 0.009f;

    [Header("3D Failure Alert Icons (M3 - Sliced UI Sprites)")]
    [SerializeField] private Sprite sprAlertCollision;
    [SerializeField] private Sprite sprAlertCurrent;
    [SerializeField] private Sprite sprAlertGate;

    public bool IsRunning { get; private set; }
    public bool IsFastForward { get; private set; }
    public bool IsDeparting { get; private set; }
    public LevelCoinRewardResult LastWinCoinReward { get; private set; }
    public int BalanceBeforeLastWin { get; private set; }

    public event Action<bool> OnRunStateChanged;
    public event Action<bool> OnFastForwardChanged;
    public event Action<RunResult> OnRunFinished;
    public event Action OnLevelLoaded;
    public event Action OnChapterCompleted;

    private static readonly WaitForSeconds WaitQuarterSecond = new WaitForSeconds(0.25f);

    private readonly List<Transform> _convoyBuffer = new List<Transform>(4);
    private readonly List<Vector3> _convoyStartPosBuffer = new List<Vector3>(4);
    private readonly int[] _boostFiredTick = new int[8];
    private readonly int[] _hyacinthFiredTick = new int[8];
    private readonly int[] _culvertInFiredTick = new int[8];
    private readonly int[] _culvertOutFiredTick = new int[8];
    private readonly int[] _bellFiredTick = new int[8];
    private readonly int[] _gateCloseFiredTick = new int[8];
    private readonly int[] _gateToggleFiredTick = new int[8];
    private Sprite _cachedAlertCurrent;
    private Sprite _cachedAlertGate;
    private Coroutine _playRoutine;
    private bool _usedHintInCurrentLevel;

    private void ResetEventTickGuards()
    {
      for (int i = 0; i < _boostFiredTick.Length; i++)
      {
        _boostFiredTick[i] = -1;
        _hyacinthFiredTick[i] = -1;
        _culvertInFiredTick[i] = -1;
        _culvertOutFiredTick[i] = -1;
        _bellFiredTick[i] = -1;
        _gateCloseFiredTick[i] = -1;
        _gateToggleFiredTick[i] = -1;
      }
    }

    private IEconomyService _economyService;
    private ILevelProgressionService _progressionService;
    private ISceneNavigator _sceneNavigator;
    private IModalStateRegistry _modalStates;

    public void InitializeServices(
      IEconomyService economy,
      ILevelProgressionService progression,
      ISceneNavigator sceneNavigator,
      IModalStateRegistry modalStates)
    {
      _economyService = economy;
      _progressionService = progression;
      _sceneNavigator = sceneNavigator;
      _modalStates = modalStates;
    }

    private void Awake()
    {
      if (sprAlertCurrent == null)
      {
        _cachedAlertCurrent = Resources.Load<Sprite>("Sprites/HUD/alert_current");
      }
      if (sprAlertGate == null)
      {
        _cachedAlertGate = Resources.Load<Sprite>("Sprites/HUD/alert_gate");
      }
    }

    private void OnDisable()
    {
      StopAllCoroutines();
      _playRoutine = null;
      IsRunning = false;
      IsFastForward = false;
      IsDeparting = false;
    }

    private void Update()
    {
      bool isTransitioning = _sceneNavigator != null ? _sceneNavigator.IsTransitioning : CloudTransition.IsTransitioning;
      bool isModalOpen = (_modalStates != null && _modalStates.IsAnyModalOpen) || RadioWheelUI.IsModalOpen;
      if (isTransitioning || isModalOpen) return;
      if (Input.GetKeyDown(KeyCode.Space))
      {
        if (!TutorialManager.BlocksShortcut(KeyCode.Space)) TogglePlayStop();
      }
      else if (Input.GetKeyDown(KeyCode.F) && IsRunning)
      {
        if (!TutorialManager.BlocksShortcut(KeyCode.F)) ToggleFastForward();
      }
      else if (Input.GetKeyDown(KeyCode.Z) && !IsRunning)
      {
        if (!TutorialManager.BlocksShortcut(KeyCode.Z)) UndoLastStroke();
      }
      else if (Input.GetKeyDown(KeyCode.Y) && !IsRunning)
      {
        if (!TutorialManager.BlocksShortcut(KeyCode.Y)) RedoLastStroke();
      }
      else if (Input.GetKeyDown(KeyCode.R) && !IsRunning)
      {
        if (!TutorialManager.BlocksShortcut(KeyCode.R)) ResetBoard();
      }
    }

    public void TogglePlayStop()
    {
      if (IsRunning) StopAndResetToEdit();
      else RunSimulation();
    }

    public void ToggleFastForward()
    {
      IsFastForward = !IsFastForward;
      OnFastForwardChanged?.Invoke(IsFastForward);
    }

    public void UndoLastStroke()
    {
      if (IsRunning || pathDrawer == null) return;
      pathDrawer.Undo();
    }

    public void RedoLastStroke()
    {
      if (IsRunning || pathDrawer == null) return;
      pathDrawer.Redo();
    }

    public void ResetBoard()
    {
      if (IsRunning || pathDrawer == null) return;
      _usedHintInCurrentLevel = false;
      pathDrawer.ClearAllPieces();
    }

    /// <summary>Marks that the player used at least one Hint during the active level attempt.</summary>
    public void NotifyHintUsedInAttempt()
    {
      _usedHintInCurrentLevel = true;
    }

    public void RunSimulation()
    {
      if (board == null || board.CurrentLevel == null || pathDrawer == null) return;

      IsRunning = true;
      IsFastForward = false;
      pathDrawer.InputEnabled = false;
      board.SetBoatsIdleBobbing(false);
      board.ResetBoatsToStart();
      board.ResetMechanicsVisuals();
      ResetEventTickGuards();

      OnRunStateChanged?.Invoke(true);
      OnFastForwardChanged?.Invoke(false);

      Placement placement = pathDrawer.BuildPlacement();
      RunResult result = Simulation.Run(board.CurrentLevel, placement);

      _playRoutine = StartCoroutine(PlayFramesRoutine(result));
    }

    public void StopAndResetToEdit()
    {
      if (_playRoutine != null)
      {
        StopCoroutine(_playRoutine);
        _playRoutine = null;
      }
      IsRunning = false;
      IsFastForward = false;
      IsDeparting = false;
      ResetEventTickGuards();
      GameplayVFX.CancelBoatAnimations();
      board.ResetBoatsToStart();
      board.ResetMechanicsVisuals();
      board.SetBoatsIdleBobbing(true);
      pathDrawer.InputEnabled = true;

      OnRunStateChanged?.Invoke(false);
      OnFastForwardChanged?.Invoke(false);
    }

    public void LoadLevel(string nextLevelId)
    {
      GameplayVFX.CancelBoatAnimations();
      if (_playRoutine != null)
      {
        StopCoroutine(_playRoutine);
        _playRoutine = null;
      }

      IsRunning = false;
      IsFastForward = false;
      IsDeparting = false;
      _usedHintInCurrentLevel = false;
      LastWinCoinReward = default;
      BalanceBeforeLastWin = 0;

      board.BuildLevel(nextLevelId);
      pathDrawer.ResetForNewLevel();
      pathDrawer.InputEnabled = true;

      OnRunStateChanged?.Invoke(false);
      OnFastForwardChanged?.Invoke(false);
      OnLevelLoaded?.Invoke();
    }

    private IEnumerator PlayFramesRoutine(RunResult result)
    {
      float wakeTimer = 0f;
      int totalTicks = Mathf.Max(0, result.Frames.Count - 1);

      // 1. Play continuously along globalTau timeline (eliminates inter-tick pauses)
      if (totalTicks > 0)
      {
        float tickDur = Mathf.Max(0.05f, baseTickDuration);
        float globalTau = 0f;
        int completedTicks = 0;
        ResetEventTickGuards();

        InterpolateBoats(result.Frames, 0, 0f);

        while (globalTau < totalTicks)
        {
          float speedMult = IsFastForward ? 2f : 1f;
          // Clamp Time.deltaTime spikes on first frame to prevent boat lunge
          float dt = Mathf.Min(Time.deltaTime, 0.05f) * speedMult;
          globalTau = Mathf.Min(globalTau + dt / tickDur, totalTicks);

          int tickIdx = Mathf.Min(Mathf.FloorToInt(globalTau), totalTicks - 1);
          float progress = Mathf.Clamp01(globalTau - tickIdx);

          InterpolateBoats(result.Frames, tickIdx, progress);

          wakeTimer += dt;
          if (wakeTimer >= 0.13f)
          {
            wakeTimer = 0f;
            SpawnMovingBoatWakes(result.Frames[tickIdx], result.Frames[tickIdx + 1]);
          }

          // Fire Docking / Hyacinth / Anchor arrival events at each whole tick crossed
          int reachedTick = Mathf.FloorToInt(globalTau);
          while (completedTicks < reachedTick)
          {
            int fromIdx = completedTicks;
            int toIdx = completedTicks + 1;
            completedTicks = toIdx;

            TriggerTickArrivalEvents(result.Frames[fromIdx], result.Frames[toIdx], toIdx);
          }

          yield return null;
        }
      }

      // 2. Handle Won / Failed outcome
      if (result.Outcome == Outcome.Won)
      {
        IsDeparting = true;
        float preBeat = 0f;
        while (preBeat < 0.18f)
        {
          preBeat += Time.unscaledDeltaTime;
          yield return null;
        }

        AudioManager.PlayVictory();
        HapticFeedback.MediumTap();
        IEconomyService econ = _economyService ?? EconomyServiceBridge.Economy;
        BalanceBeforeLastWin = econ != null ? econ.Coins : 0;
        LastWinCoinReward = _progressionService != null
          ? _progressionService.MarkCurrentLevelCompleted(_usedHintInCurrentLevel)
          : GameSession.MarkCurrentLevelCompleted(_usedHintInCurrentLevel);
        OnRunFinished?.Invoke(result);

        yield return PlayVictoryDepartureRoutine();

        _playRoutine = null;

        bool isLastChapter = _progressionService != null
          ? _progressionService.IsLastLevelOfCurrentChapter
          : GameSession.IsLastLevelOfCurrentChapter;

        if (isLastChapter)
        {
          OnChapterCompleted?.Invoke();
        }
        else if (_progressionService != null ? _progressionService.AdvanceToNextLevel() : GameSession.TryAdvanceToNextLevel(out _))
        {
          string nextId = _progressionService != null ? _progressionService.CurrentLevelId : GameSession.CurrentLevelId;
          if (_sceneNavigator != null) _sceneNavigator.TransitionAction(() => LoadLevel(nextId));
          else CloudTransition.TransitionAction(() => LoadLevel(nextId));
        }
        else
        {
          OnChapterCompleted?.Invoke();
        }
      }
      else
      {
        board.BoatTransforms.TryGetValue(result.FailBoatN, out Transform failBoat);
        AudioManager.PlayFail();
        HapticFeedback.ErrorBuzz();
        GameplayVFX.PlayFailImpact(
          failBoat,
          GridCoords.CellToWorld(result.FailCell, -0.038f),
          GetFailAlertSprite(result.Reason));

        OnRunFinished?.Invoke(result);
        _playRoutine = null;
      }
    }

    private void TriggerTickArrivalEvents(Frame fromFrame, Frame toFrame, int toTickIdx)
    {
      if (fromFrame.Boats == null || toFrame.Boats == null) return;

      for (int b = 0; b < toFrame.Boats.Length; b++)
      {
        if (board.BoatTransforms.TryGetValue(toFrame.Boats[b].N, out Transform tr) && tr != null)
        {
          if (!fromFrame.Boats[b].Docked && toFrame.Boats[b].Docked)
          {
            AudioManager.PlayDockSuccess();
            HapticFeedback.MediumTap();
            GameplayVFX.PlayDockCelebration(tr, board.MotherTransform);
            board.SetDockSlotDocked(toFrame.Boats[b].N, true);
          }

          board.SetBoatWaitCount(toFrame.Boats[b].N, toFrame.Boats[b].Wait);

          if (toFrame.Boats[b].JustClearedHyacinth)
          {
            if (b >= _hyacinthFiredTick.Length || _hyacinthFiredTick[b] != toTickIdx)
            {
              if (b < _hyacinthFiredTick.Length) _hyacinthFiredTick[b] = toTickIdx;
              TriggerHyacinthClearFX(toFrame.Boats[b].Pos, tr.position);
            }
          }
          // Emit golden water ripple right when Anchor triggers (Wait increases > 0 without hyacinth clear)
          else if (toFrame.Boats[b].Wait > fromFrame.Boats[b].Wait)
          {
            Vector3 pos = new Vector3(tr.position.x, -0.042f, tr.position.z);
            AudioManager.PlayDropAnchor();
            GameplayVFX.SpawnWaterRipple(pos, maxScale: 1.25f, duration: 0.45f, alpha: 0.80f, tint: new Color(0.95f, 0.78f, 0.28f, 0.85f));
          }
        }
      }

      if (toFrame.RungBells != null && toFrame.RungBells.Length > 0)
      {
        bool anyUntriggeredBell = false;
        for (int i = 0; i < toFrame.RungBells.Length; i++)
        {
          Cell bellCell = toFrame.RungBells[i];
          bool alreadyFired = false;
          Dir travelDir = Dir.E;
          for (int b = 0; b < toFrame.Boats.Length; b++)
          {
            if (toFrame.Boats[b].Pos == bellCell)
            {
              if (b < _bellFiredTick.Length && _bellFiredTick[b] == toTickIdx) alreadyFired = true;
              else
              {
                if (b < _bellFiredTick.Length) _bellFiredTick[b] = toTickIdx;
                travelDir = DeltaToDir(bellCell - (toFrame.Boats[b].MidPos ?? fromFrame.Boats[b].Pos), toFrame.Boats[b].Heading);
              }
              break;
            }
          }
          if (!alreadyFired)
          {
            board.RingBellVisual(bellCell, travelDir);
            anyUntriggeredBell = true;
          }
        }
        if (anyUntriggeredBell) AudioManager.PlayBellRing(IsFastForward);
      }

      if (toFrame.GateOpenByChannel != null && fromFrame.GateOpenByChannel != null)
      {
        bool anyToggled = false;
        bool lastOpened = false;
        int len = Mathf.Min(toFrame.GateOpenByChannel.Length, fromFrame.GateOpenByChannel.Length);
        for (int ch = 0; ch < len; ch++)
        {
          if (toFrame.GateOpenByChannel[ch] != fromFrame.GateOpenByChannel[ch])
          {
            if (ch < _gateToggleFiredTick.Length && _gateToggleFiredTick[ch] == toTickIdx) continue;
            if (ch < _gateToggleFiredTick.Length) _gateToggleFiredTick[ch] = toTickIdx;
            anyToggled = true;
            lastOpened = toFrame.GateOpenByChannel[ch];
          }
        }
        if (anyToggled)
        {
          board.SetGateStates(toFrame.GateOpenByChannel, instant: false);
          AudioManager.PlayGateToggle(lastOpened, IsFastForward);
        }
      }
    }

    private void TriggerHyacinthClearFX(Cell cell, Vector3 boatWorldPos)
    {
      board.ClearHyacinthVisual(cell);
      AudioManager.PlayHyacinthClear(IsFastForward);
      Vector3 pos = new Vector3(boatWorldPos.x, -0.042f, boatWorldPos.z);
      GameplayVFX.SpawnWaterRipple(pos, maxScale: 1.25f, duration: 0.45f, alpha: 0.80f, tint: new Color(0.45f, 0.85f, 0.48f, 0.88f));
    }

    private Sprite GetFailAlertSprite(FailReason reason)
    {
      switch (reason)
      {
        case FailReason.AgainstCurrent:
          if (sprAlertCurrent != null) return sprAlertCurrent;
          if (_cachedAlertCurrent == null) _cachedAlertCurrent = Resources.Load<Sprite>("Sprites/HUD/alert_current");
          return _cachedAlertCurrent != null ? _cachedAlertCurrent : sprAlertCollision;
        case FailReason.HitClosedGate:
          if (sprAlertGate != null) return sprAlertGate;
          if (_cachedAlertGate == null) _cachedAlertGate = Resources.Load<Sprite>("Sprites/HUD/alert_gate");
          return _cachedAlertGate != null ? _cachedAlertGate : sprAlertCollision;
        default:
          return sprAlertCollision;
      }
    }

    private void SpawnMovingBoatWakes(Frame fromFrame, Frame toFrame)
    {
      if (fromFrame.Boats == null || toFrame.Boats == null) return;
      for (int b = 0; b < fromFrame.Boats.Length; b++)
      {
        if (fromFrame.Boats[b].InTunnel || toFrame.Boats[b].InTunnel) continue;
        if (fromFrame.Boats[b].Pos == toFrame.Boats[b].Pos) continue;
        if (!board.BoatTransforms.TryGetValue(fromFrame.Boats[b].N, out Transform tr) || tr == null) continue;

        Vector3 stern = tr.position - tr.right * 0.36f;
        stern.y = -0.042f;
        GameplayVFX.SpawnWaterRipple(stern, maxScale: 0.62f, duration: 0.36f, alpha: 0.50f);
      }
    }

    private IEnumerator PlayVictoryDepartureRoutine()
    {
      IsDeparting = true;
      yield return WaitQuarterSecond;

      _convoyBuffer.Clear();
      _convoyStartPosBuffer.Clear();

      if (board.MotherTransform != null)
      {
        _convoyBuffer.Add(board.MotherTransform);
        _convoyStartPosBuffer.Add(board.MotherTransform.position);
      }
      foreach (var kv in board.BoatTransforms)
      {
        if (kv.Value != null)
        {
          _convoyBuffer.Add(kv.Value);
          _convoyStartPosBuffer.Add(kv.Value.position);
        }
      }

      // Sail the convoy out along the river exit direction (North +Z in Portrait rotation)
      Vector3 departDir = GridCoords.DirToWorldVector(Dir.E);
      float realElapsed = 0.25f;
      float elapsed = 0f;
      float departWakeTimer = 0f;
      float departDuration = 1.4f;
      float departDistance = 13f;

      while (elapsed < departDuration)
      {
        realElapsed += Time.unscaledDeltaTime;
        float speedMult = IsFastForward ? 1.8f : 1f;
        float dt = Time.deltaTime * speedMult;
        elapsed += dt;
        float t = Mathf.Clamp01(elapsed / departDuration);
        float easeIn = t * t;

        for (int i = 0; i < _convoyBuffer.Count; i++)
        {
          Vector3 p = _convoyStartPosBuffer[i] + departDir * (departDistance * easeIn);
          p.y = BoardBuilder3D.BoatWaterY + Mathf.Sin(elapsed * 9f) * 0.008f;
          _convoyBuffer[i].position = p;
        }

        departWakeTimer += dt;
        if (departWakeTimer >= 0.13f && t > 0.08f)
        {
          departWakeTimer = 0f;
          for (int i = 0; i < _convoyBuffer.Count; i++)
          {
            Vector3 stern = _convoyBuffer[i].position - departDir * 0.42f;
            stern.y = -0.042f;
            GameplayVFX.SpawnWaterRipple(stern, maxScale: 0.72f, duration: 0.38f, alpha: 0.55f);
          }
        }
        yield return null;
      }

      // Ensure Win Coin Banner and CoinFlyVFX finish before CloudTransition covers screen (even at 2x speed)
      if (LastWinCoinReward.TotalCoins > 0)
      {
        while (realElapsed < 2.55f)
        {
          realElapsed += Time.unscaledDeltaTime;
          yield return null;
        }
      }
      // Keep IsDeparting = true until LoadLevel or StopAndResetToEdit clears it behind clouds to prevent camera snap-back.
    }

    /// <summary>
    /// Smoothly interpolates boat position, tangent heading, and corner bank roll
    /// along the half-tile model (entry edge -> circular arc R=0.5 -> exit edge).
    /// </summary>
    private void InterpolateBoats(List<Frame> frames, int tickIndex, float t)
    {
      Frame fromFrame = frames[tickIndex];
      Frame toFrame = frames[tickIndex + 1];
      if (fromFrame.Boats == null || toFrame.Boats == null) return;

      int lastFrameIdx = frames.Count - 1;
      int toTickIdx = tickIndex + 1;
      float tau = tickIndex + t;
      float baseScale = board.BoatBaseScale;

      for (int b = 0; b < fromFrame.Boats.Length; b++)
      {
        BoatFrame bfA = fromFrame.Boats[b];
        BoatFrame bfB = toFrame.Boats[b];

        if (!board.BoatTransforms.TryGetValue(bfA.N, out Transform tr) || tr == null) continue;

        float wavePhase = tau * Mathf.PI * 2f + b * 1.7f;
        float bobY = BoardBuilder3D.BoatWaterY + Mathf.Sin(wavePhase) * waveBobAmplitude;

        // Early bow-contact Hyacinth clearing so parting visibly precedes boat hull
        if (bfB.JustClearedHyacinth && b < _hyacinthFiredTick.Length && _hyacinthFiredTick[b] != toTickIdx)
        {
          float triggerT = bfB.MidPos.HasValue ? 0.78f : 0.42f;
          if (t >= triggerT)
          {
            _hyacinthFiredTick[b] = toTickIdx;
            TriggerHyacinthClearFX(bfB.Pos, GridCoords.CellToWorld(bfB.Pos, -0.042f));
          }
        }

        // Bow-contact Bell ring + smooth Gate tween on arrival (fires exactly once per pass)
        if (toFrame.RungBells != null && toFrame.RungBells.Length > 0 && b < _bellFiredTick.Length && _bellFiredTick[b] != toTickIdx)
        {
          float bellTriggerT = bfB.MidPos.HasValue ? 0.78f : 0.45f;
          if (t >= bellTriggerT && ContainsCell(toFrame.RungBells, bfB.Pos))
          {
            _bellFiredTick[b] = toTickIdx;
            Dir travelDir = DeltaToDir(bfB.Pos - (bfB.MidPos ?? bfA.Pos), bfB.Heading);
            board.RingBellVisual(bfB.Pos, travelDir);
            AudioManager.PlayBellRing(IsFastForward);

            if (toFrame.GateOpenByChannel != null && fromFrame.GateOpenByChannel != null)
            {
              int len = Mathf.Min(toFrame.GateOpenByChannel.Length, fromFrame.GateOpenByChannel.Length);
              bool anyCh = false;
              bool lastOpen = false;
              for (int ch = 0; ch < len; ch++)
              {
                if (toFrame.GateOpenByChannel[ch] != fromFrame.GateOpenByChannel[ch] &&
                    (ch >= _gateToggleFiredTick.Length || _gateToggleFiredTick[ch] != toTickIdx))
                {
                  if (ch < _gateToggleFiredTick.Length) _gateToggleFiredTick[ch] = toTickIdx;
                  anyCh = true;
                  lastOpen = toFrame.GateOpenByChannel[ch];
                }
              }
              if (anyCh)
              {
                board.SetGateStates(toFrame.GateOpenByChannel, instant: false);
                AudioManager.PlayGateToggle(lastOpen, IsFastForward);
              }
            }
          }
        }

        // Ensure logically open gate is visually open if a trailing boat approaches after an earlier auto-close
        if (board.CurrentLevel != null && board.CurrentLevel.InBounds(bfB.Pos))
        {
          Tile destT = board.CurrentLevel.Grid[bfB.Pos.X, bfB.Pos.Y];
          if (destT != null && destT.Kind == TileKind.Gate &&
              toFrame.GateOpenByChannel != null &&
              destT.ChannelId >= 0 && destT.ChannelId < toFrame.GateOpenByChannel.Length &&
              toFrame.GateOpenByChannel[destT.ChannelId] &&
              bfA.Pos != bfB.Pos && t >= 0.05f)
          {
            board.SetGateCellOpen(bfB.Pos, true);
          }

          // Smoothly close Gate behind a boat once it has cleared the gate cell
          if (bfA.Pos != bfB.Pos && t >= 0.55f && b < _gateCloseFiredTick.Length && _gateCloseFiredTick[b] != toTickIdx &&
              board.CurrentLevel.InBounds(bfA.Pos))
          {
            Tile srcT = board.CurrentLevel.Grid[bfA.Pos.X, bfA.Pos.Y];
            if (srcT != null && srcT.Kind == TileKind.Gate && !AnyOtherBoatEntering(toFrame.Boats, b, bfA.Pos))
            {
              _gateCloseFiredTick[b] = toTickIdx;
              board.SetGateCellOpen(bfA.Pos, false);
            }
          }
        }

        // Case 0: Hidden inside tunnel throughout tick
        if (bfA.InTunnel && bfB.InTunnel)
        {
          tr.localScale = Vector3.zero;
          board.SetBoatBadgeVisible(bfA.N, false);
          continue;
        }

        Cell activeCell;
        Dir enterDir;
        Dir exitDir;
        float u;
        float motionWeight;
        float extraPitch = 0f;
        float sx = 1f, sy = 1f, sz = 1f;
        bool fromCulvert = board.CurrentLevel != null && board.CurrentLevel.InBounds(bfA.Pos) &&
                           board.CurrentLevel.Grid[bfA.Pos.X, bfA.Pos.Y].Kind == TileKind.Culvert;

        if (!bfA.InTunnel && bfB.InTunnel)
        {
          // Entering Culvert: glide into stone arch mouth keeping hull & pole beneath the 0.48m vault
          if (t < 0.45f)
          {
            float s = t / 0.45f;
            activeCell = bfA.Pos;
            enterDir = GetEnterMoveDir(frames, tickIndex, b);
            exitDir = DeltaToDir(bfB.Pos - bfA.Pos, bfA.Heading);
            u = 0.5f + 0.5f * s;
            motionWeight = 1f;
            board.SetBoatBadgeVisible(bfA.N, true);
          }
          else if (t < 0.76f)
          {
            float p = (t - 0.45f) / 0.31f;
            activeCell = bfB.Pos;
            enterDir = DeltaToDir(bfB.Pos - bfA.Pos, bfA.Heading);
            exitDir = enterDir;
            u = 0.32f * p;
            motionWeight = 1f;
            sx = sz = 1f - p * p;
            sy = Mathf.Clamp01(1f - p * 1.45f);
            if (t >= 0.46f) board.SetBoatBadgeVisible(bfA.N, false);
            if (t >= 0.48f && b < _culvertInFiredTick.Length && _culvertInFiredTick[b] != toTickIdx)
            {
              _culvertInFiredTick[b] = toTickIdx;
              AudioManager.PlayCulvertEnter(IsFastForward);
              Vector3 mouth = GridCoords.CellToWorld(bfB.Pos, -0.042f);
              GameplayVFX.SpawnWaterRipple(mouth, maxScale: 1.05f, duration: 0.38f, alpha: 0.72f, tint: new Color(0.50f, 0.90f, 0.92f, 0.85f));
            }
          }
          else
          {
            tr.localScale = Vector3.zero;
            board.SetBoatBadgeVisible(bfA.N, false);
            continue;
          }
        }
        else if (bfA.InTunnel && !bfB.InTunnel)
        {
          // Emerging from paired Culvert: stay hidden under arch until t=0.40, then glide forward out of mouth
          if (t < 0.40f)
          {
            tr.position = GridCoords.CellToWorld(bfB.Pos, bobY);
            tr.localScale = Vector3.zero;
            board.SetBoatBadgeVisible(bfA.N, false);
            continue;
          }
          if (t >= 0.42f && b < _culvertOutFiredTick.Length && _culvertOutFiredTick[b] != toTickIdx)
          {
            _culvertOutFiredTick[b] = toTickIdx;
            AudioManager.PlayCulvertEnter(IsFastForward);
            Vector3 exitPos = GridCoords.CellToWorld(bfB.Pos, -0.042f);
            GameplayVFX.SpawnWaterRipple(exitPos, maxScale: 1.15f, duration: 0.40f, alpha: 0.78f, tint: new Color(0.50f, 0.90f, 0.92f, 0.85f));
          }
          float s = (t - 0.40f) / 0.60f;
          activeCell = bfB.Pos;
          enterDir = bfB.Heading;
          exitDir = bfB.Heading;
          u = Mathf.Lerp(0.32f, 0.78f, s);
          motionWeight = 1f - s * 0.25f;
          sx = sz = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s / 0.55f));
          sy = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((s - 0.12f) / 0.52f));
          board.SetBoatBadgeVisible(bfA.N, t >= 0.70f);
        }
        else if (bfA.Pos == bfB.Pos)
        {
          // Case 1: Boat stationary (waiting on Anchor/Hyacinth or already docked)
          board.SetBoatBadgeVisible(bfA.N, true);
          activeCell = bfA.Pos;
          enterDir = GetEnterMoveDir(frames, tickIndex, b);
          exitDir = GetExitMoveDir(frames, tickIndex, b);
          u = 0.5f;
          motionWeight = 0f;
        }
        else if (bfB.MidPos.HasValue)
        {
          // Case 2: Punchy 2-tile Swift Current boost (fast surge dart across mid cell)
          board.SetBoatBadgeVisible(bfA.N, true);
          Cell mid = bfB.MidPos.Value;
          Dir firstDir = DeltaToDir(mid - bfA.Pos, bfA.Heading);
          Dir secondDir = DeltaToDir(bfB.Pos - mid, firstDir);

          if (t >= 0.20f && b < _boostFiredTick.Length && _boostFiredTick[b] != toTickIdx)
          {
            _boostFiredTick[b] = toTickIdx;
            board.PulseCurrentVisual(mid);
            AudioManager.PlayCurrentBoost(IsFastForward);
            Vector3 flowVec = GridCoords.DirToWorldVector(firstDir);
            Vector3 midWorld = GridCoords.CellToWorld(mid, -0.042f);
            Color boostTint = new Color(0.84f, 0.99f, 1.0f, 0.92f);
            GameplayVFX.SpawnWaterRipple(midWorld - flowVec * 0.30f, maxScale: 0.95f, duration: 0.30f, alpha: 0.85f, tint: boostTint);
            GameplayVFX.SpawnWaterRipple(midWorld, maxScale: 1.25f, duration: 0.38f, alpha: 0.78f, tint: boostTint);
            GameplayVFX.SpawnWaterRipple(midWorld + flowVec * 0.32f, maxScale: 1.48f, duration: 0.46f, alpha: 0.62f, tint: boostTint);
          }

          if (t < 0.20f)
          {
            float s = t / 0.20f;
            activeCell = bfA.Pos;
            enterDir = GetEnterMoveDir(frames, tickIndex, b);
            exitDir = firstDir;
            u = Mathf.Lerp(fromCulvert ? 0.78f : 0.5f, 1f, s);

            bool wasMovingBefore = tickIndex > 0 && frames[tickIndex - 1].Boats[b].Pos != bfA.Pos;
            motionWeight = wasMovingBefore ? 1f : s;
          }
          else if (t < 0.65f)
          {
            float raw = (t - 0.20f) / 0.45f;
            float surge = Mathf.SmoothStep(0f, 1f, Mathf.Pow(raw, 0.78f));
            activeCell = mid;
            enterDir = firstDir;
            exitDir = secondDir;
            u = surge;
            motionWeight = 1f;

            float pulse = Mathf.Sin(raw * Mathf.PI);
            extraPitch = 4.5f * pulse;
            sx = Mathf.Lerp(1f, 1.08f, pulse);
            sy = Mathf.Lerp(1f, 0.96f, pulse);
            sz = Mathf.Lerp(1f, 0.96f, pulse);
          }
          else
          {
            float raw = (t - 0.65f) / 0.35f;
            float coast = 1f - (1f - raw) * (1f - raw);
            activeCell = bfB.Pos;
            enterDir = secondDir;
            exitDir = GetExitMoveDir(frames, tickIndex + 1, b);
            u = 0.5f * coast;

            bool keepsMovingAfter = (tickIndex + 1) < lastFrameIdx && frames[tickIndex + 2].Boats[b].Pos != bfB.Pos;
            motionWeight = keepsMovingAfter ? 1f : (1f - coast);
          }
        }
        else if (t < 0.5f)
        {
          // Case 3a: Standard 1-tile first half -> move from current tile center (or 0.78 after Culvert emerge) to exit edge
          board.SetBoatBadgeVisible(bfA.N, true);
          float s = t * 2f;
          activeCell = bfA.Pos;
          enterDir = GetEnterMoveDir(frames, tickIndex, b);
          exitDir = DeltaToDir(bfB.Pos - bfA.Pos, bfA.Heading);
          u = Mathf.Lerp(fromCulvert ? 0.78f : 0.5f, 1f, s);

          bool wasMovingBefore = tickIndex > 0 && frames[tickIndex - 1].Boats[b].Pos != bfA.Pos;
          motionWeight = wasMovingBefore ? 1f : s;
        }
        else
        {
          // Case 3b: Standard 1-tile second half -> advance from entry edge to destination tile center
          board.SetBoatBadgeVisible(bfA.N, true);
          float s = (t - 0.5f) * 2f;
          activeCell = bfB.Pos;
          enterDir = DeltaToDir(bfB.Pos - bfA.Pos, bfA.Heading);
          exitDir = GetExitMoveDir(frames, tickIndex + 1, b);
          u = 0.5f * s;

          bool keepsMovingAfter = (tickIndex + 1) < lastFrameIdx && frames[tickIndex + 2].Boats[b].Pos != bfB.Pos;
          motionWeight = keepsMovingAfter ? 1f : (1f - s);
        }

        EvaluateTileCurve(
          activeCell,
          enterDir,
          exitDir,
          u,
          bobY,
          motionWeight,
          wavePhase,
          extraPitch,
          out Vector3 worldPos,
          out Quaternion worldRot);

        tr.position = worldPos;
        tr.rotation = worldRot;
        tr.localScale = new Vector3(baseScale * sx, baseScale * sy, baseScale * sz);
      }
    }

    /// <summary>Finds the movement direction the boat used to enter its tile at tickIndex (respecting MidPos on Current boosts).</summary>
    private static Dir GetEnterMoveDir(List<Frame> frames, int tickIndex, int boatIdx)
    {
      for (int k = tickIndex; k >= 1; k--)
      {
        BoatFrame prevB = frames[k - 1].Boats[boatIdx];
        BoatFrame toB = frames[k].Boats[boatIdx];
        if (prevB.InTunnel && !toB.InTunnel)
        {
          return toB.Heading;
        }
        Cell prev = toB.MidPos ?? prevB.Pos;
        Cell curr = toB.Pos;
        if (prev != curr)
        {
          return DeltaToDir(curr - prev, prevB.Heading);
        }
      }
      return frames[0].Boats[boatIdx].Heading;
    }

    /// <summary>Finds the movement direction the boat will use to exit its tile at tickIndex (respecting MidPos on Current boosts).</summary>
    private static Dir GetExitMoveDir(List<Frame> frames, int tickIndex, int boatIdx)
    {
      if (tickIndex < frames.Count - 1)
      {
        Cell curr = frames[tickIndex].Boats[boatIdx].Pos;
        BoatFrame nextFrame = frames[tickIndex + 1].Boats[boatIdx];
        Cell next = nextFrame.MidPos ?? nextFrame.Pos;
        if (next != curr)
        {
          return DeltaToDir(next - curr, frames[tickIndex].Boats[boatIdx].Heading);
        }
      }
      return frames[tickIndex].Boats[boatIdx].Heading;
    }

    private static bool ContainsCell(Cell[] cells, Cell target)
    {
      for (int i = 0; i < cells.Length; i++)
      {
        if (cells[i] == target) return true;
      }
      return false;
    }

    private static bool AnyOtherBoatEntering(BoatFrame[] boats, int selfIdx, Cell cell)
    {
      for (int i = 0; i < boats.Length; i++)
      {
        if (i == selfIdx) continue;
        if (boats[i].Pos == cell || (boats[i].MidPos.HasValue && boats[i].MidPos.Value == cell))
          return true;
      }
      return false;
    }

    private static Dir DeltaToDir(Cell delta, Dir fallback)
    {
      if (delta.X > 0) return Dir.E;
      if (delta.X < 0) return Dir.W;
      if (delta.Y > 0) return Dir.S;
      if (delta.Y < 0) return Dir.N;
      return fallback;
    }

    /// <summary>
    /// Computes world position and rotation on a tile for curve parameter u in [0, 1] (0 = entry edge, 0.5 = tile center, 1 = exit edge).
    /// Straight tiles interpolate linearly; 90-degree turns follow a circular quarter-arc of radius R = 0.5 matching curved sprites.
    /// </summary>
    private void EvaluateTileCurve(
      Cell cell,
      Dir enterDir,
      Dir exitDir,
      float u,
      float y,
      float motionWeight,
      float wavePhase,
      float extraPitchDeg,
      out Vector3 pos,
      out Quaternion rot)
    {
      Vector3 center = GridCoords.CellToWorld(cell, y);
      Vector3 vIn = GridCoords.DirToWorldVector(enterDir);
      Vector3 vOut = GridCoords.DirToWorldVector(exitDir);

      Vector3 edgeIn = center - vIn * 0.5f;
      Vector3 edgeOut = center + vOut * 0.5f;

      Vector3 tangent;
      float rollDeg = 0f;

      if (enterDir == exitDir || enterDir == exitDir.Opp())
      {
        // Straight segment
        pos = Vector3.Lerp(edgeIn, edgeOut, u);
        tangent = vIn;
      }
      else
      {
        // Circular quarter-arc of radius R = 0.5 around the inside corner
        Vector3 corner = center - vIn * 0.5f + vOut * 0.5f;
        Vector3 r0 = edgeIn - corner;  // = -0.5 * vOut
        Vector3 r1 = edgeOut - corner; // = +0.5 * vIn

        float angle = u * (Mathf.PI * 0.5f);
        float cosA = Mathf.Cos(angle);
        float sinA = Mathf.Sin(angle);

        pos = corner + r0 * cosA + r1 * sinA;
        tangent = -r0 * sinA + r1 * cosA;

        // Bank inward toward turn center: Cross(vIn, vOut).y < 0 turns left (+roll), > 0 turns right (-roll)
        float crossY = Vector3.Cross(vIn, vOut).y;
        float leanSign = crossY < 0f ? 1f : -1f;
        rollDeg = leanSign * curveBankAngle * Mathf.Sin(u * Mathf.PI) * motionWeight;
      }

      pos.y = y;

      // Convert world XZ tangent to Y yaw for prefabs whose default bow aligns along +X
      float rotY = Mathf.Atan2(-tangent.z, tangent.x) * Mathf.Rad2Deg;

      // Subtle bow lift while gliding over waves (+ extra surge pitch on Swift Current boost)
      float pitchDeg = (movePitchAngle + Mathf.Sin(wavePhase) * 0.9f) * motionWeight + extraPitchDeg;

      rot = Quaternion.Euler(0f, rotY, 0f) * Quaternion.Euler(rollDeg, 0f, pitchDeg);
    }
  }
}