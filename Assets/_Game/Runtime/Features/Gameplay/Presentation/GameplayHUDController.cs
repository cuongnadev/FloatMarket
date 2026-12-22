using System;
using System.Collections;
using System.Collections.Generic;
using GheGame.Contracts.Audio;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Gameplay;
using GheGame.Contracts.Localization;
using GheGame.Contracts.Navigation;
using GheGame.Contracts.Tutorial;
using GheGame.Contracts.UI;
using GheGame.Core;
using GheGame.Game.Board;
using GheGame.Game.Gameplay;
using GheGame.Game.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Manages all 4 HUD corners in Railbound style (event-driven, zero per-frame Update polling),
  /// including wooden slot button backing, active tool halo, Undo/Redo, visual Hint Booster,
  /// Play button tutorial pulse hook, and Chapter 1 Victory Screen.
  /// </summary>
  public partial class GameplayHUDController : MonoBehaviour
  {
    [Header("Gameplay Systems")]
    [SerializeField] private BoardBuilder3D board;
    [SerializeField] private PathDrawerInput pathDrawer;
    [SerializeField] private GameplayRunner runner;
    [SerializeField] private HintGhostController hintController;

    [Header("Hand-Painted HUD Button Backing (assign btn_hud_slot)")]
    [SerializeField] private Sprite sprHudButtonSlot;

    [Header("Top-Left Group")]
    [SerializeField] private Button btnHome;
    [SerializeField] private Button btnReset;
    [SerializeField] private Button btnUndo;
    [SerializeField] private Button btnRedo;

    [Header("Top-Right Group")]
    [SerializeField] private TMP_Text txtLevelId;
    [SerializeField] private Button btnHint;
    [SerializeField] private TMP_Text txtHintBadge;

    [Header("Bottom-Left Group (Budget & Place/Erase Modes)")]
    [SerializeField] private GameObject panelBudgetBar;
    [SerializeField] private TMP_Text txtBudgetCount;
    [SerializeField] private Button btnModePlace;
    [SerializeField] private Button btnModeErase;

    [Header("Anchor Bar (Auto-shown when Anchor budget > 0)")]
    [SerializeField] private GameObject panelAnchorBar;
    [SerializeField] private TMP_Text txtAnchorCount;
    [SerializeField] private Button btnModeAnchor;

    [Header("Bottom-Right Group (Play/Stop & 2x Fast Forward)")]
    [SerializeField] private Button btnPlayStop;
    [SerializeField] private Image imgPlayStop;
    [SerializeField] private Sprite sprGoCompass;
    [SerializeField] private Sprite sprStopCompass;
    [SerializeField] private Button btnFastForward;
    [SerializeField] private Image imgFastForward;

    [Header("Status Toast Banner (Top-Center)")]
    [SerializeField] private GameObject panelStatusToast;
    [SerializeField] private TMP_Text txtStatus;
    [SerializeField] private float defaultToastDuration = 2.5f;
    [SerializeField] private float maxToastTextWidth = 740f;

    [Header("Level Win Coin Reward Banner")]
    [SerializeField] private GameObject panelWinCoinBanner;
    [SerializeField] private CanvasGroup winCoinBannerGroup;
    [SerializeField] private TMP_Text txtWinCoinAmount;
    [SerializeField] private TMP_Text txtWinCoinSub;
    [SerializeField] private RectTransform winWalletPillRt;
    [SerializeField] private TMP_Text txtWinWalletTotal;
    [SerializeField] private MonoBehaviour coinFlyVfx;

    [Header("Portrait Camera Controls (Phase 7)")]
    [SerializeField] private PortraitCameraController cameraController;
    [SerializeField] private Button btnResetCamera;
    [SerializeField] private Button btnPanCamera;

    [Header("Floating Radio Wheel (Canvas SafeArea Prefab)")]
    [SerializeField] private MonoBehaviour radioWheel;

    [Header("Scene Configuration")]
    [SerializeField] private string mainMenuSceneName = SceneNames.MainMenu;

    [Header("Victory Popup")]
    [SerializeField] private GameObject panelVictory;
    [SerializeField] private RectTransform boxVictory;
    [SerializeField] private Image[] victoryStars;
    [SerializeField] private TMP_Text txtVictoryRibbon;
    [SerializeField] private TMP_Text txtVictoryBody;
    [SerializeField] private Button btnVictoryReplay;
    [SerializeField] private TMP_Text txtVictoryReplayLabel;
    [SerializeField] private Button btnVictoryMenu;
    [SerializeField] private TMP_Text txtVictoryMenuLabel;

    public event Action OnHintButtonUsed;

    public RectTransform TopHudBarRect => btnHome != null ? btnHome.transform.parent as RectTransform : null;
    public RectTransform BottomHudBarRect => btnPlayStop != null ? btnPlayStop.transform.parent as RectTransform : null;
    public RectTransform BtnUndoRect => btnUndo != null ? btnUndo.GetComponent<RectTransform>() : null;
    public RectTransform BtnRedoRect => btnRedo != null ? btnRedo.GetComponent<RectTransform>() : null;
    public RectTransform BtnResetRect => btnReset != null ? btnReset.GetComponent<RectTransform>() : null;
    public RectTransform BtnHintRect => btnHint != null ? btnHint.GetComponent<RectTransform>() : null;
    public RectTransform BtnPlayStopRect => btnPlayStop != null ? btnPlayStop.GetComponent<RectTransform>() : null;
    public ICoinFlyVfxView CoinFlyView => coinFlyVfx as ICoinFlyVfxView;
    public IRadioWheelView RadioWheelView => radioWheel as IRadioWheelView;
    public RectTransform RadioWheelButtonRect => RadioWheelView != null ? RadioWheelView.FloatingButtonRect : null;

    private static readonly Color ColorTextNormal = new Color(0.176f, 0.129f, 0.094f, 1f); // #2D2118
    private static readonly Color ColorTextEmpty = new Color(0.851f, 0.220f, 0.161f, 1f); // #D93829

    private static readonly Color ColorActive = Color.white;
    private static readonly Color ColorInactiveMode = new Color(0.84f, 0.80f, 0.75f, 0.86f);
    private static readonly Color ColorSlotEnabled = Color.white;
    private static readonly Color ColorSlotDisabled = new Color(0.92f, 0.88f, 0.80f, 0.96f);
    private static readonly Color ColorFastSlotActive = new Color(1.00f, 0.90f, 0.56f, 1f);
    private static readonly Color ColorIconDisabled = new Color(0.65f, 0.58f, 0.52f, 0.40f);

    private static Sprite _modeHaloSprite;
    private readonly Dictionary<Button, Image> _slotIcons = new Dictionary<Button, Image>();
    private readonly Dictionary<Button, Image> _slotFrames = new Dictionary<Button, Image>();
    private readonly Dictionary<Button, GameObject> _modeHalos = new Dictionary<Button, GameObject>();

    private Coroutine _toastRoutine;
    private RectTransform _toastRect;
    private CanvasGroup _toastGroup;
    private LayoutElement _toastTextLayout;
    private Vector2 _toastBasePos;

    private Coroutine _budgetPopRoutine;
    private int _lastBudgetShown = -1;
    private Coroutine _budgetShakeRoutine;
    private RectTransform _budgetRect;
    private Vector2 _budgetBasePos;
    private RectTransform _anchorRect;
    private Vector2 _anchorBasePos;

    private Coroutine _playPulseRoutine;
    private GameObject _playPulseHalo;
    private Image _playPulseHaloImg;
    private bool _playPulseActive;
    private Coroutine _hintPulseRoutine;
    private GameObject _hintPulseHalo;
    private Image _hintPulseHaloImg;
    private bool _hintPulseActive;
    private bool _isToastAnimating;
    private Coroutine _winCoinRoutine;
    private Camera _cachedMainCam;
    private VictoryPopupController _victoryPopup;
    private static Sprite _resetCameraIconSprite;
    private static Sprite _panCameraIconSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      _modeHaloSprite = null;
      _resetCameraIconSprite = null;
      _panCameraIconSprite = null;
    }

    private VictoryPopupController VictoryPopup => _victoryPopup ??= new VictoryPopupController(
      this,
      panelVictory,
      boxVictory,
      victoryStars,
      txtVictoryRibbon,
      txtVictoryBody,
      btnVictoryReplay,
      txtVictoryReplayLabel,
      txtVictoryMenuLabel);

    private IEconomyService _economyService;
    private ILevelProgressionService _progressionService;
    private ILocalizationService _locService;
    private ISceneNavigator _sceneNavigator;
    private IAudioService _audio;
    private IInputLockService _inputLock;
    private bool _locSubscribed;

    public void InitializeServices(
      IEconomyService economy,
      ILevelProgressionService progression,
      ILocalizationService localization,
      ISceneNavigator sceneNavigator,
      IAudioService audio,
      IInputLockService inputLock)
    {
      if (_locSubscribed && _locService != null)
      {
        _locService.OnLanguageChanged -= RefreshLocalizedLabels;
        _locSubscribed = false;
      }

      _economyService = economy;
      _progressionService = progression;
      _locService = localization;
      _sceneNavigator = sceneNavigator;
      _audio = audio;
      _inputLock = inputLock;
      VictoryPopup.InitializeServices(progression, localization, audio);

      if (isActiveAndEnabled && _locService != null)
      {
        _locService.OnLanguageChanged += RefreshLocalizedLabels;
        _locSubscribed = true;
      }

      RadioWheelView?.SetToastCallback(ShowStatus);
      RefreshLocalizedLabels();
    }

    private void Awake()
    {
      _cachedMainCam = Camera.main;
      if (btnHome != null) btnHome.onClick.AddListener(OnHomeClicked);
      if (btnReset != null) btnReset.onClick.AddListener(() => { if (!CheckLocked("UndoReset", "btn_reset")) runner?.ResetBoard(); });
      if (btnUndo != null) btnUndo.onClick.AddListener(() => { if (!CheckLocked("UndoReset", "btn_undo")) runner?.UndoLastStroke(); });
      if (btnRedo != null) btnRedo.onClick.AddListener(() => { if (!CheckLocked("UndoReset", "btn_redo")) runner?.RedoLastStroke(); });
      if (btnHint != null) btnHint.onClick.AddListener(OnHintClicked);

      if (btnModePlace != null) btnModePlace.onClick.AddListener(() => OnModeButtonClicked(EditToolMode.Place));
      if (btnModeErase != null) btnModeErase.onClick.AddListener(() => OnModeButtonClicked(EditToolMode.Erase));
      if (btnModeAnchor != null) btnModeAnchor.onClick.AddListener(() => OnModeButtonClicked(EditToolMode.Anchor));

      if (btnPlayStop != null) btnPlayStop.onClick.AddListener(() =>
      {
        if ((runner == null || !runner.IsRunning) && CheckLocked("Play", "btn_play")) return;
        runner?.TogglePlayStop();
      });
      if (btnFastForward != null) btnFastForward.onClick.AddListener(() =>
      {
        if (!CheckLocked("SystemNav", "btn_fast_forward")) runner?.ToggleFastForward();
      });

      if (btnVictoryReplay != null) btnVictoryReplay.onClick.AddListener(OnVictoryReplayClicked);
      if (btnVictoryMenu != null) btnVictoryMenu.onClick.AddListener(OnHomeClicked);
      if (btnResetCamera != null) btnResetCamera.onClick.AddListener(OnResetCameraClicked);
      if (btnPanCamera != null) btnPanCamera.onClick.AddListener(OnPanCameraClicked);

      if (cameraController == null && board != null)
        cameraController = board.GetComponent<PortraitCameraController>();

      EnsurePunch(btnHome);
      EnsurePunch(btnReset);
      EnsurePunch(btnUndo);
      EnsurePunch(btnRedo);
      EnsurePunch(btnHint);
      EnsurePunch(btnModePlace);
      EnsurePunch(btnModeErase);
      EnsurePunch(btnModeAnchor);
      EnsurePunch(btnPlayStop);
      EnsurePunch(btnFastForward);
      EnsurePunch(btnVictoryReplay);
      EnsurePunch(btnVictoryMenu);
      EnsurePunch(btnResetCamera);
      EnsurePunch(btnPanCamera);

      // Wrap tool buttons in dark-ink cream wood slots for crisp contrast over sand and foliage (U2)
      DecorateHudButton(btnHome, iconScale: 0.56f, iconOffsetY: 5f);
      DecorateHudButton(btnReset, iconScale: 0.56f, iconOffsetY: 5f);
      DecorateHudButton(btnUndo, iconScale: 0.56f, iconOffsetY: 5f);
      DecorateHudButton(btnRedo, iconScale: 0.56f, iconOffsetY: 5f);
      DecorateHudButton(btnHint, iconScale: 0.58f, iconOffsetY: 6f);
      DecorateHudButton(btnFastForward, iconScale: 0.60f, iconOffsetY: 5f);
      DecorateResetCameraButton();
      DecoratePanCameraButton();

      if (btnResetCamera != null)
      {
        btnResetCamera.gameObject.SetActive(cameraController != null && cameraController.IsModifiedFromOverview);
      }
      RefreshPanCameraButton();

      // Create highlight ring behind whichever edit mode is active on the Budget / Anchor bars
      CreateModeHalo(btnModePlace, new Color(0.16f, 0.72f, 0.45f, 1f));
      CreateModeHalo(btnModeErase, new Color(0.88f, 0.32f, 0.25f, 1f));
      CreateModeHalo(btnModeAnchor, new Color(0.95f, 0.68f, 0.16f, 1f));

      // Add subtle drop shadows beneath main HUD bars and Play compass button
      EnsureDropShadow(panelBudgetBar, -6f);
      EnsureDropShadow(panelAnchorBar, -6f);
      if (txtLevelId != null && txtLevelId.transform.parent != null)
        EnsureDropShadow(txtLevelId.transform.parent.gameObject, -5f);
      if (btnPlayStop != null)
        EnsureDropShadow(btnPlayStop.gameObject, -10f);

      if (panelStatusToast != null)
      {
        _toastRect = panelStatusToast.GetComponent<RectTransform>();
        if (_toastRect != null) _toastBasePos = _toastRect.anchoredPosition;
        _toastGroup = panelStatusToast.GetComponent<CanvasGroup>();
        if (_toastGroup == null) _toastGroup = panelStatusToast.AddComponent<CanvasGroup>();
      }

      if (txtStatus != null)
      {
        _toastTextLayout = txtStatus.GetComponent<LayoutElement>();
        if (_toastTextLayout == null) _toastTextLayout = txtStatus.gameObject.AddComponent<LayoutElement>();
      }

      if (panelBudgetBar != null)
      {
        _budgetRect = panelBudgetBar.GetComponent<RectTransform>();
        if (_budgetRect != null) _budgetBasePos = _budgetRect.anchoredPosition;
      }

      if (panelAnchorBar != null)
      {
        _anchorRect = panelAnchorBar.GetComponent<RectTransform>();
        if (_anchorRect != null) _anchorBasePos = _anchorRect.anchoredPosition;
      }

      VictoryPopup.Hide();

      // Bind HUD Toast callback to the SafeArea RadioWheelUI prefab instance if already wired
      RadioWheelView?.SetToastCallback(ShowStatus);
    }

    private void OnEnable()
    {
      if (pathDrawer != null)
      {
        pathDrawer.OnBoardEdited += RefreshBudget;
        pathDrawer.OnModeChanged += RefreshToolMode;
        pathDrawer.OnBudgetDepleted += PlayBudgetDepletedFeedback;
      }
      if (runner != null)
      {
        runner.OnRunStateChanged += RefreshRunState;
        runner.OnFastForwardChanged += RefreshFastForward;
        runner.OnRunFinished += HandleRunFinished;
        runner.OnLevelLoaded += RefreshAll;
        runner.OnChapterCompleted += ShowChapterVictoryPopup;
      }
      if (hintController != null) hintController.OnHintStateChanged += RefreshHintBadge;
      if (cameraController != null)
      {
        cameraController.OnCameraViewModified += HandleCameraViewModified;
        cameraController.OnPanModeChanged += HandlePanModeChanged;
        HandleCameraViewModified(cameraController.IsModifiedFromOverview);
        RefreshPanCameraButton();
      }
      if (_locService != null && !_locSubscribed)
      {
        _locService.OnLanguageChanged += RefreshLocalizedLabels;
        _locSubscribed = true;
      }
    }

    private void OnDisable()
    {
      if (pathDrawer != null)
      {
        pathDrawer.OnBoardEdited -= RefreshBudget;
        pathDrawer.OnModeChanged -= RefreshToolMode;
        pathDrawer.OnBudgetDepleted -= PlayBudgetDepletedFeedback;
      }
      if (runner != null)
      {
        runner.OnRunStateChanged -= RefreshRunState;
        runner.OnFastForwardChanged -= RefreshFastForward;
        runner.OnRunFinished -= HandleRunFinished;
        runner.OnLevelLoaded -= RefreshAll;
        runner.OnChapterCompleted -= ShowChapterVictoryPopup;
      }
      if (hintController != null) hintController.OnHintStateChanged -= RefreshHintBadge;
      if (cameraController != null)
      {
        cameraController.OnCameraViewModified -= HandleCameraViewModified;
        cameraController.OnPanModeChanged -= HandlePanModeChanged;
      }
      if (_locSubscribed && _locService != null)
      {
        _locService.OnLanguageChanged -= RefreshLocalizedLabels;
        _locSubscribed = false;
      }
    }

    private void OnDestroy()
    {
      if (btnHome != null) btnHome.onClick.RemoveAllListeners();
      if (btnReset != null) btnReset.onClick.RemoveAllListeners();
      if (btnUndo != null) btnUndo.onClick.RemoveAllListeners();
      if (btnRedo != null) btnRedo.onClick.RemoveAllListeners();
      if (btnHint != null) btnHint.onClick.RemoveAllListeners();
      if (btnModePlace != null) btnModePlace.onClick.RemoveAllListeners();
      if (btnModeErase != null) btnModeErase.onClick.RemoveAllListeners();
      if (btnModeAnchor != null) btnModeAnchor.onClick.RemoveAllListeners();
      if (btnPlayStop != null) btnPlayStop.onClick.RemoveAllListeners();
      if (btnFastForward != null) btnFastForward.onClick.RemoveAllListeners();
      if (btnVictoryReplay != null) btnVictoryReplay.onClick.RemoveAllListeners();
      if (btnVictoryMenu != null) btnVictoryMenu.onClick.RemoveAllListeners();
      if (btnResetCamera != null) btnResetCamera.onClick.RemoveAllListeners();
      if (btnPanCamera != null) btnPanCamera.onClick.RemoveAllListeners();
    }

    private void LateUpdate()
    {
      VictoryPopup.HandleScreenSizeChanged();
    }

    private IEnumerator Start()
    {
      yield return null;
      RefreshAll();
    }

    public void RefreshAll()
    {
      pathDrawer?.SyncBoardIfNeeded();
      if (txtLevelId != null && board != null && board.CurrentLevel != null)
      {
        txtLevelId.text = _progressionService != null
          ? _progressionService.FormatLabel(board.CurrentLevel.Id)
          : board.CurrentLevel.Id;
      }

      _lastBudgetShown = -1;
      RefreshBudget();
      RefreshHintBadge();
      RefreshToolMode(pathDrawer != null ? pathDrawer.CurrentMode : EditToolMode.Place);
      RefreshRunState(runner != null && runner.IsRunning);
      RefreshFastForward(runner != null && runner.IsFastForward);

      VictoryPopup.Hide();
      SetPlayButtonPulse(false);
      SetHintButtonHighlight(false);
      _audio?.SetMusicDucked(false);
      HideStatus();
    }

    private void RefreshLocalizedLabels()
    {
      RefreshHintBadge();
      VictoryPopup.RefreshLocalizationIfOpen();
    }

    private void RefreshHintBadge()
    {
      if (txtHintBadge == null) return;
      bool isFreeHint = _progressionService != null && _progressionService.IsCurrentLevelFreeHint;
      int count = _progressionService != null ? _progressionService.HintBoosters : 0;
      txtHintBadge.text = GameplayHudPresenter.FormatHintBadge(isFreeHint, count, _locService, out bool isEmpty);
      txtHintBadge.color = isFreeHint
        ? new Color(0.12f, 0.56f, 0.28f, 1f)
        : (isEmpty ? ColorTextEmpty : ColorTextNormal);
    }

    private void RefreshBudget()
    {
      if (pathDrawer == null) return;

      if (txtBudgetCount != null)
      {
        int remaining = pathDrawer.TotalRemaining;
        txtBudgetCount.text = remaining.ToString();
        txtBudgetCount.color = remaining == 0 ? ColorTextEmpty : ColorTextNormal;

        if (_lastBudgetShown != -1 && _lastBudgetShown != remaining && _budgetShakeRoutine == null && gameObject.activeInHierarchy)
        {
          if (_budgetPopRoutine != null) StopCoroutine(_budgetPopRoutine);
          _budgetPopRoutine = StartCoroutine(PopBudgetNumberRoutine());
        }
        _lastBudgetShown = remaining;
      }

      if (txtAnchorCount != null)
      {
        int anchorRem = pathDrawer.AnchorsRemaining;
        txtAnchorCount.text = anchorRem.ToString();
        txtAnchorCount.color = anchorRem == 0 ? ColorTextEmpty : ColorTextNormal;
      }

      RefreshUndoRedoState();
    }

    private void RefreshUndoRedoState()
    {
      bool canEdit = runner == null || !runner.IsRunning;
      bool canUndo = canEdit && pathDrawer != null && pathDrawer.CanUndo;
      bool canRedo = canEdit && pathDrawer != null && pathDrawer.CanRedo;

      SetSlotButtonInteractable(btnUndo, canUndo);
      SetSlotButtonInteractable(btnRedo, canRedo);
    }


    private void RefreshToolMode(EditToolMode mode)
    {
      SetModeButtonHighlight(btnModePlace, mode == EditToolMode.Place);
      SetModeButtonHighlight(btnModeErase, mode == EditToolMode.Erase);
      SetModeButtonHighlight(btnModeAnchor, mode == EditToolMode.Anchor);
    }

    private void RefreshRunState(bool isRunning)
    {
      if (panelBudgetBar != null) panelBudgetBar.SetActive(!isRunning);

      pathDrawer?.SyncBoardIfNeeded();
      bool hasAnchorBudget = (pathDrawer != null && pathDrawer.MaxAnchorBudget > 0)
        || (board != null && board.CurrentLevel != null && board.CurrentLevel.Budget != null && board.CurrentLevel.Budget.Anchor > 0);
      bool showAnchor = !isRunning && hasAnchorBudget;
      if (panelAnchorBar != null) panelAnchorBar.SetActive(showAnchor);

      if (btnFastForward != null) btnFastForward.gameObject.SetActive(isRunning);

      SetSlotButtonInteractable(btnReset, !isRunning);
      SetSlotButtonInteractable(btnHint, !isRunning);
      RefreshUndoRedoState();

      if (imgPlayStop != null)
      {
        imgPlayStop.sprite = isRunning ? sprStopCompass : sprGoCompass;
      }

      HideStatus();
    }

    private void RefreshFastForward(bool isFast)
    {
      if (btnFastForward != null && _slotFrames.TryGetValue(btnFastForward, out Image slotFrame) && slotFrame != null)
      {
        slotFrame.color = isFast ? ColorFastSlotActive : ColorSlotEnabled;
        if (_slotIcons.TryGetValue(btnFastForward, out Image ffIcon) && ffIcon != null)
        {
          ffIcon.color = isFast ? ColorActive : new Color(0.92f, 0.90f, 0.86f, 0.88f);
        }
      }
      else if (imgFastForward != null)
      {
        imgFastForward.color = isFast ? ColorActive : ColorInactiveMode;
      }

      float targetScale = isFast ? 1.08f : 0.96f;
      if (btnFastForward != null && btnFastForward.TryGetComponent(out UIButtonPunch punch))
        punch.SetBaseScale(targetScale);
      else if (btnFastForward != null)
        btnFastForward.transform.localScale = Vector3.one * targetScale;
    }

    private void HandleRunFinished(RunResult result)
    {
      if (result == null) return;
      if (result.Outcome == Outcome.Won)
      {
        Economy.LevelCoinRewardResult coins = runner != null ? runner.LastWinCoinReward : default;
        bool isChapterEnd = _progressionService != null && _progressionService.IsLastLevelOfCurrentChapter;
        int chapterNum = _progressionService != null ? _progressionService.CurrentChapter : 1;
        HudWinFeedback feedback = GameplayHudPresenter.BuildWinFeedback(
          coins, isChapterEnd, chapterNum, panelWinCoinBanner != null, _locService);

        if (feedback.ShowCoinBanner)
        {
          ShowWinCoinBannerAndBurst(coins, feedback);
        }
        if (!string.IsNullOrEmpty(feedback.ToastMessage))
        {
          ShowStatus(feedback.ToastMessage, feedback.ToastDuration);
        }
      }
      else
      {
        ShowStatus(_locService != null ? _locService.GetFailReasonName(result.Reason) : result.Reason.ToString());
      }
    }


    private void OnHintClicked()
    {
      if (CheckLocked("Hint", "btn_hint")) return;
      if (runner != null && runner.IsRunning) return;

      if (hintController != null)
      {
        if (hintController.TryRevealNextHint(out _))
        {
          runner?.NotifyHintUsedInAttempt();
        }
        RefreshHintBadge();
        OnHintButtonUsed?.Invoke();
      }
    }

    private bool CheckLocked(string actionName, string targetName)
    {
      if (_inputLock == null || !_inputLock.IsActionNameLocked(actionName)) return false;
      _inputLock.NotifyLockedTap(targetName);
      return true;
    }

    /// <summary>Pulses the Play button only while actively spotlighted by tutorial.</summary>

    public bool TryGetTutorialTargetRect(string uiId, out RectTransform rect)
    {
      rect = null;
      if (string.IsNullOrEmpty(uiId)) return false;

      switch (uiId)
      {
        case "btn_play":
        case "play_button": rect = BtnPlayStopRect; return rect != null;
        case "btn_undo": rect = BtnUndoRect; return rect != null;
        case "btn_redo": rect = BtnRedoRect; return rect != null;
        case "btn_reset": rect = BtnResetRect; return rect != null;
        case "btn_mode_anchor": rect = btnModeAnchor != null ? btnModeAnchor.GetComponent<RectTransform>() : null; return rect != null;
        case "btn_mode_place": rect = btnModePlace != null ? btnModePlace.GetComponent<RectTransform>() : null; return rect != null;
        case "btn_mode_erase": rect = btnModeErase != null ? btnModeErase.GetComponent<RectTransform>() : null; return rect != null;
        case "panel_budget": rect = panelBudgetBar != null ? panelBudgetBar.GetComponent<RectTransform>() : null; return rect != null;
        case "panel_anchor": rect = panelAnchorBar != null ? panelAnchorBar.GetComponent<RectTransform>() : null; return rect != null;
        case "btn_hint": rect = BtnHintRect; return rect != null;
        case "btn_fast_forward": rect = btnFastForward != null ? btnFastForward.GetComponent<RectTransform>() : null; return rect != null;
        default: return false;
      }
    }


    private void OnModeButtonClicked(EditToolMode mode)
    {
      string modeId = GameplayHudPresenter.GetModeTargetId(mode);
      if (_inputLock != null && _inputLock.IsActive && !_inputLock.IsUiTargetAllowed(modeId))
      {
        _inputLock.NotifyLockedTap(modeId);
        return;
      }
      cameraController?.SetPanMode(false);
      if (pathDrawer == null) return;
      pathDrawer.SetMode(mode);
    }

    private void OnHomeClicked()
    {
      if (CheckLocked("SystemNav", "btn_home")) return;
      if (_sceneNavigator != null && _sceneNavigator.IsTransitioning) return;
      _audio?.SetMusicDucked(false);
      _sceneNavigator?.TransitionToScene(mainMenuSceneName);
    }

    private void ShowChapterVictoryPopup()
    {
      if (!VictoryPopup.IsActive && panelVictory == null) return;
      HideStatus();
      _audio?.SetMusicDucked(true);
      VictoryPopup.Show();
    }

    private void OnVictoryReplayClicked()
    {
      if ((_sceneNavigator != null && _sceneNavigator.IsTransitioning) || runner == null) return;
      _audio?.SetMusicDucked(false);
      int nextIdx = 0;
      bool hasNext = _progressionService != null && _progressionService.TryGetNextChapterFirstIndex(out nextIdx);
      if (hasNext)
      {
        _progressionService.SelectLevel(nextIdx);
        string targetId = _progressionService.CurrentLevelId;
        _sceneNavigator?.TransitionAction(() => runner.LoadLevel(targetId));
      }
      else
      {
        _sceneNavigator?.TransitionToScene(mainMenuSceneName);
      }
    }



    private void HandleCameraViewModified(bool modified)
    {
      if (btnResetCamera != null)
      {
        btnResetCamera.gameObject.SetActive(modified);
      }
      RefreshPanCameraButton();
    }

    private void HandlePanModeChanged(bool active)
    {
      RefreshPanCameraButton();
    }

    private void OnResetCameraClicked()
    {
      if (CheckLocked("SystemNav", "btn_reset_camera")) return;
      _audio?.PlayButtonClick();
      HapticFeedback.LightTap();
      cameraController?.ResetToOverview();
    }

    private void OnPanCameraClicked()
    {
      if (CheckLocked("SystemNav", "btn_pan_camera")) return;
      if (cameraController == null) return;
      _audio?.PlayButtonClick();
      HapticFeedback.LightTap();
      cameraController.TogglePanMode();
    }

    private void RefreshPanCameraButton()
    {
      if (btnPanCamera == null) return;
      bool show = cameraController != null && (cameraController.IsZoomedIn || cameraController.IsPanModeActive);
      btnPanCamera.gameObject.SetActive(show);

      bool active = cameraController != null && cameraController.IsPanModeActive;
      if (_slotFrames.TryGetValue(btnPanCamera, out Image frame) && frame != null)
      {
        frame.color = active ? ColorFastSlotActive : ColorSlotEnabled;
      }

      float targetScale = active ? 1.08f : 1.0f;
      if (btnPanCamera.TryGetComponent(out UIButtonPunch punch))
        punch.SetBaseScale(targetScale);
      else
        btnPanCamera.transform.localScale = Vector3.one * targetScale;
    }

  }
}