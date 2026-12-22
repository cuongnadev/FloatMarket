using System;
using System.Collections.Generic;
using GheGame.Contracts.Gameplay;
using GheGame.Core;
using GheGame.Data;
using GheGame.Game;
using UnityEngine;

namespace GheGame.Composition.Providers
{
  /// <summary>Loads level JSON files from Resources/Levels behind ILevelRepository.</summary>
  public sealed class ResourcesLevelRepository : ILevelRepository
  {
    private string[] _cachedIds;

    public IReadOnlyList<string> GetAllLevelIds()
    {
      if (_cachedIds != null) return _cachedIds;

      TextAsset[] assets = Resources.LoadAll<TextAsset>("Levels");
      if (assets == null || assets.Length == 0)
      {
        GameLog.Error("[ResourcesLevelRepository] No JSON level files found in Resources/Levels/!");
        _cachedIds = new[] { "w1-01" };
        return _cachedIds;
      }

      var names = new List<string>(assets.Length);
      for (int i = 0; i < assets.Length; i++)
      {
        if (assets[i] != null && !string.IsNullOrWhiteSpace(assets[i].name))
        {
          names.Add(assets[i].name);
        }
      }

      names.Sort(CompareLevelIds);
      _cachedIds = names.ToArray();
      return _cachedIds;
    }

    public string LoadLevelJson(string levelId)
    {
      string path = "Levels/" + levelId;
      TextAsset asset = Resources.Load<TextAsset>(path);
      if (asset == null)
      {
        throw new ArgumentException($"Level file not found at Resources/{path}.json");
      }
      return asset.text;
    }

    public Level LoadLevel(string levelId)
    {
      return LevelIO.FromJson(LoadLevelJson(levelId));
    }

    private static int CompareLevelIds(string a, string b)
    {
      bool okA = TryParseWorldAndLevel(a, out int wa, out int na);
      bool okB = TryParseWorldAndLevel(b, out int wb, out int nb);
      if (okA && okB)
      {
        int cmpW = wa.CompareTo(wb);
        return cmpW != 0 ? cmpW : na.CompareTo(nb);
      }
      return string.CompareOrdinal(a, b);
    }

    private static bool TryParseWorldAndLevel(string id, out int world, out int num)
    {
      world = 0;
      num = 0;
      if (string.IsNullOrEmpty(id)) return false;
      string clean = id.TrimStart('w', 'W');
      string[] parts = clean.Split('-');
      return parts.Length == 2
          && int.TryParse(parts[0], out world)
          && int.TryParse(parts[1], out num);
    }
  }
}
