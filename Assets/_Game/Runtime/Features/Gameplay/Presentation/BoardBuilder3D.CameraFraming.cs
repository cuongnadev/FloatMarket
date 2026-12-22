using System.Collections;
using System.Collections.Generic;
using GheGame.Contracts.Assets;
using GheGame.Contracts.Cosmetics;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Gameplay;
using GheGame.Core;
using GheGame.Data;
using GheGame.Game.Economy;
using GheGame.Game.Gameplay;
using GheGame.Game.UI;
using UnityEngine;

namespace GheGame.Game.Board
{
  public partial class BoardBuilder3D : MonoBehaviour
  {
    public bool TryGetDockBounds(out Vector3 worldCenter, out float worldRadius)
    {
      if (CurrentLevel == null)
      {
        worldCenter = Vector3.zero;
        worldRadius = 1f;
        return false;
      }

      Bounds bounds = default;
      bool hasAny = false;

      if (CurrentLevel.Mother.HasValue)
      {
        bounds = new Bounds(GridCoords.CellToWorld(CurrentLevel.Mother.Value, 0.25f), Vector3.zero);
        hasAny = true;
      }
      else if (MotherTransform != null)
      {
        bounds = new Bounds(MotherTransform.position + Vector3.up * 0.25f, Vector3.zero);
        hasAny = true;
      }

      if (CurrentLevel.Slots != null)
      {
        for (int i = 0; i < CurrentLevel.Slots.Count; i++)
        {
          Vector3 slotPos = GridCoords.CellToWorld(CurrentLevel.Slots[i].Pos, 0f);
          if (!hasAny)
          {
            bounds = new Bounds(slotPos, Vector3.zero);
            hasAny = true;
          }
          else
          {
            bounds.Encapsulate(slotPos);
          }
        }
      }

      if (!hasAny)
      {
        worldCenter = Vector3.zero;
        worldRadius = 1f;
        return false;
      }

      bounds.Expand(new Vector3(1.1f, 0.8f, 1.1f));
      worldCenter = bounds.center;
      worldRadius = Mathf.Max(0.95f, Mathf.Max(bounds.extents.x, bounds.extents.z));
      return true;
    }

