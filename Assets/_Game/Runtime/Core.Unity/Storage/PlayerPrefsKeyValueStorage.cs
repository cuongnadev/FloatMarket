using GheGame.Core.Storage;
using UnityEngine;

namespace GheGame.Core.Unity.Storage
{
  /// <summary>Unity PlayerPrefs implementation of IKeyValueStorage.</summary>
  public sealed class PlayerPrefsKeyValueStorage : IKeyValueStorage
  {
    public int GetInt(string key, int defaultValue = 0) => PlayerPrefs.GetInt(key, defaultValue);
    public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
    public float GetFloat(string key, float defaultValue = 0f) => PlayerPrefs.GetFloat(key, defaultValue);
    public void SetFloat(string key, float value) => PlayerPrefs.SetFloat(key, value);
    public string GetString(string key, string defaultValue = "") => PlayerPrefs.GetString(key, defaultValue);
    public void SetString(string key, string value) => PlayerPrefs.SetString(key, value ?? string.Empty);
    public bool HasKey(string key) => PlayerPrefs.HasKey(key);
    public void DeleteKey(string key) => PlayerPrefs.DeleteKey(key);
    public void Save() => PlayerPrefs.Save();
  }
}
