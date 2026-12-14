using System;
using System.IO;
using GheGame.Game.Economy;
using NUnit.Framework;

namespace GheGame.Tests.Economy
{
  [TestFixture]
  public class DailyRewardTests
  {
    private sealed class FakeClock : IClockProvider
    {
      public DateTime LocalNow { get; set; }
      public DateTime UtcNow => LocalNow.ToUniversalTime();

      public FakeClock(DateTime initialLocal)
      {
        LocalNow = DateTime.SpecifyKind(initialLocal, DateTimeKind.Unspecified);
      }

      public void AdvanceDays(int days, int extraHours = 0)
      {
        LocalNow = LocalNow.AddDays(days).AddHours(extraHours);
      }
    }

    private string _shopJson;
    private string _dailyJson;

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
      _shopJson = File.ReadAllText(EconomyShopTests.FindRepoFile("Assets/_Game/Resources/Economy/shop_catalog.json"));
      _dailyJson = File.ReadAllText(EconomyShopTests.FindRepoFile("Assets/_Game/Resources/Economy/daily_rewards_config.json"));
    }

    private (EconomyService eco, ShopService shop, DailyRewardService daily, FakeClock clock, InMemoryEconomyStorage storage)
      CreateStack(DateTime? startLocal = null)
    {
      var storage = new InMemoryEconomyStorage();
      var eco = new EconomyService(storage, maxStreakFreezes: 3);
      var shop = new ShopService(eco, _shopJson);
      // 2026-06-01 is Monday
      var clock = new FakeClock(startLocal ?? new DateTime(2026, 6, 1, 9, 0, 0));
      var daily = new DailyRewardService(eco, shop, _dailyJson, clock);
      return (eco, shop, daily, clock, storage);
    }

    [Test]
    public void DailyConfig_Has7Days_ZeroHintRewards()
    {
      var (_, _, daily, _, _) = CreateStack();
      Assert.That(daily.Config.days.Count, Is.EqualTo(7));
      foreach (DailyRewardDayDef d in daily.Config.days)
      {
        Assert.That(d.rewardItemId ?? string.Empty, Does.Not.Contain("hint").IgnoreCase);
      }
    }

    [Test]
    public void ConsecutiveMonToSun_Week1_GrantsExpectedCoinsFreezeLotus_ThenResetsNextMonday()
    {
      var (eco, shop, daily, clock, _) = CreateStack(new DateTime(2026, 6, 1, 9, 0, 0)); // Monday
      int[] expectedCoins = { 60, 80, 100, 120, 120, 160, 250 };

      for (int day = 0; day < 7; day++)
      {
        DailyStateSnapshot s = daily.GetState();
        Assert.That(s.CanClaim, Is.True);
        Assert.That(s.DisplayDayIndex, Is.EqualTo(day));
        Assert.That(s.TodayDayIndex, Is.EqualTo(day));
        Assert.That(s.WeekStartDate, Is.EqualTo(new DateTime(2026, 6, 1)));
        Assert.That(s.WeekEndDate, Is.EqualTo(new DateTime(2026, 6, 7)));

        DailyClaimResult res = daily.ClaimToday();
        Assert.That(res.Success, Is.True);
        Assert.That(res.ClaimedDayIndex, Is.EqualTo(day));
        Assert.That(res.CoinsGranted, Is.EqualTo(expectedCoins[day]));

        if (day == 4) // Friday
        {
          Assert.That(res.FreezesGranted, Is.EqualTo(1));
          Assert.That(eco.StreakFreezes, Is.EqualTo(1));
        }

        if (day == 6) // Sunday
        {
          Assert.That(res.ItemGrantedId, Is.EqualTo(EconomyDefaults.LotusPropItemId));
          Assert.That(eco.IsOwned(EconomyDefaults.LotusPropItemId), Is.True);
          Assert.That(shop.IsEquipped(EconomyDefaults.LotusPropItemId), Is.True);
        }

        if (day < 6) clock.AdvanceDays(1);
      }

      // Sunday evening still shows Week 1 (Jun 1 - Jun 7) with all 7 slots claimed
      var slots = new DailySlotSnapshot[7];
      daily.GetWeekSlots(slots);
      for (int i = 0; i < 7; i++)
      {
        Assert.That(slots[i].VisualState, Is.EqualTo(DailySlotVisualState.Claimed));
      }
      Assert.That(eco.Coins, Is.EqualTo(890));
      Assert.That(eco.Data.dailyTotalLogins, Is.EqualTo(7));

      // Advance to Monday June 8 -> automatically rolls over to Week 2!
      clock.AdvanceDays(1);
      DailyStateSnapshot week2Mon = daily.GetState();
      Assert.That(week2Mon.WeekNumber, Is.EqualTo(2));
      Assert.That(week2Mon.WeekStartDate, Is.EqualTo(new DateTime(2026, 6, 8)));
      Assert.That(week2Mon.WeekEndDate, Is.EqualTo(new DateTime(2026, 6, 14)));
      Assert.That(week2Mon.TodayDayIndex, Is.EqualTo(0));
      Assert.That(week2Mon.WeeklyClaimedMask, Is.EqualTo(0));
      Assert.That(week2Mon.CanClaim, Is.True);
    }

