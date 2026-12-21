using System;

namespace GheGame.Core.Events
{
  /// <summary>
  /// Instance-scoped typed event bus for decoupled cross-feature communication.
  /// Avoids static global state so tests and multiple scopes remain isolated.
  /// </summary>
  public interface IEventBus
  {
    void Subscribe<TEvent>(Action<TEvent> handler);
    void Unsubscribe<TEvent>(Action<TEvent> handler);
    void Publish<TEvent>(TEvent eventData);
    void Clear();
  }
}
