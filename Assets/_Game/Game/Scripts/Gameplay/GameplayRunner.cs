using System;
using System.Collections;
using System.Collections.Generic;
using GheGame.Core;
using GheGame.Game.Audio;
using GheGame.Game.Board;
using GheGame.Game.UI;
using UnityEngine;

namespace GheGame.Game.Gameplay
{
  /// <summary>
  /// Chạy lõi mô phỏng GheGame.Core.Simulation với quỹ đạo nửa ô + cung tròn R=0.5 mượt mà,
  /// nghiêng mạn ôm cua, hỗ trợ Tua nhanh 2x, cập nhật thủy triều, huy hiệu chờ Mỏ Neo
  /// và diễn hoạt Ghe Sỉ kéo đoàn rời bến khi Thắng.
  /// </summary>
  public class GameplayRunner : MonoBehaviour
  {
    [SerializeField] private BoardBuilder3D board;
    [SerializeField] private PathDrawerInput pathDrawer;
    [SerializeField] private float baseTickDuration = 0.42f;

    [Header("Cảm giác lướt nước & Ôm cua (M1)")]
    [SerializeField] private float curveBankAngle = 8.5f;
    [SerializeField] private float movePitchAngle = 2.0f;
    [SerializeField] private float waveBobAmplitude = 0.009f;

    [Header("Icon cảnh báo 3D khi thua (M3 - kéo từ Art/Sprites/UI/Sliced)")]
    [SerializeField] private Sprite sprAlertCollision;
    [SerializeField] private Sprite sprAlertShoal;
    [SerializeField] private Sprite sprAlertBridge;

    public bool IsRunning { get; private set; }
    public bool IsFastForward { get; private set; }

    public event Action<bool> OnRunStateChanged;
    public event Action<bool> OnFastForwardChanged;
    public event Action<RunResult> OnRunFinished;
    public event Action OnLevelLoaded;
    public event Action<int, bool> OnTideChanged;
    public event Action OnChapterCompleted;

    private static readonly WaitForSeconds WaitQuarterSecond = new WaitForSeconds(0.25f);

    private Coroutine _playRoutine;