    [Test]
    public void MidWeekJoin_Wednesday_MarksMonTuePastAndWedToday()
    {
      // 2026-06-03 is Wednesday
      var (_, _, daily, _, _) = CreateStack(new DateTime(2026, 6, 3, 14, 0, 0));
      DailyStateSnapshot s = daily.GetState();
      Assert.That(s.WeekStartDate, Is.EqualTo(new DateTime(2026, 6, 1)));
      Assert.That(s.TodayDayIndex, Is.EqualTo(2));
      Assert.That(s.DisplayDayIndex, Is.EqualTo(2));
      Assert.That(s.CanClaim, Is.True);

      var slots = new DailySlotSnapshot[7];
      daily.GetWeekSlots(slots);
      Assert.That(slots[0].LocalDate, Is.EqualTo(new DateTime(2026, 6, 1)));
      Assert.That(slots[0].VisualState, Is.EqualTo(DailySlotVisualState.PastBeforeJoin));
      Assert.That(slots[1].VisualState, Is.EqualTo(DailySlotVisualState.PastBeforeJoin));
      Assert.That(slots[2].VisualState, Is.EqualTo(DailySlotVisualState.Today));
      Assert.That(slots[3].VisualState, Is.EqualTo(DailySlotVisualState.Upcoming));
      Assert.That(slots[6].VisualState, Is.EqualTo(DailySlotVisualState.Upcoming));

      DailyClaimResult claimWed = daily.ClaimToday();
      Assert.That(claimWed.Success, Is.True);
      Assert.That(claimWed.ClaimedDayIndex, Is.EqualTo(2)); // Wednesday -> 100 Coins
      Assert.That(claimWed.CoinsGranted, Is.EqualTo(100));
    }

    [Test]
    public void ClaimTwiceSameDay_IsBlockedAndReportsPositiveCountdown()
    {
      var (_, _, daily, clock, _) = CreateStack(new DateTime(2026, 6, 1, 10, 0, 0));
      Assert.That(daily.ClaimToday().Success, Is.True);

      clock.LocalNow = clock.LocalNow.AddHours(3); // Still June 1
      DailyStateSnapshot snap = daily.GetState();
      Assert.That(snap.Status, Is.EqualTo(DailyRewardStatus.ClaimedToday));
      Assert.That(snap.CanClaim, Is.False);
      Assert.That(snap.TimeUntilNextClaim.TotalHours, Is.InRange(10.5, 11.5));

      DailyClaimResult second = daily.ClaimToday();
      Assert.That(second.Success, Is.False);
    }

