using System;
using System.Collections.Generic;
using GheGame.Contracts.Audio;
using GheGame.Contracts.Navigation;
using GheGame.Contracts.Tutorial;
using GheGame.Core;
using GheGame.Game.Board;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GheGame.Game.Gameplay
{
  public partial class PathDrawerInput : MonoBehaviour
  {
    // ==================== CURSOR & ACTIVE STROKE TIP MARKERS ====================

    private void CreateCursorHighlight()
    {
      if (_cursorSprite == null) _cursorSprite = CreateCursorFrameSprite(128);
      _cursorObj = new GameObject("TileCursorHighlight");
      _cursorObj.transform.SetParent(transform, false);
      _cursorObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

      _cursorSr = _cursorObj.AddComponent<SpriteRenderer>();
      _cursorSr.sprite = _cursorSprite;
      _cursorSr.sortingOrder = 4;
      _cursorObj.SetActive(false);
    }

    private void CreateHeadMarker()
    {
      if (_headSprite == null) _headSprite = CreateHeadRingSprite(128);
      _headObj = new GameObject("ActiveStrokeHeadMarker");
      _headObj.transform.SetParent(transform, false);
      _headObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

      _headSr = _headObj.AddComponent<SpriteRenderer>();
      _headSr.sprite = _headSprite;
      _headSr.sortingOrder = 5;
      _headObj.SetActive(false);
    }

    private void HideCursor()
    {
      if (_cursorObj != null && _cursorObj.activeSelf)
        _cursorObj.SetActive(false);
      _cursorHasTarget = false;
    }

    private void HideHeadMarker()
    {
      if (_headObj != null && _headObj.activeSelf)
        _headObj.SetActive(false);
    }

    private void UpdateHeadMarker(Vector3 hitWorld)
    {
      if (_headObj == null || _headSr == null || !_hasLastCell) return;

      Vector3 cellCenter = GridCoords.CellToWorld(_lastCell, -0.039f);
      if (!_headObj.activeSelf)
      {
        _headObj.transform.position = cellCenter;
        _headObj.SetActive(true);
      }
      else
      {
        _headObj.transform.position = Vector3.Lerp(_headObj.transform.position, cellCenter, Mathf.Clamp01(Time.deltaTime * 34f));
      }

      float rotY = _lastHeading.HasValue ? GridCoords.DirToRotationY(_lastHeading.Value) : GridCoords.WorldRotationOffsetY;
      Vector2 delta = new Vector2(hitWorld.x - cellCenter.x, hitWorld.z - cellCenter.z);
      if (delta.sqrMagnitude > 0.018f)
      {
        rotY = Mathf.Atan2(-delta.y, delta.x) * Mathf.Rad2Deg;
      }

      _headObj.transform.rotation = Quaternion.Euler(90f, rotY, 0f);
      float pulse = 0.88f + Mathf.Sin(Time.unscaledTime * 11f) * 0.06f;
      _headObj.transform.localScale = new Vector3(pulse, pulse, 1f);
      _headSr.color = _engine.IsStrokeBacktracking ? HeadColorRetract : HeadColorForward;
    }

    private void UpdateCursorHighlight()
    {
      if (_cursorObj == null || _cursorSr == null) return;

      bool pointerActive = !Application.isMobilePlatform || _isDragging || Input.touchCount > 0;
      if (!pointerActive || (!_isDragging && IsPointerOverUI()))
      {
        HideCursor();
        return;
      }

      if (!TryRaycastWorld(out Vector3 hitWorld, out Cell rawCell) || !board.CurrentLevel.InBounds(rawCell))
      {
        HideCursor();
        return;
      }

      Cell displayCell = (_isDragging && _hasLastCell && !TryResolveDragCell(hitWorld, rawCell, out _)) ? _lastCell : rawCell;
      if (!TryGetCursorColor(displayCell, out Color col))
      {
        HideCursor();
        return;
      }

      Vector3 targetWorld = GridCoords.CellToWorld(displayCell, -0.041f);
      if (!_cursorObj.activeSelf || !_cursorHasTarget)
      {
        _cursorObj.transform.position = targetWorld;
        _cursorObj.SetActive(true);
        _cursorHasTarget = true;
      }
      else
      {
        _cursorObj.transform.position = Vector3.Lerp(_cursorObj.transform.position, targetWorld, Mathf.Clamp01(Time.deltaTime * 28f));
      }

      float pulse = 0.96f + Mathf.Sin(Time.unscaledTime * 7f) * 0.035f;
      _cursorObj.transform.localScale = new Vector3(pulse, pulse, 1f);
      _cursorSr.color = col;
    }

    private bool TryGetCursorColor(Cell cell, out Color color)
    {
      Level level = board.CurrentLevel;
      Tile tile = level.Grid[cell.X, cell.Y];

      bool eraseMode = _isDragging ? (_strokeIsErase || _engine.IsStrokeBacktracking) : (CurrentMode == EditToolMode.Erase);
      if (eraseMode)
      {
        if (_engine.HasAnchorAt(cell) || _engine.TryGetPlacedPiece(cell, out _))
        {
          color = CursorColorErase;
          return true;
        }
        color = default;
        return false;
      }

      if (CurrentMode == EditToolMode.Anchor)
      {
        if (_engine.HasAnchorAt(cell) || _engine.CanPlaceAnchorAt(cell))
        {
          color = (_engine.HasAnchorAt(cell) || AnchorsRemaining > 0) ? CursorColorAnchor : CursorColorWarn;
          return true;
        }
        color = default;
        return false;
      }

      // Place mode: highlight empty cells and subtly highlight boat bows / open fixed channels as drag hints
      if (tile.Kind == TileKind.Empty)
      {
        bool canModify = _engine.TryGetPlacedPiece(cell, out _) || TotalRemaining > 0;
        color = canModify ? CursorColorPlace : CursorColorWarn;
        return true;
      }

      if (_engine.IsBoatStartCell(cell) || _engine.IsOpenFixedChannelEnd(cell))
      {
        color = CursorColorBoatHint;
        return true;
      }

      color = default;
      return false;
    }

    private bool TryResolveDragCell(Vector3 hitWorld, Cell rawCell, out Cell resolvedCell)
    {
      if (!_hasLastCell || rawCell == _lastCell)
      {
        resolvedCell = rawCell;
        return false;
      }

      Vector3 lastCenter = GridCoords.CellToWorld(_lastCell, hitWorld.y);
      float dx = Mathf.Abs(hitWorld.x - lastCenter.x);
      float dz = Mathf.Abs(hitWorld.z - lastCenter.z);
      if (dx <= DragCellHysteresisHalfWidth && dz <= DragCellHysteresisHalfWidth)
      {
        resolvedCell = _lastCell;
        return false;
      }

      resolvedCell = rawCell;
      return true;
    }

    private static Sprite CreateCursorFrameSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      var pixels = new Color32[size * size];
      for (int y = 0; y < size; y++)
      {
        float ny = Mathf.Abs((y / (float)(size - 1)) * 2f - 1f);
        for (int x = 0; x < size; x++)
        {
          float nx = Mathf.Abs((x / (float)(size - 1)) * 2f - 1f);

          float cornerR = 0.22f;
          float bx = Mathf.Max(nx - (0.92f - cornerR), 0f);
          float by = Mathf.Max(ny - (0.92f - cornerR), 0f);
          float sd = Mathf.Sqrt(bx * bx + by * by) - cornerR;

          float outerMask = Mathf.Clamp01(-sd / 0.045f);
          float ringMask = Mathf.Clamp01(1f - Mathf.Abs(sd + 0.045f) / 0.055f);
          float fillMask = outerMask * 0.16f;
          float alpha = Mathf.Clamp01(Mathf.Max(ringMask * 0.92f, fillMask) * outerMask);

          pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static Sprite CreateHeadRingSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      var pixels = new Color32[size * size];
      for (int y = 0; y < size; y++)
      {
        float ny = (y / (float)(size - 1)) * 2f - 1f;
        for (int x = 0; x < size; x++)
        {
          float nx = (x / (float)(size - 1)) * 2f - 1f;
          float r = Mathf.Sqrt(nx * nx + ny * ny);

          float ringAlpha = Mathf.Clamp01(1f - Mathf.Abs(r - 0.50f) / 0.09f);
          float fillAlpha = Mathf.Clamp01((0.46f - r) / 0.10f) * 0.22f;

          // Forward-pointing chevron along +X (outside ring at r ~ 0.66..0.90)
          float ax = nx - 0.72f;
          float chev = Mathf.Abs(ax + Mathf.Abs(ny) * 0.75f - 0.08f);
          float arrowMask = (nx > 0.54f && Mathf.Abs(ny) < 0.28f) ? Mathf.Clamp01(1f - chev / 0.085f) : 0f;

          float alpha = Mathf.Clamp01(Mathf.Max(ringAlpha, Mathf.Max(fillAlpha, arrowMask)));
          pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

  }
}
