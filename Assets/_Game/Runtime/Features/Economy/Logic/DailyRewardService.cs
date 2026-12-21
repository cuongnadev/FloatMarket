using System;
using System.Collections.Generic;
using System.Globalization;
using GheGame.Contracts.Economy;

namespace GheGame.Game.Economy
{
  /// <summary>
  /// Implements the calendar-mapped "Chợ Sớm Mỗi Ngày" Daily Rewards state machine:
  /// - Maps the 7 reward slots directly to the current Monday-Sunday calendar week (with real dates)
  /// - Automatically resets cleanly every Monday 00:00 local time and repeats weekly forever
  /// - Supports Kind Streak Freeze auto-protection, once-per-week 80-Coin missed-day catch-up,
  ///   Week-1 Lotus unlock -> 400 Coins + 1 Freeze recurring Sunday Grand Reward,
  ///   cumulative login milestones (14 &amp; 30 days), and monotonic UTC clock-rollback anti-tamper.
  /// </summary>
  public sealed class DailyRewardService : IDailyRewardService
  {
    private readonly EconomyService _economy;
    private readonly ShopService _shop;
    private readonly DailyRewardsConfig _config;
    private readonly IClockProvider _clock;

    public DailyRewardsConfig Config => _config;

    public DailyRewardService(
      EconomyService economy,
      ShopService shop,
      DailyRewardsConfig config,
      IClockProvider clock = null)
    {
      _economy = economy ?? throw new ArgumentNullException(nameof(economy));
      _shop = shop ?? throw new ArgumentNullException(nameof(shop));
      _config = config != null && config.days != null && config.days.Count >= 7
        ? config
        : BuildFallbackConfig();
      _clock = clock ?? new SystemClockProvider();
    }

    public DailyRewardService(
      EconomyService economy,
      ShopService shop,
      string configJson,
      IClockProvider clock = null)
      : this(economy, shop, EconomyJson.Deserialize<DailyRewardsConfig>(configJson), clock)
    {
    }

    /// <summary>Returns the ISO Monday (00:00) of the local week containing <paramref name="localDate"/>.</summary>
    public static DateTime GetMondayOfWeek(DateTime localDate)
    {
      int offset = ((int)localDate.DayOfWeek + 6) % 7;
      return localDate.Date.AddDays(-offset);
    }

    /// <summary>Returns 0 for Monday through 6 for Sunday.</summary>
    public static int GetWeekdayIndex(DateTime localDate)
    {
      return ((int)localDate.DayOfWeek + 6) % 7;
    }

