using GheGame.Contracts.Economy;
using UnityEngine;

namespace GheGame.Composition.Providers
{
  /// <summary>Loads economy, shop catalog, and daily rewards JSON text from Resources/Economy.</summary>
  public sealed class ResourcesEconomyConfigProvider : IEconomyConfigProvider
  {
    public string LoadShopCatalogJson()
    {
      TextAsset asset = Resources.Load<TextAsset>("Economy/shop_catalog");
      return asset != null ? asset.text : null;
    }

    public string LoadDailyRewardsConfigJson()
    {
      TextAsset asset = Resources.Load<TextAsset>("Economy/daily_rewards_config");
      return asset != null ? asset.text : null;
    }

    public string LoadEconomyConfigJson()
    {
      TextAsset asset = Resources.Load<TextAsset>("Economy/economy_config");
      return asset != null ? asset.text : null;
    }
  }
}
