using System;
using System.Collections.Generic;
using System.IO;
#if UNITY_5_3_OR_NEWER
using UnityEngine;
#else
using System.Text.Json;
#endif

namespace GheGame.Game.Tutorial
{
  [Serializable]
  public class TutorialStepMetrics
  {
    public string stepId;
    public int enters;
    public int completions;
    public int exits;
    public int nextPresses;
    public int replayPresses;
    public int hints20s;
    public int hints40s;
    public int bulbUses;
    public int lockedTaps;
    public float totalDurationSec;
    public float maxDurationSec;

    public float AverageDurationSec => completions > 0
      ? totalDurationSec / completions
      : totalDurationSec;
  }

  [Serializable]
  public class TutorialTelemetryEvent
  {
    public string eventType;
    public string chainId;
    public string stepId;
    public string levelId;
    public float durationSec;
    public string detail;
    public string timestampUtc;
  }

  [Serializable]
  public class TutorialTelemetryData
  {
    public int totalChainsStarted;
    public int totalChainsCompleted;
    public int totalChainsSkipped;
    public int totalNextPresses;
    public int totalReplayDemoPresses;
    public int totalHints20s;
    public int totalHints40s;
    public int totalHintBulbUses;
    public int totalLockedTaps;
    public List<TutorialStepMetrics> steps = new List<TutorialStepMetrics>();
    public List<TutorialTelemetryEvent> recentEvents = new List<TutorialTelemetryEvent>();
  }

  /// <summary>
  /// Tracks B11 tutorial analytics: step_enter, step_complete, next_pressed, replay_demo_pressed,
  /// hint_replay_20s, hint_bulb_40s, hint_bulb_used, skip, locked_tap, and app_exit_mid_step.
  /// </summary>
  public sealed class TutorialAnalyticsLogger
  {
    private const int MaxStoredEvents = 300;

    private readonly string _telemetryFilePath;
    private readonly Action<string> _logSink;
    private TutorialTelemetryData _data = new TutorialTelemetryData();

    public TutorialTelemetryData Data => _data;

    public TutorialAnalyticsLogger(string telemetryFilePath = null, Action<string> logSink = null)
    {
      _telemetryFilePath = telemetryFilePath;
      _logSink = logSink;
      LoadFromDisk();
    }

#if UNITY_5_3_OR_NEWER
    public static TutorialAnalyticsLogger CreateDefault()
    {
      string path = Path.Combine(Application.persistentDataPath, "tutorial_telemetry.json");
      return new TutorialAnalyticsLogger(path, msg => GameLog.Info(msg));
    }
#endif

    public float GetSkipRate()
    {
      return _data.totalChainsStarted > 0
        ? _data.totalChainsSkipped / (float)_data.totalChainsStarted
        : 0f;
    }

    public TutorialStepMetrics GetSlowestStep()
    {
      TutorialStepMetrics slowest = null;
      float bestAvg = -1f;
      for (int i = 0; i < _data.steps.Count; i++)
      {
        TutorialStepMetrics m = _data.steps[i];
        float avg = m.AverageDurationSec;
        if (avg > bestAvg && (m.completions > 0 || m.totalDurationSec > 0f))
        {
          bestAvg = avg;
          slowest = m;
        }
      }
      return slowest;
    }

    public TutorialStepMetrics GetMostExitedStep()
    {
      TutorialStepMetrics top = null;
      int maxExits = 0;
      for (int i = 0; i < _data.steps.Count; i++)
      {
        TutorialStepMetrics m = _data.steps[i];
        if (m.exits > maxExits)
        {
          maxExits = m.exits;
          top = m;
        }
      }
      return top;
    }

    public void RecordChainStarted(string chainId, string levelId, int resumeStepIndex)
    {
      _data.totalChainsStarted++;
      EmitLog($"[TutorialAnalytics] chain_started chain={chainId} level={levelId} resumeStep={resumeStepIndex}");
    }

    public void RecordChainCompleted(string chainId, string levelId)
    {
      _data.totalChainsCompleted++;
      EmitLog($"[TutorialAnalytics] chain_completed chain={chainId} level={levelId} skipRate={GetSkipRate():P1}");
      FlushToDisk();
    }

    public void RecordStepEnter(string chainId, string stepId, string levelId)
    {
      GetOrCreateStepMetrics(stepId).enters++;
      AppendEvent("step_enter", chainId, stepId, levelId, 0f, null);
      EmitLog($"[TutorialAnalytics] step_enter chain={chainId} step={stepId} level={levelId}");
    }

    public void RecordStepComplete(string chainId, string stepId, string levelId, float durationSec)
    {
      float dur = durationSec < 0f ? 0f : durationSec;
      TutorialStepMetrics m = GetOrCreateStepMetrics(stepId);
      m.completions++;
      m.totalDurationSec += dur;
      if (dur > m.maxDurationSec) m.maxDurationSec = dur;

      AppendEvent("step_complete", chainId, stepId, levelId, dur, null);
      EmitLog($"[TutorialAnalytics] step_complete chain={chainId} step={stepId} duration={dur:F2}s");
      FlushToDisk();
    }

    public void RecordNextPressed(string chainId, string stepId, string levelId, float elapsedSec)
    {
      _data.totalNextPresses++;
      GetOrCreateStepMetrics(stepId).nextPresses++;
      AppendEvent("next_pressed", chainId, stepId, levelId, elapsedSec < 0f ? 0f : elapsedSec, null);
    }

    public void RecordReplayDemoPressed(string chainId, string stepId, string levelId)
    {
      _data.totalReplayDemoPresses++;
      GetOrCreateStepMetrics(stepId).replayPresses++;
      AppendEvent("replay_demo_pressed", chainId, stepId, levelId, 0f, null);
    }