    /// <summary>
    /// Computes the current Calendar Daily Reward state without mutating rewards or coins.
    /// Advances the high-water UTC timestamp in memory when the clock moves forward normally.
    /// </summary>
    public DailyStateSnapshot GetState()
    {
      PlayerEconomySaveData save = _economy.Data;
      DateTime utcNow = _clock.UtcNow;
      DateTime localNow = _clock.LocalNow;
      DateTime today = localNow.Date;
      DateTime weekMonday = GetMondayOfWeek(today);
      int todayIdx = GetWeekdayIndex(today);

      long nowUtcTicks = utcNow.Ticks;
      long toleranceTicks = TimeSpan.FromSeconds(Math.Max(0, _config.clockRollbackToleranceSeconds)).Ticks;

      bool isNewCalendarWeek = ResolveEffectiveWeekState(
        save,
        weekMonday,
        out int effectiveClaimMask,
        out int effectiveProtMask,
        out bool effectiveRecovered,
        out int effectiveWeekCycle);

      int storedStreak = ResolveStoredStreak(save);
      var snapshot = new DailyStateSnapshot
      {
        LastClaimedDayIndex = ClampInt(save.dailyStreakIndex, 0, DaysCount - 1),
        TodayDayIndex = todayIdx,
        MissedDayIndex = -1,
        WeekCycle = effectiveWeekCycle,
        WeekNumber = effectiveWeekCycle + 1,
        WeekStartDate = weekMonday,
        WeekEndDate = weekMonday.AddDays(6),
        TotalLogins = Math.Max(0, save.dailyTotalLogins),
        CurrentStreak = storedStreak,
        BestStreak = Math.Max(save.dailyBestStreak, storedStreak),
        StreakFreezes = _economy.StreakFreezes,
        MaxStreakFreezes = Math.Max(1, _config.maxStreakFreezes),
        RecoverCostCoins = _config.streakRecoverCostCoins,
        RecoveredThisCycle = effectiveRecovered,
        WeeklyClaimedMask = effectiveClaimMask,
        WeeklyProtectedMask = effectiveProtMask,
        JoinedMidWeekFirstTime = Math.Max(0, save.dailyTotalLogins) == 0,
        MissedDayInPreviousWeek = false
      };
      PopulateNextMilestone(ref snapshot);

      if (save.maxSeenUtcTicks > 0 && nowUtcTicks < save.maxSeenUtcTicks - toleranceTicks)
      {
        snapshot.Status = DailyRewardStatus.ClockTampered;
        snapshot.CanClaim = false;
        snapshot.DisplayDayIndex = todayIdx;
        return snapshot;
      }

      if (nowUtcTicks > save.maxSeenUtcTicks)
      {
        save.maxSeenUtcTicks = nowUtcTicks;
      }

      if (string.IsNullOrWhiteSpace(save.lastDailyClaimLocalDate) ||
          !DateTime.TryParseExact(
            save.lastDailyClaimLocalDate,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out DateTime lastClaimDate))
      {
        snapshot.Status = DailyRewardStatus.ReadyDayOne;
        snapshot.CurrentStreak = 0;
        snapshot.CanClaim = true;
        snapshot.DisplayDayIndex = todayIdx;
        return snapshot;
      }

      int deltaDays = (int)(today - lastClaimDate.Date).TotalDays;
      if (deltaDays < 0)
      {
        snapshot.Status = DailyRewardStatus.ClockTampered;
        snapshot.CanClaim = false;
        snapshot.DisplayDayIndex = todayIdx;
        return snapshot;
      }

      bool claimedTodayBit = !isNewCalendarWeek && (effectiveClaimMask & (1 << todayIdx)) != 0;
      if (deltaDays == 0 || claimedTodayBit)
      {
        snapshot.Status = DailyRewardStatus.ClaimedToday;
        snapshot.CanClaim = false;
        snapshot.DisplayDayIndex = todayIdx;
        DateTime nextMidnight = today.AddDays(1);
        snapshot.TimeUntilNextClaim = nextMidnight > localNow ? nextMidnight - localNow : TimeSpan.Zero;
        return snapshot;
      }

      if (deltaDays == 1)
      {
        snapshot.Status = DailyRewardStatus.ReadyNextDay;
        snapshot.CanClaim = true;
        snapshot.DisplayDayIndex = todayIdx;
        return snapshot;
      }

      if (deltaDays == 2)
      {
        bool missedInPrevWeek = todayIdx == 0;
        int missedIdx = missedInPrevWeek ? 6 : (todayIdx - 1);
        if (missedInPrevWeek || (effectiveClaimMask & (1 << missedIdx)) == 0)
        {
          snapshot.MissedDayIndex = missedIdx;
          snapshot.MissedDayInPreviousWeek = missedInPrevWeek;
          if (_economy.StreakFreezes > 0)
          {
            snapshot.Status = DailyRewardStatus.AutoProtectedByFreeze;
            snapshot.CanClaim = true;
            snapshot.DisplayDayIndex = todayIdx;
            return snapshot;
          }

          snapshot.Status = DailyRewardStatus.MissedOneDayPrompt;
          snapshot.CanClaim = false;
          snapshot.DisplayDayIndex = todayIdx;
          snapshot.CanRecoverWithCoins = !effectiveRecovered &&
                                         _economy.Coins >= _config.streakRecoverCostCoins;
          return snapshot;
        }

        snapshot.Status = DailyRewardStatus.ReadyNextDay;
        snapshot.CanClaim = true;
        snapshot.DisplayDayIndex = todayIdx;
        return snapshot;
      }

      // Missed 2+ full days (deltaDays >= 3)
      snapshot.Status = DailyRewardStatus.StreakBroken;
      snapshot.CurrentStreak = 0;
      snapshot.CanClaim = true;
      snapshot.DisplayDayIndex = todayIdx;
      return snapshot;
    }

    private static int ResolveStoredStreak(PlayerEconomySaveData save)
    {
      if (save.dailyCurrentStreak > 0) return save.dailyCurrentStreak;
      return save.dailyTotalLogins > 0 && !string.IsNullOrWhiteSpace(save.lastDailyClaimLocalDate) ? 1 : 0;
    }

