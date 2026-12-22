using System;
using System.Collections.Generic;
#if UNITY_5_3_OR_NEWER
using GheGame.Contracts.Tutorial;
using UnityEngine;
#else
using System.Text.Json;
#endif

namespace GheGame.Game.Tutorial
{
  public interface ITutorialStorage
  {
    string LoadString(string key);
    void SaveString(string key, string value);
    void DeleteKey(string key);
  }

#if UNITY_5_3_OR_NEWER
  public sealed class PlayerPrefsTutorialStorage : ITutorialStorage
  {
    public string LoadString(string key) => PlayerPrefs.GetString(key, string.Empty);

    public void SaveString(string key, string value)
    {
      PlayerPrefs.SetString(key, value ?? string.Empty);
      PlayerPrefs.Save();
    }

    public void DeleteKey(string key)
    {
      PlayerPrefs.DeleteKey(key);
      PlayerPrefs.Save();
    }
  }
#endif

  [Serializable]
  public class TutorialSaveData
  {
    public int version = 2;
    public List<string> completed_chains = new List<string>();
    public List<string> skipped_chains = new List<string>();
    public string active_chain = string.Empty;
    public int active_step_index;
  }

  /// <summary>
  /// Persists completed_chains[], skipped_chains[], active_chain, and active_step_index (B11).
  /// Guarantees exiting mid-tutorial resumes at the exact step while per-chain skip leaves future mechanics active.
  /// </summary>
  public sealed class TutorialProgressStore
#if UNITY_5_3_OR_NEWER
    : ITutorialProgressService
#endif
  {
    public const string PrefKeySave = "FloatMarket_TutorialSave_v4";
    private const string LegacyPrefKeySaveV1 = "FloatMarket_TutorialSave_v1";
    private const string LegacyPrefKeySaveV2 = "FloatMarket_TutorialSave_v2";
    private const string LegacyPrefKeySaveV3 = "FloatMarket_TutorialSave_v3";

    private readonly ITutorialStorage _storage;
    private TutorialSaveData _data = new TutorialSaveData();

    public TutorialSaveData Data => _data;
    public string ActiveChainId => _data.active_chain;
    public int ActiveStepIndex => _data.active_step_index;
    public void ClearActiveStep() => ClearActiveChain();
#if UNITY_5_3_OR_NEWER
    void ITutorialProgressService.ResetAll()
    {
      _data = new TutorialSaveData();
      ResetAll();
    }
#endif

    public TutorialProgressStore(ITutorialStorage storage)
    {
      _storage = storage ?? throw new ArgumentNullException(nameof(storage));
      Load();
    }

#if UNITY_5_3_OR_NEWER
    public TutorialProgressStore() : this(new PlayerPrefsTutorialStorage()) { }
#endif

    public void Load()
    {
      string json = _storage.LoadString(PrefKeySave);
      if (string.IsNullOrWhiteSpace(json))
      {
        _data = new TutorialSaveData();
        return;
      }

      try
      {
#if UNITY_5_3_OR_NEWER
        TutorialSaveData loaded = JsonUtility.FromJson<TutorialSaveData>(json);
#else
        var opts = new JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = true };
        TutorialSaveData loaded = JsonSerializer.Deserialize<TutorialSaveData>(json, opts);
#endif
        _data = loaded ?? new TutorialSaveData();
        if (_data.completed_chains == null) _data.completed_chains = new List<string>();
        if (_data.skipped_chains == null) _data.skipped_chains = new List<string>();
        if (_data.active_chain == null) _data.active_chain = string.Empty;
      }
      catch
      {
        _data = new TutorialSaveData();
      }
    }

    public void Save()
    {
#if UNITY_5_3_OR_NEWER
      string json = JsonUtility.ToJson(_data);
#else
      var opts = new JsonSerializerOptions { IncludeFields = true };
      string json = JsonSerializer.Serialize(_data, opts);
#endif
      _storage.SaveString(PrefKeySave, json);
    }

    public bool IsChainCompleted(string chainId) => ContainsIgnoreCase(_data.completed_chains, chainId);

    public bool IsChainSkipped(string chainId) => ContainsIgnoreCase(_data.skipped_chains, chainId);

    public bool IsChainFinished(string chainId) => IsChainCompleted(chainId) || IsChainSkipped(chainId);

    public int GetResumeStepIndex(string chainId, int stepCount)
    {
      if (stepCount <= 0) return 0;
      if (IsChainFinished(chainId)) return stepCount;
      if (string.Equals(_data.active_chain, chainId, StringComparison.Ordinal))
      {
        int idx = _data.active_step_index;
        if (idx < 0) return 0;
        return idx >= stepCount ? stepCount - 1 : idx;
      }
      return 0;
    }

    public void SetActiveStep(string chainId, int stepIndex)
    {
      if (string.IsNullOrEmpty(chainId) || IsChainFinished(chainId)) return;
      _data.active_chain = chainId;
      _data.active_step_index = stepIndex < 0 ? 0 : stepIndex;
      Save();
    }

    public void MarkChainCompleted(string chainId)
    {
      if (string.IsNullOrEmpty(chainId)) return;
      if (!ContainsIgnoreCase(_data.completed_chains, chainId))
      {
        _data.completed_chains.Add(chainId);
      }
      if (string.Equals(_data.active_chain, chainId, StringComparison.Ordinal))
      {
        _data.active_chain = string.Empty;
        _data.active_step_index = 0;
      }
      Save();
    }

    public void MarkChainSkipped(string chainId)
    {
      if (string.IsNullOrEmpty(chainId)) return;
      if (!ContainsIgnoreCase(_data.skipped_chains, chainId))
      {
        _data.skipped_chains.Add(chainId);
      }
      if (string.Equals(_data.active_chain, chainId, StringComparison.Ordinal))
      {
        _data.active_chain = string.Empty;
        _data.active_step_index = 0;
      }
      Save();
    }

    public void ClearActiveChain()
    {
      _data.active_chain = string.Empty;
      _data.active_step_index = 0;
      Save();
    }

    public void Reset()
    {
      _data = new TutorialSaveData();
      _storage.DeleteKey(PrefKeySave);
    }

    public static void ResetAll()
    {
#if UNITY_5_3_OR_NEWER
      PlayerPrefs.DeleteKey(PrefKeySave);
      PlayerPrefs.DeleteKey(LegacyPrefKeySaveV3);
      PlayerPrefs.DeleteKey(LegacyPrefKeySaveV2);
      PlayerPrefs.DeleteKey(LegacyPrefKeySaveV1);
      PlayerPrefs.Save();
#endif
    }

    private static bool ContainsIgnoreCase(List<string> list, string id)
    {
      if (list == null || string.IsNullOrEmpty(id)) return false;
      for (int i = 0; i < list.Count; i++)
      {
        if (string.Equals(list[i], id, StringComparison.Ordinal))
          return true;
      }
      return false;
    }
  }
}
