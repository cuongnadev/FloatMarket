#if UNITY_5_3_OR_NEWER
using GheGame.Game.Audio;
using GheGame.Game.Localization;
using NUnit.Framework;

namespace GheGame.Tests.EditMode
{
  [TestFixture]
  public class RadioPlaylistLogicTests
  {
    [Test]
    public void FreeCustomSlot_And_HiddenDefault_BehavesCorrectly()
    {
      var logic = new RadioPlaylistLogic();
      for (int i = 0; i < 4; i++) logic.SetSlotTrack(i, $"default_0{i + 1}", true);
      logic.SetSlotTrack(4, "custom_1", true);

      Assert.AreEqual(5, logic.GetFreeCustomSlotIndex());
      Assert.IsFalse(logic.IsDefaultHidden("default_01"));
      logic.SetDefaultHidden("default_01", true);
      Assert.IsTrue(logic.IsDefaultHidden("default_01"));
      Assert.AreEqual("default_02", logic.ResolveNextPlayableTrackId(null));
    }

    [Test]
    public void AudioExtension_And_WheelPresenter_Routing()
    {
      Assert.IsTrue(RadioPlaylistLogic.IsSupportedAudioExtension(".mp3"));
      Assert.IsTrue(RadioPlaylistLogic.IsSupportedAudioExtension(".OGG"));
      Assert.IsTrue(RadioPlaylistLogic.IsSupportedAudioExtension(".wav"));
      Assert.IsFalse(RadioPlaylistLogic.IsSupportedAudioExtension(".txt"));

      Assert.AreEqual("—", RadioWheelPresenter.GetSlotBadge(4, false, true, 4));
      Assert.AreEqual("2", RadioWheelPresenter.GetSlotBadge(1, true, false, 4));
      Assert.AreEqual("M1", RadioWheelPresenter.GetSlotBadge(4, false, false, 4));

      Assert.AreEqual(LocKey.RadioAddSlot, RadioWheelPresenter.GetCenterHintLocKey(true, false, false));
      Assert.AreEqual(LocKey.RadioHiddenTag, RadioWheelPresenter.GetCenterHintLocKey(false, true, true));
      Assert.AreEqual(LocKey.RadioNoAudioFile, RadioWheelPresenter.GetCenterHintLocKey(false, false, false));
      Assert.AreEqual(LocKey.RadioHoldHint, RadioWheelPresenter.GetCenterHintLocKey(false, false, true));

      Assert.AreEqual(RadioSlotTapAction.Ignore, RadioWheelPresenter.ClassifySlotTap(4, 8, true, false, 4));
      Assert.AreEqual(RadioSlotTapAction.PickFreeCustomSlot, RadioWheelPresenter.ClassifySlotTap(7, 8, false, true, 5));
      Assert.AreEqual(RadioSlotTapAction.OpenReplaceFullModal, RadioWheelPresenter.ClassifySlotTap(7, 8, false, true, -1));
      Assert.AreEqual(RadioSlotTapAction.SelectTrack, RadioWheelPresenter.ClassifySlotTap(1, 8, false, false, 5));
    }
  }
}
#endif
