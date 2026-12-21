using System;
using GheGame.Game.Economy;
using NUnit.Framework;

namespace GheGame.Tests.EditMode
{
  [TestFixture]
  public class EconomyServiceTests
  {
    private InMemoryEconomyStorage _storage;
    private EconomyService _economy;

    [SetUp]
    public void SetUp()
    {
      _storage = new InMemoryEconomyStorage();
      _economy = new EconomyService(_storage, maxStreakFreezes: 3);
    }

    [Test]
    public void Defaults_AreOwnedAndEquipped()
    {
      Assert.AreEqual(0, _economy.Coins);
      Assert.IsTrue(_economy.IsOwned(EconomyDefaults.RiverDefaultId));
      Assert.IsTrue(_economy.IsOwned(EconomyDefaults.BoatDefaultId));
      Assert.IsTrue(_economy.IsOwned(EconomyDefaults.PropDefaultId));
      Assert.IsTrue(_economy.IsOwned(EconomyDefaults.VfxDefaultId));
      Assert.AreEqual(EconomyDefaults.RiverDefaultId, _economy.EquippedRiverTheme);
    }

    [Test]
    public void AddAndSpendCoins_FiresBalanceEvent_AndBlocksOverdraft()
    {
      int lastReported = -1;
      _economy.OnBalanceChanged += b => lastReported = b;

      _economy.AddCoins(150);
      Assert.AreEqual(150, _economy.Coins);
      Assert.AreEqual(150, lastReported);

      Assert.IsFalse(_economy.TrySpendCoins(200));
      Assert.AreEqual(150, _economy.Coins);

      Assert.IsTrue(_economy.TrySpendCoins(60));
      Assert.AreEqual(90, _economy.Coins);
      Assert.AreEqual(90, lastReported);
    }

    [Test]
    public void GrantLevelWinCoins_FirstClear_NoHint_AndReplayCap()
    {
      DateTime day = new DateTime(2026, 6, 1, 10, 0, 0);

      LevelCoinRewardResult first = _economy.GrantLevelWinCoins("w1-04", levelIndexZeroBased: 3, usedHintInAttempt: false, localNow: day);
      Assert.AreEqual(40, first.FirstClearCoins);
      Assert.AreEqual(15, first.NoHintBonusCoins);
      Assert.AreEqual(55, first.TotalCoins);

      for (int i = 0; i < EconomyService.DailyReplayRewardCap; i++)
      {
        LevelCoinRewardResult rep = _economy.GrantLevelWinCoins("w1-04", levelIndexZeroBased: 3, usedHintInAttempt: true, localNow: day);
        Assert.AreEqual(EconomyService.ReplayRewardCoins, rep.ReplayCoins);
        Assert.IsFalse(rep.HitReplayCap);
      }

      LevelCoinRewardResult capped = _economy.GrantLevelWinCoins("w1-04", levelIndexZeroBased: 3, usedHintInAttempt: true, localNow: day);
      Assert.AreEqual(0, capped.ReplayCoins);
      Assert.IsTrue(capped.HitReplayCap);
    }

    [Test]
    public void EquipAndReset_RestoresDefaultsAndPersists()
    {
      int loadoutEvents = 0;
      _economy.OnLoadoutChanged += () => loadoutEvents++;

      Assert.IsFalse(_economy.TryEquip(ShopCategories.RiverTheme, "river_sunset"));
      Assert.IsTrue(_economy.GrantItem("river_sunset"));
      Assert.IsTrue(_economy.TryEquip(ShopCategories.RiverTheme, "river_sunset"));
      Assert.AreEqual("river_sunset", _economy.EquippedRiverTheme);
      Assert.AreEqual(1, loadoutEvents);

      _economy.AddCoins(300);
      _economy.ResetAll();
      Assert.AreEqual(0, _economy.Coins);
      Assert.AreEqual(EconomyDefaults.RiverDefaultId, _economy.EquippedRiverTheme);
      Assert.AreEqual(2, loadoutEvents);
    }
  }
}
