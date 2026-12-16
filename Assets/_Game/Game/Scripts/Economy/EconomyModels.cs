using System;
using System.Collections.Generic;
#if UNITY_5_3_OR_NEWER
using UnityEngine;
#else
using System.Text.Json;
#endif

namespace GheGame.Game.Economy
{
  /// <summary>
  /// Cross-runtime JSON serialization helper compatible with both Unity (JsonUtility)
  /// and headless .NET 10 NUnit test execution (System.Text.Json).
  /// All serialized DTOs must use public fields and Lists (no auto-properties or Dictionaries).
  /// </summary>
  public static class EconomyJson
  {
    public static T Deserialize<T>(string json) where T : class
    {
      if (string.IsNullOrWhiteSpace(json)) return null;
      try
      {
#if UNITY_5_3_OR_NEWER
        return JsonUtility.FromJson<T>(json);
#else
        var opts = new JsonSerializerOptions
        {
          IncludeFields = true,
          PropertyNameCaseInsensitive = true
        };
        return JsonSerializer.Deserialize<T>(json, opts);
#endif
      }
      catch
      {
        return null;
      }
    }

    public static string Serialize<T>(T value) where T : class
    {
      if (value == null) return string.Empty;
#if UNITY_5_3_OR_NEWER
      return JsonUtility.ToJson(value);
#else
      var opts = new JsonSerializerOptions { IncludeFields = true };
      return JsonSerializer.Serialize(value, opts);
#endif
    }
  }

  public static class ShopTabs
  {
    public const string RiverTheme = "river_theme";
    public const string BoatSkin = "boat_skin";
    public const string BoatProp = "boat_prop";
    public const string VfxAndPerk = "vfx_and_perk";
  }

  public static class ShopCategories
  {
    public const string RiverTheme = "river_theme";
    public const string BoatSkin = "boat_skin";
    public const string BoatProp = "boat_prop";
    public const string WakeVfx = "wake_vfx";
    public const string Consumable = "consumable";
  }

  public static class EconomyDefaults
  {
    public const string RiverDefaultId = "river_default";
    public const string BoatDefaultId = "boat_default";
    public const string PropDefaultId = "prop_fruit_default";
    public const string VfxDefaultId = "vfx_default";
    public const string StreakFreezeItemId = "perk_streak_freeze";
    public const string LotusPropItemId = "prop_lotus";
  }

  [Serializable]
  public class RiverThemeSpec
  {
    public string highDeepHex = "#1B5B67";
    public string highShallowHex = "#26727F";
    public string lowDeepHex = "#37857D";
    public string lowShallowHex = "#50A393";
    public string sandBedHex = "#C8B17C";
    public string rippleHex = "#C7F4F5";
    public string sparkleHex = "#FAFCEB";
    public string shadowTintHex = "#9BB5BD";
    public string shoalBaseHex = "#E5C38E";
    public string shoalShadowHex = "#C4A06C";
    public string bankSandBaseHex = "#E5C38E";
    public string bankSandShadowHex = "#C8A46E";
    public string lightColorHex = "#FFFDF7";
    public string cameraBgHex = "#2A6B74";
  }

  [Serializable]
  public class BoatSkinSpec
  {
    public string texturePrefix = string.Empty;
    public string boat1BaseHex = "#D93829";
    public string boat1ShadowHex = "#AF948A";
    public string boat2BaseHex = "#F2B830";
    public string boat2ShadowHex = "#C09A6A";
    public string boat3BaseHex = "#256DB8";
    public string boat3ShadowHex = "#708DA8";
    public string motherBaseHex = "#FFFFFF";
    public string motherShadowHex = "#AD948A";
  }

  [Serializable]
  public class BoatPropSpec
  {
    public string propKey = "fruit_default";
    public string attachTarget = "small_boats";
  }

  [Serializable]
  public class WakeVfxSpec
  {
    public string rippleHex = "#F2FCFF";
    public string particleHex = "#FFEB6B";
    public string particleShape = "star";
    public float rippleAlpha = 0.55f;
  }

  [Serializable]
  public class ConsumableSpec
  {
    public string consumableKind = "streak_freeze";
    public int maxStack = 3;
    public int grantAmount = 1;
  }

  [Serializable]
  public class ShopItemDef
  {
    public string id = string.Empty;
    public string tab = string.Empty;
    public string category = string.Empty;
    public string nameKey = string.Empty;
    public string descKey = string.Empty;
    public int priceCoins;
    public bool isDefault;
    public string exclusiveTag = string.Empty;
    public string previewSwatchHex = "#FFFFFF";
    public string previewAccentHex = "#FFE082";
    public RiverThemeSpec river;
    public BoatSkinSpec boat;
    public BoatPropSpec prop;
    public WakeVfxSpec vfx;
    public ConsumableSpec consumable;
  }

  [Serializable]
  public class ShopCatalogConfig
  {
    public int schemaVersion = 1;
    public List<string> tabs = new List<string>();
    public List<ShopItemDef> items = new List<ShopItemDef>();
  }

  [Serializable]
  public class DailyRewardDayDef
  {
    public int dayIndex;
    public int coins;
    public int streakFreezes;
    public string rewardItemId = string.Empty;
    public int repeatCoins;
    public int repeatStreakFreezes;
  }

  [Serializable]
  public class CumulativeMilestoneDef
  {
    public string id = string.Empty;
    public int requiredTotalLogins;
    public int coins;
  }

