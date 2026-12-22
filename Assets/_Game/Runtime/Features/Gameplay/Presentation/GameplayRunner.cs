using System;
using System.Collections;
using System.Collections.Generic;
using GheGame.Contracts.Assets;
using GheGame.Contracts.Audio;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Gameplay;
using GheGame.Contracts.Navigation;
using GheGame.Contracts.Tutorial;
using GheGame.Core;
using GheGame.Game.Board;
using GheGame.Game.Economy;
using UnityEngine;

namespace GheGame.Game.Gameplay
{
  /// <summary>
  /// Plays back the GheGame.Core.Simulation frames with continuous half-tile + circular arc (R=0.5) interpolation,
  /// corner banking, 2x fast-forward support, Swift Current boost playback, Water Hyacinth clearing, Anchor countdown badges,
  /// and the Mother Boat leading all docked boats North out of port upon Victory.
  /// </summary>
  public partial class GameplayRunner : MonoBehaviour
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
    private IBoardAssetProvider _boardAssets;
    private IAudioService _audio;
    private IInputLockService _inputLock;

    public void InitializeServices(
      IEconomyService economy,
      ILevelProgressionService progression,
      ISceneNavigator sceneNavigator,
      IModalStateRegistry modalStates,
      IBoardAssetProvider boardAssets,
      IAudioService audio,
      IInputLockService inputLock)
    {
      _economyService = economy;
      _progressionService = progression;
      _sceneNavigator = sceneNavigator;
      _modalStates = modalStates;
      _boardAssets = boardAssets;
      _audio = audio;
      _inputLock = inputLock;
    }

    private void Awake()
    {
      if (sprAlertCurrent == null && _boardAssets != null)
      {
        _cachedAlertCurrent = _boardAssets.LoadAlertCurrentSprite();
      }
      if (sprAlertGate == null && _boardAssets != null)
      {
        _cachedAlertGate = _boardAssets.LoadAlertGateSprite();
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
      bool isTransitioning = _sceneNavigator != null && _sceneNavigator.IsTransitioning;
      bool isModalOpen = _modalStates != null && _modalStates.IsAnyModalOpen;
      if (isTransitioning || isModalOpen) return;
      if (Input.GetKeyDown(KeyCode.Space))
      {
        if (!IsShortcutBlocked(KeyCode.Space)) TogglePlayStop();
      }
      else if (Input.GetKeyDown(KeyCode.F) && IsRunning)
      {
        if (!IsShortcutBlocked(KeyCode.F)) ToggleFastForward();
      }
      else if (Input.GetKeyDown(KeyCode.Z) && !IsRunning)
      {
        if (!IsShortcutBlocked(KeyCode.Z)) UndoLastStroke();
      }
      else if (Input.GetKeyDown(KeyCode.Y) && !IsRunning)
      {
        if (!IsShortcutBlocked(KeyCode.Y)) RedoLastStroke();
      }
      else if (Input.GetKeyDown(KeyCode.R) && !IsRunning)
      {
        if (!IsShortcutBlocked(KeyCode.R)) ResetBoard();
      }
    }

    private bool IsShortcutBlocked(KeyCode key)
    {
      return _inputLock != null && _inputLock.BlocksKeyName(key.ToString());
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

        _audio?.PlayVictory();
        HapticFeedback.MediumTap();
        BalanceBeforeLastWin = _economyService != null ? _economyService.Coins : 0;
        LastWinCoinReward = _progressionService != null
          ? _progressionService.MarkCurrentLevelCompleted(_usedHintInCurrentLevel)
          : default;
        OnRunFinished?.Invoke(result);

        yield return PlayVictoryDepartureRoutine();

        _playRoutine = null;

        bool isLastChapter = _progressionService != null && _progressionService.IsLastLevelOfCurrentChapter;

        if (isLastChapter)
        {
          OnChapterCompleted?.Invoke();
        }
        else if (_progressionService != null && _progressionService.AdvanceToNextLevel())
        {
          string nextId = _progressionService.CurrentLevelId;
          _sceneNavigator?.TransitionAction(() => LoadLevel(nextId));
        }
        else
        {
          OnChapterCompleted?.Invoke();
        }
      }
      else
      {
        board.BoatTransforms.TryGetValue(result.FailBoatN, out Transform failBoat);
        _audio?.PlayFail();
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
            _audio?.PlayDock();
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
            _audio?.PlayAnchorDrop();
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
        if (anyUntriggeredBell) _audio?.PlayBell(IsFastForward);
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
          _audio?.PlayGate(lastOpened, IsFastForward);
        }
      }
    }

    private void TriggerHyacinthClearFX(Cell cell, Vector3 boatWorldPos)
    {
      board.ClearHyacinthVisual(cell);
      _audio?.PlayHyacinth(IsFastForward);
      Vector3 pos = new Vector3(boatWorldPos.x, -0.042f, boatWorldPos.z);
      GameplayVFX.SpawnWaterRipple(pos, maxScale: 1.25f, duration: 0.45f, alpha: 0.80f, tint: new Color(0.45f, 0.85f, 0.48f, 0.88f));
    }

    private Sprite GetFailAlertSprite(FailReason reason)
    {
      switch (reason)
      {
        case FailReason.AgainstCurrent:
          if (sprAlertCurrent != null) return sprAlertCurrent;
          if (_cachedAlertCurrent == null) _cachedAlertCurrent = _boardAssets?.LoadAlertCurrentSprite();
          return _cachedAlertCurrent != null ? _cachedAlertCurrent : sprAlertCollision;
        case FailReason.HitClosedGate:
          if (sprAlertGate != null) return sprAlertGate;
          if (_cachedAlertGate == null) _cachedAlertGate = _boardAssets?.LoadAlertGateSprite();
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

  }
}