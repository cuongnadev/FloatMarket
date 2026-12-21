namespace GheGame.Core.Storage
{
  /// <summary>
  /// Minimal key-value persistence abstraction so game logic stays independent of PlayerPrefs.
  /// </summary>
  public interface IKeyValueStorage
  {
    int GetInt(string key, int defaultValue = 0);
    void SetInt(string key, int value);
    float GetFloat(string key, float defaultValue = 0f);
    void SetFloat(string key, float value);
    string GetString(string key, string defaultValue = "");
    void SetString(string key, string value);
    bool HasKey(string key);
    void DeleteKey(string key);
    void Save();
  }
}
