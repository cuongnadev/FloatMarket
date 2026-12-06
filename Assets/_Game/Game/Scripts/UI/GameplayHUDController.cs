using System;
using System.Collections;
using System.Collections.Generic;
using GheGame.Core;
using GheGame.Game.Audio;
using GheGame.Game.Board;
using GheGame.Game.Gameplay;
using GheGame.Game.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Điều khiển toàn bộ 4 góc UI HUD theo phong cách Railbound (Event-Driven, không dùng Update),
  /// hỗ trợ bọc khung nút gỗ nổi bật (U2), vòng sáng chế độ vẽ, Undo/Redo, Booster Gợi ý,
  /// nút Sổ tay Luật chơi (U2/U3), Đồng hồ Con Nước, Bảng Chiến Thắng Chương 1 &amp; Đa ngôn ngữ.
  /// </summary>
  public class GameplayHUDController : MonoBehaviour
  {
    [Header("Hệ thống Gameplay")]
    [SerializeField] private BoardBuilder3D board;
    [SerializeField] private PathDrawerInput pathDrawer;
    [SerializeField] private GameplayRunner runner;
    [SerializeField] private HintGhostController hintController;

    [Header("Nền khung nút HUD vẽ tay (U2 - kéo btn_hud_slot vào đây)")]
    [SerializeField] private Sprite sprHudButtonSlot;

    [Header("Góc Trên-Trái")]
    [SerializeField] private Button btnHome;
    [SerializeField] private Button btnReset;
    [SerializeField] private Button btnUndo;
    [SerializeField] private Button btnRedo;

    [Header("Góc Trên-Phải")]
    [SerializeField] private TMP_Text txtLevelId;
    [SerializeField] private Button btnHint;
    [SerializeField] private TMP_Text txtHintBadge;
    [SerializeField] private Button btnGuide;

    [Header("Đồng Hồ Con Nước (Tự hiện ở màn có Cầu/Bãi nông)")]
    [SerializeField] private GameObject panelTideGauge;
    [SerializeField] private TMP_Text txtTide;

    [Header("Góc Dưới-Trái (Budget & Đặt/Xóa)")]
    [SerializeField] private GameObject panelBudgetBar;
    [SerializeField] private TMP_Text txtBudgetCount;
    [SerializeField] private Button btnModePlace;
    [SerializeField] private Button btnModeErase;

    [Header("Thanh Mỏ Neo (Tự hiện ở màn có Anchor > 0)")]
    [SerializeField] private GameObject panelAnchorBar;
    [SerializeField] private TMP_Text txtAnchorCount;
    [SerializeField] private Button btnModeAnchor;

    [Header("Góc Dưới-Phải (Chạy/Dừng & Tua 2x)")]
    [SerializeField] private Button btnPlayStop;
    [SerializeField] private Image imgPlayStop;
    [SerializeField] private Sprite sprGoCompass;
    [SerializeField] private Sprite sprStopCompass;
    [SerializeField] private Button btnFastForward;
    [SerializeField] private Image imgFastForward;

    [Header("Thanh Thông Báo (Giữa-Trên)")]
    [SerializeField] private GameObject panelStatusToast;
    [SerializeField] private TMP_Text txtStatus;
    [SerializeField] private float defaultToastDuration = 2.5f;
    [SerializeField] private float maxToastTextWidth = 700f;

    [Header("Đài Radio Nổi (Prefab gắn trong SafeArea)")]
    [SerializeField] private RadioWheelUI radioWheel;

    [Header("Cấu hình Scene")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Bảng Chiến Thắng (Victory)")]
    [SerializeField] private GameObject panelVictory;
    [SerializeField] private RectTransform boxVictory;
    [SerializeField] private Image[] victoryStars;
    [SerializeField] private TMP_Text txtVictoryRibbon;
    [SerializeField] private TMP_Text txtVictoryBody;
    [SerializeField] private Button btnVictoryReplay;
    [SerializeField] private TMP_Text txtVictoryReplayLabel;
    [SerializeField] private Button btnVictoryMenu;
    [SerializeField] private TMP_Text txtVictoryMenuLabel;

    public event Action OnGuideRequested;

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
    private bool? _lastTideHigh;

    private void Awake()
    {
      if (btnHome != null) btnHome.onClick.AddListener(OnHomeClicked);
      if (btnReset != null) btnReset.onClick.AddListener(() => runner?.ResetBoard());
      if (btnUndo != null) btnUndo.onClick.AddListener(() => runner?.UndoLastStroke());
      if (btnRedo != null) btnRedo.onClick.AddListener(() => runner?.RedoLastStroke());
      if (btnHint != null) btnHint.onClick.AddListener(OnHintClicked);
      if (btnGuide != null) btnGuide.onClick.AddListener(OnGuideClicked);

      if (btnModePlace != null) btnModePlace.onClick.AddListener(() => OnModeButtonClicked(EditToolMode.Place));
      if (btnModeErase != null) btnModeErase.onClick.AddListener(() => OnModeButtonClicked(EditToolMode.Erase));
      if (btnModeAnchor != null) btnModeAnchor.onClick.AddListener(() => OnModeButtonClicked(EditToolMode.Anchor));

      if (btnPlayStop != null) btnPlayStop.onClick.AddListener(() => runner?.TogglePlayStop());
      if (btnFastForward != null) btnFastForward.onClick.AddListener(() => runner?.ToggleFastForward());

      if (btnVictoryReplay != null) btnVictoryReplay.onClick.AddListener(OnVictoryReplayClicked);
      if (btnVictoryMenu != null) btnVictoryMenu.onClick.AddListener(OnHomeClicked);

      EnsurePunch(btnHome);
      EnsurePunch(btnReset);
      EnsurePunch(btnUndo);
      EnsurePunch(btnRedo);
      EnsurePunch(btnHint);
      EnsurePunch(btnGuide);
      EnsurePunch(btnModePlace);
      EnsurePunch(btnModeErase);
      EnsurePunch(btnModeAnchor);
      EnsurePunch(btnPlayStop);
      EnsurePunch(btnFastForward);
      EnsurePunch(btnVictoryReplay);
      EnsurePunch(btnVictoryMenu);

      // Bọc nền kem gỗ viền nâu đậm cho các nút công cụ để tách bật khỏi nền cát & tán dừa (U2)
      DecorateHudButton(btnHome, iconScale: 0.56f, iconOffsetY: 5f);
      DecorateHudButton(btnReset, iconScale: 0.56f, iconOffsetY: 5f);
      DecorateHudButton(btnUndo, iconScale: 0.56f, iconOffsetY: 5f);
      DecorateHudButton(btnRedo, iconScale: 0.56f, iconOffsetY: 5f);
      DecorateHudButton(btnHint, iconScale: 0.58f, iconOffsetY: 6f);
      DecorateHudButton(btnGuide, iconScale: 0.60f, iconOffsetY: 5f);
      DecorateHudButton(btnFastForward, iconScale: 0.60f, iconOffsetY: 5f);

      // Tạo vòng nền nổi bật phía sau công cụ đang chọn trong thanh Budget / Anchor
      CreateModeHalo(btnModePlace, new Color(0.16f, 0.72f, 0.45f, 1f));
      CreateModeHalo(btnModeErase, new Color(0.88f, 0.32f, 0.25f, 1f));
      CreateModeHalo(btnModeAnchor, new Color(0.95f, 0.68f, 0.16f, 1f));

      // Bóng đổ nhẹ cho các thanh HUD chính & La bàn Play
      EnsureDropShadow(panelBudgetBar, -6f);
      EnsureDropShadow(panelAnchorBar, -6f);
      EnsureDropShadow(panelTideGauge, -5f);
      if (txtLevelId != null && txtLevelId.transform.parent != null)
        EnsureDropShadow(txtLevelId.transform.parent.gameObject, -5f);
      if (btnPlayStop != null)
        EnsureDropShadow(btnPlayStop.gameObject, -7f);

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

      // Nối Toast của HUD cho Prefab RadioWheelUI đặt sẵn trong SafeArea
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
        runner.OnChapterCompleted += ShowChapterVictoryPopup;
      }
      if (hintController != null) hintController.OnHintStateChanged += RefreshHintBadge;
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
        runner.OnChapterCompleted -= ShowChapterVictoryPopup;
      }
      if (hintController != null) hintController.OnHintStateChanged -= RefreshHintBadge;
      LocalizationUtils.OnLanguageChanged -= RefreshLocalizedLabels;
    }

    private IEnumerator Start()
    {
      yield return null;
      RefreshAll();
    }

    public void RefreshAll()
    {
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
        bool startHigh = Simulation.IsHighTide(0, board.CurrentLevel.TidePeriod, board.CurrentLevel.TideHigh);
        RefreshTide(0, startHigh);
      }

      if (panelVictory != null) panelVictory.SetActive(false);
      AudioManager.SetMusicDucked(false);
      HideStatus();
    }

    private void RefreshLocalizedLabels()
    {
      RefreshHintBadge();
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

      bool showAnchor = !isRunning && pathDrawer != null && pathDrawer.MaxAnchorBudget > 0;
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
        if (!GameSession.HasNextLevel)
          ShowStatus(LocalizationUtils.Get(LocKey.HudWinChapterToast), 4f);
        else
          ShowStatus(LocalizationUtils.Get(LocKey.HudWinDelivery));
      }
      else
      {
        ShowStatus(LocalizationUtils.GetFailReason(result.Reason));
      }
    }

    private void OnHintClicked()
    {
      if (runner != null && runner.IsRunning) return;

      if (hintController != null)
      {
        hintController.TryRevealNextHint(out string msg);
        if (!string.IsNullOrEmpty(msg))
          ShowStatus(msg, 3.6f);
        RefreshHintBadge();
        return;
      }

      string currentId = board != null && board.CurrentLevel != null ? board.CurrentLevel.Id : "w1-01";
      ShowStatus(LocalizationUtils.GetLevelHint(currentId));
    }

    private void OnGuideClicked()
    {
      if (CloudTransition.IsTransitioning) return;

      if (OnGuideRequested != null)
      {
        OnGuideRequested.Invoke();
        return;
      }

      // Dự phòng trước khi gắn Popup Sổ tay Luật chơi ở Giai đoạn U3
      string currentId = board != null && board.CurrentLevel != null ? board.CurrentLevel.Id : "w1-01";
      ShowStatus(LocalizationUtils.GetLevelHint(currentId), 3.6f);
    }

    private void OnModeButtonClicked(EditToolMode mode)
    {
      if (pathDrawer == null) return;
      pathDrawer.SetMode(mode);

      if (board == null || board.CurrentLevel == null) return;
      string id = board.CurrentLevel.Id;
      if (id != "w1-01" && id != "w1-02" && id != "w1-03" && id != "w1-08") return;

      string tipKey = mode == EditToolMode.Erase
        ? LocKey.TipModeErase
        : (mode == EditToolMode.Anchor ? LocKey.TipModeAnchor : LocKey.TipModePlace);
      ShowStatus(LocalizationUtils.Get(tipKey), 2.8f);
    }

    private void OnHomeClicked()
    {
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
      StartCoroutine(PlayChapterVictoryRoutine());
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
            yield return new WaitForSecondsRealtime(0.15f);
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

      panelStatusToast.SetActive(true);

      if (txtStatus != null)
      {
        txtStatus.text = message;

        if (_toastTextLayout != null)
        {
          float safeWidth = _toastRect != null && _toastRect.parent is RectTransform safeRt && safeRt.rect.width > 100f
            ? safeRt.rect.width
            : 1920f;
          // Chừa vùng an toàn cho Btn_Guide/Hint/LevelId (-520px bên phải) và padding khung tre
          float responsiveMax = Mathf.Clamp(safeWidth - 1120f, 340f, maxToastTextWidth);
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
        _toastRoutine = null;
        yield break;
      }

      yield return new WaitForSecondsRealtime(holdDuration);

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
      _toastRoutine = null;
    }

    private void HideStatus()
    {
      if (_toastRoutine != null)
      {
        StopCoroutine(_toastRoutine);
        _toastRoutine = null;
      }
      if (_toastRect != null) _toastRect.anchoredPosition = _toastBasePos;
      if (_toastGroup != null) _toastGroup.alpha = 1f;
      if (panelStatusToast != null) panelStatusToast.SetActive(false);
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

    // ==================== TRANG TRÍ Ô NÚT & VÒNG NỀN NỔI BẬT (U2) ====================

    private void DecorateHudButton(Button btn, float iconScale, float iconOffsetY)
    {
      if (btn == null || btn.image == null || sprHudButtonSlot == null) return;
      if (btn.image.sprite == sprHudButtonSlot) return;

      Sprite originalSprite = btn.image.sprite;
      if (originalSprite == null) return;

      // Chuyển sprite icon gốc sang node con nằm trên nền gỗ (đặt trước Badge nếu có)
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
  }
}