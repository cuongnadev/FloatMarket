#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using GheGame.Composition.Services;
using GheGame.Contracts.Gameplay;
using GheGame.Core;
using GheGame.Core.Storage;
using GheGame.Game.Economy;
using GheGame.Game.MainMenu;
using NUnit.Framework;

namespace GheGame.Tests.EditMode
{
  [TestFixture]
  public class MainMenuPresenterTests
  {
    private sealed class MemStore : IKeyValueStorage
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

    private sealed class StubRepo : ILevelRepository
    {
      public IReadOnlyList<string> GetAllLevelIds() => new[] { "w1-01", "w1-02", "w2-01" };
      public string LoadLevelJson(string levelId) => "{}";
      public Level LoadLevel(string levelId) => new Level { Id = levelId };
    }

    private sealed class FixedClock : IClockProvider
    {
      public DateTime Now { get; } = new DateTime(2026, 6, 2, 12, 0, 0);
      public DateTime TodayLocal => Now.Date;
      public DateTime UtcNow => Now.ToUniversalTime();
      public DateTime LocalNow => Now;
    }

    [Test]
    public void CoinBalance_Chapters_And_LevelUnlock_ReflectServices()
    {
      var economy = new EconomyService(new InMemoryEconomyStorage(), 3);
      var shop = new ShopService(economy, ShopService.BuildFallbackCatalog());
      var daily = new DailyRewardService(economy, shop, DailyRewardService.BuildFallbackConfig(), new FixedClock());
      var progression = new LevelProgressionService(new MemStore(), new StubRepo(), economy, new FixedClock());

      var presenter = new MainMenuPresenter(economy, shop, daily, progression);

      Assert.AreEqual(0, presenter.GetCoinBalance());
      Assert.IsTrue(presenter.HasMultipleChapters());
      Assert.AreEqual(1, presenter.ResolveLatestUnlockedChapter());
      Assert.IsTrue(presenter.IsLevelUnlocked(0));
      Assert.IsFalse(presenter.IsLevelUnlocked(1));

      economy.AddCoins(500);
      Assert.AreEqual(500, presenter.GetCoinBalance());
      Assert.IsTrue(presenter.ShouldShowShopAlert());
    }
  }
}
#endif