    /// <summary>Populates a pre-allocated 7-element array with Mon..Sun slot snapshots (zero GC alloc).</summary>
    public void GetWeekSlots(DailySlotSnapshot[] buffer)
    {
      if (buffer == null || buffer.Length < 7)
      {
        throw new ArgumentException("Buffer must hold at least 7 DailySlotSnapshot items.", nameof(buffer));
      }

      DailyStateSnapshot state = GetState();
      for (int i = 0; i < 7; i++)
      {
        bool isSundayRepeat = i == 6 && IsWeek2OrOwnedBonusActiveForDay(6, state.WeekCycle);
        ResolveSlotReward(i, state.WeekCycle, out int coins, out int freezes, out string itemId, out _);

        DailySlotVisualState visualState = ResolveSlotVisualState(i, state);
        DateTime slotDate = state.WeekStartDate.AddDays(i);

        buffer[i] = new DailySlotSnapshot
        {
          DayIndex = i,
          LocalDate = slotDate,
          DayOfWeek = slotDate.DayOfWeek,
          VisualState = visualState,
          Coins = coins,
          StreakFreezes = freezes,
          RewardItemId = itemId,
          IsRepeatBonus = isSundayRepeat
        };
      }
    }

    private void ResolveSlotReward(
      int dayIndex,
      int effectiveWeekCycle,
      out int coins,
      out int freezes,
      out string itemId,
      out bool convertedDuplicate)
    {
      DailyRewardDayDef def = GetDayConfig(dayIndex);
      coins = def.coins;
      freezes = def.streakFreezes;
      itemId = string.Empty;
      convertedDuplicate = false;

      if (!string.IsNullOrEmpty(def.rewardItemId))
      {
        if (IsWeek2OrOwnedBonusActiveForDay(dayIndex, effectiveWeekCycle))
        {
          convertedDuplicate = true;
          coins = def.repeatCoins > 0 ? def.repeatCoins : def.coins;
          freezes += def.repeatStreakFreezes;
        }
        else
        {
          itemId = def.rewardItemId;
        }
      }
      else if (effectiveWeekCycle > 0)
      {
        if (def.repeatCoins > 0) coins = def.repeatCoins;
        if (def.repeatStreakFreezes > 0) freezes = def.repeatStreakFreezes;
      }
    }

    public DailyRewardDayDef GetDayConfig(int dayIndex)
    {
      if (_config.days == null || _config.days.Count == 0) return new DailyRewardDayDef();
      int clamped = ClampInt(dayIndex, 0, _config.days.Count - 1);
      return _config.days[clamped] ?? new DailyRewardDayDef { dayIndex = clamped };
    }

    public bool IsWeek2OrOwnedBonusActiveForDay(int dayIndex)
    {
      DailyStateSnapshot state = GetState();
      return IsWeek2OrOwnedBonusActiveForDay(dayIndex, state.WeekCycle);
    }

    private bool IsWeek2OrOwnedBonusActiveForDay(int dayIndex, int effectiveWeekCycle)
    {
      DailyRewardDayDef def = GetDayConfig(dayIndex);
      if (!string.IsNullOrEmpty(def.rewardItemId))
      {
        // Always award an unowned exclusive Sunday prop (e.g. prop_lotus) if player missed it in Week 1;
        // once owned, all subsequent Sundays award the recurring 400 Coins + 1 Freeze Grand Reward.
        return _economy.IsOwned(def.rewardItemId);
      }
      return effectiveWeekCycle > 0;
    }

    /// <summary>Records an observed valid clock timestamp to strengthen anti-tamper across sessions.</summary>
    public void TouchClockHighWaterMark()
    {
      PlayerEconomySaveData save = _economy.Data;
      long nowUtcTicks = _clock.UtcNow.Ticks;
      long toleranceTicks = TimeSpan.FromSeconds(Math.Max(0, _config.clockRollbackToleranceSeconds)).Ticks;
      if (save.maxSeenUtcTicks > 0 && nowUtcTicks < save.maxSeenUtcTicks - toleranceTicks) return;

      if (nowUtcTicks > save.maxSeenUtcTicks + TimeSpan.FromMinutes(1).Ticks)
      {
        save.maxSeenUtcTicks = nowUtcTicks;
        _economy.Save();
      }
    }

