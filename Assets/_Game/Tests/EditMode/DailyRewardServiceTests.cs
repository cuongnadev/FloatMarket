using System;
using GheGame.Game.Economy;
using NUnit.Framework;

namespace GheGame.Tests.EditMode
{
  [TestFixture]
  public class DailyRewardServiceTests
  {
    private sealed class StubClock : IClockProvider
    {
      public DateTime LocalNow { get; set; }
      public DateTime UtcNow => DateTime.SpecifyKind(LocalNow, DateTimeKind.Utc);
    }

    private EconomyService _economy;
    private ShopService _shop;
    private StubClock _clock;
    private DailyRewardService _daily;

    [SetUp]
    public void SetUp()
    {
      _economy = new EconomyService(new InMemoryEconomyStorage(), maxStreakFreezes: 3);
      _shop = new ShopService(_economy, ShopService.BuildFallbackCatalog());
      _clock = new StubClock { LocalNow = new DateTime(2026, 6, 1, 9, 0, 0) }; // Monday
      _daily = new DailyRewardService(_economy, _shop, DailyRewardService.BuildFallbackConfig(), _clock);
    }

    [Test]
    public void ClaimToday_IncrementsStreak_AndBlocksSecondClaimSameDay()
    {
      DailyStateSnapshot initial = _daily.GetState();
      Assert.AreEqual(DailyRewardStatus.ReadyDayOne, initial.Status);
      Assert.IsTrue(initial.CanClaim);

      DailyClaimResult claim1 = _daily.ClaimToday();
      Assert.IsTrue(claim1.Success);
      Assert.Greater(claim1.CoinsGranted, 0);
      Assert.AreEqual(1, claim1.CurrentStreakAfter);

      DailyStateSnapshot after = _daily.GetState();
      Assert.AreEqual(DailyRewardStatus.ClaimedToday, after.Status);
      Assert.IsFalse(after.CanClaim);

      DailyClaimResult second = _daily.ClaimToday();
      Assert.IsFalse(second.Success);
    }

    [Test]
    public void NextDayClaim_AdvancesConsecutiveStreak()
    {
      Assert.IsTrue(_daily.ClaimToday().Success);
      _clock.LocalNow = _clock.LocalNow.AddDays(1);

      DailyStateSnapshot day2 = _daily.GetState();
      Assert.AreEqual(DailyRewardStatus.ReadyNextDay, day2.Status);

      DailyClaimResult claim2 = _daily.ClaimToday();
      Assert.IsTrue(claim2.Success);
      Assert.AreEqual(2, claim2.CurrentStreakAfter);
    }

    [Test]
    public void MissedOneDay_WithFreeze_AutoProtectsStreak()
    {
      _economy.AddStreakFreezes(1, out _, out _);
      Assert.IsTrue(_daily.ClaimToday().Success);

      _clock.LocalNow = _clock.LocalNow.AddDays(2);
      DailyStateSnapshot state = _daily.GetState();
      Assert.AreEqual(DailyRewardStatus.AutoProtectedByFreeze, state.Status);
      Assert.IsTrue(state.CanClaim);
    }

    [Test]
    public void ClockRollback_TriggersTamperDetection()
    {
      Assert.IsTrue(_daily.ClaimToday().Success);
      _daily.TouchClockHighWaterMark();

      _clock.LocalNow = _clock.LocalNow.AddDays(-2);
      DailyStateSnapshot state = _daily.GetState();
      Assert.AreEqual(DailyRewardStatus.ClockTampered, state.Status);
      Assert.IsFalse(state.CanClaim);
    }
  }
}
