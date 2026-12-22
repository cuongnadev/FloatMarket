#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace GheGame.Game.Economy
{
  /// <summary>Persistence abstraction for player economy save data.</summary>
  public interface IEconomyStorage
  {
    string LoadString(string key);
    void SaveString(string key, string value);
    void DeleteKey(string key);
  }

#if UNITY_5_3_OR_NEWER
  /// <summary>Unity PlayerPrefs storage backend used on both Android and Windows builds.</summary>
  public sealed class PlayerPrefsEconomyStorage : IEconomyStorage
  {
    public string LoadString(string key) => PlayerPrefs.GetString(key, string.Empty);

    public void SaveString(string key, string value)
    {
      PlayerPrefs.SetString(key, value ?? string.Empty);
      PlayerPrefs.Save();
    }

    public void DeleteKey(string key)
    {
      PlayerPrefs.DeleteKey(key);
      PlayerPrefs.Save();
    }
  }
#endif

  /// <summary>Deterministic in-memory storage backend for headless unit testing and fallback scenarios.</summary>
  public sealed class InMemoryEconomyStorage : IEconomyStorage
  {
    private readonly System.Collections.Generic.Dictionary<string, string> _data =
      new System.Collections.Generic.Dictionary<string, string>();

    public string LoadString(string key) => _data.TryGetValue(key, out string val) ? val : string.Empty;

    public void SaveString(string key, string value) => _data[key] = value ?? string.Empty;

    public void DeleteKey(string key) => _data.Remove(key);
  }
}
