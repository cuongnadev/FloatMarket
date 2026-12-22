using System;
using GheGame.Contracts.Events;
using GheGame.Contracts.Localization;
using GheGame.Core;
using GheGame.Core.Events;
using GheGame.Core.Storage;

namespace GheGame.Game.Localization
{
  /// <summary>
  /// Instance-scoped localization service backed by IKeyValueStorage and IEventBus.
  /// Shares the canonical lookup tables with LocalizationUtils during Strangler transition.
  /// </summary>
  public sealed class LocalizationService : ILocalizationService
  {
    public const string PrefKeyLang = "FloatMarket_Language";

    private readonly IKeyValueStorage _storage;
    private readonly IEventBus _eventBus;
    private GameLanguage _current;

    public bool IsEnglish => _current == GameLanguage.En;
    public int CurrentLanguageCode => (int)_current;
    public GameLanguage Current => _current;

    public event Action OnLanguageChanged;

    public LocalizationService(IKeyValueStorage storage, IEventBus eventBus = null)
    {
      _storage = storage ?? throw new ArgumentNullException(nameof(storage));
      _eventBus = eventBus;
      int raw = _storage.GetInt(PrefKeyLang, (int)GameLanguage.Vi);
      _current = raw == (int)GameLanguage.En ? GameLanguage.En : GameLanguage.Vi;
    }

    public void SetLanguage(GameLanguage lang)
    {
      if (_current == lang) return;
      _current = lang;
      _storage.SetInt(PrefKeyLang, (int)lang);
      _storage.Save();
      OnLanguageChanged?.Invoke();
      _eventBus?.Publish(new LanguageChangedEvent((int)lang));
    }

    public void SetLanguageCode(int languageCode)
    {
      SetLanguage(languageCode == (int)GameLanguage.En ? GameLanguage.En : GameLanguage.Vi);
    }

    public void ToggleLanguage()
    {
      SetLanguage(IsEnglish ? GameLanguage.Vi : GameLanguage.En);
    }

    public string Get(string key) => LocalizationUtils.GetForLanguage(_current, key);

    public string Format(string key, params object[] args) => LocalizationUtils.FormatForLanguage(_current, key, args);

    public string GetLevelHint(string levelId) => LocalizationUtils.GetLevelHintForLanguage(_current, levelId);

    public string GetFailReason(FailReason reason) => LocalizationUtils.GetFailReasonForLanguage(_current, reason);
    public string GetFailReasonName(FailReason reason) => GetFailReason(reason);
  }
}
