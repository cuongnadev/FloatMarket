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

      ShopPreviewStage3D stage = Object.FindObjectOfType<ShopPreviewStage3D>(true);
      ShopSceneController controller = Object.FindObjectOfType<ShopSceneController>(true);
      if (controller != null)
      {
        controller.InitializeServices(
          AppCompositionRoot.Economy,
          AppCompositionRoot.Shop,
          AppCompositionRoot.SceneNavigator,
          stage);
      }
    }
  }
}