    public bool CanShowAutoPopup(bool isLevelOneCleared)
    {
      if (!isLevelOneCleared) return false;
      DailyStateSnapshot state = GetState();
      if (!state.HasActionableBadge) return false;

      string todayStr = _clock.LocalNow.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
      return !string.Equals(_economy.Data.lastAutoPopupLocalDate, todayStr, StringComparison.Ordinal);
    }

    public void MarkAutoPopupShownToday()
    {
      _economy.Data.lastAutoPopupLocalDate = _clock.LocalNow.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
      _economy.Save();
    }

    public DailyClaimResult ClaimToday()
    {
      DailyStateSnapshot state = GetState();
      if (!state.CanClaim)
      {
        return new DailyClaimResult { Success = false, PreviousStatus = state.Status };
      }

      PlayerEconomySaveData save = _economy.Data;
      bool consumedFreeze = false;
      int protectedDayIdx = -1;
      int catchUpDayIdx = -1;
      bool catchUpPrevWeek = false;

      if (state.Status == DailyRewardStatus.AutoProtectedByFreeze && state.MissedDayIndex >= 0)
      {
        consumedFreeze = _economy.TryConsumeStreakFreeze(saveImmediately: false);
        if (consumedFreeze)
        {
          protectedDayIdx = state.MissedDayIndex;
          catchUpDayIdx = state.MissedDayIndex;
          catchUpPrevWeek = state.MissedDayInPreviousWeek;
        }
      }
      else if (state.Status == DailyRewardStatus.StreakBroken)
      {
        save.dailyRecoveredInCycle = false;
      }

      return ExecuteClaimForDay(
        dayIndex: state.DisplayDayIndex,
        previousStatus: state.Status,
        consumedFreeze: consumedFreeze,
        paidRecoverCoins: false,
        recoverCost: 0,
        protectedMissedDayIndex: protectedDayIdx,
        recoveredMissedDayIndex: -1,
        catchUpDayIndex: catchUpDayIdx,
        missedDayInPreviousWeek: catchUpPrevWeek);
    }

    public DailyClaimResult RecoverStreakWithCoinsAndClaim()
    {
      DailyStateSnapshot state = GetState();
      if (state.Status != DailyRewardStatus.MissedOneDayPrompt || !state.CanRecoverWithCoins)
      {
        return new DailyClaimResult { Success = false, PreviousStatus = state.Status };
      }

      int recoverCost = _config.streakRecoverCostCoins;
      if (!_economy.TrySpendCoins(recoverCost, saveImmediately: false))
      {
        return new DailyClaimResult { Success = false, PreviousStatus = state.Status };
      }

      return ExecuteClaimForDay(
        dayIndex: state.DisplayDayIndex,
        previousStatus: state.Status,
        consumedFreeze: false,
        paidRecoverCoins: true,
        recoverCost: recoverCost,
        protectedMissedDayIndex: -1,
        recoveredMissedDayIndex: state.MissedDayIndex,
        catchUpDayIndex: state.MissedDayIndex,
        missedDayInPreviousWeek: state.MissedDayInPreviousWeek);
    }

    /// <summary>Skips the missed-day catch-up fee and claims today's calendar slot directly.</summary>
    public DailyClaimResult RestartStreakAndClaim()
    {
      DailyStateSnapshot state = GetState();
      if (state.Status != DailyRewardStatus.MissedOneDayPrompt &&
          state.Status != DailyRewardStatus.StreakBroken)
      {
        return new DailyClaimResult { Success = false, PreviousStatus = state.Status };
      }

      return ExecuteClaimForDay(
        dayIndex: state.DisplayDayIndex,
        previousStatus: state.Status,
        consumedFreeze: false,
        paidRecoverCoins: false,
        recoverCost: 0,
        protectedMissedDayIndex: -1,
        recoveredMissedDayIndex: -1,
        catchUpDayIndex: -1,
        missedDayInPreviousWeek: false);
    }