    private void Update()
    {
      if (CloudTransition.IsTransitioning || GameGuideController.IsOpen || RadioWheelUI.IsModalOpen) return;
      if (Input.GetKeyDown(KeyCode.Space))
      {
        TogglePlayStop();
      }
      else if (Input.GetKeyDown(KeyCode.F) && IsRunning)
      {
        ToggleFastForward();
      }
      else if (Input.GetKeyDown(KeyCode.Z) && !IsRunning)
      {
        UndoLastStroke();
      }
      else if (Input.GetKeyDown(KeyCode.Y) && !IsRunning)
      {
        RedoLastStroke();
      }
      else if (Input.GetKeyDown(KeyCode.R) && !IsRunning)
      {
        ResetBoard();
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
      pathDrawer.ClearAllPieces();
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

      pathDrawer.ResetForNewLevel();
      board.BuildLevel(nextLevelId);
      pathDrawer.InputEnabled = true;

      OnRunStateChanged?.Invoke(false);
      OnFastForwardChanged?.Invoke(false);
      OnLevelLoaded?.Invoke();
    }

    private IEnumerator PlayFramesRoutine(RunResult result)
    {
      float wakeTimer = 0f;
      int totalTicks = Mathf.Max(0, result.Frames.Count - 1);

      // 1. Phát liên tục theo trục thời gian globalTau (loại bỏ khựng giữa các tick)
      if (totalTicks > 0)
      {
        float tickDur = Mathf.Max(0.05f, baseTickDuration);
        float globalTau = 0f;
        int completedTicks = 0;

        ApplyTickStartTide(result.Frames[0], result.Frames[1]);
        InterpolateBoats(result.Frames, 0, 0f);

        while (globalTau < totalTicks)
        {
          float speedMult = IsFastForward ? 2f : 1f;
          // Chặn đỉnh Time.deltaTime khi mới bấm nút để ghe không bị giật bước đầu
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

          // Kích hoạt sự kiện Ghép bến / Neo / Con nước mỗi khi bước qua mốc tick nguyên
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

          yield return null;
        }
      }

      // 2. Xử lý kết quả Thắng / Thua
      AudioManager.StopTideSfx();
      if (result.Outcome == Outcome.Won)
      {
        AudioManager.PlayVictory();
        HapticFeedback.MediumTap();
        GameSession.MarkCurrentLevelCompleted();
        OnRunFinished?.Invoke(result);

        yield return PlayVictoryDepartureRoutine();
        yield return WaitQuarterSecond;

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

          BoatNumberBadge badge = tr.GetComponentInChildren<BoatNumberBadge>();
          if (badge != null) badge.SetWaitCount(toFrame.Boats[b].Wait);

          // Khoảnh khắc vừa thả neo (Wait nhảy lên > 0) -> thả vòng sóng vàng đồng!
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
      yield return WaitQuarterSecond;

      var convoy = new List<Transform>();
      var startPos = new List<Vector3>();

      if (board.MotherTransform != null)
      {
        convoy.Add(board.MotherTransform);
        startPos.Add(board.MotherTransform.position);
      }
      foreach (var kv in board.BoatTransforms)
      {
        if (kv.Value != null)
        {
          convoy.Add(kv.Value);
          startPos.Add(kv.Value.position);
        }
      }

      float elapsed = 0f;
      float departWakeTimer = 0f;
      float departDuration = 1.4f;
      float departDistance = 10f;

      while (elapsed < departDuration)
      {
        float speedMult = IsFastForward ? 1.8f : 1f;
        float dt = Time.deltaTime * speedMult;
        elapsed += dt;
        float t = Mathf.Clamp01(elapsed / departDuration);
        float easeIn = t * t;

        for (int i = 0; i < convoy.Count; i++)
        {
          Vector3 p = startPos[i] + Vector3.right * (departDistance * easeIn);
          p.y = BoardBuilder3D.BoatWaterY + Mathf.Sin(elapsed * 9f) * 0.008f;
          convoy[i].position = p;
        }

        departWakeTimer += dt;
        if (departWakeTimer >= 0.13f && t > 0.08f)
        {
          departWakeTimer = 0f;
          for (int i = 0; i < convoy.Count; i++)
          {
            Vector3 stern = convoy[i].position - Vector3.right * 0.42f;
            stern.y = -0.042f;
            GameplayVFX.SpawnWaterRipple(stern, maxScale: 0.72f, duration: 0.38f, alpha: 0.55f);
          }
        }
        yield return null;
      }
    }

    /// <summary>
    /// Nội suy mượt vị trí, hướng tiếp tuyến và độ nghiêng ôm cua của từng chiếc ghe
    /// theo mô hình nửa ô (mép vào -> cung tròn R=0.5 -> mép ra).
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
          // Trường hợp 1: Ghe đang đứng yên (chờ Mỏ Neo hoặc đã Ghép bến)
          activeCell = bfA.Pos;
          enterDir = GetEnterMoveDir(frames, tickIndex, b);
          exitDir = GetExitMoveDir(frames, tickIndex, b);
          u = 0.5f;
          motionWeight = 0f;
        }
        else if (t < 0.5f)
        {
          // Trường hợp 2a/2b: Nửa đầu tick -> rời từ tâm/giữa cung ô hiện tại ra mép cạnh chung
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
          // Trường hợp 2c/2d: Nửa sau tick -> tiến từ mép cạnh chung vào giữa ô đích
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

    /// <summary>Tìm hướng di chuyển mà ghe đã dùng để tiến vào ô tại tickIndex.</summary>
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

    /// <summary>Tìm hướng di chuyển mà ghe sẽ dùng để rời khỏi ô tại tickIndex.</summary>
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
    /// Tính vị trí và góc xoay trên 1 ô theo tham số u ∈ [0, 1] (0 = mép vào, 0.5 = giữa ô/cung, 1 = mép ra).
    /// Ô thẳng đi đường thẳng; ô cua 90° đi đúng cung phần tư đường tròn R = 0.5 khớp sprite luồng cong.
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
        // Đoạn thẳng
        pos = Vector3.Lerp(edgeIn, edgeOut, u);
        tangent = vIn;
      }
      else
      {
        // Cung phần tư đường tròn R = 0.5 quanh góc trong của khúc cua
        Vector3 corner = center - vIn * 0.5f + vOut * 0.5f;
        Vector3 r0 = edgeIn - corner;  // = -0.5 * vOut
        Vector3 r1 = edgeOut - corner; // = +0.5 * vIn

        float angle = u * (Mathf.PI * 0.5f);
        float cosA = Mathf.Cos(angle);
        float sinA = Mathf.Sin(angle);

        pos = corner + r0 * cosA + r1 * sinA;
        tangent = -r0 * sinA + r1 * cosA;

        // Nghiêng mạn vào tâm cua: Cross(vIn, vOut).y < 0 là rẽ Trái (+roll), > 0 là rẽ Phải (-roll)
        float crossY = Vector3.Cross(vIn, vOut).y;
        float leanSign = crossY < 0f ? 1f : -1f;
        rollDeg = leanSign * curveBankAngle * Mathf.Sin(u * Mathf.PI) * motionWeight;
      }

      pos.y = y;

      // Quy đổi tiếp tuyến (x, z) sang góc xoay Y cho prefab có mũi dọc +X
      float rotY = Mathf.Atan2(-tangent.z, tangent.x) * Mathf.Rad2Deg;

      // Nhấc mũi ghe rất nhẹ khi đang lướt sóng (về 0° khi đứng yên / cập bến)
      float pitchDeg = (movePitchAngle + Mathf.Sin(wavePhase) * 0.9f) * motionWeight;

      rot = Quaternion.Euler(0f, rotY, 0f) * Quaternion.Euler(rollDeg, 0f, pitchDeg);
    }
  }
}