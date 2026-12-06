using UnityEngine;

namespace GheGame.Game.Audio
{
  /// <summary>
  /// Danh mục tài nguyên Audio thật của dự án (Resources/AudioLibrary.asset).
  /// Được Editor tool AudioAssetSetupEditor tự động đồng bộ từ Assets/Audio/Music và Assets/Audio/SFX.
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

    [Header("Nhạc nền mặc định cho Radio (Streaming từ Assets/Audio/Music)")]
    public DefaultMusicTrack[] defaultTracks = new DefaultMusicTrack[4];

    [Header("Hiệu ứng âm thanh ngắn (Preload từ Assets/Audio/SFX)")]
    public AudioClip sfxClick;
    public AudioClip sfxPlace;
    public AudioClip sfxErase;
    public AudioClip sfxBudgetEmpty;
    public AudioClip sfxAnchorDrop;
    public AudioClip sfxDock;
    public AudioClip sfxVictory;
    public AudioClip sfxFail;
    public AudioClip sfxCloudWhoosh;
    public AudioClip sfxTideHigh;
    public AudioClip sfxTideLow;
  }
}
