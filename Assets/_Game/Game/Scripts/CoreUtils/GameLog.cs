using System.Diagnostics;

namespace GheGame.Game
{
  /// <summary>
  /// Ghi nhận cảnh báo/lỗi chỉ trong Editor và Development Build.
  /// Release build sẽ lược bỏ hoàn toàn lời gọi để tránh rò rỉ chuỗi log &amp; cấp phát GC.
  /// </summary>
  public static class GameLog
  {
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void Warn(string message)
    {
      UnityEngine.Debug.LogWarning(message);
    }

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void Error(string message)
    {
      UnityEngine.Debug.LogError(message);
    }
  }
}
