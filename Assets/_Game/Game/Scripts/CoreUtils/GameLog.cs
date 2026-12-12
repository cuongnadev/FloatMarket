using System.Diagnostics;

namespace GheGame.Game
{
  /// <summary>
  /// Logs warnings and errors only in the Unity Editor and Development Builds.
  /// Stripped completely in Release builds to avoid log string leaks and GC allocations.
  /// </summary>
  public static class GameLog
  {
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void Info(string message)
    {
      UnityEngine.Debug.Log(message);
    }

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