    private DailyClaimResult ExecuteClaimForDay(
      int dayIndex,
      DailyRewardStatus previousStatus,
      bool consumedFreeze,
      bool paidRecoverCoins,
      int recoverCost,
      int protectedMissedDayIndex,
      int recoveredMissedDayIndex,
      int catchUpDayIndex,
      bool missedDayInPreviousWeek)
    {
      PlayerEconomySaveData save = _economy.Data;
      int prevStoredStreak = ResolveStoredStreak(save);
      DateTime utcNow = _clock.UtcNow;
      DateTime localToday = _clock.LocalNow.Date;
      DateTime weekMonday = GetMondayOfWeek(localToday);
      string mondayStr = weekMonday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

      if (!string.Equals(save.currentWeekMondayLocalDate, mondayStr, StringComparison.Ordinal))
      {
        if (!string.IsNullOrEmpty(save.currentWeekMondayLocalDate) && save.weeklyClaimedMask != 0)
        {
          save.dailyWeekCycle = Math.Max(0, save.dailyWeekCycle) + 1;
        }
        save.currentWeekMondayLocalDate = mondayStr;
        save.weeklyClaimedMask = 0;
        save.weeklyProtectedMask = 0;
        save.dailyRecoveredInCycle = false;
      }

      if (paidRecoverCoins)
      {
        save.dailyRecoveredInCycle = true;
      }

      int catchUpCoins = 0;
      string catchUpItem = string.Empty;
      int catchUpFreezesAdded = 0;
      int catchUpOverflow = 0;

      if (catchUpDayIndex >= 0)
      {
        int catchUpCycle = missedDayInPreviousWeek
          ? Math.Max(0, save.dailyWeekCycle - 1)
          : save.dailyWeekCycle;
        ResolveSlotReward(catchUpDayIndex, catchUpCycle, out catchUpCoins, out int catchUpFreezes, out catchUpItem, out _);
        if (!string.IsNullOrEmpty(catchUpItem))
        {
          _economy.GrantItem(catchUpItem, saveImmediately: false);
        }
        if (catchUpFreezes > 0)
        {
          _economy.AddStreakFreezes(catchUpFreezes, out catchUpFreezesAdded, out catchUpOverflow, saveImmediately: false);
        }
      }

      ResolveSlotReward(dayIndex, save.dailyWeekCycle, out int todayCoins, out int todayFreezes, out string todayItem, out bool todayConvertedDup);
      if (!string.IsNullOrEmpty(todayItem))
      {
        _economy.GrantItem(todayItem, saveImmediately: false);
      }

      int todayFreezesAdded = 0;
      int todayOverflow = 0;
      if (todayFreezes > 0)
      {
        _economy.AddStreakFreezes(todayFreezes, out todayFreezesAdded, out todayOverflow, saveImmediately: false);
      }

      int overflowFreezes = catchUpOverflow + todayOverflow;
      int overflowCoins = overflowFreezes * Math.Max(0, _config.duplicateFreezeFallbackCoins);
      int coinsToGrant = Math.Max(0, catchUpCoins) + Math.Max(0, todayCoins) + overflowCoins;

      int loginsAdded = catchUpDayIndex >= 0 ? 2 : 1;
      save.dailyTotalLogins = Math.Max(0, save.dailyTotalLogins) + loginsAdded;
      save.dailyStreakIndex = dayIndex;
      save.lastDailyClaimLocalDate = localToday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

      int newStreak;
      if (previousStatus == DailyRewardStatus.ReadyDayOne ||
          previousStatus == DailyRewardStatus.StreakBroken ||
          (previousStatus == DailyRewardStatus.MissedOneDayPrompt && !paidRecoverCoins))
      {
        newStreak = 1;
      }
      else if (catchUpDayIndex >= 0)
      {
        newStreak = prevStoredStreak + 2;
      }
      else
      {
        newStreak = prevStoredStreak + 1;
      }
      save.dailyCurrentStreak = newStreak;
      if (newStreak > save.dailyBestStreak) save.dailyBestStreak = newStreak;

      if (!missedDayInPreviousWeek)
      {
        if (protectedMissedDayIndex >= 0 && protectedMissedDayIndex < 7)
        {
          save.weeklyClaimedMask |= 1 << protectedMissedDayIndex;
          save.weeklyProtectedMask |= 1 << protectedMissedDayIndex;
        }
        if (recoveredMissedDayIndex >= 0 && recoveredMissedDayIndex < 7)
        {
          save.weeklyClaimedMask |= 1 << recoveredMissedDayIndex;
        }
      }
      save.weeklyClaimedMask |= 1 << dayIndex;

      if (utcNow.Ticks > save.maxSeenUtcTicks) save.maxSeenUtcTicks = utcNow.Ticks;

      // Evaluate cumulative login milestones (14 & 30 total check-in days across weeks)
      string claimedMilestoneId = string.Empty;
      int milestoneCoins = 0;
      if (_config.cumulativeMilestones != null)
      {
        for (int i = 0; i < _config.cumulativeMilestones.Count; i++)
        {
          CumulativeMilestoneDef m = _config.cumulativeMilestones[i];
          if (m == null || string.IsNullOrEmpty(m.id)) continue;
          if (save.dailyTotalLogins >= m.requiredTotalLogins &&
              !EconomyService.ContainsOrdinal(save.claimedMilestoneIds, m.id))
          {
            save.claimedMilestoneIds.Add(m.id);
            claimedMilestoneId = m.id;
            milestoneCoins += Math.Max(0, m.coins);
          }
        }
      }

      int totalAddedCoins = Math.Max(0, coinsToGrant) + milestoneCoins;
      _economy.AddCoins(totalAddedCoins, saveImmediately: false);
      _economy.Save();
      if (totalAddedCoins <= 0)
      {
        _economy.NotifyBalanceChanged();
      }

      if (!string.IsNullOrEmpty(catchUpItem))
      {
        _shop.TryEquip(catchUpItem);
      }
      if (!string.IsNullOrEmpty(todayItem))
      {
        _shop.TryEquip(todayItem);
      }

      string primaryItem = !string.IsNullOrEmpty(todayItem) ? todayItem : catchUpItem;

      return new DailyClaimResult
      {
        Success = true,
        PreviousStatus = previousStatus,
        ClaimedDayIndex = dayIndex,
        CatchUpDayIndex = catchUpDayIndex,
        CoinsGranted = coinsToGrant,
        CatchUpCoinsGranted = catchUpCoins,
        FreezesGranted = catchUpFreezesAdded + todayFreezesAdded,
        CatchUpFreezesGranted = catchUpFreezesAdded,
        FreezeOverflowCoins = overflowCoins,
        ItemGrantedId = primaryItem,
        CatchUpItemGrantedId = catchUpItem,
        ConvertedDuplicateItem = todayConvertedDup,
        ConsumedFreezeToProtect = consumedFreeze,
        PaidRecoverCoins = paidRecoverCoins,
        RecoverCoinsSpent = recoverCost,
        MilestoneClaimedId = claimedMilestoneId,
        MilestoneCoinsGranted = milestoneCoins,
        TotalCoinsAfter = _economy.Coins,
        CurrentStreakAfter = newStreak
      };
    }

