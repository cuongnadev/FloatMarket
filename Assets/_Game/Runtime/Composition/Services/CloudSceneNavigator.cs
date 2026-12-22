using System;
using GheGame.Contracts.Navigation;
using GheGame.Game.UI;

namespace GheGame.Composition.Services
{
  /// <summary>Adapts CloudTransition behind ISceneNavigator.</summary>
  public sealed class CloudSceneNavigator : ISceneNavigator
  {
    public bool IsTransitioning => CloudTransition.IsTransitioning;

    public void TransitionToScene(string sceneName, bool unloadUnusedAssets = false)
    {
      CloudTransition.TransitionToScene(sceneName, unloadUnusedAssets);
    }

    public void TransitionAction(Action onCovered)
    {
      CloudTransition.TransitionAction(onCovered);
    }
  }
}
