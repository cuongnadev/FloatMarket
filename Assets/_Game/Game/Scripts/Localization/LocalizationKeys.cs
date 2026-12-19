namespace GheGame.Game.Localization
{
  /// <summary>
  /// Centralized constants for all localization lookup keys.
  /// Never hardcode user-facing copy inside Gameplay or UI logic scripts.
  /// </summary>
  public static class LocKey
  {
    // ---- Main Menu & Level Select ----
    public const string MenuPlay = "menu.play";
    public const string MenuLevels = "menu.levels";
    public const string MenuStreakBadge = "menu.streak_badge";
    public const string LevelsTitle = "levels.title";
    public const string LevelsLocked = "levels.locked";
    public const string Chapter1Tab = "levels.chapter_1";
    public const string Chapter2Tab = "levels.chapter_2";
    public const string CommonClose = "common.close";
    public const string CommonCloseUpper = "common.close_upper";

    // ---- Settings Popup ----
    public const string SettingsTitle = "settings.title";
    public const string SettingsMusic = "settings.music";
    public const string SettingsSfx = "settings.sfx";
    public const string SettingsLanguage = "settings.language";
    public const string SettingsLanguageValue = "settings.language_value";
    public const string SettingsReset = "settings.reset";
    public const string SettingsResetConfirm = "settings.reset_confirm";
    public const string SettingsResetDone = "settings.reset_done";

    // ---- Gameplay HUD ----
    public const string BoardGoalBadge = "board.goal_badge";
    public const string HudHintFree = "hud.hint_free";
    public const string HudWinDelivery = "hud.win_delivery";
    public const string HudWinChapterToast = "hud.win_chapter_toast";

    // ---- Interactive Tutorial ----
    public const string TutorialSkip = "tutorial.skip";
    public const string TutorialSkipShort = "tut_skip_short";
    public const string TutorialStepCounter = "tut_step_counter";
    public const string TutorialHeaderLabel = "tut_header_label";
    public const string TutorialNext = "tut_next";
    public const string TutorialReplay = "tut_replay";
    public const string TutorialSkipConfirmTitle = "tut_skip_confirm_title";
    public const string TutorialSkipConfirmYes = "tut_skip_confirm_yes";
    public const string TutorialSkipConfirmNo = "tut_skip_confirm_no";

    public const string TutBasicDraw = "tut_basic_draw";
    public const string TutBasicRetract = "tut_basic_retract";
    public const string TutBasicConnect = "tut_basic_connect";
    public const string TutBasicPlay = "tut_basic_play";
    public const string TutMultiAction = "tut_multi_action";
    public const string TutMergeAction = "tut_merge_action";
    public const string TutHyacinth1 = "tut_hyacinth_1";
    public const string TutAnchor1 = "tut_anchor_1";
    public const string TutAnchor2 = "tut_anchor_2";
    public const string TutAnchor3 = "tut_anchor_3";
    public const string TutFixedMerge1 = "tut_fixed_merge_1";
    public const string TutCurrent1 = "tut_current_1";
    public const string TutGateBell1 = "tut_gate_bell_1";
    public const string TutGateBell2 = "tut_gate_bell_2";
    public const string TutCulvert1 = "tut_culvert_1";

    public const string TutBasic1 = "tut_basic_1";
    public const string TutBasic2 = "tut_basic_2";
    public const string TutBasic3 = "tut_basic_3";
    public const string TutBasic4 = "tut_basic_4";
    public const string TutBasic5 = "tut_basic_5";
    public const string TutBasic6 = "tut_basic_6";
    public const string TutBasic7 = "tut_basic_7";
    public const string TutBasic8 = "tut_basic_8";
    public const string TutMulti1 = "tut_multi_1";
    public const string TutMulti2 = "tut_multi_2";
    public const string TutMerge1 = "tut_merge_1";
    public const string TutMerge2 = "tut_merge_2";

    // ---- Chapter Victory Screen ----
    public const string VictoryRibbon = "victory.ribbon";
    public const string VictoryBody = "victory.body";
    public const string VictoryChapterBody = "victory.chapter_body";
    public const string VictoryReplay = "victory.replay";
    public const string VictoryNextChapter = "victory.next_chapter";
    public const string VictoryMenu = "victory.menu";

    // ---- Hint Booster Status Messages ----
    public const string HintAlreadyDone = "hint.status_already_done";
    public const string HintOutOfBoosters = "hint.status_out_of_boosters";
    public const string HintTapMore = "hint.status_tap_more";
    public const string HintDefault = "hint.default";

    // ---- 18 Chapter 1 Level Hints ----
    public const string HintW101 = "hint.w1-01";
    public const string HintW102 = "hint.w1-02";
    public const string HintW103 = "hint.w1-03";
    public const string HintW104 = "hint.w1-04";
    public const string HintW105 = "hint.w1-05";
    public const string HintW106 = "hint.w1-06";
    public const string HintW107 = "hint.w1-07";
    public const string HintW108 = "hint.w1-08";
    public const string HintW109 = "hint.w1-09";
    public const string HintW110 = "hint.w1-10";
    public const string HintW111 = "hint.w1-11";
    public const string HintW112 = "hint.w1-12";
    public const string HintW113 = "hint.w1-13";
    public const string HintW114 = "hint.w1-14";
    public const string HintW115 = "hint.w1-15";
    public const string HintW116 = "hint.w1-16";
    public const string HintW117 = "hint.w1-17";
    public const string HintW118 = "hint.w1-18";

    // ---- 12 Chapter 2 Level Hints ----
    public const string HintW201 = "hint.w2-01";
    public const string HintW202 = "hint.w2-02";
    public const string HintW203 = "hint.w2-03";
    public const string HintW204 = "hint.w2-04";
    public const string HintW205 = "hint.w2-05";
    public const string HintW206 = "hint.w2-06";
    public const string HintW207 = "hint.w2-07";
    public const string HintW208 = "hint.w2-08";
    public const string HintW209 = "hint.w2-09";
    public const string HintW210 = "hint.w2-10";
    public const string HintW211 = "hint.w2-11";
    public const string HintW212 = "hint.w2-12";

    // ---- Fail Reasons (FailReason) ----
    public const string FailBrokenChannel = "fail.broken_channel";
    public const string FailWrongSide = "fail.wrong_side";
    public const string FailAgainstCurrent = "fail.against_current";
    public const string FailHitClosedGate = "fail.hit_closed_gate";
    public const string FailCollision = "fail.collision";
    public const string FailWrongOrder = "fail.wrong_order";
    public const string FailTimeout = "fail.timeout";
    public const string FailDefault = "fail.default";

    // ---- GTA-Style Background Radio Wheel ----
    public const string RadioTrack1 = "radio.track_1";
    public const string RadioTrack2 = "radio.track_2";
    public const string RadioTrack3 = "radio.track_3";
    public const string RadioTrack4 = "radio.track_4";

    public const string RadioTitle = "radio.title";
    public const string RadioAddSlot = "radio.add_slot";
    public const string RadioEmptySlot = "radio.empty_slot";
    public const string RadioVolume = "radio.volume";
    public const string RadioHoldHint = "radio.hold_hint";
    public const string RadioPlaying = "radio.playing";
    public const string RadioPaused = "radio.paused";
    public const string RadioHiddenTag = "radio.hidden_tag";
    public const string RadioNoAudioFile = "radio.no_audio_file";
    public const string RadioButtonLabel = "radio.btn_label";
    public const string RadioDefaultTag = "radio.default_tag";
    public const string RadioCustomTag = "radio.custom_tag";

    public const string RadioActionRename = "radio.action_rename";
    public const string RadioActionReplace = "radio.action_replace";
    public const string RadioActionDelete = "radio.action_delete";
    public const string RadioActionHide = "radio.action_hide";
    public const string RadioActionShow = "radio.action_show";
    public const string RadioRenameTitle = "radio.rename_title";
    public const string RadioNamePlaceholder = "radio.name_placeholder";
    public const string RadioSave = "radio.save";
    public const string RadioCancel = "radio.cancel";
    public const string RadioDeleteTitle = "radio.delete_title";
    public const string RadioDeleteConfirm = "radio.delete_confirm";
    public const string RadioReplaceFullTitle = "radio.replace_full_title";
    public const string RadioReplaceFullDesc = "radio.replace_full_desc";
    public const string RadioCannotHideLast = "radio.cannot_hide_last";

    public const string RadioErrUnsupportedFormat = "radio.err_format";
    public const string RadioErrTooLarge = "radio.err_too_large";
    public const string RadioErrInvalidAudio = "radio.err_invalid_audio";
    public const string RadioErrPickerUnavailable = "radio.err_picker";
    public const string RadioMsgAdded = "radio.msg_added";
    public const string RadioMsgReplaced = "radio.msg_replaced";
    public const string RadioMsgDeleted = "radio.msg_deleted";
    public const string RadioMsgRenamed = "radio.msg_renamed";

    // ---- Floating Market Coins, Shop & Daily Rewards (v0.2.0) ----
    public const string MenuShop = "menu.shop";
    public const string MenuDaily = "menu.daily";
    public const string CoinUnit = "common.coin_unit";
    public const string FreezeUnit = "common.freeze_unit";
    public const string HudWinCoins = "hud.win_coins";
    public const string HudWinCoinsMastery = "hud.win_coins_mastery";
    public const string HudWinCoinClearTag = "hud.win_coin_clear_tag";
    public const string HudWinCoinMasteryTag = "hud.win_coin_mastery_tag";
    public const string HudWinCoinReplayTag = "hud.win_coin_replay_tag";
    public const string HudWinCoinCapReached = "hud.win_coin_cap_reached";

    public const string ShopTitle = "shop.title";
    public const string ShopTabRiver = "shop.tab.river";
    public const string ShopTabBoat = "shop.tab.boat";
    public const string ShopTabProp = "shop.tab.prop";
    public const string ShopTabVfx = "shop.tab.vfx";
    public const string ShopBtnEquipped = "shop.btn.equipped";
    public const string ShopBtnEquip = "shop.btn.equip";
    public const string ShopBtnBuy = "shop.btn.buy";
    public const string ShopBtnLockedPrice = "shop.btn.locked_price";
    public const string ShopBtnStackFull = "shop.btn.stack_full";
    public const string ShopOwnedCount = "shop.owned_count";
    public const string ShopPreviewing = "shop.previewing";
    public const string ShopExclusiveDay7 = "shop.tag.day7";
    public const string ShopToastBought = "shop.toast.bought";
    public const string ShopToastEquipped = "shop.toast.equipped";
    public const string ShopToastNeedCoins = "shop.toast.need_coins";
    public const string ShopToastFreezeBought = "shop.toast.freeze_bought";
    public const string ShopToastFreezeFull = "shop.toast.freeze_full";

    public const string DailyTitle = "daily.title";
    public const string DailySubtitle = "daily.subtitle";
    public const string DailyWeekBadge = "daily.week_badge";
    public const string DailyDateRange = "daily.date_range";
    public const string DailyWeekdayMon = "daily.weekday.mon";
    public const string DailyWeekdayTue = "daily.weekday.tue";
    public const string DailyWeekdayWed = "daily.weekday.wed";
    public const string DailyWeekdayThu = "daily.weekday.thu";
    public const string DailyWeekdayFri = "daily.weekday.fri";
    public const string DailyWeekdaySat = "daily.weekday.sat";
    public const string DailyWeekdaySun = "daily.weekday.sun";
    public const string DailyDayLabel = "daily.day_label";
    public const string DailyClaimedTag = "daily.tag.claimed";
    public const string DailyTodayTag = "daily.tag.today";
    public const string DailyMissedTag = "daily.tag.missed";
    public const string DailyPassedTag = "daily.tag.passed";
    public const string DailyProtectedTag = "daily.tag.protected";
    public const string DailySundayBadge = "daily.sunday_badge";
    public const string DailyClaimBtn = "daily.btn.claim";
    public const string DailyClaimWeekdayBtn = "daily.btn.claim_weekday";
    public const string DailyClaimedCountdown = "daily.btn.countdown";
    public const string DailyFreezeSavedBanner = "daily.banner.freeze_saved";
    public const string DailyMissedTitle = "daily.banner.missed";
    public const string DailyRecoverBtn = "daily.btn.recover";
    public const string DailyRestartBtn = "daily.btn.restart";
    public const string DailyClockTampered = "daily.banner.tampered";
    public const string DailyTotalLogins = "daily.total_logins";
    public const string DailyMilestoneNext = "daily.milestone.next";
    public const string DailyMilestoneDone = "daily.milestone.done";
    public const string DailyToastClaimed = "daily.toast.claimed";
    public const string DailyToastClaimedItem = "daily.toast.claimed_item";
    public const string DailyToastMilestone = "daily.toast.milestone";
    public const string DailyRewardCoinsShort = "daily.reward.coins_short";
    public const string DailyRewardFreezeShort = "daily.reward.freeze_short";
    public const string DailyRewardLotusWeek1 = "daily.reward.lotus_week1";
    public const string DailyRewardWeek2Chest = "daily.reward.week2_chest";
    public const string DailyFreezeInfoTip = "daily.freeze_info_tip";
    public const string DailySundayInfoTip = "daily.sunday_info_tip";
    public const string DailyFreezeBadge = "daily.freeze_badge";
    public const string DailyToastCatchUp = "daily.toast.catch_up";
  }
}