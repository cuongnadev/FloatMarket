#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using GheGame.Contracts.Events;
using GheGame.Core.Events;
using GheGame.Core.Storage;
using GheGame.Game.Localization;
using NUnit.Framework;

namespace GheGame.Tests.EditMode
{
  [TestFixture]
  public class LocalizationServiceTests
  {
    private sealed class MemoryStorage : IKeyValueStorage
    {
      private readonly Dictionary<string, int> _ints = new Dictionary<string, int>();
      public int GetInt(string key, int defaultValue = 0) => _ints.TryGetValue(key, out int v) ? v : defaultValue;
      public void SetInt(string key, int value) => _ints[key] = value;
      public float GetFloat(string key, float defaultValue = 0f) => defaultValue;
      public void SetFloat(string key, float value) { }
      public string GetString(string key, string defaultValue = "") => defaultValue;
      public void SetString(string key, string value) { }
      public bool HasKey(string key) => _ints.ContainsKey(key);
      public void DeleteKey(string key) => _ints.Remove(key);
      public void Save() { }
    }

    [Test]
    public void SwitchLanguage_UpdatesLookup_Persists_AndPublishesEvent()
    {
      var storage = new MemoryStorage();
      var bus = new EventBus();
      int eventCode = -1;
      int localEvents = 0;

      bus.Subscribe<LanguageChangedEvent>(e => eventCode = e.LanguageCode);
      var service = new LocalizationService(storage, bus);
      service.OnLanguageChanged += () => localEvents++;

      Assert.AreEqual(GameLanguage.Vi, service.Current);
      string viPlay = service.Get(LocKey.MenuPlay);
      Assert.IsNotEmpty(viPlay);

      service.ToggleLanguage();
      Assert.AreEqual(GameLanguage.En, service.Current);
      Assert.AreEqual((int)GameLanguage.En, eventCode);
      Assert.AreEqual(1, localEvents);
      Assert.AreNotEqual(viPlay, service.Get(LocKey.MenuPlay));

      var reloaded = new LocalizationService(storage, null);
      Assert.AreEqual(GameLanguage.En, reloaded.Current);
    }

    [Test]
    public void MissingKeyAndBadFormat_FailSafely()
    {
      var service = new LocalizationService(new MemoryStorage());
      Assert.AreEqual("unknown.key.xyz", service.Get("unknown.key.xyz"));
      Assert.IsNotNull(service.Format(LocKey.MenuPlay, "unused"));
    }
  }
}
#endif
