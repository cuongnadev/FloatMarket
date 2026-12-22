using GheGame.Contracts.Tutorial;
using GheGame.Game.Board;
using GheGame.Game.Gameplay;
using GheGame.Game.Tutorial;
using GheGame.Game.UI;
using UnityEngine;

namespace GheGame.Composition.Installers
{
  /// <summary>Wires Gameplay scene controllers to AppCompositionRoot services and scene-local adapters.</summary>
  public static class GameplaySceneInstaller
  {
    public static void Install()
    {
      BoardBuilder3D board = Object.FindObjectOfType<BoardBuilder3D>(true);
      PortraitCameraController cameraCtrl = Object.FindObjectOfType<PortraitCameraController>(true);
      GameplayRunner runner = Object.FindObjectOfType<GameplayRunner>(true);
      PathDrawerInput pathDrawer = Object.FindObjectOfType<PathDrawerInput>(true);
      HintGhostController hint = Object.FindObjectOfType<HintGhostController>(true);
      GameplayHUDController hud = Object.FindObjectOfType<GameplayHUDController>(true);
      TutorialManager tutorial = Object.FindObjectOfType<TutorialManager>(true);
      RadioWheelUI radioWheel = Object.FindObjectOfType<RadioWheelUI>(true);
      CoinFlyVFX coinFly = Object.FindObjectOfType<CoinFlyVFX>(true);
      Light dirLight = Object.FindObjectOfType<Light>();

      if (board != null)
      {
        board.InitializeServices(
          AppCompositionRoot.Economy,
          AppCompositionRoot.Shop,
          AppCompositionRoot.LevelProgression,
          AppCompositionRoot.LevelRepository,
          AppCompositionRoot.BoardAssets,
          AppCompositionRoot.Cosmetics,
          dirLight);
      }

      GameplayTutorialAdapter gameplayAdapter = null;
      if (tutorial != null)
      {
        var boardAdapter = new BoardTutorialAdapter(board, cameraCtrl);
        gameplayAdapter = new GameplayTutorialAdapter(pathDrawer, runner);
        var hudAdapter = new HudTutorialAdapter(hud);
        tutorial.InitializeServices(
          boardAdapter,
          gameplayAdapter,
          hudAdapter,
          AppCompositionRoot.Audio,
          AppCompositionRoot.Localization,
          AppCompositionRoot.SceneNavigator,
          AppCompositionRoot.TutorialConfigs);
      }

      IInputLockService inputLock = tutorial != null ? tutorial.InputLock : null;
      InputGate gate = inputLock as InputGate;

      if (cameraCtrl != null)
      {
        cameraCtrl.InitializeServices(
          runner,
          pathDrawer,
          inputLock,
          AppCompositionRoot.SceneNavigator,
          AppCompositionRoot.ModalStates);
      }

      if (pathDrawer != null)
      {
        System.Func<GheGame.Core.Cell, bool> boardStartLockCheck = null;
        if (gate != null && board != null)
        {
          GameplayTutorialAdapter lockAdapter = gameplayAdapter ?? new GameplayTutorialAdapter(pathDrawer, runner);
          boardStartLockCheck = cell => gate.IsBoardCellStartAllowed(cell, board.CurrentLevel, lockAdapter);
        }

        pathDrawer.InitializeServices(
          AppCompositionRoot.Audio,
          inputLock,
          AppCompositionRoot.SceneNavigator,
          AppCompositionRoot.ModalStates,
          cameraCtrl,
          boardStartLockCheck);
      }

      if (runner != null)
      {
        runner.InitializeServices(
          AppCompositionRoot.Economy,
          AppCompositionRoot.LevelProgression,
          AppCompositionRoot.SceneNavigator,
          AppCompositionRoot.ModalStates,
          AppCompositionRoot.BoardAssets,
          AppCompositionRoot.Audio,
          inputLock);
      }

      if (hint != null)
      {
        hint.InitializeServices(AppCompositionRoot.LevelProgression, AppCompositionRoot.Audio);
      }

      if (coinFly != null)
      {
        coinFly.InitializeServices(AppCompositionRoot.Audio);
      }

      if (radioWheel != null)
      {
        radioWheel.InitializeServices(
          AppCompositionRoot.Audio,
          AppCompositionRoot.Localization,
          inputLock,
          AppCompositionRoot.ModalStates);
      }

      if (hud != null)
      {
        hud.InitializeServices(
          AppCompositionRoot.Economy,
          AppCompositionRoot.LevelProgression,
          AppCompositionRoot.Localization,
          AppCompositionRoot.SceneNavigator,
          AppCompositionRoot.Audio,
          inputLock);
      }
    }
  }
}
