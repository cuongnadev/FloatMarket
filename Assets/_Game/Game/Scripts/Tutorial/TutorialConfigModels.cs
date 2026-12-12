using System;
using System.Collections.Generic;
using GheGame.Core;
#if UNITY_5_3_OR_NEWER
using UnityEngine;
#else
using System.Text.Json;
#endif

namespace GheGame.Game.Tutorial
{
  public enum TutorialStepKind
  {
    Info = 0,
    Practice = 1,
    Play = 2
  }

  /// <summary>Root container deserialized from Resources/Tutorials/tutorial_config.json (v2 chains schema).</summary>
  [Serializable]
  public class TutorialConfigDto
  {
    public int version = 2;
    public List<TutorialChainDto> chains = new List<TutorialChainDto>();
  }

  /// <summary>Ordered mechanic-triggered tutorial chain containing INFO -> PRACTICE (-> PLAY) steps.</summary>
  [Serializable]
  public class TutorialChainDto
  {
    public string id;
    public TutorialTriggerDto trigger = new TutorialTriggerDto();
    public int priority;
    public List<TutorialStepDto> steps = new List<TutorialStepDto>();

    public bool IsDesignScaffold()
    {
      if (steps == null || steps.Count == 0) return true;
      for (int i = 0; i < steps.Count; i++)
      {
        TutorialStepDto s = steps[i];
        if (s == null) continue;
        if (string.Equals(s.text_key, "TODO_design", StringComparison.OrdinalIgnoreCase)) return true;
        if (s.target != null && string.Equals(s.target.kind, "TODO_design", StringComparison.OrdinalIgnoreCase)) return true;
        if (s.complete != null && string.Equals(s.complete.@event, "TODO_design", StringComparison.OrdinalIgnoreCase)) return true;
      }
      return false;
    }
  }

  /// <summary>Tag-based trigger declaration matched against level mechanics (never hardcoded level numbers).</summary>
  [Serializable]
  public class TutorialTriggerDto
  {
    public string tag = string.Empty;
  }

  /// <summary>Single data-driven tutorial step definition supporting INFO, PRACTICE, and PLAY behaviors.</summary>
  [Serializable]
  public class TutorialStepDto
  {
    public string id;
    public string type = "info";
    public TutorialTargetDto target = new TutorialTargetDto();
    public TutorialDemoDto demo;
    public string text_key;
    public bool next_button;
    public List<string> allowed = new List<string>();
    public TutorialCompleteDto complete;
    public float hint_after_seconds = 20f;

    public TutorialStepKind StepKind
    {
      get
      {
        if (string.Equals(type, "info", StringComparison.OrdinalIgnoreCase)) return TutorialStepKind.Info;
        if (string.Equals(type, "play", StringComparison.OrdinalIgnoreCase)) return TutorialStepKind.Play;
        return TutorialStepKind.Practice;
      }
    }

    /// <summary>True only when demo defines at least 2 path waypoints (guards Unity JsonUtility allocating empty objects for JSON null).</summary>
    public bool HasDemo => demo != null && demo.path != null && demo.path.Count >= 2;

    /// <summary>True only when complete defines a non-empty completion event name.</summary>
    public bool HasCompletion => complete != null && !string.IsNullOrEmpty(complete.@event);

    public bool IsAllowed(string token)
    {
      if (allowed == null || string.IsNullOrEmpty(token)) return false;
      for (int i = 0; i < allowed.Count; i++)
      {
        if (string.Equals(allowed[i], token, StringComparison.OrdinalIgnoreCase))
          return true;
      }
      return false;
    }
  }

  /// <summary>Spotlight cutout target descriptor ("corridor", "board_active", "boat", "last_segment", "goal", "lane_pair", "play_button", UI id).</summary>
  [Serializable]
  public class TutorialTargetDto
  {
    public string kind = "boat";
    public string id;
    public List<string> ids;
    public List<string> path;
    public string shape = "rect";
    public bool pulse;
  }

  /// <summary>Hand animation demo path descriptor ("path" waypoints, optional loop/reverse/order_labels).</summary>
  [Serializable]
  public class TutorialDemoDto
  {
    public List<string> path;
    public bool loop = true;
    public bool reverse;
    public bool order_labels;
  }

  /// <summary>Step completion condition verified against live gameplay state on gameplay events.</summary>
  [Serializable]
  public class TutorialCompleteDto
  {
    public string @event;
    public string from;
    public string to;
    public int min_tiles;
    public string segment;
    public List<string> order;
    public string a;
    public string b;
    public string mode;
  }

  /// <summary>Helper token parsers and JSON loader shared across Unity runtime and EditMode/Core tests.</summary>
  public static class TutorialConfigLoader
  {
    public const string DefaultResourcePath = "Tutorials/tutorial_config";

    public static bool TryParseBoatIndex(string token, out int boatN)
    {
      boatN = 0;
      if (string.IsNullOrWhiteSpace(token)) return false;
      string clean = token.Trim();
      if (clean.StartsWith("boat_", StringComparison.OrdinalIgnoreCase))
      {
        return int.TryParse(clean.Substring(5), out boatN) && boatN > 0;
      }
      return int.TryParse(clean, out boatN) && boatN > 0;
    }

    public static bool TryParseWaterCell(string token, out Cell cell)
    {
      cell = default;
      if (string.IsNullOrWhiteSpace(token)) return false;
      string clean = token.Trim();
      if (!clean.StartsWith("water_", StringComparison.OrdinalIgnoreCase)) return false;
      string[] parts = clean.Substring(6).Split('_');
      if (parts.Length != 2) return false;
      if (int.TryParse(parts[0], out int x) && int.TryParse(parts[1], out int y))
      {
        cell = new Cell(x, y);
        return true;
      }
      return false;
    }

    public static TutorialConfigDto ParseJson(string json)
    {
      if (string.IsNullOrWhiteSpace(json))
      {
        return new TutorialConfigDto();
      }

#if UNITY_5_3_OR_NEWER
      TutorialConfigDto cfg = JsonUtility.FromJson<TutorialConfigDto>(json);
      return cfg ?? new TutorialConfigDto();
#else
      var options = new JsonSerializerOptions
      {
        IncludeFields = true,
        PropertyNameCaseInsensitive = true
      };
      TutorialConfigDto cfg = JsonSerializer.Deserialize<TutorialConfigDto>(json, options);
      return cfg ?? new TutorialConfigDto();
#endif
    }

#if UNITY_5_3_OR_NEWER
    public static TutorialConfigDto LoadFromResources(string resourcePath = DefaultResourcePath)
    {
      TextAsset asset = Resources.Load<TextAsset>(resourcePath);
      if (asset == null)
      {
        Debug.LogWarning($"[TutorialConfigLoader] Missing Resources/{resourcePath}.json; returning empty tutorial config.");
        return new TutorialConfigDto();
      }
      return ParseJson(asset.text);
    }
#endif
  }
}
