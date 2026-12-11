using UnityEngine;

namespace GheGame.Game.Gameplay
{
  /// <summary>
  /// Lightweight haptic feedback helper for Android (API 22..34+):
  /// - API 26+: uses VibrationEffect.createOneShot for crisp duration and amplitude control.
  /// - API 22-25: falls back to Vibrator.vibrate(ms).
  /// - Applies a minimum interval throttle so fast multi-tile drags feel snappy without motor buzz.
  /// </summary>
  public static class HapticFeedback
  {
    private const string PrefKeyEnabled = "FloatMarket_HapticEnabled";
    private const float MinInterval = 0.045f;

    private static float _lastTime = -10f;

    public static bool Enabled
    {
      get => PlayerPrefs.GetInt(PrefKeyEnabled, 1) == 1;
      set
      {
        PlayerPrefs.SetInt(PrefKeyEnabled, value ? 1 : 0);
        PlayerPrefs.Save();
      }
    }

    /// <summary>Crisp light tap (12ms) on channel tile placement, erasure, or button click.</summary>
    public static void LightTap() => Vibrate(12, 55);

    /// <summary>Medium tap (22ms) on Anchor placement or boat docking.</summary>
    public static void MediumTap() => Vibrate(22, 130);

    /// <summary>Strong alert buzz (42ms) on budget limit or collision/shoal/bridge failure.</summary>
    public static void ErrorBuzz() => Vibrate(42, 210);

#if UNITY_ANDROID && !UNITY_EDITOR
    private static bool _initialized;
    private static AndroidJavaObject _vibrator;
    private static int _sdkInt;
    private static bool _hasVibrator;

    private static void EnsureAndroidVibrator()
    {
      if (_initialized) return;
      _initialized = true;
      try
      {
        using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
        {
          _sdkInt = version.GetStatic<int>("SDK_INT");
        }
        using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
        {
          if (activity != null)
          {
            _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            if (_vibrator != null)
            {
              _hasVibrator = _vibrator.Call<bool>("hasVibrator");
            }
          }
        }
      }
      catch
      {
        _hasVibrator = false;
      }
    }
#endif

    private static void Vibrate(long durationMs, int amplitude)
    {
      if (!Enabled) return;
      if (Time.unscaledTime - _lastTime < MinInterval) return;
      _lastTime = Time.unscaledTime;

#if UNITY_ANDROID && !UNITY_EDITOR
      EnsureAndroidVibrator();
      if (_hasVibrator && _vibrator != null)
      {
        try
        {
          if (_sdkInt >= 26)
          {
            using (var effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
            using (var effect = effectClass.CallStatic<AndroidJavaObject>(
              "createOneShot",
              durationMs,
              Mathf.Clamp(amplitude, 1, 255)))
            {
              _vibrator.Call("vibrate", effect);
            }
          }
          else
          {
            _vibrator.Call("vibrate", durationMs);
          }
          return;
        }
        catch
        {
          // Fall back below if the device rejects JNI vibration calls
        }
      }

      // Keep a Handheld.Vibrate() reference so Unity injects android.permission.VIBRATE on APK builds
      if (!_hasVibrator && durationMs >= 40)
      {
        Handheld.Vibrate();
      }
#endif
    }
  }
}