    [Test]
    public void Week2Sunday_Grants400CoinsAnd1Freeze_WeeklyRecurrence()
    {
      var (eco, _, daily, clock, _) = CreateStack(new DateTime(2026, 6, 1, 9, 0, 0));
      // Complete Week 1 (Jun 1..Jun 7)
      for (int i = 0; i < 7; i++)
      {
        Assert.That(daily.ClaimToday().Success, Is.True);
        clock.AdvanceDays(1);
      }

      int coinsAfterWeek1 = eco.Coins;
      int freezesAfterWeek1 = eco.StreakFreezes;

      // Complete Week 2 Mon..Sat (Jun 8..Jun 13 -> Fri grants +1 Freeze)
      for (int i = 0; i < 6; i++)
      {
        Assert.That(daily.ClaimToday().Success, Is.True);
        clock.AdvanceDays(1);
      }

      int freezesBeforeSunday = eco.StreakFreezes;
      Assert.That(freezesBeforeSunday, Is.EqualTo(freezesAfterWeek1 + 1));

      DailyClaimResult week2Sunday = daily.ClaimToday();
      Assert.That(week2Sunday.Success, Is.True);
      Assert.That(week2Sunday.ClaimedDayIndex, Is.EqualTo(6));
      Assert.That(week2Sunday.CoinsGranted, Is.EqualTo(400));
      Assert.That(week2Sunday.FreezesGranted, Is.EqualTo(1));
      Assert.That(string.IsNullOrEmpty(week2Sunday.ItemGrantedId), Is.True);
      Assert.That(eco.StreakFreezes, Is.EqualTo(freezesBeforeSunday + 1));
      Assert.That(eco.Coins, Is.GreaterThan(coinsAfterWeek1));

      // Week 3 Sunday repeats 400 Coins + 1 Freeze again!
      for (int i = 0; i < 7; i++)
      {
        clock.AdvanceDays(1);
        Assert.That(daily.ClaimToday().Success, Is.True);
      }
      DailyStateSnapshot sun3 = daily.GetState();
      Assert.That(sun3.WeekNumber, Is.EqualTo(3));
      Assert.That(sun3.TodayDayIndex, Is.EqualTo(6));
    }

    [Test]
    public void MissedWeek1Sunday_StillUnlocksLotusInWeek2Sunday()
    {
      var (eco, shop, daily, clock, _) = CreateStack(new DateTime(2026, 6, 1, 9, 0, 0));
      // Claim Mon..Sat in Week 1, skip Sunday Jun 7
      for (int i = 0; i < 6; i++)
      {
        Assert.That(daily.ClaimToday().Success, Is.True);
        clock.AdvanceDays(1);
      }
      Assert.That(eco.IsOwned(EconomyDefaults.LotusPropItemId), Is.False);

      // Loop advanced clock 6 times (to Sunday Jun 7), so +7 days lands cleanly on Week 2 Sunday (Jun 14)
      clock.AdvanceDays(7);
      Assert.That(clock.LocalNow.DayOfWeek, Is.EqualTo(DayOfWeek.Sunday));
      DailyClaimResult sun2 = daily.ClaimToday();
      Assert.That(sun2.Success, Is.True);
      Assert.That(sun2.ItemGrantedId, Is.EqualTo(EconomyDefaults.LotusPropItemId));
      Assert.That(eco.IsOwned(EconomyDefaults.LotusPropItemId), Is.True);
      Assert.That(shop.IsEquipped(EconomyDefaults.LotusPropItemId), Is.True);
    }

    [Test]
    public void Day7Week1_WhenLotusAlreadyBoughtInShop_ConvertsTo400CoinsAndFreeze()
    {
      var (eco, shop, daily, clock, _) = CreateStack();
      eco.AddCoins(500);
      Assert.That(shop.TryPurchase(EconomyDefaults.LotusPropItemId).Status, Is.EqualTo(PurchaseStatus.Success));
      Assert.That(eco.IsOwned(EconomyDefaults.LotusPropItemId), Is.True);

      for (int d = 0; d < 6; d++)
      {
        Assert.That(daily.ClaimToday().Success, Is.True);
        clock.AdvanceDays(1);
      }

      DailyClaimResult day7 = daily.ClaimToday();
      Assert.That(day7.Success, Is.True);
      Assert.That(day7.ConvertedDuplicateItem, Is.True);
      Assert.That(day7.CoinsGranted, Is.EqualTo(400));
      Assert.That(day7.FreezesGranted, Is.EqualTo(1));
    }

