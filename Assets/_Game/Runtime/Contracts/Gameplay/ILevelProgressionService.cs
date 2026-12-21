using GheGame.Game.Economy;

namespace GheGame.Contracts.Gameplay
{
  /// <summary>
  /// Tracks level selection, unlocks, cleared flags, hint boosters, and win rewards
  /// without static GameSession state.
  /// </summary>
  public interface ILevelProgressionService
  {
    string[] LevelIds { get; }
    int TotalLevels { get; }
    int CurrentLevelIndex { get; }
    string CurrentLevelId { get; }
    bool HasNextLevel { get; }
    int CurrentChapter { get; }
    bool IsLastLevelOfCurrentChapter { get; }
    int UnlockedCount { get; }
    int HintBoosters { get; }
    bool IsCurrentLevelFreeHint { get; }

    int GetWorldNumber(string levelId);
    int GetChapterLevelCount(int chapter);
    bool TryGetNextChapterFirstIndex(out int nextIndex);
    bool TryConsumeHintBooster();
    void SelectLevel(int index);
    void SelectContinueLevel();
    bool AdvanceToNextLevel();
    bool IsLevelCleared(string levelId);
    bool IsLevelCleared(int index);
    LevelCoinRewardResult MarkCurrentLevelCompleted(bool usedHintInAttempt);
    void ResetProgress();
    string FormatLabel(string levelId);
  }
}
