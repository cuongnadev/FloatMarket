using GheGame.Contracts.Localization;
using GheGame.Core;
using GheGame.Game.Economy;
using GheGame.Game.Localization;

namespace GheGame.Game.UI
{
  public readonly struct HudWinFeedback
  {
    public readonly bool ShowCoinBanner;
    public readonly string ToastMessage;
    public readonly float ToastDuration;
    public readonly string CoinAmountText;
    public readonly string CoinSubText;

    public HudWinFeedback(
      bool showCoinBanner,
      string toastMessage,
      float toastDuration,
      string coinAmountText,
      string coinSubText)
    {
      ShowCoinBanner = showCoinBanner;
      ToastMessage = toastMessage;
      ToastDuration = toastDuration;
      CoinAmountText = coinAmountText;
      CoinSubText = coinSubText;
    }
  }

  /// <summary>
  /// Pure C# presentation logic extracted from GameplayHUDController so status messages,
  /// win-reward banners, hint badge formatting, and mode IDs can be unit-tested in EditMode.
  /// </summary>
  public sealed class GameplayHudPresenter
  {
    public static string GetModeTargetId(EditToolMode mode)
    {
      switch (mode)
      {
        case EditToolMode.Anchor: return "btn_mode_anchor";
        case EditToolMode.Erase: return "btn_mode_erase";
        default: return "btn_mode_place";
      }
    }

    public static string FormatHintBadge(bool isFreeHint, int count, ILocalizationService loc, out bool isEmpty)
    {
      if (isFreeHint)
      {
        isEmpty = false;
        return loc != null ? loc.Get(LocKey.HudHintFree) : LocKey.HudHintFree;
      }

      isEmpty = count <= 0;
      return count.ToString();
    }

    public static HudWinFeedback BuildWinFeedback(
      LevelCoinRewardResult coins,
      bool isChapterEnd,
      int chapterNumber,
      bool hasWinBannerPanel,
      ILocalizationService loc)
    {
      string Get(string key) => loc != null ? loc.Get(key) : key;
      string Fmt(string key, params object[] args) => loc != null ? loc.Format(key, args) : key;

      string chapterTitle = Get(chapterNumber == 1 ? LocKey.Chapter1Tab : LocKey.Chapter2Tab);
      string coinAmount = $"+{coins.TotalCoins} {Get(LocKey.CoinUnit)}";
      string coinSub;
      if (coins.NoHintBonusCoins > 0)
      {
        coinSub = Fmt(LocKey.HudWinCoinMasteryTag, coins.NoHintBonusCoins);
      }
      else if (coins.ReplayCoins > 0)
      {
        coinSub = Get(LocKey.HudWinCoinReplayTag);
      }
      else
      {
        coinSub = Get(LocKey.HudWinCoinClearTag);
      }

      if (coins.TotalCoins > 0 && hasWinBannerPanel)
      {
        string toast = isChapterEnd ? Fmt(LocKey.HudWinChapterToast, chapterTitle) : string.Empty;
        return new HudWinFeedback(true, toast, isChapterEnd ? 4f : -1f, coinAmount, coinSub);
      }

      if (isChapterEnd)
      {
        string msg = Fmt(LocKey.HudWinChapterToast, chapterTitle);
        if (coins.TotalCoins > 0) msg += $"\n+{coins.TotalCoins} {Get(LocKey.CoinUnit)}";
        return new HudWinFeedback(false, msg, 4f, coinAmount, coinSub);
      }

      if (coins.NoHintBonusCoins > 0)
      {
        int baseEarned = coins.FirstClearCoins + coins.ReplayCoins;
        return new HudWinFeedback(false, Fmt(LocKey.HudWinCoinsMastery, baseEarned, coins.NoHintBonusCoins), -1f, coinAmount, coinSub);
      }

      if (coins.TotalCoins > 0)
      {
        return new HudWinFeedback(false, Fmt(LocKey.HudWinCoins, coins.TotalCoins), -1f, coinAmount, coinSub);
      }

      return new HudWinFeedback(false, Get(LocKey.HudWinCoinCapReached), -1f, coinAmount, coinSub);
    }
  }
}
