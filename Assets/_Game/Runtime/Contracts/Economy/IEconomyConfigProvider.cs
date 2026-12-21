namespace GheGame.Contracts.Economy
{
  /// <summary>Loads raw economy, shop catalog, and daily rewards JSON configuration text.</summary>
  public interface IEconomyConfigProvider
  {
    string LoadShopCatalogJson();
    string LoadDailyRewardsConfigJson();
    string LoadEconomyConfigJson();
  }
}
