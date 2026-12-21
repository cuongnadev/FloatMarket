using System;
using System.Collections.Generic;
using GheGame.Core;
using UnityEngine;

namespace GheGame.Data
{
  /// <summary>
  /// Loads level JSON files from Resources/Levels/ and converts them into GheGame.Core.Level instances.
  /// </summary>
  public static class LevelIO
  {
    /// <summary>Loads a level by ID (e.g. "w1-01") from Resources/Levels/w1-01.json.</summary>
    public static Level LoadFromResources(string levelId)
    {
      string path = "Levels/" + levelId;
      TextAsset asset = Resources.Load<TextAsset>(path);
      if (asset == null)
      {
        throw new ArgumentException($"Không tìm thấy file level tại Resources/{path}.json");
      }
      return FromJson(asset.text);
    }

    /// <summary>Parses a raw JSON string into a GheGame.Core.Level.</summary>
    public static Level FromJson(string json)
    {
      if (string.IsNullOrWhiteSpace(json))
      {
        throw new ArgumentException("Nội dung JSON level bị rỗng.");
      }

      LevelDto dto = JsonUtility.FromJson<LevelDto>(json);
      if (dto == null)
      {
        throw new ArgumentException("Không thể parse JSON sang LevelDto.");
      }

      return ToLevel(dto);
    }

    private static Level ToLevel(LevelDto dto)
    {
      // 1. Parse fixed Merge, Bell, Gate, and Culvert metadata before converting the ASCII grid
      var merges = new List<MergeDef>();
      if (dto.merges != null)
      {
        for (int i = 0; i < dto.merges.Count; i++)
        {
          MergeDto m = dto.merges[i];
          merges.Add(new MergeDef(new Cell(m.x, m.y), DirExtensions.Parse(m.@out)));
        }
      }

      var bells = new List<BellDef>();
      if (dto.bells != null)
      {
        for (int i = 0; i < dto.bells.Count; i++)
        {
          BellDto b = dto.bells[i];
          bells.Add(new BellDef(new Cell(b.x, b.y), b.channel));
        }
      }

      var gates = new List<GateDef>();
      if (dto.gates != null)
      {
        for (int i = 0; i < dto.gates.Count; i++)
        {
          GateDto g = dto.gates[i];
          gates.Add(new GateDef(new Cell(g.x, g.y), g.channel, g.initialOpen));
        }
      }

      var culverts = new List<CulvertDef>();
      if (dto.culverts != null)
      {
        for (int i = 0; i < dto.culverts.Count; i++)
        {
          CulvertDto c = dto.culverts[i];
          culverts.Add(new CulvertDef(new Cell(c.x, c.y), DirExtensions.Parse(c.openSide), c.pairId));
        }
      }

      // 2. Use AsciiGridParser in Core to convert ASCII rows into Tile[,]
      Tile[,] grid = AsciiGridParser.ParseGrid(dto.grid, merges, bells, gates, culverts, out Cell? motherFromGrid);

      var level = new Level
      {
        Id = dto.id,
        Name = dto.name,
        Grid = grid,
        Mother = motherFromGrid ?? (dto.dock != null && dto.dock.mother != null
              ? new Cell(dto.dock.mother.x, dto.dock.mother.y)
              : (Cell?)null),
        MaxTicks = dto.maxTicks > 0 ? dto.maxTicks : CoreConstants.DefaultMaxTicks,
        Budget = dto.budget != null
              ? new Budget(dto.budget.straight, dto.budget.curve, dto.budget.anchor)
              : new Budget()
      };

      // 3. Load small boat spawn definitions
      if (dto.boats != null)
      {
        for (int i = 0; i < dto.boats.Count; i++)
        {
          BoatDto b = dto.boats[i];
          string goods = string.IsNullOrEmpty(b.goods) ? "watermelon" : b.goods;
          level.Boats.Add(new BoatDef(b.n, new Cell(b.x, b.y), DirExtensions.Parse(b.dir), goods));
        }
      }

      // 4. Load Mother Boat dock slots
      if (dto.dock != null && dto.dock.slots != null)
      {
        for (int i = 0; i < dto.dock.slots.Count; i++)
        {
          DockSlotDto s = dto.dock.slots[i];
          Dir? inDir = string.IsNullOrEmpty(s.inDir) ? (Dir?)null : DirExtensions.Parse(s.inDir);
          level.Slots.Add(new DockSlot(new Cell(s.x, s.y), inDir));
        }
      }

      // 5. Load reference solution (supports 2-way channels and 3-way merges for Hint Booster)
      if (dto.solution != null)
      {
        var sol = new Placement();
        if (dto.solution.pieces != null)
        {
          for (int i = 0; i < dto.solution.pieces.Count; i++)
          {
            PieceDto p = dto.solution.pieces[i];
            Dir[] sides = ParseSolutionSides(p.sides);
            bool isCurve = string.Equals(p.type, "curve", StringComparison.OrdinalIgnoreCase);
            Dir? mergeOut = string.IsNullOrEmpty(p.mergeOut) ? (Dir?)null : DirExtensions.Parse(p.mergeOut);
            Dir? switchOut = string.IsNullOrEmpty(p.switchOut) ? (Dir?)null : DirExtensions.Parse(p.switchOut);
            sol.Pieces.Add(new PlacedPiece(new Cell(p.x, p.y), isCurve, sides, mergeOut, switchOut));
          }
        }
        if (dto.solution.anchors != null)
        {
          for (int i = 0; i < dto.solution.anchors.Count; i++)
          {
            CellDto a = dto.solution.anchors[i];
            sol.Anchors.Add(new Cell(a.x, a.y));
          }
        }
        level.Solution = sol;
      }

      if (dto.mechanics != null)
      {
        for (int i = 0; i < dto.mechanics.Count; i++)
        {
          string tag = dto.mechanics[i];
          if (!string.IsNullOrWhiteSpace(tag))
          {
            level.Mechanics.Add(tag.Trim());
          }
        }
      }

      return level;
    }

    private static Dir[] ParseSolutionSides(string sides)
    {
      if (string.IsNullOrWhiteSpace(sides))
        return Array.Empty<Dir>();

      string trimmed = sides.Trim();
      if (trimmed.Length == 2)
        return AsciiGridParser.ParseSides(trimmed);

      var dirs = new Dir[trimmed.Length];
      for (int i = 0; i < trimmed.Length; i++)
      {
        dirs[i] = DirExtensions.Parse(trimmed[i].ToString());
      }
      return dirs;
    }
  }
}