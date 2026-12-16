using System;
using System.Collections;
using System.Collections.Generic;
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
  /// corner banking, 2x fast-forward support, dynamic tide transitions, Anchor countdown badges,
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
    [SerializeField] private Sprite sprAlertShoal;
    [SerializeField] private Sprite sprAlertBridge;

    public bool IsRunning { get; private set; }
    public bool IsFastForward { get; private set; }
    public bool IsDeparting { get; private set; }
    public LevelCoinRewardResult LastWinCoinReward { get; private set; }
    public int BalanceBeforeLastWin { get; private set; }

    public event Action<bool> OnRunStateChanged;
    public event Action<bool> OnFastForwardChanged;
    public event Action<RunResult> OnRunFinished;
    public event Action OnLevelLoaded;
    public event Action<int, bool> OnTideChanged;
    public event Action<int, float, bool> OnTideTimelineUpdated;
    public event Action OnChapterCompleted;

    private static readonly WaitForSeconds WaitQuarterSecond = new WaitForSeconds(0.25f);

    private readonly List<Transform> _convoyBuffer = new List<Transform>(4);
    private readonly List<Vector3> _convoyStartPosBuffer = new List<Vector3>(4);
    private Coroutine _playRoutine;
    private bool _usedHintInCurrentLevel;

    private void OnDisable()
    {
      StopAllCoroutines();
      _playRoutine = null;
      IsRunning = false;
      IsFastForward = false;
      IsDeparting = false;
      AudioManager.StopTideSfx();
    }

    private void Update()
    {
      if (CloudTransition.IsTransitioning || RadioWheelUI.IsModalOpen) return;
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
      bool startHigh = Simulation.IsHighTide(0, board.CurrentLevel.TidePeriod, board.CurrentLevel.TideHigh);
      board.SetTideVisual(startHigh, instant: true);

      OnTideChanged?.Invoke(0, startHigh);
      OnTideTimelineUpdated?.Invoke(0, 0f, true);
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
      AudioManager.StopTideSfx();
      GameplayVFX.CancelBoatAnimations();
      board.ResetBoatsToStart();
      board.SetBoatsIdleBobbing(true);
      pathDrawer.InputEnabled = true;

      if (board.CurrentLevel != null)
      {
        bool startHigh = Simulation.IsHighTide(0, board.CurrentLevel.TidePeriod, board.CurrentLevel.TideHigh);
        board.SetTideVisual(startHigh, instant: true);
        OnTideChanged?.Invoke(0, startHigh);
        OnTideTimelineUpdated?.Invoke(0, 0f, true);
      }

      OnRunStateChanged?.Invoke(false);
      OnFastForwardChanged?.Invoke(false);
    }

    public void LoadLevel(string nextLevelId)
    {
      AudioManager.StopTideSfx();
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

        ApplyTickStartTide(result.Frames[0], result.Frames[1]);
        InterpolateBoats(result.Frames, 0, 0f);
        OnTideTimelineUpdated?.Invoke(result.Frames[1].Tick, 0f, false);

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

          // Fire Docking / Anchor / Tide arrival events at each whole tick crossed
          int reachedTick = Mathf.FloorToInt(globalTau);
          while (completedTicks < reachedTick)
          {
            int fromIdx = completedTicks;
            int toIdx = completedTicks + 1;
            completedTicks = toIdx;

            TriggerTickArrivalEvents(result.Frames[fromIdx], result.Frames[toIdx]);

            if (toIdx < totalTicks)
            {
              ApplyTickStartTide(result.Frames[toIdx], result.Frames[toIdx + 1]);
            }
          }

          OnTideTimelineUpdated?.Invoke(result.Frames[tickIdx + 1].Tick, progress, false);

          yield return null;
        }
      }

      // 2. Handle Won / Failed outcome
      AudioManager.StopTideSfx();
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
        BalanceBeforeLastWin = EconomyServiceBridge.Economy != null ? EconomyServiceBridge.Economy.Coins : 0;
        LastWinCoinReward = GameSession.MarkCurrentLevelCompleted(_usedHintInCurrentLevel);
        OnRunFinished?.Invoke(result);

        yield return PlayVictoryDepartureRoutine();

        _playRoutine = null;

        if (GameSession.TryAdvanceToNextLevel(out string nextId))
        {
          CloudTransition.TransitionAction(() => LoadLevel(nextId));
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

    private void ApplyTickStartTide(Frame fromFrame, Frame toFrame)
    {
      if (board != null && board.HasTideObstacles && toFrame.HighTide != fromFrame.HighTide)
      {
        AudioManager.PlayTideShift(toFrame.HighTide, IsFastForward);
        board.SetTideVisual(toFrame.HighTide);
      }
      OnTideChanged?.Invoke(toFrame.Tick, toFrame.HighTide);
    }

    private void TriggerTickArrivalEvents(Frame fromFrame, Frame toFrame)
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

          // Emit golden water ripple right when Anchor triggers (Wait increases > 0)
          if (toFrame.Boats[b].Wait > fromFrame.Boats[b].Wait)
          {
            Vector3 pos = new Vector3(tr.position.x, -0.042f, tr.position.z);
            AudioManager.PlayDropAnchor();
            GameplayVFX.SpawnWaterRipple(pos, maxScale: 1.25f, duration: 0.45f, alpha: 0.80f, tint: new Color(0.95f, 0.78f, 0.28f, 0.85f));
          }
        }
      }
    }

    private Sprite GetFailAlertSprite(FailReason reason)
    {
      switch (reason)
      {
        case FailReason.RanAground: return sprAlertShoal != null ? sprAlertShoal : sprAlertCollision;
        case FailReason.HitBridge: return sprAlertBridge != null ? sprAlertBridge : sprAlertCollision;
        default: return sprAlertCollision;
      }
    }

    private void SpawnMovingBoatWakes(Frame fromFrame, Frame toFrame)
    {
      if (fromFrame.Boats == null || toFrame.Boats == null) return;
      for (int b = 0; b < fromFrame.Boats.Length; b++)
      {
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
      float tau = tickIndex + t;

      for (int b = 0; b < fromFrame.Boats.Length; b++)
      {
        BoatFrame bfA = fromFrame.Boats[b];
        BoatFrame bfB = toFrame.Boats[b];

        if (!board.BoatTransforms.TryGetValue(bfA.N, out Transform tr) || tr == null) continue;

        float wavePhase = tau * Mathf.PI * 2f + b * 1.7f;
        float bobY = BoardBuilder3D.BoatWaterY + Mathf.Sin(wavePhase) * waveBobAmplitude;

        Cell activeCell;
        Dir enterDir;
        Dir exitDir;
        float u;
        float motionWeight;

        if (bfA.Pos == bfB.Pos)
        {
          // Case 1: Boat stationary (waiting on Anchor or already docked)
          activeCell = bfA.Pos;
          enterDir = GetEnterMoveDir(frames, tickIndex, b);
          exitDir = GetExitMoveDir(frames, tickIndex, b);
          u = 0.5f;
          motionWeight = 0f;
        }
        else if (t < 0.5f)
        {
          // Case 2a/2b: First half of tick -> move from current tile center/mid-arc to shared exit edge
          float s = t * 2f;
          activeCell = bfA.Pos;
          enterDir = GetEnterMoveDir(frames, tickIndex, b);
          exitDir = DeltaToDir(bfB.Pos - bfA.Pos, bfA.Heading);
          u = 0.5f + 0.5f * s;

          bool wasMovingBefore = tickIndex > 0 && frames[tickIndex - 1].Boats[b].Pos != bfA.Pos;
          motionWeight = wasMovingBefore ? 1f : s;
        }
        else
        {
          // Case 2c/2d: Second half of tick -> advance from shared entry edge to destination tile center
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
          out Vector3 worldPos,
          out Quaternion worldRot);

        tr.position = worldPos;
        tr.rotation = worldRot;
      }
    }

    /// <summary>Finds the movement direction the boat used to enter its tile at tickIndex.</summary>
    private static Dir GetEnterMoveDir(List<Frame> frames, int tickIndex, int boatIdx)
    {
      for (int k = tickIndex; k >= 1; k--)
      {
        Cell prev = frames[k - 1].Boats[boatIdx].Pos;
        Cell curr = frames[k].Boats[boatIdx].Pos;
        if (prev != curr)
        {
          return DeltaToDir(curr - prev, frames[k - 1].Boats[boatIdx].Heading);
        }
      }
      return frames[0].Boats[boatIdx].Heading;
    }

    /// <summary>Finds the movement direction the boat will use to exit its tile at tickIndex.</summary>
    private static Dir GetExitMoveDir(List<Frame> frames, int tickIndex, int boatIdx)
    {
      if (tickIndex < frames.Count - 1)
      {
        Cell curr = frames[tickIndex].Boats[boatIdx].Pos;
        Cell next = frames[tickIndex + 1].Boats[boatIdx].Pos;
        if (next != curr)
        {
          return DeltaToDir(next - curr, frames[tickIndex].Boats[boatIdx].Heading);
        }
      }
      return frames[tickIndex].Boats[boatIdx].Heading;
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

      // Subtle bow lift while gliding over waves (returns to 0 deg when stopped or docked)
      float pitchDeg = (movePitchAngle + Mathf.Sin(wavePhase) * 0.9f) * motionWeight;

      rot = Quaternion.Euler(0f, rotY, 0f) * Quaternion.Euler(rollDeg, 0f, pitchDeg);
    }
  }
}