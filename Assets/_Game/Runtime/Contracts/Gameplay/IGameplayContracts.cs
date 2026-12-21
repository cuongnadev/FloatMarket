using System;
using System.Collections.Generic;
using GheGame.Core;

namespace GheGame.Contracts.Gameplay
{
  /// <summary>Provides level JSON content and ordered level IDs without exposing Resources.Load.</summary>
  public interface ILevelRepository
  {
    IReadOnlyList<string> GetAllLevelIds();
    Level LoadLevel(string levelId);
    string LoadLevelJson(string levelId);
  }

  /// <summary>Read-only puzzle board state query contract used by Presentation and Tutorial adapters.</summary>
  public interface IBoardQuery
  {
    Level CurrentLevel { get; }
    bool TryGetFirstTileOfKind(TileKind kind, out Cell cell);
  }

  /// <summary>Events emitted during gameplay simulation playback.</summary>
  public interface IGameplaySessionEvents
  {
    bool IsRunning { get; }
    bool IsFastForward { get; }
    bool IsDeparting { get; }
    event Action<bool> OnRunStateChanged;
    event Action<bool> OnFastForwardChanged;
    event Action<RunResult> OnRunFinished;
    event Action OnLevelLoaded;
    event Action OnChapterCompleted;
  }
}
