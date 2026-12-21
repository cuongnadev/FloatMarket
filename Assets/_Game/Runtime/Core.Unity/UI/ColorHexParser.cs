using UnityEngine;

namespace GheGame.Core.Unity.UI
{
  /// <summary>Shared HTML hex color parser used by UI views and 3D theme appliers.</summary>
  public static class ColorHexParser
  {
    public static Color Parse(string hex, Color fallback)
    {
      if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color col))
      {
        return col;
      }
      return fallback;
    }
  }
}
