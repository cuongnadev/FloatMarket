using System;
using System.Collections;
using GheGame.Contracts.Audio;
using GheGame.Contracts.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Pooled UI coin-burst and quadratic-Bezier fly-to-wallet celebration controller.
  /// All coin sprites, arrival glow, and floating "+Coins" label are pre-authored in
  /// CoinFly_Overlay.prefab so playback produces zero runtime GameObject/GC allocations.
  /// </summary>
  public sealed class CoinFlyVFX : MonoBehaviour, ICoinFlyVfxView
  {
    private IAudioService _audio;

    public void InitializeServices(IAudioService audio)
    {
      _audio = audio;
    }
    private const int MaxCoins = 16;

    [Header("Pre-authored Pool & Feedback Elements")]
    [SerializeField] private RectTransform[] coinPool = new RectTransform[0];
    [SerializeField] private RectTransform arrivalGlowRt;
    [SerializeField] private Image arrivalGlowImg;
    [SerializeField] private RectTransform floatingGainRt;
    [SerializeField] private TMP_Text txtFloatingGain;

    private readonly Vector2[] _scatterPos = new Vector2[MaxCoins];
    private readonly Vector2[] _bezierCtrl = new Vector2[MaxCoins];
    private readonly float[] _flyStartDelay = new float[MaxCoins];
    private readonly bool[] _arrived = new bool[MaxCoins];
    private readonly char[] _textBuf = new char[24];

    private RectTransform _selfRt;
    private Canvas _rootCanvas;
    private Coroutine _burstRoutine;
    private RectTransform _activeTargetRt;
    private TMP_Text _activeBalanceTxt;
    private int _finalBalance;
    private Action _onComplete;

    private void Awake()
    {
      _selfRt = transform as RectTransform;
      Canvas parentCanvas = transform.parent != null ? transform.parent.GetComponentInParent<Canvas>() : null;
      _rootCanvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
      if (!TryGetComponent<Canvas>(out Canvas nested))
      {
        nested = gameObject.AddComponent<Canvas>();
        nested.overrideSorting = true;
        nested.sortingOrder = (_rootCanvas != null ? _rootCanvas.sortingOrder : 0) + 50;
      }
      HidePoolImmediate();
    }

    private void OnDisable()
    {
      if (_burstRoutine != null)
      {
        StopCoroutine(_burstRoutine);
        _burstRoutine = null;
        FinalizeActiveState();
      }
      HidePoolImmediate();
    }

    /// <summary>
    /// Launches a pooled coin burst from screen space into targetRt while rolling targetBalanceText.
    /// </summary>
    public void PlayCoinBurst(
      Vector3 sourceScreenPos,
      RectTransform targetRt,
      int coinsAdded,
      int startBalance,
      int endBalance,
      TMP_Text targetBalanceText = null,
      Action onComplete = null,
      float audioVolumeScale = 1f,
      bool playFinalRewardChime = true,
      float paceScale = 1f)
    {
      if (_selfRt == null) _selfRt = transform as RectTransform;
      if (_rootCanvas == null)
      {
        Canvas parentCanvas = transform.parent != null ? transform.parent.GetComponentInParent<Canvas>() : null;
        _rootCanvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
      }

      if (_burstRoutine != null)
      {
        StopCoroutine(_burstRoutine);
        _burstRoutine = null;
        FinalizeActiveState();
      }

      _activeTargetRt = targetRt;
      _activeBalanceTxt = targetBalanceText;
      _finalBalance = endBalance;
      _onComplete = onComplete;

      if (coinsAdded <= 0 || targetRt == null || coinPool == null || coinPool.Length == 0 || !gameObject.activeInHierarchy)
      {
        SetGroupedIntText(_activeBalanceTxt, endBalance);
        HidePoolImmediate();
        Action cb = _onComplete;
        _onComplete = null;
        cb?.Invoke();
        return;
      }

      Camera uiCam = _rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
        ? _rootCanvas.worldCamera
        : null;

      Vector2 startScreen = new Vector2(sourceScreenPos.x, sourceScreenPos.y);
      RectTransformUtility.ScreenPointToLocalPointInRectangle(_selfRt, startScreen, uiCam, out Vector2 originLocal);

      Vector2 targetScreen = RectTransformUtility.WorldToScreenPoint(uiCam, targetRt.position);
      RectTransformUtility.ScreenPointToLocalPointInRectangle(_selfRt, targetScreen, uiCam, out Vector2 targetLocal);

      float clampedPace = Mathf.Clamp(paceScale, 0.75f, 2f);
      int activeCount = Mathf.Clamp(6 + coinsAdded / 25, 8, Mathf.Min(coinPool.Length, MaxCoins));
      for (int i = 0; i < coinPool.Length; i++)
      {
        RectTransform c = coinPool[i];
        if (c == null) continue;
        bool use = i < activeCount;
        c.gameObject.SetActive(use);
        if (!use) continue;

        float angle = (i / (float)activeCount) * Mathf.PI * 2f + ((i % 2 == 0) ? 0.2f : -0.15f);
        float radius = 68f + (i % 3) * 28f;
        Vector2 scatter = originLocal + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * 0.85f);
        _scatterPos[i] = scatter;

        // Curve midpoint bows cleanly outward/upward for juicy arc
        Vector2 mid = Vector2.Lerp(scatter, targetLocal, 0.45f);
        Vector2 dir = (targetLocal - scatter);
        Vector2 perp = dir.sqrMagnitude > 1f ? new Vector2(-dir.y, dir.x).normalized : Vector2.up;
        float arcSign = (i % 2 == 0) ? 1f : -1f;
        _bezierCtrl[i] = mid + perp * (arcSign * 95f) + new Vector2(0f, 55f);
        _flyStartDelay[i] = i * (0.055f * clampedPace);
        _arrived[i] = false;

        c.anchoredPosition = originLocal;
        c.localScale = Vector3.zero;
        c.localRotation = Quaternion.identity;
      }

      if (floatingGainRt != null && txtFloatingGain != null)
      {
        floatingGainRt.gameObject.SetActive(true);
        floatingGainRt.anchoredPosition = originLocal + new Vector2(0f, 26f);
        floatingGainRt.localScale = Vector3.one * 0.7f;
        SetPrefixedIntText(txtFloatingGain, '+', coinsAdded);
        Color gc = txtFloatingGain.color;
        gc.a = 1f;
        txtFloatingGain.color = gc;
      }

      if (arrivalGlowRt != null)
      {
        arrivalGlowRt.gameObject.SetActive(false);
        arrivalGlowRt.anchoredPosition = targetLocal;
      }

      SetGroupedIntText(_activeBalanceTxt, startBalance);

      _burstRoutine = StartCoroutine(AnimateBurstRoutine(originLocal, targetLocal, activeCount, startBalance, endBalance, audioVolumeScale, playFinalRewardChime, clampedPace));
    }

    /// <summary>
    /// Immediately cancels any running animation and hides pooled coins.
    /// </summary>
    public void StopAndReset()
    {
      if (_burstRoutine != null)
      {
        StopCoroutine(_burstRoutine);
        _burstRoutine = null;
      }
      _onComplete = null;
      if (_activeTargetRt != null) _activeTargetRt.localScale = Vector3.one;
      _activeTargetRt = null;
      _activeBalanceTxt = null;
      HidePoolImmediate();
    }

    private IEnumerator AnimateBurstRoutine(
      Vector2 originLocal,
      Vector2 targetLocal,
      int activeCount,
      int startBalance,
      int endBalance,
      float audioVolumeScale,
      bool playFinalRewardChime,
      float paceScale)
    {
      float scatterDur = 0.24f * paceScale;
      float flyDur = 0.50f * paceScale;
      float floatLabelDur = 0.95f * paceScale;
      float minTickGap = 0.115f * paceScale;
      float lastArrivalTime = scatterDur + _flyStartDelay[activeCount - 1] + flyDur;
      float totalDur = Mathf.Max(lastArrivalTime + 0.16f, floatLabelDur);

      int arrivedCount = 0;
      float lastTickElapsed = -10f;
      float glowTimer = 0f;
      float targetPulseTimer = 0f;
      float elapsed = 0f;

      while (elapsed < totalDur)
      {
        float dt = Time.unscaledDeltaTime;
        elapsed += dt;

        // Floating "+Coins" popup label
        if (floatingGainRt != null && floatingGainRt.gameObject.activeSelf && txtFloatingGain != null)
        {
          float ft = Mathf.Clamp01(elapsed / floatLabelDur);
          float ease = 1f - Mathf.Pow(1f - ft, 3f);
          floatingGainRt.anchoredPosition = originLocal + new Vector2(0f, 26f + 110f * ease);
          float pop = ft < 0.18f ? Mathf.Lerp(0.7f, 1.15f, ft / 0.18f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((ft - 0.18f) / 0.22f));
          floatingGainRt.localScale = Vector3.one * pop;
          Color c = txtFloatingGain.color;
          c.a = ft < 0.65f ? 1f : 1f - Mathf.Clamp01((ft - 0.65f) / 0.35f);
          txtFloatingGain.color = c;
          if (ft >= 1f) floatingGainRt.gameObject.SetActive(false);
        }

        // Phase 1 & Phase 2 for each active coin
        for (int i = 0; i < activeCount; i++)
        {
          RectTransform c = coinPool[i];
          if (c == null || _arrived[i]) continue;

          if (elapsed <= scatterDur)
          {
            float st = Mathf.Clamp01(elapsed / scatterDur);
            float easeOut = 1f - Mathf.Pow(1f - st, 3f);
            c.anchoredPosition = Vector2.Lerp(originLocal, _scatterPos[i], easeOut);
            float s = st < 0.6f ? Mathf.Lerp(0f, 1.12f, st / 0.6f) : Mathf.Lerp(1.12f, 0.96f, (st - 0.6f) / 0.4f);
            c.localScale = Vector3.one * s;
            c.localRotation = Quaternion.Euler(0f, 0f, (i - activeCount * 0.5f) * 12f * easeOut);
          }
          else
          {
            float flyElapsed = elapsed - scatterDur - _flyStartDelay[i];
            if (flyElapsed < 0f)
            {
              c.anchoredPosition = _scatterPos[i];
              c.localScale = Vector3.one * 0.96f;
              continue;
            }

            float ft = Mathf.Clamp01(flyElapsed / flyDur);
            float easeIn = ft * ft * (3f - 2f * ft);
            Vector2 p = QuadBezier(_scatterPos[i], _bezierCtrl[i], targetLocal, easeIn);
            c.anchoredPosition = p;
            c.localScale = Vector3.one * Mathf.Lerp(0.96f, 0.68f, ft);
            c.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 220f, easeIn));

            if (ft >= 1f)
            {
              _arrived[i] = true;
              c.gameObject.SetActive(false);
              arrivedCount++;

              targetPulseTimer = 0.14f;
              glowTimer = 0.18f;
              if (arrivalGlowRt != null)
              {
                arrivalGlowRt.gameObject.SetActive(true);
                arrivalGlowRt.anchoredPosition = targetLocal;
              }

              if (_activeBalanceTxt != null)
              {
                float balT = arrivedCount / (float)activeCount;
                int shown = Mathf.RoundToInt(Mathf.Lerp(startBalance, endBalance, balT));
                SetGroupedIntText(_activeBalanceTxt, shown);
              }

              if (audioVolumeScale > 0.001f && _audio != null)
              {
                if (_audio.IsCoinClipLongStinger)
                {
                  if (arrivedCount == 1 && playFinalRewardChime)
                  {
                    _audio.PlayCoinReward(audioVolumeScale);
                  }
                }
                else
                {
                  if (arrivedCount == activeCount)
                  {
                    if (playFinalRewardChime) _audio.PlayCoinReward(audioVolumeScale * 0.85f);
                    else _audio.PlayCoinTick(activeCount, activeCount, audioVolumeScale);
                  }
                  else if (arrivedCount == 1 || (elapsed - lastTickElapsed >= minTickGap))
                  {
                    lastTickElapsed = elapsed;
                    _audio.PlayCoinTick(arrivedCount, activeCount, audioVolumeScale);
                  }
                }
              }
            }
          }
        }

        // Target wallet pill punch on coin impacts
        if (_activeTargetRt != null)
        {
          if (targetPulseTimer > 0f)
          {
            targetPulseTimer = Mathf.Max(0f, targetPulseTimer - dt);
            float pt = targetPulseTimer / 0.14f;
            float s = 1f + Mathf.Sin(pt * Mathf.PI) * 0.16f;
            _activeTargetRt.localScale = Vector3.one * s;
          }
          else
          {
            _activeTargetRt.localScale = Vector3.one;
          }
        }

        // Target glow flash
        if (arrivalGlowRt != null && arrivalGlowImg != null && arrivalGlowRt.gameObject.activeSelf)
        {
          if (glowTimer > 0f)
          {
            glowTimer = Mathf.Max(0f, glowTimer - dt);
            float gt = 1f - (glowTimer / 0.18f);
            arrivalGlowRt.localScale = Vector3.one * Mathf.Lerp(0.75f, 1.35f, gt);
            Color gc = arrivalGlowImg.color;
            gc.a = (1f - gt) * 0.72f;
            arrivalGlowImg.color = gc;
          }
          else
          {
            arrivalGlowRt.gameObject.SetActive(false);
          }
        }

        yield return null;
      }

      _burstRoutine = null;
      HidePoolImmediate();
      FinalizeActiveState();
    }

    private void FinalizeActiveState()
    {
      if (_activeTargetRt != null) _activeTargetRt.localScale = Vector3.one;
      SetGroupedIntText(_activeBalanceTxt, _finalBalance);
      Action cb = _onComplete;
      _onComplete = null;
      _activeTargetRt = null;
      _activeBalanceTxt = null;
      cb?.Invoke();
    }

    private void SetGroupedIntText(TMP_Text target, int value)
    {
      if (target == null) return;
      int idx = _textBuf.Length;
      bool neg = value < 0;
      uint u = neg ? (uint)(-(long)value) : (uint)value;
      int digitCount = 0;

      do
      {
        if (digitCount > 0 && (digitCount % 3) == 0)
        {
          _textBuf[--idx] = ',';
        }
        _textBuf[--idx] = (char)('0' + (u % 10u));
        u /= 10u;
        digitCount++;
      } while (u > 0u);

      if (neg) _textBuf[--idx] = '-';
      target.SetText(_textBuf, idx, _textBuf.Length - idx);
    }

    private void SetPrefixedIntText(TMP_Text target, char prefix, int value)
    {
      if (target == null) return;
      int idx = _textBuf.Length;
      uint u = value < 0 ? (uint)(-(long)value) : (uint)value;
      do
      {
        _textBuf[--idx] = (char)('0' + (u % 10u));
        u /= 10u;
      } while (u > 0u);

      if (value < 0) _textBuf[--idx] = '-';
      else _textBuf[--idx] = prefix;
      target.SetText(_textBuf, idx, _textBuf.Length - idx);
    }

    private void HidePoolImmediate()
    {
      if (coinPool != null)
      {
        for (int i = 0; i < coinPool.Length; i++)
        {
          if (coinPool[i] != null) coinPool[i].gameObject.SetActive(false);
        }
      }
      if (arrivalGlowRt != null) arrivalGlowRt.gameObject.SetActive(false);
      if (floatingGainRt != null) floatingGainRt.gameObject.SetActive(false);
    }

    private static Vector2 QuadBezier(Vector2 a, Vector2 b, Vector2 c, float t)
    {
      float u = 1f - t;
      return (u * u) * a + (2f * u * t) * b + (t * t) * c;
    }
  }
}
