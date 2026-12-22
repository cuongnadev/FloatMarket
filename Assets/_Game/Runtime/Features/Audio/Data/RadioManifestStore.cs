using System;
using System.IO;
using UnityEngine;

namespace GheGame.Game.Audio
{
  /// <summary>Handles JSON manifest persistence for user-imported custom radio tracks.</summary>
  public sealed class RadioManifestStore
  {
    private readonly string _directory;
    private readonly string _manifestPath;

    public string StorageDirectory => _directory;

    public RadioManifestStore(string baseDirectory, string folderName = "CustomRadio", string fileName = "radio_manifest.json")
    {
      _directory = Path.Combine(baseDirectory, folderName);
      _manifestPath = Path.Combine(_directory, fileName);
    }

    public RadioManifestData Load()
    {
      try
      {
        Directory.CreateDirectory(_directory);
        if (!File.Exists(_manifestPath))
        {
          return new RadioManifestData();
        }
        string json = File.ReadAllText(_manifestPath);
        return JsonUtility.FromJson<RadioManifestData>(json) ?? new RadioManifestData();
      }
      catch (Exception)
      {
        return new RadioManifestData();
      }
    }

    public void Save(RadioManifestData data)
    {
      try
      {
        Directory.CreateDirectory(_directory);
        string json = JsonUtility.ToJson(data ?? new RadioManifestData(), true);
        File.WriteAllText(_manifestPath, json);
      }
      catch (Exception)
      {
      }
    }
  }
}
