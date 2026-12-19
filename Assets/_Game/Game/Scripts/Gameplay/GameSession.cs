using System;
using System.Collections.Generic;
using GheGame.Game.Economy;
using GheGame.Game.Localization;
using GheGame.Game.UI;
using UnityEngine;

namespace GheGame.Game.Gameplay
{
  /// <summary>
  /// Automatically scans all level JSON files in Resources/Levels/,
  /// sorts naturally by (World, Level), and persists unlock progress, hint boosters, and stars via PlayerPrefs.
  /// </summary>
  public static class GameSession
  {
    private const string PrefKeyUnlocked = "FloatMarket_UnlockedCount";
    private const string PrefKeyHintCount = "FloatMarket_HintBoosters";
    private const string PrefKeyClearedPrefix = "FloatMarket_Cleared_";
    private const int DefaultHintBoosters = 5;
    private const int FreeHintEarlyLevelCount = 3;

    private static string[] _levelIds;
    private static int _currentIndex = 0;

    public static string[] LevelIds
    {
      get
      {
        EnsureLoaded();
        return _levelIds;
      }
    }

    public static int TotalLevels => LevelIds.Length;
    public static int CurrentLevelIndex => Mathf.Clamp(_currentIndex, 0, TotalLevels - 1);
    public static string CurrentLevelId => LevelIds[CurrentLevelIndex];
    public static bool HasNextLevel => CurrentLevelIndex + 1 < TotalLevels;
    public static int CurrentChapter => GetWorldNumber(CurrentLevelId);
    public static bool IsLastLevelOfCurrentChapter =>
      !HasNextLevel || GetWorldNumber(LevelIds[CurrentLevelIndex + 1]) != CurrentChapter;

    public static int GetWorldNumber(string levelId)
    {
      return TryParseWorldAndLevel(levelId, out int w, out _) && w > 0 ? w : 1;
    }

    public static int GetChapterLevelCount(int chapter)
    {
      string[] ids = LevelIds;
      int count = 0;
      for (int i = 0; i < ids.Length; i++)
      {
        if (GetWorldNumber(ids[i]) == chapter) count++;
      }
      return count;
    }

    public static bool TryGetNextChapterFirstIndex(out int nextIndex)
    {
      int targetChapter = CurrentChapter + 1;
      string[] ids = LevelIds;
      for (int i = 0; i < ids.Length; i++)
      {
        if (GetWorldNumber(ids[i]) == targetChapter)
        {
          nextIndex = i;
          return true;
        }
      }
      nextIndex = -1;
      return false;
    }

    /// <summary>Number of unlocked levels (minimum 1 — the first level is always unlocked).</summary>
    public static int UnlockedCount
    {
      get => Mathf.Clamp(PlayerPrefs.GetInt(PrefKeyUnlocked, 1), 1, TotalLevels);
      private set
      {
        int clamped = Mathf.Clamp(value, 1, TotalLevels);
        PlayerPrefs.SetInt(PrefKeyUnlocked, clamped);
        PlayerPrefs.Save();
      }
    }

    /// <summary>Remaining Hint Path Booster charges (persisted in PlayerPrefs).</summary>
    public static int HintBoosters
    {
      get => Mathf.Max(0, PlayerPrefs.GetInt(PrefKeyHintCount, DefaultHintBoosters));
      private set
      {
        PlayerPrefs.SetInt(PrefKeyHintCount, Mathf.Clamp(value, 0, 99));
        PlayerPrefs.Save();
      }
    }

    public static bool IsCurrentLevelFreeHint => CurrentLevelIndex < FreeHintEarlyLevelCount;

    public static bool TryConsumeHintBooster()
    {
      if (IsCurrentLevelFreeHint) return true;
      if (HintBoosters <= 0) return false;
      HintBoosters -= 1;
      return true;
    }

