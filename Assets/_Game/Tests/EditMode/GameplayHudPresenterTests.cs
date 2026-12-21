#if UNITY_5_3_OR_NEWER
using GheGame.Core;
using GheGame.Game.Economy;
using GheGame.Game.Localization;
using GheGame.Game.UI;
using NUnit.Framework;

namespace GheGame.Tests.EditMode
{
  [TestFixture]
  public class GameplayHudPresenterTests
  {
    [Test]
    public void ModeTargetIds_And_HintBadge_FormatCorrectly()
    {
      Assert.AreEqual("btn_mode_place", GameplayHudPresenter.GetModeTargetId(EditToolMode.Place));
      Assert.AreEqual("btn_mode_erase", GameplayHudPresenter.GetModeTargetId(EditToolMode.Erase));
      Assert.AreEqual("btn_mode_anchor", GameplayHudPresenter.GetModeTargetId(EditToolMode.Anchor));

      string freeText = GameplayHudPresenter.FormatHintBadge(true, 0, null, out bool freeEmpty);
      Assert.AreEqual(LocKey.HudHintFree, freeText);
      Assert.IsFalse(freeEmpty);

      string emptyText = GameplayHudPresenter.FormatHintBadge(false, 0, null, out bool isEmpty);
      Assert.AreEqual("0", emptyText);
      Assert.IsTrue(isEmpty);

      string countText = GameplayHudPresenter.FormatHintBadge(false, 3, null, out bool notEmpty);
      Assert.AreEqual("3", countText);
      Assert.IsFalse(notEmpty);
    }

    [Test]
    public void BuildWinFeedback_HandlesBanner_Mastery_And_CapReached()
    {
      var mastery = new LevelCoinRewardResult { FirstClearCoins = 40, NoHintBonusCoins = 15 };
      HudWinFeedback banner = GameplayHudPresenter.BuildWinFeedback(mastery, false, 1, hasWinBannerPanel: true, loc: null);
      Assert.IsTrue(banner.ShowCoinBanner);
      Assert.AreEqual(string.Empty, banner.ToastMessage);
      StringAssert.Contains("+55", banner.CoinAmountText);

      HudWinFeedback toastOnly = GameplayHudPresenter.BuildWinFeedback(mastery, false, 1, hasWinBannerPanel: false, loc: null);
      Assert.IsFalse(toastOnly.ShowCoinBanner);
      Assert.AreEqual(LocKey.HudWinCoinsMastery, toastOnly.ToastMessage);

      var capped = new LevelCoinRewardResult();
      HudWinFeedback capFb = GameplayHudPresenter.BuildWinFeedback(capped, false, 1, hasWinBannerPanel: true, loc: null);
      Assert.IsFalse(capFb.ShowCoinBanner);
      Assert.AreEqual(LocKey.HudWinCoinCapReached, capFb.ToastMessage);
    }
  }
}
#endif
