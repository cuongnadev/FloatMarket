using System.Collections.Generic;
using UnityEngine;

namespace GheGame.Core.Unity
{
  /// <summary>
  /// Centralized cached shader lookup to avoid repeated Shader.Find calls across gameplay,
  /// cosmetics, shop, and tutorial. Custom shaders are registered in GraphicsSettings AlwaysIncludedShaders
  /// so Android/iOS builds never strip them.
  /// </summary>
  public static class ShaderRegistry
  {
    private static readonly Dictionary<string, Shader> Cache = new Dictionary<string, Shader>(8);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetStaticState()
    {
      Cache.Clear();
    }

    public static Shader Find(string shaderName)
    {
      if (string.IsNullOrEmpty(shaderName)) return null;
      if (Cache.TryGetValue(shaderName, out Shader cached) && cached != null)
      {
        return cached;
      }

      Shader found = Shader.Find(shaderName);
      if (found != null)
      {
        Cache[shaderName] = found;
      }
      return found;
    }

    public static Shader FindWithFallback(string primaryShader, string fallbackShader)
    {
      Shader primary = Find(primaryShader);
      return primary != null ? primary : Find(fallbackShader);
    }

    public static int CachedCount => Cache.Count;
  }
}
