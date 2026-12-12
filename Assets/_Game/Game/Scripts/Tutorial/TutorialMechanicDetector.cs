using System;
using System.Collections.Generic;
using GheGame.Core;

namespace GheGame.Game.Tutorial
{
  /// <summary>
  /// Open/Closed extension hook for detecting mechanic tags from a Level object
  /// without modifying TutorialMechanicDetector or core simulation logic.
  /// </summary>
  public interface IMechanicRule
  {
    void CollectTags(Level level, int levelNumber1Based, ISet<string> tags);
  }

  /// <summary>
  /// Pluggable Registry + Two-Tier Matcher that triggers mechanic tutorials strictly on first encounter:
  /// - Tier 0 prioritizes explicit "mechanics" tags declared in level JSON (ensuring direct stage jumps trigger flagship tutorials).
  /// - Tier 1 evaluates structural IMechanicRule detectors across tiles, boats, budgets, and tide rhythms for automatic extensibility.
  /// - Never triggers "tutorial_basic" at Level 2+.
  /// </summary>
  public static class TutorialMechanicDetector
  {
    public const string TagTutorialBasic = "tutorial_basic";
    public const string TagMerge = "merge";
    public const string TagMultiBoat = "multi_boat";
    public const string TagTideShoal = "tide_shoal";
    public const string TagTideBridge = "tide_bridge";
    public const string TagAnchor = "anchor";
    public const string TagFixedMerge = "fixed_merge";
    public const string TagAsymmetricTide = "asymmetric_tide";

    private static readonly List<IMechanicRule> Rules = new List<IMechanicRule>
    {
      new BasicLevel1Rule(),
      new PlayerMergeRule(),
      new MultiBoatRule(),
      new TileObstacleRule(TileKind.Shoal, TagTideShoal),
      new TileObstacleRule(TileKind.Bridge, TagTideBridge),
      new AnchorBudgetRule(),
      new TileObstacleRule(TileKind.Merge, TagFixedMerge),
      new AsymmetricTideRule()
    };

    public static void RegisterRule(IMechanicRule rule)
    {
      if (rule != null && !Rules.Contains(rule))
      {
        Rules.Add(rule);
      }
    }

    /// <summary>Extracts 1-based stage number from "w1-06" -> 6, falling back to 1.</summary>
    public static int ParseLevelNumber(string levelId)
    {
      if (string.IsNullOrWhiteSpace(levelId)) return 1;

      int dash = levelId.LastIndexOf('-');
      if (dash >= 0 && dash + 1 < levelId.Length)
      {
        if (int.TryParse(levelId.Substring(dash + 1), out int n) && n > 0)
        {
          return n;
        }
      }

      if (int.TryParse(levelId, out int direct) && direct > 0)
      {
        return direct;
      }

      return 1;
    }

    public static HashSet<string> ExtractExplicitTags(Level level, int levelNumber1Based = -1)
    {
      var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      if (level == null) return tags;

      if (levelNumber1Based <= 0)
      {
        levelNumber1Based = ParseLevelNumber(level.Id);
      }

      if (level.Mechanics != null)
      {
        for (int i = 0; i < level.Mechanics.Count; i++)
        {
          string raw = level.Mechanics[i];
          if (!string.IsNullOrWhiteSpace(raw))
          {
            tags.Add(raw.Trim());
          }
        }
      }

      if (levelNumber1Based >= 2)
      {
        tags.Remove(TagTutorialBasic);
      }

      return tags;
    }

    public static HashSet<string> ExtractTags(Level level, int levelNumber1Based = -1)
    {
      if (levelNumber1Based <= 0 && level != null)
      {
        levelNumber1Based = ParseLevelNumber(level.Id);
      }

      HashSet<string> tags = ExtractExplicitTags(level, levelNumber1Based);
      if (level == null) return tags;

      for (int i = 0; i < Rules.Count; i++)
      {
        Rules[i].CollectTags(level, levelNumber1Based, tags);
      }

      if (levelNumber1Based >= 2)
      {
        tags.Remove(TagTutorialBasic);
      }

      return tags;
    }

    public static bool MatchesTrigger(
      TutorialTriggerDto trigger,
      int levelNumber1Based,
      HashSet<string> levelTags)
    {
      if (trigger == null || string.IsNullOrWhiteSpace(trigger.tag) || levelTags == null)
        return false;

      string tag = trigger.tag.Trim();
      if (string.Equals(tag, TagTutorialBasic, StringComparison.OrdinalIgnoreCase) && levelNumber1Based >= 2)
        return false;

      return levelTags.Contains(tag);
    }

