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
    private void BuildWaterBackdrop(int width, int height)
    {
      GameObject water = GameObject.CreatePrimitive(PrimitiveType.Cube);
      water.name = "RiverWaterPlane";
      water.transform.SetParent(_boardRoot, false);
      water.transform.position = GridCoords.GridPointToWorld((width - 1) * 0.5f, (height - 1) * 0.5f, -0.56f);
      water.transform.localScale = new Vector3(90f, 1f, 90f);
      Renderer wr = water.GetComponent<Renderer>();
      wr.sharedMaterial = _matWater;
      wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
      Destroy(water.GetComponent<Collider>());
    }

    private void BuildOuterWorldScenery(Level level)
    {
      int w = level.Width;
      int h = level.Height;

      float gxMin = -0.5f;
      float gxMax = w - 0.5f;
      float gyMin = -0.5f;
      float gyMax = h - 0.5f;
      float pad = 28f;

      SpawnGridSandSlab("OuterSand_North", gxMin - pad, gxMax + pad, gyMin - pad, gyMin);
      SpawnGridSandSlab("OuterSand_South", gxMin - pad, gxMax + pad, gyMax, gyMax + pad);
      SpawnGridSandSlab("OuterSand_West", gxMin - pad, gxMin, gyMin, gyMax);

      int exitRowY = level.Mother.HasValue ? level.Mother.Value.Y : -999;
      if (level.Mother.HasValue && level.Mother.Value.X == w - 1)
      {
        float exitGyMin = exitRowY - 0.5f;
        float exitGyMax = exitRowY + 0.5f;
        SpawnGridSandSlab("OuterSand_EastNorth", gxMax, gxMax + pad, gyMin, exitGyMin);
        SpawnGridSandSlab("OuterSand_EastSouth", gxMax, gxMax + pad, exitGyMax, gyMax);

        for (int exitX = w; exitX < w + 14; exitX++)
        {
          BuildChannelVisual(new Cell(exitX, exitRowY), new[] { Dir.W, Dir.E }, isFixed: true, _boardRoot);
        }
      }
      else
      {
        SpawnGridSandSlab("OuterSand_East", gxMax, gxMax + pad, gyMin, gyMax);
      }

      if (_prefabBank == null) return;
      EnsurePalmMaterials();

      var rng = new System.Random(level.Id != null ? level.Id.GetHashCode() : 42);
      const int maxOuterPalms = 22;
      const float minPalmSpacing = 1.95f;
      const float minPalmSpacingSqr = minPalmSpacing * minPalmSpacing;
      const int marginWest = 3;
      const int marginEast = 6;
      const int marginSide = 4;

      var candidates = new List<Cell>((w + marginWest + marginEast) * (h + marginSide * 2));
      for (int y = -marginSide; y < h + marginSide; y++)
      {
        for (int x = -marginWest; x < w + marginEast; x++)
        {
          if (x >= 0 && x < w && y >= 0 && y < h) continue;
          // Breathable shoreline buffer directly along playable river borders & exit lane
          if (x == -1 && y >= 0 && y < h) continue;
          if (y == -1 && x >= 0 && x < w) continue;
          if (y == h && x >= 0 && x < w) continue;
          if (x >= w && Mathf.Abs(y - exitRowY) <= 1) continue;
          candidates.Add(new Cell(x, y));
        }
      }

      // Deterministic Fisher-Yates shuffle for natural, balanced Mekong grove distribution
      for (int i = candidates.Count - 1; i > 0; i--)
      {
        int j = rng.Next(i + 1);
        Cell tmp = candidates[i];
        candidates[i] = candidates[j];
        candidates[j] = tmp;
      }

      int spawnedCount = 0;
      for (int i = 0; i < candidates.Count && spawnedCount < maxOuterPalms; i++)
      {
        Cell c = candidates[i];
        float px = c.X + (float)(rng.NextDouble() * 0.44 - 0.22);
        float py = c.Y + (float)(rng.NextDouble() * 0.44 - 0.22);
        if (!HasClearPalmSpacing(px, py, minPalmSpacingSqr)) continue;

        float rotY = (float)(rng.NextDouble() * 360.0);
        float tiltX = (float)(rng.NextDouble() * 4.0 + 2.5) * (rng.Next(2) == 0 ? 1f : -1f);
        float tiltZ = (float)(rng.NextDouble() * 4.0 + 2.5) * (rng.Next(2) == 0 ? 1f : -1f);
        float scale = bankScale * (float)(0.84 + rng.NextDouble() * 0.32);

        Vector3 pos = GridCoords.GridPointToWorld(px, py, -0.008f);
        GameObject palm = Instantiate(_prefabBank, pos, Quaternion.Euler(tiltX, rotY, tiltZ), _boardRoot);
        palm.transform.localScale = Vector3.one * scale;
        palm.name = $"OuterPalm_{c.X}_{c.Y}";
        ApplyPalmVisualTuning(palm, _matOuterPalmClean, castShadows: false);

        _placedPalmPoints.Add(new Vector2(px, py));
        _ambientMotion?.RegisterPalm(palm.transform);
        spawnedCount++;
      }

      ScatterOuterRiverDecor(level, rng, exitRowY);
    }

    private void ScatterOuterRiverDecor(Level level, System.Random rng, int exitRowY)
    {
      if (_prefabBankDecor == null) return;
      EnsurePalmMaterials();

      int w = level.Width;
      int h = level.Height;
      float centerX = (w - 1) * 0.5f;
      float centerY = (h - 1) * 0.5f;
      const int maxOuterDecor = 12;
      const float minDecorSpacingSqr = 2.0f * 2.0f;
      const float minPalmClearanceSqr = 0.44f * 0.44f;
      const float decorGroundY = 0.046f;
      int spawned = 0;

      // Tuck low river-stone and marigold clusters near selected outer palms for organic grouping.
      for (int i = 0; i < _placedPalmPoints.Count && spawned < 6; i += 3)
      {
        Vector2 palmPt = _placedPalmPoints[i];
        float dirX = palmPt.x - centerX;
        float dirY = palmPt.y - centerY;
        float len = Mathf.Sqrt(dirX * dirX + dirY * dirY);
        if (len < 0.01f) continue;

        float offset = 0.50f + (float)rng.NextDouble() * 0.14f;
        float angleJitter = (float)(rng.NextDouble() * 1.1 - 0.55);
        float cosJ = Mathf.Cos(angleJitter);
        float sinJ = Mathf.Sin(angleJitter);
        float nx = dirX / len;
        float ny = dirY / len;
        float dx = palmPt.x + (nx * cosJ - ny * sinJ) * offset;
        float dy = palmPt.y + (nx * sinJ + ny * cosJ) * offset;

        if (dx >= -0.3f && dx <= w - 0.7f && dy >= -0.3f && dy <= h - 0.7f) continue;
        if (dx >= w - 0.5f && Mathf.Abs(dy - exitRowY) <= 1.2f) continue;
        if (!HasClearSpacing(_placedDecorPoints, dx, dy, minDecorSpacingSqr)) continue;

        SpawnRiverDecorCluster($"OuterDecor_Grove_{i}", dx, dy, decorGroundY, (float)(0.90 + rng.NextDouble() * 0.28), (float)(rng.NextDouble() * 360.0));
        spawned++;
      }

      // Fill a few bare outer sand pockets so the frame feels warm and lived-in without clutter.
      const int marginWest = 3;
      const int marginEast = 5;
      const int marginSide = 4;
      var decorCandidates = new List<Cell>((w + marginWest + marginEast) * (h + marginSide * 2));
      for (int y = -marginSide; y < h + marginSide; y++)
      {
        for (int x = -marginWest; x < w + marginEast; x++)
        {
          if (x >= 0 && x < w && y >= 0 && y < h) continue;
          if (x >= w && Mathf.Abs(y - exitRowY) <= 1) continue;
          decorCandidates.Add(new Cell(x, y));
        }
      }

      for (int i = decorCandidates.Count - 1; i > 0; i--)
      {
        int j = rng.Next(i + 1);
        Cell tmp = decorCandidates[i];
        decorCandidates[i] = decorCandidates[j];
        decorCandidates[j] = tmp;
      }

      for (int i = 0; i < decorCandidates.Count && spawned < maxOuterDecor; i++)
      {
        Cell c = decorCandidates[i];
        float dx = c.X + (float)(rng.NextDouble() * 0.40 - 0.20);
        float dy = c.Y + (float)(rng.NextDouble() * 0.40 - 0.20);
        if (!HasClearSpacing(_placedDecorPoints, dx, dy, minDecorSpacingSqr)) continue;
        if (!HasClearSpacing(_placedPalmPoints, dx, dy, minPalmClearanceSqr)) continue;

        SpawnRiverDecorCluster($"OuterDecor_{c.X}_{c.Y}", dx, dy, decorGroundY, (float)(0.88 + rng.NextDouble() * 0.34), (float)(rng.NextDouble() * 360.0));
        spawned++;
      }
    }

    private void SpawnRiverDecorCluster(string objName, float gx, float gy, float worldY, float scale, float rotY)
    {
      Vector3 pos = GridCoords.GridPointToWorld(gx, gy, worldY);
      GameObject decor = Instantiate(_prefabBankDecor, pos, Quaternion.Euler(0f, rotY, 0f), _boardRoot);
      decor.transform.localScale = Vector3.one * scale;
      decor.name = objName;
      ApplyPalmVisualTuning(decor, _matOuterDecorClean, castShadows: false);
      _placedDecorPoints.Add(new Vector2(gx, gy));
    }

    private void EnsurePalmMaterials()
    {
      if (_matOuterPalmClean == null && _prefabBank != null)
      {
        Renderer src = _prefabBank.GetComponentInChildren<Renderer>(true);
        if (src != null && src.sharedMaterial != null)
        {
          _matOuterPalmClean = new Material(src.sharedMaterial) { name = "Mat_OuterPalm_NoOutline" };
          _matOuterPalmClean.enableInstancing = true;
          if (_matOuterPalmClean.HasProperty(PropOutlineWidth)) _matOuterPalmClean.SetFloat(PropOutlineWidth, 0f);

          _matInnerPalmClean = new Material(src.sharedMaterial) { name = "Mat_InnerPalm_SoftOutline" };
          _matInnerPalmClean.enableInstancing = true;
          if (_matInnerPalmClean.HasProperty(PropOutlineWidth)) _matInnerPalmClean.SetFloat(PropOutlineWidth, 0.004f);
        }
      }

      if (_matOuterDecorClean == null && _prefabBankDecor != null)
      {
        Renderer src = _prefabBankDecor.GetComponentInChildren<Renderer>(true);
        if (src != null && src.sharedMaterial != null)
        {
          _matOuterDecorClean = new Material(src.sharedMaterial) { name = "Mat_OuterDecor_NoOutline" };
          _matOuterDecorClean.enableInstancing = true;
          if (_matOuterDecorClean.HasProperty(PropOutlineWidth)) _matOuterDecorClean.SetFloat(PropOutlineWidth, 0f);
        }
      }
    }

    private bool HasClearPalmSpacing(float px, float py, float minSpacingSqr)
    {
      return HasClearSpacing(_placedPalmPoints, px, py, minSpacingSqr);
    }

    private static bool HasClearSpacing(List<Vector2> points, float px, float py, float minSpacingSqr)
    {
      for (int i = 0; i < points.Count; i++)
      {
        Vector2 p = points[i];
        float dx = px - p.x;
        float dy = py - p.y;
        if (dx * dx + dy * dy < minSpacingSqr) return false;
      }
      return true;
    }

    private bool IsNearAnyBoatStart(Cell cell)
    {
      foreach (Cell start in _boatStartCells)
      {
        if (Mathf.Abs(cell.X - start.X) <= 1 && Mathf.Abs(cell.Y - start.Y) <= 1)
          return true;
      }
      return false;
    }

    private static void ApplyPalmVisualTuning(GameObject palm, Material overrideMat, bool castShadows)
    {
      Renderer[] renderers = palm.GetComponentsInChildren<Renderer>(true);
      var shadowMode = castShadows
        ? UnityEngine.Rendering.ShadowCastingMode.On
        : UnityEngine.Rendering.ShadowCastingMode.Off;
      for (int i = 0; i < renderers.Length; i++)
      {
        if (overrideMat != null) renderers[i].sharedMaterial = overrideMat;
        renderers[i].shadowCastingMode = shadowMode;
      }
    }

    private bool HasAdjacentInnerPalm(Cell cell)
    {
      return _placedInnerPalmCells.Contains(new Cell(cell.X + 1, cell.Y))
          || _placedInnerPalmCells.Contains(new Cell(cell.X - 1, cell.Y))
          || _placedInnerPalmCells.Contains(new Cell(cell.X, cell.Y + 1))
          || _placedInnerPalmCells.Contains(new Cell(cell.X, cell.Y - 1));
    }

    private void SpawnGridSandSlab(string slabName, float gxMin, float gxMax, float gyMin, float gyMax)
    {
      Vector3 a = GridCoords.GridPointToWorld(gxMin, gyMin, 0f);
      Vector3 b = GridCoords.GridPointToWorld(gxMax, gyMax, 0f);
      SpawnSandSlab(
        slabName,
        Mathf.Min(a.x, b.x), Mathf.Max(a.x, b.x),
        Mathf.Min(a.z, b.z), Mathf.Max(a.z, b.z));
    }

    private void SpawnSandSlab(string slabName, float xMin, float xMax, float zMin, float zMax)
    {
      float sizeX = xMax - xMin;
      float sizeZ = zMax - zMin;
      if (sizeX <= 0.01f || sizeZ <= 0.01f) return;

      GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
      slab.name = slabName;
      slab.isStatic = true;
      slab.transform.SetParent(_staticSandRoot != null ? _staticSandRoot : _boardRoot, false);
      slab.transform.position = new Vector3((xMin + xMax) * 0.5f, -0.02f, (zMin + zMax) * 0.5f);
      slab.transform.localScale = new Vector3(sizeX, 0.14f, sizeZ);
      Renderer sr = slab.GetComponent<Renderer>();
      sr.sharedMaterial = _matBankSand;
      sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
      Destroy(slab.GetComponent<Collider>());
    }

    private void BuildTile(Cell cell, Tile tile)
    {
      Vector3 pos = GridCoords.CellToWorld(cell, 0f);

      switch (tile.Kind)
      {
        case TileKind.Bank:
          GameObject sand = GameObject.CreatePrimitive(PrimitiveType.Cube);
          sand.name = $"Sand_{cell.X}_{cell.Y}";
          sand.isStatic = true;
          sand.transform.SetParent(_staticSandRoot != null ? _staticSandRoot : _boardRoot, false);
          sand.transform.position = GridCoords.CellToWorld(cell, -0.02f);
          sand.transform.localScale = new Vector3(1.02f, 0.14f, 1.02f);
          Renderer sandRend = sand.GetComponent<Renderer>();
          sandRend.sharedMaterial = _matBankSand;
          sandRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
          Destroy(sand.GetComponent<Collider>());

          bool nearBoatStart = IsNearAnyBoatStart(cell);
          bool spawnPalm = !nearBoatStart && ((cell.X * 19 + cell.Y * 31) % 11) < 3 && !HasAdjacentInnerPalm(cell);
          if (spawnPalm && _prefabBank != null)
          {
            EnsurePalmMaterials();
            float rotY = ((cell.X * 73 + cell.Y * 37) & 3) * 90f;
            float tiltX = ((cell.X + cell.Y) % 2 == 0 ? 1f : -1f) * 3.2f;
            GameObject bank = Instantiate(_prefabBank, pos + Vector3.up * -0.006f, Quaternion.Euler(tiltX, rotY, 0f), _boardRoot);
            bank.transform.localScale = Vector3.one * (bankScale * 0.96f);
            bank.name = $"BankPalm_{cell.X}_{cell.Y}";
            ApplyPalmVisualTuning(bank, _matInnerPalmClean, castShadows: true);
            _placedInnerPalmCells.Add(cell);
            _ambientMotion?.RegisterPalm(bank.transform);
          }
          else if (_prefabBankDecor != null && (((cell.X * 29 + cell.Y * 17) & 15) < 4))
          {
            EnsurePalmMaterials();
            float rotY = ((cell.X * 53 + cell.Y * 97) % 360);
            float scale = 0.72f + ((cell.X * 13 + cell.Y * 7) & 3) * 0.06f;
            SpawnRiverDecorCluster($"BankDecor_{cell.X}_{cell.Y}", cell.X, cell.Y, 0.046f, scale, rotY);
          }
          break;

        case TileKind.Empty:
          SpawnWaterTileMarker(cell, "Empty");
          break;

        case TileKind.Channel:
        case TileKind.Merge:
          SpawnWaterTileMarker(cell, "ChannelBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot, tile.MergeOut);
          break;

        case TileKind.Hyacinth:
          SpawnWaterTileMarker(cell, "HyacinthBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot);
          _mechanicsVisuals?.SpawnHyacinth(cell, tile, _boardRoot, _prefabHyacinth);
          break;

        case TileKind.Current:
          SpawnWaterTileMarker(cell, "CurrentBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot);
          if (tile.FlowDir.HasValue)
          {
            _mechanicsVisuals?.SpawnCurrent(cell, tile.FlowDir.Value, _boardRoot, _matWaterCurrent);
          }
          break;

        case TileKind.Bell:
          SpawnWaterTileMarker(cell, "BellBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot);
          _mechanicsVisuals?.SpawnBell(cell, tile, _boardRoot, _prefabBell);
          break;

        case TileKind.Gate:
          SpawnWaterTileMarker(cell, "GateBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot);
          _mechanicsVisuals?.SpawnGate(cell, tile, _boardRoot, _prefabGate);
          break;

        case TileKind.Culvert:
          SpawnWaterTileMarker(cell, "CulvertBase");
          BuildChannelVisual(cell, tile.Sides, isFixed: true, _boardRoot);
          _mechanicsVisuals?.SpawnCulvert(cell, tile, _boardRoot, _prefabCulvert);
          break;

        case TileKind.Mother:
          BuildChannelVisual(cell, new[] { Dir.W, Dir.E }, isFixed: true, _boardRoot);
          if (_prefabMother != null)
          {
            Quaternion motherRot = Quaternion.Euler(0f, GridCoords.DirToRotationY(Dir.E), 0f);
            GameObject mother = Instantiate(_prefabMother, pos + Vector3.up * BoatWaterY, motherRot, _boardRoot);
            mother.transform.localScale = Vector3.one * motherScale;
            mother.name = "MotherBoat";
            MotherTransform = mother.transform;
            _cosmetics?.ApplyMotherMaterial(mother.transform, _activeBoatSkinId, _activeBoatSkin);
            _cosmetics?.AttachMotherBoatProp(mother.transform, _activePropId, _activePropSpec);
            _cosmetics?.AttachMotherGoalBadge(mother.transform);
            _ambientMotion?.RegisterBoat(mother.transform);
          }
          break;
      }
    }

    private void SpawnWaterTileMarker(Cell cell, string prefix)
    {
      if (_sprWaterGrid == null) return;

      var go = new GameObject($"{prefix}_{cell.X}_{cell.Y}");
      go.transform.SetParent(_boardRoot, false);
      go.transform.position = GridCoords.CellToWorld(cell, -0.048f);
      go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

      var sr = go.AddComponent<SpriteRenderer>();
      sr.sprite = _sprWaterGrid;
      sr.sortingOrder = 0;
    }

    private void SpawnBoat(BoatDef boatDef)
    {
      if (_prefabBoat == null) return;

      Vector3 pos = GridCoords.CellToWorld(boatDef.Start, BoatWaterY);
      Quaternion rot = Quaternion.Euler(0f, GridCoords.DirToRotationY(boatDef.Heading), 0f);

      GameObject boat = Instantiate(_prefabBoat, pos, rot, _boardRoot);
      boat.name = $"Boat_{boatDef.N}_{boatDef.Goods}";
      boat.transform.localScale = Vector3.one * boatScale;

      Material boatMat = _cosmetics != null
        ? _cosmetics.GetOrCreateBoatMaterial(
          _activeBoatSkinId,
          _activeBoatSkin,
          boatDef.N,
          GetBoatMaterial(boatDef.N))
        : GetBoatMaterial(boatDef.N);
      if (boatMat != null)
      {
        MeshRenderer mr = boat.GetComponentInChildren<MeshRenderer>();
        if (mr != null) mr.sharedMaterial = boatMat;
      }

      _cosmetics?.AttachSmallBoatProp(
        boat.transform,
        _activePropId,
        _activePropSpec,
        boatDef.Goods,
        _prefabPoleWatermelon,
        _prefabPolePineapple,
        poleLocalOffset,
        poleLocalScale);

      BoatTransforms[boatDef.N] = boat.transform;
      IBoatBadgeHandle badge = _cosmetics?.AttachBoatBadge(boat.transform, boatDef.N);
      if (badge != null) _boatBadges[boatDef.N] = badge;
      _ambientMotion?.RegisterBoat(boat.transform);
    }

    private Material GetBoatMaterial(int boatN)
    {
      switch (boatN)
      {
        case 1: return matBoatRed;
        case 2: return matBoatYellow;
        case 3: return matBoatBlue;
        default: return matBoatRed;
      }
    }

    private GameObject GetPolePrefab(string goods)
    {
      if (string.Equals(goods, "pineapple", System.StringComparison.OrdinalIgnoreCase))
        return _prefabPolePineapple;
      return _prefabPoleWatermelon;
    }

  }
}
