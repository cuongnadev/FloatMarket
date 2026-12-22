using GheGame.Game.Economy;
using NUnit.Framework;

namespace GheGame.Tests.EditMode
{
  [TestFixture]
  public class ShopServiceTests
  {
    private EconomyService _economy;
    private ShopService _shop;

    [SetUp]
    public void SetUp()
    {
      _economy = new EconomyService(new InMemoryEconomyStorage(), maxStreakFreezes: 3);
      _shop = new ShopService(_economy, ShopService.BuildFallbackCatalog());
    }

    [Test]
    public void TryPurchase_Cosmetic_ChecksFunds_AutoEquips_AndPreventsDuplicate()
    {
      PurchaseResult poor = _shop.TryPurchase("river_sunset");
      Assert.AreEqual(PurchaseStatus.InsufficientCoins, poor.Status);
      Assert.AreEqual(450, poor.MissingCoins);

      _economy.AddCoins(500);
      Assert.IsTrue(_shop.CanAffordAnyUnownedCosmetic());

      PurchaseResult bought = _shop.TryPurchase("river_sunset", autoEquipCosmetic: true);
      Assert.AreEqual(PurchaseStatus.Success, bought.Status);
      Assert.AreEqual(50, _economy.Coins);
      Assert.IsTrue(_shop.IsEquipped("river_sunset"));

      PurchaseResult dup = _shop.TryPurchase("river_sunset");
      Assert.AreEqual(PurchaseStatus.AlreadyOwned, dup.Status);
    }

    [Test]
    public void TryPurchase_Consumable_EnforcesMaxStack()
    {
      _economy.AddCoins(1000);
      for (int i = 0; i < 3; i++)
      {
        PurchaseResult ok = _shop.TryPurchase(EconomyDefaults.StreakFreezeItemId);
        Assert.AreEqual(PurchaseStatus.Success, ok.Status);
      }

      PurchaseResult full = _shop.TryPurchase(EconomyDefaults.StreakFreezeItemId);
      Assert.AreEqual(PurchaseStatus.StackFull, full.Status);
      Assert.AreEqual(3, _economy.StreakFreezes);
    }

    [Test]
    public void GetEquippedSpecs_AlwaysReturnsNonNullFallback()
    {
      Assert.IsNotNull(_shop.GetEquippedRiverTheme());
      Assert.IsNotNull(_shop.GetEquippedBoatSkin());
      Assert.IsNotNull(_shop.GetEquippedBoatProp());
      Assert.IsNotNull(_shop.GetEquippedWakeVfx());
    }
  }
}