    [Test]
    public void Day5FreezeOverflow_WhenBagFullAt3_Grants50FallbackCoins()
    {
      var (eco, shop, daily, clock, _) = CreateStack();
      eco.AddCoins(300);
      shop.TryPurchase(EconomyDefaults.StreakFreezeItemId);
      shop.TryPurchase(EconomyDefaults.StreakFreezeItemId);
      shop.TryPurchase(EconomyDefaults.StreakFreezeItemId);
      Assert.That(eco.StreakFreezes, Is.EqualTo(3));

      for (int d = 0; d < 4; d++)
      {
        daily.ClaimToday();
        clock.AdvanceDays(1);
      }

      DailyClaimResult day5 = daily.ClaimToday();
      Assert.That(day5.Success, Is.True);
      Assert.That(day5.FreezesGranted, Is.EqualTo(0));
      Assert.That(day5.FreezeOverflowCoins, Is.EqualTo(50));
      Assert.That(day5.CoinsGranted, Is.EqualTo(170)); // 120 + 50 overflow fallback
      Assert.That(eco.StreakFreezes, Is.EqualTo(3));
    }

    [Test]
    public void MissOneDay_WithFreeze_AutoProtectsTuesdayAndClaimsWednesday()
    {
      var (eco, shop, daily, clock, _) = CreateStack(new DateTime(2026, 6, 1, 9, 0, 0));
      eco.AddCoins(100);
      shop.TryPurchase(EconomyDefaults.StreakFreezeItemId);
      Assert.That(eco.StreakFreezes, Is.EqualTo(1));

      daily.ClaimToday(); // Claim Monday
      clock.AdvanceDays(2); // Skip Tuesday, open on Wednesday

      DailyStateSnapshot s = daily.GetState();
      Assert.That(s.Status, Is.EqualTo(DailyRewardStatus.AutoProtectedByFreeze));
      Assert.That(s.DisplayDayIndex, Is.EqualTo(2)); // Wednesday
      Assert.That(s.MissedDayIndex, Is.EqualTo(1)); // Tuesday
      Assert.That(s.CanClaim, Is.True);

      DailyClaimResult claim = daily.ClaimToday();
      Assert.That(claim.Success, Is.True);
      Assert.That(claim.ConsumedFreezeToProtect, Is.True);
      Assert.That(claim.ClaimedDayIndex, Is.EqualTo(2)); // Wednesday (+100 Coins)
      Assert.That(claim.CatchUpDayIndex, Is.EqualTo(1)); // Tuesday (+80 Coins caught up!)
      Assert.That(claim.CatchUpCoinsGranted, Is.EqualTo(80));
      Assert.That(claim.CoinsGranted, Is.EqualTo(180)); // 80 (Tue) + 100 (Wed)
      Assert.That(claim.CurrentStreakAfter, Is.EqualTo(3));
      Assert.That(eco.Data.dailyCurrentStreak, Is.EqualTo(3));
      Assert.That(eco.Data.dailyTotalLogins, Is.EqualTo(3));
      Assert.That(eco.StreakFreezes, Is.EqualTo(0));

      var slots = new DailySlotSnapshot[7];
      daily.GetWeekSlots(slots);
      Assert.That(slots[0].VisualState, Is.EqualTo(DailySlotVisualState.Claimed));
      Assert.That(slots[1].VisualState, Is.EqualTo(DailySlotVisualState.ProtectedByFreeze));
      Assert.That(slots[2].VisualState, Is.EqualTo(DailySlotVisualState.Claimed));
    }

