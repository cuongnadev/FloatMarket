using System;
#if UNITY_5_3_OR_NEWER
using TMPro;
#endif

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
    string GetFailReasonName(GheGame.Core.FailReason reason);
    void SetLanguageCode(int languageCode);
    void ToggleLanguage();
  }

#if UNITY_5_3_OR_NEWER
  public static class LocalizationServiceExtensions
  {
    public static void Apply(this ILocalizationService loc, TMP_Text target, string key)
    {
      if (loc != null && target != null) target.text = loc.Get(key);
    }

    public static void ApplyFormat(this ILocalizationService loc, TMP_Text target, string key, params object[] args)
    {
      if (loc != null && target != null) target.text = loc.Format(key, args);
    }
  }
#endif
}
