using System;
using System.IO;
using GheGame.Game.Economy;
using NUnit.Framework;

namespace GheGame.Tests.Economy
{
  [TestFixture]
  public class EconomyShopTests
  {
    private string _shopJson;

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
      string path = FindRepoFile("Assets/_Game/Resources/Economy/shop_catalog.json");
      Assert.That(File.Exists(path), Is.True, "shop_catalog.json must exist at " + path);
      _shopJson = File.ReadAllText(path);
    }

    private (EconomyService eco, ShopService shop, InMemoryEconomyStorage storage) CreateServices()
    {
      var storage = new InMemoryEconomyStorage();
      var eco = new EconomyService(storage, maxStreakFreezes: 3);
      var shop = new ShopService(eco, _shopJson);
      return (eco, shop, storage);
    }

    [Test]
    public void CatalogJson_LoadsAll18Items_WithZeroHints()
    {
      var (_, shop, _) = CreateServices();
      Assert.That(shop.AllItems.Count, Is.EqualTo(18));
      Assert.That(shop.GetItemsByTab(ShopTabs.RiverTheme).Count, Is.EqualTo(4));
      Assert.That(shop.GetItemsByTab(ShopTabs.BoatSkin).Count, Is.EqualTo(4));
      Assert.That(shop.GetItemsByTab(ShopTabs.BoatProp).Count, Is.EqualTo(5));
      Assert.That(shop.GetItemsByTab(ShopTabs.VfxAndPerk).Count, Is.EqualTo(5));

      foreach (ShopItemDef item in shop.AllItems)
      {
        Assert.That(item.id, Does.Not.Contain("hint").IgnoreCase);
        Assert.That(item.category, Does.Not.Contain("hint").IgnoreCase);
      }
    }

    [Test]
    public void FreshSave_DefaultsAreOwnedAndEquipped()
    {
      var (eco, shop, _) = CreateServices();
      Assert.That(eco.Coins, Is.EqualTo(0));
      Assert.That(eco.StreakFreezes, Is.EqualTo(0));

      Assert.That(eco.IsOwned(EconomyDefaults.RiverDefaultId), Is.True);
      Assert.That(eco.IsOwned(EconomyDefaults.BoatDefaultId), Is.True);
      Assert.That(eco.IsOwned(EconomyDefaults.PropDefaultId), Is.True);
      Assert.That(eco.IsOwned(EconomyDefaults.VfxDefaultId), Is.True);

      Assert.That(shop.IsEquipped(EconomyDefaults.RiverDefaultId), Is.True);
      Assert.That(shop.IsEquipped(EconomyDefaults.BoatDefaultId), Is.True);
      Assert.That(shop.IsEquipped(EconomyDefaults.PropDefaultId), Is.True);
      Assert.That(shop.IsEquipped(EconomyDefaults.VfxDefaultId), Is.True);
    }

    [Test]
    public void LevelWinCoins_FirstClearTiers_Pay40_60_80()
    {
      var (eco, _, _) = CreateServices();
      var now = new DateTime(2026, 6, 10, 9, 0, 0);

      LevelCoinRewardResult r1 = eco.GrantLevelWinCoins("w1-01", 0, usedHintInAttempt: false, now);
      Assert.That(r1.FirstClearCoins, Is.EqualTo(40));
      Assert.That(r1.NoHintBonusCoins, Is.EqualTo(0)); // 1-1..1-3 are free-hint levels

      LevelCoinRewardResult r5 = eco.GrantLevelWinCoins("w1-05", 4, usedHintInAttempt: true, now);
      Assert.That(r5.FirstClearCoins, Is.EqualTo(40));
      Assert.That(r5.NoHintBonusCoins, Is.EqualTo(0));

      LevelCoinRewardResult r6 = eco.GrantLevelWinCoins("w1-06", 5, usedHintInAttempt: true, now);
      Assert.That(r6.FirstClearCoins, Is.EqualTo(60));

      LevelCoinRewardResult r12 = eco.GrantLevelWinCoins("w1-12", 11, usedHintInAttempt: true, now);
      Assert.That(r12.FirstClearCoins, Is.EqualTo(60));

      LevelCoinRewardResult r13 = eco.GrantLevelWinCoins("w1-13", 12, usedHintInAttempt: true, now);
      Assert.That(r13.FirstClearCoins, Is.EqualTo(80));

      Assert.That(eco.Coins, Is.EqualTo(40 + 40 + 60 + 60 + 80));
    }