  [Serializable]
  public class DailyRewardsConfig
  {
    public int schemaVersion = 1;
    public int streakRecoverCostCoins = 80;
    public int duplicateFreezeFallbackCoins = 50;
    public int maxStreakFreezes = 3;
    public int clockRollbackToleranceSeconds = 3600;
    public List<DailyRewardDayDef> days = new List<DailyRewardDayDef>();
    public List<CumulativeMilestoneDef> cumulativeMilestones = new List<CumulativeMilestoneDef>();
  }

  [Serializable]
  public class LevelFirstClearTier
  {
    public int maxLevelIndex;
    public int coins;
  }

  [Serializable]
  public class LevelRewardConfig
  {
    public int schemaVersion = 1;
    public int dailyReplayRewardCap = 5;
    public int replayRewardCoins = 5;
    public int noHintMasteryBonusCoins = 15;
    public int noHintMasteryMinLevelIndex = 3;
    public int fallbackFirstClearCoins = 80;
    public List<LevelFirstClearTier> firstClearTiers = new List<LevelFirstClearTier>();
  }

  [Serializable]
  public class PlayerEconomySaveData
  {
    public int schemaVersion = 1;
    public int coins;
    public int streakFreezes;
    public List<string> ownedItemIds = new List<string>();

    public string equippedRiverTheme = EconomyDefaults.RiverDefaultId;
    public string equippedBoatSkin = EconomyDefaults.BoatDefaultId;
    public string equippedBoatProp = EconomyDefaults.PropDefaultId;
    public string equippedWakeVfx = EconomyDefaults.VfxDefaultId;

    public List<string> rewardedFirstClearLevels = new List<string>();
    public List<string> rewardedNoHintLevels = new List<string>();
    public string replayRewardLocalDate = string.Empty;
    public int replayRewardCountToday;

    public string lastDailyClaimLocalDate = string.Empty;
    public long maxSeenUtcTicks;
    public int dailyStreakIndex;
    public int dailyTotalLogins;
    public int dailyCurrentStreak;
    public int dailyBestStreak;
    public int dailyWeekCycle;
    public bool dailyRecoveredInCycle;
    public string currentWeekMondayLocalDate = string.Empty;
    public int weeklyClaimedMask;
    public int weeklyProtectedMask;
    public List<string> claimedMilestoneIds = new List<string>();
    public string lastAutoPopupLocalDate = string.Empty;
  }

  public enum PurchaseStatus
  {
    Success = 0,
    ItemNotFound = 1,
    AlreadyOwned = 2,
    InsufficientCoins = 3,
    StackFull = 4,
    InvalidOperation = 5
  }

  public struct PurchaseResult
  {
    public PurchaseStatus Status;
    public ShopItemDef Item;
    public int CoinsSpent;
    public int MissingCoins;
    public int RemainingCoins;
  }

  public struct LevelCoinRewardResult
  {
    public int FirstClearCoins;
    public int NoHintBonusCoins;
    public int ReplayCoins;
    public bool HitReplayCap;
    public int TotalCoins => FirstClearCoins + NoHintBonusCoins + ReplayCoins;
  }

  public enum DailyRewardStatus
  {
    ReadyDayOne = 0,
    ClaimedToday = 1,
    ReadyNextDay = 2,
    AutoProtectedByFreeze = 3,
    MissedOneDayPrompt = 4,
    StreakBroken = 5,
    ClockTampered = 6
  }

  public enum DailySlotVisualState
  {
    Upcoming = 0,
    Today = 1,
    Claimed = 2,
    ProtectedByFreeze = 3,
    Missed = 4,
    PastBeforeJoin = 5
  }

  public struct DailySlotSnapshot
  {
    public int DayIndex;
    public DateTime LocalDate;
    public DayOfWeek DayOfWeek;
    public DailySlotVisualState VisualState;
    public int Coins;
    public int StreakFreezes;
    public string RewardItemId;
    public bool IsRepeatBonus;
  }

  public struct DailyStateSnapshot
  {
    public DailyRewardStatus Status;
    public bool CanClaim;
    public int DisplayDayIndex;
    public int LastClaimedDayIndex;
    public int TodayDayIndex;
    public int MissedDayIndex;
    public int WeekCycle;
    public int WeekNumber;
    public DateTime WeekStartDate;
    public DateTime WeekEndDate;
    public int TotalLogins;
    public int CurrentStreak;
    public int BestStreak;
    public int StreakFreezes;
    public int MaxStreakFreezes;
    public int RecoverCostCoins;
    public bool CanRecoverWithCoins;
    public bool RecoveredThisCycle;
    public TimeSpan TimeUntilNextClaim;
    public string NextMilestoneId;
    public int NextMilestoneTarget;
    public int NextMilestoneCoins;
    public int WeeklyClaimedMask;
    public int WeeklyProtectedMask;
    public bool JoinedMidWeekFirstTime;
    public bool MissedDayInPreviousWeek;

    public bool HasActionableBadge => CanClaim || Status == DailyRewardStatus.MissedOneDayPrompt;
  }

  public struct DailyClaimResult
  {
    public bool Success;
    public DailyRewardStatus PreviousStatus;
    public int ClaimedDayIndex;
    public int CatchUpDayIndex;
    public int CoinsGranted;
    public int CatchUpCoinsGranted;
    public int FreezesGranted;
    public int CatchUpFreezesGranted;
    public int FreezeOverflowCoins;
    public string ItemGrantedId;
    public string CatchUpItemGrantedId;
    public bool ConvertedDuplicateItem;
    public bool ConsumedFreezeToProtect;
    public bool PaidRecoverCoins;
    public int RecoverCoinsSpent;
    public string MilestoneClaimedId;
    public int MilestoneCoinsGranted;
    public int TotalCoinsAfter;
    public int CurrentStreakAfter;
  }
}
