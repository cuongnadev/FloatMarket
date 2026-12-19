using System;
using System.Collections.Generic;
using GheGame.Core;
using GheGame.Game.Board;
using GheGame.Game.Gameplay;
using GheGame.Game.UI;
using UnityEngine;

namespace GheGame.Game.Tutorial
{
  /// <summary>
  /// Single Source of Truth projecting tutorial target tokens ("corridor", "board_active", "boat", "last_segment",
  /// "goal", "lane_pair", "tile_kind", "anchor_cell", "play_button", "ui") into screen rects and demo waypoints.
  /// Shared between TutorialOverlay and DemoPlayer with zero per-frame heap allocations.
  /// </summary>
  public sealed class TutorialTargetResolver
  {
    private readonly Canvas _hudCanvas;
    private readonly BoardBuilder3D _board;
    private readonly PathDrawerInput _pathDrawer;
    private readonly GameplayHUDController _hud;
    private readonly Vector3[] _uiCorners = new Vector3[4];
    private readonly Plane _waterPlane = new Plane(Vector3.up, new Vector3(0f, -0.044f, 0f));
    private Camera _cachedMainCam;

    public TutorialTargetResolver(
      Canvas hudCanvas,
      BoardBuilder3D board,
      PathDrawerInput pathDrawer,
      GameplayHUDController hud)
    {
      _hudCanvas = hudCanvas;
      _board = board;
      _pathDrawer = pathDrawer;
      _hud = hud;
    }

    public Camera MainCamera
    {
      get
      {
        if (_cachedMainCam == null) _cachedMainCam = Camera.main;
        return _cachedMainCam;
      }
    }

