using GheGame.Game.UI;
using UnityEngine;

namespace GheGame.Composition.Installers
{
  /// <summary>Wires MainMenu scene controllers to AppCompositionRoot services.</summary>
  public static class MainMenuSceneInstaller
  {
    public static void Install()
    {
      DailyRewardPopupUI popup = Object.FindObjectOfType<DailyRewardPopupUI>(true);
      if (popup != null)
      {
        popup.InitializeServices(
          AppCompositionRoot.Economy,
          AppCompositionRoot.Shop,
          AppCompositionRoot.Daily);
        popup.InitializeUiServices(AppCompositionRoot.Audio, AppCompositionRoot.Localization);
      }

      CoinFlyVFX coinFly = Object.FindObjectOfType<CoinFlyVFX>(true);
      if (coinFly != null)
      {
        coinFly.InitializeServices(AppCompositionRoot.Audio);
      }

      RadioWheelUI radioWheel = Object.FindObjectOfType<RadioWheelUI>(true);
      if (radioWheel != null)
      {
        radioWheel.InitializeServices(
          AppCompositionRoot.Audio,
          AppCompositionRoot.Localization,
          inputLock: null,
          AppCompositionRoot.ModalStates);
      }

      MainMenuController menu = Object.FindObjectOfType<MainMenuController>(true);
      if (menu != null)
      {
        menu.InitializeServices(
          AppCompositionRoot.Economy,
          AppCompositionRoot.Shop,
          AppCompositionRoot.Daily,
          AppCompositionRoot.LevelProgression,
          AppCompositionRoot.Localization,
          AppCompositionRoot.SceneNavigator,
          AppCompositionRoot.Audio,
          popup,
          coinFly,
          radioWheel);
      }
    }
  }
}
