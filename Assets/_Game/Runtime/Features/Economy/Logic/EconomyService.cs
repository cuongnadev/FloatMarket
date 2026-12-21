using System;
using System.Collections.Generic;
using GheGame.Contracts.Economy;

namespace GheGame.Game.Economy
{
  /// <summary>
  /// Single source of truth for Coins, Streak Freezes, owned Shop items, equipped cosmetics,
  /// daily replay caps, and Daily Reward persistence. Compiles cleanly both in Unity and headless NUnit.
  /// </summary>
  public sealed class EconomyService : IEconomyService
  {
    public const string PrefKeySave = "FloatMarket_EconomySave_v1";
    public const int DefaultMaxStreakFreezes = 3;
    public const int DailyReplayRewardCap = 5;
    public const int ReplayRewardCoins = 5;
    public const int NoHintMasteryBonusCoins = 15;
    public const int NoHintMasteryMinLevelIndex = 3; // w1-04 onward (1-1..1-3 are free-hint onboarding)

    private readonly IEconomyStorage _storage;
    private readonly int _maxStreakFreezes;
    private readonly LevelRewardConfig _rewardConfig;
    private PlayerEconomySaveData _save;

    public event Action<int> OnBalanceChanged;
    public event Action OnLoadoutChanged;

    public PlayerEconomySaveData Data => _save;
    public int Coins => _save.coins;
    public int StreakFreezes => _save.streakFreezes;
    public int MaxStreakFreezes => _maxStreakFreezes;

    public string EquippedRiverTheme => _save.equippedRiverTheme;
    public string EquippedBoatSkin => _save.equippedBoatSkin;
    public string EquippedBoatProp => _save.equippedBoatProp;
    public string EquippedWakeVfx => _save.equippedWakeVfx;

    public EconomyService(
      IEconomyStorage storage,
      int maxStreakFreezes = DefaultMaxStreakFreezes,
      LevelRewardConfig rewardConfig = null)
    {
      _storage = storage ?? throw new ArgumentNullException(nameof(storage));
      _maxStreakFreezes = Math.Max(1, maxStreakFreezes);
      _rewardConfig = rewardConfig ?? BuildDefaultRewardConfig();
      Load();
    }

#if UNITY_5_3_OR_NEWER
    public EconomyService() : this(new PlayerPrefsEconomyStorage()) { }
#endif

    public void Load()
    {
      string json = _storage.LoadString(PrefKeySave);
      _save = EconomyJson.Deserialize<PlayerEconomySaveData>(json) ?? new PlayerEconomySaveData();
      EnsureDefaultsAndIntegrity();
    }

    public void Save()
    {
      EnsureDefaultsAndIntegrity();
      string json = EconomyJson.Serialize(_save);
      _storage.SaveString(PrefKeySave, json);
    }

    public bool HasCoins(int amount) => amount >= 0 && _save.coins >= amount;

    public void AddCoins(int amount, bool saveImmediately = true)
    {
      if (amount <= 0) return;
      checked
      {
        _save.coins += amount;
      }
      if (saveImmediately) Save();
      OnBalanceChanged?.Invoke(_save.coins);
    }

    public bool TrySpendCoins(int amount, bool saveImmediately = true)
    {
      if (amount < 0 || _save.coins < amount) return false;
      if (amount == 0) return true;

      _save.coins -= amount;
      if (saveImmediately) Save();
      OnBalanceChanged?.Invoke(_save.coins);
      return true;
    }

    /// <summary>
    /// Adds up to maxStreakFreezes charms into the player's inventory.
    /// Reports how many were added vs overflowed so callers can grant fallback coins.
    /// </summary>
    public void AddStreakFreezes(int count, out int addedCount, out int overflowCount, bool saveImmediately = true)
    {
      addedCount = 0;
      overflowCount = 0;
      if (count <= 0) return;

      int room = Math.Max(0, _maxStreakFreezes - _save.streakFreezes);
      addedCount = Math.Min(count, room);
      overflowCount = count - addedCount;
      _save.streakFreezes += addedCount;

      if (saveImmediately && addedCount > 0) Save();
    }

    public bool TryConsumeStreakFreeze(bool saveImmediately = false)
    {
      if (_save.streakFreezes <= 0) return false;
      _save.streakFreezes -= 1;
      if (saveImmediately) Save();
      return true;
    }

    public bool IsOwned(string itemId)
    {
      return !string.IsNullOrEmpty(itemId) && ContainsOrdinal(_save.ownedItemIds, itemId);
    }

