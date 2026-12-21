using System;
using System.Collections.Generic;
using GheGame.Contracts.Events;
using GheGame.Contracts.Navigation;
using GheGame.Core.Events;

namespace GheGame.Composition.Services
{
  /// <summary>Tracks active blocking UI modals without static references to UI scripts.</summary>
  public sealed class ModalStateRegistry : IModalStateRegistry
  {
    private readonly HashSet<string> _openModals = new HashSet<string>(StringComparer.Ordinal);
    private readonly IEventBus _eventBus;

    public bool IsAnyModalOpen => _openModals.Count > 0;
    public event Action OnModalStateChanged;

    public ModalStateRegistry(IEventBus eventBus = null)
    {
      _eventBus = eventBus;
    }

    public void SetModalOpen(string modalId, bool isOpen)
    {
      if (string.IsNullOrEmpty(modalId)) return;
      bool changed = isOpen ? _openModals.Add(modalId) : _openModals.Remove(modalId);
      if (!changed) return;

      OnModalStateChanged?.Invoke();
      _eventBus?.Publish(new ModalStateChangedEvent(modalId, isOpen));
    }

    public bool IsModalOpen(string modalId)
    {
      return !string.IsNullOrEmpty(modalId) && _openModals.Contains(modalId);
    }
  }
}
