using GheGame.Game.Board;
using GheGame.Game.Gameplay;
using GheGame.Game.UI;
using UnityEngine;

namespace GheGame.Composition.Installers
{
  /// <summary>Wires Gameplay scene controllers to AppCompositionRoot services.</summary>
  public static class GameplaySceneInstaller
  {
    public static void Install()
    {
      BoardBuilder3D board = Object.FindObjectOfType<BoardBuilder3D>(true);
      if (board != null)
      {
        board.InitializeServices(
          AppCompositionRoot.Economy,
          AppCompositionRoot.Shop,
          AppCompositionRoot.LevelProgression,
          AppCompositionRoot.LevelRepository);
      }

      GameplayRunner runner = Object.FindObjectOfType<GameplayRunner>(true);
      if (runner != null)
      {
        runner.InitializeServices(
          AppCompositionRoot.Economy,
          AppCompositionRoot.LevelProgression,
          AppCompositionRoot.SceneNavigator,
          AppCompositionRoot.ModalStates);
      }

      HintGhostController hint = Object.FindObjectOfType<HintGhostController>(true);
      if (hint != null)
      {
        hint.InitializeServices(AppCompositionRoot.LevelProgression);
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

      GameplayHUDController hud = Object.FindObjectOfType<GameplayHUDController>(true);
      if (hud != null)
      {
        hud.InitializeServices(
          AppCompositionRoot.Economy,
          AppCompositionRoot.LevelProgression,
          AppCompositionRoot.Localization,
          AppCompositionRoot.SceneNavigator);
      }
    }
  }
}
