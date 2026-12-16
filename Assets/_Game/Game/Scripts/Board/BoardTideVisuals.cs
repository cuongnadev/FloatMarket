using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>
  /// Handles river surface, sand shoal elevation, water tile sprites, and smooth
  /// High/Low tide shader interpolation for BoardBuilder3D.
  /// </summary>
  public sealed class BoardTideVisuals
  {
    private static readonly int PropTideLerp = Shader.PropertyToID("_TideLerp");
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");

    private readonly MonoBehaviour _coroutineHost;
    private readonly List<Transform> _shoalSands = new List<Transform>();
    private readonly List<SpriteRenderer> _waterTileRenderers = new List<SpriteRenderer>();

    private Transform _waterPlane;
    private Material _matWater;
    private Sprite _sprWaterHigh;
    private Sprite _sprWaterLow;
    private Coroutine _tideAnimRoutine;
    private float _currentTideLerp = 1f;

    public BoardTideVisuals(MonoBehaviour coroutineHost)
    {
      _coroutineHost = coroutineHost;
    }

    public void ConfigureAssets(Material matWater, Sprite sprWaterHigh, Sprite sprWaterLow)
    {
      _matWater = matWater;
      _sprWaterHigh = sprWaterHigh;
      _sprWaterLow = sprWaterLow;
    }

    public void ResetForNewBoard()
    {
      _waterPlane = null;
      _shoalSands.Clear();
      _waterTileRenderers.Clear();
      if (_tideAnimRoutine != null && _coroutineHost != null)
      {
        _coroutineHost.StopCoroutine(_tideAnimRoutine);
        _tideAnimRoutine = null;
      }
    }

    public void SetWaterPlane(Transform waterPlane)
    {
      _waterPlane = waterPlane;
    }

    public void AddShoalSand(Transform shoal)
    {
      if (shoal != null) _shoalSands.Add(shoal);
    }

    public void AddWaterTileRenderer(SpriteRenderer renderer)
    {
      if (renderer != null) _waterTileRenderers.Add(renderer);
    }

    public void SetTideVisual(bool isHighTide, bool instant = false)
    {
      if (_tideAnimRoutine != null && _coroutineHost != null)
      {
        _coroutineHost.StopCoroutine(_tideAnimRoutine);
        _tideAnimRoutine = null;
      }

      Sprite targetSprite = isHighTide ? _sprWaterHigh : _sprWaterLow;
      if (targetSprite != null)
      {
        for (int i = 0; i < _waterTileRenderers.Count; i++)
        {
          if (_waterTileRenderers[i] != null)
            _waterTileRenderers[i].sprite = targetSprite;
        }
      }

      float targetTideLerp = isHighTide ? 1f : 0f;
      float targetWaterY = isHighTide ? -0.560f : -0.568f;
      float targetShoalY = isHighTide ? -0.0645f : -0.0465f;
      Color targetColor = isHighTide
        ? new Color(0.122f, 0.369f, 0.412f, 1f)
        : new Color(0.275f, 0.604f, 0.580f, 1f);

      if (instant || _coroutineHost == null)
      {
        ApplyTideState(targetWaterY, targetShoalY, targetColor, targetTideLerp);
      }
      else if (_coroutineHost.gameObject.activeInHierarchy)
      {
        _tideAnimRoutine = _coroutineHost.StartCoroutine(AnimateTideRoutine(targetWaterY, targetShoalY, targetColor, targetTideLerp));
      }
    }

    private IEnumerator AnimateTideRoutine(float targetWaterY, float targetShoalY, Color targetColor, float targetTideLerp)
    {
      float startWaterY = _waterPlane != null ? _waterPlane.position.y : targetWaterY;
      float startShoalY = _shoalSands.Count > 0 && _shoalSands[0] != null ? _shoalSands[0].position.y : targetShoalY;
      float startTideLerp = _currentTideLerp;
      Color startColor = (_matWater != null && _matWater.HasProperty(PropBaseColor))
        ? _matWater.GetColor(PropBaseColor)
        : targetColor;

      float duration = 0.38f;
      float elapsed = 0f;
      while (elapsed < duration)
      {
        elapsed += Time.deltaTime;
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
        ApplyTideState(
          Mathf.Lerp(startWaterY, targetWaterY, t),
          Mathf.Lerp(startShoalY, targetShoalY, t),
          Color.Lerp(startColor, targetColor, t),
          Mathf.Lerp(startTideLerp, targetTideLerp, t));
        yield return null;
      }

      ApplyTideState(targetWaterY, targetShoalY, targetColor, targetTideLerp);
      _tideAnimRoutine = null;
    }

    private void ApplyTideState(float waterY, float shoalY, Color waterColor, float tideLerp)
    {
      _currentTideLerp = tideLerp;

      if (_waterPlane != null)
      {
        Vector3 p = _waterPlane.position;
        p.y = waterY;
        _waterPlane.position = p;
      }

      if (_matWater != null)
      {
        if (_matWater.HasProperty(PropTideLerp))
        {
          _matWater.SetFloat(PropTideLerp, tideLerp);
        }
        else if (_matWater.HasProperty(PropBaseColor))
        {
          _matWater.SetColor(PropBaseColor, waterColor);
        }
      }

      for (int i = 0; i < _shoalSands.Count; i++)
      {
        if (_shoalSands[i] == null) continue;
        Vector3 p = _shoalSands[i].position;
        p.y = shoalY;
        _shoalSands[i].position = p;
      }
    }
  }
}