    public bool TryResolveUiTarget(TutorialTargetDto target, out RectTransform uiRt)
    {
      uiRt = null;
      if (target == null || _hud == null) return false;

      if (string.Equals(target.kind, "play_button", StringComparison.OrdinalIgnoreCase))
      {
        return _hud.TryGetTutorialTargetRect("btn_play", out uiRt) && uiRt.gameObject.activeInHierarchy;
      }

      if (string.Equals(target.kind, "ui", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(target.id))
      {
        return _hud.TryGetTutorialTargetRect(target.id, out uiRt) && uiRt.gameObject.activeInHierarchy;
      }

      return false;
    }

    public bool TryResolveTapWorldPoint(TutorialTargetDto target, out Vector3 worldPos)
    {
      worldPos = Vector3.zero;
      if (target == null || _board == null || _board.CurrentLevel == null) return false;

      string kind = target.kind ?? string.Empty;
      if (string.Equals(kind, "anchor_cell", StringComparison.OrdinalIgnoreCase))
      {
        if (_pathDrawer != null && _pathDrawer.TryGetFirstSolutionAnchorTarget(out Cell anchorCell))
        {
          worldPos = GridCoords.CellToWorld(anchorCell, 0.12f);
          return true;
        }
        return false;
      }

      if (string.Equals(kind, "tile_kind", StringComparison.OrdinalIgnoreCase) &&
          Enum.TryParse(target.id, true, out TileKind tileKind) &&
          _board.TryGetFirstTileOfKind(tileKind, out Cell found))
      {
        float yBias = tileKind == TileKind.Hyacinth ? 0.14f : 0.08f;
        worldPos = GridCoords.CellToWorld(found, yBias);
        return true;
      }

      if (string.Equals(kind, "boat", StringComparison.OrdinalIgnoreCase))
      {
        int boatN = TutorialConfigLoader.TryParseBoatIndex(target.id, out int parsed) ? parsed : 1;
        if (_board.BoatTransforms.TryGetValue(boatN, out Transform tr) && tr != null)
        {
          worldPos = tr.position + Vector3.up * 0.18f;
          return true;
        }
      }

      return false;
    }

    public bool TryResolveScreenRect(TutorialStepDto step, float padPx, out Rect rect, out bool preferCircle)
    {
      rect = default;
      preferCircle = step?.target != null &&
                     string.Equals(step.target.shape, "circle", StringComparison.OrdinalIgnoreCase);

      if (step == null || step.target == null) return false;

      TutorialTargetDto t = step.target;
      string kind = t.kind ?? string.Empty;

      if (TryResolveUiTarget(t, out RectTransform uiRt))
      {
        return TryComputeUiScreenRect(uiRt, padPx * 0.70f, out rect);
      }

      if (_board == null || _board.CurrentLevel == null || MainCamera == null) return false;

      bool valid = false;
      if (string.Equals(kind, "corridor", StringComparison.OrdinalIgnoreCase))
      {
        valid = TryComputeCorridorScreenRect(t.path, padPx, out rect);
      }
      else if (string.Equals(kind, "board_active", StringComparison.OrdinalIgnoreCase))
      {
        valid = TryComputeActiveBoardScreenRect(padPx, out rect);
      }
      else if (string.Equals(kind, "boat", StringComparison.OrdinalIgnoreCase))
      {
        valid = TryGetTokenScreenRect(string.IsNullOrEmpty(t.id) ? "boat_1" : t.id, _board.CurrentLevel, padPx, out rect);
      }
      else if (string.Equals(kind, "last_segment", StringComparison.OrdinalIgnoreCase))
      {
        valid = TryGetTokenScreenRect("last_segment", _board.CurrentLevel, padPx, out rect);
      }
      else if (string.Equals(kind, "goal", StringComparison.OrdinalIgnoreCase))
      {
        valid = TryGetTokenScreenRect("goal", _board.CurrentLevel, padPx * 0.85f, out rect);
      }
      else if (string.Equals(kind, "lane_pair", StringComparison.OrdinalIgnoreCase))
      {
        valid = TryComputeLanePairScreenRect(t.ids, padPx, out rect);
      }
      else if (string.Equals(kind, "tile_kind", StringComparison.OrdinalIgnoreCase))
      {
        if (Enum.TryParse(t.id, true, out TileKind tileKind) && _board.TryGetFirstTileOfKind(tileKind, out Cell found))
        {
          float yBias = tileKind == TileKind.Hyacinth ? 0.14f : 0.08f;
          valid = TryComputeWorldBoundsScreenRect(GridCoords.CellToWorld(found, yBias), 0.72f, 0.72f, padPx, out rect);
        }
      }
      else if (string.Equals(kind, "anchor_cell", StringComparison.OrdinalIgnoreCase))
      {
        if (_pathDrawer != null && _pathDrawer.TryGetFirstSolutionAnchorTarget(out Cell anchorCell))
        {
          valid = TryComputeWorldBoundsScreenRect(GridCoords.CellToWorld(anchorCell, 0.10f), 0.72f, 0.72f, padPx, out rect);
        }
      }

      if (valid && step.StepKind == TutorialStepKind.Practice)
      {
        ExpandRectWithLiveDraw(padPx * 0.85f, ref rect);
        if (preferCircle && (rect.width > rect.height * 1.25f || rect.height > rect.width * 1.25f))
        {
          preferCircle = false;
        }
      }

      return valid;
    }

    public bool ResolveDemoWaypoints(TutorialDemoDto demo, List<Vector3> output)
    {
      output.Clear();
      if (demo?.path == null || _board == null || _board.CurrentLevel == null) return false;

      Level level = _board.CurrentLevel;
      List<string> tokens = demo.path;

      // Expand 2-boat merge trajectory along real river tiles so demo hand avoids palms
      if (tokens.Count == 2 &&
          TutorialConfigLoader.TryParseBoatIndex(tokens[0], out int fromBoat) &&
          TutorialConfigLoader.TryParseBoatIndex(tokens[1], out int toBoat))
      {
        if (TryBuildMergePolyline(level, fromBoat, toBoat, output))
        {
          return output.Count >= 2;
        }
      }

      for (int i = 0; i < tokens.Count; i++)
      {
        if (TryResolveTokenWorldPos(tokens[i], level, out Vector3 wp))
        {
          output.Add(wp);
        }
      }

      return output.Count >= 2;
    }

    public bool TryRaycastWaterCell(Vector2 screenPoint, out Cell cell)
    {
      Camera cam = MainCamera;
      if (cam == null)
      {
        cell = default;
        return false;
      }

      Ray ray = cam.ScreenPointToRay(screenPoint);
      if (_waterPlane.Raycast(ray, out float enter))
      {
        cell = GridCoords.WorldToCell(ray.GetPoint(enter));
        return true;
      }

      cell = default;
      return false;
    }

    public bool TryComputeWorldBoundsScreenRect(Vector3 center, float hx, float hz, float padPx, out Rect rect)
    {
      Camera cam = MainCamera;
      if (cam == null)
      {
        rect = default;
        return false;
      }

      float minX = float.MaxValue;
      float maxX = float.MinValue;
      float minY = float.MaxValue;
      float maxY = float.MinValue;

      for (int xi = -1; xi <= 1; xi += 2)
      {
        for (int zi = -1; zi <= 1; zi += 2)
        {
          Vector3 wpLow = new Vector3(center.x + xi * hx, center.y, center.z + zi * hz);
          Vector3 spLow = cam.WorldToScreenPoint(wpLow);
          minX = Mathf.Min(minX, spLow.x);
          maxX = Mathf.Max(maxX, spLow.x);
          minY = Mathf.Min(minY, spLow.y);
          maxY = Mathf.Max(maxY, spLow.y);

          Vector3 wpHigh = new Vector3(wpLow.x, center.y + 0.68f, wpLow.z);
          Vector3 spHigh = cam.WorldToScreenPoint(wpHigh);
          minX = Mathf.Min(minX, spHigh.x);
          maxX = Mathf.Max(maxX, spHigh.x);
          minY = Mathf.Min(minY, spHigh.y);
          maxY = Mathf.Max(maxY, spHigh.y);
        }
      }

      rect = Rect.MinMaxRect(minX - padPx, minY - padPx, maxX + padPx, maxY + padPx);
      return true;
    }

    private void ExpandRectWithLiveDraw(float padPx, ref Rect rect)
    {
      if (_pathDrawer == null || _board == null || MainCamera == null) return;
      if (!_pathDrawer.IsDragging && _pathDrawer.TotalUsed == 0) return;

      bool expanded = false;
      float minX = rect.xMin;
      float maxX = rect.xMax;
      float minY = rect.yMin;
      float maxY = rect.yMax;

      if (_pathDrawer.HasCurrentDragCell &&
          TryComputeWorldBoundsScreenRect(GridCoords.CellToWorld(_pathDrawer.CurrentDragCell, 0.06f), 0.72f, 0.72f, padPx, out Rect dragRect))
      {
        minX = Mathf.Min(minX, dragRect.xMin);
        maxX = Mathf.Max(maxX, dragRect.xMax);
        minY = Mathf.Min(minY, dragRect.yMin);
        maxY = Mathf.Max(maxY, dragRect.yMax);
        expanded = true;
      }

      if (_pathDrawer.PlacedPieces != null)
      {
        foreach (var kv in _pathDrawer.PlacedPieces)
        {
          if (TryComputeWorldBoundsScreenRect(GridCoords.CellToWorld(kv.Key, 0.04f), 0.62f, 0.62f, padPx, out Rect pieceRect))
          {
            minX = Mathf.Min(minX, pieceRect.xMin);
            maxX = Mathf.Max(maxX, pieceRect.xMax);
            minY = Mathf.Min(minY, pieceRect.yMin);
            maxY = Mathf.Max(maxY, pieceRect.yMax);
            expanded = true;
          }
        }
      }

      if (expanded)
      {
        rect = Rect.MinMaxRect(minX, minY, maxX, maxY);
      }
    }

    private bool TryComputeCorridorScreenRect(List<string> pathTokens, float padPx, out Rect rect)
    {
      rect = default;
      if (pathTokens == null || pathTokens.Count == 0) return false;

      Level level = _board.CurrentLevel;
      float minX = float.MaxValue;
      float maxX = float.MinValue;
      float minY = float.MaxValue;
      float maxY = float.MinValue;
      bool any = false;

      for (int i = 0; i < pathTokens.Count; i++)
      {
        if (TryGetTokenScreenRect(pathTokens[i], level, 0f, out Rect sub))
        {
          minX = Mathf.Min(minX, sub.xMin);
          maxX = Mathf.Max(maxX, sub.xMax);
          minY = Mathf.Min(minY, sub.yMin);
          maxY = Mathf.Max(maxY, sub.yMax);
          any = true;
        }
      }

      if (!any) return false;
      rect = Rect.MinMaxRect(minX - padPx, minY - padPx, maxX + padPx, maxY + padPx);
      return true;
    }

    private bool TryComputeActiveBoardScreenRect(float padPx, out Rect rect)
    {
      rect = default;
      Level level = _board.CurrentLevel;
      if (level == null || level.Grid == null) return false;

      float minX = float.MaxValue;
      float maxX = float.MinValue;
      float minY = float.MaxValue;
      float maxY = float.MinValue;
      bool any = false;

      for (int y = 0; y < level.Height; y++)
      {
        for (int x = 0; x < level.Width; x++)
        {
          Tile t = level.Grid[x, y];
          if (t == null || t.Kind == TileKind.Bank) continue;
          if (TryComputeWorldBoundsScreenRect(GridCoords.CellToWorld(new Cell(x, y), 0.10f), 0.54f, 0.54f, 0f, out Rect sub))
          {
            minX = Mathf.Min(minX, sub.xMin);
            maxX = Mathf.Max(maxX, sub.xMax);
            minY = Mathf.Min(minY, sub.yMin);
            maxY = Mathf.Max(maxY, sub.yMax);
            any = true;
          }
        }
      }

      if (!any) return false;
      rect = Rect.MinMaxRect(minX - padPx * 0.7f, minY - padPx * 0.7f, maxX + padPx * 0.7f, maxY + padPx * 0.7f);
      return true;
    }

    private bool TryComputeLanePairScreenRect(List<string> ids, float padPx, out Rect rect)
    {
      rect = default;
      float minX = float.MaxValue;
      float maxX = float.MinValue;
      float minY = float.MaxValue;
      float maxY = float.MinValue;
      bool any = false;

      if (ids != null)
      {
        for (int i = 0; i < ids.Count; i++)
        {
          if (TutorialConfigLoader.TryParseBoatIndex(ids[i], out int boatN) &&
              _board.BoatTransforms.TryGetValue(boatN, out Transform tr) && tr != null)
          {
            if (TryComputeWorldBoundsScreenRect(tr.position + Vector3.up * 0.22f, 0.82f, 0.82f, 0f, out Rect sub))
            {
              minX = Mathf.Min(minX, sub.xMin);
              maxX = Mathf.Max(maxX, sub.xMax);
              minY = Mathf.Min(minY, sub.yMin);
              maxY = Mathf.Max(maxY, sub.yMax);
              any = true;
            }
          }
        }
      }

      Level level = _board.CurrentLevel;
      if (level?.Solution?.Pieces != null)
      {
        for (int i = 0; i < level.Solution.Pieces.Count; i++)
        {
          PlacedPiece p = level.Solution.Pieces[i];
          if (p != null && p.Sides != null && p.Sides.Length >= 3)
          {
            if (TryComputeWorldBoundsScreenRect(GridCoords.CellToWorld(p.Pos, 0.08f), 0.68f, 0.68f, 0f, out Rect sub))
            {
              minX = Mathf.Min(minX, sub.xMin);
              maxX = Mathf.Max(maxX, sub.xMax);
              minY = Mathf.Min(minY, sub.yMin);
              maxY = Mathf.Max(maxY, sub.yMax);
              any = true;
            }
            break;
          }
        }
      }

      if (!any) return false;
      rect = Rect.MinMaxRect(minX - padPx, minY - padPx, maxX + padPx, maxY + padPx);
      return true;
    }

    private bool TryComputeUiScreenRect(RectTransform rt, float padPx, out Rect rect)
    {
      Camera uiCam = (_hudCanvas != null && _hudCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        ? _hudCanvas.worldCamera
        : null;
      rt.GetWorldCorners(_uiCorners);

      float minX = float.MaxValue;
      float maxX = float.MinValue;
      float minY = float.MaxValue;
      float maxY = float.MinValue;
      for (int i = 0; i < 4; i++)
      {
        Vector2 sp = uiCam != null
          ? RectTransformUtility.WorldToScreenPoint(uiCam, _uiCorners[i])
          : new Vector2(_uiCorners[i].x, _uiCorners[i].y);
        if (sp.x < minX) minX = sp.x;
        if (sp.x > maxX) maxX = sp.x;
        if (sp.y < minY) minY = sp.y;
        if (sp.y > maxY) maxY = sp.y;
      }

      rect = Rect.MinMaxRect(minX - padPx, minY - padPx, maxX + padPx, maxY + padPx);
      return true;
    }

    private bool TryGetTokenScreenRect(string token, Level level, float padPx, out Rect rect)
    {
      rect = default;
      if (string.IsNullOrWhiteSpace(token)) return false;

      if (TutorialConfigLoader.TryParseBoatIndex(token, out int boatN))
      {
        if (_board.BoatTransforms.TryGetValue(boatN, out Transform tr) && tr != null)
        {
          return TryComputeWorldBoundsScreenRect(tr.position + Vector3.up * 0.22f, 0.76f, 0.76f, padPx, out rect);
        }
        return false;
      }

      if (TutorialConfigLoader.TryParseWaterCell(token, out Cell cell) && level.InBounds(cell))
      {
        return TryComputeWorldBoundsScreenRect(GridCoords.CellToWorld(cell, 0.04f), 0.65f, 0.65f, padPx, out rect);
      }

      if (token.StartsWith("tile_kind:", StringComparison.OrdinalIgnoreCase))
      {
        string kindName = token.Substring(10);
        if (Enum.TryParse(kindName, true, out TileKind tileKind) && _board.TryGetFirstTileOfKind(tileKind, out Cell found))
        {
          float yBias = tileKind == TileKind.Hyacinth ? 0.14f : 0.08f;
          return TryComputeWorldBoundsScreenRect(GridCoords.CellToWorld(found, yBias), 0.72f, 0.72f, padPx, out rect);
        }
        return false;
      }

      if (string.Equals(token, "goal", StringComparison.OrdinalIgnoreCase))
      {
        if (_board.TryGetDockBounds(out Vector3 dockCenter, out float radius))
        {
          return TryComputeWorldBoundsScreenRect(dockCenter, radius * 0.9f, radius * 0.9f, padPx, out rect);
        }
        return false;
      }

      if (string.Equals(token, "last_segment", StringComparison.OrdinalIgnoreCase))
      {
        if (_pathDrawer != null && _pathDrawer.HasLastDrawnPiece)
        {
          return TryComputeWorldBoundsScreenRect(GridCoords.CellToWorld(_pathDrawer.LastDrawnPieceCell, 0.06f), 0.70f, 0.70f, padPx, out rect);
        }
        return TryGetTokenScreenRect("boat_1", level, padPx, out rect);
      }

      if (string.Equals(token, "anchor_cell", StringComparison.OrdinalIgnoreCase))
      {
        if (_pathDrawer != null && _pathDrawer.TryGetFirstSolutionAnchorTarget(out Cell anchorCell))
        {
          return TryComputeWorldBoundsScreenRect(GridCoords.CellToWorld(anchorCell, 0.10f), 0.72f, 0.72f, padPx, out rect);
        }
        return TryGetTokenScreenRect("boat_1", level, padPx, out rect);
      }

      return false;
    }

    private bool TryBuildMergePolyline(Level level, int fromBoatN, int toBoatN, List<Vector3> output)
    {
      BoatDef fromBoat = FindBoat(level, fromBoatN);
      BoatDef toBoat = FindBoat(level, toBoatN);
      if (fromBoat == null || toBoat == null) return false;

      output.Add(GridCoords.CellToWorld(fromBoat.Start, 0.06f));

      Cell targetMerge = default;
      bool foundMerge = false;
      if (level.Solution != null && level.Solution.Pieces != null)
      {
        for (int i = 0; i < level.Solution.Pieces.Count; i++)
        {
          PlacedPiece p = level.Solution.Pieces[i];
          if (p != null && p.Sides != null && p.Sides.Length >= 3)
          {
            targetMerge = p.Pos;
            foundMerge = true;
            break;
          }
        }
      }

      if (!foundMerge)
      {
        targetMerge = new Cell((fromBoat.Start.X + toBoat.Start.X) / 2 + 2, toBoat.Start.Y);
      }

      if (fromBoat.Start.X != targetMerge.X && fromBoat.Start.Y != targetMerge.Y)
      {
        Cell corner = new Cell(targetMerge.X, fromBoat.Start.Y);
        if (level.InBounds(corner) && level.Grid[corner.X, corner.Y].Kind != TileKind.Bank)
        {
          output.Add(GridCoords.CellToWorld(corner, 0.04f));
        }
        else
        {
          Cell alt = new Cell(fromBoat.Start.X, targetMerge.Y);
          output.Add(GridCoords.CellToWorld(alt, 0.04f));
        }
      }

      output.Add(GridCoords.CellToWorld(targetMerge, 0.06f));
      return true;
    }

    private bool TryResolveTokenWorldPos(string token, Level level, out Vector3 worldPos)
    {
      worldPos = Vector3.zero;
      if (string.IsNullOrWhiteSpace(token)) return false;

      if (TutorialConfigLoader.TryParseBoatIndex(token, out int boatN))
      {
        if (_board.BoatTransforms.TryGetValue(boatN, out Transform tr) && tr != null)
        {
          worldPos = tr.position + Vector3.up * 0.12f;
          return true;
        }
        BoatDef b = FindBoat(level, boatN);
        if (b != null)
        {
          worldPos = GridCoords.CellToWorld(b.Start, 0.06f);
          return true;
        }
        return false;
      }

      if (TutorialConfigLoader.TryParseWaterCell(token, out Cell waterCell))
      {
        if (!level.InBounds(waterCell) || level.Grid[waterCell.X, waterCell.Y].Kind == TileKind.Bank)
        {
          BoatDef b1 = FindBoat(level, 1);
          if (b1 != null)
          {
            Cell fallback = b1.Start + b1.Heading.Delta() + b1.Heading.Delta();
            worldPos = GridCoords.CellToWorld(level.InBounds(fallback) ? fallback : b1.Start, 0.04f);
            return true;
          }
        }
        worldPos = GridCoords.CellToWorld(waterCell, 0.04f);
        return true;
      }

      if (token.StartsWith("tile_kind:", StringComparison.OrdinalIgnoreCase))
      {
        string kindName = token.Substring(10);
        if (Enum.TryParse(kindName, true, out TileKind tileKind) && _board.TryGetFirstTileOfKind(tileKind, out Cell found))
        {
          float yBias = tileKind == TileKind.Hyacinth ? 0.14f : 0.06f;
          worldPos = GridCoords.CellToWorld(found, yBias);
          return true;
        }
        return false;
      }

      if (string.Equals(token, "goal", StringComparison.OrdinalIgnoreCase))
      {
        if (level.Slots != null && level.Slots.Count > 0)
        {
          worldPos = GridCoords.CellToWorld(level.Slots[0].Pos, 0.10f);
          return true;
        }
        if (_board.TryGetDockBounds(out Vector3 dockCenter, out _))
        {
          worldPos = dockCenter;
          return true;
        }
        return false;
      }

      if (string.Equals(token, "anchor_cell", StringComparison.OrdinalIgnoreCase))
      {
        if (_pathDrawer != null && _pathDrawer.TryGetFirstSolutionAnchorTarget(out Cell anchorCell))
        {
          worldPos = GridCoords.CellToWorld(anchorCell, 0.08f);
          return true;
        }
      }

      if (string.Equals(token, "last_segment", StringComparison.OrdinalIgnoreCase))
      {
        if (_pathDrawer != null && _pathDrawer.HasLastDrawnPiece)
        {
          worldPos = GridCoords.CellToWorld(_pathDrawer.LastDrawnPieceCell, 0.05f);
          return true;
        }
        BoatDef b1 = FindBoat(level, 1);
        if (b1 != null)
        {
          Cell ahead = b1.Start + b1.Heading.Delta() + b1.Heading.Delta();
          worldPos = GridCoords.CellToWorld(level.InBounds(ahead) ? ahead : b1.Start, 0.04f);
          return true;
        }
      }

      return false;
    }

    public static BoatDef FindBoat(Level level, int boatN)
    {
      if (level == null || level.Boats == null) return null;
      for (int i = 0; i < level.Boats.Count; i++)
      {
        if (level.Boats[i].N == boatN) return level.Boats[i];
      }
      return null;
    }
  }
}
