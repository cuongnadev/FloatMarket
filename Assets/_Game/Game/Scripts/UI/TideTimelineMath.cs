using System;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Immutable snapshot describing the continuous phase and per-segment state
  /// of the segmented Tide Progress Bar at any moment of simulation or edit mode.
  /// </summary>
  public readonly struct TideTimelineState
  {
    public readonly int Period;
    public readonly int HighTicks;
    public readonly int ActiveSegmentIndex;
    public readonly float ActiveSegmentFill;
    public readonly float CyclePosition;
    public readonly float NormalizedPosition;
    public readonly bool IsHighTide;
    public readonly bool IsIdle;

    public TideTimelineState(
      int period,
      int highTicks,
      int activeSegmentIndex,
      float activeSegmentFill,
      float cyclePosition,
      float normalizedPosition,
      bool isHighTide,
      bool isIdle)
    {
      Period = period;
      HighTicks = highTicks;
      ActiveSegmentIndex = activeSegmentIndex;
      ActiveSegmentFill = activeSegmentFill;
      CyclePosition = cyclePosition;
      NormalizedPosition = normalizedPosition;
      IsHighTide = isHighTide;
      IsIdle = isIdle;
    }
  }

  /// <summary>
  /// Pure deterministic timeline math for the segmented Tide Progress Bar.
  /// Aligned with Simulation.IsHighTide(tick, period, high):
  /// tick % period &lt; high represents High Tide, otherwise Low Tide.
  /// </summary>
  public static class TideTimelineMath
  {
    public static TideTimelineState Evaluate(int period, int high, int activeTick, float subTickProgress, bool isIdle)
    {
      int safePeriod = period > 0 ? period : 1;
      int safeHigh = high < 0 ? 0 : (high > safePeriod ? safePeriod : high);
      float frac = subTickProgress < 0f ? 0f : (subTickProgress > 1f ? 1f : subTickProgress);

      if (isIdle)
      {
        bool idleHigh = safeHigh > 0;
        float idleCyclePos = 1f;
        float idleNorm = Clamp01(idleCyclePos / safePeriod);
        return new TideTimelineState(
          safePeriod,
          safeHigh,
          activeSegmentIndex: 0,
          activeSegmentFill: 1f,
          cyclePosition: idleCyclePos,
          normalizedPosition: idleNorm,
          isHighTide: idleHigh,
          isIdle: true);
      }

      int segIndex = ((activeTick % safePeriod) + safePeriod) % safePeriod;
      float cyclePos = segIndex + frac;
      float normPos = Clamp01(cyclePos / safePeriod);
      bool isHigh = segIndex < safeHigh;

      return new TideTimelineState(
        safePeriod,
        safeHigh,
        segIndex,
        frac,
        cyclePos,
        normPos,
        isHigh,
        isIdle: false);
    }

    public static float GetSegmentFill(in TideTimelineState state, int segmentIndex)
    {
      if (segmentIndex < 0 || segmentIndex >= state.Period)
      {
        return 0f;
      }

      if (state.IsIdle)
      {
        return segmentIndex == 0 ? 1f : 0f;
      }

      if (segmentIndex < state.ActiveSegmentIndex)
      {
        return 1f;
      }

      if (segmentIndex == state.ActiveSegmentIndex)
      {
        return state.ActiveSegmentFill;
      }

      return 0f;
    }

    public static bool IsHighTideSegment(int segmentIndex, int highTicks)
    {
      return segmentIndex >= 0 && segmentIndex < highTicks;
    }

    private static float Clamp01(float value)
    {
      if (value < 0f) return 0f;
      if (value > 1f) return 1f;
      return value;
    }
  }
}
