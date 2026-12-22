using System;
using System.Collections.Generic;

namespace GheGame.Core.Events
{
  /// <summary>
  /// Lightweight zero-static typed event bus with snapshot-safe dispatch so handlers
  /// may safely subscribe or unsubscribe during Publish.
  /// </summary>
  public sealed class EventBus : IEventBus
  {
    private readonly Dictionary<Type, List<Delegate>> _handlers = new Dictionary<Type, List<Delegate>>();

    public void Subscribe<TEvent>(Action<TEvent> handler)
    {
      if (handler == null) return;
      Type key = typeof(TEvent);
      if (!_handlers.TryGetValue(key, out List<Delegate> list))
      {
        list = new List<Delegate>(4);
        _handlers[key] = list;
      }

      if (!list.Contains(handler))
      {
        list.Add(handler);
      }
    }

    public void Unsubscribe<TEvent>(Action<TEvent> handler)
    {
      if (handler == null) return;
      if (_handlers.TryGetValue(typeof(TEvent), out List<Delegate> list))
      {
        list.Remove(handler);
      }
    }

    public void Publish<TEvent>(TEvent eventData)
    {
      if (!_handlers.TryGetValue(typeof(TEvent), out List<Delegate> list) || list.Count == 0)
      {
        return;
      }

      Delegate[] snapshot = list.ToArray();
      for (int i = 0; i < snapshot.Length; i++)
      {
        if (snapshot[i] is Action<TEvent> typed)
        {
          typed.Invoke(eventData);
        }
      }
    }

    public void Clear()
    {
      _handlers.Clear();
    }
  }
}
