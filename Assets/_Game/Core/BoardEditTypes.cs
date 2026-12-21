using System.Collections.Generic;

namespace GheGame.Core
{
  public enum EditToolMode
  {
    Place,  // Place / bend / smooth-backtrack / 3-way merge mode
    Erase,  // Batch erase waterway tiles or lift anchors mode
    Anchor  // Drop / lift Anchors (pause boats for 2 ticks) mode
  }

  public sealed class PathEditDiff
  {
    public bool Moved;
    public bool Modified;
    public bool IsBacktrack;
    public bool BudgetBlocked;
    public bool EmitBudgetWarning;
    public bool PlayPlaceAudio;
    public bool PlayEraseAudio;
    public bool AnchorDropped;
    public bool AnchorRemoved;
    public readonly List<Cell> AddedOrUpdatedPieces = new List<Cell>();
    public readonly List<Cell> RemovedPieces = new List<Cell>();
    public readonly List<Cell> AddedAnchors = new List<Cell>();
    public readonly List<Cell> RemovedAnchors = new List<Cell>();
  }
}