    private static void EnsureLoaded()
    {
      if (_levelIds != null) return;

      TextAsset[] assets = Resources.LoadAll<TextAsset>("Levels");
      if (assets == null || assets.Length == 0)
      {
        GameLog.Error("[GameSession] No JSON level files found in Resources/Levels/!");
        _levelIds = new[] { "w1-01" };
        return;
      }

      var names = new List<string>(assets.Length);
      for (int i = 0; i < assets.Length; i++)
      {
        if (assets[i] != null && !string.IsNullOrWhiteSpace(assets[i].name))
        {
          names.Add(assets[i].name);
        }
      }

      names.Sort(CompareLevelIds);
      _levelIds = names.ToArray();
    }

    public static void SelectLevel(int index)
    {
      _currentIndex = Mathf.Clamp(index, 0, TotalLevels - 1);
    }

    public static void SelectContinueLevel()
    {
      _currentIndex = Mathf.Clamp(UnlockedCount - 1, 0, TotalLevels - 1);
    }

    public static void MarkCurrentLevelCompleted()
    {
      MarkCurrentLevelCompleted(usedHintInAttempt: false);
    }

    public static LevelCoinRewardResult MarkCurrentLevelCompleted(bool usedHintInAttempt)
    {
      string clearedId = CurrentLevelId;
      int levelIdx = CurrentLevelIndex;
      PlayerPrefs.SetInt(PrefKeyClearedPrefix + clearedId, 1);
      int nextUnlock = levelIdx + 2;
      if (nextUnlock > UnlockedCount)
      {
        UnlockedCount = nextUnlock;
        HintBoosters += 1;
      }
      PlayerPrefs.Save();
      return EconomyServiceBridge.Economy.GrantLevelWinCoins(clearedId, levelIdx, usedHintInAttempt, DateTime.Now);
    }

    public static bool IsLevelCompleted(string levelId)
    {
      return PlayerPrefs.GetInt(PrefKeyClearedPrefix + levelId, 0) == 1;
    }

    /// <summary>Resets all unlock progress back to 1-1, grants 5 initial Hint Boosters, and wipes Economy/Daily state.</summary>
    public static void ResetProgress()
    {
      string[] ids = LevelIds;
      for (int i = 0; i < ids.Length; i++)
      {
        PlayerPrefs.DeleteKey(PrefKeyClearedPrefix + ids[i]);
      }
      _currentIndex = 0;
      UnlockedCount = 1;
      HintBoosters = DefaultHintBoosters;
      GheGame.Game.Tutorial.TutorialProgressStore.ResetAll();
      EconomyServiceBridge.ResetAll();
      PlayerPrefs.Save();
    }

    public static bool TryAdvanceToNextLevel(out string nextLevelId)
    {
      if (!HasNextLevel)
      {
        nextLevelId = null;
        return false;
      }
      _currentIndex++;
      nextLevelId = CurrentLevelId;
      return true;
    }

    /// <summary>Formats "w1-01" -> "1-1", "w1-10" -> "1-10" for both MainMenu and Gameplay HUD.</summary>
    public static string FormatLabel(string rawId)
    {
      if (TryParseWorldAndLevel(rawId, out int w, out int n))
      {
        return $"{w}-{n}";
      }
      return string.IsNullOrEmpty(rawId) ? "1-1" : rawId;
    }

    public static string GetHintText(string levelId) => LocalizationUtils.GetLevelHint(levelId);

    private static int CompareLevelIds(string a, string b)
    {
      bool okA = TryParseWorldAndLevel(a, out int wa, out int na);
      bool okB = TryParseWorldAndLevel(b, out int wb, out int nb);
      if (okA && okB)
      {
        int cmpW = wa.CompareTo(wb);
        return cmpW != 0 ? cmpW : na.CompareTo(nb);
      }
      return string.CompareOrdinal(a, b);
    }

    private static bool TryParseWorldAndLevel(string id, out int world, out int num)
    {
      world = 0;
      num = 0;
      if (string.IsNullOrEmpty(id)) return false;
      string clean = id.TrimStart('w', 'W');
      string[] parts = clean.Split('-');
      return parts.Length == 2
          && int.TryParse(parts[0], out world)
          && int.TryParse(parts[1], out num);
    }
  }
}