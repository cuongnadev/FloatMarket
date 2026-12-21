using System.Collections.Generic;
using GheGame.Contracts.Audio;
using GheGame.Game.Localization;

namespace GheGame.Game.Audio
{
  public enum RadioSlotTapAction
  {
    Ignore = 0,
    SelectTrack = 1,
    PickFreeCustomSlot = 2,
    OpenReplaceFullModal = 3
  }

  /// <summary>
  /// Pure C# presenter extracted from RadioWheelUI so slot labeling, hold-hint selection,
  /// and tap routing can be verified in EditMode without Canvas/TMP objects.
  /// </summary>
  public sealed class RadioWheelPresenter
  {
    public static string GetSlotBadge(int slotIndex, bool isDefault, bool isEmpty, int defaultTrackCount)
    {
      if (isEmpty) return "—";
      return isDefault ? (slotIndex + 1).ToString() : $"M{slotIndex - defaultTrackCount + 1}";
    }

    public static string GetCenterHintLocKey(bool isAddButton, bool isHidden, bool hasAudioClip)
    {
      if (isAddButton) return LocKey.RadioAddSlot;
      if (isHidden) return LocKey.RadioHiddenTag;
      if (!hasAudioClip) return LocKey.RadioNoAudioFile;
      return LocKey.RadioHoldHint;
    }

    public static RadioSlotTapAction ClassifySlotTap(
      int slotIndex,
      int slotCount,
      bool isEmpty,
      bool isAddButton,
      int freeCustomSlotIndex)
    {
      if (slotIndex < 0 || slotIndex >= slotCount || isEmpty)
      {
        return RadioSlotTapAction.Ignore;
      }

      if (isAddButton)
      {
        return freeCustomSlotIndex >= 0
          ? RadioSlotTapAction.PickFreeCustomSlot
          : RadioSlotTapAction.OpenReplaceFullModal;
      }

      return RadioSlotTapAction.SelectTrack;
    }

    public static int ResolveCenterSlotIndex(
      int previewIndex,
      IReadOnlyList<RadioSlotInfo> slots,
      string activeTrackId)
    {
      if (slots == null || slots.Count == 0) return -1;
      if (previewIndex >= 0 && previewIndex < slots.Count && slots[previewIndex] != null && !slots[previewIndex].IsEmpty)
      {
        return previewIndex;
      }

      if (!string.IsNullOrEmpty(activeTrackId))
      {
        for (int i = 0; i < slots.Count; i++)
        {
          if (slots[i] != null && !slots[i].IsEmpty && slots[i].TrackId == activeTrackId)
          {
            return i;
          }
        }
      }

      return -1;
    }
  }
}
