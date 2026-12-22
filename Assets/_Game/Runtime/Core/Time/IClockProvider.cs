using System;

namespace GheGame.Game.Economy
{
  /// <summary>Time provider abstraction enabling deterministic Daily Reward testing without sleeping.</summary>
  public interface IClockProvider
  {
    DateTime UtcNow { get; }
    DateTime LocalNow { get; }
  }

  /// <summary>Default wall-clock implementation backed by System.DateTime.</summary>
  public sealed class SystemClockProvider : IClockProvider
  {
    public DateTime UtcNow => DateTime.UtcNow;
    public DateTime LocalNow => DateTime.Now;
  }
}
