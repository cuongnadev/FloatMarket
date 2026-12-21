using GheGame.Game.UI;
using UnityEngine;

namespace GheGame.Composition.Installers
{
  /// <summary>Wires MainMenu scene controllers to AppCompositionRoot services.</summary>
  public static class MainMenuSceneInstaller
  {
    public static void Install()
    {
      MainMenuController menu = Object.FindObjectOfType<MainMenuController>(true);
      if (menu != null)
      {
        menu.InitializeServices(
          AppCompositionRoot.Economy,
          AppCompositionRoot.Shop,
          AppCompositionRoot.Daily,
          AppCompositionRoot.LevelProgression,
          AppCompositionRoot.Localization,
          AppCompositionRoot.SceneNavigator);
      }

      DailyRewardPopupUI popup = Object.FindObjectOfType<DailyRewardPopupUI>(true);
      if (popup != null)
      {
        popup.InitializeServices(
          AppCompositionRoot.Economy,
          AppCompositionRoot.Shop,
          AppCompositionRoot.Daily);
      }
    }
  }
}
