using UnityEngine;

namespace GheGame.Game.Audio
{
  /// <summary>
  /// Project runtime audio asset catalog (Resources/AudioLibrary.asset).
  /// Automatically synced by AudioAssetSetupEditor from Assets/Audio/Music and Assets/Audio/SFX.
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
    public DefaultMusicTrack[] defaultTracks = new DefaultMusicTrack[4];

    [Header("Short Sound Effects (preloaded from Assets/Audio/SFX)")]
    public AudioClip sfxClick;
    public AudioClip sfxPlace;
    public AudioClip sfxErase;
    public AudioClip sfxBudgetEmpty;
    public AudioClip sfxAnchorDrop;
    public AudioClip sfxDock;
    public AudioClip sfxVictory;
    public AudioClip sfxFail;
    public AudioClip sfxCloudWhoosh;
    public AudioClip sfxCurrent;
    public AudioClip sfxHyacinth;
    public AudioClip sfxBell;
    public AudioClip sfxGate;
    public AudioClip sfxCulvert;
    public AudioClip sfxCoin;

    [Header("Master Mix Gains")]
    [Range(0f, 1.5f)] public float baseBgmGain = 0.36f;
    [Range(0f, 1.5f)] public float baseSfxGain = 0.90f;
  }
}
