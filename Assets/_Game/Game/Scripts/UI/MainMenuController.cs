using System.Collections;
using System.Collections.Generic;
using GheGame.Contracts.Audio;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Gameplay;
using GheGame.Contracts.Localization;
using GheGame.Contracts.Navigation;
using GheGame.Contracts.UI;
using GheGame.Core.Unity;
using GheGame.Game.Economy;
using GheGame.Game.Localization;
using GheGame.Game.MainMenu;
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
    [SerializeField] private MonoBehaviour dailyPopup;
    [SerializeField] private MonoBehaviour coinFlyVfx;

    [Header("Floating Radio Wheel (Optional Canvas Prefab)")]
    [SerializeField] private MonoBehaviour radioWheel;

    private sealed class LevelButtonSlot
    {
      public Button Button;
      public TMP_Text Label;
      public Image StarIcon;
      public Image LockIcon;
      public int World;
    }

    private readonly List<LevelButtonSlot> _spawnedSlots = new List<LevelButtonSlot>();
    private int _activeChapter = 1;
    private TMP_Text _txtTabCh1;
    private TMP_Text _txtTabCh2;
    private Image _imgTabCh1;
    private Image _imgTabCh2;
    private Vector2 _logoBasePos;
    private Coroutine _popupRoutine;
    private Coroutine _settingsRoutine;
    private bool _confirmingReset;
    private float _lastSfxPreviewTime;
    private float _settingsFitScale = 1f;
    private int _lastSettingsScreenW;
    private int _lastSettingsScreenH;
    private bool _coinAnimInFlight;

    private IEconomyService _economyService;
    private IShopService _shopService;
    private IDailyRewardService _dailyService;
    private ILevelProgressionService _progressionService;
    private ILocalizationService _locService;
    private ISceneNavigator _sceneNavigator;
    private IAudioService _audioService;
    private MainMenuPresenter _presenter;
    private bool _balanceSubscribed;
    private bool _locSubscribed;
    private bool _bgmSubscribed;

    private IDailyRewardPopupView DailyPopupView => dailyPopup as IDailyRewardPopupView;
    private ICoinFlyVfxView CoinFlyView => coinFlyVfx as ICoinFlyVfxView;
    private IRadioWheelView RadioWheelView => radioWheel as IRadioWheelView;

    public void InitializeServices(
      IEconomyService economy,
      IShopService shop,
      IDailyRewardService daily,
      ILevelProgressionService progression,
      ILocalizationService localization,
      ISceneNavigator sceneNavigator,
      IAudioService audio = null,
      IDailyRewardPopupView dailyPopupOverride = null,
      ICoinFlyVfxView coinFlyOverride = null,
      IRadioWheelView radioWheelOverride = null)
    {
      if (_balanceSubscribed && _economyService != null)
      {
        _economyService.OnBalanceChanged -= HandleCoinBalanceChanged;
        _balanceSubscribed = false;
      }
      if (_locSubscribed && _locService != null)
      {
        _locService.OnLanguageChanged -= ApplyLocalization;
        _locSubscribed = false;
      }
      if (_bgmSubscribed && _audioService != null)
      {
        _audioService.OnBgmVolumeChanged -= HandleExternalBgmVolumeChanged;
        _bgmSubscribed = false;
      }

      _economyService = economy;
      _shopService = shop;
      _dailyService = daily;
      _progressionService = progression;
      _locService = localization;
      _sceneNavigator = sceneNavigator;
      _audioService = audio;
      _presenter = new MainMenuPresenter(economy, shop, daily, progression);

      if (dailyPopup == null && dailyPopupOverride is MonoBehaviour dpMb) dailyPopup = dpMb;
      if (coinFlyVfx == null && coinFlyOverride is MonoBehaviour cfMb) coinFlyVfx = cfMb;
      if (radioWheel == null && radioWheelOverride is MonoBehaviour rwMb) radioWheel = rwMb;

      DailyPopupView?.SetOnStateMutated(RefreshEconomyAndDailyBadges);

      if (isActiveAndEnabled)
      {
        SubscribeEvents();
      }
      if (!_levelButtonsBuilt && Progression != null && levelButtonTemplate != null && levelsContainer != null)
      {
        BuildLevelButtonsAutomatically();
      }
    }

    private void SubscribeEvents()
    {
      if (_locService != null && !_locSubscribed)
      {
        _locService.OnLanguageChanged += ApplyLocalization;
        _locSubscribed = true;
      }
      if (_audioService != null && !_bgmSubscribed)
      {
        _audioService.OnBgmVolumeChanged += HandleExternalBgmVolumeChanged;
        _bgmSubscribed = true;
      }
      if (_economyService != null && !_balanceSubscribed)
      {
        _economyService.OnBalanceChanged += HandleCoinBalanceChanged;
        _balanceSubscribed = true;
      }
    }

    private bool _levelButtonsBuilt;

    private MonoBehaviour FindDailyPopupView()
    {
      MonoBehaviour[] mbs = GetComponentsInChildren<MonoBehaviour>(true);
      for (int i = 0; i < mbs.Length; i++)
      {
        if (mbs[i] is IDailyRewardPopupView) return mbs[i];
      }
      return null;
    }

    private IEconomyService Economy => _economyService;
    private IShopService Shop => _shopService;
    private IDailyRewardService Daily => _dailyService;
    private ILevelProgressionService Progression => _progressionService;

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
      if (btnLanguage != null) btnLanguage.onClick.AddListener(() => _locService?.ToggleLanguage());
      if (btnResetProgress != null) btnResetProgress.onClick.AddListener(OnResetProgressClicked);
      if (btnCoinPill != null) btnCoinPill.onClick.AddListener(OnShopClicked);
      if (btnStreakBadge != null) btnStreakBadge.onClick.AddListener(OpenDailyRewards);
      if (btnShop != null) btnShop.onClick.AddListener(OnShopClicked);
      if (btnDaily != null) btnDaily.onClick.AddListener(OpenDailyRewards);

      if (sliderBgm != null) sliderBgm.onValueChanged.AddListener(OnBgmSliderChanged);
      if (sliderSfx != null) sliderSfx.onValueChanged.AddListener(OnSfxSliderChanged);

      if (dailyPopup == null) dailyPopup = FindDailyPopupView();
      DailyPopupView?.SetOnStateMutated(RefreshEconomyAndDailyBadges);

      DecorateEconomyEntryVisuals();
      if (Progression != null) BuildLevelButtonsAutomatically();
    }

    private void OnEnable()
    {
      SubscribeEvents();
    }

    private void OnDisable()
    {
      if (_locSubscribed && _locService != null)
      {
        _locService.OnLanguageChanged -= ApplyLocalization;
        _locSubscribed = false;
      }
      if (_bgmSubscribed && _audioService != null)
      {
        _audioService.OnBgmVolumeChanged -= HandleExternalBgmVolumeChanged;
        _bgmSubscribed = false;
      }
      if (_balanceSubscribed && _economyService != null)
      {
        _economyService.OnBalanceChanged -= HandleCoinBalanceChanged;
        _balanceSubscribed = false;
      }
    }

    private void HandleExternalBgmVolumeChanged(float val)
    {
      if (sliderBgm != null) sliderBgm.SetValueWithoutNotify(val);
      UpdateVolumeLabels();
    }

    private void Start()
    {
      if (!_levelButtonsBuilt && Progression != null) BuildLevelButtonsAutomatically();
      if (panelLevelSelect != null) panelLevelSelect.SetActive(false);
      if (panelSettings != null) panelSettings.SetActive(false);
      ApplyLocalization();
      Daily?.TouchClockHighWaterMark();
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
      if (_levelButtonsBuilt || levelButtonTemplate == null || levelsContainer == null || Progression == null) return;
      _levelButtonsBuilt = true;

      levelButtonTemplate.gameObject.SetActive(false);

      string[] ids = Progression.LevelIds;
      bool hasMultipleChapters = false;
      for (int i = 0; i < ids.Length; i++)
      {
        if (ParseWorldFromId(ids[i]) > 1) { hasMultipleChapters = true; break; }
      }

      if (levelsContainer is RectTransform gridRt)
      {
        gridRt.anchoredPosition = hasMultipleChapters ? new Vector2(0f, -78f) : new Vector2(0f, -45f);
        gridRt.sizeDelta = hasMultipleChapters ? new Vector2(860f, 1080f) : new Vector2(860f, 1180f);
      }

      GridLayoutGroup grid = levelsContainer.GetComponent<GridLayoutGroup>();
      if (grid != null)
      {
        grid.cellSize = hasMultipleChapters ? new Vector2(226f, 146f) : new Vector2(226f, 152f);
        grid.spacing = hasMultipleChapters ? new Vector2(36f, 20f) : new Vector2(36f, 24f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.childAlignment = TextAnchor.MiddleCenter;
      }

      if (hasMultipleChapters && levelsContainer.parent != null)
      {
        BuildChapterTabBar(levelsContainer.parent);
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
          LockIcon = CreateCenterLock(btn.transform),
          World = ParseWorldFromId(ids[i])
        };
        _spawnedSlots.Add(slot);
      }

      ApplyChapterFilter();
    }

    private void BuildChapterTabBar(Transform parent)
    {
      var barGo = new GameObject("ChapterTabBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
      barGo.transform.SetParent(parent, false);
      var barRt = barGo.GetComponent<RectTransform>();
      barRt.anchorMin = new Vector2(0.5f, 0.5f);
      barRt.anchorMax = new Vector2(0.5f, 0.5f);
      barRt.pivot = new Vector2(0.5f, 0.5f);
      barRt.anchoredPosition = new Vector2(0f, 512f);
      barRt.sizeDelta = new Vector2(780f, 84f);

      var hlg = barGo.GetComponent<HorizontalLayoutGroup>();
      hlg.spacing = 24f;
      hlg.childAlignment = TextAnchor.MiddleCenter;
      hlg.childControlWidth = true;
      hlg.childControlHeight = true;
      hlg.childForceExpandWidth = true;
      hlg.childForceExpandHeight = true;

      CreateChapterTabButton(barGo.transform, "Btn_Chapter_1", 1, out _imgTabCh1, out _txtTabCh1);
      CreateChapterTabButton(barGo.transform, "Btn_Chapter_2", 2, out _imgTabCh2, out _txtTabCh2);
      UpdateChapterTabVisuals();
    }

    private void CreateChapterTabButton(Transform parent, string name, int chapter, out Image bgImg, out TMP_Text label)
    {
      var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
      go.transform.SetParent(parent, false);

      bgImg = go.GetComponent<Image>();
      Image templateImg = levelButtonTemplate != null ? levelButtonTemplate.image : null;
      if (templateImg != null && templateImg.sprite != null)
      {
        bgImg.sprite = templateImg.sprite;
        bgImg.type = templateImg.type;
        bgImg.pixelsPerUnitMultiplier = templateImg.pixelsPerUnitMultiplier;
      }
      else
      {
        bgImg.sprite = ProceduralUiSprites.RoundedPill;
        bgImg.type = Image.Type.Sliced;
      }
      bgImg.raycastTarget = true;

      Button btn = go.GetComponent<Button>();
      btn.targetGraphic = bgImg;
      EnsurePunch(btn);
      int targetChapter = chapter;
      btn.onClick.AddListener(() => SelectChapter(targetChapter));

      var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
      txtGo.transform.SetParent(go.transform, false);
      var txtRt = txtGo.GetComponent<RectTransform>();
      txtRt.anchorMin = Vector2.zero;
      txtRt.anchorMax = Vector2.one;
      txtRt.offsetMin = new Vector2(14f, 4f);
      txtRt.offsetMax = new Vector2(-14f, -4f);

      label = txtGo.GetComponent<TextMeshProUGUI>();
      if (txtLevelsTitle != null && txtLevelsTitle.font != null)
      {
        label.font = txtLevelsTitle.font;
      }
      label.fontSize = 30f;
      label.fontStyle = FontStyles.Bold;
      label.alignment = TextAlignmentOptions.Center;
      label.enableAutoSizing = true;
      label.fontSizeMin = 20f;
      label.fontSizeMax = 30f;
      label.raycastTarget = false;
    }

    private void SelectChapter(int chapter)
    {
      if (_activeChapter == chapter) return;
      _audioService?.PlayButtonClick();
      _activeChapter = chapter;
      ApplyChapterFilter();
      RefreshLevelButtons();
    }

    private void ApplyChapterFilter()
    {
      for (int i = 0; i < _spawnedSlots.Count; i++)
      {
        LevelButtonSlot slot = _spawnedSlots[i];
        slot.Button.gameObject.SetActive(slot.World == _activeChapter);
      }
      UpdateChapterTabVisuals();
    }

    private void UpdateChapterTabVisuals()
    {
      Color activeBg = new Color(1.00f, 0.94f, 0.72f, 1.00f);
      Color inactiveBg = new Color(0.76f, 0.73f, 0.68f, 0.88f);
      Color activeText = new Color(0.176f, 0.129f, 0.094f, 1f);  // #2D2118
      Color inactiveText = new Color(0.322f, 0.255f, 0.204f, 1f); // #524134

      if (_imgTabCh1 != null)
      {
        _imgTabCh1.color = _activeChapter == 1 ? activeBg : inactiveBg;
        _imgTabCh1.transform.localScale = Vector3.one * (_activeChapter == 1 ? 1.03f : 0.96f);
      }
      if (_txtTabCh1 != null) _txtTabCh1.color = _activeChapter == 1 ? activeText : inactiveText;
      if (_imgTabCh2 != null)
      {
        _imgTabCh2.color = _activeChapter == 2 ? activeBg : inactiveBg;
        _imgTabCh2.transform.localScale = Vector3.one * (_activeChapter == 2 ? 1.03f : 0.96f);
      }
      if (_txtTabCh2 != null) _txtTabCh2.color = _activeChapter == 2 ? activeText : inactiveText;
    }

    private static int ParseWorldFromId(string levelId)
    {
      if (string.IsNullOrEmpty(levelId)) return 1;
      string clean = levelId.TrimStart('w', 'W');
      int dash = clean.IndexOf('-');
      if (dash > 0 && int.TryParse(clean.Substring(0, dash), out int world) && world > 0)
      {
        return world;
      }
      return 1;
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
      _locService.Apply(txtPlayLabel, LocKey.MenuPlay);
      _locService.Apply(txtLevelsLabel, LocKey.MenuLevels);
      _locService.Apply(txtShopLabel, LocKey.MenuShop);
      _locService.Apply(txtDailyLabel, LocKey.MenuDaily);
      _locService.Apply(txtLevelsTitle, LocKey.LevelsTitle);
      _locService.Apply(txtCloseLevelsLabel, LocKey.CommonCloseUpper);
      _locService.Apply(_txtTabCh1, LocKey.Chapter1Tab);
      _locService.Apply(_txtTabCh2, LocKey.Chapter2Tab);

      _locService.Apply(txtSettingsTitle, LocKey.SettingsTitle);
      _locService.Apply(txtBgmLabel, LocKey.SettingsMusic);
      _locService.Apply(txtSfxLabel, LocKey.SettingsSfx);
      _locService.Apply(txtLangLabel, LocKey.SettingsLanguage);
      _locService.Apply(txtLangValue, LocKey.SettingsLanguageValue);
      _locService.Apply(txtCloseSettingsLabel, LocKey.CommonClose);

      if (!_confirmingReset)
      {
        _locService.Apply(txtResetProgress, LocKey.SettingsReset);
      }

      RefreshLevelButtons();
      RefreshEconomyAndDailyBadges();
    }

    private void OnPlayClicked()
    {
      if ((_sceneNavigator != null && _sceneNavigator.IsTransitioning)) return;
      Progression?.SelectContinueLevel();
      _sceneNavigator?.TransitionToScene(gameplaySceneName);
    }

    private void OnShopClicked()
    {
      if ((_sceneNavigator != null && _sceneNavigator.IsTransitioning)) return;
      _audioService?.PlayButtonClick();
      _sceneNavigator?.TransitionToScene(shopSceneName);
    }

    private void OpenDailyRewards()
    {
      if ((_sceneNavigator != null && _sceneNavigator.IsTransitioning)) return;
      _audioService?.PlayButtonClick();
      if (dailyPopup == null) dailyPopup = FindDailyPopupView();
      if (DailyPopupView != null)
      {
        DailyPopupView.SetOnStateMutated(RefreshEconomyAndDailyBadges);
        DailyPopupView.SetOnCoinsClaimed(HandleDailyCoinsClaimed);
        DailyPopupView.Open();
      }
    }

    private IEnumerator CheckDailyAutoPopupNextFrame()
    {
      yield return null;
      if ((_sceneNavigator != null && _sceneNavigator.IsTransitioning)) yield break;
      if (panelLevelSelect != null && panelLevelSelect.activeSelf) yield break;
      if (panelSettings != null && panelSettings.activeSelf) yield break;

      bool clearedFirst = Progression != null && Progression.IsLevelCleared("w1-01");
      if (Daily != null && Daily.CanShowAutoPopup(clearedFirst))
      {
        Daily.MarkAutoPopupShownToday();
        if (dailyPopup == null) dailyPopup = FindDailyPopupView();
        if (DailyPopupView != null)
        {
          DailyPopupView.SetOnStateMutated(RefreshEconomyAndDailyBadges);
          DailyPopupView.SetOnCoinsClaimed(HandleDailyCoinsClaimed);
          DailyPopupView.Open();
        }
      }
    }

    private void HandleCoinBalanceChanged(int _)
    {
      RefreshEconomyAndDailyBadges();
    }

    private void HandleDailyCoinsClaimed(int coinsAdded, Vector3 originUiPos, int startBalance, int endBalance)
    {
      if (coinsAdded <= 0 || CoinFlyView == null || coinFlyVfx == null || coinPillRect == null) return;

      Canvas rootCanvas = coinFlyVfx.GetComponentInParent<Canvas>();
      Camera uiCam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
        ? rootCanvas.worldCamera
        : null;
      Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(uiCam, originUiPos);

      _coinAnimInFlight = true;
      if (txtCoinBalance != null) txtCoinBalance.text = startBalance.ToString("N0");

      CoinFlyView?.PlayCoinBurst(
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
      _presenter ??= new MainMenuPresenter(Economy, Shop, Daily, Progression);
      int coins = _presenter.GetCoinBalance();
      if (!_coinAnimInFlight && txtCoinBalance != null) txtCoinBalance.text = coins.ToString("N0");

      if (dotShopAlert != null)
      {
        dotShopAlert.SetActive(_presenter.ShouldShowShopAlert());
      }

      DailyStateSnapshot snap = _presenter.GetDailySnapshot();
      if (dotDailyAlert != null)
      {
        dotDailyAlert.SetActive(snap.HasActionableBadge);
      }

      if (txtStreakBadge != null)
      {
        txtStreakBadge.text = _locService.Format(LocKey.MenuStreakBadge, snap.CurrentStreak);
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
      if (_sceneNavigator != null && _sceneNavigator.IsTransitioning) return;
      Progression?.SelectLevel(index);
      if (_sceneNavigator != null) _sceneNavigator.TransitionToScene(gameplaySceneName);
      else _sceneNavigator?.TransitionToScene(gameplaySceneName);
    }

    // ==================== LEVEL SELECT POPUP ====================

    private void OpenLevelSelect()
    {
      if (panelLevelSelect == null || (_sceneNavigator != null && _sceneNavigator.IsTransitioning)) return;
      if (Progression == null) return;
      string[] ids = Progression.LevelIds;
      if (ids.Length > 0)
      {
        int latestIdx = Mathf.Clamp(Progression.UnlockedCount - 1, 0, ids.Length - 1);
        _activeChapter = ParseWorldFromId(ids[latestIdx]);
      }
      ApplyChapterFilter();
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
        if (!btn.gameObject.activeSelf) continue;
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

      int visibleIdx = 0;
      for (int i = 0; i < _spawnedSlots.Count; i++)
      {
        if (!_spawnedSlots[i].Button.gameObject.activeSelf) continue;
        StartCoroutine(PopSingleButtonRoutine(_spawnedSlots[i].Button.transform, delay: visibleIdx * 0.04f));
        visibleIdx++;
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
      if (panelSettings == null || (_sceneNavigator != null && _sceneNavigator.IsTransitioning)) return;

      if (sliderBgm != null) sliderBgm.SetValueWithoutNotify((_audioService != null ? _audioService.BgmVolume : 0.8f));
      if (sliderSfx != null) sliderSfx.SetValueWithoutNotify((_audioService != null ? _audioService.SfxVolume : 1f));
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
      _audioService?.SetBgmVolume(val);
      UpdateVolumeLabels();
    }

    private void OnSfxSliderChanged(float val)
    {
      _audioService?.SetSfxVolume(val);
      UpdateVolumeLabels();

      if (Time.unscaledTime - _lastSfxPreviewTime >= 0.18f && val > 0.01f)
      {
        _lastSfxPreviewTime = Time.unscaledTime;
        _audioService?.PlayButtonClick();
      }
    }

    private void UpdateVolumeLabels()
    {
      if (txtBgmValue != null) txtBgmValue.text = $"{Mathf.RoundToInt((_audioService != null ? _audioService.BgmVolume : 0.8f) * 100f)}%";
      if (txtSfxValue != null) txtSfxValue.text = $"{Mathf.RoundToInt((_audioService != null ? _audioService.SfxVolume : 1f) * 100f)}%";
    }

    private void OnResetProgressClicked()
    {
      if (!_confirmingReset)
      {
        _confirmingReset = true;
        _locService.Apply(txtResetProgress, LocKey.SettingsResetConfirm);
        return;
      }

      _confirmingReset = false;
      Progression?.ResetProgress();
      RefreshLevelButtons();
      RefreshEconomyAndDailyBadges();
      if (DailyPopupView != null && DailyPopupView.IsOpen) DailyPopupView.Refresh();
      _locService.Apply(txtResetProgress, LocKey.SettingsResetDone);
    }

    private void RefreshLevelButtons()
    {
      if (Progression == null) return;
      int unlocked = Progression.UnlockedCount;
      string[] ids = Progression.LevelIds;

      for (int i = 0; i < _spawnedSlots.Count; i++)
      {
        LevelButtonSlot slot = _spawnedSlots[i];
        bool isUnlocked = i < unlocked;
        bool isCleared = Progression.IsLevelCleared(ids[i]) || (i < unlocked - 1);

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
            slot.Label.text = Progression.FormatLabel(ids[i]);
          }
          else if (slot.LockIcon != null)
          {
            slot.Label.gameObject.SetActive(false);
          }
          else
          {
            slot.Label.gameObject.SetActive(true);
            _locService.Apply(slot.Label, LocKey.LevelsLocked);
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

#if UNITY_EDITOR
    public void EditorDismissDailyPopup()
    {
      if (dailyPopup != null && dailyPopup.gameObject.activeSelf)
      {
        dailyPopup.gameObject.SetActive(false);
      }
      if (panelSettings != null && panelSettings.activeSelf)
      {
        panelSettings.SetActive(false);
      }
    }

    public void EditorOpenLevelSelectChapter(int chapter)
    {
      EditorDismissDailyPopup();
      if (panelLevelSelect == null) return;
      _activeChapter = chapter;
      ApplyChapterFilter();
      RefreshLevelButtons();

      if (_popupRoutine != null) StopCoroutine(_popupRoutine);
      _popupRoutine = StartCoroutine(OpenPopupRoutine());
    }
#endif
  }
}