    public static TutorialChainDto SelectActiveChain(
      TutorialConfigDto config,
      Level level,
      TutorialProgressStore progressStore,
      int levelNumber1Based = -1,
      bool skipDesignScaffolds = true)
    {
      if (config == null || config.chains == null || level == null) return null;

      if (levelNumber1Based <= 0)
      {
        levelNumber1Based = ParseLevelNumber(level.Id);
      }

      // Tier 0: Prefer explicit mechanic tags declared on the level JSON
      HashSet<string> explicitTags = ExtractExplicitTags(level, levelNumber1Based);
      TutorialChainDto explicitMatch = SelectBestMatchingChain(
        config,
        progressStore,
        levelNumber1Based,
        explicitTags,
        skipDesignScaffolds);
      if (explicitMatch != null) return explicitMatch;

      // Tier 1: Structural IMechanicRule detection across obstacles, boats, budgets, and tides
      HashSet<string> allTags = ExtractTags(level, levelNumber1Based);
      return SelectBestMatchingChain(
        config,
        progressStore,
        levelNumber1Based,
        allTags,
        skipDesignScaffolds);
    }

    private static TutorialChainDto SelectBestMatchingChain(
      TutorialConfigDto config,
      TutorialProgressStore progressStore,
      int levelNumber1Based,
      HashSet<string> tags,
      bool skipDesignScaffolds)
    {
      if (tags == null || tags.Count == 0) return null;

      TutorialChainDto best = null;
      int bestPriority = int.MaxValue;

      for (int i = 0; i < config.chains.Count; i++)
      {
        TutorialChainDto chain = config.chains[i];
        if (chain == null || string.IsNullOrEmpty(chain.id) || chain.steps == null || chain.steps.Count == 0)
          continue;

        if (skipDesignScaffolds && chain.IsDesignScaffold())
          continue;

        if (progressStore != null && progressStore.IsChainFinished(chain.id))
          continue;

        if (!MatchesTrigger(chain.trigger, levelNumber1Based, tags))
          continue;

        if (chain.priority < bestPriority)
        {
          best = chain;
          bestPriority = chain.priority;
        }
      }

      return best;
    }

    private sealed class BasicLevel1Rule : IMechanicRule
    {
      public void CollectTags(Level level, int levelNumber1Based, ISet<string> tags)
      {
        if (levelNumber1Based == 1 && level.Budget != null && (level.Budget.Straight + level.Budget.Curve) > 0)
        {
          tags.Add(TagTutorialBasic);
        }
      }
    }

    private sealed class MultiBoatRule : IMechanicRule
    {
      public void CollectTags(Level level, int levelNumber1Based, ISet<string> tags)
      {
        if (level.Boats != null && level.Boats.Count >= 3)
        {
          tags.Add(TagMultiBoat);
        }
      }
    }

    private sealed class PlayerMergeRule : IMechanicRule
    {
      public void CollectTags(Level level, int levelNumber1Based, ISet<string> tags)
      {
        if (level.Boats == null || level.Boats.Count < 2 || level.Solution?.Pieces == null) return;
        for (int i = 0; i < level.Solution.Pieces.Count; i++)
        {
          PlacedPiece p = level.Solution.Pieces[i];
          if (p != null && p.Sides != null && p.Sides.Length >= 3)
          {
            tags.Add(TagMerge);
            return;
          }
        }
      }
    }

    private sealed class TileObstacleRule : IMechanicRule
    {
      private readonly TileKind _kind;
      private readonly string _tag;

      public TileObstacleRule(TileKind kind, string tag)
      {
        _kind = kind;
        _tag = tag;
      }

      public void CollectTags(Level level, int levelNumber1Based, ISet<string> tags)
      {
        if (level.Grid == null) return;
        for (int y = 0; y < level.Height; y++)
        {
          for (int x = 0; x < level.Width; x++)
          {
            Tile t = level.Grid[x, y];
            if (t != null && t.Kind == _kind)
            {
              tags.Add(_tag);
              return;
            }
          }
        }
      }
    }

    private sealed class AnchorBudgetRule : IMechanicRule
    {
      public void CollectTags(Level level, int levelNumber1Based, ISet<string> tags)
      {
        if (level.Budget != null && level.Budget.Anchor > 0)
        {
          tags.Add(TagAnchor);
        }
      }
    }

    private sealed class AsymmetricTideRule : IMechanicRule
    {
      public void CollectTags(Level level, int levelNumber1Based, ISet<string> tags)
      {
        if (level.Grid == null) return;
        if (level.TidePeriod == CoreConstants.DefaultTidePeriod && level.TideHigh == CoreConstants.DefaultTideHigh)
          return;

        for (int y = 0; y < level.Height; y++)
        {
          for (int x = 0; x < level.Width; x++)
          {
            Tile t = level.Grid[x, y];
            if (t != null && (t.Kind == TileKind.Shoal || t.Kind == TileKind.Bridge))
            {
              tags.Add(TagAsymmetricTide);
              return;
            }
          }
        }
      }
    }
  }
}