    [Test]
    public void MissOneDay_WithoutFreeze_PromptsRecoverOncePerWeekWith80Coins()
    {
      var (eco, _, daily, clock, _) = CreateStack(new DateTime(2026, 6, 1, 9, 0, 0));
      daily.ClaimToday(); // Mon (+60)
      clock.AdvanceDays(1);
      daily.ClaimToday(); // Tue (+80 -> 140 Coins)

      clock.AdvanceDays(2); // Miss Wed, open Thu
      DailyStateSnapshot prompt = daily.GetState();
      Assert.That(prompt.Status, Is.EqualTo(DailyRewardStatus.MissedOneDayPrompt));
      Assert.That(prompt.CanClaim, Is.False);
      Assert.That(prompt.DisplayDayIndex, Is.EqualTo(3)); // Thu
      Assert.That(prompt.MissedDayIndex, Is.EqualTo(2)); // Wed
      Assert.That(prompt.CanRecoverWithCoins, Is.True);

      Assert.That(daily.ClaimToday().Success, Is.False);

      DailyClaimResult recovered = daily.RecoverStreakWithCoinsAndClaim();
      Assert.That(recovered.Success, Is.True);
      Assert.That(recovered.PaidRecoverCoins, Is.True);
      Assert.That(recovered.RecoverCoinsSpent, Is.EqualTo(80));
      Assert.That(recovered.ClaimedDayIndex, Is.EqualTo(3)); // Thu (+120 Coins)
      Assert.That(recovered.CatchUpDayIndex, Is.EqualTo(2)); // Wed (+100 Coins)
      Assert.That(recovered.CatchUpCoinsGranted, Is.EqualTo(100));
      Assert.That(recovered.CoinsGranted, Is.EqualTo(220)); // 100 (Wed) + 120 (Thu)
      Assert.That(recovered.CurrentStreakAfter, Is.EqualTo(4));
      Assert.That(eco.Data.dailyTotalLogins, Is.EqualTo(4));
      Assert.That(eco.Coins, Is.EqualTo(140 - 80 + 220));

      // Missing Friday inside SAME week -> cannot use 80-Coin recovery a second time
      clock.AdvanceDays(2); // Saturday
      DailyStateSnapshot secondMiss = daily.GetState();
      Assert.That(secondMiss.Status, Is.EqualTo(DailyRewardStatus.MissedOneDayPrompt));
      Assert.That(secondMiss.RecoveredThisCycle, Is.True);
      Assert.That(secondMiss.CanRecoverWithCoins, Is.False);
      Assert.That(daily.RecoverStreakWithCoinsAndClaim().Success, Is.False);

      // Player chooses Skip & Claim Today (Saturday -> +160 Coins, resets streak to 1)
      DailyClaimResult skipped = daily.RestartStreakAndClaim();
      Assert.That(skipped.Success, Is.True);
      Assert.That(skipped.ClaimedDayIndex, Is.EqualTo(5)); // Saturday
      Assert.That(skipped.CatchUpDayIndex, Is.EqualTo(-1));
      Assert.That(skipped.CoinsGranted, Is.EqualTo(160));
      Assert.That(skipped.CurrentStreakAfter, Is.EqualTo(1));
      Assert.That(eco.Data.dailyTotalLogins, Is.EqualTo(5));
    }

    [Test]
    public void MissOneDay_WithoutEnoughCoins_BlocksRecoverAllowsSkipAndClaimToday()
    {
      var (eco, _, daily, clock, _) = CreateStack(new DateTime(2026, 6, 1, 9, 0, 0));
      daily.ClaimToday(); // Mon -> 60 Coins < 80 recover cost
      Assert.That(eco.Coins, Is.EqualTo(60));

      clock.AdvanceDays(2); // Wednesday
      DailyStateSnapshot prompt = daily.GetState();
      Assert.That(prompt.Status, Is.EqualTo(DailyRewardStatus.MissedOneDayPrompt));
      Assert.That(prompt.CanRecoverWithCoins, Is.False);
      Assert.That(daily.RecoverStreakWithCoinsAndClaim().Success, Is.False);

      DailyClaimResult claimToday = daily.RestartStreakAndClaim();
      Assert.That(claimToday.Success, Is.True);
      Assert.That(claimToday.ClaimedDayIndex, Is.EqualTo(2)); // Wednesday
      Assert.That(claimToday.CoinsGranted, Is.EqualTo(100));
    }

