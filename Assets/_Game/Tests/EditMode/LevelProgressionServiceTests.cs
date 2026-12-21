#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using GheGame.Composition.Services;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Events;
using GheGame.Contracts.Gameplay;
using GheGame.Core;
using GheGame.Core.Events;
using GheGame.Core.Storage;
using GheGame.Game.Economy;
using NUnit.Framework;

namespace GheGame.Tests.EditMode
{
  [TestFixture]
  public class LevelProgressionServiceTests
  {
    private sealed class MemoryStorage : IKeyValueStorage
    {
      private readonly Dictionary<string, int> _ints = new Dictionary<string, int>();
      private readonly Dictionary<string, string> _strings = new Dictionary<string, string>();
      public int GetInt(string key, int defaultValue = 0) => _ints.TryGetValue(key, out int v) ? v : defaultValue;
      public void SetInt(string key, int value) => _ints[key] = value;
      public float GetFloat(string key, float defaultValue = 0f) => defaultValue;
      public void SetFloat(string key, float value) { }
      public string GetString(string key, string defaultValue = "") => _strings.TryGetValue(key, out string v) ? v : defaultValue;
      public void SetString(string key, string value) => _strings[key] = value;
      public bool HasKey(string key) => _ints.ContainsKey(key) || _strings.ContainsKey(key);
      public void DeleteKey(string key) { _ints.Remove(key); _strings.Remove(key); }
      public void Save() { }
    }

    private sealed class FakeLevelRepo : ILevelRepository
    {
      private readonly string[] _ids;
      public FakeLevelRepo(params string[] ids) => _ids = ids;
      public IReadOnlyList<string> GetAllLevelIds() => _ids;
      public string LoadLevelJson(string levelId) => "{}";
      public Level LoadLevel(string levelId) => new Level { Id = levelId };
    }

    private sealed class FixedClock : IClockProvider
    {
      public DateTime Now { get; set; } = new DateTime(2026, 6, 1, 10, 0, 0);
      public DateTime TodayLocal => Now.Date;
      public DateTime UtcNow => Now.ToUniversalTime();
      public DateTime LocalNow => Now;
    }

    private MemoryStorage _storage;
    private EconomyService _economy;
    private EventBus _bus;
    private LevelProgressionService _service;

    [SetUp]
    public void SetUp()
    {
      _storage = new MemoryStorage();
      _economy = new EconomyService(new InMemoryEconomyStorage(), maxStreakFreezes: 3);
      _bus = new EventBus();
      _service = new LevelProgressionService(
        _storage,
        new FakeLevelRepo("w1-01", "w1-02", "w1-03", "w1-04", "w2-01"),
        _economy,
        new FixedClock(),
        _bus);
    }

    [Test]
    public void SelectLevel_And_FreeHintWindow_Works()
    {
      _service.SelectLevel(0);
      Assert.AreEqual("w1-01", _service.CurrentLevelId);
      Assert.IsTrue(_service.IsCurrentLevelFreeHint);
      Assert.IsTrue(_service.TryConsumeHintBooster());
      Assert.AreEqual(LevelProgressionService.DefaultHintBoosters, _service.HintBoosters);

      _service.SelectLevel(3);
      Assert.IsFalse(_service.IsCurrentLevelFreeHint);
      Assert.IsTrue(_service.TryConsumeHintBooster());
      Assert.AreEqual(LevelProgressionService.DefaultHintBoosters - 1, _service.HintBoosters);
    }

    [Test]
    public void MarkCurrentLevelCompleted_UnlocksNext_GrantsBonusHint_AndFiresEvent()
    {
      LevelCompletedEvent? lastEvent = null;
      _bus.Subscribe<LevelCompletedEvent>(evt => lastEvent = evt);

      _service.SelectLevel(0);
      LevelCoinRewardResult coins = _service.MarkCurrentLevelCompleted(usedHintInAttempt: false);

      Assert.Greater(coins.TotalCoins, 0);
      Assert.IsTrue(_service.IsLevelCleared("w1-01"));
      Assert.AreEqual(2, _service.UnlockedCount);
      Assert.AreEqual(LevelProgressionService.DefaultHintBoosters + 1, _service.HintBoosters);
      Assert.IsTrue(lastEvent.HasValue);
      Assert.AreEqual("w1-01", lastEvent.Value.LevelId);
    }

    [Test]
    public void ChapterNavigation_FindsNextChapterFirstIndex()
    {
      _service.SelectLevel(3);
      Assert.IsTrue(_service.IsLastLevelOfCurrentChapter);
      Assert.AreEqual(1, _service.CurrentChapter);
      Assert.IsTrue(_service.TryGetNextChapterFirstIndex(out int nextIdx));
      Assert.AreEqual(4, nextIdx);

      Assert.IsTrue(_service.AdvanceToNextLevel());
      Assert.AreEqual("w2-01", _service.CurrentLevelId);
      Assert.AreEqual(2, _service.CurrentChapter);
      Assert.IsFalse(_service.TryGetNextChapterFirstIndex(out _));
    }
  }
}
#endif
