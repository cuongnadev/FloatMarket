using GheGame.Game.Shop;
using UnityEngine;

namespace GheGame.Composition.Installers
{
  /// <summary>Wires Shop scene controllers to AppCompositionRoot services.</summary>
  public static class ShopSceneInstaller
  {
    public static void Install()
    {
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
