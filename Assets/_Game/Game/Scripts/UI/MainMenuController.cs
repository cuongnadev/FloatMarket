using System.Collections;
using System.Collections.Generic;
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
  /// Controls MainMenu: floating logo, springy buttons, auto-generated Level Select grid with Stars &amp; Locks,
  /// Settings popup (Music / SFX / Vietnamese-English toggle / Progress reset), and Cloud Scene transitions.
  /// All UI copy is resolved via LocalizationUtils &amp; LocKey.
  /// </summary>
  public class MainMenuController : MonoBehaviour
  {
    [Header("Main Screen Buttons & Logo")]
    [SerializeField] private RectTransform logoTransform;
    [SerializeField] private Button btnPlay;
    [SerializeField] private Button btnLevels;
    [SerializeField] private Button btnSettings;

    [Header("Auto Level Select Popup")]
    [SerializeField] private GameObject panelLevelSelect;
    [SerializeField] private CanvasGroup panelLevelSelectGroup;
    [SerializeField] private Button btnCloseLevels;
    [SerializeField] private Transform levelsContainer;
    [SerializeField] private Button levelButtonTemplate;
    [SerializeField] private Sprite sprStarIcon;
    [SerializeField] private Sprite sprLockIcon;

    [Header("Settings Popup")]
    [SerializeField] private GameObject panelSettings;
    [SerializeField] private CanvasGroup panelSettingsGroup;
    [SerializeField] private RectTransform settingsBoxTransform;
    [SerializeField] private Slider sliderBgm;
    [SerializeField] private TMP_Text txtBgmValue;
    [SerializeField] private Slider sliderSfx;
    [SerializeField] private TMP_Text txtSfxValue;
    [SerializeField] private Button btnLanguage;
    [SerializeField] private TMP_Text txtLangValue;
    [SerializeField] private Button btnResetProgress;
    [SerializeField] private TMP_Text txtResetProgress;
    [SerializeField] private Button btnCloseSettings;

    [Header("Localized Labels (Updated via LocalizationUtils)")]
    [SerializeField] private TMP_Text txtPlayLabel;
    [SerializeField] private TMP_Text txtLevelsLabel;
    [SerializeField] private TMP_Text txtLevelsTitle;
    [SerializeField] private TMP_Text txtCloseLevelsLabel;
    [SerializeField] private TMP_Text txtSettingsTitle;
    [SerializeField] private TMP_Text txtBgmLabel;
    [SerializeField] private TMP_Text txtSfxLabel;
    [SerializeField] private TMP_Text txtLangLabel;
    [SerializeField] private TMP_Text txtCloseSettingsLabel;

    [Header("Configuration")]
    [SerializeField] private string gameplaySceneName = SceneNames.Gameplay;
    [SerializeField] private string shopSceneName = SceneNames.Shop;

    [Header("Shop & Daily Rewards Entry (v0.2.0)")]
    [SerializeField] private Button btnCoinPill;
    [SerializeField] private RectTransform coinPillRect;
    [SerializeField] private TMP_Text txtCoinBalance;
    [SerializeField] private Button btnStreakBadge;
    [SerializeField] private TMP_Text txtStreakBadge;
    [SerializeField] private Image imgStreakIcon;
    [SerializeField] private Button btnShop;
    [SerializeField] private TMP_Text txtShopLabel;
    [SerializeField] private GameObject dotShopAlert;
    [SerializeField] private Button btnDaily;
    [SerializeField] private TMP_Text txtDailyLabel;
    [SerializeField] private GameObject dotDailyAlert;
    [SerializeField] private DailyRewardPopupUI dailyPopup;
    [SerializeField] private CoinFlyVFX coinFlyVfx;

    [Header("Floating Radio Wheel (Optional Canvas Prefab)")]
    [SerializeField] private RadioWheelUI radioWheel;

    private sealed class LevelButtonSlot
    {
      public Button Button;
      public TMP_Text Label;
      public Image StarIcon;
      public Image LockIcon;
    }

    private readonly List<LevelButtonSlot> _spawnedSlots = new List<LevelButtonSlot>();
    private Vector2 _logoBasePos;
    private Coroutine _popupRoutine;
    private Coroutine _settingsRoutine;
    private bool _confirmingReset;
    private float _lastSfxPreviewTime;
    private float _settingsFitScale = 1f;
    private int _lastSettingsScreenW;
    private int _lastSettingsScreenH;
    private bool _coinAnimInFlight;

    private void Awake()
    {
      if (logoTransform != null) _logoBasePos = logoTransform.anchoredPosition;

      EnsurePunch(btnPlay);
      EnsurePunch(btnLevels);
      EnsurePunch(btnSettings);
      EnsurePunch(btnCloseLevels);
      EnsurePunch(btnLanguage);
      EnsurePunch(btnResetProgress);
      EnsurePunch(btnCloseSettings);
      EnsurePunch(btnCoinPill);
      EnsurePunch(btnStreakBadge);
      EnsurePunch(btnShop);
      EnsurePunch(btnDaily);

      if (btnPlay != null) btnPlay.onClick.AddListener(OnPlayClicked);
      if (btnLevels != null) btnLevels.onClick.AddListener(OpenLevelSelect);
      if (btnSettings != null) btnSettings.onClick.AddListener(OpenSettings);
      if (btnCloseLevels != null) btnCloseLevels.onClick.AddListener(CloseLevelSelect);
      if (btnCloseSettings != null) btnCloseSettings.onClick.AddListener(CloseSettings);
      if (btnLanguage != null) btnLanguage.onClick.AddListener(LocalizationUtils.ToggleLanguage);
      if (btnResetProgress != null) btnResetProgress.onClick.AddListener(OnResetProgressClicked);
      if (btnCoinPill != null) btnCoinPill.onClick.AddListener(OnShopClicked);
      if (btnStreakBadge != null) btnStreakBadge.onClick.AddListener(OpenDailyRewards);
      if (btnShop != null) btnShop.onClick.AddListener(OnShopClicked);
      if (btnDaily != null) btnDaily.onClick.AddListener(OpenDailyRewards);

      if (sliderBgm != null) sliderBgm.onValueChanged.AddListener(OnBgmSliderChanged);
      if (sliderSfx != null) sliderSfx.onValueChanged.AddListener(OnSfxSliderChanged);

      if (dailyPopup == null) dailyPopup = GetComponentInChildren<DailyRewardPopupUI>(true);
      dailyPopup?.SetOnStateMutated(RefreshEconomyAndDailyBadges);

      DecorateEconomyEntryVisuals();
      BuildLevelButtonsAutomatically();
    }

    private void OnEnable()
    {
      LocalizationUtils.OnLanguageChanged += ApplyLocalization;
      AudioManager.OnBgmVolumeChanged += HandleExternalBgmVolumeChanged;
      EconomyServiceBridge.Economy.OnBalanceChanged += HandleCoinBalanceChanged;
    }

    private void OnDisable()
    {
      LocalizationUtils.OnLanguageChanged -= ApplyLocalization;
      AudioManager.OnBgmVolumeChanged -= HandleExternalBgmVolumeChanged;
      EconomyServiceBridge.Economy.OnBalanceChanged -= HandleCoinBalanceChanged;
    }

    private void HandleExternalBgmVolumeChanged(float val)
    {
      if (sliderBgm != null) sliderBgm.SetValueWithoutNotify(val);
      UpdateVolumeLabels();
    }

    private void Start()
    {
      if (panelLevelSelect != null) panelLevelSelect.SetActive(false);
      if (panelSettings != null) panelSettings.SetActive(false);
      ApplyLocalization();
      EconomyServiceBridge.Daily.TouchClockHighWaterMark();
      RefreshEconomyAndDailyBadges();
      StartCoroutine(CheckDailyAutoPopupNextFrame());
    }

    private void Update()
    {
      if (logoTransform != null)
      {
        float offsetY = Mathf.Sin(Time.unscaledTime * 2.2f) * 8f;
        logoTransform.anchoredPosition = _logoBasePos + new Vector2(0f, offsetY);
      }

      if (dotDailyAlert != null && dotDailyAlert.activeSelf)
      {
        float pulse = 1f + Mathf.Sin(Time.unscaledTime * 4.6f) * 0.14f;
        dotDailyAlert.transform.localScale = Vector3.one * pulse;
      }

      if (panelSettings != null && panelSettings.activeSelf &&
          (Screen.width != _lastSettingsScreenW || Screen.height != _lastSettingsScreenH))
      {
        UpdateSettingsFitScale();
        if (_settingsRoutine == null)
        {
          Transform box = settingsBoxTransform != null ? settingsBoxTransform : panelSettings.transform;
          box.localScale = Vector3.one * _settingsFitScale;
        }
      }
    }

    private void BuildLevelButtonsAutomatically()
    {
      if (levelButtonTemplate == null || levelsContainer == null) return;

      levelButtonTemplate.gameObject.SetActive(false);

      string[] ids = GameSession.LevelIds;
      if (ids.Length > 12)
      {
        if (levelsContainer is RectTransform gridRt)
        {
          gridRt.anchoredPosition = new Vector2(0f, -45f);
          gridRt.sizeDelta = new Vector2(860f, 1180f);
        }

        GridLayoutGroup grid = levelsContainer.GetComponent<GridLayoutGroup>();
        if (grid != null)
        {
          grid.cellSize = new Vector2(226f, 152f);
          grid.spacing = new Vector2(36f, 24f);
          grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
          grid.constraintCount = 3;
          grid.childAlignment = TextAnchor.MiddleCenter;
        }
      }

      for (int i = 0; i < ids.Length; i++)
      {
        int index = i;
        Button btn = Instantiate(levelButtonTemplate, levelsContainer);
        btn.name = "Btn_Level_" + ids[i];
        btn.gameObject.SetActive(true);
        EnsurePunch(btn);

        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() => OnSelectLevelClicked(index));

        var slot = new LevelButtonSlot
        {
          Button = btn,
          Label = btn.GetComponentInChildren<TMP_Text>(),
          StarIcon = CreateCornerStar(btn.transform),
          LockIcon = CreateCenterLock(btn.transform)
        };
        _spawnedSlots.Add(slot);
      }
    }

    private Image CreateCornerStar(Transform parent)
    {
      if (sprStarIcon == null) return null;
      var go = new GameObject("Icon_Star");
      go.transform.SetParent(parent, false);
      var img = go.AddComponent<Image>();
      img.sprite = sprStarIcon;
      img.preserveAspect = true;
      img.raycastTarget = false;

      RectTransform rt = img.rectTransform;
      rt.anchorMin = new Vector2(1f, 1f);
      rt.anchorMax = new Vector2(1f, 1f);
      rt.pivot = new Vector2(0.5f, 0.5f);
      rt.anchoredPosition = new Vector2(-10f, -10f);
      rt.sizeDelta = new Vector2(44f, 44f);
      rt.localRotation = Quaternion.Euler(0f, 0f, -10f);
      go.SetActive(false);
      return img;
    }

    private Image CreateCenterLock(Transform parent)
    {
      if (sprLockIcon == null) return null;
      var go = new GameObject("Icon_Lock");
      go.transform.SetParent(parent, false);
      var img = go.AddComponent<Image>();
      img.sprite = sprLockIcon;
      img.preserveAspect = true;
      img.raycastTarget = false;

      RectTransform rt = img.rectTransform;
      rt.anchorMin = new Vector2(0.5f, 0.5f);
      rt.anchorMax = new Vector2(0.5f, 0.5f);
      rt.pivot = new Vector2(0.5f, 0.5f);
      rt.anchoredPosition = Vector2.zero;
      rt.sizeDelta = new Vector2(48f, 48f);
      go.SetActive(false);
      return img;
    }

    private void ApplyLocalization()
    {
      LocalizationUtils.Apply(txtPlayLabel, LocKey.MenuPlay);
      LocalizationUtils.Apply(txtLevelsLabel, LocKey.MenuLevels);
      LocalizationUtils.Apply(txtShopLabel, LocKey.MenuShop);
      LocalizationUtils.Apply(txtDailyLabel, LocKey.MenuDaily);
      LocalizationUtils.Apply(txtLevelsTitle, LocKey.LevelsTitle);
      LocalizationUtils.Apply(txtCloseLevelsLabel, LocKey.CommonCloseUpper);

      LocalizationUtils.Apply(txtSettingsTitle, LocKey.SettingsTitle);
      LocalizationUtils.Apply(txtBgmLabel, LocKey.SettingsMusic);
      LocalizationUtils.Apply(txtSfxLabel, LocKey.SettingsSfx);
      LocalizationUtils.Apply(txtLangLabel, LocKey.SettingsLanguage);
      LocalizationUtils.Apply(txtLangValue, LocKey.SettingsLanguageValue);
      LocalizationUtils.Apply(txtCloseSettingsLabel, LocKey.CommonClose);

      if (!_confirmingReset)
      {
        LocalizationUtils.Apply(txtResetProgress, LocKey.SettingsReset);
      }

      RefreshLevelButtons();
      RefreshEconomyAndDailyBadges();
    }

    private void OnPlayClicked()
    {
      if (CloudTransition.IsTransitioning) return;
      GameSession.SelectContinueLevel();
      CloudTransition.TransitionToScene(gameplaySceneName);
    }

    private void OnShopClicked()
    {
      if (CloudTransition.IsTransitioning) return;
      AudioManager.PlayButtonClick();
      CloudTransition.TransitionToScene(shopSceneName);
    }

    private void OpenDailyRewards()
    {
      if (CloudTransition.IsTransitioning) return;
      AudioManager.PlayButtonClick();
      if (dailyPopup == null) dailyPopup = GetComponentInChildren<DailyRewardPopupUI>(true);
      if (dailyPopup != null)
      {
        dailyPopup.SetOnStateMutated(RefreshEconomyAndDailyBadges);
        dailyPopup.SetOnCoinsClaimed(HandleDailyCoinsClaimed);
        dailyPopup.Open();
      }
    }

    private IEnumerator CheckDailyAutoPopupNextFrame()
    {
      yield return null;
      if (CloudTransition.IsTransitioning) yield break;
      if (panelLevelSelect != null && panelLevelSelect.activeSelf) yield break;
      if (panelSettings != null && panelSettings.activeSelf) yield break;

      bool clearedFirst = GameSession.IsLevelCompleted("w1-01");
      if (EconomyServiceBridge.Daily.CanShowAutoPopup(clearedFirst))
      {
        EconomyServiceBridge.Daily.MarkAutoPopupShownToday();
        if (dailyPopup == null) dailyPopup = GetComponentInChildren<DailyRewardPopupUI>(true);
        if (dailyPopup != null)
        {
          dailyPopup.SetOnStateMutated(RefreshEconomyAndDailyBadges);
          dailyPopup.SetOnCoinsClaimed(HandleDailyCoinsClaimed);
          dailyPopup.Open();
        }
      }
    }

    private void HandleCoinBalanceChanged(int _)
    {
      RefreshEconomyAndDailyBadges();
    }

    private void HandleDailyCoinsClaimed(int coinsAdded, Vector3 originUiPos, int startBalance, int endBalance)
    {
      if (coinsAdded <= 0 || coinFlyVfx == null || coinPillRect == null) return;

      Canvas rootCanvas = coinFlyVfx.GetComponentInParent<Canvas>();
      Camera uiCam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
        ? rootCanvas.worldCamera
        : null;
      Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(uiCam, originUiPos);

      _coinAnimInFlight = true;
      if (txtCoinBalance != null) txtCoinBalance.text = startBalance.ToString("N0");

      coinFlyVfx.PlayCoinBurst(
        screenPos,
        coinPillRect,
        coinsAdded,
        startBalance,
        endBalance,
        txtCoinBalance,
        () =>
        {
          _coinAnimInFlight = false;
          RefreshEconomyAndDailyBadges();
        },
        audioVolumeScale: 0.72f,
        playFinalRewardChime: false);
    }

    private void DecorateEconomyEntryVisuals()
    {
      ApplyRoundBadgeSprite(dotShopAlert);
      ApplyRoundBadgeSprite(dotDailyAlert);
    }

    private static void ApplyRoundBadgeSprite(GameObject badgeObj)
    {
      if (badgeObj != null && badgeObj.TryGetComponent(out Image img))
      {
        img.sprite = ProceduralUiSprites.SoftDisc;
        img.type = Image.Type.Simple;
      }
    }

    private void RefreshEconomyAndDailyBadges()
    {
      int coins = EconomyServiceBridge.Economy.Coins;
      if (!_coinAnimInFlight && txtCoinBalance != null) txtCoinBalance.text = coins.ToString("N0");

      if (dotShopAlert != null)
      {
        dotShopAlert.SetActive(EconomyServiceBridge.Shop.CanAffordAnyUnownedCosmetic());
      }

      DailyStateSnapshot snap = EconomyServiceBridge.Daily.GetState();
      if (dotDailyAlert != null)
      {
        dotDailyAlert.SetActive(snap.HasActionableBadge);
      }

      if (txtStreakBadge != null)
      {
        txtStreakBadge.text = LocalizationUtils.Format(LocKey.MenuStreakBadge, snap.CurrentStreak);
      }

      if (imgStreakIcon != null)
      {
        imgStreakIcon.color = snap.CurrentStreak > 0
          ? Color.white
          : new Color(0.72f, 0.67f, 0.61f, 0.78f);
      }
    }

    private void OnSelectLevelClicked(int index)
    {
      if (CloudTransition.IsTransitioning) return;
      GameSession.SelectLevel(index);
      CloudTransition.TransitionToScene(gameplaySceneName);
    }

    // ==================== LEVEL SELECT POPUP ====================

    private void OpenLevelSelect()
    {
      if (panelLevelSelect == null || CloudTransition.IsTransitioning) return;
      RefreshLevelButtons();

      if (_popupRoutine != null) StopCoroutine(_popupRoutine);
      _popupRoutine = StartCoroutine(OpenPopupRoutine());
    }

    private void CloseLevelSelect()
    {
      if (panelLevelSelect == null || !panelLevelSelect.activeSelf) return;

      if (_popupRoutine != null) StopCoroutine(_popupRoutine);
      _popupRoutine = StartCoroutine(ClosePopupRoutine());
    }

    private IEnumerator OpenPopupRoutine()
    {
      panelLevelSelect.SetActive(true);

      if (panelLevelSelectGroup != null)
      {
        panelLevelSelectGroup.alpha = 0f;
        panelLevelSelectGroup.interactable = false;
      }

      RectTransform panelRt = panelLevelSelect.GetComponent<RectTransform>();
      if (panelRt != null) panelRt.localScale = Vector3.one * 0.94f;

      for (int i = 0; i < _spawnedSlots.Count; i++)
      {
        Button btn = _spawnedSlots[i].Button;
        if (btn.TryGetComponent(out UIButtonPunch punch)) punch.enabled = false;
        btn.transform.localScale = Vector3.zero;
      }

      float duration = 0.22f;
      float elapsed = 0f;
      while (elapsed < duration)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float ease = 1f - Mathf.Pow(1f - t, 3f);

        if (panelLevelSelectGroup != null) panelLevelSelectGroup.alpha = ease;
        if (panelRt != null) panelRt.localScale = Vector3.Lerp(Vector3.one * 0.94f, Vector3.one, ease);
        yield return null;
      }

      if (panelLevelSelectGroup != null)
      {
        panelLevelSelectGroup.alpha = 1f;
        panelLevelSelectGroup.interactable = true;
      }
      if (panelRt != null) panelRt.localScale = Vector3.one;

      for (int i = 0; i < _spawnedSlots.Count; i++)
      {
        StartCoroutine(PopSingleButtonRoutine(_spawnedSlots[i].Button.transform, delay: i * 0.04f));
      }

      _popupRoutine = null;
    }

    private IEnumerator PopSingleButtonRoutine(Transform target, float delay)
    {
      if (delay > 0f)
      {
        float wait = 0f;
        while (wait < delay)
        {
          wait += Time.unscaledDeltaTime;
          yield return null;
        }
      }

      float duration = 0.22f;
      float elapsed = 0f;
      while (elapsed < duration)
      {
        if (target == null) yield break;
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float s = 1f + 2.4f * Mathf.Pow(t - 1f, 3f) + 1.4f * Mathf.Pow(t - 1f, 2f);
        target.localScale = Vector3.one * Mathf.Max(0f, s);
        yield return null;
      }

      if (target != null)
      {
        target.localScale = Vector3.one;
        if (target.TryGetComponent(out UIButtonPunch punch)) punch.enabled = true;
      }
    }

    private IEnumerator ClosePopupRoutine()
    {
      if (panelLevelSelectGroup != null) panelLevelSelectGroup.interactable = false;
      RectTransform panelRt = panelLevelSelect.GetComponent<RectTransform>();

      float duration = 0.16f;
      float elapsed = 0f;
      while (elapsed < duration)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        if (panelLevelSelectGroup != null) panelLevelSelectGroup.alpha = 1f - t;
        if (panelRt != null) panelRt.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 0.94f, t);
        yield return null;
      }

      panelLevelSelect.SetActive(false);
      if (panelRt != null) panelRt.localScale = Vector3.one;
      _popupRoutine = null;
    }

    // ==================== SETTINGS POPUP ====================

    private void OpenSettings()
    {
      if (panelSettings == null || CloudTransition.IsTransitioning) return;

      if (sliderBgm != null) sliderBgm.SetValueWithoutNotify(AudioManager.BgmVolume);
      if (sliderSfx != null) sliderSfx.SetValueWithoutNotify(AudioManager.SfxVolume);
      UpdateVolumeLabels();

      _confirmingReset = false;
      ApplyLocalization();

      if (_settingsRoutine != null) StopCoroutine(_settingsRoutine);
      _settingsRoutine = StartCoroutine(AnimateSettingsPopup(opening: true));
    }

    private void UpdateSettingsFitScale()
    {
      _lastSettingsScreenW = Screen.width;
      _lastSettingsScreenH = Screen.height;
      if (panelSettings == null) return;

      Transform box = settingsBoxTransform != null ? settingsBoxTransform : panelSettings.transform;
      if (box is RectTransform boxRt && panelSettings.transform is RectTransform pRt && pRt.rect.width > 1f && pRt.rect.height > 1f)
      {
        float baseW = Mathf.Max(200f, boxRt.sizeDelta.x > 1f ? boxRt.sizeDelta.x : 820f);
        float baseH = Mathf.Max(200f, boxRt.sizeDelta.y > 1f ? boxRt.sizeDelta.y : 560f);
        float fit = Mathf.Min((pRt.rect.width - 40f) / baseW, (pRt.rect.height - 80f) / baseH);
        _settingsFitScale = Mathf.Clamp(fit, 0.60f, 1.05f);
      }
      else
      {
        _settingsFitScale = 1f;
      }
    }

    private void CloseSettings()
    {
      if (panelSettings == null || !panelSettings.activeSelf) return;

      if (_settingsRoutine != null) StopCoroutine(_settingsRoutine);
      _settingsRoutine = StartCoroutine(AnimateSettingsPopup(opening: false));
    }

    private IEnumerator AnimateSettingsPopup(bool opening)
    {
      if (opening) panelSettings.SetActive(true);
      if (panelSettingsGroup != null) panelSettingsGroup.interactable = false;

      Transform box = settingsBoxTransform != null ? settingsBoxTransform : panelSettings.transform;
      if (opening)
      {
        UpdateSettingsFitScale();
      }

      float duration = opening ? 0.22f : 0.16f;
      float elapsed = 0f;

      while (elapsed < duration)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);

        if (opening)
        {
          float easeAlpha = 1f - Mathf.Pow(1f - t, 3f);
          float back = 1f + 2.0f * Mathf.Pow(t - 1f, 3f) + 1.0f * Mathf.Pow(t - 1f, 2f);
          if (panelSettingsGroup != null) panelSettingsGroup.alpha = easeAlpha;
          box.localScale = Vector3.one * (_settingsFitScale * Mathf.LerpUnclamped(0.85f, 1f, back));
        }
        else
        {
          if (panelSettingsGroup != null) panelSettingsGroup.alpha = 1f - t;
          box.localScale = Vector3.Lerp(Vector3.one * _settingsFitScale, Vector3.one * (_settingsFitScale * 0.88f), t);
        }
        yield return null;
      }

      if (opening)
      {
        if (panelSettingsGroup != null)
        {
          panelSettingsGroup.alpha = 1f;
          panelSettingsGroup.interactable = true;
        }
        box.localScale = Vector3.one * _settingsFitScale;
      }
      else
      {
        panelSettings.SetActive(false);
        box.localScale = Vector3.one * _settingsFitScale;
      }

      _settingsRoutine = null;
    }

    private void OnBgmSliderChanged(float val)
    {
      AudioManager.SetBgmVolume(val);
      UpdateVolumeLabels();
    }

    private void OnSfxSliderChanged(float val)
    {
      AudioManager.SetSfxVolume(val);
      UpdateVolumeLabels();

      if (Time.unscaledTime - _lastSfxPreviewTime >= 0.18f && val > 0.01f)
      {
        _lastSfxPreviewTime = Time.unscaledTime;
        AudioManager.PlayButtonClick();
      }
    }

    private void UpdateVolumeLabels()
    {
      if (txtBgmValue != null) txtBgmValue.text = $"{Mathf.RoundToInt(AudioManager.BgmVolume * 100f)}%";
      if (txtSfxValue != null) txtSfxValue.text = $"{Mathf.RoundToInt(AudioManager.SfxVolume * 100f)}%";
    }

    private void OnResetProgressClicked()
    {
      if (!_confirmingReset)
      {
        _confirmingReset = true;
        LocalizationUtils.Apply(txtResetProgress, LocKey.SettingsResetConfirm);
        return;
      }

      _confirmingReset = false;
      GameSession.ResetProgress();
      RefreshLevelButtons();
      RefreshEconomyAndDailyBadges();
      if (dailyPopup != null && dailyPopup.IsOpen) dailyPopup.Refresh();
      LocalizationUtils.Apply(txtResetProgress, LocKey.SettingsResetDone);
    }

    private void RefreshLevelButtons()
    {
      int unlocked = GameSession.UnlockedCount;
      string[] ids = GameSession.LevelIds;

      for (int i = 0; i < _spawnedSlots.Count; i++)
      {
        LevelButtonSlot slot = _spawnedSlots[i];
        bool isUnlocked = i < unlocked;
        bool isCleared = GameSession.IsLevelCompleted(ids[i]) || (i < unlocked - 1);

        slot.Button.interactable = isUnlocked;

        if (slot.Button.image != null)
        {
          slot.Button.image.color = isUnlocked ? Color.white : new Color(0.75f, 0.75f, 0.75f, 0.55f);
        }

        if (slot.StarIcon != null)
        {
          slot.StarIcon.gameObject.SetActive(isCleared);
        }

        if (slot.LockIcon != null)
        {
          slot.LockIcon.gameObject.SetActive(!isUnlocked);
        }

        if (slot.Label != null)
        {
          if (isUnlocked)
          {
            slot.Label.gameObject.SetActive(true);
            slot.Label.text = GameSession.FormatLabel(ids[i]);
          }
          else if (slot.LockIcon != null)
          {
            slot.Label.gameObject.SetActive(false);
          }
          else
          {
            slot.Label.gameObject.SetActive(true);
            LocalizationUtils.Apply(slot.Label, LocKey.LevelsLocked);
          }
        }
      }
    }

    private static void EnsurePunch(Button btn)
    {
      if (btn != null && btn.GetComponent<UIButtonPunch>() == null)
      {
        btn.gameObject.AddComponent<UIButtonPunch>();
      }
    }
  }
}