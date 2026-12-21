using System;

namespace GheGame.Contracts.Localization
{
  /// <summary>Localization lookup and language switching contract.</summary>
  public interface ILocalizationService
  {
    bool IsEnglish { get; }
    int CurrentLanguageCode { get; }
    event Action OnLanguageChanged;

    string Get(string key);
    string Format(string key, params object[] args);
    string GetLevelHint(string levelId);
    void SetLanguageCode(int languageCode);
    void ToggleLanguage();
  }
}
