using System.Collections;
using GheGame.Contracts.Audio;
using GheGame.Contracts.Gameplay;
using GheGame.Contracts.Localization;
using GheGame.Game.Gameplay;
using GheGame.Game.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Manages Chapter Victory popup visibility, responsive scaling, localization,
  /// and sequential star celebration animations for GameplayHUDController.
  /// </summary>
  public sealed class VictoryPopupController
  {
    private readonly MonoBehaviour _coroutineHost;
    private readonly GameObject _panelVictory;
    private readonly RectTransform _boxVictory;
    private readonly Image[] _victoryStars;
    private readonly TMP_Text _txtVictoryRibbon;
    private readonly TMP_Text _txtVictoryBody;
    private readonly Button _btnNextChapter;
    private readonly TMP_Text _txtVictoryReplayLabel;
    private readonly TMP_Text _txtVictoryMenuLabel;

    private ILevelProgressionService _progressionService;
    private ILocalizationService _locService;
    private IAudioService _audio;
    private Coroutine _victoryRoutine;

    public void InitializeServices(ILevelProgressionService progression, ILocalizationService localization, IAudioService audio)
    {
      _progressionService = progression;
      _locService = localization;
      _audio = audio;
    }
    private int _lastVictoryScreenW;
    private int _lastVictoryScreenH;

    public bool IsActive => _panelVictory != null && _panelVictory.activeSelf;

    public VictoryPopupController(
      MonoBehaviour coroutineHost,
      GameObject panelVictory,
      RectTransform boxVictory,
      Image[] victoryStars,
      TMP_Text txtVictoryRibbon,
      TMP_Text txtVictoryBody,
      Button btnNextChapter,
      TMP_Text txtVictoryReplayLabel,
      TMP_Text txtVictoryMenuLabel)
    {
      _coroutineHost = coroutineHost;
      _panelVictory = panelVictory;
      _boxVictory = boxVictory;
      _victoryStars = victoryStars;
      _txtVictoryRibbon = txtVictoryRibbon;
      _txtVictoryBody = txtVictoryBody;
      _btnNextChapter = btnNextChapter;
      _txtVictoryReplayLabel = txtVictoryReplayLabel;
      _txtVictoryMenuLabel = txtVictoryMenuLabel;
    }

    public void Hide()
    {
      if (_victoryRoutine != null && _coroutineHost != null)
      {
        _coroutineHost.StopCoroutine(_victoryRoutine);
        _victoryRoutine = null;
      }
      if (_panelVictory != null) _panelVictory.SetActive(false);
    }

    public void Show()
    {
      if (_panelVictory == null) return;
      if (_victoryRoutine != null && _coroutineHost != null)
      {
        _coroutineHost.StopCoroutine(_victoryRoutine);
        _victoryRoutine = null;
      }

      _panelVictory.SetActive(true);
      ApplyLocalization();
      FitBox();
      if (_coroutineHost != null && _coroutineHost.gameObject.activeInHierarchy)
      {
        _victoryRoutine = _coroutineHost.StartCoroutine(PlayChapterVictoryRoutine());
      }
    }

    public void HandleScreenSizeChanged()
    {
      if (IsActive && (Screen.width != _lastVictoryScreenW || Screen.height != _lastVictoryScreenH))
      {
        FitBox();
      }
    }

    public void RefreshLocalizationIfOpen()
    {
      if (IsActive)
      {
        ApplyLocalization();
      }
    }

    private void FitBox()
    {
      _lastVictoryScreenW = Screen.width;
      _lastVictoryScreenH = Screen.height;
      if (_boxVictory == null || _panelVictory == null) return;
      if (_panelVictory.transform is RectTransform pRt && pRt.rect.width > 1f && pRt.rect.height > 1f)
      {
        float baseW = Mathf.Max(200f, _boxVictory.sizeDelta.x);
        float baseH = Mathf.Max(200f, _boxVictory.sizeDelta.y);
        float fit = Mathf.Clamp(Mathf.Min((pRt.rect.width - 60f) / baseW, (pRt.rect.height - 140f) / baseH), 0.60f, 1.05f);
        _boxVictory.localScale = Vector3.one * fit;
      }
    }

    private void ApplyLocalization()
    {
      int chapter = _progressionService != null ? _progressionService.CurrentChapter : 1;
      int chapterCount = _progressionService != null ? _progressionService.GetChapterLevelCount(chapter) : 0;
      string chapterTitle = _locService != null
        ? _locService.Get(chapter == 1 ? LocKey.Chapter1Tab : LocKey.Chapter2Tab)
        : (chapter == 1 ? LocKey.Chapter1Tab : LocKey.Chapter2Tab);
      bool hasNextChapter = _progressionService != null && _progressionService.TryGetNextChapterFirstIndex(out _);

      _locService?.Apply(_txtVictoryRibbon, LocKey.VictoryRibbon);
      _locService?.ApplyFormat(_txtVictoryBody, LocKey.VictoryChapterBody, chapterCount, chapterTitle);
      if (_btnNextChapter != null) _btnNextChapter.gameObject.SetActive(hasNextChapter);
      _locService?.Apply(_txtVictoryReplayLabel, LocKey.VictoryNextChapter);
      _locService?.Apply(_txtVictoryMenuLabel, LocKey.VictoryMenu);
    }

    private IEnumerator PlayChapterVictoryRoutine()
    {
      if (_victoryStars != null)
      {
        for (int i = 0; i < _victoryStars.Length; i++)
        {
          if (_victoryStars[i] != null) _victoryStars[i].transform.localScale = Vector3.zero;
        }
      }

      if (_boxVictory != null)
      {
        float dur = 0.28f;
        float t = 0f;
        while (t < dur)
        {
          t += Time.unscaledDeltaTime;
          float k = Mathf.Clamp01(t / dur);
          float back = 1f + 2.4f * Mathf.Pow(k - 1f, 3f) + 1.4f * Mathf.Pow(k - 1f, 2f);
          _boxVictory.localScale = Vector3.one * Mathf.LerpUnclamped(0.70f, 1f, back);
          yield return null;
        }
        _boxVictory.localScale = Vector3.one;
      }

      if (_victoryStars != null)
      {
        for (int i = 0; i < _victoryStars.Length; i++)
        {
          if (_victoryStars[i] != null)
          {
            _audio?.PlayDock();
            HapticFeedback.LightTap();
            _coroutineHost?.StartCoroutine(PopStarRoutine(_victoryStars[i].transform));
            float waitStar = 0.15f;
            while (waitStar > 0f)
            {
              waitStar -= Time.unscaledDeltaTime;
              yield return null;
            }
          }
        }
      }

      _victoryRoutine = null;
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
  }
}
