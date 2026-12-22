using System;

namespace GheGame.Contracts.Navigation
{
  /// <summary>Scene transition and screen-covered action contract.</summary>
  public interface ISceneNavigator
  {
    bool IsTransitioning { get; }
    void TransitionToScene(string sceneName, bool unloadUnusedAssets = false);
    void TransitionAction(Action onCovered);
  }

  /// <summary>Tracks modal overlays (e.g., Radio wheel, dialogs) that should block board/shortcut input.</summary>
  public interface IModalStateRegistry
  {
    bool IsAnyModalOpen { get; }
    void SetModalOpen(string modalId, bool isOpen);
    bool IsModalOpen(string modalId);
    event Action OnModalStateChanged;
  }
}