    private static bool ResolveEffectiveWeekState(
      PlayerEconomySaveData save,
      DateTime currentWeekMonday,
      out int effectiveClaimMask,
      out int effectiveProtMask,
      out bool effectiveRecovered,
      out int effectiveWeekCycle)
    {
      effectiveWeekCycle = Math.Max(0, save.dailyWeekCycle);
      if (!string.IsNullOrWhiteSpace(save.currentWeekMondayLocalDate) &&
          DateTime.TryParseExact(
            save.currentWeekMondayLocalDate,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out DateTime savedMonday))
      {
        if (savedMonday.Date == currentWeekMonday.Date)
        {
          effectiveClaimMask = save.weeklyClaimedMask;
          effectiveProtMask = save.weeklyProtectedMask;
          effectiveRecovered = save.dailyRecoveredInCycle;
          return false;
        }

        if (currentWeekMonday.Date > savedMonday.Date)
        {
          effectiveClaimMask = 0;
          effectiveProtMask = 0;
          effectiveRecovered = false;
          if (save.weeklyClaimedMask != 0) effectiveWeekCycle += 1;
          return true;
        }
      }

      effectiveClaimMask = save.weeklyClaimedMask;
      effectiveProtMask = save.weeklyProtectedMask;
      effectiveRecovered = save.dailyRecoveredInCycle;
      return false;
    }

