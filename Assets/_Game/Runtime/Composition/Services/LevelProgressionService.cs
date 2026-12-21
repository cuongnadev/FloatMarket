using System;
using System.Collections.Generic;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Events;
using GheGame.Contracts.Gameplay;
using GheGame.Core.Events;
using GheGame.Core.Storage;
using GheGame.Game.Economy;

namespace GheGame.Composition.Services
{
  /// <summary>
  /// Instance-scoped level progression service replacing static GameSession state.
  /// Pure C# so it can be unit-tested in EditMode without PlayerPrefs or Resources.
  /// </summary>
  public sealed class LevelProgressionService : ILevelProgressionService
  {
    public const string PrefKeyUnlocked = "FloatMarket_UnlockedCount";
    public const string PrefKeyHintCount = "FloatMarket_HintBoosters";
    public const string PrefKeyClearedPrefix = "FloatMarket_Cleared_";
    public const int DefaultHintBoosters = 5;
    public const int FreeHintEarlyLevelCount = 3;

    private readonly IKeyValueStorage _storage;
    private readonly ILevelRepository _levelRepo;
    private readonly IEconomyService _economy;
    private readonly IClockProvider _clock;
    private readonly IEventBus _eventBus;
    private readonly Action _onResetTutorials;

    private string[] _levelIds;
    private int _currentIndex;

    public LevelProgressionService(
      IKeyValueStorage storage,
      ILevelRepository levelRepo,
      IEconomyService economy,
      IClockProvider clock,
      IEventBus eventBus = null,
      Action onResetTutorials = null)
    {
      _storage = storage ?? throw new ArgumentNullException(nameof(storage));
      _levelRepo = levelRepo ?? throw new ArgumentNullException(nameof(levelRepo));
      _economy = economy ?? throw new ArgumentNullException(nameof(economy));
      _clock = clock ?? throw new ArgumentNullException(nameof(clock));
      _eventBus = eventBus;
      _onResetTutorials = onResetTutorials;
    }

    public string[] LevelIds
    {
      get
      {
        EnsureLoaded();
        return _levelIds;
      }
    }

    public int TotalLevels => LevelIds.Length;
    public int CurrentLevelIndex => Clamp(_currentIndex, 0, Math.Max(0, TotalLevels - 1));
    public string CurrentLevelId => LevelIds[CurrentLevelIndex];
    public bool HasNextLevel => CurrentLevelIndex + 1 < TotalLevels;
    public int CurrentChapter => GetWorldNumber(CurrentLevelId);
    public bool IsLastLevelOfCurrentChapter =>
      !HasNextLevel || GetWorldNumber(LevelIds[CurrentLevelIndex + 1]) != CurrentChapter;

    public int UnlockedCount => Clamp(_storage.GetInt(PrefKeyUnlocked, 1), 1, Math.Max(1, TotalLevels));
    public int HintBoosters => Math.Max(0, _storage.GetInt(PrefKeyHintCount, DefaultHintBoosters));
    public bool IsCurrentLevelFreeHint => CurrentLevelIndex < FreeHintEarlyLevelCount;

    public int GetWorldNumber(string levelId)
    {
      return TryParseWorldAndLevel(levelId, out int w, out _) && w > 0 ? w : 1;
    }

    public int GetChapterLevelCount(int chapter)
    {
      string[] ids = LevelIds;
      int count = 0;
      for (int i = 0; i < ids.Length; i++)
      {
        if (GetWorldNumber(ids[i]) == chapter) count++;
      }
      return count;
    }

    public bool TryGetNextChapterFirstIndex(out int nextIndex)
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

    public bool TryConsumeHintBooster()
    {
      if (IsCurrentLevelFreeHint) return true;
      int current = HintBoosters;
      if (current <= 0) return false;
      SetHintBoosters(current - 1);
      return true;
    }

    public void SelectLevel(int index)
    {
      _currentIndex = Clamp(index, 0, Math.Max(0, TotalLevels - 1));
    }

    public void SelectContinueLevel()
    {
      _currentIndex = Clamp(UnlockedCount - 1, 0, Math.Max(0, TotalLevels - 1));
    }

    public bool AdvanceToNextLevel()
    {
      if (!HasNextLevel) return false;
      _currentIndex++;
      return true;
    }

    public bool IsLevelCleared(string levelId)
    {
      return !string.IsNullOrEmpty(levelId) && _storage.GetInt(PrefKeyClearedPrefix + levelId, 0) == 1;
    }

    public bool IsLevelCleared(int index)
    {
      string[] ids = LevelIds;
      if (index < 0 || index >= ids.Length) return false;
      return IsLevelCleared(ids[index]);
    }

    public LevelCoinRewardResult MarkCurrentLevelCompleted(bool usedHintInAttempt)
    {
      string clearedId = CurrentLevelId;
      int levelIdx = CurrentLevelIndex;
      _storage.SetInt(PrefKeyClearedPrefix + clearedId, 1);

      int nextUnlock = levelIdx + 2;
      if (nextUnlock > UnlockedCount)
      {
        SetUnlockedCount(nextUnlock);
        SetHintBoosters(HintBoosters + 1);
      }

      _storage.Save();
      LevelCoinRewardResult reward = _economy.GrantLevelWinCoins(clearedId, levelIdx, usedHintInAttempt, _clock.LocalNow);
      _eventBus?.Publish(new LevelCompletedEvent(clearedId, levelIdx, usedHintInAttempt, reward.TotalCoins));
      return reward;
    }

    public void ResetProgress()
    {
      string[] ids = LevelIds;
      for (int i = 0; i < ids.Length; i++)
      {
        _storage.DeleteKey(PrefKeyClearedPrefix + ids[i]);
      }

      _currentIndex = 0;
      SetUnlockedCount(1);
      SetHintBoosters(DefaultHintBoosters);
      _onResetTutorials?.Invoke();
      _economy.ResetAll();
      _storage.Save();
    }

    public string FormatLabel(string rawId)
    {
      if (TryParseWorldAndLevel(rawId, out int w, out int n))
      {
        return $"{w}-{n}";
      }
      return string.IsNullOrEmpty(rawId) ? "1-1" : rawId;
    }

    private void SetUnlockedCount(int value)
    {
      _storage.SetInt(PrefKeyUnlocked, Clamp(value, 1, Math.Max(1, TotalLevels)));
      _storage.Save();
    }

    private void SetHintBoosters(int value)
    {
      _storage.SetInt(PrefKeyHintCount, Clamp(value, 0, 99));
      _storage.Save();
    }

    private void EnsureLoaded()
    {
      if (_levelIds != null) return;
      IReadOnlyList<string> all = _levelRepo.GetAllLevelIds();
      if (all == null || all.Count == 0)
      {
        _levelIds = new[] { "w1-01" };
        return;
      }

      _levelIds = new string[all.Count];
      for (int i = 0; i < all.Count; i++)
      {
        _levelIds[i] = all[i];
      }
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

    private static int Clamp(int value, int min, int max)
    {
      if (value < min) return min;
      if (value > max) return max;
      return value;
    }
  }
}