    [Test]
    public void LevelWinCoins_NoHintMastery_GrantedOnceFromLevel4Onward()
    {
      var (eco, _, _) = CreateServices();
      var now = new DateTime(2026, 6, 10, 9, 0, 0);

      // Clear w1-04 (index 3) first time WITH hint -> +40, no mastery yet
      LevelCoinRewardResult firstWithHint = eco.GrantLevelWinCoins("w1-04", 3, usedHintInAttempt: true, now);
      Assert.That(firstWithHint.FirstClearCoins, Is.EqualTo(40));
      Assert.That(firstWithHint.NoHintBonusCoins, Is.EqualTo(0));

      // Replay w1-04 WITHOUT hint -> +5 replay + +15 mastery = +20
      LevelCoinRewardResult replayClean = eco.GrantLevelWinCoins("w1-04", 3, usedHintInAttempt: false, now);
      Assert.That(replayClean.FirstClearCoins, Is.EqualTo(0));
      Assert.That(replayClean.ReplayCoins, Is.EqualTo(5));
      Assert.That(replayClean.NoHintBonusCoins, Is.EqualTo(15));

      // Replay w1-04 WITHOUT hint again -> mastery cannot be farmed twice
      LevelCoinRewardResult replayCleanAgain = eco.GrantLevelWinCoins("w1-04", 3, usedHintInAttempt: false, now);
      Assert.That(replayCleanAgain.NoHintBonusCoins, Is.EqualTo(0));
      Assert.That(replayCleanAgain.ReplayCoins, Is.EqualTo(5));
    }

    [Test]
    public void LevelWinCoins_ReplayCap_LimitsTo5PerDayAndResetsNextDay()
    {
      var (eco, _, _) = CreateServices();
      var day1 = new DateTime(2026, 6, 10, 14, 0, 0);
      eco.GrantLevelWinCoins("w1-01", 0, false, day1); // 40 first clear

      for (int i = 0; i < 5; i++)
      {
        LevelCoinRewardResult r = eco.GrantLevelWinCoins("w1-01", 0, false, day1.AddMinutes(i + 1));
        Assert.That(r.ReplayCoins, Is.EqualTo(5));
        Assert.That(r.HitReplayCap, Is.False);
      }

      // 6th replay same day -> capped at 0
      LevelCoinRewardResult capped = eco.GrantLevelWinCoins("w1-01", 0, false, day1.AddHours(2));
      Assert.That(capped.ReplayCoins, Is.EqualTo(0));
      Assert.That(capped.HitReplayCap, Is.True);
      Assert.That(eco.Coins, Is.EqualTo(40 + 25));

      // Next day -> resets
      LevelCoinRewardResult nextDay = eco.GrantLevelWinCoins("w1-01", 0, false, day1.AddDays(1));
      Assert.That(nextDay.ReplayCoins, Is.EqualTo(5));
      Assert.That(nextDay.HitReplayCap, Is.False);
    }

    [Test]
    public void PurchaseCosmetic_DeductsCoins_OwnsAndAutoEquips()
    {
      var (eco, shop, _) = CreateServices();
      eco.AddCoins(500);

      PurchaseResult res = shop.TryPurchase("river_sunset");
      Assert.That(res.Status, Is.EqualTo(PurchaseStatus.Success));
      Assert.That(res.CoinsSpent, Is.EqualTo(450));
      Assert.That(eco.Coins, Is.EqualTo(50));
      Assert.That(eco.IsOwned("river_sunset"), Is.True);
      Assert.That(eco.EquippedRiverTheme, Is.EqualTo("river_sunset"));
      Assert.That(shop.GetEquippedRiverTheme().highDeepHex, Is.EqualTo("#59206B"));
    }

    [Test]
    public void PurchaseCosmetic_WhenInsufficientCoins_FailsWithoutDeducting()
    {
      var (eco, shop, _) = CreateServices();
      eco.AddCoins(200);

      PurchaseResult res = shop.TryPurchase("river_sunset"); // price 450
      Assert.That(res.Status, Is.EqualTo(PurchaseStatus.InsufficientCoins));
      Assert.That(res.MissingCoins, Is.EqualTo(250));
      Assert.That(eco.Coins, Is.EqualTo(200));
      Assert.That(eco.IsOwned("river_sunset"), Is.False);
    }

    [Test]
    public void PurchaseCosmetic_WhenAlreadyOwned_FailsWithoutDeducting()
    {
      var (eco, shop, _) = CreateServices();
      eco.AddCoins(1000);
      Assert.That(shop.TryPurchase("vfx_jade").Status, Is.EqualTo(PurchaseStatus.Success));

      int coinsAfterFirst = eco.Coins;
      PurchaseResult dup = shop.TryPurchase("vfx_jade");
      Assert.That(dup.Status, Is.EqualTo(PurchaseStatus.AlreadyOwned));
      Assert.That(eco.Coins, Is.EqualTo(coinsAfterFirst));
    }

    [Test]
    public void PurchaseUnknownItem_ReturnsItemNotFound()
    {
      var (eco, shop, _) = CreateServices();
      eco.AddCoins(999);
      PurchaseResult res = shop.TryPurchase("nonexistent_item");
      Assert.That(res.Status, Is.EqualTo(PurchaseStatus.ItemNotFound));
      Assert.That(eco.Coins, Is.EqualTo(999));
    }

