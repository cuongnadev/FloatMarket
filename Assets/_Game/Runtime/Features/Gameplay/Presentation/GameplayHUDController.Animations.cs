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
  public partial class GameplayHUDController : MonoBehaviour
  {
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

    private void ShowWinCoinBannerAndBurst(Economy.LevelCoinRewardResult coins, HudWinFeedback feedback)
    {
      if (txtWinCoinAmount != null)
      {
        txtWinCoinAmount.text = feedback.CoinAmountText;
      }

      if (txtWinCoinSub != null)
      {
        txtWinCoinSub.text = feedback.CoinSubText;
      }

      int endBal = _economyService != null ? _economyService.Coins : coins.TotalCoins;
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

      ICoinFlyVfxView fly = CoinFlyView;
      if (fly != null && winWalletPillRt != null)
      {
        fly.PlayCoinBurst(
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
      CoinFlyView?.StopAndReset();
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

  }
}
