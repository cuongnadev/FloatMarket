using System;
using GheGame.Composition.Installers;
using GheGame.Composition.Providers;
using GheGame.Composition.Services;
using GheGame.Contracts.Assets;
using GheGame.Contracts.Audio;
using GheGame.Contracts.Cosmetics;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Gameplay;
using GheGame.Contracts.Localization;
using GheGame.Contracts.Navigation;
using GheGame.Contracts.Tutorial;
using GheGame.Core.Events;
using GheGame.Core.Storage;
using GheGame.Core.Unity.Storage;
using GheGame.Game;
using GheGame.Game.Audio;
using GheGame.Game.Economy;
using GheGame.Game.Gameplay;
using GheGame.Game.Localization;
using GheGame.Game.Tutorial;
using GheGame.Game.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GheGame.Composition
{
  /// <summary>
  /// Single Composition Root for Float Market. Initializes all global services once before the first scene loads,
  /// binds legacy Strangler facades during transition, and wires scene controllers on SceneManager.sceneLoaded.
  /// Works whether starting from Boot.unity or directly from MainMenu/Gameplay/Shop in the Editor.
  /// </summary>
  public static class AppCompositionRoot
  {
    private static bool _initialized;
    private static bool _sceneHooked;

    public static IEventBus EventBus { get; private set; }
    public static IKeyValueStorage Storage { get; private set; }
    public static IClockProvider Clock { get; private set; }
    public static ILocalizationService Localization { get; private set; }
    public static IAudioService Audio { get; private set; }
    public static IRadioService Radio { get; private set; }
    public static IBoardAssetProvider BoardAssets { get; private set; }
    public static ICosmeticAssetProvider CosmeticAssets { get; private set; }
    public static ICosmeticVisualService Cosmetics { get; private set; }
    public static IWakeVfxService WakeVfx { get; private set; }
    public static ITutorialConfigProvider TutorialConfigs { get; private set; }
    public static ITutorialProgressService TutorialProgress { get; private set; }
    public static IEconomyService Economy { get; private set; }
    public static IShopService Shop { get; private set; }
    public static IDailyRewardService Daily { get; private set; }
    public static IEconomyConfigProvider EconomyConfigs { get; private set; }
    public static ILevelRepository LevelRepository { get; private set; }
    public static ILevelProgressionService LevelProgression { get; private set; }
    public static IModalStateRegistry ModalStates { get; private set; }
    public static ISceneNavigator SceneNavigator { get; private set; }
    public static IPurchaseGateway PurchaseGateway { get; private set; }
    public static IRewardedAdGateway RewardedAdGateway { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      if (_sceneHooked)
      {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        _sceneHooked = false;
      }

      _initialized = false;
      EventBus = null;
      Storage = null;
      Clock = null;
      Localization = null;
      Audio = null;
      Radio = null;
      BoardAssets = null;
      CosmeticAssets = null;
      Cosmetics = null;
      WakeVfx = null;
      TutorialConfigs = null;
      TutorialProgress = null;
      Economy = null;
      Shop = null;
      Daily = null;
      EconomyConfigs = null;
      LevelRepository = null;
      LevelProgression = null;
      ModalStates = null;
      SceneNavigator = null;
      PurchaseGateway = null;
      RewardedAdGateway = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
      if (Application.isMobilePlatform)
      {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
      }

      EnsureInitialized();
      if (!_sceneHooked)
      {
        SceneManager.sceneLoaded += OnSceneLoaded;
        _sceneHooked = true;
      }
    }

    public static void EnsureInitialized()
    {
      if (_initialized) return;
      _initialized = true;

      EventBus = new EventBus();
      Storage = new PlayerPrefsKeyValueStorage();
      Clock = new SystemClockProvider();
      Localization = new LocalizationService(Storage, EventBus);
      var audioProvider = new ResourcesAudioAssetProvider();
      AudioManager.BindAssetProvider(audioProvider);
      RadioService.BindServices(Localization, audioProvider);
      Audio = new AudioServiceAdapter();
      Radio = new RadioServiceAdapter();
      BoardAssets = new GheGame.Game.Board.ResourcesBoardAssetProvider();
      CosmeticAssets = new GheGame.Game.Board.ResourcesCosmeticAssetProvider();
      GheGame.Game.Board.CosmeticThemeApplier.BindAssetProvider(CosmeticAssets);
      GheGame.Game.Board.ShopPropMeshFactory.BindAssetProvider(CosmeticAssets);
      GheGame.Game.Board.BoatNumberBadge.BindLocalization(Localization);
      Cosmetics = new GheGame.Game.Board.CosmeticVisualService();
      WakeVfx = new WakeVfxServiceAdapter();
      TutorialConfigs = new ResourcesTutorialConfigProvider();
      TutorialProgress = new TutorialProgressStore();
      ModalStates = new ModalStateRegistry(EventBus);
      SceneNavigator = new CloudSceneNavigator();

      EconomyConfigs = new ResourcesEconomyConfigProvider();
      string catalogJson = EconomyConfigs.LoadShopCatalogJson();
      string dailyJson = EconomyConfigs.LoadDailyRewardsConfigJson();
      string economyJson = EconomyConfigs.LoadEconomyConfigJson();

      DailyRewardsConfig dailyCfg = !string.IsNullOrEmpty(dailyJson)
        ? (EconomyJson.Deserialize<DailyRewardsConfig>(dailyJson) ?? DailyRewardService.BuildFallbackConfig())
        : DailyRewardService.BuildFallbackConfig();

      LevelRewardConfig rewardCfg = !string.IsNullOrEmpty(economyJson)
        ? EconomyJson.Deserialize<LevelRewardConfig>(economyJson)
        : null;

      var economyImpl = new EconomyService(new PlayerPrefsEconomyStorage(), Math.Max(1, dailyCfg.maxStreakFreezes), rewardCfg);
      var shopImpl = !string.IsNullOrEmpty(catalogJson)
        ? new ShopService(economyImpl, catalogJson)
        : new ShopService(economyImpl, ShopService.BuildFallbackCatalog());
      var dailyImpl = new DailyRewardService(economyImpl, shopImpl, dailyCfg, Clock);
      var offlineGateway = new OfflineStubGateway();

      Economy = economyImpl;
      Shop = shopImpl;
      Daily = dailyImpl;
      PurchaseGateway = offlineGateway;
      RewardedAdGateway = offlineGateway;

      LevelRepository = new ResourcesLevelRepository();
      LevelProgression = new LevelProgressionService(
        Storage,
        LevelRepository,
        Economy,
        Clock,
        EventBus,
        onResetTutorials: TutorialProgressStore.ResetAll);

      // Bind level progression, economy, and scene installers exclusively through AppCompositionRoot.
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
      EnsureInitialized();
      switch (scene.name)
      {
        case SceneNames.MainMenu:
          MainMenuSceneInstaller.Install();
          break;
        case SceneNames.Gameplay:
          GameplaySceneInstaller.Install();
          break;
        case SceneNames.Shop:
          ShopSceneInstaller.Install();
          break;
      }
    }
  }
}
