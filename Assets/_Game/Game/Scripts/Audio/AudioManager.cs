using System;
using System.Collections;
using UnityEngine;

namespace GheGame.Game.Audio
{
  /// <summary>
  /// Hệ thống âm thanh trung tâm (DontDestroyOnLoad):
  /// - Nạp toàn bộ Nhạc nền (Streaming) &amp; SFX (Preload) từ AudioLibrary (Assets/Audio/Music &amp; SFX).
  /// - Hỗ trợ Crossfade mượt mà 0.5–1.0s giữa các bài nhạc (dùng cho Radio GTA) và Pause/Resume đúng vị trí.
  /// - Kết nối chặt chẽ với RadioService để lưu trạng thái phát nhạc xuyên suốt mọi Scene/Màn chơi.
  /// </summary>
  public sealed class AudioManager : MonoBehaviour
  {
    private const string PrefKeyBgmVol = "FloatMarket_BgmVolume";
    private const string PrefKeySfxVol = "FloatMarket_SfxVolume";
    private const float BaseBgmGain = 0.36f;
    private const float BaseSfxGain = 0.90f;

    private static AudioManager _instance;

    public static float BgmVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeyBgmVol, 0.8f));
    public static float SfxVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeySfxVol, 1.0f));
    public static bool IsMuted => BgmVolume <= 0.001f && SfxVolume <= 0.001f;
    public static bool IsMusicPaused => _instance != null && _instance._isPaused;
    public static bool IsMusicPlaying =>
      _instance != null &&
      _instance._activeBgm != null &&
      _instance._activeBgm.clip != null &&
      _instance._activeBgm.isPlaying &&
      !_instance._isPaused &&
      BgmVolume > 0.001f;

    public static AudioClip CurrentMusicClip =>
      _instance != null && _instance._activeBgm != null ? _instance._activeBgm.clip : null;

    public static event Action<float> OnBgmVolumeChanged;
    public static event Action OnPlaybackStateChanged;

    private AudioSource _bgmA;
    private AudioSource _bgmB;
    private AudioSource _activeBgm;
    private AudioSource _sfxSource;
    private AudioSource _tideSfxSource;
    private AudioLibrary _library;

    private AudioClip _sfxClick;
    private AudioClip _sfxPlace;
    private AudioClip _sfxErase;
    private AudioClip _sfxBudgetEmpty;
    private AudioClip _sfxAnchorDrop;
    private AudioClip _sfxDock;
    private AudioClip _sfxVictory;
    private AudioClip _sfxFail;
    private AudioClip _sfxCloudWhoosh;
    private AudioClip _sfxTideHigh;
    private AudioClip _sfxTideLow;

    private Coroutine _crossfadeRoutine;
    private float _activeFadeFactor = 1f;
    private float _duckFactor = 1f;
    private float _tideCurrentGain = 0.32f;
    private float _lastTideSfxTime = -10f;
    private bool _isPaused;

    private bool _pickerWasPlaying;
    private AudioClip _pickerSavedClip;
    private float _pickerSavedTime;
    private Coroutine _pickerResumeVerifyRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
      _ = Instance;
    }

    internal static AudioManager Instance
    {
      get
      {
        if (_instance == null)
        {
          var go = new GameObject("AudioManager_System");
          DontDestroyOnLoad(go);
          _instance = go.AddComponent<AudioManager>();
          _instance.Init();
        }
        return _instance;
      }
    }

    private void Init()
    {
      _bgmA = CreateMusicSource("Bgm_A");
      _bgmB = CreateMusicSource("Bgm_B");
      _activeBgm = _bgmA;

      _sfxSource = gameObject.AddComponent<AudioSource>();
      _sfxSource.loop = false;
      _sfxSource.playOnAwake = false;

      _tideSfxSource = gameObject.AddComponent<AudioSource>();
      _tideSfxSource.loop = false;
      _tideSfxSource.playOnAwake = false;
      _tideSfxSource.priority = 160;

      _library = Resources.Load<AudioLibrary>("AudioLibrary");

      _sfxClick = ResolveSfx(_library != null ? _library.sfxClick : null, "sfx_click");
      _sfxPlace = ResolveSfx(_library != null ? _library.sfxPlace : null, "sfx_place");
      _sfxErase = ResolveSfx(_library != null ? _library.sfxErase : null, "sfx_erase");
      _sfxBudgetEmpty = ResolveSfx(_library != null ? _library.sfxBudgetEmpty : null, "sfx_empty");
      _sfxAnchorDrop = ResolveSfx(_library != null ? _library.sfxAnchorDrop : null, "sfx_anchor");
      _sfxDock = ResolveSfx(_library != null ? _library.sfxDock : null, "sfx_dock");
      _sfxVictory = ResolveSfx(_library != null ? _library.sfxVictory : null, "sfx_victory");
      _sfxFail = ResolveSfx(_library != null ? _library.sfxFail : null, "sfx_fail");
      _sfxCloudWhoosh = ResolveSfx(_library != null ? _library.sfxCloudWhoosh : null, "sfx_cloud");
      _sfxTideHigh = ResolveSfx(_library != null ? _library.sfxTideHigh : null, "sfx_tide_high");
      _sfxTideLow = ResolveSfx(_library != null ? _library.sfxTideLow : null, "sfx_tide_low");

      ApplyVolumes();
      RadioService.Initialize(this, _library);
    }

    private AudioSource CreateMusicSource(string srcName)
    {
      AudioSource src = gameObject.AddComponent<AudioSource>();
      src.loop = true;
      src.playOnAwake = false;
      src.spatialBlend = 0f;
      return src;
    }

    private static AudioClip ResolveSfx(AudioClip libraryClip, string fallbackResourceName)
    {
      if (libraryClip != null) return libraryClip;
      return Resources.Load<AudioClip>("Audio/" + fallbackResourceName);
    }

    private void OnApplicationPause(bool pauseStatus)
    {
      // Đồng bộ trạng thái AudioSource nếu hệ điều hành đưa app ra nền
      if (_isPaused) return;
      if (pauseStatus)
      {
        if (_bgmA != null && _bgmA.isPlaying) _bgmA.Pause();
        if (_bgmB != null && _bgmB.isPlaying) _bgmB.Pause();
      }
      else
      {
        if (_activeBgm != null && _activeBgm.clip != null && !_activeBgm.isPlaying)
        {
          _activeBgm.UnPause();
        }
      }
    }

    // ==================== API NHẠC NỀN, CROSSFADE & PAUSE ====================

    public static void PlayMusicImmediate(AudioClip clip)
    {
      AudioManager mgr = Instance;
      if (mgr._crossfadeRoutine != null)
      {
        mgr.StopCoroutine(mgr._crossfadeRoutine);
        mgr._crossfadeRoutine = null;
      }

      AudioSource prev = mgr._activeBgm == mgr._bgmA ? mgr._bgmB : mgr._bgmA;
      if (prev != null)
      {
        prev.Stop();
        prev.clip = null;
      }

      mgr._activeBgm.clip = clip;
      mgr._activeFadeFactor = 1f;
      mgr.ApplyVolumes();

      if (clip != null)
      {
        mgr._activeBgm.time = 0f;
        mgr._activeBgm.Play();
        if (mgr._isPaused) mgr._activeBgm.Pause();
      }
      else
      {
        mgr._activeBgm.Stop();
      }

      OnPlaybackStateChanged?.Invoke();
    }

    public static void CrossfadeMusic(AudioClip nextClip, float duration = 0.75f, Action onOldClipFinished = null)
    {
      AudioManager mgr = Instance;
      if (mgr._activeBgm != null && mgr._activeBgm.clip == nextClip && nextClip != null)
      {
        if (!mgr._activeBgm.isPlaying && !mgr._isPaused) mgr._activeBgm.Play();
        onOldClipFinished?.Invoke();
        OnPlaybackStateChanged?.Invoke();
        return;
      }

      if (mgr._crossfadeRoutine != null)
      {
        mgr.StopCoroutine(mgr._crossfadeRoutine);
        mgr._crossfadeRoutine = null;
      }

      if (mgr._activeBgm == null || mgr._activeBgm.clip == null || duration <= 0.05f)
      {
        PlayMusicImmediate(nextClip);
        onOldClipFinished?.Invoke();
        return;
      }

      mgr._crossfadeRoutine = mgr.StartCoroutine(mgr.CrossfadeRoutine(nextClip, Mathf.Clamp(duration, 0.25f, 2.0f), onOldClipFinished));
    }

    public static void StopMusic()
    {
      PlayMusicImmediate(null);
    }

    /// <summary>
    /// Tạm dừng hoặc tiếp tục phát nhạc đúng tại vị trí đang dừng (không phát lại từ đầu).
    /// </summary>
    public static void SetMusicPaused(bool paused)
    {
      AudioManager mgr = Instance;
      if (mgr._isPaused == paused) return;
      mgr._isPaused = paused;

      if (paused)
      {
        if (mgr._bgmA != null && mgr._bgmA.isPlaying) mgr._bgmA.Pause();
        if (mgr._bgmB != null && mgr._bgmB.isPlaying) mgr._bgmB.Pause();
      }
      else
      {
        if (mgr._activeBgm != null && mgr._activeBgm.clip != null)
        {
          if (mgr._activeBgm.time > 0.001f) mgr._activeBgm.UnPause();
          else mgr._activeBgm.Play();
        }
      }

      OnPlaybackStateChanged?.Invoke();
    }

    /// <summary>
    /// Tạm dừng nhạc an toàn trong lúc mở hộp thoại chọn file của hệ điều hành, ghi nhớ clip &amp; thời điểm.
    /// </summary>
    public static void BeginExternalFilePicker()
    {
      AudioManager mgr = Instance;
      if (mgr._pickerResumeVerifyRoutine != null)
      {
        mgr.StopCoroutine(mgr._pickerResumeVerifyRoutine);
        mgr._pickerResumeVerifyRoutine = null;
      }

      bool currentlyPlaying = !mgr._isPaused &&
        mgr._activeBgm != null &&
        mgr._activeBgm.clip != null &&
        mgr._activeBgm.isPlaying;

      mgr._pickerWasPlaying = currentlyPlaying;
      mgr._pickerSavedClip = mgr._activeBgm != null ? mgr._activeBgm.clip : null;
      mgr._pickerSavedTime = (mgr._activeBgm != null && mgr._activeBgm.clip != null) ? mgr._activeBgm.time : 0f;

      if (currentlyPlaying)
      {
        if (mgr._bgmA != null && mgr._bgmA.isPlaying) mgr._bgmA.Pause();
        if (mgr._bgmB != null && mgr._bgmB.isPlaying) mgr._bgmB.Pause();
      }

      OnPlaybackStateChanged?.Invoke();
    }

    /// <summary>
    /// Khôi phục phát tiếp bài nhạc sau khi đóng/hủy hộp thoại chọn file (tự phục hồi nếu stream FMOD bị ngắt).
    /// </summary>
    public static void EndExternalFilePicker()
    {
      AudioManager mgr = Instance;
      if (!mgr._pickerWasPlaying || mgr._isPaused)
      {
        mgr._pickerWasPlaying = false;
        mgr._pickerSavedClip = null;
        return;
      }

      mgr._pickerWasPlaying = false;
      AudioClip savedClip = mgr._pickerSavedClip;
      float savedTime = mgr._pickerSavedTime;
      mgr._pickerSavedClip = null;

      if (mgr._activeBgm != null && mgr._activeBgm.clip != null && mgr._activeBgm.clip == savedClip)
      {
        mgr._activeBgm.UnPause();
        mgr._pickerResumeVerifyRoutine = mgr.StartCoroutine(mgr.VerifyResumeAfterPickerRoutine(savedClip, savedTime));
      }

      OnPlaybackStateChanged?.Invoke();
    }

    private IEnumerator VerifyResumeAfterPickerRoutine(AudioClip savedClip, float savedTime)
    {
      yield return null;
      if (!_isPaused && _activeBgm != null && _activeBgm.clip == savedClip && !_activeBgm.isPlaying)
      {
        _activeBgm.Stop();
        _activeBgm.time = Mathf.Clamp(savedTime, 0f, Mathf.Max(0f, savedClip.length - 0.1f));
        _activeBgm.Play();
        ApplyVolumes();
      }
      _pickerResumeVerifyRoutine = null;
      OnPlaybackStateChanged?.Invoke();
    }

    public static void SetMusicDucked(bool ducked)
    {
      AudioManager mgr = Instance;
      mgr._duckFactor = ducked ? 0.40f : 1.0f;
      mgr.ApplyVolumes();
    }

    private IEnumerator CrossfadeRoutine(AudioClip nextClip, float duration, Action onOldClipFinished)
    {
      AudioSource outgoing = _activeBgm;
      AudioSource incoming = outgoing == _bgmA ? _bgmB : _bgmA;

      _activeBgm = incoming;
      incoming.Stop();
      incoming.clip = nextClip;
      incoming.volume = 0f;

      if (nextClip != null)
      {
        incoming.time = 0f;
        incoming.Play();
        if (_isPaused) incoming.Pause();
      }

      OnPlaybackStateChanged?.Invoke();

      float targetVol = BgmVolume * BaseBgmGain * _duckFactor;
      float startOutVol = outgoing != null ? outgoing.volume : 0f;
      float elapsed = 0f;

      while (elapsed < duration)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
        _activeFadeFactor = t;

        targetVol = BgmVolume * BaseBgmGain * _duckFactor;
        if (outgoing != null) outgoing.volume = Mathf.Lerp(startOutVol, 0f, t);
        if (incoming != null && nextClip != null) incoming.volume = targetVol * t;
        yield return null;
      }

      _activeFadeFactor = 1f;
      if (outgoing != null)
      {
        outgoing.Stop();
        outgoing.clip = null;
        outgoing.volume = 0f;
      }
      ApplyVolumes();
      onOldClipFinished?.Invoke();
      _crossfadeRoutine = null;
      OnPlaybackStateChanged?.Invoke();
    }

    // ==================== API CHỈNH ÂM LƯỢNG & PHÁT SFX ====================

    public static void SetBgmVolume(float value)
    {
      float v = Mathf.Clamp01(value);
      PlayerPrefs.SetFloat(PrefKeyBgmVol, v);
      PlayerPrefs.Save();
      Instance.ApplyVolumes();
      OnBgmVolumeChanged?.Invoke(v);
      OnPlaybackStateChanged?.Invoke();
    }

    public static void SetSfxVolume(float value)
    {
      float v = Mathf.Clamp01(value);
      PlayerPrefs.SetFloat(PrefKeySfxVol, v);
      PlayerPrefs.Save();
      Instance.ApplyVolumes();
    }

    private void ApplyVolumes()
    {
      AudioListener.volume = 1f;
      if (_activeBgm != null)
      {
        _activeBgm.volume = BgmVolume * BaseBgmGain * _duckFactor * _activeFadeFactor;
      }
      if (_sfxSource != null)
      {
        _sfxSource.volume = SfxVolume * BaseSfxGain;
      }
      if (_tideSfxSource != null)
      {
        _tideSfxSource.volume = SfxVolume * BaseSfxGain * _tideCurrentGain;
      }
    }

    public static void PlayButtonClick() => Instance.PlaySfx(Instance._sfxClick, 0.55f, UnityEngine.Random.Range(0.96f, 1.05f));
    public static void PlayPlaceTrack() => Instance.PlaySfx(Instance._sfxPlace, 0.72f, UnityEngine.Random.Range(0.92f, 1.12f));
    public static void PlayPlaceTrack(int comboStep)
    {
      float pitch = Mathf.Clamp(0.95f + comboStep * 0.045f, 0.95f, 1.32f);
      Instance.PlaySfx(Instance._sfxPlace, 0.72f, pitch);
    }
    public static void PlayEraseTrack() => Instance.PlaySfx(Instance._sfxErase, 0.60f, UnityEngine.Random.Range(0.94f, 1.06f));
    public static void PlayEraseTrack(int retractStep)
    {
      float pitch = Mathf.Clamp(1.06f - retractStep * 0.04f, 0.80f, 1.06f);
      Instance.PlaySfx(Instance._sfxErase, 0.60f, pitch);
    }
    public static void PlayBudgetEmpty() => Instance.PlaySfx(Instance._sfxBudgetEmpty, 0.70f, 1f);
    public static void PlayDropAnchor() => Instance.PlaySfx(Instance._sfxAnchorDrop, 0.85f, UnityEngine.Random.Range(0.95f, 1.04f));
    public static void PlayDockSuccess() => Instance.PlaySfx(Instance._sfxDock, 0.80f, UnityEngine.Random.Range(0.98f, 1.04f));
    public static void PlayVictory() => Instance.PlaySfx(Instance._sfxVictory, 0.88f, 1f);
    public static void PlayFail() => Instance.PlaySfx(Instance._sfxFail, 0.75f, 1f);
    public static void PlayCloudWhoosh() => Instance.PlaySfx(Instance._sfxCloudWhoosh, 0.45f, UnityEngine.Random.Range(0.95f, 1.05f));

    /// <summary>
    /// Phát đúng 1 nhịp tiếng thủy triều êm trên kênh riêng (không chồng tiếng, giảm nhẹ ở tốc độ tua nhanh 2x).
    /// </summary>
    public static void PlayTideShift(bool isHigh, bool isFastForward = false)
    {
      AudioManager mgr = Instance;
      AudioClip clip = isHigh ? mgr._sfxTideHigh : mgr._sfxTideLow;
      if (clip == null || mgr._tideSfxSource == null || SfxVolume <= 0.001f) return;

      float now = Time.unscaledTime;
      if (now - mgr._lastTideSfxTime < 0.15f) return;
      mgr._lastTideSfxTime = now;

      mgr._tideSfxSource.Stop();
      if (isFastForward)
      {
        mgr._tideCurrentGain = isHigh ? 0.20f : 0.18f;
        mgr._tideSfxSource.pitch = isHigh ? 1.18f : 1.08f;
      }
      else
      {
        mgr._tideCurrentGain = isHigh ? 0.34f : 0.30f;
        mgr._tideSfxSource.pitch = isHigh ? 1.03f : 0.96f;
      }

      mgr._tideSfxSource.volume = SfxVolume * BaseSfxGain * mgr._tideCurrentGain;
      mgr._tideSfxSource.clip = clip;
      mgr._tideSfxSource.Play();
    }

    public static void StopTideSfx()
    {
      if (_instance != null && _instance._tideSfxSource != null)
      {
        _instance._tideSfxSource.Stop();
      }
    }

    private void PlaySfx(AudioClip clip, float volume, float pitch)
    {
      if (clip == null || _sfxSource == null || SfxVolume <= 0.001f) return;
      _sfxSource.pitch = pitch;
      _sfxSource.PlayOneShot(clip, volume);
    }
  }
}
