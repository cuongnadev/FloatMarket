using System;
using System.Collections.Generic;

namespace GheGame.Data
{
  /// <summary>
  /// DTO classes matching the JSON schema 1:1 for UnityEngine.JsonUtility deserialization.
  /// Note: JsonUtility requires [Serializable] classes with public fields (no properties).
  /// </summary>
  [Serializable]
  public class LevelDto
  {
    public string id;
    public string name;
    public List<string> grid = new List<string>();
    public List<BoatDto> boats = new List<BoatDto>();
    public DockDto dock;
    public List<MergeDto> merges = new List<MergeDto>();
    public TideDto tide;
    public BudgetDto budget;
    public int maxTicks;
    public SolutionDto solution;
    public List<string> mechanics = new List<string>();
  }

  [Serializable]
  public class CellDto
  {
    public int x;
    public int y;
  }

  [Serializable]
  public class BoatDto
  {
    public int n;
    public int x;
    public int y;
    public string dir;
    public string goods;
  }

  [Serializable]
  public class DockSlotDto
  {
    public int x;
    public int y;
    public string inDir;
  }

  [Serializable]
  public class DockDto
  {
    public CellDto mother;
    public List<DockSlotDto> slots = new List<DockSlotDto>();
  }

  [Serializable]
  public class MergeDto
  {
    public int x;
    public int y;
    // Leading '@' lets the field bind to JSON's "out" key without colliding with C#'s "out" keyword
    public string @out;
  }

  [Serializable]
  public class TideDto
  {
    public int period;
    public int high;
  }

  [Serializable]
  public class BudgetDto
  {
    public int straight;
    public int curve;
    public int anchor;
  }

  [Serializable]
  public class PieceDto
  {
    public int x;
    public int y;
    public string type;
    public string sides;
    public string mergeOut;
    public string switchOut;
  }

  [Serializable]
  public class SolutionDto
  {
    public List<PieceDto> pieces = new List<PieceDto>();
    public List<CellDto> anchors = new List<CellDto>();
  }
}