    [Test]
    public void MissTwoOrMoreDays_WithinSameWeek_ClaimsTodayWithoutWipingTotalLogins()
    {
      var (eco, _, daily, clock, _) = CreateStack(new DateTime(2026, 6, 1, 9, 0, 0));
      eco.Data.dailyTotalLogins = 5;
      daily.ClaimToday(); // Mon -> total 6
      clock.AdvanceDays(3); // Skip Tue & Wed, open Thu

      DailyStateSnapshot broken = daily.GetState();
      Assert.That(broken.Status, Is.EqualTo(DailyRewardStatus.StreakBroken));
      Assert.That(broken.DisplayDayIndex, Is.EqualTo(3)); // Thu
      Assert.That(broken.CanClaim, Is.True);

      DailyClaimResult res = daily.ClaimToday();
      Assert.That(res.Success, Is.True);
      Assert.That(res.ClaimedDayIndex, Is.EqualTo(3));
      Assert.That(res.CoinsGranted, Is.EqualTo(120));
      Assert.That(eco.Data.dailyTotalLogins, Is.EqualTo(7));
    }

    [Test]
    public void CumulativeMilestones_AtDay14AndDay30_FireOnce()
    {
      var (eco, _, daily, clock, _) = CreateStack();
      eco.Data.dailyTotalLogins = 13;
      eco.Save();

      DailyClaimResult day14 = daily.ClaimToday();
      Assert.That(day14.Success, Is.True);
      Assert.That(day14.MilestoneClaimedId, Is.EqualTo("milestone_14"));
      Assert.That(day14.MilestoneCoinsGranted, Is.EqualTo(150));

      clock.AdvanceDays(1);
      DailyClaimResult day15 = daily.ClaimToday();
      Assert.That(day15.MilestoneCoinsGranted, Is.EqualTo(0));

      eco.Data.dailyTotalLogins = 29;
      eco.Save();
      clock.AdvanceDays(1);
      DailyClaimResult day30 = daily.ClaimToday();
      Assert.That(day30.MilestoneClaimedId, Is.EqualTo("milestone_30"));
      Assert.That(day30.MilestoneCoinsGranted, Is.EqualTo(300));
    }

    [Test]
    public void ClockRollbackBeyond1Hour_TriggersClockTamperedAndRecoversWhenRestored()
    {
      var (_, _, daily, clock, _) = CreateStack(new DateTime(2026, 6, 10, 12, 0, 0));
      Assert.That(daily.ClaimToday().Success, Is.True);

      clock.LocalNow = new DateTime(2026, 6, 10, 15, 0, 0);
      Assert.That(daily.GetState().Status, Is.EqualTo(DailyRewardStatus.ClaimedToday));

      clock.LocalNow = new DateTime(2026, 6, 9, 10, 0, 0);
      DailyStateSnapshot tampered = daily.GetState();
      Assert.That(tampered.Status, Is.EqualTo(DailyRewardStatus.ClockTampered));
      Assert.That(tampered.CanClaim, Is.False);
      Assert.That(daily.ClaimToday().Success, Is.False);

      clock.LocalNow = new DateTime(2026, 6, 11, 10, 0, 0);
      DailyStateSnapshot recovered = daily.GetState();
      Assert.That(recovered.Status, Is.EqualTo(DailyRewardStatus.ReadyNextDay));
      Assert.That(recovered.CanClaim, Is.True);
      Assert.That(daily.ClaimToday().Success, Is.True);
    }

    [Test]
    public void AutoPopup_RequiresLevelOneClear_AndShowsAtMostOncePerDay()
    {
      var (_, _, daily, clock, _) = CreateStack();
      Assert.That(daily.CanShowAutoPopup(isLevelOneCleared: false), Is.False);
      Assert.That(daily.CanShowAutoPopup(isLevelOneCleared: true), Is.True);

      daily.MarkAutoPopupShownToday();
      Assert.That(daily.CanShowAutoPopup(isLevelOneCleared: true), Is.False);

      clock.AdvanceDays(1);
      Assert.That(daily.CanShowAutoPopup(isLevelOneCleared: true), Is.True);
    }

