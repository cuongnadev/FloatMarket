using System;
using System.Collections;
using UnityEngine;

namespace GheGame.Game.Audio
{
  /// <summary>
  /// Central audio system (DontDestroyOnLoad):
  /// - Loads all BGM tracks (Streaming) and SFX (Preloaded) from AudioLibrary (Assets/Audio/Music &amp; SFX).
  /// - Supports smooth 0.5-1.0s crossfades between tracks (for the Radio wheel) and exact-position Pause/Resume.
  /// - Coordinates closely with RadioService to persist playback state across all Scenes and Levels.
  /// </summary>
  public sealed class AudioManager : MonoBehaviour
  {
    private const string PrefKeyBgmVol = "FloatMarket_BgmVolume";
    private const string PrefKeySfxVol = "FloatMarket_SfxVolume";
    private const float DefaultBaseBgmGain = 0.36f;
    private const float DefaultBaseSfxGain = 0.90f;

    private float ActiveBgmGain => _library != null && _library.baseBgmGain > 0f ? _library.baseBgmGain : DefaultBaseBgmGain;
    private float ActiveSfxGain => _library != null && _library.baseSfxGain > 0f ? _library.baseSfxGain : DefaultBaseSfxGain;

    private static AudioManager _instance;
    private static bool _volumesLoaded;
    private static float _cachedBgmVolume = 0.8f;
    private static float _cachedSfxVolume = 1.0f;

    public static float BgmVolume
    {
      get
      {
        EnsureVolumesLoaded();
        return _cachedBgmVolume;
      }
    }

    public static float SfxVolume
    {
      get
      {
        EnsureVolumesLoaded();
        return _cachedSfxVolume;
      }
    }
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
    private AudioSource _coinSfxSource;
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
    private AudioClip _sfxCoin;

    private Coroutine _crossfadeRoutine;
    private float _activeFadeFactor = 1f;
    private float _duckFactor = 1f;
    private float _tideCurrentGain = 0.32f;
    private float _coinCurrentGain = 1f;
    private float _lastTideSfxTime = -10f;
    private float _lastCoinTickTime = -10f;
    private bool _isPaused;

    private bool _pickerWasPlaying;
    private AudioClip _pickerSavedClip;
    private float _pickerSavedTime;
    private Coroutine _pickerResumeVerifyRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      _volumesLoaded = false;
      _cachedBgmVolume = 0.8f;
      _cachedSfxVolume = 1.0f;
      _instance = null;
      OnBgmVolumeChanged = null;
      OnPlaybackStateChanged = null;
    }

