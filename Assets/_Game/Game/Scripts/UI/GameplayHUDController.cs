using System;
using System.Collections;
using System.Collections.Generic;
using GheGame.Core;
using GheGame.Game.Audio;
using GheGame.Game.Board;
using GheGame.Game.Gameplay;
using GheGame.Game.Localization;
using GheGame.Game.Tutorial;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Manages all 4 HUD corners in Railbound style (event-driven, zero per-frame Update polling),
  /// including wooden slot button backing, active tool halo, Undo/Redo, visual Hint Booster,
  /// Play button tutorial pulse hook, Tide countdown badge, and Chapter 1 Victory Screen.
  /// </summary>
  public class GameplayHUDController : MonoBehaviour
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

    [Header("Tide Gauge (Auto-shown on Bridge/Shoal levels)")]
    [SerializeField] private GameObject panelTideGauge;
    [SerializeField] private TMP_Text txtTide;
    [SerializeField] private TideProgressBarView tideProgressBar;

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
    [SerializeField] private CoinFlyVFX coinFlyVfx;

    [Header("Portrait Camera Controls (Phase 7)")]
    [SerializeField] private PortraitCameraController cameraController;
    [SerializeField] private Button btnResetCamera;
    [SerializeField] private Button btnPanCamera;

    [Header("Floating Radio Wheel (Canvas SafeArea Prefab)")]
    [SerializeField] private RadioWheelUI radioWheel;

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
    public RectTransform RadioWheelButtonRect => radioWheel != null ? radioWheel.FloatingButtonRect : null;

    private static readonly Color ColorTextNormal = new Color(0.176f, 0.129f, 0.094f, 1f); // #2D2118
    private static readonly Color ColorTextEmpty = new Color(0.851f, 0.220f, 0.161f, 1f); // #D93829
    private static readonly Color ColorTideHigh = new Color(0.102f, 0.420f, 0.471f, 1f); // #1A6B78
    private static readonly Color ColorTideLow = new Color(0.761f, 0.400f, 0.110f, 1f); // #C2661C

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

    private Coroutine _tidePopRoutine;
    private int _lastTideTick;
    private Coroutine _playPulseRoutine;
    private GameObject _playPulseHalo;
    private Image _playPulseHaloImg;
    private bool _playPulseActive;
    private Coroutine _hintPulseRoutine;
    private GameObject _hintPulseHalo;
    private Image _hintPulseHaloImg;
    private bool _hintPulseActive;
    private bool? _lastTideHigh;
    private bool _isToastAnimating;
    private Coroutine _winCoinRoutine;
    private Camera _cachedMainCam;
    private int _lastVictoryScreenW;
    private int _lastVictoryScreenH;
    private static Sprite _resetCameraIconSprite;
    private static Sprite _panCameraIconSprite;

    private void Awake()
    {
      _cachedMainCam = Camera.main;
      if (btnHome != null) btnHome.onClick.AddListener(OnHomeClicked);
      if (btnReset != null) btnReset.onClick.AddListener(() => { if (!CheckLocked(TutorialAction.UndoReset, "btn_reset")) runner?.ResetBoard(); });
      if (btnUndo != null) btnUndo.onClick.AddListener(() => { if (!CheckLocked(TutorialAction.UndoReset, "btn_undo")) runner?.UndoLastStroke(); });
      if (btnRedo != null) btnRedo.onClick.AddListener(() => { if (!CheckLocked(TutorialAction.UndoReset, "btn_redo")) runner?.RedoLastStroke(); });
      if (btnHint != null) btnHint.onClick.AddListener(OnHintClicked);

      if (btnModePlace != null) btnModePlace.onClick.AddListener(() => OnModeButtonClicked(EditToolMode.Place));
      if (btnModeErase != null) btnModeErase.onClick.AddListener(() => OnModeButtonClicked(EditToolMode.Erase));
      if (btnModeAnchor != null) btnModeAnchor.onClick.AddListener(() => OnModeButtonClicked(EditToolMode.Anchor));

      if (btnPlayStop != null) btnPlayStop.onClick.AddListener(() =>
      {
        if ((runner == null || !runner.IsRunning) && CheckLocked(TutorialAction.Play, "btn_play")) return;
        runner?.TogglePlayStop();
      });
      if (btnFastForward != null) btnFastForward.onClick.AddListener(() =>
      {
        if (!CheckLocked(TutorialAction.SystemNav, "btn_fast_forward")) runner?.ToggleFastForward();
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
      EnsureDropShadow(panelTideGauge, -5f);
      if (tideProgressBar == null && panelTideGauge != null)
      {
        tideProgressBar = TideProgressBarView.EnsureAttached(panelTideGauge, txtTide);
      }
      else if (tideProgressBar != null)
      {
        tideProgressBar.InitializeUi(txtTide);
      }
      if (txtLevelId != null && txtLevelId.transform.parent != null)
        EnsureDropShadow(txtLevelId.transform.parent.gameObject, -5f);
      if (btnPlayStop != null)
        EnsureDropShadow(btnPlayStop.gameObject, -10f);

      // Defensively remove any legacy Guide button left in an un-migrated scene
      Transform legacyGuide = transform.Find("SafeArea/TopHudBar/Btn_Guide");
      if (legacyGuide != null) legacyGuide.gameObject.SetActive(false);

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

      if (panelVictory != null) panelVictory.SetActive(false);

      // Bind HUD Toast callback to the SafeArea RadioWheelUI prefab instance
      if (radioWheel == null) radioWheel = GetComponentInChildren<RadioWheelUI>(true);
      if (radioWheel != null) radioWheel.SetToastCallback(ShowStatus);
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
        runner.OnTideChanged += RefreshTide;
        runner.OnTideTimelineUpdated += RefreshTideTimeline;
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
      LocalizationUtils.OnLanguageChanged += RefreshLocalizedLabels;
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
        runner.OnTideChanged -= RefreshTide;
        runner.OnTideTimelineUpdated -= RefreshTideTimeline;
        runner.OnChapterCompleted -= ShowChapterVictoryPopup;
      }
      if (hintController != null) hintController.OnHintStateChanged -= RefreshHintBadge;
      if (cameraController != null)
      {
        cameraController.OnCameraViewModified -= HandleCameraViewModified;
        cameraController.OnPanModeChanged -= HandlePanModeChanged;
      }
      LocalizationUtils.OnLanguageChanged -= RefreshLocalizedLabels;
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
      if (panelVictory != null && panelVictory.activeSelf &&
          (Screen.width != _lastVictoryScreenW || Screen.height != _lastVictoryScreenH))
      {
        FitVictoryBox();
      }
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
        txtLevelId.text = GameSession.FormatLabel(board.CurrentLevel.Id);
      }

      _lastBudgetShown = -1;
      RefreshBudget();
      RefreshHintBadge();
      RefreshToolMode(pathDrawer != null ? pathDrawer.CurrentMode : EditToolMode.Place);
      RefreshRunState(runner != null && runner.IsRunning);
      RefreshFastForward(runner != null && runner.IsFastForward);

      bool showTide = board != null && board.HasTideObstacles;
      if (panelTideGauge != null) panelTideGauge.SetActive(showTide);
      _lastTideHigh = null;
      if (showTide && board.CurrentLevel != null)
      {
        tideProgressBar?.Configure(board.CurrentLevel.TidePeriod, board.CurrentLevel.TideHigh);
        bool startHigh = Simulation.IsHighTide(0, board.CurrentLevel.TidePeriod, board.CurrentLevel.TideHigh);
        RefreshTide(0, startHigh);
        RefreshTideTimeline(0, 0f, true);
      }

      if (panelVictory != null) panelVictory.SetActive(false);
      SetPlayButtonPulse(false);
      SetHintButtonHighlight(false);
      AudioManager.SetMusicDucked(false);
      HideStatus();
    }

    private void RefreshLocalizedLabels()
    {
      RefreshHintBadge();
      if (panelTideGauge != null && panelTideGauge.activeSelf && _lastTideHigh.HasValue)
      {
        RefreshTide(_lastTideTick, _lastTideHigh.Value);
      }
      if (panelVictory != null && panelVictory.activeSelf)
      {
        ApplyVictoryLocalization();
      }
    }

    private void RefreshHintBadge()
    {
      if (txtHintBadge == null) return;
      if (GameSession.IsCurrentLevelFreeHint)
      {
        LocalizationUtils.Apply(txtHintBadge, LocKey.HudHintFree);
        txtHintBadge.color = new Color(0.12f, 0.56f, 0.28f, 1f);
      }
      else
      {
        int count = GameSession.HintBoosters;
        txtHintBadge.text = count.ToString();
        txtHintBadge.color = count == 0 ? ColorTextEmpty : ColorTextNormal;
      }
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

    private IEnumerator PopBudgetNumberRoutine()
    {
      float duration = 0.14f;
      float elapsed = 0f;
      while (elapsed < duration)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float s = 1f + Mathf.Sin(t * Mathf.PI) * 0.24f;
        txtBudgetCount.transform.localScale = Vector3.one * s;
        yield return null;
      }
      txtBudgetCount.transform.localScale = Vector3.one;
      _budgetPopRoutine = null;
    }

    private void RefreshTide(int tick, bool isHighTide)
    {
      _lastTideTick = tick;
      if (txtTide == null || board == null || board.CurrentLevel == null) return;
      if (panelTideGauge != null && !panelTideGauge.activeSelf) return;

      int period = Mathf.Max(1, board.CurrentLevel.TidePeriod);
      int high = Mathf.Clamp(board.CurrentLevel.TideHigh, 0, period);
      int phase = tick % period;
      int ticksLeft = isHighTide ? (high - phase) : (period - phase);

      LocalizationUtils.ApplyFormat(txtTide, isHighTide ? LocKey.HudTideHigh : LocKey.HudTideLow, ticksLeft);
      txtTide.color = isHighTide ? ColorTideHigh : ColorTideLow;

      if (_lastTideHigh.HasValue && _lastTideHigh.Value != isHighTide && panelTideGauge != null && panelTideGauge.activeInHierarchy)
      {
        if (_tidePopRoutine != null) StopCoroutine(_tidePopRoutine);
        _tidePopRoutine = StartCoroutine(PopTideGaugeRoutine());
      }
      _lastTideHigh = isHighTide;
    }

    private void RefreshTideTimeline(int activeTick, float subTickProgress, bool isIdle)
    {
      if (tideProgressBar == null || panelTideGauge == null || !panelTideGauge.activeSelf) return;
      tideProgressBar.SetTimeline(activeTick, subTickProgress, isIdle);
    }

    private IEnumerator PopTideGaugeRoutine()
    {
      Transform tr = panelTideGauge.transform;
      float duration = 0.22f;
      float elapsed = 0f;
      while (elapsed < duration)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float s = 1f + Mathf.Sin(t * Mathf.PI) * 0.12f;
        tr.localScale = Vector3.one * s;
        yield return null;
      }
      tr.localScale = Vector3.one;
      _tidePopRoutine = null;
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
        if (coins.TotalCoins > 0 && panelWinCoinBanner != null)
        {
          ShowWinCoinBannerAndBurst(coins);
          if (!GameSession.HasNextLevel)
          {
            ShowStatus(LocalizationUtils.Get(LocKey.HudWinChapterToast), 4f);
          }
        }
        else if (!GameSession.HasNextLevel)
        {
          string chapterMsg = LocalizationUtils.Get(LocKey.HudWinChapterToast);
          if (coins.TotalCoins > 0)
            chapterMsg += $"\n+{coins.TotalCoins} {LocalizationUtils.Get(LocKey.CoinUnit)}";
          ShowStatus(chapterMsg, 4f);
        }
        else if (coins.NoHintBonusCoins > 0)
        {
          int baseEarned = coins.FirstClearCoins + coins.ReplayCoins;
          ShowStatus(LocalizationUtils.Format(LocKey.HudWinCoinsMastery, baseEarned, coins.NoHintBonusCoins));
        }
        else if (coins.TotalCoins > 0)
        {
          ShowStatus(LocalizationUtils.Format(LocKey.HudWinCoins, coins.TotalCoins));
        }
        else
        {
          ShowStatus(LocalizationUtils.Get(LocKey.HudWinCoinCapReached));
        }
      }
      else
      {
        ShowStatus(LocalizationUtils.GetFailReason(result.Reason));
      }
    }

    private void ShowWinCoinBannerAndBurst(Economy.LevelCoinRewardResult coins)
    {
      if (txtWinCoinAmount != null)
      {
        txtWinCoinAmount.text = $"+{coins.TotalCoins} {LocalizationUtils.Get(LocKey.CoinUnit)}";
      }

      if (txtWinCoinSub != null)
      {
        if (coins.NoHintBonusCoins > 0)
        {
          txtWinCoinSub.text = LocalizationUtils.Format(LocKey.HudWinCoinMasteryTag, coins.NoHintBonusCoins);
        }
        else if (coins.ReplayCoins > 0)
        {
          txtWinCoinSub.text = LocalizationUtils.Get(LocKey.HudWinCoinReplayTag);
        }
        else
        {
          txtWinCoinSub.text = LocalizationUtils.Get(LocKey.HudWinCoinClearTag);
        }
      }

      int endBal = EconomyServiceBridge.Economy != null ? EconomyServiceBridge.Economy.Coins : coins.TotalCoins;
      int startBal = runner != null ? runner.BalanceBeforeLastWin : Mathf.Max(0, endBal - coins.TotalCoins);

      if (txtWinWalletTotal != null) txtWinWalletTotal.text = startBal.ToString("N0");

      if (panelWinCoinBanner != null)
      {
        panelWinCoinBanner.SetActive(false);
      }

      if (_winCoinRoutine != null)
      {
        StopCoroutine(_winCoinRoutine);
        _winCoinRoutine = null;
      }

      if (gameObject.activeInHierarchy)
      {
        _winCoinRoutine = StartCoroutine(AnimateWinCoinBannerRoutine(coins.TotalCoins, startBal, endBal));
      }
      else if (txtWinWalletTotal != null)
      {
        txtWinWalletTotal.text = endBal.ToString("N0");
      }
    }

    private IEnumerator AnimateWinCoinBannerRoutine(int coinsTotal, int startBal, int endBal)
    {
      // Let final dock SFX settle, Victory fanfare establish, and convoy depart cleanly before popping Coin reward
      const float staggerDelay = 0.48f;
      float delayElapsed = 0f;
      while (delayElapsed < staggerDelay)
      {
        delayElapsed += Time.unscaledDeltaTime;
        yield return null;
      }

      Transform boxTr = panelWinCoinBanner != null ? panelWinCoinBanner.transform : null;
      if (panelWinCoinBanner != null) panelWinCoinBanner.SetActive(true);
      if (winCoinBannerGroup != null) winCoinBannerGroup.alpha = 0f;
      if (boxTr != null) boxTr.localScale = Vector3.one * 0.82f;

      if (_cachedMainCam == null) _cachedMainCam = Camera.main;
      Vector3 rawScreen = (_cachedMainCam != null && board != null && board.MotherTransform != null)
        ? _cachedMainCam.WorldToScreenPoint(board.MotherTransform.position)
        : new Vector3(Screen.width * 0.5f, Screen.height * 0.52f, 0f);
      Vector3 originScreenPos = new Vector3(
        Mathf.Clamp(rawScreen.x, Screen.width * 0.15f, Screen.width * 0.85f),
        Mathf.Clamp(rawScreen.y, Screen.height * 0.25f, Screen.height * 0.68f),
        0f);

      if (coinFlyVfx != null && winWalletPillRt != null)
      {
        coinFlyVfx.PlayCoinBurst(
          originScreenPos,
          winWalletPillRt,
          coinsTotal,
          startBal,
          endBal,
          txtWinWalletTotal,
          onComplete: null,
          audioVolumeScale: 0.88f,
          playFinalRewardChime: true,
          paceScale: 1.05f);
      }
      else if (txtWinWalletTotal != null)
      {
        txtWinWalletTotal.text = endBal.ToString("N0");
      }

      const float dur = 0.22f;
      float e = 0f;
      while (e < dur)
      {
        e += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(e / dur);
        float back = 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f);
        if (winCoinBannerGroup != null) winCoinBannerGroup.alpha = 1f - Mathf.Pow(1f - t, 3f);
        if (boxTr != null) boxTr.localScale = Vector3.one * Mathf.LerpUnclamped(0.82f, 1f, back);
        yield return null;
      }

      if (winCoinBannerGroup != null) winCoinBannerGroup.alpha = 1f;
      if (boxTr != null) boxTr.localScale = Vector3.one;
      _winCoinRoutine = null;
    }

    private void OnHintClicked()
    {
      if (CheckLocked(TutorialAction.Hint, "btn_hint")) return;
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

    private static bool CheckLocked(TutorialAction action, string targetName)
    {
      if (!InputGate.IsActionLocked(action)) return false;
      InputGate.NotifyLockedTap(targetName);
      return true;
    }

    /// <summary>Pulses the Play button only while actively spotlighted by tutorial.</summary>
    public void SetPlayButtonPulse(bool active)
    {
      _playPulseActive = active && btnPlayStop != null;
      if (!_playPulseActive)
      {
        StopButtonPulse(ref _playPulseRoutine, _playPulseHalo, btnPlayStop);
        return;
      }

      EnsureHalo(btnPlayStop, ref _playPulseHalo, ref _playPulseHaloImg, "Btn_PlayStop_TutorialHalo", 36f);
      if (_playPulseHalo != null) _playPulseHalo.SetActive(true);
      if (_playPulseRoutine == null && gameObject.activeInHierarchy)
      {
        _playPulseRoutine = StartCoroutine(ButtonPulseRoutine(isPlayButton: true));
      }
    }

    /// <summary>Highlights and pulses the Hint bulb button when unlocked at the 40s stuck threshold.</summary>
    public void SetHintButtonHighlight(bool active)
    {
      _hintPulseActive = active && btnHint != null;
      if (!_hintPulseActive)
      {
        StopButtonPulse(ref _hintPulseRoutine, _hintPulseHalo, btnHint);
        return;
      }

      EnsureHalo(btnHint, ref _hintPulseHalo, ref _hintPulseHaloImg, "Btn_Hint_TutorialHalo", 28f);
      if (_hintPulseHalo != null) _hintPulseHalo.SetActive(true);
      if (_hintPulseRoutine == null && gameObject.activeInHierarchy)
      {
        _hintPulseRoutine = StartCoroutine(ButtonPulseRoutine(isPlayButton: false));
      }
    }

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
        case "panel_tide": rect = panelTideGauge != null ? panelTideGauge.GetComponent<RectTransform>() : null; return rect != null;
        case "panel_budget": rect = panelBudgetBar != null ? panelBudgetBar.GetComponent<RectTransform>() : null; return rect != null;
        case "panel_anchor": rect = panelAnchorBar != null ? panelAnchorBar.GetComponent<RectTransform>() : null; return rect != null;
        case "btn_hint": rect = BtnHintRect; return rect != null;
        case "btn_fast_forward": rect = btnFastForward != null ? btnFastForward.GetComponent<RectTransform>() : null; return rect != null;
        default: return false;
      }
    }

    private void StopButtonPulse(ref Coroutine routine, GameObject halo, Button targetBtn)
    {
      if (routine != null)
      {
        StopCoroutine(routine);
        routine = null;
      }
      if (halo != null) halo.SetActive(false);
      if (targetBtn != null)
      {
        if (targetBtn.TryGetComponent(out UIButtonPunch punch))
          punch.SetBaseScale(1f);
        else
          targetBtn.transform.localScale = Vector3.one;
      }
    }

    private void EnsureHalo(Button targetBtn, ref GameObject haloObj, ref Image haloImg, string haloName, float extraPad)
    {
      if (haloObj != null || targetBtn == null || targetBtn.transform.parent == null) return;
      if (_modeHaloSprite == null) _modeHaloSprite = CreateSoftRoundedSprite(64);

      RectTransform btnRt = targetBtn.GetComponent<RectTransform>();
      if (btnRt == null) return;

      haloObj = new GameObject(haloName);
      haloObj.layer = 5;
      haloObj.transform.SetParent(targetBtn.transform.parent, false);
      haloObj.transform.SetSiblingIndex(targetBtn.transform.GetSiblingIndex());

      haloImg = haloObj.AddComponent<Image>();
      haloImg.sprite = _modeHaloSprite;
      haloImg.color = new Color(1.00f, 0.88f, 0.30f, 0.88f);
      haloImg.raycastTarget = false;

      RectTransform haloRt = haloImg.rectTransform;
      haloRt.anchorMin = btnRt.anchorMin;
      haloRt.anchorMax = btnRt.anchorMax;
      haloRt.pivot = btnRt.pivot;
      haloRt.anchoredPosition = btnRt.anchoredPosition;
      haloRt.sizeDelta = btnRt.sizeDelta + new Vector2(extraPad, extraPad);
      haloObj.SetActive(false);
    }

    private IEnumerator ButtonPulseRoutine(bool isPlayButton)
    {
      float phase = 0f;
      Button targetBtn = isPlayButton ? btnPlayStop : btnHint;
      GameObject haloObj = isPlayButton ? _playPulseHalo : _hintPulseHalo;
      Image haloImg = isPlayButton ? _playPulseHaloImg : _hintPulseHaloImg;
      UIButtonPunch punch = targetBtn != null ? targetBtn.GetComponent<UIButtonPunch>() : null;

      while ((isPlayButton ? _playPulseActive : _hintPulseActive) && targetBtn != null)
      {
        phase += Time.unscaledDeltaTime * 4.4f;
        float wave = 0.5f + 0.5f * Mathf.Sin(phase);
        float scale = Mathf.Lerp(1.00f, 1.085f, wave);
        if (punch != null) punch.SetBaseScale(scale);
        else targetBtn.transform.localScale = Vector3.one * scale;

        if (haloImg != null)
        {
          float haloScale = Mathf.Lerp(1.00f, 1.15f, wave);
          haloImg.transform.localScale = Vector3.one * haloScale;
          haloImg.color = new Color(1.00f, 0.88f, 0.30f, Mathf.Lerp(0.45f, 0.94f, wave));
        }

        yield return null;
      }

      if (punch != null) punch.SetBaseScale(1f);
      else if (targetBtn != null) targetBtn.transform.localScale = Vector3.one;
      if (haloObj != null) haloObj.SetActive(false);
      if (isPlayButton) _playPulseRoutine = null;
      else _hintPulseRoutine = null;
    }

    private void OnModeButtonClicked(EditToolMode mode)
    {
      string modeId = mode == EditToolMode.Anchor
        ? "btn_mode_anchor"
        : (mode == EditToolMode.Erase ? "btn_mode_erase" : "btn_mode_place");
      if (InputGate.IsActive && !InputGate.Current.IsUiTargetAllowed(modeId))
      {
        InputGate.NotifyLockedTap(modeId);
        return;
      }
      cameraController?.SetPanMode(false);
      if (pathDrawer == null) return;
      pathDrawer.SetMode(mode);
    }

    private void OnHomeClicked()
    {
      if (CheckLocked(TutorialAction.SystemNav, "btn_home")) return;
      if (CloudTransition.IsTransitioning) return;
      CloudTransition.TransitionToScene(mainMenuSceneName);
    }

    private void ShowChapterVictoryPopup()
    {
      if (panelVictory == null) return;
      HideStatus();
      AudioManager.SetMusicDucked(true);
      panelVictory.SetActive(true);
      ApplyVictoryLocalization();
      FitVictoryBox();
      StartCoroutine(PlayChapterVictoryRoutine());
    }

    private void FitVictoryBox()
    {
      _lastVictoryScreenW = Screen.width;
      _lastVictoryScreenH = Screen.height;
      if (boxVictory == null || panelVictory == null) return;
      if (panelVictory.transform is RectTransform pRt && pRt.rect.width > 1f && pRt.rect.height > 1f)
      {
        float baseW = Mathf.Max(200f, boxVictory.sizeDelta.x);
        float baseH = Mathf.Max(200f, boxVictory.sizeDelta.y);
        float fit = Mathf.Clamp(Mathf.Min((pRt.rect.width - 60f) / baseW, (pRt.rect.height - 140f) / baseH), 0.60f, 1.05f);
        boxVictory.localScale = Vector3.one * fit;
      }
    }

    private void ApplyVictoryLocalization()
    {
      LocalizationUtils.Apply(txtVictoryRibbon, LocKey.VictoryRibbon);
      LocalizationUtils.ApplyFormat(txtVictoryBody, LocKey.VictoryBody, GameSession.TotalLevels);
      LocalizationUtils.Apply(txtVictoryReplayLabel, LocKey.VictoryReplay);
      LocalizationUtils.Apply(txtVictoryMenuLabel, LocKey.VictoryMenu);
    }

    private IEnumerator PlayChapterVictoryRoutine()
    {
      if (victoryStars != null)
      {
        for (int i = 0; i < victoryStars.Length; i++)
        {
          if (victoryStars[i] != null) victoryStars[i].transform.localScale = Vector3.zero;
        }
      }

      if (boxVictory != null)
      {
        float dur = 0.28f;
        float t = 0f;
        while (t < dur)
        {
          t += Time.unscaledDeltaTime;
          float k = Mathf.Clamp01(t / dur);
          float back = 1f + 2.4f * Mathf.Pow(k - 1f, 3f) + 1.4f * Mathf.Pow(k - 1f, 2f);
          boxVictory.localScale = Vector3.one * Mathf.LerpUnclamped(0.70f, 1f, back);
          yield return null;
        }
        boxVictory.localScale = Vector3.one;
      }

      if (victoryStars != null)
      {
        for (int i = 0; i < victoryStars.Length; i++)
        {
          if (victoryStars[i] != null)
          {
            AudioManager.PlayDockSuccess();
            HapticFeedback.LightTap();
            StartCoroutine(PopStarRoutine(victoryStars[i].transform));
            float waitStar = 0.15f;
            while (waitStar > 0f)
            {
              waitStar -= Time.unscaledDeltaTime;
              yield return null;
            }
          }
        }
      }
    }

    private static IEnumerator PopStarRoutine(Transform star)
    {
      float dur = 0.26f;
      float t = 0f;
      while (t < dur)
      {
        if (star == null) yield break;
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / dur);
        float back = 1f + 2.8f * Mathf.Pow(k - 1f, 3f) + 1.8f * Mathf.Pow(k - 1f, 2f);
        star.localScale = Vector3.one * Mathf.Max(0f, back);
        yield return null;
      }
      if (star != null) star.localScale = Vector3.one;
    }

    private void OnVictoryReplayClicked()
    {
      if (CloudTransition.IsTransitioning || runner == null) return;
      GameSession.SelectLevel(0);
      CloudTransition.TransitionAction(() => runner.LoadLevel(GameSession.CurrentLevelId));
    }

    private void ShowStatus(string message, float duration = -1f)
    {
      if (panelStatusToast == null) return;

      if (_toastRoutine != null)
      {
        StopCoroutine(_toastRoutine);
        _toastRoutine = null;
      }

      if (!_isToastAnimating && _toastRect != null)
      {
        _toastBasePos = _toastRect.anchoredPosition;
      }

      panelStatusToast.SetActive(true);

      if (txtStatus != null)
      {
        txtStatus.text = message;

        if (_toastTextLayout != null)
        {
          float safeWidth = _toastRect != null && _toastRect.parent is RectTransform safeRt && safeRt.rect.width > 100f
            ? safeRt.rect.width
            : 1080f;
          // Portrait: Toast sits directly under Top HUD and spans SafeArea width minus side margins
          float responsiveMax = Mathf.Clamp(safeWidth - 280f, 440f, maxToastTextWidth);
          Vector2 naturalSize = txtStatus.GetPreferredValues(message);
          _toastTextLayout.preferredWidth = naturalSize.x > responsiveMax ? responsiveMax : -1f;
        }

        txtStatus.ForceMeshUpdate();
      }

      if (_toastRect != null)
      {
        LayoutRebuilder.ForceRebuildLayoutImmediate(_toastRect);
        if (txtStatus != null) txtStatus.ForceMeshUpdate();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_toastRect);
      }

      float waitTime = duration < 0f ? defaultToastDuration : duration;
      _toastRoutine = StartCoroutine(ToastLifecycleRoutine(waitTime));
    }

    private IEnumerator ToastLifecycleRoutine(float holdDuration)
    {
      _isToastAnimating = true;
      float inTime = 0.20f;
      float elapsed = 0f;
      Vector2 hiddenPos = _toastBasePos + new Vector2(0f, 28f);

      while (elapsed < inTime)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / inTime);
        float ease = 1f - Mathf.Pow(1f - t, 3f);

        if (_toastRect != null) _toastRect.anchoredPosition = Vector2.Lerp(hiddenPos, _toastBasePos, ease);
        if (_toastGroup != null) _toastGroup.alpha = ease;
        yield return null;
      }

      if (_toastRect != null) _toastRect.anchoredPosition = _toastBasePos;
      if (_toastGroup != null) _toastGroup.alpha = 1f;

      if (holdDuration <= 0f)
      {
        _isToastAnimating = false;
        _toastRoutine = null;
        yield break;
      }

      float holdElapsed = 0f;
      while (holdElapsed < holdDuration)
      {
        holdElapsed += Time.unscaledDeltaTime;
        yield return null;
      }

      float outTime = 0.20f;
      elapsed = 0f;
      Vector2 exitPos = _toastBasePos + new Vector2(0f, 18f);

      while (elapsed < outTime)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / outTime);
        float ease = t * t;

        if (_toastRect != null) _toastRect.anchoredPosition = Vector2.Lerp(_toastBasePos, exitPos, ease);
        if (_toastGroup != null) _toastGroup.alpha = 1f - ease;
        yield return null;
      }

      panelStatusToast.SetActive(false);
      if (_toastRect != null) _toastRect.anchoredPosition = _toastBasePos;
      if (_toastGroup != null) _toastGroup.alpha = 1f;
      _isToastAnimating = false;
      _toastRoutine = null;
    }

    private void HideStatus()
    {
      if (_toastRoutine != null)
      {
        StopCoroutine(_toastRoutine);
        _toastRoutine = null;
      }
      _isToastAnimating = false;
      if (_toastRect != null) _toastRect.anchoredPosition = _toastBasePos;
      if (_toastGroup != null) _toastGroup.alpha = 1f;
      if (panelStatusToast != null) panelStatusToast.SetActive(false);

      if (_winCoinRoutine != null)
      {
        StopCoroutine(_winCoinRoutine);
        _winCoinRoutine = null;
      }
      if (panelWinCoinBanner != null) panelWinCoinBanner.SetActive(false);
      coinFlyVfx?.StopAndReset();
    }

    private void PlayBudgetDepletedFeedback()
    {
      bool isAnchorMode = pathDrawer != null && pathDrawer.CurrentMode == EditToolMode.Anchor;
      RectTransform targetRect = isAnchorMode ? _anchorRect : _budgetRect;
      Vector2 basePos = isAnchorMode ? _anchorBasePos : _budgetBasePos;
      TMP_Text targetTxt = isAnchorMode ? txtAnchorCount : txtBudgetCount;

      if (targetRect == null || !targetRect.gameObject.activeInHierarchy) return;

      if (_budgetShakeRoutine != null)
      {
        StopCoroutine(_budgetShakeRoutine);
        RestoreBarPositions();
      }
      _budgetShakeRoutine = StartCoroutine(BarShakeRoutine(targetRect, basePos, targetTxt));
    }

    private void RestoreBarPositions()
    {
      if (_budgetRect != null) _budgetRect.anchoredPosition = _budgetBasePos;
      if (_anchorRect != null) _anchorRect.anchoredPosition = _anchorBasePos;
      if (txtBudgetCount != null) txtBudgetCount.transform.localScale = Vector3.one;
      if (txtAnchorCount != null) txtAnchorCount.transform.localScale = Vector3.one;
    }

    private IEnumerator BarShakeRoutine(RectTransform targetRect, Vector2 basePos, TMP_Text targetTxt)
    {
      float duration = 0.28f;
      float elapsed = 0f;

      while (elapsed < duration)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float shakeX = Mathf.Sin(t * Mathf.PI * 6f) * 14f * (1f - t);
        targetRect.anchoredPosition = basePos + new Vector2(shakeX, 0f);

        if (targetTxt != null)
        {
          float scale = 1f + Mathf.Sin(t * Mathf.PI) * 0.35f;
          targetTxt.transform.localScale = Vector3.one * scale;
        }
        yield return null;
      }

      RestoreBarPositions();
      _budgetShakeRoutine = null;
    }

    // ==================== HUD BUTTON SLOT & ACTIVE HALO DECORATION (U2) ====================

    private void DecorateHudButton(Button btn, float iconScale, float iconOffsetY)
    {
      if (btn == null || btn.image == null || sprHudButtonSlot == null) return;
      if (btn.image.sprite == sprHudButtonSlot) return;

      Sprite originalSprite = btn.image.sprite;
      if (originalSprite == null) return;

      // Move the original icon sprite to a child node drawn above the wooden slot (and before Badge if present)
      var iconGo = new GameObject("Icon_Auto");
      iconGo.transform.SetParent(btn.transform, false);
      iconGo.transform.SetAsFirstSibling();

      var iconImg = iconGo.AddComponent<Image>();
      iconImg.sprite = originalSprite;
      iconImg.preserveAspect = true;
      iconImg.raycastTarget = false;
      iconImg.color = ColorActive;

      RectTransform rt = iconImg.rectTransform;
      rt.anchorMin = Vector2.zero;
      rt.anchorMax = Vector2.one;
      rt.offsetMin = Vector2.zero;
      rt.offsetMax = Vector2.zero;
      rt.anchoredPosition = new Vector2(0f, iconOffsetY);
      rt.localScale = Vector3.one * iconScale;

      btn.image.sprite = sprHudButtonSlot;
      btn.image.type = Image.Type.Simple;
      btn.image.preserveAspect = false;
      btn.image.color = ColorSlotEnabled;
      btn.transition = Selectable.Transition.None;

      EnsureDropShadow(btn.gameObject, -5f);

      _slotFrames[btn] = btn.image;
      _slotIcons[btn] = iconImg;
    }

    private void SetSlotButtonInteractable(Button btn, bool interactable)
    {
      if (btn == null) return;
      btn.interactable = interactable;

      if (_slotFrames.TryGetValue(btn, out Image frame) && frame != null)
      {
        frame.color = interactable ? ColorSlotEnabled : ColorSlotDisabled;
      }
      if (_slotIcons.TryGetValue(btn, out Image icon) && icon != null)
      {
        icon.color = interactable ? ColorActive : ColorIconDisabled;
      }
    }

    private void CreateModeHalo(Button btn, Color accentTint)
    {
      if (btn == null || btn.transform.parent == null) return;
      if (_modeHaloSprite == null) _modeHaloSprite = CreateSoftRoundedSprite(64);

      RectTransform btnRt = btn.GetComponent<RectTransform>();
      if (btnRt == null) return;

      var haloGo = new GameObject(btn.name + "_ActiveHalo");
      haloGo.transform.SetParent(btn.transform.parent, false);
      haloGo.transform.SetSiblingIndex(btn.transform.GetSiblingIndex());

      var haloImg = haloGo.AddComponent<Image>();
      haloImg.sprite = _modeHaloSprite;
      haloImg.color = accentTint;
      haloImg.raycastTarget = false;

      RectTransform haloRt = haloImg.rectTransform;
      haloRt.anchorMin = btnRt.anchorMin;
      haloRt.anchorMax = btnRt.anchorMax;
      haloRt.pivot = btnRt.pivot;
      haloRt.anchoredPosition = btnRt.anchoredPosition;
      haloRt.sizeDelta = btnRt.sizeDelta + new Vector2(18f, 18f);

      haloGo.SetActive(false);
      _modeHalos[btn] = haloGo;
    }

    private void SetModeButtonHighlight(Button btn, bool active)
    {
      if (btn == null) return;
      if (btn.image != null) btn.image.color = active ? ColorActive : ColorInactiveMode;

      if (_modeHalos.TryGetValue(btn, out GameObject halo) && halo != null)
      {
        halo.SetActive(active);
      }

      float targetScale = active ? 1.08f : 0.94f;
      if (btn.TryGetComponent(out UIButtonPunch punch))
        punch.SetBaseScale(targetScale);
      else
        btn.transform.localScale = Vector3.one * targetScale;
    }

    private static void EnsureDropShadow(GameObject go, float offsetY)
    {
      if (go == null || go.GetComponent<Shadow>() != null) return;
      var shadow = go.AddComponent<Shadow>();
      shadow.effectColor = new Color(0.12f, 0.08f, 0.05f, 0.34f);
      shadow.effectDistance = new Vector2(0f, offsetY);
      shadow.useGraphicAlpha = true;
    }

    private static Sprite CreateSoftRoundedSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      Color fillCol = new Color(1.00f, 1.00f, 1.00f, 0.30f);
      Color ringCol = new Color(1.00f, 1.00f, 1.00f, 0.94f);
      var pixels = new Color32[size * size];

      const float halfBox = 0.88f;
      const float cornerR = 0.28f;

      for (int y = 0; y < size; y++)
      {
        float ny = (y / (float)(size - 1)) * 2f - 1f;
        for (int x = 0; x < size; x++)
        {
          float nx = (x / (float)(size - 1)) * 2f - 1f;
          float ax = Mathf.Abs(nx);
          float ay = Mathf.Abs(ny);
          float qx = Mathf.Max(ax - (halfBox - cornerR), 0f);
          float qy = Mathf.Max(ay - (halfBox - cornerR), 0f);
          float outside = Mathf.Sqrt(qx * qx + qy * qy);
          float inside = Mathf.Min(Mathf.Max(ax - (halfBox - cornerR), ay - (halfBox - cornerR)), 0f);
          float sd = outside + inside - cornerR;

          float outerAlpha = Mathf.Clamp01(-sd / 0.06f);
          if (outerAlpha <= 0.001f)
          {
            pixels[y * size + x] = new Color32(0, 0, 0, 0);
            continue;
          }

          float ring = Mathf.Clamp01(1f - Mathf.Abs(sd + 0.06f) / 0.06f);
          Color c = Color.Lerp(fillCol, ringCol, ring);
          c.a *= outerAlpha;
          pixels[y * size + x] = c;
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static void EnsurePunch(Button btn)
    {
      if (btn != null && btn.GetComponent<UIButtonPunch>() == null)
      {
        btn.gameObject.AddComponent<UIButtonPunch>();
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
      if (CheckLocked(TutorialAction.SystemNav, "btn_reset_camera")) return;
      AudioManager.PlayButtonClick();
      HapticFeedback.LightTap();
      cameraController?.ResetToOverview();
    }

    private void OnPanCameraClicked()
    {
      if (CheckLocked(TutorialAction.SystemNav, "btn_pan_camera")) return;
      if (cameraController == null) return;
      AudioManager.PlayButtonClick();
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

    private void DecorateResetCameraButton()
    {
      if (btnResetCamera == null || btnResetCamera.image == null) return;
      if (btnResetCamera.image.sprite == null)
      {
        if (_resetCameraIconSprite == null) _resetCameraIconSprite = CreateResetCameraIconSprite(64);
        btnResetCamera.image.sprite = _resetCameraIconSprite;
      }
      DecorateHudButton(btnResetCamera, iconScale: 0.62f, iconOffsetY: 4f);
    }

    private void DecoratePanCameraButton()
    {
      if (btnPanCamera == null || btnPanCamera.image == null) return;
      if (btnPanCamera.image.sprite == null)
      {
        if (_panCameraIconSprite == null) _panCameraIconSprite = CreatePanCameraIconSprite(64);
        btnPanCamera.image.sprite = _panCameraIconSprite;
      }
      DecorateHudButton(btnPanCamera, iconScale: 0.64f, iconOffsetY: 4f);
    }

    private static Sprite CreatePanCameraIconSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      Color ink = ColorTextNormal; // #2D2118
      var pixels = new Color32[size * size];

      for (int y = 0; y < size; y++)
      {
        float ny = (y / (float)(size - 1)) * 2f - 1f;
        float ay = Mathf.Abs(ny);
        for (int x = 0; x < size; x++)
        {
          float nx = (x / (float)(size - 1)) * 2f - 1f;
          float ax = Mathf.Abs(nx);

          // 4-way pan arrows (+ cross shafts and 4 outward arrowheads)
          float crossH = (ay < 0.11f && ax < 0.70f) ? 1f : 0f;
          float crossV = (ax < 0.11f && ay < 0.70f) ? 1f : 0f;
          float arrowLR = (ax > 0.48f && ax < 0.82f && ay < (0.82f - ax) * 0.95f) ? 1f : 0f;
          float arrowUD = (ay > 0.48f && ay < 0.82f && ax < (0.82f - ay) * 0.95f) ? 1f : 0f;

          float alpha = Mathf.Clamp01(Mathf.Max(Mathf.Max(crossH, crossV), Mathf.Max(arrowLR, arrowUD)));
          Color c = ink;
          c.a = alpha;
          pixels[y * size + x] = c;
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static Sprite CreateResetCameraIconSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      Color ink = ColorTextNormal; // #2D2118
      var pixels = new Color32[size * size];

      for (int y = 0; y < size; y++)
      {
        float ny = (y / (float)(size - 1)) * 2f - 1f;
        float ay = Mathf.Abs(ny);
        for (int x = 0; x < size; x++)
        {
          float nx = (x / (float)(size - 1)) * 2f - 1f;
          float ax = Mathf.Abs(nx);

          // 4 overview corner brackets + center focus dot
          float cornerBand = (ax > 0.34f && ay > 0.34f && ax < 0.78f && ay < 0.78f &&
            (Mathf.Abs(ax - 0.68f) < 0.09f || Mathf.Abs(ay - 0.68f) < 0.09f)) ? 1f : 0f;
          float centerDot = Mathf.Clamp01((0.20f - Mathf.Sqrt(nx * nx + ny * ny)) / 0.06f);
          float alpha = Mathf.Clamp01(Mathf.Max(cornerBand, centerDot));
          Color c = ink;
          c.a = alpha;
          pixels[y * size + x] = c;
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
  }
}