    [Test]
    public void ConsecutiveStreak_IncrementsDaily_AndResetsTo1OnBreakWhilePreservingBestStreak()
    {
      var (eco, _, daily, clock, _) = CreateStack(new DateTime(2026, 6, 1, 9, 0, 0));
      Assert.That(daily.GetState().CurrentStreak, Is.EqualTo(0));

      for (int i = 0; i < 4; i++)
      {
        DailyClaimResult res = daily.ClaimToday();
        Assert.That(res.Success, Is.True);
        Assert.That(res.CurrentStreakAfter, Is.EqualTo(i + 1));
        Assert.That(daily.GetState().CurrentStreak, Is.EqualTo(i + 1));
        clock.AdvanceDays(1);
      }

      // Skip Fri & Sat (from Thu -> Mon = deltaDays 4 >= 3)
      clock.AdvanceDays(3);
      DailyStateSnapshot broken = daily.GetState();
      Assert.That(broken.Status, Is.EqualTo(DailyRewardStatus.StreakBroken));
      Assert.That(broken.CurrentStreak, Is.EqualTo(0));
      Assert.That(broken.BestStreak, Is.EqualTo(4));

      DailyClaimResult restart = daily.ClaimToday();
      Assert.That(restart.Success, Is.True);
      Assert.That(restart.CurrentStreakAfter, Is.EqualTo(1));
      Assert.That(eco.Data.dailyBestStreak, Is.EqualTo(4));
      Assert.That(eco.Data.dailyTotalLogins, Is.EqualTo(5));
    }

    [Test]
    public void MissSundayAcrossWeekBoundary_WithFreeze_GrantsBothDaysAndKeepsStreak()
    {
      var (eco, shop, daily, clock, _) = CreateStack(new DateTime(2026, 6, 1, 9, 0, 0));
      // Claim Mon..Sat in Week 1 (Friday grants +1 Streak Freeze!)
      for (int i = 0; i < 6; i++)
      {
        Assert.That(daily.ClaimToday().Success, Is.True);
        clock.AdvanceDays(1);
      }
      Assert.That(daily.GetState().CurrentStreak, Is.EqualTo(6));
      Assert.That(eco.StreakFreezes, Is.EqualTo(1));

      // Currently on Sunday Jun 7 -> skip Sunday and open Monday Jun 8 (Week 2)
      clock.AdvanceDays(1);
      Assert.That(clock.LocalNow.DayOfWeek, Is.EqualTo(DayOfWeek.Monday));

      DailyStateSnapshot state = daily.GetState();
      Assert.That(state.Status, Is.EqualTo(DailyRewardStatus.AutoProtectedByFreeze));
      Assert.That(state.MissedDayIndex, Is.EqualTo(6));
      Assert.That(state.MissedDayInPreviousWeek, Is.True);
      Assert.That(state.TodayDayIndex, Is.EqualTo(0));
      Assert.That(state.CurrentStreak, Is.EqualTo(6));

      DailyClaimResult claim = daily.ClaimToday();
      Assert.That(claim.Success, Is.True);
      Assert.That(claim.ConsumedFreezeToProtect, Is.True);
      Assert.That(claim.CatchUpDayIndex, Is.EqualTo(6));
      Assert.That(claim.CatchUpCoinsGranted, Is.EqualTo(250));
      Assert.That(claim.CatchUpItemGrantedId, Is.EqualTo(EconomyDefaults.LotusPropItemId));
      Assert.That(claim.CoinsGranted, Is.EqualTo(310)); // 250 (Sun W1) + 60 (Mon W2)
      Assert.That(claim.CurrentStreakAfter, Is.EqualTo(8));
      Assert.That(eco.IsOwned(EconomyDefaults.LotusPropItemId), Is.True);
      Assert.That(shop.IsEquipped(EconomyDefaults.LotusPropItemId), Is.True);
      Assert.That(eco.StreakFreezes, Is.EqualTo(0));

      // Verify Week 2 Sunday (index 6) was NOT falsely marked claimed in Week 2's bitmask!
      DailySlotSnapshot[] slots = new DailySlotSnapshot[7];
      daily.GetWeekSlots(slots);
      Assert.That(slots[0].VisualState, Is.EqualTo(DailySlotVisualState.Claimed));
      Assert.That(slots[6].VisualState, Is.EqualTo(DailySlotVisualState.Upcoming));
    }
  }
}