    private static DailySlotVisualState ResolveSlotVisualState(int dayIndex, DailyStateSnapshot state)
    {
      bool isProtected = (state.WeeklyProtectedMask & (1 << dayIndex)) != 0;
      if (isProtected) return DailySlotVisualState.ProtectedByFreeze;

      bool isClaimed = (state.WeeklyClaimedMask & (1 << dayIndex)) != 0;
      if (isClaimed) return DailySlotVisualState.Claimed;

      if (dayIndex == state.TodayDayIndex)
      {
        return state.Status == DailyRewardStatus.ClockTampered
          ? DailySlotVisualState.Upcoming
          : DailySlotVisualState.Today;
      }

      if (dayIndex > state.TodayDayIndex)
      {
        return DailySlotVisualState.Upcoming;
      }

      // Past days inside the active Mon-Sun calendar week (dayIndex < TodayDayIndex)
      if (state.Status == DailyRewardStatus.MissedOneDayPrompt && dayIndex == state.MissedDayIndex)
      {
        return DailySlotVisualState.Missed;
      }

      if (state.TotalLogins <= 0)
      {
        return DailySlotVisualState.PastBeforeJoin;
      }

      // If any earlier bit before this day was claimed OR this isn't Week 1, treat skipped day as Missed;
      // otherwise days before player joined mid-week in Week 1 show neutrally as PastBeforeJoin.
      int earlierMask = (1 << dayIndex) - 1;
      bool claimedEarlierThisWeek = (state.WeeklyClaimedMask & earlierMask) != 0;
      return (claimedEarlierThisWeek || state.WeekCycle > 0)
        ? DailySlotVisualState.Missed
        : DailySlotVisualState.PastBeforeJoin;
    }

    private void PopulateNextMilestone(ref DailyStateSnapshot snapshot)
    {
      if (_config.cumulativeMilestones == null) return;
      List<string> claimed = _economy.Data.claimedMilestoneIds;
      int bestTarget = int.MaxValue;

      for (int i = 0; i < _config.cumulativeMilestones.Count; i++)
      {
        CumulativeMilestoneDef m = _config.cumulativeMilestones[i];
        if (m == null || string.IsNullOrEmpty(m.id)) continue;
        if (EconomyService.ContainsOrdinal(claimed, m.id)) continue;

        if (m.requiredTotalLogins < bestTarget)
        {
          bestTarget = m.requiredTotalLogins;
          snapshot.NextMilestoneId = m.id;
          snapshot.NextMilestoneTarget = m.requiredTotalLogins;
          snapshot.NextMilestoneCoins = m.coins;
        }
      }
    }

    private static int ClampInt(int value, int min, int max)
    {
      if (value < min) return min;
      return value > max ? max : value;
    }

    private int DaysCount => _config.days != null && _config.days.Count > 0 ? _config.days.Count : 7;

    public static DailyRewardsConfig BuildFallbackConfig()
    {
      return new DailyRewardsConfig
      {
        schemaVersion = 1,
        streakRecoverCostCoins = 80,
        duplicateFreezeFallbackCoins = 50,
        maxStreakFreezes = 3,
        clockRollbackToleranceSeconds = 3600,
        days = new List<DailyRewardDayDef>
        {
          new DailyRewardDayDef { dayIndex = 0, coins = 60, repeatCoins = 60 },
          new DailyRewardDayDef { dayIndex = 1, coins = 80, repeatCoins = 80 },
          new DailyRewardDayDef { dayIndex = 2, coins = 100, repeatCoins = 100 },
          new DailyRewardDayDef { dayIndex = 3, coins = 120, repeatCoins = 120 },
          new DailyRewardDayDef { dayIndex = 4, coins = 120, streakFreezes = 1, repeatCoins = 120, repeatStreakFreezes = 1 },
          new DailyRewardDayDef { dayIndex = 5, coins = 160, repeatCoins = 160 },
          new DailyRewardDayDef
          {
            dayIndex = 6,
            coins = 250,
            rewardItemId = EconomyDefaults.LotusPropItemId,
            repeatCoins = 400,
            repeatStreakFreezes = 1
          }
        },
        cumulativeMilestones = new List<CumulativeMilestoneDef>
        {
          new CumulativeMilestoneDef { id = "milestone_14", requiredTotalLogins = 14, coins = 150 },
          new CumulativeMilestoneDef { id = "milestone_30", requiredTotalLogins = 30, coins = 300 }
        }
      };
    }
  }
}
