using System;
using GheGame.Game.Economy;
using UnityEngine;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Shared Unity runtime container for EconomyService, ShopService, DailyRewardService,
  /// and Phase 2B store/ad gateway stubs across Boot, MainMenu, Shop, and Gameplay scenes.
  /// </summary>
  public static class EconomyServiceBridge
  {
    private static EconomyService _economy;
    private static ShopService _shop;
    private static DailyRewardService _daily;
    private static OfflineStubGateway _offlineGateway;

    public static EconomyService Economy
    {
      get
      {
        EnsureInitialized();
        return _economy;
      }
    }

    public static ShopService Shop
    {
      get
      {
        EnsureInitialized();
        return _shop;
      }
    }

    public static DailyRewardService Daily
    {
      get
      {
        EnsureInitialized();
        return _daily;
      }
    }

    public static IPurchaseGateway PurchaseGateway
    {
      get
      {
        EnsureInitialized();
        return _offlineGateway;
      }
    }

    public static IRewardedAdGateway RewardedAdGateway
    {
      get
      {
        EnsureInitialized();
        return _offlineGateway;
      }
    }

    public static void ResetAll()
    {
      EnsureInitialized();
      _economy.ResetAll();
    }

    private static void EnsureInitialized()
    {
      if (_economy != null && _shop != null && _daily != null) return;

      TextAsset catalogAsset = Resources.Load<TextAsset>("Economy/shop_catalog");
      TextAsset dailyAsset = Resources.Load<TextAsset>("Economy/daily_rewards_config");
      TextAsset economyAsset = Resources.Load<TextAsset>("Economy/economy_config");

      DailyRewardsConfig dailyCfg = dailyAsset != null
        ? (EconomyJson.Deserialize<DailyRewardsConfig>(dailyAsset.text) ?? DailyRewardService.BuildFallbackConfig())
        : DailyRewardService.BuildFallbackConfig();

      LevelRewardConfig rewardCfg = economyAsset != null
        ? EconomyJson.Deserialize<LevelRewardConfig>(economyAsset.text)
        : null;

      _economy = new EconomyService(new PlayerPrefsEconomyStorage(), Math.Max(1, dailyCfg.maxStreakFreezes), rewardCfg);
      _shop = catalogAsset != null
        ? new ShopService(_economy, catalogAsset.text)
        : new ShopService(_economy, ShopService.BuildFallbackCatalog());
      _daily = new DailyRewardService(_economy, _shop, dailyCfg, new SystemClockProvider());
      _offlineGateway = new OfflineStubGateway();
    }
  }
}
