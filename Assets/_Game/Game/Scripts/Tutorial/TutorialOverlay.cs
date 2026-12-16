using System;
using System.Collections.Generic;
using GheGame.Core;
using GheGame.Game.Board;
using GheGame.Game.Gameplay;
using GheGame.Game.Localization;
using GheGame.Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GheGame.Game.Tutorial
{
  /// <summary>
  /// Non-blocking NextStep.js-inspired tutorial overlay powered by shared TutorialTargetResolver &amp; ProceduralUiSprites:
  /// - Docks the sleek progress card strictly inside Top/Bottom Safe Strips away from HUD, Play, Anchor/Tide bars, and the active river.
  /// - Supports arbitrary whitelisted HUD buttons via InputGate.AllowedTokens without hardcoding UI button names.
  /// - Preserves sibling isolation under Panel_TutorialOverlay so buttons never inherit DimBackdrop's ICanvasRaycastFilter.
  /// </summary>
  public sealed class TutorialOverlay : MonoBehaviour
  {
    private sealed class SpotlightBackdropRaycaster : MonoBehaviour, ICanvasRaycastFilter, IPointerDownHandler
    {
      public TutorialOverlay Owner;

      public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
      {
        return Owner != null && Owner.ShouldDimInterceptRaycast(screenPoint, eventCamera);
      }

      public void OnPointerDown(PointerEventData eventData)
      {
        Owner?.HandleLockedDimPointerDown(eventData);
      }
    }

    private static readonly int PropHoleRect = Shader.PropertyToID("_HoleRect");
    private static readonly int PropHoleRadius = Shader.PropertyToID("_HoleRadius");
    private static readonly int PropAspect = Shader.PropertyToID("_Aspect");
    private static readonly int PropPulse = Shader.PropertyToID("_Pulse");
    private static readonly int PropHasHole = Shader.PropertyToID("_HasHole");
    private static readonly int PropRingWidth = Shader.PropertyToID("_RingWidth");
    private static readonly int PropRingColor = Shader.PropertyToID("_RingColor");
    private static readonly int PropColor = Shader.PropertyToID("_Color");

    private const float DimAlphaIdle = 0.58f;
    private const float DimAlphaDragging = 0.24f;
    private const float DimAlphaGentle = 0.64f;

    private static readonly Color DimRgb = new Color(0.04f, 0.03f, 0.02f, 1f);
    private static readonly Color RingGoldDefault = new Color(1.00f, 0.88f, 0.36f, 0.96f);
    private static readonly Color RingLockedFlash = new Color(1.00f, 0.42f, 0.30f, 1.00f);

    private static readonly Color ColorDarkWood = new Color(0.176f, 0.129f, 0.094f, 1f);
    private static readonly Color ColorMutedWood = new Color(0.36f, 0.28f, 0.21f, 1f);
    private static readonly Color ColorCreamCard = new Color(0.992f, 0.961f, 0.878f, 0.985f);
    private static readonly Color ColorGoldBorder = new Color(0.86f, 0.64f, 0.20f, 1f);
    private static readonly Color ColorBadgeBg = new Color(0.87f, 0.95f, 0.92f, 1f);
    private static readonly Color ColorBadgeInk = new Color(0.09f, 0.44f, 0.41f, 1f);
    private static readonly Color ColorTrackBg = new Color(0.89f, 0.84f, 0.74f, 1f);
    private static readonly Color ColorProgressFill = new Color(0.16f, 0.66f, 0.36f, 1f);
    private static readonly Color ColorGreenBtn = new Color(0.16f, 0.66f, 0.36f, 1f);
    private static readonly Color ColorSkipPillBg = new Color(0.91f, 0.85f, 0.73f, 1f);
    private static readonly Color ColorDangerBtn = new Color(0.82f, 0.25f, 0.20f, 1f);

    public event Action OnNextClicked;
    public event Action OnSkipConfirmed;

    private Canvas _hudCanvas;
    private BoardBuilder3D _board;
    private PathDrawerInput _pathDrawer;
    private GameplayHUDController _hud;
    private TutorialTargetResolver _resolver;
    private Shader _spotlightShader;
    private InputGate _inputGate;
    private TMP_FontAsset _gameFont;

    private GameObject _rootGo;
    private RectTransform _rootRt;
    private Image _dimImg;
    private Material _spotlightMat;

    private RectTransform _cardRt;
    private TMP_Text _txtStepBadge;
    private GameObject _progressTrackGo;
    private RectTransform _progressFillRt;
    private TMP_Text _txtTooltip;
    private Button _btnSkip;
    private TMP_Text _txtSkip;
    private GameObject _footerRowGo;
    private Button _btnNext;
    private CanvasGroup _nextBtnGroup;
    private TMP_Text _txtNext;

    private RectTransform _demoLayerRt;

    private GameObject _skipConfirmGo;
    private TMP_Text _txtConfirmTitle;
    private Button _btnConfirmYes;
    private TMP_Text _txtConfirmYes;
    private Button _btnConfirmNo;
    private TMP_Text _txtConfirmNo;

    private readonly Vector3[] _uiCorners = new Vector3[4];

    private TutorialStepDto _currentStep;
    private int _stepIndex;
    private int _totalSteps = 1;
    private bool _isShowing;
    private bool _gentlePulse;
    private float _lockedShakeRemaining;
    private float _smoothPulse;
    private float _currentDimAlpha = DimAlphaIdle;
    private float _currentProgress = 1f;
    private float _targetProgress = 1f;
    private float _currentCardY = float.NaN;

    private Vector4 _currentHoleUv = new Vector4(0.5f, 0.5f, 0.18f, 0.14f);
    private Vector4 _targetHoleUv = new Vector4(0.5f, 0.5f, 0.18f, 0.14f);
    private float _currentHoleRadiusUv = 0.03f;
    private float _targetHoleRadiusUv = 0.03f;
    private Rect _targetScreenHoleRect;
    private bool _hasValidHole;

    public bool IsShowing => _isShowing;
    public RectTransform DemoLayerParent => _demoLayerRt;
    public TMP_FontAsset GameFont => _gameFont;

    public void Initialize(
      Canvas hudCanvas,
      BoardBuilder3D board,
      PathDrawerInput pathDrawer,
      GameplayHUDController hud,
      TutorialTargetResolver resolver,
      Shader spotlightShader,
      InputGate inputGate)
    {
      _hudCanvas = hudCanvas;
      _board = board;
      _pathDrawer = pathDrawer;
      _hud = hud;
      _resolver = resolver;
      _spotlightShader = spotlightShader;
      _inputGate = inputGate;
      _gameFont = Resources.Load<TMP_FontAsset>("Baloo2-Bold SDF") ?? FindExistingGameFont();

      BuildUI();
      HideImmediate();
    }

    private void OnDestroy()
    {
      if (_btnNext != null) _btnNext.onClick.RemoveAllListeners();
      if (_btnSkip != null) _btnSkip.onClick.RemoveAllListeners();
      if (_btnConfirmYes != null) _btnConfirmYes.onClick.RemoveAllListeners();
      if (_btnConfirmNo != null) _btnConfirmNo.onClick.RemoveAllListeners();

      if (_spotlightMat != null)
      {
        Destroy(_spotlightMat);
        _spotlightMat = null;
      }
    }

    public void ShowStep(TutorialStepDto step, int stepIndex, int totalSteps)
    {
      if (_rootGo == null || step == null) return;

      _currentStep = step;
      _stepIndex = Mathf.Max(0, stepIndex);
      _totalSteps = Mathf.Max(1, totalSteps);
      _targetProgress = (_stepIndex + 1f) / _totalSteps;
      if (!_isShowing)
      {
        _currentProgress = _targetProgress;
        _currentDimAlpha = DimAlphaIdle;
        _currentCardY = float.NaN;
      }

      _gentlePulse = false;
      _lockedShakeRemaining = 0f;
      _isShowing = true;
      if (_skipConfirmGo != null) _skipConfirmGo.SetActive(false);

      _rootGo.SetActive(true);
      _rootGo.transform.SetAsLastSibling();

      ConfigureCardFooterAndHeader(step);
      RefreshLocalizedCopy();

      ComputeTargetHole(snapCurrent: !_hasValidHole);
      PositionOverlayWidgets(snapPosition: float.IsNaN(_currentCardY));
    }

    public void MarkDemoFirstLoopDone()
    {
      if (_nextBtnGroup != null && _currentStep != null && _currentStep.StepKind == TutorialStepKind.Info && _currentStep.next_button)
      {
        _nextBtnGroup.alpha = 1f;
        if (_btnNext != null && _btnNext.TryGetComponent(out UIButtonPunch punch))
        {
          punch.SetBaseScale(1.03f);
        }
      }
    }

    public void SetGentlePulse(bool active) => _gentlePulse = active;

    public void TriggerLockedShake()
    {
      if (!_isShowing) return;
      _lockedShakeRemaining = 0.30f;
    }

    public void RefreshLocalizedCopy()
    {
      if (!_isShowing || _currentStep == null) return;

      if (_txtStepBadge != null)
      {
        _txtStepBadge.text = _totalSteps > 1
          ? LocalizationUtils.Format(LocKey.TutorialStepCounter, _stepIndex + 1, _totalSteps)
          : LocalizationUtils.Get(LocKey.TutorialHeaderLabel);
      }

      if (_txtSkip != null) _txtSkip.text = LocalizationUtils.Get(LocKey.TutorialSkipShort);
      if (_txtTooltip != null) _txtTooltip.text = LocalizationUtils.Get(_currentStep.text_key);
      if (_txtNext != null) _txtNext.text = LocalizationUtils.Get(LocKey.TutorialNext);
      if (_txtConfirmTitle != null) _txtConfirmTitle.text = LocalizationUtils.Get(LocKey.TutorialSkipConfirmTitle);
      if (_txtConfirmYes != null) _txtConfirmYes.text = LocalizationUtils.Get(LocKey.TutorialSkipConfirmYes);
      if (_txtConfirmNo != null) _txtConfirmNo.text = LocalizationUtils.Get(LocKey.TutorialSkipConfirmNo);

      if (_cardRt != null)
      {
        LayoutRebuilder.ForceRebuildLayoutImmediate(_cardRt);
      }
    }

    public void HideImmediate()
    {
      _isShowing = false;
      _currentStep = null;
      _hasValidHole = false;
      _gentlePulse = false;
      _lockedShakeRemaining = 0f;
      _currentCardY = float.NaN;
      if (_skipConfirmGo != null) _skipConfirmGo.SetActive(false);
      if (_rootGo != null) _rootGo.SetActive(false);
    }

    public bool IsScreenPointOverOverlayControls(Vector2 screenPoint, Camera cam)
    {
      if (_skipConfirmGo != null && _skipConfirmGo.activeSelf) return true;
      if (_cardRt != null && RectTransformUtility.RectangleContainsScreenPoint(_cardRt, screenPoint, cam)) return true;
      return false;
    }

    private void LateUpdate()
    {
      if (!_isShowing || _rootGo == null || !_rootGo.activeSelf) return;

      float dt = Time.unscaledDeltaTime;
      ComputeTargetHole(snapCurrent: false);

      float lerpT = 1f - Mathf.Exp(-14f * Mathf.Max(0.001f, dt));
      _currentHoleUv = Vector4.Lerp(_currentHoleUv, _targetHoleUv, lerpT);
      _currentHoleRadiusUv = Mathf.Lerp(_currentHoleRadiusUv, _targetHoleRadiusUv, lerpT);

      bool dragging = _pathDrawer != null && _pathDrawer.IsDragging;
      float targetDimAlpha = dragging ? DimAlphaDragging : (_gentlePulse ? DimAlphaGentle : DimAlphaIdle);
      _currentDimAlpha = Mathf.Lerp(_currentDimAlpha, targetDimAlpha, 1f - Mathf.Exp(-10f * Mathf.Max(0.001f, dt)));

      _currentProgress = Mathf.Lerp(_currentProgress, _targetProgress, lerpT);
      if (_progressFillRt != null && _progressTrackGo != null && _progressTrackGo.activeSelf)
      {
        _progressFillRt.anchorMax = new Vector2(Mathf.Clamp01(_currentProgress), 1f);
      }

      Vector4 displayHoleUv = _currentHoleUv;
      Color ringCol = RingGoldDefault;
      if (_lockedShakeRemaining > 0f)
      {
        _lockedShakeRemaining = Mathf.Max(0f, _lockedShakeRemaining - dt);
        float progress = 1f - (_lockedShakeRemaining / 0.30f);
        float shakeAmp = 0.011f * (1f - progress);
        displayHoleUv.x += Mathf.Sin(progress * Mathf.PI * 6f) * shakeAmp;
        ringCol = Color.Lerp(RingGoldDefault, RingLockedFlash, 1f - progress);
      }

      float pulseSpeed = _gentlePulse ? 6.2f : 3.4f;
      _smoothPulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);

      if (_spotlightMat != null)
      {
        float w = Mathf.Max(1f, Screen.width);
        float h = Mathf.Max(1f, Screen.height);
        Color dimCol = DimRgb;
        dimCol.a = _currentDimAlpha;

        _spotlightMat.SetVector(PropHoleRect, displayHoleUv);
        _spotlightMat.SetFloat(PropHoleRadius, _currentHoleRadiusUv);
        _spotlightMat.SetFloat(PropAspect, w / h);
        _spotlightMat.SetFloat(PropPulse, _smoothPulse);
        _spotlightMat.SetFloat(PropHasHole, _hasValidHole ? 1f : 0f);
        _spotlightMat.SetFloat(PropRingWidth, dragging ? 0.0044f : (_gentlePulse ? 0.0074f : 0.0054f));
        _spotlightMat.SetColor(PropRingColor, ringCol);
        _spotlightMat.SetColor(PropColor, dimCol);
      }

      PositionOverlayWidgets(snapPosition: false);
    }

    private void ConfigureCardFooterAndHeader(TutorialStepDto step)
    {
      bool showNext = step.StepKind == TutorialStepKind.Info && step.next_button;
      if (_footerRowGo != null) _footerRowGo.SetActive(showNext);
      if (_btnNext != null)
      {
        _btnNext.gameObject.SetActive(showNext);
        if (_btnNext.TryGetComponent(out UIButtonPunch punch)) punch.SetBaseScale(1f);
      }
      if (_nextBtnGroup != null && showNext)
      {
        _nextBtnGroup.alpha = step.HasDemo ? 0.65f : 1f;
      }

      if (_progressTrackGo != null)
      {
        _progressTrackGo.SetActive(_totalSteps > 1);
      }
    }

    private void ComputeTargetHole(bool snapCurrent)
    {
      if (_resolver == null || _currentStep == null)
      {
        _hasValidHole = false;
        return;
      }

      float sw = Mathf.Max(1f, Screen.width);
      float sh = Mathf.Max(1f, Screen.height);
      float canvasScale = (_hudCanvas != null && _hudCanvas.scaleFactor > 0.01f) ? _hudCanvas.scaleFactor : (sh / 1920f);
      float padPx = 44f * canvasScale;

      if (!_resolver.TryResolveScreenRect(_currentStep, padPx, out Rect screenRect, out bool isCircle))
      {
        _hasValidHole = false;
        _targetScreenHoleRect = default;
        return;
      }

      _hasValidHole = true;
      if (isCircle)
      {
        float side = Mathf.Max(screenRect.width, screenRect.height);
        Vector2 c = screenRect.center;
        screenRect = new Rect(c.x - side * 0.5f, c.y - side * 0.5f, side, side);
      }

      _targetScreenHoleRect = screenRect;

      float cx = Mathf.Clamp01(screenRect.center.x / sw);
      float cy = Mathf.Clamp01(screenRect.center.y / sh);
      float halfW = Mathf.Clamp((screenRect.width * 0.5f) / sw, 0.03f, 0.485f);
      float halfH = Mathf.Clamp((screenRect.height * 0.5f) / sh, 0.03f, 0.485f);

      _targetHoleUv = new Vector4(cx, cy, halfW, halfH);
      _targetHoleRadiusUv = isCircle
        ? Mathf.Max(0.02f, Mathf.Min(halfW * (sw / sh), halfH))
        : Mathf.Clamp(28f * canvasScale / sh, 0.014f, 0.040f);

      if (snapCurrent)
      {
        _currentHoleUv = _targetHoleUv;
        _currentHoleRadiusUv = _targetHoleRadiusUv;
      }
    }

    private void PositionOverlayWidgets(bool snapPosition)
    {
      if (_rootRt == null || _cardRt == null) return;

      float sw = Mathf.Max(1f, Screen.width);
      float sh = Mathf.Max(1f, Screen.height);
      Rect safe = Screen.safeArea;
      float canvasW = _rootRt.rect.width > 1f ? _rootRt.rect.width : 1080f;
      float canvasH = _rootRt.rect.height > 1f ? _rootRt.rect.height : 1920f;

      float topHudBottomCanvasY = canvasH - 180f;
      if (_hud != null && _hud.TopHudBarRect != null)
      {
        _hud.TopHudBarRect.GetWorldCorners(_uiCorners);
        topHudBottomCanvasY = Mathf.Min(topHudBottomCanvasY, (_uiCorners[0].y / sh) * canvasH);
      }

      float bottomHudTopCanvasY = 320f;
      if (_hud != null)
      {
        IncludeHudTop(_hud.BottomHudBarRect, sh, canvasH, ref bottomHudTopCanvasY);
        IncludeHudTop(_hud.BtnPlayStopRect, sh, canvasH, ref bottomHudTopCanvasY);
        if (_hud.TryGetTutorialTargetRect("panel_anchor", out RectTransform anchorBar))
          IncludeHudTop(anchorBar, sh, canvasH, ref bottomHudTopCanvasY);
        if (_hud.TryGetTutorialTargetRect("panel_tide", out RectTransform tideBar))
          IncludeHudTop(tideBar, sh, canvasH, ref bottomHudTopCanvasY);
      }

      float rightMargin = 48f;
      if (_hud != null && _hud.RadioWheelButtonRect != null && _hud.RadioWheelButtonRect.gameObject.activeInHierarchy)
      {
        _hud.RadioWheelButtonRect.GetWorldCorners(_uiCorners);
        float radioLeftCanvasX = (_uiCorners[0].x / sw) * canvasW;
        float radioBottomCanvasY = (_uiCorners[0].y / sh) * canvasH;
        if (radioBottomCanvasY > canvasH * 0.55f)
        {
          rightMargin = Mathf.Max(rightMargin, canvasW - radioLeftCanvasX + 20f);
        }
      }

      float maxBoxW = Mathf.Clamp(canvasW - 48f - rightMargin, 520f, 760f);
      float targetXOffset = (48f - rightMargin) * 0.35f;
      float maxOffsetX = Mathf.Max(0f, (canvasW - maxBoxW) * 0.5f - 24f);
      targetXOffset = Mathf.Clamp(targetXOffset, -maxOffsetX, maxOffsetX);

      if (Mathf.Abs(_cardRt.sizeDelta.x - maxBoxW) > 1f)
      {
        _cardRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, maxBoxW);
        LayoutRebuilder.ForceRebuildLayoutImmediate(_cardRt);
      }

      float boxH = Mathf.Max(136f, _cardRt.rect.height);
      float topDockCenterY = topHudBottomCanvasY - 14f - boxH * 0.5f;
      float bottomDockCenterY = bottomHudTopCanvasY + 18f + boxH * 0.5f;

      float chosenY = topDockCenterY;
      if (_hasValidHole)
      {
        float holeMinY = (_targetScreenHoleRect.yMin / sh) * canvasH;
        float holeMaxY = (_targetScreenHoleRect.yMax / sh) * canvasH;

        float topClearance = (topDockCenterY - boxH * 0.5f) - holeMaxY;
        float bottomClearance = holeMinY - (bottomDockCenterY + boxH * 0.5f);

        bool targetingBottomHud = (_currentStep?.target != null &&
          (string.Equals(_currentStep.target.kind, "play_button", StringComparison.OrdinalIgnoreCase) ||
           string.Equals(_currentStep.target.kind, "ui", StringComparison.OrdinalIgnoreCase)));

        if (targetingBottomHud && holeMaxY < canvasH * 0.45f)
        {
          chosenY = topDockCenterY;
          targetXOffset = 0f;
        }
        else if (bottomClearance > topClearance + 24f || (topClearance < 0f && bottomClearance >= topClearance))
        {
          chosenY = bottomDockCenterY;
          targetXOffset = 0f;
        }
      }

      float minAllowedY = (safe.yMin / sh) * canvasH + 140f + boxH * 0.5f;
      float maxAllowedY = (safe.yMax / sh) * canvasH - 120f - boxH * 0.5f;
      if (maxAllowedY > minAllowedY)
      {
        chosenY = Mathf.Clamp(chosenY, minAllowedY, maxAllowedY);
      }

      if (snapPosition || float.IsNaN(_currentCardY))
      {
        _currentCardY = chosenY;
      }
      else
      {
        float yT = 1f - Mathf.Exp(-12f * Mathf.Max(0.001f, Time.unscaledDeltaTime));
        _currentCardY = Mathf.Lerp(_currentCardY, chosenY, yT);
      }

      _cardRt.anchoredPosition = new Vector2(targetXOffset, _currentCardY - canvasH * 0.5f);
    }

    private void IncludeHudTop(RectTransform rt, float sh, float canvasH, ref float maxTopY)
    {
      if (rt == null || !rt.gameObject.activeInHierarchy) return;
      rt.GetWorldCorners(_uiCorners);
      maxTopY = Mathf.Max(maxTopY, (_uiCorners[1].y / sh) * canvasH);
    }

    private bool ShouldDimInterceptRaycast(Vector2 screenPoint, Camera eventCamera)
    {
      if (!_isShowing || _currentStep == null) return false;
      if (_skipConfirmGo != null && _skipConfirmGo.activeSelf) return true;

      if (_hud != null)
      {
        if (ContainsPoint(_hud.BtnUndoRect, screenPoint, eventCamera) ||
            ContainsPoint(_hud.BtnRedoRect, screenPoint, eventCamera) ||
            ContainsPoint(_hud.BtnResetRect, screenPoint, eventCamera))
        {
          return _inputGate == null || !_inputGate.CanPerform(TutorialAction.UndoReset);
        }

        if (ContainsPoint(_hud.BtnHintRect, screenPoint, eventCamera))
        {
          return _inputGate == null || !_inputGate.CanPerform(TutorialAction.Hint);
        }

        if (ContainsPoint(_hud.BtnPlayStopRect, screenPoint, eventCamera))
        {
          return _inputGate == null || !_inputGate.CanPerform(TutorialAction.Play);
        }

        // Allow ANY HUD button explicitly declared in step.allowed[] (e.g. "btn_mode_anchor")
        if (_inputGate != null && _inputGate.StepKind == TutorialStepKind.Practice)
        {
          IReadOnlyList<string> tokens = _inputGate.AllowedTokens;
          for (int i = 0; i < tokens.Count; i++)
          {
            if (_hud.TryGetTutorialTargetRect(tokens[i], out RectTransform allowedRt) &&
                ContainsPoint(allowedRt, screenPoint, eventCamera))
            {
              return false;
            }
          }
        }

        if (ContainsPoint(_hud.TopHudBarRect, screenPoint, eventCamera) ||
            ContainsPoint(_hud.BottomHudBarRect, screenPoint, eventCamera) ||
            ContainsPoint(_hud.RadioWheelButtonRect, screenPoint, eventCamera))
        {
          return true;
        }
      }

      if (_inputGate == null || !_inputGate.CanPerform(TutorialAction.BoardDraw))
      {
        return true;
      }

      if (_board != null && _board.CurrentLevel != null && _resolver != null &&
          _resolver.TryRaycastWaterCell(screenPoint, out Cell cell))
      {
        return !_inputGate.IsBoardCellStartAllowed(cell, _board.CurrentLevel, _pathDrawer);
      }

      return true;
    }

    private void HandleLockedDimPointerDown(PointerEventData eventData)
    {
      if (!_isShowing || _currentStep == null || _inputGate == null) return;
      string targetName = IdentifyLockedTarget(eventData.position, eventData.pressEventCamera);
      _inputGate.RaiseLockedTap(targetName);
    }

    private string IdentifyLockedTarget(Vector2 screenPoint, Camera cam)
    {
      if (_hud != null)
      {
        if (ContainsPoint(_hud.BtnPlayStopRect, screenPoint, cam)) return "btn_play";
        if (ContainsPoint(_hud.BtnHintRect, screenPoint, cam)) return "btn_hint";
        if (ContainsPoint(_hud.BtnUndoRect, screenPoint, cam)) return "btn_undo";
        if (ContainsPoint(_hud.BtnRedoRect, screenPoint, cam)) return "btn_redo";
        if (ContainsPoint(_hud.BtnResetRect, screenPoint, cam)) return "btn_reset";
        if (ContainsPoint(_hud.RadioWheelButtonRect, screenPoint, cam)) return "radio_wheel";
        if (ContainsPoint(_hud.TopHudBarRect, screenPoint, cam)) return "top_hud";
        if (ContainsPoint(_hud.BottomHudBarRect, screenPoint, cam)) return "bottom_hud";
      }
      return "board_or_overlay";
    }

    private static bool ContainsPoint(RectTransform rt, Vector2 screenPoint, Camera eventCamera)
    {
      return rt != null && rt.gameObject.activeInHierarchy &&
             RectTransformUtility.RectangleContainsScreenPoint(rt, screenPoint, eventCamera);
    }

    private void OpenSkipConfirmModal()
    {
      if (!_isShowing || _skipConfirmGo == null) return;
      _skipConfirmGo.SetActive(true);
      _skipConfirmGo.transform.SetAsLastSibling();
    }

    private void CloseSkipConfirmModal()
    {
      if (_skipConfirmGo != null) _skipConfirmGo.SetActive(false);
    }

    private void BuildUI()
    {
      Transform parent = _hudCanvas != null ? _hudCanvas.transform : transform;

      // Root holds zero Image / zero ICanvasRaycastFilter so sibling controls never inherit DimBackdrop's filter
      _rootGo = new GameObject("Panel_TutorialOverlay", typeof(RectTransform));
      _rootGo.layer = 5;
      _rootGo.transform.SetParent(parent, false);
      _rootRt = _rootGo.GetComponent<RectTransform>();
      _rootRt.anchorMin = Vector2.zero;
      _rootRt.anchorMax = Vector2.one;
      _rootRt.offsetMin = Vector2.zero;
      _rootRt.offsetMax = Vector2.zero;

      var nestedCanvas = _rootGo.AddComponent<Canvas>();
      nestedCanvas.overrideSorting = true;
      nestedCanvas.sortingOrder = (_hudCanvas != null ? _hudCanvas.sortingOrder : 0) + 40;
      _rootGo.AddComponent<GraphicRaycaster>();

      BuildDimBackdropSibling();
      BuildDockedCardSibling();
      BuildDemoLayerSibling();
      BuildSkipConfirmModalSibling();
    }

    private void BuildDimBackdropSibling()
    {
      var dimGo = new GameObject("DimBackdrop", typeof(RectTransform));
      dimGo.layer = 5;
      dimGo.transform.SetParent(_rootRt, false);

      var dimRt = dimGo.GetComponent<RectTransform>();
      dimRt.anchorMin = Vector2.zero;
      dimRt.anchorMax = Vector2.one;
      dimRt.offsetMin = Vector2.zero;
      dimRt.offsetMax = Vector2.zero;

      _dimImg = dimGo.AddComponent<Image>();
      _dimImg.color = Color.white;
      _dimImg.raycastTarget = true;

      Shader shader = _spotlightShader != null ? _spotlightShader : Shader.Find("FloatMarket/TutorialSpotlight");
      if (shader != null)
      {
        _spotlightMat = new Material(shader);
        Color c = DimRgb;
        c.a = DimAlphaIdle;
        _spotlightMat.SetColor(PropColor, c);
        _dimImg.material = _spotlightMat;
      }
      else
      {
        Color c = DimRgb;
        c.a = DimAlphaIdle;
        _dimImg.color = c;
      }

      var filter = dimGo.AddComponent<SpotlightBackdropRaycaster>();
      filter.Owner = this;
    }

    private void BuildDockedCardSibling()
    {
      var cardGo = new GameObject("Box_TutorialCard", typeof(RectTransform));
      cardGo.layer = 5;
      cardGo.transform.SetParent(_rootRt, false);

      _cardRt = cardGo.GetComponent<RectTransform>();
      _cardRt.anchorMin = new Vector2(0.5f, 0.5f);
      _cardRt.anchorMax = new Vector2(0.5f, 0.5f);
      _cardRt.pivot = new Vector2(0.5f, 0.5f);
      _cardRt.sizeDelta = new Vector2(740f, 160f);

      var cardImg = cardGo.AddComponent<Image>();
      cardImg.sprite = ProceduralUiSprites.RoundedCard;
      cardImg.type = Image.Type.Sliced;
      cardImg.color = ColorCreamCard;
      cardImg.raycastTarget = true;

      var outline = cardGo.AddComponent<Outline>();
      outline.effectColor = ColorGoldBorder;
      outline.effectDistance = new Vector2(4f, -4f);

      var shadow = cardGo.AddComponent<Shadow>();
      shadow.effectColor = new Color(0.10f, 0.07f, 0.04f, 0.40f);
      shadow.effectDistance = new Vector2(0f, -8f);

      var vlg = cardGo.AddComponent<VerticalLayoutGroup>();
      vlg.padding = new RectOffset(24, 24, 16, 18);
      vlg.spacing = 12f;
      vlg.childAlignment = TextAnchor.MiddleCenter;
      vlg.childControlWidth = true;
      vlg.childControlHeight = true;
      vlg.childForceExpandWidth = true;
      vlg.childForceExpandHeight = false;

      var csf = cardGo.AddComponent<ContentSizeFitter>();
      csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
      csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

      BuildCardHeaderRow(cardGo.transform);

      var txtGo = new GameObject("Txt_Tooltip", typeof(RectTransform));
      txtGo.layer = 5;
      txtGo.transform.SetParent(cardGo.transform, false);
      _txtTooltip = txtGo.AddComponent<TextMeshProUGUI>();
      if (_gameFont != null) _txtTooltip.font = _gameFont;
      _txtTooltip.fontSize = 31f;
      _txtTooltip.enableAutoSizing = true;
      _txtTooltip.fontSizeMin = 22f;
      _txtTooltip.fontSizeMax = 31f;
      _txtTooltip.fontStyle = FontStyles.Bold;
      _txtTooltip.alignment = TextAlignmentOptions.Center;
      _txtTooltip.color = ColorDarkWood;
      _txtTooltip.enableWordWrapping = true;
      _txtTooltip.raycastTarget = false;

      _footerRowGo = new GameObject("Row_FooterNext", typeof(RectTransform));
      _footerRowGo.layer = 5;
      _footerRowGo.transform.SetParent(cardGo.transform, false);
      var fHlg = _footerRowGo.AddComponent<HorizontalLayoutGroup>();
      fHlg.childAlignment = TextAnchor.MiddleCenter;
      fHlg.childControlWidth = false;
      fHlg.childControlHeight = false;

      _btnNext = BuildPillButton(
        "Btn_Next",
        _footerRowGo.transform,
        new Vector2(210f, 88f),
        ColorGreenBtn,
        Color.white,
        29f,
        out _txtNext);
      var nextOutline = _btnNext.gameObject.AddComponent<Outline>();
      nextOutline.effectColor = ColorDarkWood;
      nextOutline.effectDistance = new Vector2(3f, -3f);
      _nextBtnGroup = _btnNext.gameObject.AddComponent<CanvasGroup>();
      _btnNext.onClick.AddListener(() => OnNextClicked?.Invoke());
      _footerRowGo.SetActive(false);
    }

    private void BuildCardHeaderRow(Transform parentCard)
    {
      var headerGo = new GameObject("Row_Header", typeof(RectTransform));
      headerGo.layer = 5;
      headerGo.transform.SetParent(parentCard, false);

      var hlg = headerGo.AddComponent<HorizontalLayoutGroup>();
      hlg.spacing = 14f;
      hlg.childAlignment = TextAnchor.MiddleLeft;
      hlg.childControlWidth = true;
      hlg.childControlHeight = false;
      hlg.childForceExpandWidth = false;
      hlg.childForceExpandHeight = false;

      var badgeGo = new GameObject("Pill_StepBadge", typeof(RectTransform));
      badgeGo.layer = 5;
      badgeGo.transform.SetParent(headerGo.transform, false);
      var badgeLe = badgeGo.AddComponent<LayoutElement>();
      badgeLe.preferredWidth = 148f;
      badgeLe.preferredHeight = 46f;
      badgeGo.GetComponent<RectTransform>().sizeDelta = new Vector2(148f, 46f);

      var badgeImg = badgeGo.AddComponent<Image>();
      badgeImg.sprite = ProceduralUiSprites.RoundedPill;
      badgeImg.type = Image.Type.Sliced;
      badgeImg.color = ColorBadgeBg;
      badgeImg.raycastTarget = false;

      var badgeTxtGo = new GameObject("Label", typeof(RectTransform));
      badgeTxtGo.layer = 5;
      badgeTxtGo.transform.SetParent(badgeGo.transform, false);
      var badgeTxtRt = badgeTxtGo.GetComponent<RectTransform>();
      badgeTxtRt.anchorMin = Vector2.zero;
      badgeTxtRt.anchorMax = Vector2.one;
      badgeTxtRt.offsetMin = new Vector2(8f, 2f);
      badgeTxtRt.offsetMax = new Vector2(-8f, -2f);
      _txtStepBadge = badgeTxtGo.AddComponent<TextMeshProUGUI>();
      if (_gameFont != null) _txtStepBadge.font = _gameFont;
      _txtStepBadge.fontSize = 22f;
      _txtStepBadge.fontStyle = FontStyles.Bold;
      _txtStepBadge.alignment = TextAlignmentOptions.Center;
      _txtStepBadge.color = ColorBadgeInk;
      _txtStepBadge.raycastTarget = false;

      _progressTrackGo = new GameObject("Bar_ProgressTrack", typeof(RectTransform));
      _progressTrackGo.layer = 5;
      _progressTrackGo.transform.SetParent(headerGo.transform, false);
      var trackLe = _progressTrackGo.AddComponent<LayoutElement>();
      trackLe.flexibleWidth = 1f;
      trackLe.minWidth = 80f;
      trackLe.preferredHeight = 14f;
      _progressTrackGo.GetComponent<RectTransform>().sizeDelta = new Vector2(160f, 14f);

      var trackImg = _progressTrackGo.AddComponent<Image>();
      trackImg.sprite = ProceduralUiSprites.RoundedPill;
      trackImg.type = Image.Type.Sliced;
      trackImg.color = ColorTrackBg;
      trackImg.raycastTarget = false;

      var fillGo = new GameObject("Bar_ProgressFill", typeof(RectTransform));
      fillGo.layer = 5;
      fillGo.transform.SetParent(_progressTrackGo.transform, false);
      _progressFillRt = fillGo.GetComponent<RectTransform>();
      _progressFillRt.anchorMin = Vector2.zero;
      _progressFillRt.anchorMax = new Vector2(0.25f, 1f);
      _progressFillRt.offsetMin = Vector2.zero;
      _progressFillRt.offsetMax = Vector2.zero;

      var fillImg = fillGo.AddComponent<Image>();
      fillImg.sprite = ProceduralUiSprites.RoundedPill;
      fillImg.type = Image.Type.Sliced;
      fillImg.color = ColorProgressFill;
      fillImg.raycastTarget = false;

      _btnSkip = BuildPillButton(
        "Btn_SkipTutorial",
        headerGo.transform,
        new Vector2(142f, 52f),
        ColorSkipPillBg,
        ColorMutedWood,
        22f,
        out _txtSkip);
      _btnSkip.onClick.AddListener(OpenSkipConfirmModal);
    }

    private void BuildDemoLayerSibling()
    {
      var demoGo = new GameObject("Layer_DemoHand", typeof(RectTransform));
      demoGo.layer = 5;
      demoGo.transform.SetParent(_rootRt, false);

      _demoLayerRt = demoGo.GetComponent<RectTransform>();
      _demoLayerRt.anchorMin = Vector2.zero;
      _demoLayerRt.anchorMax = Vector2.one;
      _demoLayerRt.offsetMin = Vector2.zero;
      _demoLayerRt.offsetMax = Vector2.zero;
    }

    private void BuildSkipConfirmModalSibling()
    {
      _skipConfirmGo = new GameObject("Panel_SkipConfirm", typeof(RectTransform));
      _skipConfirmGo.layer = 5;
      _skipConfirmGo.transform.SetParent(_rootRt, false);

      var modalRt = _skipConfirmGo.GetComponent<RectTransform>();
      modalRt.anchorMin = Vector2.zero;
      modalRt.anchorMax = Vector2.one;
      modalRt.offsetMin = Vector2.zero;
      modalRt.offsetMax = Vector2.zero;

      var backdropImg = _skipConfirmGo.AddComponent<Image>();
      backdropImg.color = new Color(0.03f, 0.02f, 0.01f, 0.65f);
      backdropImg.raycastTarget = true;

      var boxGo = new GameObject("Box_SkipConfirm", typeof(RectTransform));
      boxGo.layer = 5;
      boxGo.transform.SetParent(modalRt, false);
      var boxRt = boxGo.GetComponent<RectTransform>();
      boxRt.anchorMin = new Vector2(0.5f, 0.5f);
      boxRt.anchorMax = new Vector2(0.5f, 0.5f);
      boxRt.pivot = new Vector2(0.5f, 0.5f);
      boxRt.sizeDelta = new Vector2(680f, 300f);

      var boxImg = boxGo.AddComponent<Image>();
      boxImg.sprite = ProceduralUiSprites.RoundedCard;
      boxImg.type = Image.Type.Sliced;
      boxImg.color = ColorCreamCard;
      boxImg.raycastTarget = true;

      var outline = boxGo.AddComponent<Outline>();
      outline.effectColor = ColorDarkWood;
      outline.effectDistance = new Vector2(4f, -4f);

      var vlg = boxGo.AddComponent<VerticalLayoutGroup>();
      vlg.padding = new RectOffset(36, 36, 32, 32);
      vlg.spacing = 28f;
      vlg.childAlignment = TextAnchor.MiddleCenter;
      vlg.childControlWidth = true;
      vlg.childControlHeight = true;
      vlg.childForceExpandWidth = true;
      vlg.childForceExpandHeight = false;

      var titleGo = new GameObject("Txt_ConfirmTitle", typeof(RectTransform));
      titleGo.layer = 5;
      titleGo.transform.SetParent(boxGo.transform, false);
      _txtConfirmTitle = titleGo.AddComponent<TextMeshProUGUI>();
      if (_gameFont != null) _txtConfirmTitle.font = _gameFont;
      _txtConfirmTitle.fontSize = 36f;
      _txtConfirmTitle.fontStyle = FontStyles.Bold;
      _txtConfirmTitle.alignment = TextAlignmentOptions.Center;
      _txtConfirmTitle.color = ColorDarkWood;
      _txtConfirmTitle.raycastTarget = false;

      var btnRow = new GameObject("Row_ConfirmButtons", typeof(RectTransform));
      btnRow.layer = 5;
      btnRow.transform.SetParent(boxGo.transform, false);

      var hlg = btnRow.AddComponent<HorizontalLayoutGroup>();
      hlg.spacing = 24f;
      hlg.childAlignment = TextAnchor.MiddleCenter;
      hlg.childControlWidth = false;
      hlg.childControlHeight = false;

      _btnConfirmYes = BuildPillButton(
        "Btn_ConfirmSkip",
        btnRow.transform,
        new Vector2(240f, 92f),
        ColorDangerBtn,
        Color.white,
        28f,
        out _txtConfirmYes);
      _btnConfirmYes.onClick.AddListener(() =>
      {
        CloseSkipConfirmModal();
        OnSkipConfirmed?.Invoke();
      });

      _btnConfirmNo = BuildPillButton(
        "Btn_ConfirmContinue",
        btnRow.transform,
        new Vector2(240f, 92f),
        ColorGreenBtn,
        Color.white,
        28f,
        out _txtConfirmNo);
      _btnConfirmNo.onClick.AddListener(CloseSkipConfirmModal);

      _skipConfirmGo.SetActive(false);
    }

    private Button BuildPillButton(
      string name,
      Transform parent,
      Vector2 size,
      Color bgColor,
      Color textColor,
      float fontSize,
      out TMP_Text label)
    {
      var go = new GameObject(name, typeof(RectTransform));
      go.layer = 5;
      go.transform.SetParent(parent, false);

      var rt = go.GetComponent<RectTransform>();
      rt.sizeDelta = size;

      var le = go.AddComponent<LayoutElement>();
      le.preferredWidth = size.x;
      le.preferredHeight = size.y;

      var img = go.AddComponent<Image>();
      img.sprite = ProceduralUiSprites.RoundedPill;
      img.type = Image.Type.Sliced;
      img.color = bgColor;
      img.raycastTarget = true;

      var btn = go.AddComponent<Button>();
      btn.transition = Selectable.Transition.None;
      go.AddComponent<UIButtonPunch>();

      var lblGo = new GameObject("Label", typeof(RectTransform));
      lblGo.layer = 5;
      lblGo.transform.SetParent(go.transform, false);
      var lblRt = lblGo.GetComponent<RectTransform>();
      lblRt.anchorMin = Vector2.zero;
      lblRt.anchorMax = Vector2.one;
      lblRt.offsetMin = new Vector2(10f, 4f);
      lblRt.offsetMax = new Vector2(-10f, -4f);

      label = lblGo.AddComponent<TextMeshProUGUI>();
      if (_gameFont != null) label.font = _gameFont;
      label.fontSize = fontSize;
      label.fontStyle = FontStyles.Bold;
      label.alignment = TextAlignmentOptions.Center;
      label.color = textColor;
      label.raycastTarget = false;

      return btn;
    }

    private TMP_FontAsset FindExistingGameFont()
    {
      if (_hudCanvas == null) return null;
      TMP_Text sample = _hudCanvas.GetComponentInChildren<TMP_Text>(true);
      return sample != null ? sample.font : null;
    }
  }
}
