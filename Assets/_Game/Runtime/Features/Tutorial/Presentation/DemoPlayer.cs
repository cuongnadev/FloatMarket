using System;
using System.Collections.Generic;
using GheGame.Contracts.Tutorial;
using GheGame.Core;
using GheGame.Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.Tutorial
{
  /// <summary>
  /// Auto-playing ghost hand &amp; glowing waterway guide dots (B6, Railbound/Flow Free style):
  /// - Uses TutorialTargetResolver for all world/UI/polyline projections (zero duplicate geometry code).
  /// - Animates both multi-point channel drags and single-target UI / Anchor-cell tap cues.
  /// - Fades cleanly on board touch and resumes after 1.2s idle with zero Update allocations.
  /// </summary>
  public sealed class DemoPlayer
  {
    private const int TrailDotCount = 8;
    private const float SegmentDurationSec = 0.80f;
    private const float TailPauseSec = 0.40f;
    private const float TapCycleSec = 1.15f;
    private const float ResumeDelayAfterTouchSec = 1.20f;

    public event Action OnFirstLoopCompleted;

    private readonly List<Vector3> _waypoints = new List<Vector3>(8);
    private readonly List<Vector3> _screenPts = new List<Vector3>(8);
    private readonly List<float> _cumLengths = new List<float>(8);
    private readonly List<RectTransform> _trailDotRts = new List<RectTransform>(TrailDotCount);
    private readonly List<Image> _trailDotImgs = new List<Image>(TrailDotCount);
    private readonly List<RectTransform> _orderBadgeRts = new List<RectTransform>(3);
    private readonly List<int> _orderBadgeBoatNs = new List<int>(3);

    private ITutorialBoardAdapter _board;
    private TutorialTargetResolver _resolver;
    private RectTransform _overlayRoot;
    private RectTransform _handRt;
    private Image _handImg;
    private CanvasGroup _handGroup;
    private RectTransform _rippleRt;
    private Image _rippleImg;
    private RectTransform _trailRoot;
    private RectTransform _orderBadgesRoot;

    private TutorialStepDto _step;
    private RectTransform _tapUiTarget;
    private bool _hasPathDemo;
    private bool _hasTapDemo;
    private bool _active;
    private bool _playerTouchingBoard;
    private float _resumeCooldown;
    private float _phase;
    private bool _firstLoopSent;

    public bool HasActiveDemo => _active && (_hasPathDemo || _hasTapDemo);

    public void Initialize(
      RectTransform overlayRoot,
      Sprite handSprite,
      TMP_FontAsset font,
      ITutorialBoardAdapter board,
      TutorialTargetResolver resolver)
    {
      _overlayRoot = overlayRoot;
      _board = board;
      _resolver = resolver;

      BuildTrailDotsPool();
      BuildTouchRipple();
      BuildHandVisual(handSprite);
      BuildOrderBadgesPool(font);
      Stop();
    }

    public void StartDemo(TutorialStepDto step)
    {
      _step = step;
      _tapUiTarget = null;
      _hasPathDemo = step != null && step.HasDemo;
      _hasTapDemo = false;

      if (step != null && !_hasPathDemo && step.StepKind != TutorialStepKind.Info && _resolver != null)
      {
        if (_resolver.TryResolveUiTarget(step.target, out _tapUiTarget) ||
            _resolver.TryResolveTapWorldPoint(step.target, out _))
        {
          _hasTapDemo = true;
        }
      }

      _active = _hasPathDemo || _hasTapDemo;
      _playerTouchingBoard = false;
      _resumeCooldown = 0f;
      _phase = 0f;
      _firstLoopSent = false;

      if (_trailRoot != null) _trailRoot.gameObject.SetActive(_hasPathDemo);
      if (_rippleRt != null) _rippleRt.gameObject.SetActive(false);
      if (_handRt != null) _handRt.gameObject.SetActive(_active && _handImg != null && _handImg.sprite != null);
      if (_orderBadgesRoot != null)
      {
        bool showOrders = _hasPathDemo && step.demo != null && step.demo.order_labels;
        _orderBadgesRoot.gameObject.SetActive(showOrders);
      }
    }

    public void ReplayNow()
    {
      if (!_hasPathDemo && !_hasTapDemo) return;
      _active = true;
      _playerTouchingBoard = false;
      _resumeCooldown = 0f;
      _phase = 0f;
      if (_trailRoot != null && _hasPathDemo) _trailRoot.gameObject.SetActive(true);
      if (_handRt != null && _handImg != null && _handImg.sprite != null) _handRt.gameObject.SetActive(true);
      if (_handGroup != null) _handGroup.alpha = 1f;
    }

    public void NotifyBoardTouchDown()
    {
      if (!_active) return;
      _playerTouchingBoard = true;
      _resumeCooldown = ResumeDelayAfterTouchSec;
      HidePointerAndDots();
    }

    public void NotifyBoardTouchUp()
    {
      _playerTouchingBoard = false;
      _resumeCooldown = ResumeDelayAfterTouchSec;
    }

    public void Stop()
    {
      _active = false;
      _hasPathDemo = false;
      _hasTapDemo = false;
      _tapUiTarget = null;
      _step = null;
      _playerTouchingBoard = false;
      _resumeCooldown = 0f;
      HidePointerAndDots();
      if (_orderBadgesRoot != null) _orderBadgesRoot.gameObject.SetActive(false);
    }

    private void HidePointerAndDots()
    {
      if (_handRt != null) _handRt.gameObject.SetActive(false);
      if (_rippleRt != null) _rippleRt.gameObject.SetActive(false);
      if (_trailRoot != null) _trailRoot.gameObject.SetActive(false);
    }

    public void Tick(float dt)
    {
      if (!_active || _step == null || _resolver == null) return;

      if (_playerTouchingBoard) return;
      if (_resumeCooldown > 0f)
      {
        _resumeCooldown -= dt;
        return;
      }

      Camera cam = _resolver.MainCamera;
      if (cam == null) return;

      UpdateOrderBadges(cam);

      if (_hasTapDemo)
      {
        TickTargetTapDemo(dt, cam);
        return;
      }

      if (!_hasPathDemo || _step.demo == null) return;
      if (!_resolver.ResolveDemoWaypoints(_step.demo, _waypoints)) return;

      int segCount = _waypoints.Count - 1;
      if (segCount <= 0) return;

      if (_trailRoot != null && !_trailRoot.gameObject.activeSelf) _trailRoot.gameObject.SetActive(true);
      if (_handRt != null && !_handRt.gameObject.activeSelf && _handImg != null && _handImg.sprite != null)
      {
        _handRt.gameObject.SetActive(true);
      }

      float moveDur = segCount * SegmentDurationSec;
      float totalDur = moveDur + TailPauseSec;

      _phase += dt;
      if (_phase >= totalDur)
      {
        if (!_firstLoopSent)
        {
          _firstLoopSent = true;
          OnFirstLoopCompleted?.Invoke();
        }
        if (!_step.demo.loop)
        {
          HidePointerAndDots();
          return;
        }
        _phase = Mathf.Repeat(_phase, totalDur);
      }

      UpdateScreenPolyline(cam);
      UpdateGlowingTrailDots(_phase / totalDur);
      UpdateMovingHand(_phase, moveDur, totalDur, segCount);
    }

    private void TickTargetTapDemo(float dt, Camera cam)
    {
      if (_handRt == null) return;

      Vector3 screenPos;
      if (_tapUiTarget != null && _tapUiTarget.gameObject.activeInHierarchy)
      {
        screenPos = _tapUiTarget.position;
      }
      else if (_resolver.TryResolveTapWorldPoint(_step.target, out Vector3 wp))
      {
        screenPos = cam.WorldToScreenPoint(wp);
        screenPos.z = 0f;
      }
      else
      {
        HidePointerAndDots();
        return;
      }

      if (!_handRt.gameObject.activeSelf && _handImg != null && _handImg.sprite != null)
      {
        _handRt.gameObject.SetActive(true);
      }

      _phase += dt;
      float cycle = Mathf.Repeat(_phase, TapCycleSec) / TapCycleSec;
      if (_phase >= TapCycleSec && !_firstLoopSent)
      {
        _firstLoopSent = true;
        OnFirstLoopCompleted?.Invoke();
      }

      float press = 0.5f - 0.5f * Mathf.Cos(cycle * Mathf.PI * 2f);
      _handRt.position = screenPos + new Vector3(14f, 22f - 18f * press, 0f);
      _handRt.localScale = Vector3.one * Mathf.Lerp(1.06f, 0.86f, press);
      if (_handGroup != null) _handGroup.alpha = 0.96f;

      if (_rippleRt != null && _rippleImg != null)
      {
        _rippleRt.gameObject.SetActive(true);
        _rippleRt.position = screenPos;
        _rippleRt.localScale = Vector3.one * Mathf.Lerp(0.70f, 1.55f, cycle);
        _rippleImg.color = new Color(1.00f, 0.88f, 0.36f, (1f - cycle) * 0.72f);
      }
    }

    private void UpdateScreenPolyline(Camera cam)
    {
      _screenPts.Clear();
      _cumLengths.Clear();
      float accum = 0f;
      for (int i = 0; i < _waypoints.Count; i++)
      {
        Vector3 sp = cam.WorldToScreenPoint(_waypoints[i]);
        sp.z = 0f;
        if (i > 0)
        {
          accum += Vector3.Distance(_screenPts[i - 1], sp);
        }
        _screenPts.Add(sp);
        _cumLengths.Add(accum);
      }
    }

    private void UpdateGlowingTrailDots(float normalizedCycle)
    {
      float totalLen = _cumLengths.Count > 0 ? _cumLengths[_cumLengths.Count - 1] : 0f;
      if (totalLen < 2f || _screenPts.Count < 2)
      {
        for (int i = 0; i < _trailDotRts.Count; i++)
        {
          if (_trailDotRts[i] != null) _trailDotRts[i].gameObject.SetActive(false);
        }
        return;
      }

      for (int i = 0; i < _trailDotRts.Count; i++)
      {
        RectTransform dotRt = _trailDotRts[i];
        Image dotImg = _trailDotImgs[i];
        if (dotRt == null || dotImg == null) continue;

        float frac = (i + 0.5f) / TrailDotCount;
        dotRt.gameObject.SetActive(true);
        dotRt.position = SampleScreenPolylineAt(frac * totalLen);

        float distFromWave = Mathf.Abs(frac - normalizedCycle);
        distFromWave = Mathf.Min(distFromWave, 1f - distFromWave);
        float glow = Mathf.Clamp01(1f - distFromWave * 4.2f);
        dotRt.localScale = Vector3.one * Mathf.Lerp(0.75f, 1.28f, glow);
        dotImg.color = Color.Lerp(
          new Color(0.70f, 0.99f, 0.96f, 0.34f),
          new Color(1.00f, 0.90f, 0.40f, 0.92f),
          glow);
      }
    }

    private Vector3 SampleScreenPolylineAt(float targetDist)
    {
      for (int i = 1; i < _cumLengths.Count; i++)
      {
        if (targetDist <= _cumLengths[i] || i == _cumLengths.Count - 1)
        {
          float segStart = _cumLengths[i - 1];
          float segLen = Mathf.Max(0.001f, _cumLengths[i] - segStart);
          float t = Mathf.Clamp01((targetDist - segStart) / segLen);
          return Vector3.Lerp(_screenPts[i - 1], _screenPts[i], t);
        }
      }
      return _screenPts[0];
    }

    private void UpdateMovingHand(float phase, float moveDur, float totalDur, int segCount)
    {
      if (_handRt == null || _handGroup == null) return;

      if (phase <= moveDur)
      {
        float segFloat = phase / SegmentDurationSec;
        int idx = Mathf.Min(Mathf.FloorToInt(segFloat), segCount - 1);
        float localT = Mathf.Clamp01(segFloat - idx);
        float eased = Mathf.SmoothStep(0f, 1f, localT);

        Vector3 pos = Vector3.Lerp(_screenPts[idx], _screenPts[idx + 1], eased);
        _handRt.position = pos;

        float fadeIn = Mathf.Clamp01(phase / 0.14f);
        _handGroup.alpha = fadeIn;
        _handRt.localScale = Vector3.one * 0.92f;

        if (_rippleRt != null && _rippleImg != null)
        {
          _rippleRt.gameObject.SetActive(true);
          _rippleRt.position = pos;
          float pulse = 0.5f + 0.5f * Mathf.Sin(phase * 7f);
          _rippleRt.localScale = Vector3.one * Mathf.Lerp(0.78f, 1.05f, pulse);
          _rippleImg.color = new Color(0.78f, 1.00f, 0.98f, fadeIn * 0.55f);
        }
      }
      else
      {
        float tailT = Mathf.Clamp01((phase - moveDur) / (totalDur - moveDur));
        Vector3 endPos = _screenPts[_screenPts.Count - 1];
        _handRt.position = endPos + new Vector3(10f * tailT, 14f * tailT, 0f);
        _handGroup.alpha = 1f - tailT;
        _handRt.localScale = Vector3.one * Mathf.Lerp(0.92f, 1.06f, tailT);

        if (_rippleRt != null && _rippleImg != null)
        {
          _rippleRt.gameObject.SetActive(true);
          _rippleRt.position = endPos;
          _rippleRt.localScale = Vector3.one * Mathf.Lerp(0.95f, 1.45f, tailT);
          _rippleImg.color = new Color(1.00f, 0.90f, 0.40f, (1f - tailT) * 0.65f);
        }
      }
    }

    private void UpdateOrderBadges(Camera cam)
    {
      if (_orderBadgesRoot == null || !_orderBadgesRoot.gameObject.activeSelf || _board == null) return;

      for (int i = 0; i < _orderBadgeRts.Count; i++)
      {
        int boatN = _orderBadgeBoatNs[i];
        RectTransform rt = _orderBadgeRts[i];
        if (rt == null) continue;

        if (_board.TryGetBoatTransform(boatN, out Transform tr) && tr != null)
        {
          Vector3 sp = cam.WorldToScreenPoint(tr.position + Vector3.up * 0.65f);
          rt.gameObject.SetActive(true);
          rt.position = sp + new Vector3(26f, 26f, 0f);
        }
        else
        {
          rt.gameObject.SetActive(false);
        }
      }
    }

    private void BuildTrailDotsPool()
    {
      if (_overlayRoot == null) return;

      var rootGo = new GameObject("Tutorial_GuideDots", typeof(RectTransform));
      rootGo.layer = 5;
      rootGo.transform.SetParent(_overlayRoot, false);
      _trailRoot = rootGo.GetComponent<RectTransform>();
      _trailRoot.anchorMin = Vector2.zero;
      _trailRoot.anchorMax = Vector2.one;
      _trailRoot.offsetMin = Vector2.zero;
      _trailRoot.offsetMax = Vector2.zero;

      for (int i = 0; i < TrailDotCount; i++)
      {
        var dotGo = new GameObject($"GuideDot_{i}", typeof(RectTransform));
        dotGo.layer = 5;
        dotGo.transform.SetParent(_trailRoot, false);

        var img = dotGo.AddComponent<Image>();
        img.sprite = ProceduralUiSprites.SoftDisc;
        img.raycastTarget = false;

        var rt = img.rectTransform;
        rt.sizeDelta = new Vector2(22f, 22f);

        _trailDotRts.Add(rt);
        _trailDotImgs.Add(img);
      }

      rootGo.SetActive(false);
    }

    private void BuildTouchRipple()
    {
      if (_overlayRoot == null) return;

      var rippleGo = new GameObject("Tutorial_TouchRipple", typeof(RectTransform));
      rippleGo.layer = 5;
      rippleGo.transform.SetParent(_overlayRoot, false);

      _rippleImg = rippleGo.AddComponent<Image>();
      _rippleImg.sprite = ProceduralUiSprites.SoftRing;
      _rippleImg.raycastTarget = false;

      _rippleRt = _rippleImg.rectTransform;
      _rippleRt.sizeDelta = new Vector2(82f, 82f);
      rippleGo.SetActive(false);
    }

    private void BuildHandVisual(Sprite handSprite)
    {
      if (_overlayRoot == null || handSprite == null) return;

      var handGo = new GameObject("Tutorial_DemoHand", typeof(RectTransform));
      handGo.layer = 5;
      handGo.transform.SetParent(_overlayRoot, false);

      _handImg = handGo.AddComponent<Image>();
      _handImg.sprite = handSprite;
      _handImg.preserveAspect = true;
      _handImg.raycastTarget = false;

      _handGroup = handGo.AddComponent<CanvasGroup>();
      _handGroup.blocksRaycasts = false;
      _handGroup.interactable = false;

      _handRt = _handImg.rectTransform;
      _handRt.pivot = new Vector2(0.35f, 0.93f);
      _handRt.sizeDelta = new Vector2(114f, 114f);
      handGo.SetActive(false);
    }

    private void BuildOrderBadgesPool(TMP_FontAsset font)
    {
      if (_overlayRoot == null) return;

      var rootGo = new GameObject("Tutorial_OrderBadges", typeof(RectTransform));
      rootGo.layer = 5;
      rootGo.transform.SetParent(_overlayRoot, false);
      _orderBadgesRoot = rootGo.GetComponent<RectTransform>();
      _orderBadgesRoot.anchorMin = Vector2.zero;
      _orderBadgesRoot.anchorMax = Vector2.one;
      _orderBadgesRoot.offsetMin = Vector2.zero;
      _orderBadgesRoot.offsetMax = Vector2.zero;

      Color[] bgColors =
      {
        new Color(0.84f, 0.24f, 0.18f, 0.95f),
        new Color(0.91f, 0.67f, 0.14f, 0.95f),
        new Color(0.16f, 0.56f, 0.80f, 0.95f)
      };

      for (int i = 1; i <= 3; i++)
      {
        var badgeGo = new GameObject($"OrderBadge_{i}", typeof(RectTransform));
        badgeGo.layer = 5;
        badgeGo.transform.SetParent(_orderBadgesRoot, false);

        var rt = badgeGo.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(52f, 52f);

        var bg = badgeGo.AddComponent<Image>();
        bg.color = bgColors[i - 1];
        bg.raycastTarget = false;

        var outline = badgeGo.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.95f, 0.78f, 1f);
        outline.effectDistance = new Vector2(3f, -3f);

        var txtGo = new GameObject("Label", typeof(RectTransform));
        txtGo.layer = 5;
        txtGo.transform.SetParent(badgeGo.transform, false);
        var txtRt = txtGo.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        var tmp = txtGo.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = i.ToString();
        tmp.fontSize = 28f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;

        _orderBadgeRts.Add(rt);
        _orderBadgeBoatNs.Add(i);
      }

      rootGo.SetActive(false);
    }
  }
}
