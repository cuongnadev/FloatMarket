using UnityEngine;

namespace GheGame.Game.Gameplay
{
  /// <summary>
  /// Rung phản hồi xúc giác (Haptic) siêu nhẹ cho Android (API 22..34+):
  /// - API 26+: dùng VibrationEffect.createOneShot (kiểm soát chính xác thời lượng & cường độ).
  /// - API 22-25: dùng Vibrator.vibrate(ms).
  /// - Có nhịp nghỉ tối thiểu để vuốt nhanh nhiều ô tạo nhịp tách êm, không bị rè motor.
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

    /// <summary>Rung cực nhẹ (12ms) khi đặt/xóa từng ô luồng hoặc bấm nút.</summary>
    public static void LightTap() => Vibrate(12, 55);

    /// <summary>Rung vừa (22ms) khi thả Mỏ Neo hoặc ghe ghép bến thành công.</summary>
    public static void MediumTap() => Vibrate(22, 130);

    /// <summary>Rung nặng cảnh báo (42ms) khi hết ngân sách hoặc va chạm / mắc cạn / đụng cầu.</summary>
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
          // Fallback bên dưới nếu thiết bị từ chối JNI
        }
      }

      // Giữ tham chiếu Handheld.Vibrate() để Unity tự chèn quyền android.permission.VIBRATE khi build APK
      if (!_hasVibrator && durationMs >= 40)
      {
        Handheld.Vibrate();
      }
#endif
    }
  }
}