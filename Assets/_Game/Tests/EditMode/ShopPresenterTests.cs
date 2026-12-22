#if UNITY_5_3_OR_NEWER
using GheGame.Game.Economy;
using GheGame.Game.Shop;
using NUnit.Framework;

namespace GheGame.Tests.EditMode
{
  [TestFixture]
  public class ShopPresenterTests
  {
    [Test]
    public void SelectPreview_And_PurchaseEquip_UpdatesState()
    {
      var economy = new EconomyService(new InMemoryEconomyStorage(), 3);
      economy.AddCoins(10000);
      var shop = new ShopService(economy, ShopService.BuildFallbackCatalog());
      var presenter = new ShopPresenter(economy, shop);

      var rivers = presenter.GetItemsForTab(ShopCategories.RiverTheme);
      Assert.Greater(rivers.Count, 0);

      ShopItemDef candidate = null;
      for (int i = 0; i < rivers.Count; i++)
      {
        if (!presenter.IsOwned(rivers[i].id))
        {
          candidate = rivers[i];
          break;
        }
      }

      if (candidate != null)
      {
        presenter.SelectPreview(candidate);
        Assert.AreEqual(candidate.id, presenter.PreviewRiverId);
        Assert.AreEqual(candidate.id, presenter.SelectedPreviewCardId);

        PurchaseResult res = presenter.TryPurchase(candidate.id, autoEquipCosmetic: true);
        Assert.AreEqual(PurchaseStatus.Success, res.Status);
        Assert.IsTrue(presenter.IsOwned(candidate.id));
        Assert.AreEqual(candidate.id, economy.EquippedRiverTheme);
      }

      presenter.ResetPreviewToEquipped();
      Assert.AreEqual(economy.EquippedRiverTheme, presenter.PreviewRiverId);
      Assert.AreEqual(string.Empty, presenter.SelectedPreviewCardId);
    }
  }
}
#endif