    public bool GrantItem(string itemId, bool saveImmediately = true)
    {
      if (string.IsNullOrEmpty(itemId)) return false;
      if (IsOwned(itemId)) return false;
      _save.ownedItemIds.Add(itemId);
      if (saveImmediately) Save();
      return true;
    }

    public string GetEquippedItemId(string category)
    {
      switch (category)
      {
        case ShopCategories.RiverTheme: return _save.equippedRiverTheme;
        case ShopCategories.BoatSkin: return _save.equippedBoatSkin;
        case ShopCategories.BoatProp: return _save.equippedBoatProp;
        case ShopCategories.WakeVfx: return _save.equippedWakeVfx;
        default: return string.Empty;
      }
    }

    public bool TryEquip(string category, string itemId, bool saveImmediately = true)
    {
      if (string.IsNullOrEmpty(itemId) || !IsOwned(itemId)) return false;

      switch (category)
      {
        case ShopCategories.RiverTheme:
          _save.equippedRiverTheme = itemId;
          break;
        case ShopCategories.BoatSkin:
          _save.equippedBoatSkin = itemId;
          break;
        case ShopCategories.BoatProp:
          _save.equippedBoatProp = itemId;
          break;
        case ShopCategories.WakeVfx:
          _save.equippedWakeVfx = itemId;
          break;
        default:
          return false;
      }

      if (saveImmediately) Save();
      OnLoadoutChanged?.Invoke();
      return true;
    }

    /// <summary>
    /// Awards Soft Currency upon winning a puzzle level:
    /// - First clear: +40 (1-1..1-5), +60 (1-6..1-12), +80 (1-13+)
    /// - No-Hint Mastery: +15 once per level on 1-4..1-18 when completed without Hint
    /// - Replay: +5 up to 5 times per local calendar day
    /// </summary>
    public LevelCoinRewardResult GrantLevelWinCoins(
      string levelId,
      int levelIndexZeroBased,
      bool usedHintInAttempt,
      DateTime localNow)
    {
      var reward = new LevelCoinRewardResult();
      string normalizedId = string.IsNullOrWhiteSpace(levelId)
        ? $"w1-{(levelIndexZeroBased + 1):D2}"
        : levelId.Trim();

      bool isFirstClear = !ContainsOrdinal(_save.rewardedFirstClearLevels, normalizedId);
      if (isFirstClear)
      {
        _save.rewardedFirstClearLevels.Add(normalizedId);
        reward.FirstClearCoins = GetFirstClearCoinsForIndex(levelIndexZeroBased, _rewardConfig);
      }
      else
      {
        string todayKey = localNow.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        if (!string.Equals(_save.replayRewardLocalDate, todayKey, StringComparison.Ordinal))
        {
          _save.replayRewardLocalDate = todayKey;
          _save.replayRewardCountToday = 0;
        }

        int replayCap = _rewardConfig.dailyReplayRewardCap > 0 ? _rewardConfig.dailyReplayRewardCap : DailyReplayRewardCap;
        int replayAmount = _rewardConfig.replayRewardCoins >= 0 ? _rewardConfig.replayRewardCoins : ReplayRewardCoins;

        if (_save.replayRewardCountToday < replayCap)
        {
          _save.replayRewardCountToday++;
          reward.ReplayCoins = replayAmount;
        }
        else
        {
          reward.HitReplayCap = true;
        }
      }

      int minMasteryIdx = _rewardConfig.noHintMasteryMinLevelIndex >= 0 ? _rewardConfig.noHintMasteryMinLevelIndex : NoHintMasteryMinLevelIndex;
      int masteryCoins = _rewardConfig.noHintMasteryBonusCoins >= 0 ? _rewardConfig.noHintMasteryBonusCoins : NoHintMasteryBonusCoins;

      if (!usedHintInAttempt &&
          levelIndexZeroBased >= minMasteryIdx &&
          !ContainsOrdinal(_save.rewardedNoHintLevels, normalizedId))
      {
        _save.rewardedNoHintLevels.Add(normalizedId);
        reward.NoHintBonusCoins = masteryCoins;
      }

      if (reward.TotalCoins > 0)
      {
        _save.coins += reward.TotalCoins;
        Save();
        OnBalanceChanged?.Invoke(_save.coins);
      }
      else
      {
        Save();
      }

      return reward;
    }

    /// <summary>Deletes persisted economy save and resets Coins, Purchases, Loadout, and Daily Streaks.</summary>
    public void ResetAll()
    {
      _storage.DeleteKey(PrefKeySave);
      _save = new PlayerEconomySaveData();
      EnsureDefaultsAndIntegrity();
      Save();
      OnBalanceChanged?.Invoke(_save.coins);
      OnLoadoutChanged?.Invoke();
    }

