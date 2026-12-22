using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using GheGame.Contracts.Audio;
using GheGame.Contracts.Localization;
using GheGame.Contracts.Navigation;
using GheGame.Contracts.Tutorial;
using GheGame.Contracts.UI;
using GheGame.Game.Audio;
using GheGame.Game.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  public sealed partial class RadioWheelUI : MonoBehaviour, IRadioWheelView
  {
    // ==================== TRACK MANAGEMENT MODALS ====================

    private void HideAllModalBoxes()
    {
      if (contextBox != null) contextBox.SetActive(false);
      if (renameBox != null) renameBox.SetActive(false);
      if (confirmBox != null) confirmBox.SetActive(false);
      if (replaceBox != null) replaceBox.SetActive(false);
    }

    private void OpenContextActionsModal(int slotIndex)
    {
      RadioService.RadioSlotView slot = RadioService.Slots[slotIndex];
      CloseAllModals();

      SetModalOpen(true);
      _activeModalBox = contextBox;
      _activeContextSlot = slotIndex;
      if (modalBackdrop != null)
      {
        modalBackdrop.SetActive(true);
        modalBackdrop.transform.SetAsLastSibling();
      }
      if (contextBox != null) contextBox.SetActive(true);
      if (txtContextTitle != null)
      {
        string title = RadioService.GetTrackDisplayTitle(slot);
        txtContextTitle.text = string.IsNullOrWhiteSpace(title) ? _loc.Get(LocKey.RadioTitle) : title;
      }

      bool isDefault = slot.IsDefault;
      if (btnActionToggleHide != null) btnActionToggleHide.gameObject.SetActive(isDefault);
      if (btnActionRename != null) btnActionRename.gameObject.SetActive(!isDefault);
      if (btnActionReplace != null) btnActionReplace.gameObject.SetActive(!isDefault);
      if (btnActionDelete != null) btnActionDelete.gameObject.SetActive(!isDefault);

      _loc.Apply(txtActionToggleHide, slot.IsHidden ? LocKey.RadioActionShow : LocKey.RadioActionHide);
      _loc.Apply(txtActionRename, LocKey.RadioActionRename);
      _loc.Apply(txtActionReplace, LocKey.RadioActionReplace);
      _loc.Apply(txtActionDelete, LocKey.RadioActionDelete);
      _loc.Apply(txtActionCancel, LocKey.RadioCancel);

      FitModalToBackdrop(contextBox);
    }

    private void OpenRenameModal(string initialValue, Action<string> onConfirm, Action onCancel)
    {
      CloseAllModals();
      SetModalOpen(true);
      _activeModalBox = renameBox;
      _onRenameConfirmed = onConfirm;
      _onRenameCancelled = onCancel;

      if (modalBackdrop != null)
      {
        modalBackdrop.SetActive(true);
        modalBackdrop.transform.SetAsLastSibling();
      }
      if (renameBox != null) renameBox.SetActive(true);

      _loc.Apply(txtRenameHeader, LocKey.RadioRenameTitle);
      _loc.Apply(txtRenamePlaceholder, LocKey.RadioNamePlaceholder);
      _loc.Apply(txtRenameSave, LocKey.RadioSave);
      _loc.Apply(txtRenameCancel, LocKey.RadioCancel);

      if (inputRename != null)
      {
        inputRename.characterLimit = 36;
        inputRename.text = initialValue ?? string.Empty;
        inputRename.ActivateInputField();
        inputRename.Select();
      }
      FitModalToBackdrop(renameBox);
    }

    private void OpenConfirmDeleteModal(int slotIndex)
    {
      RadioService.RadioSlotView slot = RadioService.Slots[slotIndex];
      CloseAllModals();
      SetModalOpen(true);
      _activeModalBox = confirmBox;
      _onDeleteConfirmed = () => RadioService.DeleteCustomTrack(slotIndex);

      if (modalBackdrop != null)
      {
        modalBackdrop.SetActive(true);
        modalBackdrop.transform.SetAsLastSibling();
      }
      if (confirmBox != null) confirmBox.SetActive(true);

      _loc.Apply(txtConfirmTitle, LocKey.RadioDeleteTitle);
      _loc.ApplyFormat(txtConfirmBody, LocKey.RadioDeleteConfirm, RadioService.GetTrackDisplayTitle(slot));
      _loc.Apply(txtConfirmOk, LocKey.RadioActionDelete);
      _loc.Apply(txtConfirmCancel, LocKey.RadioCancel);
      FitModalToBackdrop(confirmBox);
    }

    private void OpenReplaceFullModal(Action<int> onPickedSlot)
    {
      CloseAllModals();
      SetModalOpen(true);
      _activeModalBox = replaceBox;
      _onReplaceSlotPicked = onPickedSlot;

      if (modalBackdrop != null)
      {
        modalBackdrop.SetActive(true);
        modalBackdrop.transform.SetAsLastSibling();
      }
      if (replaceBox != null) replaceBox.SetActive(true);

      _loc.Apply(txtReplaceTitle, LocKey.RadioReplaceFullTitle);
      _loc.Apply(txtReplaceDesc, LocKey.RadioReplaceFullDesc);
      _loc.Apply(txtReplaceCancel, LocKey.RadioCancel);

      IReadOnlyList<RadioService.RadioSlotView> slots = RadioService.Slots;
      for (int i = 0; i < RadioService.MaxCustomSlots; i++)
      {
        int slotIdx = RadioService.DefaultTrackCount + i;
        _replaceSlotIndices[i] = slotIdx;
        if (replaceSlotLabels != null && i < replaceSlotLabels.Length && replaceSlotLabels[i] != null)
        {
          replaceSlotLabels[i].text = $"{i + 1}. {RadioService.GetTrackDisplayTitle(slots[slotIdx])}";
        }
      }
      FitModalToBackdrop(replaceBox);
    }

    public void CloseAllModals()
    {
      Action cancelPending = _onRenameCancelled;
      _onRenameCancelled = null;
      _onRenameConfirmed = null;
      _onDeleteConfirmed = null;
      _onReplaceSlotPicked = null;
      _activeContextSlot = -1;

      SetModalOpen(false);
      _activeModalBox = null;
      HideAllModalBoxes();
      if (modalBackdrop != null) modalBackdrop.SetActive(false);

      cancelPending?.Invoke();
    }

    private void FitModalToBackdrop(GameObject modalBox)
    {
      _lastScreenW = Screen.width;
      _lastScreenH = Screen.height;
      if (modalBox == null || modalBackdrop == null) return;
      if (!(modalBackdrop.transform is RectTransform backRt) || !(modalBox.transform is RectTransform boxRt)) return;

      float w = backRt.rect.width;
      float h = backRt.rect.height;
      if (w > 1f && h > 1f && boxRt.sizeDelta.x > 1f && boxRt.sizeDelta.y > 1f)
      {
        float s = Mathf.Min(1f, (w - 40f) / boxRt.sizeDelta.x, (h - 80f) / boxRt.sizeDelta.y);
        boxRt.localScale = Vector3.one * Mathf.Max(0.60f, s);
      }
    }

  }
}
