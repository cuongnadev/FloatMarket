using System.Collections.Generic;
using GheGame.Game.Localization;
using UnityEngine;

namespace GheGame.Game.Gameplay
{
  /// <summary>
  /// Tự động quét toàn bộ file JSON màn chơi trong Resources/Levels/,
  /// sắp xếp tự nhiên theo (World, Level) và lưu tiến trình mở khóa / Booster / sao hoàn thành bằng PlayerPrefs.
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

    /// <summary>Số màn đã mở khóa (tối thiểu là 1 — luôn mở sẵn màn đầu tiên).</summary>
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

    /// <summary>Số lượt Booster Gợi ý đường đi còn lại (lưu PlayerPrefs).</summary>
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
        GameLog.Error("[GameSession] Không tìm thấy file JSON nào trong Resources/Levels/!");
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
      PlayerPrefs.SetInt(PrefKeyClearedPrefix + CurrentLevelId, 1);
      int nextUnlock = CurrentLevelIndex + 2;
      if (nextUnlock > UnlockedCount)
      {
        UnlockedCount = nextUnlock;
        HintBoosters += 1;
      }
      PlayerPrefs.Save();
    }

    public static bool IsLevelCompleted(string levelId)
    {
      return PlayerPrefs.GetInt(PrefKeyClearedPrefix + levelId, 0) == 1;
    }

    /// <summary>Xóa tiến trình mở khóa, đưa game về lại màn 1-1 và cấp lại 5 Booster.</summary>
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
      GheGame.Game.UI.GameGuideController.ResetSeenFlags();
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

    /// <summary>Đổi "w1-01" -> "1-1", "w1-10" -> "1-10" để dùng chung cho cả MainMenu &amp; HUD.</summary>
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