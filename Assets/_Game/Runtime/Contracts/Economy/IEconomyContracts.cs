using System;
using System.Collections.Generic;
using GheGame.Game.Economy;

namespace GheGame.Contracts.Economy
{
  /// <summary>Core player wallet, ownership, and cosmetic loadout contract.</summary>
  public interface IEconomyService
  {
    PlayerEconomySaveData Data { get; }
    int Coins { get; }
    int StreakFreezes { get; }
    int MaxStreakFreezes { get; }

    string EquippedRiverTheme { get; }
    string EquippedBoatSkin { get; }
    string EquippedBoatProp { get; }
    string EquippedWakeVfx { get; }

    event Action<int> OnBalanceChanged;
    event Action OnLoadoutChanged;

    bool HasCoins(int amount);
    void AddCoins(int amount, bool saveImmediately = true);
    bool TrySpendCoins(int amount, bool saveImmediately = true);
    void AddStreakFreezes(int count, out int addedCount, out int overflowCount, bool saveImmediately = true);
    bool TryConsumeStreakFreeze(bool saveImmediately = false);
    bool IsOwned(string itemId);
    bool GrantItem(string itemId, bool saveImmediately = true);
    string GetEquippedItemId(string category);
    bool TryEquip(string category, string itemId, bool saveImmediately = true);
    LevelCoinRewardResult GrantLevelWinCoins(string levelId, int levelIndexZeroBased, bool usedHintInAttempt, DateTime localNow);
    void ResetAll();
  }

  /// <summary>Shop catalog, purchasing, and equipped cosmetic spec resolution contract.</summary>
  public interface IShopService
  {
    ShopCatalogConfig Catalog { get; }
    IReadOnlyList<ShopItemDef> AllItems { get; }

    ShopItemDef GetItem(string itemId);
    IReadOnlyList<ShopItemDef> GetItemsByTab(string tabId);
    bool IsEquipped(string itemId);
    ShopItemDef GetEquippedItem(string category);
    RiverThemeSpec GetEquippedRiverTheme();
    BoatSkinSpec GetEquippedBoatSkin();
    BoatPropSpec GetEquippedBoatProp();
    WakeVfxSpec GetEquippedWakeVfx();
    PurchaseResult TryPurchase(string itemId, bool autoEquipCosmetic = true);
    bool TryEquip(string itemId);
    bool CanAffordAnyUnownedCosmetic();
  }

  /// <summary>Daily rewards streak, calendar slots, and claim flow contract.</summary>
  public interface IDailyRewardService
  {
    DailyRewardsConfig Config { get; }

    DailyStateSnapshot GetState();
    void GetWeekSlots(DailySlotSnapshot[] buffer);
    DailyRewardDayDef GetDayConfig(int dayIndex);
    bool IsWeek2OrOwnedBonusActiveForDay(int dayIndex);
    void TouchClockHighWaterMark();
    bool CanShowAutoPopup(bool isLevelOneCleared);
    void MarkAutoPopupShownToday();
    DailyClaimResult ClaimToday();
    DailyClaimResult RecoverStreakWithCoinsAndClaim();
    DailyClaimResult RestartStreakAndClaim();
  }
}
