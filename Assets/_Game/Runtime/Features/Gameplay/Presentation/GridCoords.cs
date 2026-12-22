using GheGame.Core;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>
  /// Converts between 2D grid coordinates (GheGame.Core) and 3D world space (Unity).
  /// Supports Rotate90CCW (90-degree CCW display rotation for Portrait mode without modifying Core or JSON).
  /// </summary>
  public static class GridCoords
  {
    public static bool Rotate90CCW { get; set; } = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      Rotate90CCW = true;
    }
    public static float WorldRotationOffsetY => Rotate90CCW ? -90f : 0f;

    public static float GridYawToWorldYaw(float gridYaw)
    {
      return gridYaw + WorldRotationOffsetY;
    }

    public static Vector3 GridPointToWorld(float gx, float gy, float y = 0f)
    {
      return Rotate90CCW
        ? new Vector3(gy, y, gx)
        : new Vector3(gx, y, -gy);
    }

    public static Vector3 CellToWorld(Cell cell, float y = 0f)
    {
      return GridPointToWorld(cell.X, cell.Y, y);
    }

    public static Cell WorldToCell(Vector3 worldPos)
    {
      return Rotate90CCW
        ? new Cell(Mathf.RoundToInt(worldPos.z), Mathf.RoundToInt(worldPos.x))
        : new Cell(Mathf.RoundToInt(worldPos.x), Mathf.RoundToInt(-worldPos.z));
    }

    public static Vector3 DirToWorldVector(Dir dir)
    {
      if (Rotate90CCW)
      {
        switch (dir)
        {
          case Dir.E: return Vector3.forward; // +Z (Portrait top / North)
          case Dir.S: return Vector3.right;   // +X
          case Dir.W: return Vector3.back;    // -Z
          case Dir.N: return Vector3.left;    // -X
          default: return Vector3.forward;
        }
      }

      switch (dir)
      {
        case Dir.N: return Vector3.forward;
        case Dir.E: return Vector3.right;
        case Dir.S: return Vector3.back;
        case Dir.W: return Vector3.left;
        default: return Vector3.right;
      }
    }

    /// <summary>Local Y rotation angle in unrotated grid coordinates (default bow +X = Dir.E).</summary>
    public static float DirToLocalRotationY(Dir dir)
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

    /// <summary>World Y rotation angle for a prefab whose default forward bow points along +X (Dir.E).</summary>
    public static float DirToRotationY(Dir dir)
    {
      return GridYawToWorldYaw(DirToLocalRotationY(dir));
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