    private void SetupCamera(Level level)
    {
      if (_mainCam == null) _mainCam = Camera.main;
      Camera cam = _mainCam;
      if (cam == null || level == null || level.Grid == null) return;

      _lastScreenWidth = Screen.width;
      _lastScreenHeight = Screen.height;
      _lastSafeArea = Screen.safeArea;
      _cameraDirty = false;

      cam.orthographic = true;
      cam.clearFlags = CameraClearFlags.SolidColor;
      cam.backgroundColor = _activeCameraBgColor;

      cam.transform.rotation = Quaternion.Euler(cameraPitch, cameraYaw, 0f);

      Vector3 right = cam.transform.right;
      Vector3 up = cam.transform.up;

      _boatStartCells.Clear();
      if (level.Boats != null)
      {
        for (int i = 0; i < level.Boats.Count; i++) _boatStartCells.Add(level.Boats[i].Start);
      }

      float minR = float.MaxValue;
      float maxR = float.MinValue;
      float minU = float.MaxValue;
      float maxU = float.MinValue;
      float minWorldX = float.MaxValue;
      float maxWorldX = float.MinValue;
      float minWorldZ = float.MaxValue;
      float maxWorldZ = float.MinValue;
      bool foundAny = false;

      for (int y = 0; y < level.Height; y++)
      {
        for (int x = 0; x < level.Width; x++)
        {
          Tile t = level.Grid[x, y];
          if (t == null || t.Kind == TileKind.Bank) continue;

          foundAny = true;
          IncludeBoardQuad(x, y, right, up, ref minR, ref maxR, ref minU, ref maxU, ref minWorldX, ref maxWorldX, ref minWorldZ, ref maxWorldZ);

          // Reserve overhead clearance above Mother Boat (GOAL banner) and small boats so they never clip the Top HUD
          if (t.Kind == TileKind.Mother || _boatStartCells.Contains(new Cell(x, y)))
          {
            IncludePoint(GridCoords.CellToWorld(new Cell(x, y), badgeHeadroomWorldY), right, up, ref minR, ref maxR, ref minU, ref maxU);
          }
        }
      }

      ResolveViewportFractions(out float leftFrac, out float rightFrac, out float bottomFrac, out float topFrac);
      float usableH = Mathf.Max(0.25f, 1f - topFrac - bottomFrac);
      float usableW = Mathf.Max(0.30f, 1f - leftFrac - rightFrac);
      float viewportCenterXNorm = leftFrac - rightFrac;
      float viewportCenterYNorm = bottomFrac - topFrac;
      float aspect = Mathf.Max(0.25f, cam.aspect);

      float orthoSize;
      Vector3 focusPoint;
      Bounds boardBounds;

      if (foundAny)
      {
        float halfW = (maxR - minR) * 0.5f;
        float halfH = (maxU - minU) * 0.5f;

        float orthoFromH = (halfH + marginVertical) / usableH;
        float orthoFromW = (halfW + marginHorizontal) / (aspect * usableW);
        orthoSize = Mathf.Max(minOrthoSize, orthoFromH, orthoFromW);

        float centerR = (minR + maxR) * 0.5f;
        float centerU = (minU + maxU) * 0.5f;
        float targetR = centerR - viewportCenterXNorm * orthoSize * aspect;
        float targetU = centerU - viewportCenterYNorm * orthoSize;

        float det = right.x * up.z - right.z * up.x;
        if (Mathf.Abs(det) > 0.0001f)
        {
          float fx = (targetR * up.z - right.z * targetU) / det;
          float fz = (right.x * targetU - targetR * up.x) / det;
          focusPoint = new Vector3(fx, 0f, fz);
        }
        else
        {
          focusPoint = GridCoords.GridPointToWorld((level.Width - 1) * 0.5f, (level.Height - 1) * 0.5f, 0f);
        }

        boardBounds = new Bounds(
          new Vector3((minWorldX + maxWorldX) * 0.5f, 0f, (minWorldZ + maxWorldZ) * 0.5f),
          new Vector3(Mathf.Max(1f, maxWorldX - minWorldX), 1f, Mathf.Max(1f, maxWorldZ - minWorldZ)));
      }
      else
      {
        float worldW = rotateBoard90CCW ? level.Height : level.Width;
        float worldH = rotateBoard90CCW ? level.Width : level.Height;
        float halfW = (Mathf.Abs(right.x) * worldW + Mathf.Abs(right.z) * worldH) * 0.5f;
        float halfH = (Mathf.Abs(up.x) * worldW + Mathf.Abs(up.z) * worldH) * 0.5f;
        orthoSize = Mathf.Max(minOrthoSize, (halfH + marginVertical) / usableH, (halfW + marginHorizontal) / (aspect * usableW));
        focusPoint = GridCoords.GridPointToWorld((level.Width - 1) * 0.5f, (level.Height - 1) * 0.5f, 0f);
        boardBounds = new Bounds(focusPoint, new Vector3(worldW, 1f, worldH));
      }

      cam.orthographicSize = orthoSize;
      cam.transform.position = focusPoint - cam.transform.forward * 20f;

      if (cameraController != null)
      {
        cameraController.SetBaseFit(cam, focusPoint, orthoSize, boardBounds, viewportCenterXNorm, viewportCenterYNorm);
      }

      foreach (var kv in _dockMarkers)
      {
        if (kv.Value != null) kv.Value.SetCameraYaw(cameraYaw);
      }
    }

    private void IncludeBoardQuad(
      int x,
      int y,
      Vector3 right,
      Vector3 up,
      ref float minR,
      ref float maxR,
      ref float minU,
      ref float maxU,
      ref float minX,
      ref float maxX,
      ref float minZ,
      ref float maxZ)
    {
      Vector3 c00 = GridCoords.GridPointToWorld(x - 0.5f, y - 0.5f, 0f);
      Vector3 c10 = GridCoords.GridPointToWorld(x + 0.5f, y - 0.5f, 0f);
      Vector3 c01 = GridCoords.GridPointToWorld(x - 0.5f, y + 0.5f, 0f);
      Vector3 c11 = GridCoords.GridPointToWorld(x + 0.5f, y + 0.5f, 0f);

      IncludePoint(c00, right, up, ref minR, ref maxR, ref minU, ref maxU);
      IncludePoint(c10, right, up, ref minR, ref maxR, ref minU, ref maxU);
      IncludePoint(c01, right, up, ref minR, ref maxR, ref minU, ref maxU);
      IncludePoint(c11, right, up, ref minR, ref maxR, ref minU, ref maxU);

      if (c00.x < minX) minX = c00.x; if (c00.x > maxX) maxX = c00.x;
      if (c11.x < minX) minX = c11.x; if (c11.x > maxX) maxX = c11.x;
      if (c00.z < minZ) minZ = c00.z; if (c00.z > maxZ) maxZ = c00.z;
      if (c11.z < minZ) minZ = c11.z; if (c11.z > maxZ) maxZ = c11.z;
    }

