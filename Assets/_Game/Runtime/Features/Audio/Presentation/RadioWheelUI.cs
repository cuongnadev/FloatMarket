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
  /// <summary>
  /// Floating AssistiveTouch Radio Button &amp; 8-Slot GTA-style Wheel built 100% from Unity Prefabs:
  /// - Zero runtime procedural UI/Texture generation.
  /// - Fixed 8-slot pool using RadioSlot_Item Prefab (or reusing 8 pre-placed scene slots).
  /// - Only Slot 7 (+) opens the audio picker; empty custom slots 1..3 stay dimmed and non-interactive.
  /// - Opening the wheel never pauses the game or blocks input outside the wheel bounds.
  /// </summary>
  public sealed class RadioWheelUI : MonoBehaviour, IRadioWheelView
  {
    private const string ModalId = "radio_wheel";
    private IAudioService _audio;
    private ILocalizationService _loc;
    private IInputLockService _inputLock;
    private IModalStateRegistry _modalStates;
    private bool _locSubscribed;

    bool IRadioWheelView.IsWheelOpen => _wheelOpen;
    bool IRadioWheelView.IsModalOpen => _modalOpen;

    private void SetModalOpen(bool isOpen)
    {
      _modalOpen = isOpen;
      _modalStates?.SetModalOpen(ModalId, isOpen);
    }

    public void InitializeServices(
      IAudioService audio,
      ILocalizationService localization,
      IInputLockService inputLock,
      IModalStateRegistry modalStates)
    {
      if (_locSubscribed && _loc != null)
      {
        _loc.OnLanguageChanged -= RefreshLocalizedTexts;
        _locSubscribed = false;
      }

      _audio = audio;
      _loc = localization;
      _inputLock = inputLock;
      _modalStates = modalStates;

      if (isActiveAndEnabled && _loc != null)
      {
        _loc.OnLanguageChanged += RefreshLocalizedTexts;
        _locSubscribed = true;
      }
      _modalStates?.SetModalOpen(ModalId, _modalOpen);
    }
    private sealed class RadialWheelRaycastFilter : MonoBehaviour, ICanvasRaycastFilter
    {
      private RectTransform _rt;

      public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
      {
        if (_rt == null) _rt = transform as RectTransform;
        if (_rt == null) return true;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, screenPoint, eventCamera, out Vector2 local))
        {
          return false;
        }

        Rect r = _rt.rect;
        float rx = r.width * 0.5f;
        float ry = r.height * 0.5f;
        if (rx <= 0.001f || ry <= 0.001f) return true;

        Vector2 c = r.center;
        float nx = (local.x - c.x) / rx;
        float ny = (local.y - c.y) / ry;
        return (nx * nx + ny * ny) <= 1.0f;
      }
    }

    public static bool IsWheelOpen => _instance != null && _instance._wheelOpen;
    public static bool IsModalOpen => _instance != null && _instance._modalOpen;
    public RectTransform FloatingButtonRect => floatingBtnRect;

    private static RadioWheelUI _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      _instance = null;
    }

    [Header("1. Floating AssistiveTouch Button (btn_hud_slot + icon_sound)")]
    [SerializeField] private Button floatingButton;
    [SerializeField] private RectTransform floatingBtnRect;
    [SerializeField] private RectTransform floatingIconRect;
    [SerializeField] private Image floatingPlayDotImg;
    [SerializeField] private Image floatingWaveImg;
    [SerializeField] private RectTransform floatingWaveRect;
    [SerializeField] private bool spinIconWhenPlaying = true;
    [SerializeField] private float iconSpinSpeed = 38f;

    [Header("2. Radio Wheel & Fixed 8-Slot Pool")]
    [SerializeField] private RectTransform wheelRect;
    [SerializeField] private Image wheelBgImage;
    [SerializeField] private CanvasGroup wheelGroup;
    [SerializeField] private RectTransform slotsContainer;
    [SerializeField] private RadioSlotItemView slotPrefab;
    [SerializeField] private bool autoArrangeSlots = true;
    [SerializeField] private float wheelDiameter = 640f;
    [SerializeField] private float orbitRadius = 236f;
    [SerializeField] private float longPressDuration = 0.45f;

    [Header("3. Wheel Center Hub")]
    [SerializeField] private TMP_Text txtWheelHeader;
    [SerializeField] private TMP_Text txtCenterTitle;
    [SerializeField] private Button btnPlayPause;
    [SerializeField] private Image btnPlayPauseImg;
    [SerializeField] private Image imgPlayPauseIcon;
    [SerializeField] private TMP_Text txtPlayPauseLabel;
    [SerializeField] private Sprite sprPlayIcon;
    [SerializeField] private Sprite sprPauseIcon;
    [SerializeField] private Slider sliderBgm;
    [SerializeField] private TMP_Text txtBgmPct;
    [SerializeField] private TMP_Text txtHoldHint;

    [Header("4. Slot Icons")]
    [SerializeField] private Sprite sprSlotNoteIcon;
    [SerializeField] private Sprite sprSlotPlusIcon;

    [Header("5. Context Action Modal (Long Press / Right Click Slot)")]
    [SerializeField] private GameObject modalBackdrop;
    [SerializeField] private Button modalBackdropButton;
    [SerializeField] private GameObject contextBox;
    [SerializeField] private TMP_Text txtContextTitle;
    [SerializeField] private Button btnActionToggleHide;
    [SerializeField] private TMP_Text txtActionToggleHide;
    [SerializeField] private Button btnActionRename;
    [SerializeField] private TMP_Text txtActionRename;
    [SerializeField] private Button btnActionReplace;
    [SerializeField] private TMP_Text txtActionReplace;
    [SerializeField] private Button btnActionDelete;
    [SerializeField] private TMP_Text txtActionDelete;
    [SerializeField] private Button btnActionCancel;
    [SerializeField] private TMP_Text txtActionCancel;

    [Header("6. Rename Track Modal")]
    [SerializeField] private GameObject renameBox;
    [SerializeField] private TMP_Text txtRenameHeader;
    [SerializeField] private TMP_InputField inputRename;
    [SerializeField] private TMP_Text txtRenamePlaceholder;
    [SerializeField] private Button btnRenameSave;
    [SerializeField] private TMP_Text txtRenameSave;
    [SerializeField] private Button btnRenameCancel;
    [SerializeField] private TMP_Text txtRenameCancel;

    [Header("7. Delete Track Confirmation Modal")]
    [SerializeField] private GameObject confirmBox;
    [SerializeField] private TMP_Text txtConfirmTitle;
    [SerializeField] private TMP_Text txtConfirmBody;
    [SerializeField] private Button btnConfirmOk;
    [SerializeField] private TMP_Text txtConfirmOk;
    [SerializeField] private Button btnConfirmCancel;
    [SerializeField] private TMP_Text txtConfirmCancel;

    [Header("8. Replace Full Custom Slot Modal")]
    [SerializeField] private GameObject replaceBox;
    [SerializeField] private TMP_Text txtReplaceTitle;
    [SerializeField] private TMP_Text txtReplaceDesc;
    [SerializeField] private Button[] replaceSlotButtons = new Button[RadioService.MaxCustomSlots];
    [SerializeField] private TMP_Text[] replaceSlotLabels = new TMP_Text[RadioService.MaxCustomSlots];
    [SerializeField] private Button btnReplaceCancel;
    [SerializeField] private TMP_Text txtReplaceCancel;

    [Header("9. Fallback Toast (used in MainMenu when HUD Toast is absent)")]
    [SerializeField] private GameObject fallbackToastGo;
    [SerializeField] private TMP_Text fallbackToastText;

    private readonly RadioSlotItemView[] _slotPool = new RadioSlotItemView[RadioService.WheelSlotCount];
    private readonly int[] _replaceSlotIndices = new int[RadioService.MaxCustomSlots];

    private Action<string, float> _toastCallback;
    private Canvas _parentCanvas;
    private Vector2 _defaultWheelPos = new Vector2(-540f, -680f);
    private float _wheelFitScale = 1f;

    private bool _wheelOpen;
    private Coroutine _wheelAnimRoutine;
    private int _hoveredSlot = -1;
    private int _lastScreenW;
    private int _lastScreenH;
    private float _wavePhase;

    private bool _modalOpen;
    private GameObject _activeModalBox;
    private int _activeContextSlot = -1;
    private Action<string> _onRenameConfirmed;
    private Action _onRenameCancelled;
    private Action _onDeleteConfirmed;
    private Action<int> _onReplaceSlotPicked;
    private bool _pickingFile;
    private Coroutine _fallbackToastRoutine;

    private static readonly Color ColorDarkWood = new Color(0.176f, 0.129f, 0.094f, 1f);
    private static readonly Color ColorTealAccent = new Color(0.102f, 0.520f, 0.560f, 1f);
    private static readonly Color ColorAmberAccent = new Color(0.940f, 0.680f, 0.160f, 1f);
    private static readonly Color ColorGreenAccent = new Color(0.180f, 0.680f, 0.410f, 1f);
    private static readonly Color ColorCustomAccent = new Color(0.290f, 0.460f, 0.800f, 1f);
    private static readonly Color ColorEmptySlot = new Color(0.840f, 0.780f, 0.670f, 0.48f);
    private static readonly Color ColorActiveGold = new Color(1.000f, 0.840f, 0.220f, 1f);

    public void SetToastCallback(Action<string, float> toastCallback)
    {
      _toastCallback = toastCallback;
    }

    private void Awake()
    {
      _instance = this;
      _parentCanvas = GetComponentInParent<Canvas>();

      if (floatingButton != null)
      {
        if (!floatingButton.TryGetComponent<Canvas>(out Canvas floatingCanvas))
        {
          floatingCanvas = floatingButton.gameObject.AddComponent<Canvas>();
          floatingCanvas.overrideSorting = false;
        }
        if (!floatingButton.TryGetComponent<GraphicRaycaster>(out _))
        {
          floatingButton.gameObject.AddComponent<GraphicRaycaster>();
        }
      }

      if (wheelRect != null)
      {
        _defaultWheelPos = wheelRect.anchoredPosition;
        wheelRect.gameObject.SetActive(false);
      }

      if (wheelGroup != null)
      {
        wheelGroup.alpha = 0f;
        wheelGroup.interactable = false;
        wheelGroup.blocksRaycasts = false;
      }

      // Enforce circular raycast bounds analytically without keeping Read/Write pixel memory in RAM
      if (wheelBgImage != null && !wheelBgImage.TryGetComponent<RadialWheelRaycastFilter>(out _))
      {
        wheelBgImage.gameObject.AddComponent<RadialWheelRaycastFilter>();
      }

      InitializeSlotPool();
      WireButtonEvents();

      if (modalBackdrop != null) modalBackdrop.SetActive(false);
      if (fallbackToastGo != null) fallbackToastGo.SetActive(false);
    }

    private void OnDestroy()
    {
      if (_instance == this) _instance = null;
      if (floatingButton != null) floatingButton.onClick.RemoveAllListeners();
      if (btnPlayPause != null) btnPlayPause.onClick.RemoveAllListeners();
      if (sliderBgm != null) sliderBgm.onValueChanged.RemoveAllListeners();
      if (modalBackdropButton != null) modalBackdropButton.onClick.RemoveAllListeners();
      if (btnActionToggleHide != null) btnActionToggleHide.onClick.RemoveAllListeners();
      if (btnActionRename != null) btnActionRename.onClick.RemoveAllListeners();
      if (btnActionReplace != null) btnActionReplace.onClick.RemoveAllListeners();
      if (btnActionDelete != null) btnActionDelete.onClick.RemoveAllListeners();
      if (btnActionCancel != null) btnActionCancel.onClick.RemoveAllListeners();
      if (btnRenameSave != null) btnRenameSave.onClick.RemoveAllListeners();
      if (btnRenameCancel != null) btnRenameCancel.onClick.RemoveAllListeners();
      if (btnConfirmOk != null) btnConfirmOk.onClick.RemoveAllListeners();
      if (btnConfirmCancel != null) btnConfirmCancel.onClick.RemoveAllListeners();
      if (btnReplaceCancel != null) btnReplaceCancel.onClick.RemoveAllListeners();
      if (replaceSlotButtons != null)
      {
        for (int i = 0; i < replaceSlotButtons.Length; i++)
        {
          if (replaceSlotButtons[i] != null) replaceSlotButtons[i].onClick.RemoveAllListeners();
        }
      }
    }

    private void OnEnable()
    {
      RadioService.OnPlaylistChanged += RefreshWheelUI;
      RadioService.OnActiveTrackChanged += RefreshWheelUI;
      RadioService.OnStatusMessage += HandleRadioStatusMessage;
      AudioManager.OnBgmVolumeChanged += HandleExternalVolumeChanged;
      AudioManager.OnPlaybackStateChanged += RefreshPlaybackVisuals;
      if (_loc != null && !_locSubscribed)
      {
        _loc.OnLanguageChanged += RefreshLocalizedTexts;
        _locSubscribed = true;
      }
    }

    private void OnDisable()
    {
      SetModalOpen(false);
      _modalStates?.SetModalOpen(ModalId, false);
      _wheelOpen = false;
      _fallbackToastRoutine = null;
      if (fallbackToastGo != null) fallbackToastGo.SetActive(false);
      if (modalBackdrop != null) modalBackdrop.SetActive(false);

      RadioService.OnPlaylistChanged -= RefreshWheelUI;
      RadioService.OnActiveTrackChanged -= RefreshWheelUI;
      RadioService.OnStatusMessage -= HandleRadioStatusMessage;
      AudioManager.OnBgmVolumeChanged -= HandleExternalVolumeChanged;
      AudioManager.OnPlaybackStateChanged -= RefreshPlaybackVisuals;
      if (_loc != null && _locSubscribed)
      {
        _loc.OnLanguageChanged -= RefreshLocalizedTexts;
        _locSubscribed = false;
      }
    }

    private void Start()
    {
      if (sliderBgm != null) sliderBgm.SetValueWithoutNotify(AudioManager.BgmVolume);
      if (txtBgmPct != null) txtBgmPct.text = $"{Mathf.RoundToInt(AudioManager.BgmVolume * 100f)}%";

      RefreshLocalizedTexts();
      RefreshWheelUI();
      RefreshPlaybackVisuals();
      ClampWheelIntoSafeArea();
    }

    private void InitializeSlotPool()
    {
      if (slotsContainer == null) return;

      var existing = new List<RadioSlotItemView>(RadioService.WheelSlotCount);
      for (int c = 0; c < slotsContainer.childCount; c++)
      {
        var item = slotsContainer.GetChild(c).GetComponent<RadioSlotItemView>();
        if (item == null || item == slotPrefab) continue;
        existing.Add(item);
      }

      float stepAngle = 360f / RadioService.WheelSlotCount;
      for (int i = 0; i < RadioService.WheelSlotCount; i++)
      {
        RadioSlotItemView slotView;
        if (i < existing.Count)
        {
          slotView = existing[i];
        }
        else if (slotPrefab != null)
        {
          slotView = Instantiate(slotPrefab, slotsContainer);
          slotView.name = $"Slot_{i}";
        }
        else
        {
          break;
        }

        slotView.gameObject.SetActive(true);
        slotView.Configure(i, longPressDuration, OnSlotTapped, OnSlotLongPressed, OnSlotHoverEnter, OnSlotHoverExit);

        if (autoArrangeSlots && slotView.RootRect != null)
        {
          float angleDeg = 90f - i * stepAngle;
          float rad = angleDeg * Mathf.Deg2Rad;
          slotView.RootRect.anchorMin = new Vector2(0.5f, 0.5f);
          slotView.RootRect.anchorMax = new Vector2(0.5f, 0.5f);
          slotView.RootRect.pivot = new Vector2(0.5f, 0.5f);
          slotView.RootRect.anchoredPosition = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * orbitRadius;
        }

        _slotPool[i] = slotView;
      }

      for (int extra = RadioService.WheelSlotCount; extra < existing.Count; extra++)
      {
        existing[extra].gameObject.SetActive(false);
      }
    }

    private void WireButtonEvents()
    {
      if (floatingButton != null) floatingButton.onClick.AddListener(ToggleWheel);

      if (btnPlayPause != null)
      {
        btnPlayPause.onClick.AddListener(() =>
        {
          AudioManager.PlayButtonClick();
          AudioManager.SetMusicPaused(!AudioManager.IsMusicPaused);
        });
      }

      if (sliderBgm != null) sliderBgm.onValueChanged.AddListener(OnWheelVolumeChanged);
      if (modalBackdropButton != null) modalBackdropButton.onClick.AddListener(CloseAllModals);

      if (btnActionToggleHide != null)
      {
        btnActionToggleHide.onClick.AddListener(() =>
        {
          AudioManager.PlayButtonClick();
          int idx = _activeContextSlot;
          CloseAllModals();
          if (idx >= 0) RadioService.ToggleDefaultHidden(idx);
        });
      }

      if (btnActionRename != null)
      {
        btnActionRename.onClick.AddListener(() =>
        {
          AudioManager.PlayButtonClick();
          int idx = _activeContextSlot;
          if (idx < 0 || idx >= RadioService.Slots.Count) return;
          string curTitle = RadioService.GetTrackDisplayTitle(RadioService.Slots[idx]);
          OpenRenameModal(curTitle, newName => RadioService.RenameCustomTrack(idx, newName), null);
        });
      }

      if (btnActionReplace != null)
      {
        btnActionReplace.onClick.AddListener(() =>
        {
          AudioManager.PlayButtonClick();
          int idx = _activeContextSlot;
          CloseAllModals();
          if (idx >= RadioService.DefaultTrackCount && idx < RadioService.DefaultTrackCount + RadioService.MaxCustomSlots)
          {
            BeginPickAudioForSlot(idx);
          }
        });
      }

      if (btnActionDelete != null)
      {
        btnActionDelete.onClick.AddListener(() =>
        {
          AudioManager.PlayButtonClick();
          int idx = _activeContextSlot;
          if (idx >= 0) OpenConfirmDeleteModal(idx);
        });
      }

      if (btnActionCancel != null) btnActionCancel.onClick.AddListener(() => { AudioManager.PlayButtonClick(); CloseAllModals(); });

      if (btnRenameSave != null)
      {
        btnRenameSave.onClick.AddListener(() =>
        {
          AudioManager.PlayButtonClick();
          Action<string> ok = _onRenameConfirmed;
          string val = inputRename != null ? inputRename.text : string.Empty;
          _onRenameCancelled = null;
          CloseAllModals();
          ok?.Invoke(val);
        });
      }

      if (btnRenameCancel != null) btnRenameCancel.onClick.AddListener(() => { AudioManager.PlayButtonClick(); CloseAllModals(); });

      if (btnConfirmOk != null)
      {
        btnConfirmOk.onClick.AddListener(() =>
        {
          AudioManager.PlayButtonClick();
          Action cb = _onDeleteConfirmed;
          CloseAllModals();
          cb?.Invoke();
        });
      }

      if (btnConfirmCancel != null) btnConfirmCancel.onClick.AddListener(() => { AudioManager.PlayButtonClick(); CloseAllModals(); });

      if (replaceSlotButtons != null)
      {
        for (int i = 0; i < replaceSlotButtons.Length; i++)
        {
          if (replaceSlotButtons[i] == null) continue;
          int localIdx = i;
          replaceSlotButtons[i].onClick.AddListener(() =>
          {
            AudioManager.PlayButtonClick();
            int targetSlot = _replaceSlotIndices[localIdx];
            Action<int> cb = _onReplaceSlotPicked;
            CloseAllModals();
            cb?.Invoke(targetSlot);
          });
        }
      }

      if (btnReplaceCancel != null) btnReplaceCancel.onClick.AddListener(() => { AudioManager.PlayButtonClick(); CloseAllModals(); });
    }

    private void Update()
    {
      if (AudioManager.IsMusicPlaying)
      {
        float dt = Time.unscaledDeltaTime;
        _wavePhase += dt * 2.2f;
        if (spinIconWhenPlaying && floatingIconRect != null)
        {
          floatingIconRect.Rotate(0f, 0f, -iconSpinSpeed * dt);
        }
        if (floatingWaveImg != null && floatingWaveRect != null)
        {
          float p = Mathf.Repeat(_wavePhase, 1f);
          floatingWaveRect.localScale = Vector3.one * Mathf.Lerp(0.95f, 1.44f, p);
          Color c = ColorTealAccent;
          c.a = (1f - p) * 0.55f;
          floatingWaveImg.color = c;
          if (!floatingWaveImg.enabled) floatingWaveImg.enabled = true;
        }
      }
      else
      {
        if (floatingWaveImg != null && floatingWaveImg.enabled)
          floatingWaveImg.enabled = false;
      }

      if ((_wheelOpen || _modalOpen) && (Screen.width != _lastScreenW || Screen.height != _lastScreenH))
      {
        if (_wheelOpen)
        {
          ClampWheelIntoSafeArea();
          if (_wheelAnimRoutine == null && wheelRect != null)
          {
            wheelRect.localScale = Vector3.one * _wheelFitScale;
          }
        }
        if (_modalOpen && _activeModalBox != null)
        {
          FitModalToBackdrop(_activeModalBox);
        }
        _lastScreenW = Screen.width;
        _lastScreenH = Screen.height;
      }

      if (_modalOpen)
      {
        if (Input.GetKeyDown(KeyCode.Escape)) CloseAllModals();
        return;
      }

      if (_wheelOpen)
      {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
          SetWheelOpen(false);
          return;
        }

        // Clicking outside the wheel circle and outside the Radio button collapses the wheel WITHOUT blocking world input
        if (Input.GetMouseButtonDown(0))
        {
          if (!IsPointInsideWheelOrTrigger(Input.mousePosition))
          {
            SetWheelOpen(false);
          }
        }
      }
    }

    private bool IsPointInsideWheelOrTrigger(Vector2 screenPos)
    {
      if (_parentCanvas == null) _parentCanvas = GetComponentInParent<Canvas>();
      Camera cam = (_parentCanvas != null && _parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        ? _parentCanvas.worldCamera
        : null;

      if (floatingBtnRect != null && RectTransformUtility.RectangleContainsScreenPoint(floatingBtnRect, screenPos, cam))
        return true;

      if (wheelRect != null && RectTransformUtility.RectangleContainsScreenPoint(wheelRect, screenPos, cam))
      {
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(wheelRect, screenPos, cam, out Vector2 localPt))
        {
          float radius = Mathf.Max(200f, wheelDiameter) * 0.52f;
          return localPt.magnitude <= radius;
        }
      }
      return false;
    }

    // ==================== OPEN / CLOSE WHEEL & SLOT INTERACTION ====================

    public void ToggleWheel()
    {
      if ((_inputLock != null && _inputLock.IsActionNameLocked("SystemNav")))
      {
        _inputLock?.NotifyLockedTap("radio_wheel");
        return;
      }
      if (_modalOpen) return;
      AudioManager.PlayButtonClick();
      SetWheelOpen(!_wheelOpen);
    }

    public void SetWheelOpen(bool open)
    {
      if (wheelRect == null || wheelGroup == null) return;
      if (_wheelOpen == open && wheelRect.gameObject.activeSelf == open) return;

      _wheelOpen = open;
      _hoveredSlot = -1;
      if (open)
      {
        ClampWheelIntoSafeArea();
        RefreshWheelUI();
      }

      if (_wheelAnimRoutine != null) StopCoroutine(_wheelAnimRoutine);
      _wheelAnimRoutine = StartCoroutine(AnimateWheelRoutine(open));
    }

    private IEnumerator AnimateWheelRoutine(bool opening)
    {
      if (opening)
      {
        wheelRect.gameObject.SetActive(true);
        wheelGroup.interactable = true;
        wheelGroup.blocksRaycasts = true;
      }
      else
      {
        wheelGroup.interactable = false;
        wheelGroup.blocksRaycasts = false;
      }

      Vector3 targetScale = Vector3.one * _wheelFitScale;
      float dur = opening ? 0.22f : 0.16f;
      float elapsed = 0f;
      while (elapsed < dur)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / dur);
        if (opening)
        {
          float alpha = 1f - Mathf.Pow(1f - t, 3f);
          float back = 1f + 2.1f * Mathf.Pow(t - 1f, 3f) + 1.1f * Mathf.Pow(t - 1f, 2f);
          wheelGroup.alpha = alpha;
          wheelRect.localScale = targetScale * Mathf.LerpUnclamped(0.65f, 1f, back);
        }
        else
        {
          wheelGroup.alpha = 1f - t;
          wheelRect.localScale = Vector3.Lerp(targetScale, targetScale * 0.70f, t);
        }
        yield return null;
      }

      if (opening)
      {
        wheelGroup.alpha = 1f;
        wheelRect.localScale = targetScale;
      }
      else
      {
        wheelRect.gameObject.SetActive(false);
        wheelRect.localScale = targetScale;
      }
      _wheelAnimRoutine = null;
    }

    private void OnSlotTapped(int slotIndex)
    {
      if (_modalOpen || _pickingFile) return;

      IReadOnlyList<RadioService.RadioSlotView> slots = RadioService.Slots;
      RadioSlotTapAction action = RadioWheelPresenter.ClassifySlotTap(
        slotIndex,
        slots.Count,
        slotIndex >= 0 && slotIndex < slots.Count && slots[slotIndex].IsEmpty,
        slotIndex >= 0 && slotIndex < slots.Count && slots[slotIndex].IsAddButton,
        RadioService.FreeCustomSlotIndex);
      if (action == RadioSlotTapAction.Ignore) return;

      AudioManager.PlayButtonClick();

      if (action == RadioSlotTapAction.PickFreeCustomSlot)
      {
        BeginPickAudioForSlot(RadioService.FreeCustomSlotIndex);
        return;
      }
      if (action == RadioSlotTapAction.OpenReplaceFullModal)
      {
        OpenReplaceFullModal(chosenSlot => BeginPickAudioForSlot(chosenSlot));
        return;
      }

      RadioService.SelectSlot(slotIndex);
      RefreshCenterDisplay(slotIndex);
    }

    private void OnSlotLongPressed(int slotIndex)
    {
      if (_modalOpen || _pickingFile) return;

      IReadOnlyList<RadioService.RadioSlotView> slots = RadioService.Slots;
      if (slotIndex < 0 || slotIndex >= slots.Count) return;
      RadioService.RadioSlotView slot = slots[slotIndex];

      if (slot.IsEmpty) return;
      if (slot.IsAddButton)
      {
        OnSlotTapped(slotIndex);
        return;
      }

      AudioManager.PlayButtonClick();
      OpenContextActionsModal(slotIndex);
    }

    private void OnSlotHoverEnter(int slotIndex)
    {
      _hoveredSlot = slotIndex;
      RefreshCenterDisplay(slotIndex);
    }

    private void OnSlotHoverExit()
    {
      _hoveredSlot = -1;
      RefreshCenterDisplay(-1);
    }

    private void BeginPickAudioForSlot(int targetCustomSlotIndex)
    {
      if (_pickingFile) return;
      _pickingFile = true;

      // Save playback cursor & safely pause before opening OS File Explorer / Android SAF picker
      AudioManager.BeginExternalFilePicker();

      NativeAudioFilePicker.PickAudioFile(RadioService.MaxFileSizeBytes, RadioService.CustomStorageDirectory, res =>
      {
        _pickingFile = false;

        // Resume playback from exact position right after closing or cancelling the picker
        AudioManager.EndExternalFilePicker();

        if (res == null || res.Cancelled) return;

        if (!string.IsNullOrEmpty(res.ErrorCode))
        {
          string errMsg;
          if (res.ErrorCode == "UNSUPPORTED")
            errMsg = _loc.Get(LocKey.RadioErrUnsupportedFormat);
          else if (res.ErrorCode == "TOO_LARGE")
            errMsg = _loc.Format(LocKey.RadioErrTooLarge, Mathf.RoundToInt(RadioService.MaxFileSizeBytes / (1024f * 1024f)));
          else if (res.ErrorCode == "UNAVAILABLE")
            errMsg = _loc.Get(LocKey.RadioErrPickerUnavailable);
          else
            errMsg = _loc.Get(LocKey.RadioErrInvalidAudio);

          ShowToast(errMsg, 3.2f);
          return;
        }

        string defaultName = RadioService.SanitizeDefaultTitle(res.OriginalFileName);
        OpenRenameModal(
          defaultName,
          chosenName =>
          {
            RadioService.ImportAudioFile(res.FilePath, targetCustomSlotIndex, chosenName, res.IsStagingFile, (ok, msg) =>
            {
              if (this != null && isActiveAndEnabled) ShowToast(msg, 3.0f);
            });
          },
          () =>
          {
            if (res.IsStagingFile && !string.IsNullOrEmpty(res.FilePath) && File.Exists(res.FilePath))
            {
              try { File.Delete(res.FilePath); } catch (Exception) { }
            }
          });
      });
    }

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

    // ==================== VISUAL REFRESH ====================

    private void RefreshLocalizedTexts()
    {
      _loc.Apply(txtWheelHeader, LocKey.RadioTitle);
      RefreshWheelUI();
      RefreshPlaybackVisuals();
    }

    private void RefreshWheelUI()
    {
      IReadOnlyList<RadioService.RadioSlotView> slots = RadioService.Slots;
      string activeId = RadioService.ActiveTrackId;

      for (int i = 0; i < _slotPool.Length && i < slots.Count; i++)
      {
        RadioSlotItemView ui = _slotPool[i];
        RadioService.RadioSlotView slot = slots[i];
        if (ui == null || slot == null) continue;

        bool isActive = !slot.IsEmpty && !slot.IsAddButton && slot.TrackId == activeId;

        if (slot.IsAddButton)
        {
          ui.SetInteractable(true);
          ui.ApplyVisual(
            ColorGreenAccent,
            ColorDarkWood,
            sprSlotPlusIcon,
            Color.white,
            showIcon: true,
            badge: string.Empty,
            badgeColor: Color.white,
            isActive: false,
            baseScale: 1f);
        }
        else if (slot.IsEmpty)
        {
          // Empty custom slot -> dimmed, no + icon and non-interactable
          ui.SetInteractable(false);
          ui.ApplyVisual(
            ColorEmptySlot,
            new Color(0.45f, 0.38f, 0.30f, 0.45f),
            iconSprite: null,
            iconColor: Color.clear,
            showIcon: false,
            badge: "—",
            badgeColor: new Color(0.30f, 0.24f, 0.18f, 0.65f),
            isActive: false,
            baseScale: 0.90f);
        }
        else
        {
          ui.SetInteractable(true);
          Color slotBg = slot.IsDefault ? ColorTealAccent : ColorCustomAccent;
          if (slot.IsHidden) slotBg = new Color(slotBg.r, slotBg.g, slotBg.b, 0.42f);
          else if (isActive) slotBg = ColorAmberAccent;

          Color ringCol = isActive ? ColorActiveGold : ColorDarkWood;
          Color iconCol = isActive ? ColorDarkWood : (slot.IsHidden ? new Color(1f, 1f, 1f, 0.55f) : Color.white);
          string badge = RadioWheelPresenter.GetSlotBadge(i, slot.IsDefault, slot.IsEmpty, RadioService.DefaultTrackCount);
          Color badgeCol = isActive ? ColorDarkWood : Color.white;

          ui.ApplyVisual(
            slotBg,
            ringCol,
            sprSlotNoteIcon,
            iconCol,
            showIcon: true,
            badge: badge,
            badgeColor: badgeCol,
            isActive: isActive,
            baseScale: isActive ? 1.10f : 1.0f);
        }
      }

      RefreshCenterDisplay(_hoveredSlot);
    }

    private void RefreshCenterDisplay(int previewIndex)
    {
      IReadOnlyList<RadioService.RadioSlotView> slots = RadioService.Slots;
      RadioService.RadioSlotView target = (previewIndex >= 0 && previewIndex < slots.Count && !slots[previewIndex].IsEmpty)
        ? slots[previewIndex]
        : RadioService.ActiveSlot;

      if (txtCenterTitle != null)
      {
        txtCenterTitle.text = RadioService.GetTrackDisplayTitle(target);
      }

      if (txtHoldHint != null)
      {
        string hintKey = RadioWheelPresenter.GetCenterHintLocKey(
          target != null && target.IsAddButton,
          target != null && target.IsHidden,
          target != null && target.Clip != null);
        txtHoldHint.text = _loc.Get(hintKey);
      }
    }

    private void RefreshPlaybackVisuals()
    {
      bool playing = AudioManager.IsMusicPlaying;
      if (floatingPlayDotImg != null)
      {
        floatingPlayDotImg.color = playing ? ColorGreenAccent : new Color(0.75f, 0.28f, 0.24f, 1f);
      }
      if (btnPlayPauseImg != null)
      {
        btnPlayPauseImg.color = playing ? ColorTealAccent : ColorAmberAccent;
      }
      if (imgPlayPauseIcon != null)
      {
        Sprite chosen = playing ? sprPauseIcon : sprPlayIcon;
        if (chosen != null) imgPlayPauseIcon.sprite = chosen;
        imgPlayPauseIcon.color = playing ? Color.white : ColorDarkWood;
      }
      if (txtPlayPauseLabel != null)
      {
        _loc.Apply(txtPlayPauseLabel, playing ? LocKey.RadioPlaying : LocKey.RadioPaused);
        txtPlayPauseLabel.color = playing ? Color.white : ColorDarkWood;
      }

      RefreshCenterDisplay(_hoveredSlot);
    }

    private void HandleExternalVolumeChanged(float val)
    {
      if (sliderBgm != null) sliderBgm.SetValueWithoutNotify(val);
      if (txtBgmPct != null) txtBgmPct.text = $"{Mathf.RoundToInt(val * 100f)}%";
    }

    private void OnWheelVolumeChanged(float val)
    {
      AudioManager.SetBgmVolume(val);
      if (txtBgmPct != null) txtBgmPct.text = $"{Mathf.RoundToInt(val * 100f)}%";
    }

    private void HandleRadioStatusMessage(string message, bool isError)
    {
      if (!string.IsNullOrEmpty(message))
      {
        ShowToast(message, isError ? 3.4f : 2.6f);
      }
    }

    private void ShowToast(string message, float duration)
    {
      if (string.IsNullOrEmpty(message)) return;
      if (_toastCallback != null)
      {
        _toastCallback.Invoke(message, duration);
        return;
      }

      if (fallbackToastGo == null || fallbackToastText == null) return;
      fallbackToastGo.transform.SetAsLastSibling();
      fallbackToastGo.SetActive(true);
      fallbackToastText.text = message;

      if (_fallbackToastRoutine != null) StopCoroutine(_fallbackToastRoutine);
      _fallbackToastRoutine = StartCoroutine(FallbackToastRoutine(Mathf.Max(0.8f, duration)));
    }

    private IEnumerator FallbackToastRoutine(float duration)
    {
      float elapsed = 0f;
      while (elapsed < duration)
      {
        elapsed += Time.unscaledDeltaTime;
        yield return null;
      }
      if (fallbackToastGo != null) fallbackToastGo.SetActive(false);
      _fallbackToastRoutine = null;
    }

    private void ClampWheelIntoSafeArea()
    {
      _lastScreenW = Screen.width;
      _lastScreenH = Screen.height;
      if (wheelRect == null || !(transform is RectTransform safeRt)) return;

      float w = safeRt.rect.width;
      float h = safeRt.rect.height;
      if (w <= 1f || h <= 1f) return;

      float diameter = Mathf.Max(200f, wheelDiameter);
      bool isPortrait = w <= h;
      float maxFit = isPortrait
        ? Mathf.Min(1f, (h - 380f) / diameter, (w - 80f) / diameter)
        : Mathf.Min(1f, (h - 260f) / diameter, (w - 160f) / diameter);
      _wheelFitScale = Mathf.Clamp(maxFit, 0.65f, 1f);

      float half = diameter * 0.5f * _wheelFitScale;
      float x = isPortrait
        ? -(w * 0.5f)
        : Mathf.Clamp(_defaultWheelPos.x, -(w - half - 16f), -(half + 16f));
      float y = isPortrait
        ? Mathf.Clamp(_defaultWheelPos.y, -(h - half - 260f), -(half + 150f))
        : Mathf.Clamp(_defaultWheelPos.y, -(h - half - 16f), -(half + 16f));
      wheelRect.anchoredPosition = new Vector2(x, y);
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
