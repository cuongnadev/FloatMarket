using System.Collections.Generic;
using UnityEngine;

namespace GheGame.Game.Audio
{
  /// <summary>
  /// Project runtime audio asset catalog (Resources/AudioLibrary.asset).
  /// Automatically synced by AudioAssetSetupEditor from Assets/Audio/Music and Assets/Audio/SFX.
  /// Serialized field names are preserved so existing AudioLibrary.asset bindings never break.
  /// </summary>
  [CreateAssetMenu(fileName = "AudioLibrary", menuName = "Float Market/Audio Library")]
  public sealed class AudioLibrary : ScriptableObject
  {
    [System.Serializable]
    public struct DefaultMusicTrack
    {
      public string id;
      public string titleLocKey;
      public string artist;
      public AudioClip clip;
    }

    [Header("Default Radio Music Tracks (streamed from Assets/Audio/Music)")]
    [SerializeField] private DefaultMusicTrack[] defaultTracks = new DefaultMusicTrack[4];

    [Header("Short Sound Effects (preloaded from Assets/Audio/SFX)")]
    [SerializeField] private AudioClip sfxClick;
    [SerializeField] private AudioClip sfxPlace;
    [SerializeField] private AudioClip sfxErase;
    [SerializeField] private AudioClip sfxBudgetEmpty;
    [SerializeField] private AudioClip sfxAnchorDrop;
    [SerializeField] private AudioClip sfxDock;
    [SerializeField] private AudioClip sfxVictory;
    [SerializeField] private AudioClip sfxFail;
    [SerializeField] private AudioClip sfxCloudWhoosh;
    [SerializeField] private AudioClip sfxCurrent;
    [SerializeField] private AudioClip sfxHyacinth;
    [SerializeField] private AudioClip sfxBell;
    [SerializeField] private AudioClip sfxGate;
    [SerializeField] private AudioClip sfxCulvert;
    [SerializeField] private AudioClip sfxCoin;

    [Header("Master Mix Gains")]
    [SerializeField] [Range(0f, 1.5f)] private float baseBgmGain = 0.36f;
    [SerializeField] [Range(0f, 1.5f)] private float baseSfxGain = 0.90f;

    public IReadOnlyList<DefaultMusicTrack> DefaultTracks => defaultTracks;
    public AudioClip SfxClick => sfxClick;
    public AudioClip SfxPlace => sfxPlace;
    public AudioClip SfxErase => sfxErase;
    public AudioClip SfxBudgetEmpty => sfxBudgetEmpty;
    public AudioClip SfxAnchorDrop => sfxAnchorDrop;
    public AudioClip SfxDock => sfxDock;
    public AudioClip SfxVictory => sfxVictory;
    public AudioClip SfxFail => sfxFail;
    public AudioClip SfxCloudWhoosh => sfxCloudWhoosh;
    public AudioClip SfxCurrent => sfxCurrent;
    public AudioClip SfxHyacinth => sfxHyacinth;
    public AudioClip SfxBell => sfxBell;
    public AudioClip SfxGate => sfxGate;
    public AudioClip SfxCulvert => sfxCulvert;
    public AudioClip SfxCoin => sfxCoin;
    public float BaseBgmGain => baseBgmGain;
    public float BaseSfxGain => baseSfxGain;

    public bool HasAllRequiredClips(int expectedMusicCount)
    {
      if (defaultTracks == null || defaultTracks.Length != expectedMusicCount) return false;
      for (int i = 0; i < defaultTracks.Length; i++)
      {
        if (defaultTracks[i].clip == null) return false;
      }

      return sfxClick != null && sfxPlace != null && sfxErase != null && sfxBudgetEmpty != null
          && sfxAnchorDrop != null && sfxDock != null && sfxVictory != null && sfxFail != null
          && sfxCloudWhoosh != null && sfxCurrent != null && sfxHyacinth != null
          && sfxBell != null && sfxGate != null && sfxCulvert != null && sfxCoin != null;
    }

#if UNITY_EDITOR
    public void EditorSync(
      DefaultMusicTrack[] tracks,
      AudioClip click,
      AudioClip place,
      AudioClip erase,
      AudioClip budgetEmpty,
      AudioClip anchorDrop,
      AudioClip dock,
      AudioClip victory,
      AudioClip fail,
      AudioClip cloudWhoosh,
      AudioClip current,
      AudioClip hyacinth,
      AudioClip bell,
      AudioClip gate,
      AudioClip culvert,
      AudioClip coin)
    {
      defaultTracks = tracks;
      sfxClick = click;
      sfxPlace = place;
      sfxErase = erase;
      sfxBudgetEmpty = budgetEmpty;
      sfxAnchorDrop = anchorDrop;
      sfxDock = dock;
      sfxVictory = victory;
      sfxFail = fail;
      sfxCloudWhoosh = cloudWhoosh;
      sfxCurrent = current;
      sfxHyacinth = hyacinth;
      sfxBell = bell;
      sfxGate = gate;
      sfxCulvert = culvert;
      sfxCoin = coin;
    }
#endif
  }
}
