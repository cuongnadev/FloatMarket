using System.Collections.Generic;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>
  /// Animates environmental life for a level (single component on BoardRoot to maximize mobile FPS):
  /// - Swells all coconut palms gently in the river breeze.
  /// - Bobs small boats and the Mother Boat smoothly while in channel edit mode.
  /// </summary>
  public sealed class AmbientBoardMotion : MonoBehaviour
  {
    private struct PalmEntry
    {
      public Transform Tr;
      public Quaternion BaseRot;
      public float Phase;
      public float Speed;
    }

    private struct BoatEntry
    {
      public Transform Tr;
      public Vector3 BasePos;
      public Quaternion BaseRot;
      public float Phase;
    }

    private readonly List<PalmEntry> _palms = new List<PalmEntry>();
    private readonly List<BoatEntry> _boats = new List<BoatEntry>();

    private bool _boatsIdleActive = true;
    private float _boatElapsed;

    public void RegisterPalm(Transform palm)
    {
      if (palm == null) return;
      _palms.Add(new PalmEntry
      {
        Tr = palm,
        BaseRot = palm.rotation,
        Phase = Random.Range(0f, Mathf.PI * 2f),
        Speed = Random.Range(1.4f, 2.2f)
      });
    }

    public void RegisterBoat(Transform boat)
    {
      if (boat == null) return;
      _boats.Add(new BoatEntry
      {
        Tr = boat,
        BasePos = boat.position,
        BaseRot = boat.rotation,
        Phase = _boats.Count * 1.15f
      });
    }

    /// <summary>Disable when simulation starts; re-enable after ResetBoatsToStart() for a seamless bobbing transition.</summary>
    public void SetBoatsIdleActive(bool active)
    {
      _boatsIdleActive = active;
      if (active)
      {
        // Re-capture current base transforms and reset phase to 0 (Sin(0) = 0)
        _boatElapsed = 0f;
        for (int i = 0; i < _boats.Count; i++)
        {
          BoatEntry entry = _boats[i];
          if (entry.Tr == null) continue;
          entry.BasePos = entry.Tr.position;
          entry.BaseRot = entry.Tr.rotation;
          _boats[i] = entry;
        }
      }
    }

    private void Update()
    {
      float time = Time.time;

      // 1. Stagger palm breeze updates across 2 frames (~30Hz smooth sway, half the CPU transform work on mobile)
      int start = Time.frameCount & 1;
      for (int i = start; i < _palms.Count; i += 2)
      {
        PalmEntry p = _palms[i];
        if (p.Tr == null) continue;
        float swayX = Mathf.Sin(time * p.Speed + p.Phase) * 2.6f;
        float swayZ = Mathf.Cos(time * p.Speed * 0.8f + p.Phase) * 2.0f;
        p.Tr.rotation = p.BaseRot * Quaternion.Euler(swayX, 0f, swayZ);
      }

      // 2. Gentle boat idle bobbing in Edit Mode
      if (!_boatsIdleActive) return;

      _boatElapsed += Time.deltaTime;
      // Smooth ramp over the first 0.35s (0 -> 1) from static pose to gentle bobbing
      float ramp = Mathf.Clamp01(_boatElapsed / 0.35f);

      for (int i = 0; i < _boats.Count; i++)
      {
        BoatEntry b = _boats[i];
        if (b.Tr == null) continue;

        float wave = Mathf.Sin(_boatElapsed * 2.6f + b.Phase) * ramp;
        Vector3 pos = b.BasePos;
        pos.y += wave * 0.011f;
        b.Tr.position = pos;

        float roll = Mathf.Cos(_boatElapsed * 2.1f + b.Phase) * 1.6f * ramp;
        b.Tr.rotation = b.BaseRot * Quaternion.Euler(roll, 0f, wave * 1.2f);
      }
    }
  }
}