using System;
using GheGame.Contracts.Economy;
using GheGame.Game.Economy;
using UnityEngine;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Temporary Strangler facade delegating to AppCompositionRoot-bound services.
  /// Will be deleted in Step 10 once all callers receive injected interfaces.
  /// </summary>
  public static class EconomyServiceBridge
  {
    private static IEconomyService _economy;
    private static IShopService _shop;
    private static IDailyRewardService _daily;
    private static OfflineStubGateway _offlineGateway;

    public static void Bind(
      IEconomyService economy,
      IShopService shop,
      IDailyRewardService daily,
      OfflineStubGateway offlineGateway)
    {
      _economy = economy;
      _shop = shop;
      _daily = daily;
      _offlineGateway = offlineGateway;
    }

    public static EconomyService Economy
    {
      get
      {
        EnsureInitialized();
        return _economy as EconomyService;
      }
    }

    public static ShopService Shop
    {
      get
      {
        EnsureInitialized();
        return _shop as ShopService;
      }
    }

    public static DailyRewardService Daily
    {
      get
      {
        EnsureInitialized();
        return _daily as DailyRewardService;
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
      _economy?.ResetAll();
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

      var econ = new EconomyService(new PlayerPrefsEconomyStorage(), Math.Max(1, dailyCfg.maxStreakFreezes), rewardCfg);
      var shop = catalogAsset != null
        ? new ShopService(econ, catalogAsset.text)
        : new ShopService(econ, ShopService.BuildFallbackCatalog());
      _economy = econ;
      _shop = shop;
      _daily = new DailyRewardService(econ, shop, dailyCfg, new SystemClockProvider());
      _offlineGateway = new OfflineStubGateway();
    }
  }
}