    private static void EnsureVolumesLoaded()
    {
      if (_volumesLoaded) return;
      _cachedBgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeyBgmVol, 0.8f));
      _cachedSfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeySfxVol, 1.0f));
      _volumesLoaded = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
      EnsureVolumesLoaded();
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

      _coinSfxSource = gameObject.AddComponent<AudioSource>();
      _coinSfxSource.loop = false;
      _coinSfxSource.playOnAwake = false;
      _coinSfxSource.priority = 110;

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
      _sfxCoin = ResolveSfx(_library != null ? _library.sfxCoin : null, "sfx_coin");
      if (_sfxCoin == null) _sfxCoin = CreateFallbackCoinClip();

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
      // Sync AudioSource playback state when OS backgrounds the app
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

    // ==================== BGM, CROSSFADE & PAUSE API ====================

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
    /// Pauses or resumes BGM playback cleanly at the exact playback cursor.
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
    /// Safely pauses playback while opening an OS native file picker, saving the active clip &amp; timestamp.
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
    /// Resumes music playback after closing or cancelling the file picker (recovers if FMOD stream stalled).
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

      float targetVol = BgmVolume * ActiveBgmGain * _duckFactor;
      float startOutVol = outgoing != null ? outgoing.volume : 0f;
      float elapsed = 0f;

      while (elapsed < duration)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
        _activeFadeFactor = t;

        targetVol = BgmVolume * ActiveBgmGain * _duckFactor;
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

    // ==================== VOLUME & SFX PLAYBACK API ====================

    public static void SetBgmVolume(float value)
    {
      float v = Mathf.Clamp01(value);
      _cachedBgmVolume = v;
      _volumesLoaded = true;
      PlayerPrefs.SetFloat(PrefKeyBgmVol, v);
      PlayerPrefs.Save();
      Instance.ApplyVolumes();
      OnBgmVolumeChanged?.Invoke(v);
      OnPlaybackStateChanged?.Invoke();
    }

    public static void SetSfxVolume(float value)
    {
      float v = Mathf.Clamp01(value);
      _cachedSfxVolume = v;
      _volumesLoaded = true;
      PlayerPrefs.SetFloat(PrefKeySfxVol, v);
      PlayerPrefs.Save();
      Instance.ApplyVolumes();
    }

    private void ApplyVolumes()
    {
      AudioListener.volume = 1f;
      if (_activeBgm != null)
      {
        _activeBgm.volume = BgmVolume * ActiveBgmGain * _duckFactor * _activeFadeFactor;
      }
      if (_sfxSource != null)
      {
        _sfxSource.volume = SfxVolume * ActiveSfxGain;
      }
      if (_tideSfxSource != null)
      {
        _tideSfxSource.volume = SfxVolume * ActiveSfxGain * _tideCurrentGain;
      }
      if (_coinSfxSource != null)
      {
        _coinSfxSource.volume = SfxVolume * ActiveSfxGain * _coinCurrentGain;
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
    public static void PlayCloudWhoosh() => Instance.PlaySfx(Instance._sfxCloudWhoosh, 0.85f, UnityEngine.Random.Range(0.95f, 1.03f));

    public static bool IsCoinClipLongStinger => Instance._sfxCoin != null && Instance._sfxCoin.length >= 0.65f;

    /// <summary>
    /// Plays the dedicated Coin reward chime on an isolated channel so pitch changes never warp SFX like Victory.
    /// Multi-note coin stingers (&gt;= 0.65s) play cleanly as a single non-overlapping track on _coinSfxSource.
    /// </summary>
    public static void PlayCoinReward(float volumeScale = 1f)
    {
      AudioManager mgr = Instance;
      if (mgr._sfxCoin == null || mgr._coinSfxSource == null || SfxVolume <= 0.001f) return;

      if (mgr._sfxCoin.length >= 0.65f)
      {
        mgr._coinCurrentGain = Mathf.Clamp01(0.88f * volumeScale);
        mgr._coinSfxSource.Stop();
        mgr._coinSfxSource.clip = mgr._sfxCoin;
        mgr._coinSfxSource.pitch = 1f;
        mgr._coinSfxSource.volume = SfxVolume * mgr.ActiveSfxGain * mgr._coinCurrentGain;
        mgr._coinSfxSource.Play();
      }
      else
      {
        mgr._coinCurrentGain = 1f;
        mgr._coinSfxSource.volume = SfxVolume * mgr.ActiveSfxGain;
        mgr._coinSfxSource.pitch = 1f;
        mgr._coinSfxSource.PlayOneShot(mgr._sfxCoin, Mathf.Clamp01(0.84f * volumeScale));
      }
    }

    /// <summary>
    /// Plays a gentle debounced ascending coin sparkle for short Coin clips (&lt; 0.65s) on the isolated Coin channel.
    /// Skipped for longer multi-note coin stingers to avoid overlapping dissonance.
    /// </summary>
    public static void PlayCoinTick(int stepIndex, int totalSteps, float volumeScale = 1f)
    {
      AudioManager mgr = Instance;
      if (mgr._sfxCoin == null || mgr._coinSfxSource == null || SfxVolume <= 0.001f) return;
      if (mgr._sfxCoin.length >= 0.65f) return;

      float now = Time.unscaledTime;
      if (now - mgr._lastCoinTickTime < 0.065f) return;
      mgr._lastCoinTickTime = now;

      mgr._coinCurrentGain = 1f;
      mgr._coinSfxSource.volume = SfxVolume * mgr.ActiveSfxGain;
      float t = totalSteps > 1 ? Mathf.Clamp01((float)stepIndex / totalSteps) : 1f;
      mgr._coinSfxSource.pitch = Mathf.Lerp(0.96f, 1.20f, t);
      mgr._coinSfxSource.PlayOneShot(mgr._sfxCoin, Mathf.Clamp01(0.64f * volumeScale));
    }

    private static AudioClip CreateFallbackCoinClip()
    {
      const int sampleRate = 22050;
      const float duration = 0.22f;
      int sampleCount = Mathf.RoundToInt(sampleRate * duration);
      float[] samples = new float[sampleCount];

      const float note1Freq = 1318.51f; // E6
      const float note2Freq = 1760.00f; // A6
      const float switchSec = 0.055f;

      for (int i = 0; i < sampleCount; i++)
      {
        float t = i / (float)sampleRate;
        float val = 0f;

        if (t < 0.09f)
        {
          float att1 = Mathf.Clamp01(t / 0.003f);
          float env1 = att1 * Mathf.Exp(-t * 32f);
          val += (Mathf.Sin(2f * Mathf.PI * note1Freq * t) + 0.28f * Mathf.Sin(4f * Mathf.PI * note1Freq * t)) * env1 * 0.42f;
        }

        if (t >= switchSec)
        {
          float t2 = t - switchSec;
          float att2 = Mathf.Clamp01(t2 / 0.004f);
          float env2 = att2 * Mathf.Exp(-t2 * 16f);
          val += (Mathf.Sin(2f * Mathf.PI * note2Freq * t2) + 0.22f * Mathf.Sin(4f * Mathf.PI * note2Freq * t2)) * env2 * 0.50f;
        }

        float fadeOut = t > (duration - 0.02f) ? Mathf.Clamp01((duration - t) / 0.02f) : 1f;
        samples[i] = Mathf.Clamp(val * fadeOut, -0.95f, 0.95f);
      }

      AudioClip clip = AudioClip.Create("Procedural_CoinChime", sampleCount, 1, sampleRate, stream: false);
      clip.SetData(samples, 0);
      return clip;
    }

    /// <summary>
    /// Plays a single soft tide transition SFX on a dedicated channel (debounced and softened during 2x fast-forward).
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

      mgr._tideSfxSource.volume = SfxVolume * mgr.ActiveSfxGain * mgr._tideCurrentGain;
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
