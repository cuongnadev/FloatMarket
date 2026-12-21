using System;
using System.Collections;
using GheGame.Contracts.Economy;
using GheGame.Game.Audio;
using GheGame.Game.Economy;
using GheGame.Game.Gameplay;
using GheGame.Game.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Authored Prefab controller for the "Chợ Sớm Mỗi Ngày" Daily Rewards calendar popup:
  /// - Binds Mon-Sun calendar slots (with real dates &amp; weekly recurrence indicator)
  /// - Highlights today's reward, Sunday Grand Reward (Week 1 Lotus Pole -> Week 2+ 400 Coins + 1 Freeze)
  /// - Displays Streak Freeze auto-protection, 80-Coin missed-day catch-up, and cumulative milestones
  /// - Uses Unity Prefab hierarchy cleanly with zero runtime UI layout construction and zero per-frame GC.
  /// </summary>
  public sealed class DailyRewardPopupUI : MonoBehaviour
  {
    private static readonly string[] WeekdayKeys =
    {
      LocKey.DailyWeekdayMon,
      LocKey.DailyWeekdayTue,
      LocKey.DailyWeekdayWed,
      LocKey.DailyWeekdayThu,
      LocKey.DailyWeekdayFri,
      LocKey.DailyWeekdaySat,
      LocKey.DailyWeekdaySun
    };

    private static readonly Color InkDark = new Color(0.176f, 0.129f, 0.094f, 1f);
    private static readonly Color InkMuted = new Color(0.45f, 0.36f, 0.28f, 1f);
    private static readonly Color SlotUpcomingBg = new Color(1.00f, 0.985f, 0.935f, 1f);
    private static readonly Color SlotClaimedBg = new Color(0.90f, 0.93f, 0.85f, 0.98f);
    private static readonly Color SlotTodayBg = new Color(1.00f, 0.945f, 0.78f, 1f);
    private static readonly Color SlotMissedBg = new Color(0.97f, 0.91f, 0.87f, 0.96f);
    private static readonly Color SlotPassedBg = new Color(0.93f, 0.90f, 0.84f, 0.86f);
    private static readonly Color BorderNormal = new Color(0.80f, 0.68f, 0.48f, 1f);
    private static readonly Color BorderToday = new Color(0.95f, 0.68f, 0.12f, 1f);
    private static readonly Color BorderClaimed = new Color(0.38f, 0.68f, 0.38f, 1f);
    private static readonly Color BorderMissed = new Color(0.76f, 0.44f, 0.34f, 0.90f);
    private static readonly Color BorderPassed = new Color(0.75f, 0.70f, 0.62f, 0.70f);
    private static readonly Color StatusClaimedCol = new Color(0.14f, 0.50f, 0.22f, 1f);
    private static readonly Color StatusTodayCol = new Color(0.76f, 0.36f, 0.06f, 1f);
    private static readonly Color StatusMissedCol = new Color(0.72f, 0.24f, 0.18f, 1f);
    private static readonly Color StatusFreezeCol = new Color(0.12f, 0.46f, 0.72f, 1f);

    [Header("Root & Frame")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform boxRt;
    [SerializeField] private Button btnClose;
    [SerializeField] private TMP_Text txtTitle;
    [SerializeField] private TMP_Text txtWeekBadge;
    [SerializeField] private Button btnFreezeBadge;
    [SerializeField] private TMP_Text txtFreezeBadge;
    [SerializeField] private TMP_Text txtDateRange;

    [Header("Status Banners")]
    [SerializeField] private GameObject bannerFreezeSaved;
    [SerializeField] private TMP_Text txtFreezeSaved;
    [SerializeField] private GameObject bannerMissedPrompt;
    [SerializeField] private TMP_Text txtMissedPrompt;
    [SerializeField] private Button btnRecover;
    [SerializeField] private Image imgRecover;
    [SerializeField] private TMP_Text txtRecover;
    [SerializeField] private Button btnRestart;
    [SerializeField] private TMP_Text txtRestart;
    [SerializeField] private GameObject bannerTampered;
    [SerializeField] private TMP_Text txtTampered;

    [Header("Calendar Mon-Sun Slots (Length 7)")]
    [SerializeField] private DailyDaySlotView[] daySlots = new DailyDaySlotView[7];

    [Header("Milestones & CTA")]
    [SerializeField] private TMP_Text txtTotalLogins;
    [SerializeField] private TMP_Text txtMilestoneNext;
    [SerializeField] private RectTransform milestoneFillRt;
    [SerializeField] private GameObject claimRowObj;
    [SerializeField] private Button btnClaim;
    [SerializeField] private Image imgClaim;
    [SerializeField] private Image imgClaimCoin;
    [SerializeField] private TMP_Text txtClaim;

    [Header("Inline Toast")]
    [SerializeField] private GameObject toastGo;
    [SerializeField] private TMP_Text txtToast;

    [Header("Sprites")]
    [SerializeField] private Sprite sprBtnGreen;
    [SerializeField] private Sprite sprBtnCream;
    [SerializeField] private Sprite sprIconCoin;
    [SerializeField] private Sprite sprIconFreeze;
    [SerializeField] private Sprite sprIconLotus;
    [SerializeField] private Sprite sprIconChest;
    [SerializeField] private Sprite sprIconCheck;

    private readonly DailySlotSnapshot[] _slotBuffer = new DailySlotSnapshot[7];
    private readonly char[] _countdownBuf = new char[64];
    private IEconomyService _economy;
    private IDailyRewardService _daily;
    private IShopService _shop;

    public void InitializeServices(IEconomyService economy, IShopService shop, IDailyRewardService daily)
    {
      _economy = economy;
      _shop = shop;
      _daily = daily;
    }
    private Action _onStateMutated;
    private Action<int, Vector3, int, int> _onCoinsClaimed;

    private Coroutine _animRoutine;
    private Coroutine _toastRoutine;
    private float _fitScale = 1f;
    private float _countdownAccum;
    private int _lastScreenW;
    private int _lastScreenH;
    private bool _isClaimedCooldown;
    private bool _listenersWired;

    public bool IsOpen => gameObject.activeSelf;

    public void SetOnStateMutated(Action onStateMutated)
    {
      _onStateMutated = onStateMutated;
    }

    public void SetOnCoinsClaimed(Action<int, Vector3, int, int> onCoinsClaimed)
    {
      _onCoinsClaimed = onCoinsClaimed;
    }

    private void Awake()
    {
      WireListenersOnce();
    }

    private void WireListenersOnce()
    {
      if (_listenersWired) return;
      _listenersWired = true;

      if (btnClose != null) btnClose.onClick.AddListener(Close);
      if (btnFreezeBadge != null) btnFreezeBadge.onClick.AddListener(OnFreezeBadgeClicked);
      if (btnClaim != null) btnClaim.onClick.AddListener(OnClaimClicked);
      if (btnRecover != null) btnRecover.onClick.AddListener(OnRecoverClicked);
      if (btnRestart != null) btnRestart.onClick.AddListener(OnRestartClicked);
    }

    private void OnEnable()
    {
      LocalizationUtils.OnLanguageChanged += Refresh;
    }

    private void OnDisable()
    {
      LocalizationUtils.OnLanguageChanged -= Refresh;
    }

    private void OnDestroy()
    {
      if (btnClose != null) btnClose.onClick.RemoveAllListeners();
      if (btnFreezeBadge != null) btnFreezeBadge.onClick.RemoveAllListeners();
      if (btnClaim != null) btnClaim.onClick.RemoveAllListeners();
      if (btnRecover != null) btnRecover.onClick.RemoveAllListeners();
      if (btnRestart != null) btnRestart.onClick.RemoveAllListeners();
      _listenersWired = false;
    }

    private void Update()
    {
      if (!gameObject.activeSelf) return;

      if (Screen.width != _lastScreenW || Screen.height != _lastScreenH)
      {
        UpdateFitScale();
        if (_animRoutine == null && boxRt != null)
        {
          boxRt.localScale = Vector3.one * _fitScale;
        }
      }

      if (_isClaimedCooldown && _daily != null)
      {
        _countdownAccum += Time.unscaledDeltaTime;
        if (_countdownAccum >= 1.0f)
        {
          _countdownAccum = 0f;
          DailyStateSnapshot snap = _daily.GetState();
          if (snap.Status == DailyRewardStatus.ClaimedToday)
          {
            UpdateCountdownLabel(snap.TimeUntilNextClaim);
          }
          else
          {
            Refresh();
          }
        }
      }
    }

    public void Open()
    {
      WireListenersOnce();
      _economy ??= EconomyServiceBridge.Economy;
      _daily ??= EconomyServiceBridge.Daily;
      _shop ??= EconomyServiceBridge.Shop;
      _daily.TouchClockHighWaterMark();

      if (!gameObject.activeSelf)
      {
        gameObject.SetActive(true);
      }

      Refresh();

      if (toastGo != null) toastGo.SetActive(false);
      if (_animRoutine != null) StopCoroutine(_animRoutine);
      _animRoutine = StartCoroutine(AnimateRoutine(opening: true));
    }

    public void Close()
    {
      if (!gameObject.activeSelf) return;
      AudioManager.PlayButtonClick();
      if (!gameObject.activeInHierarchy)
      {
        gameObject.SetActive(false);
        return;
      }
      if (_animRoutine != null) StopCoroutine(_animRoutine);
      _animRoutine = StartCoroutine(AnimateRoutine(opening: false));
    }

    public void Refresh()
    {
      _daily ??= EconomyServiceBridge.Daily;
      _shop ??= EconomyServiceBridge.Shop;
      if (_daily == null) return;

      DailyStateSnapshot state = _daily.GetState();
      _daily.GetWeekSlots(_slotBuffer);

      LocalizationUtils.Apply(txtTitle, LocKey.DailyTitle);
      if (txtWeekBadge != null)
      {
        txtWeekBadge.text = LocalizationUtils.Format(LocKey.DailyWeekBadge, state.WeekNumber);
      }
      if (txtFreezeBadge != null)
      {
        txtFreezeBadge.text = LocalizationUtils.Format(LocKey.DailyFreezeBadge, state.StreakFreezes, state.MaxStreakFreezes);
      }
      if (txtDateRange != null)
      {
        string startStr = state.WeekStartDate.ToString("dd/MM");
        string endStr = state.WeekEndDate.ToString("dd/MM");
        txtDateRange.text = LocalizationUtils.Format(LocKey.DailyDateRange, startStr, endStr);
      }

      bool showFreezeBanner = state.Status == DailyRewardStatus.AutoProtectedByFreeze;
      bool showMissedBanner = state.Status == DailyRewardStatus.MissedOneDayPrompt;
      bool showTamperBanner = state.Status == DailyRewardStatus.ClockTampered;

      if (bannerFreezeSaved != null) bannerFreezeSaved.SetActive(showFreezeBanner);
      if (bannerMissedPrompt != null) bannerMissedPrompt.SetActive(showMissedBanner);
      if (bannerTampered != null) bannerTampered.SetActive(showTamperBanner);

      if (showFreezeBanner && txtFreezeSaved != null)
      {
        LocalizationUtils.Apply(txtFreezeSaved, LocKey.DailyFreezeSavedBanner);
      }

      if (showMissedBanner)
      {
        string missedName = string.Empty;
        if (state.MissedDayIndex >= 0 && state.MissedDayIndex < 7)
        {
          DateTime missedDate = state.MissedDayInPreviousWeek
            ? state.WeekStartDate.AddDays(-1)
            : _slotBuffer[state.MissedDayIndex].LocalDate;
          missedName = $"{LocalizationUtils.Get(WeekdayKeys[state.MissedDayIndex])} {missedDate:dd/MM}";
        }
        if (txtMissedPrompt != null)
        {
          txtMissedPrompt.text = LocalizationUtils.Format(LocKey.DailyMissedTitle, missedName, state.RecoverCostCoins);
        }
        if (txtRecover != null)
        {
          txtRecover.text = LocalizationUtils.Format(LocKey.DailyRecoverBtn, state.RecoverCostCoins);
        }
        if (txtRestart != null) LocalizationUtils.Apply(txtRestart, LocKey.DailyRestartBtn);
        if (btnRecover != null) btnRecover.interactable = state.CanRecoverWithCoins;
        if (imgRecover != null)
        {
          imgRecover.color = state.CanRecoverWithCoins ? Color.white : new Color(0.82f, 0.79f, 0.74f, 0.85f);
        }
      }

      if (showTamperBanner && txtTampered != null)
      {
        LocalizationUtils.Apply(txtTampered, LocKey.DailyClockTampered);
      }

      // Tight dynamic height matching active banner state so there is never an empty void at the bottom
      if (boxRt != null)
      {
        float targetHeight = showMissedBanner ? 1270f : ((showFreezeBanner || showTamperBanner) ? 1200f : 1100f);
        boxRt.sizeDelta = new Vector2(boxRt.sizeDelta.x > 100f ? boxRt.sizeDelta.x : 960f, targetHeight);
        UpdateFitScale();
        if (_animRoutine == null) boxRt.localScale = Vector3.one * _fitScale;
      }

      // Bind all 7 calendar slots (Mon -> Sun)
      for (int i = 0; i < 7 && i < daySlots.Length; i++)
      {
        DailyDaySlotView slotView = daySlots[i];
        if (slotView == null) continue;

        DailySlotSnapshot slot = _slotBuffer[i];
        string weekdayName = LocalizationUtils.Get(WeekdayKeys[i]);
        string headerLabel = $"{weekdayName} · {slot.LocalDate:dd/MM}";

        Sprite emblem;
        string rewardText;
        if (i == 6)
        {
          bool hasLotusReward = !string.IsNullOrEmpty(slot.RewardItemId);
          emblem = hasLotusReward && sprIconLotus != null
            ? sprIconLotus
            : (sprIconChest != null ? sprIconChest : sprIconCoin);
          rewardText = hasLotusReward
            ? LocalizationUtils.Get(LocKey.DailyRewardLotusWeek1)
            : LocalizationUtils.Get(LocKey.DailyRewardWeek2Chest);
        }
        else if (slot.StreakFreezes > 0)
        {
          emblem = sprIconFreeze != null ? sprIconFreeze : sprIconCoin;
          rewardText = LocalizationUtils.Format(LocKey.DailyRewardFreezeShort, slot.Coins);
        }
        else
        {
          emblem = sprIconCoin;
          rewardText = LocalizationUtils.Format(LocKey.DailyRewardCoinsShort, slot.Coins);
        }

        ResolveSlotVisuals(
          slot.VisualState,
          out Color frameCol,
          out Color fillCol,
          out string statusText,
          out Color statusCol,
          out bool showCheck,
          out Color emblemTint);

        string badge = i == 6 ? LocalizationUtils.Get(LocKey.DailySundayBadge) : null;
        slotView.Bind(
          slot,
          emblem,
          emblemTint,
          frameCol,
          fillCol,
          headerLabel,
          rewardText,
          statusText,
          statusCol,
          sprIconCheck,
          showCheck,
          badge);

        if (i == 4)
        {
          slotView.ConfigureInfoTap(showInfoBadge: true, () =>
          {
            AudioManager.PlayButtonClick();
            ShowToast(LocalizationUtils.Get(LocKey.DailyFreezeInfoTip));
          });
        }
        else if (i == 6)
        {
          slotView.ConfigureInfoTap(showInfoBadge: false, () =>
          {
            AudioManager.PlayButtonClick();
            ShowToast(LocalizationUtils.Get(LocKey.DailySundayInfoTip));
          });
        }
        else
        {
          slotView.ConfigureInfoTap(showInfoBadge: false, null);
        }
      }

      // Cumulative Total Logins milestone progress bar
      if (txtTotalLogins != null)
      {
        txtTotalLogins.text = LocalizationUtils.Format(LocKey.DailyTotalLogins, state.TotalLogins);
      }

      float fillRatio = 1f;
      if (txtMilestoneNext != null)
      {
        if (state.NextMilestoneTarget > 0)
        {
          txtMilestoneNext.text = LocalizationUtils.Format(
            LocKey.DailyMilestoneNext,
            state.NextMilestoneTarget,
            state.NextMilestoneCoins);
          fillRatio = Mathf.Clamp01((float)state.TotalLogins / state.NextMilestoneTarget);
        }
        else
        {
          LocalizationUtils.Apply(txtMilestoneNext, LocKey.DailyMilestoneDone);
        }
      }

      if (milestoneFillRt != null)
      {
        milestoneFillRt.anchorMax = new Vector2(Mathf.Max(0.04f, fillRatio), 1f);
      }

      // Bottom primary Claim CTA vs Cooldown Countdown
      _isClaimedCooldown = state.Status == DailyRewardStatus.ClaimedToday;
      _countdownAccum = 0f;

      bool showClaimRow = state.CanClaim || state.Status == DailyRewardStatus.ClaimedToday;
      if (claimRowObj != null) claimRowObj.SetActive(showClaimRow);

      if (state.CanClaim && btnClaim != null)
      {
        btnClaim.interactable = true;
        if (imgClaim != null)
        {
          if (sprBtnGreen != null) imgClaim.sprite = sprBtnGreen;
          imgClaim.type = imgClaim.sprite != null && imgClaim.sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
          imgClaim.pixelsPerUnitMultiplier = 1.49f;
          imgClaim.color = Color.white;
        }
        if (imgClaimCoin != null) imgClaimCoin.gameObject.SetActive(true);
        if (txtClaim != null)
        {
          txtClaim.color = Color.white;
          string todayLabel = $"{LocalizationUtils.Get(WeekdayKeys[state.DisplayDayIndex])} ({_slotBuffer[state.DisplayDayIndex].LocalDate:dd/MM})";
          txtClaim.text = LocalizationUtils.Format(LocKey.DailyClaimWeekdayBtn, todayLabel);
        }
      }
      else if (state.Status == DailyRewardStatus.ClaimedToday && btnClaim != null)
      {
        btnClaim.interactable = false;
        if (imgClaim != null)
        {
          if (sprBtnCream != null) imgClaim.sprite = sprBtnCream;
          imgClaim.type = imgClaim.sprite != null && imgClaim.sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
          imgClaim.pixelsPerUnitMultiplier = 1.49f;
          imgClaim.color = new Color(0.94f, 0.91f, 0.84f, 1f);
        }
        if (imgClaimCoin != null) imgClaimCoin.gameObject.SetActive(false);
        if (txtClaim != null) txtClaim.color = InkMuted;
        UpdateCountdownLabel(state.TimeUntilNextClaim);
      }
    }

    private static void ResolveSlotVisuals(
      DailySlotVisualState state,
      out Color frameCol,
      out Color fillCol,
      out string statusText,
      out Color statusCol,
      out bool showCheck,
      out Color emblemTint)
    {
      switch (state)
      {
        case DailySlotVisualState.Claimed:
          frameCol = BorderClaimed;
          fillCol = SlotClaimedBg;
          statusText = LocalizationUtils.Get(LocKey.DailyClaimedTag);
          statusCol = StatusClaimedCol;
          showCheck = true;
          emblemTint = new Color(1f, 1f, 1f, 0.88f);
          break;
        case DailySlotVisualState.ProtectedByFreeze:
          frameCol = StatusFreezeCol;
          fillCol = SlotClaimedBg;
          statusText = LocalizationUtils.Get(LocKey.DailyProtectedTag);
          statusCol = StatusFreezeCol;
          showCheck = true;
          emblemTint = new Color(0.92f, 0.98f, 1f, 0.94f);
          break;
        case DailySlotVisualState.Today:
          frameCol = BorderToday;
          fillCol = SlotTodayBg;
          statusText = LocalizationUtils.Get(LocKey.DailyTodayTag);
          statusCol = StatusTodayCol;
          showCheck = false;
          emblemTint = Color.white;
          break;
        case DailySlotVisualState.Missed:
          frameCol = BorderMissed;
          fillCol = SlotMissedBg;
          statusText = LocalizationUtils.Get(LocKey.DailyMissedTag);
          statusCol = StatusMissedCol;
          showCheck = false;
          emblemTint = new Color(0.75f, 0.72f, 0.68f, 0.68f);
          break;
        case DailySlotVisualState.PastBeforeJoin:
          frameCol = BorderPassed;
          fillCol = SlotPassedBg;
          statusText = LocalizationUtils.Get(LocKey.DailyPassedTag);
          statusCol = InkMuted;
          showCheck = false;
          emblemTint = new Color(0.75f, 0.72f, 0.68f, 0.52f);
          break;
        default:
          frameCol = BorderNormal;
          fillCol = SlotUpcomingBg;
          statusText = string.Empty;
          statusCol = InkDark;
          showCheck = false;
          emblemTint = Color.white;
          break;
      }
    }

    private void UpdateCountdownLabel(TimeSpan remaining)
    {
      if (txtClaim == null) return;
      if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
      int h = Mathf.Clamp((int)remaining.TotalHours, 0, 23);
      int m = remaining.Minutes;
      int s = remaining.Seconds;

      string template = LocalizationUtils.Get(LocKey.DailyClaimedCountdown);
      int phIdx = string.IsNullOrEmpty(template) ? -1 : template.IndexOf("{0}", StringComparison.Ordinal);
      if (phIdx >= 0 && template.Length - 3 + 8 <= _countdownBuf.Length)
      {
        int w = 0;
        for (int i = 0; i < phIdx; i++) _countdownBuf[w++] = template[i];
        _countdownBuf[w++] = (char)('0' + (h / 10));
        _countdownBuf[w++] = (char)('0' + (h % 10));
        _countdownBuf[w++] = ':';
        _countdownBuf[w++] = (char)('0' + (m / 10));
        _countdownBuf[w++] = (char)('0' + (m % 10));
        _countdownBuf[w++] = ':';
        _countdownBuf[w++] = (char)('0' + (s / 10));
        _countdownBuf[w++] = (char)('0' + (s % 10));
        for (int i = phIdx + 3; i < template.Length; i++) _countdownBuf[w++] = template[i];
        txtClaim.SetText(_countdownBuf, 0, w);
        return;
      }

      txtClaim.text = template ?? string.Empty;
    }

    private void OnFreezeBadgeClicked()
    {
      AudioManager.PlayButtonClick();
      ShowToast(LocalizationUtils.Get(LocKey.DailyFreezeInfoTip));
    }

    private void OnClaimClicked()
    {
      IEconomyService econ = _economy ?? EconomyServiceBridge.Economy;
      int balanceBefore = econ != null ? econ.Coins : 0;
      Vector3 burstOrigin = ResolveBurstOrigin(btnClaim);
      DailyClaimResult res = _daily.ClaimToday();
      HandleClaimOutcome(res, burstOrigin, balanceBefore);
    }

    private void OnRecoverClicked()
    {
      IEconomyService econ = _economy ?? EconomyServiceBridge.Economy;
      int balanceBefore = econ != null ? econ.Coins : 0;
      Vector3 burstOrigin = ResolveBurstOrigin(btnRecover);
      DailyClaimResult res = _daily.RecoverStreakWithCoinsAndClaim();
      HandleClaimOutcome(res, burstOrigin, balanceBefore);
    }

    private void OnRestartClicked()
    {
      IEconomyService econ = _economy ?? EconomyServiceBridge.Economy;
      int balanceBefore = econ != null ? econ.Coins : 0;
      Vector3 burstOrigin = ResolveBurstOrigin(btnRestart);
      DailyClaimResult res = _daily.RestartStreakAndClaim();
      HandleClaimOutcome(res, burstOrigin, balanceBefore);
    }

    private Vector3 ResolveBurstOrigin(Button sourceBtn)
    {
      if (sourceBtn != null && sourceBtn.gameObject.activeInHierarchy)
      {
        return sourceBtn.transform.position;
      }
      if (btnClaim != null && btnClaim.gameObject.activeInHierarchy)
      {
        return btnClaim.transform.position;
      }
      return boxRt != null ? boxRt.position : transform.position;
    }

    private void HandleClaimOutcome(DailyClaimResult res, Vector3 burstOrigin, int balanceBefore)
    {
      if (!res.Success)
      {
        AudioManager.PlayBudgetEmpty();
        Refresh();
        return;
      }

      AudioManager.PlayCoinReward(0.82f);
      HapticFeedback.MediumTap();
      Refresh();

      int totalCoins = res.CoinsGranted + res.MilestoneCoinsGranted;
      IEconomyService econAfter = _economy ?? EconomyServiceBridge.Economy;
      int balanceAfter = econAfter != null ? econAfter.Coins : (balanceBefore + totalCoins);
      int animStartBalance = res.PaidRecoverCoins ? Math.Max(0, balanceAfter - totalCoins) : balanceBefore;
      _onCoinsClaimed?.Invoke(totalCoins, burstOrigin, animStartBalance, balanceAfter);
      _onStateMutated?.Invoke();

      string msg;
      if (!string.IsNullOrEmpty(res.ItemGrantedId))
      {
        ShopItemDef item = _shop.GetItem(res.ItemGrantedId);
        string itemName = item != null ? LocalizationUtils.Get(item.nameKey) : res.ItemGrantedId;
        msg = LocalizationUtils.Format(LocKey.DailyToastClaimedItem, itemName, res.CoinsGranted);
      }
      else if (res.CatchUpDayIndex >= 0)
      {
        msg = LocalizationUtils.Format(LocKey.DailyToastCatchUp, res.CoinsGranted);
      }
      else
      {
        msg = LocalizationUtils.Format(LocKey.DailyToastClaimed, res.CoinsGranted);
      }

      if (res.MilestoneCoinsGranted > 0)
      {
        int targetDays = string.Equals(res.MilestoneClaimedId, "milestone_30", StringComparison.Ordinal) ? 30 : 14;
        msg += LocalizationUtils.Format(LocKey.DailyToastMilestone, res.MilestoneCoinsGranted, targetDays);
      }

      ShowToast(msg);
    }

    private void UpdateFitScale()
    {
      _lastScreenW = Screen.width;
      _lastScreenH = Screen.height;
      if (boxRt == null) return;

      float boxW = Mathf.Max(200f, boxRt.sizeDelta.x);
      float boxH = Mathf.Max(200f, boxRt.sizeDelta.y);
      RectTransform parentRt = transform as RectTransform;
      if (parentRt != null && parentRt.rect.width > 1f && parentRt.rect.height > 1f)
      {
        float fit = Mathf.Min((parentRt.rect.width - 40f) / boxW, (parentRt.rect.height - 150f) / boxH);
        _fitScale = Mathf.Clamp(fit, 0.58f, 1.0f);
      }
      else
      {
        _fitScale = 1f;
      }
    }

    private IEnumerator AnimateRoutine(bool opening)
    {
      if (opening)
      {
        gameObject.SetActive(true);
        UpdateFitScale();
      }
      if (canvasGroup != null) canvasGroup.interactable = false;

      float dur = opening ? 0.22f : 0.16f;
      float e = 0f;
      while (e < dur)
      {
        e += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(e / dur);
        if (opening)
        {
          float back = 1f + 2.0f * Mathf.Pow(t - 1f, 3f) + 1.0f * Mathf.Pow(t - 1f, 2f);
          if (canvasGroup != null) canvasGroup.alpha = 1f - Mathf.Pow(1f - t, 3f);
          if (boxRt != null) boxRt.localScale = Vector3.one * (_fitScale * Mathf.LerpUnclamped(0.86f, 1f, back));
        }
        else
        {
          if (canvasGroup != null) canvasGroup.alpha = 1f - t;
          if (boxRt != null) boxRt.localScale = Vector3.Lerp(Vector3.one * _fitScale, Vector3.one * (_fitScale * 0.88f), t);
        }
        yield return null;
      }

      if (opening)
      {
        if (canvasGroup != null)
        {
          canvasGroup.alpha = 1f;
          canvasGroup.interactable = true;
        }
        if (boxRt != null) boxRt.localScale = Vector3.one * _fitScale;
      }
      else
      {
        gameObject.SetActive(false);
        if (boxRt != null) boxRt.localScale = Vector3.one * _fitScale;
      }

      _animRoutine = null;
    }

    private void ShowToast(string msg)
    {
      if (toastGo == null || txtToast == null) return;
      txtToast.text = msg;
      if (!gameObject.activeInHierarchy) return;
      if (_toastRoutine != null) StopCoroutine(_toastRoutine);
      _toastRoutine = StartCoroutine(ToastHideRoutine());
    }

    private IEnumerator ToastHideRoutine()
    {
      toastGo.SetActive(true);
      float hold = 3.2f;
      float e = 0f;
      while (e < hold)
      {
        e += Time.unscaledDeltaTime;
        yield return null;
      }
      toastGo.SetActive(false);
      _toastRoutine = null;
    }
  }
}
