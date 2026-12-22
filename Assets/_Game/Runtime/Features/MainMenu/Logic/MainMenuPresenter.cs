using System;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Gameplay;
using GheGame.Game.Economy;

namespace GheGame.Game.MainMenu
{
  /// <summary>Pure C# presentation logic extracted from MainMenuController.</summary>
  public sealed class MainMenuPresenter
  {
    private readonly IEconomyService _economy;
    private readonly IShopService _shop;
    private readonly IDailyRewardService _daily;
    private readonly ILevelProgressionService _progression;

    public MainMenuPresenter(
      IEconomyService economy,
      IShopService shop,
      IDailyRewardService daily,
      ILevelProgressionService progression)
    {
      _economy = economy;
      _shop = shop;
      _daily = daily;
      _progression = progression;
    }

    public int GetCoinBalance() => _economy != null ? _economy.Coins : 0;

    public bool ShouldShowShopAlert() => _shop != null && _shop.CanAffordAnyUnownedCosmetic();

    public DailyStateSnapshot GetDailySnapshot() => _daily != null ? _daily.GetState() : default;

    public bool ShouldShowDailyAutoPopup()
    {
      if (_daily == null) return false;
      bool clearedFirst = _progression != null && _progression.IsLevelCleared("w1-01");
      return _daily.CanShowAutoPopup(clearedFirst);
    }

    public int ResolveLatestUnlockedChapter(int fallbackChapter = 1)
    {
      if (_progression == null || _progression.LevelIds.Length == 0) return fallbackChapter;
      string[] ids = _progression.LevelIds;
      int idx = Math.Max(0, Math.Min(_progression.UnlockedCount - 1, ids.Length - 1));
      return _progression.GetWorldNumber(ids[idx]);
    }

    public bool HasMultipleChapters()
    {
      if (_progression == null) return false;
      string[] ids = _progression.LevelIds;
      for (int i = 0; i < ids.Length; i++)
      {
        if (_progression.GetWorldNumber(ids[i]) > 1) return true;
      }
      return false;
    }

    public bool IsLevelUnlocked(int zeroBasedIndex) =>
      _progression != null && zeroBasedIndex < _progression.UnlockedCount;

    public bool IsLevelCleared(int zeroBasedIndex, string levelId) =>
      _progression != null && (_progression.IsLevelCleared(levelId) || zeroBasedIndex < _progression.UnlockedCount - 1);
  }
}