    public static int GetFirstClearCoinsForIndex(int levelIndexZeroBased)
    {
      return GetFirstClearCoinsForIndex(levelIndexZeroBased, null);
    }

    public static int GetFirstClearCoinsForIndex(int levelIndexZeroBased, LevelRewardConfig cfg)
    {
      if (cfg != null && cfg.firstClearTiers != null && cfg.firstClearTiers.Count > 0)
      {
        for (int i = 0; i < cfg.firstClearTiers.Count; i++)
        {
          if (levelIndexZeroBased <= cfg.firstClearTiers[i].maxLevelIndex)
          {
            return Math.Max(0, cfg.firstClearTiers[i].coins);
          }
        }
        return Math.Max(0, cfg.fallbackFirstClearCoins);
      }

      if (levelIndexZeroBased <= 4) return 40;   // w1-01 .. w1-05
      if (levelIndexZeroBased <= 11) return 60;  // w1-06 .. w1-12
      return 80;                                 // w1-13 .. w1-18
    }

    public static LevelRewardConfig BuildDefaultRewardConfig()
    {
      return new LevelRewardConfig
      {
        schemaVersion = 1,
        dailyReplayRewardCap = DailyReplayRewardCap,
        replayRewardCoins = ReplayRewardCoins,
        noHintMasteryBonusCoins = NoHintMasteryBonusCoins,
        noHintMasteryMinLevelIndex = NoHintMasteryMinLevelIndex,
        fallbackFirstClearCoins = 80,
        firstClearTiers = new List<LevelFirstClearTier>
        {
          new LevelFirstClearTier { maxLevelIndex = 4, coins = 40 },
          new LevelFirstClearTier { maxLevelIndex = 11, coins = 60 },
          new LevelFirstClearTier { maxLevelIndex = 17, coins = 80 }
        }
      };
    }

    internal void NotifyBalanceChanged() => OnBalanceChanged?.Invoke(_save.coins);

    internal void EnsureDefaultsAndIntegrity()
    {
      if (_save == null) _save = new PlayerEconomySaveData();
      if (_save.schemaVersion <= 0) _save.schemaVersion = 1;
      if (_save.coins < 0) _save.coins = 0;
      if (_save.streakFreezes < 0) _save.streakFreezes = 0;
      if (_save.streakFreezes > _maxStreakFreezes) _save.streakFreezes = _maxStreakFreezes;

      if (_save.ownedItemIds == null) _save.ownedItemIds = new List<string>();
      if (_save.rewardedFirstClearLevels == null) _save.rewardedFirstClearLevels = new List<string>();
      if (_save.rewardedNoHintLevels == null) _save.rewardedNoHintLevels = new List<string>();
      if (_save.claimedMilestoneIds == null) _save.claimedMilestoneIds = new List<string>();

      _save.replayRewardLocalDate ??= string.Empty;
      _save.lastDailyClaimLocalDate ??= string.Empty;
      _save.lastAutoPopupLocalDate ??= string.Empty;

      EnsureDefaultOwned(EconomyDefaults.RiverDefaultId);
      EnsureDefaultOwned(EconomyDefaults.BoatDefaultId);
      EnsureDefaultOwned(EconomyDefaults.PropDefaultId);
      EnsureDefaultOwned(EconomyDefaults.VfxDefaultId);

      if (!IsOwned(_save.equippedRiverTheme)) _save.equippedRiverTheme = EconomyDefaults.RiverDefaultId;
      if (!IsOwned(_save.equippedBoatSkin)) _save.equippedBoatSkin = EconomyDefaults.BoatDefaultId;
      if (!IsOwned(_save.equippedBoatProp)) _save.equippedBoatProp = EconomyDefaults.PropDefaultId;
      if (!IsOwned(_save.equippedWakeVfx)) _save.equippedWakeVfx = EconomyDefaults.VfxDefaultId;
    }

    private void EnsureDefaultOwned(string defaultId)
    {
      if (!ContainsOrdinal(_save.ownedItemIds, defaultId))
      {
        _save.ownedItemIds.Add(defaultId);
      }
    }

    internal static bool ContainsOrdinal(List<string> list, string item)
    {
      if (list == null || string.IsNullOrEmpty(item)) return false;
      for (int i = 0; i < list.Count; i++)
      {
        if (string.Equals(list[i], item, StringComparison.Ordinal))
          return true;
      }
      return false;
    }
  }
}