    public void RecordHintReplay20s(string chainId, string stepId, string levelId, float elapsedSec)
    {
      _data.totalHints20s++;
      GetOrCreateStepMetrics(stepId).hints20s++;
      AppendEvent("hint_replay_20s", chainId, stepId, levelId, elapsedSec, null);
      EmitLog($"[TutorialAnalytics] hint_replay_20s chain={chainId} step={stepId}");
    }

    public void RecordHintBulb40s(string chainId, string stepId, string levelId, float elapsedSec)
    {
      _data.totalHints40s++;
      GetOrCreateStepMetrics(stepId).hints40s++;
      AppendEvent("hint_bulb_40s", chainId, stepId, levelId, elapsedSec, null);
      EmitLog($"[TutorialAnalytics] hint_bulb_40s chain={chainId} step={stepId}");
    }

    public void RecordHintBulbUsed(string chainId, string stepId, string levelId)
    {
      _data.totalHintBulbUses++;
      GetOrCreateStepMetrics(stepId).bulbUses++;
      AppendEvent("hint_bulb_used", chainId, stepId, levelId, 0f, null);
      FlushToDisk();
    }

    public void RecordSkip(string chainId, string stepId, string levelId, float elapsedSec)
    {
      float dur = elapsedSec < 0f ? 0f : elapsedSec;
      _data.totalChainsSkipped++;
      TutorialStepMetrics m = GetOrCreateStepMetrics(stepId);
      m.exits++;
      m.totalDurationSec += dur;
      if (dur > m.maxDurationSec) m.maxDurationSec = dur;

      AppendEvent("skip", chainId, stepId, levelId, dur, "skip_confirmed");
      EmitLog($"[TutorialAnalytics] skip chain={chainId} step={stepId} duration={dur:F2}s skipRate={GetSkipRate():P1}");
      FlushToDisk();
    }

    public void RecordLockedTap(string chainId, string stepId, string levelId, string targetName)
    {
      _data.totalLockedTaps++;
      GetOrCreateStepMetrics(stepId).lockedTaps++;
      AppendEvent("locked_tap", chainId, stepId, levelId, 0f, targetName ?? "unknown");
    }

    public void RecordAppExitMidStep(string chainId, string stepId, string levelId, float elapsedSec, string reason)
    {
      float dur = elapsedSec < 0f ? 0f : elapsedSec;
      TutorialStepMetrics m = GetOrCreateStepMetrics(stepId);
      m.exits++;
      m.totalDurationSec += dur;
      if (dur > m.maxDurationSec) m.maxDurationSec = dur;

      AppendEvent("app_exit_mid_step", chainId, stepId, levelId, dur, reason);
      EmitLog($"[TutorialAnalytics] app_exit_mid_step chain={chainId} step={stepId} reason={reason}");
      FlushToDisk();
    }

    public void FlushToDisk()
    {
      if (string.IsNullOrEmpty(_telemetryFilePath)) return;
      try
      {
        string dir = Path.GetDirectoryName(_telemetryFilePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
#if UNITY_5_3_OR_NEWER
        string json = JsonUtility.ToJson(_data, true);
#else
        var opts = new JsonSerializerOptions { IncludeFields = true, WriteIndented = true };
        string json = JsonSerializer.Serialize(_data, opts);
#endif
        File.WriteAllText(_telemetryFilePath, json);
      }
      catch
      {
        // Non-fatal on restricted mobile storage
      }
    }

    private void LoadFromDisk()
    {
      if (string.IsNullOrEmpty(_telemetryFilePath) || !File.Exists(_telemetryFilePath)) return;
      try
      {
        string json = File.ReadAllText(_telemetryFilePath);
        if (string.IsNullOrWhiteSpace(json)) return;
#if UNITY_5_3_OR_NEWER
        TutorialTelemetryData loaded = JsonUtility.FromJson<TutorialTelemetryData>(json);
#else
        var opts = new JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = true };
        TutorialTelemetryData loaded = JsonSerializer.Deserialize<TutorialTelemetryData>(json, opts);
#endif
        if (loaded != null)
        {
          _data = loaded;
          if (_data.steps == null) _data.steps = new List<TutorialStepMetrics>();
          if (_data.recentEvents == null) _data.recentEvents = new List<TutorialTelemetryEvent>();
        }
      }
      catch
      {
        _data = new TutorialTelemetryData();
      }
    }

    private TutorialStepMetrics GetOrCreateStepMetrics(string stepId)
    {
      string key = stepId ?? string.Empty;
      for (int i = 0; i < _data.steps.Count; i++)
      {
        if (string.Equals(_data.steps[i].stepId, key, StringComparison.Ordinal))
        {
          return _data.steps[i];
        }
      }

      var created = new TutorialStepMetrics { stepId = key };
      _data.steps.Add(created);
      return created;
    }

    private void AppendEvent(string eventType, string chainId, string stepId, string levelId, float durationSec, string detail)
    {
      if (_data.recentEvents.Count >= MaxStoredEvents)
      {
        _data.recentEvents.RemoveAt(0);
      }

      _data.recentEvents.Add(new TutorialTelemetryEvent
      {
        eventType = eventType,
        chainId = chainId ?? string.Empty,
        stepId = stepId ?? string.Empty,
        levelId = levelId ?? string.Empty,
        durationSec = durationSec,
        detail = detail ?? string.Empty,
        timestampUtc = DateTime.UtcNow.ToString("O")
      });
    }

    private void EmitLog(string msg)
    {
      _logSink?.Invoke(msg);
    }
  }
}
