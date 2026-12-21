using GheGame.Game.Shop;
using GheGame.Game.UI;
using UnityEngine;

namespace GheGame.Composition.Installers
{
  /// <summary>Wires Shop scene controllers to AppCompositionRoot services.</summary>
  public static class ShopSceneInstaller
  {
    public static void Install()
    {
      RadioWheelUI radioWheel = Object.FindObjectOfType<RadioWheelUI>(true);
      if (radioWheel != null)
      {
        radioWheel.InitializeServices(
          AppCompositionRoot.Audio,
          AppCompositionRoot.Localization,
          inputLock: null,
          AppCompositionRoot.ModalStates);
      }

      Light dirLight = Object.FindObjectOfType<Light>();
      ShopPreviewStage3D stage = Object.FindObjectOfType<ShopPreviewStage3D>(true);
      if (stage != null)
      {
        stage.InitializeServices(
          AppCompositionRoot.Cosmetics,
          AppCompositionRoot.BoardAssets,
          AppCompositionRoot.WakeVfx,
          dirLight);
      }

      ShopSceneController controller = Object.FindObjectOfType<ShopSceneController>(true);
      if (controller != null)
      {
        controller.InitializeServices(
          AppCompositionRoot.Economy,
          AppCompositionRoot.Shop,
          AppCompositionRoot.SceneNavigator,
          stage,
          AppCompositionRoot.Audio,
          AppCompositionRoot.Localization,
          AppCompositionRoot.ModalStates,
          AppCompositionRoot.Cosmetics,
          AppCompositionRoot.WakeVfx);
      }
    }
  }
}