    [Test]
    public void PurchaseStreakFreeze_CapsAt3AndRejects4th()
    {
      var (eco, shop, _) = CreateServices();
      eco.AddCoins(500);

      for (int i = 1; i <= 3; i++)
      {
        PurchaseResult r = shop.TryPurchase(EconomyDefaults.StreakFreezeItemId);
        Assert.That(r.Status, Is.EqualTo(PurchaseStatus.Success));
        Assert.That(eco.StreakFreezes, Is.EqualTo(i));
      }

      int coinsBeforeFourth = eco.Coins;
      PurchaseResult fourth = shop.TryPurchase(EconomyDefaults.StreakFreezeItemId);
      Assert.That(fourth.Status, Is.EqualTo(PurchaseStatus.StackFull));
      Assert.That(eco.StreakFreezes, Is.EqualTo(3));
      Assert.That(eco.Coins, Is.EqualTo(coinsBeforeFourth));
    }

    [Test]
    public void TryEquip_OnlyAllowsOwnedCosmetics()
    {
      var (eco, shop, _) = CreateServices();
      Assert.That(shop.TryEquip("boat_pastel"), Is.False);
      Assert.That(eco.EquippedBoatSkin, Is.EqualTo(EconomyDefaults.BoatDefaultId));

      eco.AddCoins(400);
      shop.TryPurchase("boat_pastel");
      Assert.That(eco.EquippedBoatSkin, Is.EqualTo("boat_pastel"));

      Assert.That(shop.TryEquip(EconomyDefaults.BoatDefaultId), Is.True);
      Assert.That(eco.EquippedBoatSkin, Is.EqualTo(EconomyDefaults.BoatDefaultId));
    }

    [Test]
    public void CanAffordAnyUnownedCosmetic_TracksPurchaseEligibility()
    {
      var (eco, shop, _) = CreateServices();
      Assert.That(shop.CanAffordAnyUnownedCosmetic(), Is.False);

      eco.AddCoins(249);
      Assert.That(shop.CanAffordAnyUnownedCosmetic(), Is.False); // cheapest cosmetic is vfx_jade at 250

      eco.AddCoins(1);
      Assert.That(shop.CanAffordAnyUnownedCosmetic(), Is.True);
    }

    [Test]
    public void SaveAndReload_PersistsCoinsOwnedItemsAndLoadout()
    {
      var storage = new InMemoryEconomyStorage();
      var eco1 = new EconomyService(storage);
      var shop1 = new ShopService(eco1, _shopJson);
      eco1.AddCoins(1000);
      shop1.TryPurchase("prop_lantern");
      shop1.TryPurchase(EconomyDefaults.StreakFreezeItemId);

      // Simulate restart using same storage
      var eco2 = new EconomyService(storage);
      var shop2 = new ShopService(eco2, _shopJson);
      Assert.That(eco2.Coins, Is.EqualTo(250));
      Assert.That(eco2.StreakFreezes, Is.EqualTo(1));
      Assert.That(eco2.IsOwned("prop_lantern"), Is.True);
      Assert.That(shop2.IsEquipped("prop_lantern"), Is.True);
    }

    [Test]
    public void ResetAll_WipesCoinsPurchasesLoadoutAndDaily()
    {
      var storage = new InMemoryEconomyStorage();
      var eco = new EconomyService(storage);
      var shop = new ShopService(eco, _shopJson);
      eco.AddCoins(1500);
      shop.TryPurchase("river_sunset");
      shop.TryPurchase("boat_lacquer");
      shop.TryPurchase(EconomyDefaults.StreakFreezeItemId);
      eco.Data.dailyTotalLogins = 12;
      eco.Save();

      eco.ResetAll();

      Assert.That(eco.Coins, Is.EqualTo(0));
      Assert.That(eco.StreakFreezes, Is.EqualTo(0));
      Assert.That(eco.IsOwned("river_sunset"), Is.False);
      Assert.That(eco.IsOwned("boat_lacquer"), Is.False);
      Assert.That(eco.EquippedRiverTheme, Is.EqualTo(EconomyDefaults.RiverDefaultId));
      Assert.That(eco.EquippedBoatSkin, Is.EqualTo(EconomyDefaults.BoatDefaultId));
      Assert.That(eco.Data.dailyTotalLogins, Is.EqualTo(0));

      var reloaded = new EconomyService(storage);
      Assert.That(reloaded.Coins, Is.EqualTo(0));
      Assert.That(reloaded.IsOwned("river_sunset"), Is.False);
    }

    [Test]
    public void OfflineGateway_ReturnsNotAvailableOffline()
    {
      var gw = new OfflineStubGateway();
      Assert.That(gw.IsAvailable, Is.False);
      Assert.That(gw.IsAdReady, Is.False);

      PurchaseGatewayResult iapRes = default;
      gw.PurchaseProduct("pack_1", r => iapRes = r);
      Assert.That(iapRes.Status, Is.EqualTo(GatewayResultStatus.NotAvailableOffline));

      bool adReward = true;
      gw.ShowRewardedAd("daily_2x", r => adReward = r);
      Assert.That(adReward, Is.False);
    }

    public static string FindRepoFile(string relPath)
    {
      string dir = TestContext.CurrentContext.TestDirectory;
      for (int i = 0; i < 8; i++)
      {
        string candidate = Path.Combine(dir, relPath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(candidate)) return candidate;
        DirectoryInfo parent = Directory.GetParent(dir);
        if (parent == null) break;
        dir = parent.FullName;
      }
      return relPath;
    }
  }
}
