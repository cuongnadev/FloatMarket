using GheGame.Core;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>
  /// Quy đổi qua lại giữa tọa độ ô lưới 2D (GheGame.Core) và tọa độ thế giới 3D (Unity).
  /// </summary>
  public static class GridCoords
  {
    public static Vector3 CellToWorld(Cell cell, float y = 0f)
    {
      return new Vector3(cell.X, y, -cell.Y);
    }

    public static Cell WorldToCell(Vector3 worldPos)
    {
      return new Cell(Mathf.RoundToInt(worldPos.x), Mathf.RoundToInt(-worldPos.z));
    }

    public static Vector3 DirToWorldVector(Dir dir)
    {
      switch (dir)
      {
        case Dir.N: return Vector3.forward;
        case Dir.E: return Vector3.right;
        case Dir.S: return Vector3.back;
        case Dir.W: return Vector3.left;
        default: return Vector3.right;
      }
    }

    /// <summary>Góc xoay trục Y cho Prefab có mũi mặc định hướng +X (Dir.E).</summary>
    public static float DirToRotationY(Dir dir)
    {
      switch (dir)
      {
        case Dir.E: return 0f;
        case Dir.S: return 90f;
        case Dir.W: return 180f;
        case Dir.N: return -90f;
        default: return 0f;
      }
    }

    public static bool HasDir(Dir[] sides, Dir target)
    {
      if (sides == null) return false;
      for (int i = 0; i < sides.Length; i++)
      {
        if (sides[i] == target) return true;
      }
      return false;
    }

    public static Dir FindStraightTrunk(Dir[] sides)
    {
      if (sides == null || sides.Length == 0) return Dir.E;
      for (int i = 0; i < sides.Length; i++)
      {
        for (int j = i + 1; j < sides.Length; j++)
        {
          if (sides[i] == sides[j].Opp()) return sides[i];
        }
      }
      return sides[0];
    }

    public static Dir FindRemainingDir(Dir[] sides, Dir a, Dir b)
    {
      if (sides != null)
      {
        for (int i = 0; i < sides.Length; i++)
        {
          if (sides[i] != a && sides[i] != b) return sides[i];
        }
      }
      return Dir.S;
    }

    public static Dir RotateDirClockwise(Dir baseCurve, Dir trunk)
    {
      switch (trunk)
      {
        case Dir.E: return Dir.S;
        case Dir.S: return Dir.W;
        case Dir.W: return Dir.N;
        case Dir.N: return Dir.E;
        default: return baseCurve;
      }
    }
  }
}