    private void ResolveViewportFractions(out float leftFrac, out float rightFrac, out float bottomFrac, out float topFrac)
    {
      SafeAreaFitter.GetSafeViewportFractions(out leftFrac, out rightFrac, out bottomFrac, out topFrac);

      float screenH = Mathf.Max(1f, Screen.height);
      if ((topHudBar != null || bottomHudBar != null) && _hudCanvas == null)
      {
        _hudCanvas = topHudBar != null ? topHudBar.GetComponentInParent<Canvas>() : bottomHudBar.GetComponentInParent<Canvas>();
      }

      if ((topHudBar != null && topHudBar.gameObject.activeInHierarchy && topHudBar.rect.height <= 1f) ||
          (bottomHudBar != null && bottomHudBar.gameObject.activeInHierarchy && bottomHudBar.rect.height <= 1f))
      {
        Canvas.ForceUpdateCanvases();
      }

      Camera uiCam = (_hudCanvas != null && _hudCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        ? _hudCanvas.worldCamera
        : null;

      if (topHudBar != null && topHudBar.gameObject.activeInHierarchy && topHudBar.rect.height > 1f)
      {
        topHudBar.GetWorldCorners(_uiCorners);
        float minY = screenH;
        for (int i = 0; i < 4; i++)
        {
          float sy = uiCam != null ? RectTransformUtility.WorldToScreenPoint(uiCam, _uiCorners[i]).y : _uiCorners[i].y;
          if (sy < minY) minY = sy;
        }
        float barTopFrac = Mathf.Clamp01((screenH - minY) / screenH);
        topFrac = Mathf.Max(topFrac, barTopFrac);
      }
      else
      {
        float scale = (_hudCanvas != null && _hudCanvas.scaleFactor > 0.01f) ? _hudCanvas.scaleFactor : (screenH / 1920f);
        topFrac = Mathf.Max(topFrac, (fallbackTopHudPx * scale) / screenH);
      }

      if (bottomHudBar != null && bottomHudBar.gameObject.activeInHierarchy && bottomHudBar.rect.height > 1f)
      {
        bottomHudBar.GetWorldCorners(_uiCorners);
        float maxY = 0f;
        for (int i = 0; i < 4; i++)
        {
          float sy = uiCam != null ? RectTransformUtility.WorldToScreenPoint(uiCam, _uiCorners[i]).y : _uiCorners[i].y;
          if (sy > maxY) maxY = sy;
        }
        float barBottomFrac = Mathf.Clamp01(maxY / screenH);
        bottomFrac = Mathf.Max(bottomFrac, barBottomFrac);
      }
      else
      {
        float scale = (_hudCanvas != null && _hudCanvas.scaleFactor > 0.01f) ? _hudCanvas.scaleFactor : (screenH / 1920f);
        bottomFrac = Mathf.Max(bottomFrac, (fallbackBottomHudPx * scale) / screenH);
      }

      topFrac = Mathf.Clamp(topFrac + hudBoardGapFrac, 0f, 0.40f);
      bottomFrac = Mathf.Clamp(bottomFrac + hudBoardGapFrac, 0f, 0.45f);
    }

    private static void IncludePoint(
      Vector3 pt,
      Vector3 right,
      Vector3 up,
      ref float minR,
      ref float maxR,
      ref float minU,
      ref float maxU)
    {
      float r = Vector3.Dot(pt, right);
      float u = Vector3.Dot(pt, up);
      if (r < minR) minR = r;
      if (r > maxR) maxR = r;
      if (u < minU) minU = u;
      if (u > maxU) maxU = u;
    }

  }
}
