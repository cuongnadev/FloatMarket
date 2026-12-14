using System;
using GheGame.Game.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Prefab view component representing a single calendar weekday slot inside Panel_DailyRewards.
  /// All child UI references are authored in Unity Prefab Inspector (zero runtime UI generation).
  /// </summary>
  public sealed class DailyDaySlotView : MonoBehaviour
  {
    [SerializeField] private Image frameImg;
    [SerializeField] private Image fillImg;
    [SerializeField] private TMP_Text txtWeekdayDate;
    [SerializeField] private TMP_Text txtReward;
    [SerializeField] private TMP_Text txtStatus;
    [SerializeField] private Image imgEmblem;
    [SerializeField] private Image imgCheckIcon;
    [SerializeField] private GameObject badgeObj;
    [SerializeField] private TMP_Text txtBadge;
    [SerializeField] private Button slotBtn;
    [SerializeField] private GameObject infoHintBadge;

    private Action _onTapped;
    private bool _listenerWired;

    public Vector3 EmblemWorldPosition => imgEmblem != null ? imgEmblem.transform.position : transform.position;

    public void ConfigureInfoTap(bool showInfoBadge, Action onTapped)
    {
      _onTapped = onTapped;
      if (infoHintBadge != null) infoHintBadge.SetActive(showInfoBadge);
      if (slotBtn != null)
      {
        slotBtn.interactable = onTapped != null;
        if (!_listenerWired)
        {
          _listenerWired = true;
          slotBtn.onClick.AddListener(() => _onTapped?.Invoke());
        }
      }
    }

    public void Bind(
      DailySlotSnapshot slot,
      Sprite emblemSprite,
      Color emblemTint,
      Color frameColor,
      Color fillColor,
      string weekdayDateText,
      string rewardText,
      string statusText,
      Color statusColor,
      Sprite checkSprite,
      bool showCheckIcon,
      string badgeText = null)
    {
      if (frameImg != null) frameImg.color = frameColor;
      if (fillImg != null) fillImg.color = fillColor;
      if (txtWeekdayDate != null) txtWeekdayDate.text = weekdayDateText ?? string.Empty;
      if (txtReward != null) txtReward.text = rewardText ?? string.Empty;

      if (imgEmblem != null && emblemSprite != null)
      {
        imgEmblem.sprite = emblemSprite;
        imgEmblem.color = emblemTint;
      }

      if (txtStatus != null)
      {
        txtStatus.text = statusText ?? string.Empty;
        txtStatus.color = statusColor;
      }

      if (imgCheckIcon != null)
      {
        imgCheckIcon.gameObject.SetActive(showCheckIcon && checkSprite != null);
        if (checkSprite != null) imgCheckIcon.sprite = checkSprite;
      }

      if (badgeObj != null)
      {
        bool showBadge = !string.IsNullOrEmpty(badgeText);
        badgeObj.SetActive(showBadge);
        if (showBadge && txtBadge != null) txtBadge.text = badgeText;
      }
    }
  }
}
