using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GheGame.Game.Gameplay
{
  /// <summary>
  /// Manages tactile visual feedback (Game Feel / Juice) during gameplay:
  /// - Elastic pop when placing/rotating channel tiles or dropping 3D Anchors (preserving baseScale)
  /// - Expanding water ripples on channel edits and trailing boat wakes
  /// - Dock squish-and-pop + golden star burst on successful boat docking
  /// - Light camera shake, boat wobble, red warning ripple, and floating 3D alert icon on failure
  /// </summary>
  public sealed class GameplayVFX : MonoBehaviour
  {
    private static GameplayVFX _instance;

    public static bool IsShakingCamera => _instance != null && _instance._isShakingCam;

    private static GameplayVFX Instance
    {
      get
      {
        if (_instance == null)
        {
          var go = new GameObject("GameplayVFX_System");
          _instance = go.AddComponent<GameplayVFX>();
          _instance.InitSprites();
        }
        return _instance;
      }
    }

    private static Sprite _rippleSprite;
    private static Sprite _starSprite;
    private static Sprite _petalSprite;
    private static Sprite _fireflySprite;

    private static Color _activeRippleColor = new Color(0.95f, 0.99f, 1f, 1f);
    private static Color _activeParticleColor = new Color(1f, 0.92f, 0.42f, 1f);
    private static string _activeParticleShape = "star";
    private static float _activeRippleAlphaScale = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      _instance = null;
      _rippleSprite = null;
      _starSprite = null;
      _petalSprite = null;
      _fireflySprite = null;
      _activeRippleColor = new Color(0.95f, 0.99f, 1f, 1f);
      _activeParticleColor = new Color(1f, 0.92f, 0.42f, 1f);
      _activeParticleShape = "star";
      _activeRippleAlphaScale = 1f;
    }

    private readonly Dictionary<Transform, Coroutine> _scaleRoutines = new Dictionary<Transform, Coroutine>();
    private readonly Dictionary<Transform, Vector3> _originalScales = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, Coroutine> _wobbleRoutines = new Dictionary<Transform, Coroutine>();
    private readonly Dictionary<Transform, Quaternion> _originalRots = new Dictionary<Transform, Quaternion>();
    private readonly List<SpriteRenderer> _activeAlertPopups = new List<SpriteRenderer>(4);
    private readonly Dictionary<SpriteRenderer, Coroutine> _activeAlertRoutines = new Dictionary<SpriteRenderer, Coroutine>(4);
    private readonly Stack<SpriteRenderer> _ripplePool = new Stack<SpriteRenderer>(16);
    private readonly Stack<SpriteRenderer> _starPool = new Stack<SpriteRenderer>(12);
    private readonly Stack<SpriteRenderer> _alertPool = new Stack<SpriteRenderer>(4);

    private const int MaxRipplePool = 24;
    private const int MaxStarPool = 16;
    private const int MaxAlertPool = 4;

    private Camera _mainCam;
    private Coroutine _camShakeRoutine;
    private Vector3 _camOrigin;
    private bool _isShakingCam;

    private void OnDestroy()
    {
      if (_instance == this) _instance = null;
    }

    private void InitSprites()
    {
      if (_rippleSprite == null) _rippleSprite = CreateRingSprite(128);
      if (_starSprite == null) _starSprite = CreateStarSprite(64);
      if (_petalSprite == null) _petalSprite = CreatePetalSprite(64);
      if (_fireflySprite == null) _fireflySprite = CreateFireflySprite(64);
    }

    /// <summary>Configures active wake ripple color and dock celebration burst style from Shop loadout.</summary>
    public static void ApplyWakeVfxSpec(Economy.WakeVfxSpec spec)
    {
      if (spec == null)
      {
        _activeRippleColor = new Color(0.95f, 0.99f, 1f, 1f);
        _activeParticleColor = new Color(1f, 0.92f, 0.42f, 1f);
        _activeParticleShape = "star";
        _activeRippleAlphaScale = 1f;
        return;
      }

      if (ColorUtility.TryParseHtmlString(spec.rippleHex, out Color rip))
        _activeRippleColor = rip;
      else
        _activeRippleColor = new Color(0.95f, 0.99f, 1f, 1f);

      if (ColorUtility.TryParseHtmlString(spec.particleHex, out Color part))
        _activeParticleColor = part;
      else
        _activeParticleColor = new Color(1f, 0.92f, 0.42f, 1f);

      _activeParticleShape = string.IsNullOrEmpty(spec.particleShape) ? "star" : spec.particleShape;
      _activeRippleAlphaScale = Mathf.Clamp(spec.rippleAlpha > 0f ? spec.rippleAlpha / 0.55f : 1f, 0.8f, 1.35f);
    }

    private Camera GetMainCamera()
    {
      if (_mainCam == null) _mainCam = Camera.main;
      return _mainCam;
    }

    public static void PopTrack(Transform target)
    {
      if (target == null) return;
      Instance.StartCoroutine(Instance.PopTrackRoutine(target));
    }

    /// <summary>Shrinks and destroys a channel tile smoothly when the player backtracks or erases.</summary>
    public static void ShrinkAndDestroyTrack(GameObject target, SpriteRenderer cachedRenderer = null)
    {
      if (target == null) return;
      Instance.StartCoroutine(Instance.ShrinkDestroyRoutine(target, cachedRenderer));
    }

    /// <summary>Drops a 3D Anchor from above onto the river surface, triggering water ripple and bounce.</summary>
    public static void DropAnchor(Transform target, Vector3 waterRipplePos)
    {
      if (target == null) return;
      Instance.StartCoroutine(Instance.DropAnchorRoutine(target, waterRipplePos));
    }

    public static void SpawnWaterRipple(
      Vector3 worldPos,
      float maxScale = 1.15f,
      float duration = 0.40f,
      float alpha = 0.65f,
      Color? tint = null,
      int sortingOrder = 2)
    {
      Color resolvedTint;
      if (tint.HasValue)
      {
        resolvedTint = tint.Value;
      }
      else
      {
        resolvedTint = _activeRippleColor;
        resolvedTint.a = Mathf.Clamp01(alpha * _activeRippleAlphaScale);
      }

      Instance.StartCoroutine(Instance.RippleRoutine(
        worldPos,
        maxScale,
        duration,
        resolvedTint,
        sortingOrder));
    }

    public static void PlayDockCelebration(Transform boat, Transform mother)
    {
      if (boat != null)
      {
        Instance.StartPunchScale(boat, peakMult: 1.22f, duration: 0.22f);
        Instance.SpawnStarBurst(boat.position + Vector3.up * 0.22f, count: 6);
        SpawnWaterRipple(new Vector3(boat.position.x, -0.042f, boat.position.z), maxScale: 1.35f, duration: 0.45f, alpha: 0.75f);
      }
      if (mother != null)
      {
        Instance.StartPunchScale(mother, peakMult: 1.12f, duration: 0.22f);
      }
    }

    /// <summary>Emits a subtle pooled ambient wake/sparkle particle burst for Shop Wake VFX live previewing.</summary>
    public static void SpawnAmbientBurst(Vector3 worldPos, int count = 2)
    {
      if (count <= 0) return;
      Instance.SpawnStarBurst(worldPos, count);
    }

    public static void PlayFailImpact(Transform failBoat, Vector3 failCellWorldPos, Sprite alertIcon = null)
    {
      Instance.StartCameraShake(intensity: 0.14f, duration: 0.24f);

      if (failBoat != null)
      {
        Instance.StartBoatWobble(failBoat, angleDeg: 18f, duration: 0.34f);
      }

      Color alertRed = new Color(0.92f, 0.25f, 0.20f, 0.90f);
      SpawnWaterRipple(failCellWorldPos, maxScale: 1.25f, duration: 0.45f, alpha: 0.90f, tint: alertRed, sortingOrder: 5);
      Instance.StartCoroutine(Instance.DelayedRipple(failCellWorldPos, 0.12f, 1.45f, 0.45f, alertRed, 5));

      if (alertIcon != null)
      {
        SpriteRenderer alertSr = Instance.RentAlertIcon(failCellWorldPos, alertIcon);
        Instance._activeAlertPopups.Add(alertSr);
        Instance._activeAlertRoutines[alertSr] = Instance.StartCoroutine(Instance.FailAlertPopupRoutine(alertSr, failCellWorldPos, alertIcon));
      }
    }

    public static void CancelBoatAnimations()
    {
      if (_instance == null) return;

      foreach (var kv in _instance._wobbleRoutines)
      {
        if (kv.Value != null) _instance.StopCoroutine(kv.Value);
        if (kv.Key != null && _instance._originalRots.TryGetValue(kv.Key, out Quaternion rot))
          kv.Key.rotation = rot;
      }
      _instance._wobbleRoutines.Clear();
      _instance._originalRots.Clear();

      foreach (var kv in _instance._scaleRoutines)
      {
        if (kv.Value != null) _instance.StopCoroutine(kv.Value);
        if (kv.Key != null && _instance._originalScales.TryGetValue(kv.Key, out Vector3 sc))
          kv.Key.localScale = sc;
      }
      _instance._scaleRoutines.Clear();
      _instance._originalScales.Clear();

      for (int i = _instance._activeAlertPopups.Count - 1; i >= 0; i--)
      {
        SpriteRenderer sr = _instance._activeAlertPopups[i];
        if (sr != null && _instance._activeAlertRoutines.TryGetValue(sr, out Coroutine co) && co != null)
        {
          _instance.StopCoroutine(co);
        }
        _instance.ReturnAlertIcon(sr);
      }
      _instance._activeAlertPopups.Clear();
      _instance._activeAlertRoutines.Clear();
    }

    private SpriteRenderer RentAlertIcon(Vector3 cellWorldPos, Sprite icon)
    {
      SpriteRenderer sr = null;
      while (_alertPool.Count > 0 && sr == null)
      {
        sr = _alertPool.Pop();
      }
      if (sr == null)
      {
        var go = new GameObject("FX_FailAlertIcon");
        go.transform.SetParent(transform, false);
        sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 35;
      }

      sr.sprite = icon;
      sr.color = Color.white;
      sr.transform.position = new Vector3(cellWorldPos.x, 0.78f, cellWorldPos.z);
      sr.transform.localScale = Vector3.zero;
      sr.gameObject.SetActive(true);
      return sr;
    }

    private void ReturnAlertIcon(SpriteRenderer sr)
    {
      _activeAlertPopups.Remove(sr);
      if (sr == null) return;
      _activeAlertRoutines.Remove(sr);
      sr.gameObject.SetActive(false);
      if (_alertPool.Count < MaxAlertPool) _alertPool.Push(sr);
      else Destroy(sr.gameObject);
    }

    private IEnumerator FailAlertPopupRoutine(SpriteRenderer sr, Vector3 cellWorldPos, Sprite icon)
    {
      Vector3 basePos = new Vector3(cellWorldPos.x, 0.78f, cellWorldPos.z);

      // Normalize alert icon display width to ~0.72 world units regardless of source pixel resolution
      float spriteMaxDim = Mathf.Max(0.1f, Mathf.Max(icon.bounds.size.x, icon.bounds.size.y));
      float targetScale = 0.72f / spriteMaxDim;

      // Phase 1: Elastic bounce pop-in (0.24s)
      float popDuration = 0.24f;
      float elapsed = 0f;
      while (elapsed < popDuration)
      {
        if (sr == null || !sr.gameObject.activeSelf) yield break;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / popDuration);
        float back = 1f + 2.7f * Mathf.Pow(t - 1f, 3f) + 1.7f * Mathf.Pow(t - 1f, 2f);
        sr.transform.localScale = Vector3.one * (targetScale * Mathf.Max(0f, back));
        sr.transform.position = basePos + Vector3.up * Mathf.Lerp(-0.22f, 0f, t);
        Camera cam = GetMainCamera();
        if (cam != null) sr.transform.rotation = cam.transform.rotation;
        yield return null;
      }

      // Phase 2: Gentle attention bobbing hold (1.6s)
      float holdDuration = 1.6f;
      elapsed = 0f;
      while (elapsed < holdDuration)
      {
        if (sr == null || !sr.gameObject.activeSelf) yield break;
        elapsed += Time.deltaTime;
        float bob = Mathf.Sin(elapsed * 7.5f) * 0.055f;
        float pulse = 1f + Mathf.Sin(elapsed * 10f) * 0.05f;
        sr.transform.position = basePos + Vector3.up * bob;
        sr.transform.localScale = Vector3.one * (targetScale * pulse);
        Camera cam = GetMainCamera();
        if (cam != null) sr.transform.rotation = cam.transform.rotation;
        yield return null;
      }

      // Phase 3: Smooth shrink & fade out (0.28s)
      float fadeDuration = 0.28f;
      elapsed = 0f;
      while (elapsed < fadeDuration)
      {
        if (sr == null || !sr.gameObject.activeSelf) yield break;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / fadeDuration);
        sr.transform.localScale = Vector3.one * (targetScale * Mathf.Lerp(1f, 0.35f, t));
        sr.transform.position = basePos + Vector3.up * (t * 0.20f);
        Color c = sr.color;
        c.a = 1f - t;
        sr.color = c;
        Camera cam = GetMainCamera();
        if (cam != null) sr.transform.rotation = cam.transform.rotation;
        yield return null;
      }

      ReturnAlertIcon(sr);
    }

    private IEnumerator PopTrackRoutine(Transform target)
    {
      Vector3 baseScale = target.localScale;
      float duration = 0.18f;
      float elapsed = 0f;

      while (elapsed < duration)
      {
        if (target == null) yield break;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float back = 1f + 2.4f * Mathf.Pow(t - 1f, 3f) + 1.4f * Mathf.Pow(t - 1f, 2f);
        float s = Mathf.LerpUnclamped(0.35f, 1f, back);
        target.localScale = baseScale * s;
        yield return null;
      }

      if (target != null) target.localScale = baseScale;
    }

    private IEnumerator ShrinkDestroyRoutine(GameObject target, SpriteRenderer cachedRenderer)
    {
      if (target == null) yield break;
      Transform tr = target.transform;
      Vector3 startScale = tr.localScale;
      SpriteRenderer sr = cachedRenderer != null ? cachedRenderer : target.GetComponentInChildren<SpriteRenderer>();
      Color startCol = sr != null ? sr.color : Color.white;

      float duration = 0.11f;
      float elapsed = 0f;
      while (elapsed < duration)
      {
        if (target == null) yield break;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float s = Mathf.Lerp(1f, 0.22f, t * t);
        tr.localScale = startScale * s;
        if (sr != null)
        {
          Color c = startCol;
          c.a = startCol.a * (1f - t);
          sr.color = c;
        }
        yield return null;
      }

      if (target != null) Destroy(target);
    }

    private IEnumerator DropAnchorRoutine(Transform target, Vector3 waterRipplePos)
    {
      Vector3 endPos = target.position;
      Vector3 startPos = endPos + Vector3.up * 1.15f;
      Vector3 baseScale = target.localScale;

      float dropTime = 0.16f;
      float elapsed = 0f;
      while (elapsed < dropTime)
      {
        if (target == null) yield break;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / dropTime);
        float easeIn = t * t;

        target.position = Vector3.Lerp(startPos, endPos, easeIn);
        target.localScale = new Vector3(
          baseScale.x * Mathf.Lerp(0.88f, 0.94f, t),
          baseScale.y * Mathf.Lerp(1.18f, 1.08f, t),
          baseScale.z * Mathf.Lerp(0.88f, 0.94f, t));
        yield return null;
      }

      if (target == null) yield break;
      target.position = endPos;

      SpawnWaterRipple(waterRipplePos, maxScale: 1.30f, duration: 0.44f, alpha: 0.80f);
      StartCoroutine(DelayedRipple(waterRipplePos, 0.08f, 0.85f, 0.34f, new Color(0.95f, 0.99f, 1f, 0.55f), 2));

      float bounceTime = 0.15f;
      elapsed = 0f;
      while (elapsed < bounceTime)
      {
        if (target == null) yield break;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / bounceTime);
        float wave = Mathf.Sin(t * Mathf.PI);

        target.localScale = new Vector3(
          baseScale.x * (1f + wave * 0.22f),
          baseScale.y * (1f - wave * 0.24f),
          baseScale.z * (1f + wave * 0.22f));
        yield return null;
      }

      if (target != null) target.localScale = baseScale;
    }

    private IEnumerator DelayedRipple(Vector3 pos, float delay, float maxScale, float duration, Color color, int order)
    {
      float waited = 0f;
      while (waited < delay)
      {
        waited += Time.deltaTime;
        yield return null;
      }
      StartCoroutine(RippleRoutine(pos, maxScale, duration, color, order));
    }

    private SpriteRenderer RentRipple(Vector3 worldPos, int sortingOrder, Color startColor)
    {
      SpriteRenderer sr = null;
      while (_ripplePool.Count > 0 && sr == null)
      {
        sr = _ripplePool.Pop();
      }
      if (sr == null)
      {
        var go = new GameObject("FX_WaterRipple");
        go.transform.SetParent(transform, false);
        sr = go.AddComponent<SpriteRenderer>();
      }

      sr.sprite = _rippleSprite;
      sr.sortingOrder = sortingOrder;
      sr.color = startColor;
      Transform tr = sr.transform;
      tr.position = worldPos;
      tr.rotation = Quaternion.Euler(90f, 0f, 0f);
      sr.gameObject.SetActive(true);
      return sr;
    }

    private void ReturnRipple(SpriteRenderer sr)
    {
      if (sr == null) return;
      sr.gameObject.SetActive(false);
      if (_ripplePool.Count < MaxRipplePool) _ripplePool.Push(sr);
      else Destroy(sr.gameObject);
    }

    private IEnumerator RippleRoutine(Vector3 worldPos, float maxScale, float duration, Color startColor, int sortingOrder)
    {
      SpriteRenderer sr = RentRipple(worldPos, sortingOrder, startColor);
      Transform tr = sr.transform;

      float startScale = maxScale * 0.22f;
      float elapsed = 0f;

      while (elapsed < duration)
      {
        if (sr == null) yield break;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float easeOut = 1f - Mathf.Pow(1f - t, 2.5f);

        float s = Mathf.Lerp(startScale, maxScale, easeOut);
        tr.localScale = new Vector3(s, s, 1f);

        Color c = startColor;
        c.a = startColor.a * (1f - t);
        sr.color = c;
        yield return null;
      }

      ReturnRipple(sr);
    }

    private void SpawnStarBurst(Vector3 origin, int count)
    {
      for (int i = 0; i < count; i++)
      {
        float angle = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
        Vector3 dir = new Vector3(Mathf.Cos(angle) * 0.55f, Random.Range(0.75f, 1.15f), Mathf.Sin(angle) * 0.55f);
        StartCoroutine(StarParticleRoutine(origin, dir, Random.Range(0.38f, 0.52f)));
      }
    }

    private SpriteRenderer RentStar(Vector3 origin, Color baseCol)
    {
      SpriteRenderer sr = null;
      while (_starPool.Count > 0 && sr == null)
      {
        sr = _starPool.Pop();
      }
      if (sr == null)
      {
        var go = new GameObject("FX_DockStar");
        go.transform.SetParent(transform, false);
        sr = go.AddComponent<SpriteRenderer>();
      }

      sr.sprite = GetActiveParticleSprite();
      sr.sortingOrder = 20;
      sr.color = baseCol;
      sr.transform.position = origin;
      sr.transform.localScale = Vector3.zero;
      sr.gameObject.SetActive(true);
      return sr;
    }

    private void ReturnStar(SpriteRenderer sr)
    {
      if (sr == null) return;
      sr.gameObject.SetActive(false);
      if (_starPool.Count < MaxStarPool) _starPool.Push(sr);
      else Destroy(sr.gameObject);
    }

    private IEnumerator StarParticleRoutine(Vector3 origin, Vector3 velocity, float duration)
    {
      Color baseCol = _activeParticleColor;
      baseCol.a = 1f;
      SpriteRenderer sr = RentStar(origin, baseCol);
      Transform tr = sr.transform;

      float maxScale = Random.Range(0.24f, 0.36f);
      float elapsed = 0f;

      while (elapsed < duration)
      {
        if (sr == null) yield break;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);

        Vector3 pos = origin + velocity * (t * 0.85f) + Vector3.down * (0.45f * t * t);
        tr.position = pos;

        Camera cam = GetMainCamera();
        if (cam != null) tr.rotation = cam.transform.rotation;

        float s = t < 0.25f
          ? Mathf.Lerp(0f, maxScale, t / 0.25f)
          : Mathf.Lerp(maxScale, 0f, (t - 0.25f) / 0.75f);
        tr.localScale = Vector3.one * s;

        Color c = baseCol;
        c.a = 1f - t * t;
        sr.color = c;
        yield return null;
      }

      ReturnStar(sr);
    }

    private void StartPunchScale(Transform target, float peakMult, float duration)
    {
      if (_scaleRoutines.TryGetValue(target, out Coroutine running) && running != null)
      {
        StopCoroutine(running);
        if (_originalScales.TryGetValue(target, out Vector3 saved))
          target.localScale = saved;
      }
      else
      {
        _originalScales[target] = target.localScale;
      }

      _scaleRoutines[target] = StartCoroutine(PunchScaleRoutine(target, peakMult, duration));
    }

    private IEnumerator PunchScaleRoutine(Transform target, float peakMult, float duration)
    {
      Vector3 baseScale = _originalScales[target];
      float elapsed = 0f;

      while (elapsed < duration)
      {
        if (target == null) yield break;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float mult = 1f + Mathf.Sin(t * Mathf.PI) * (peakMult - 1f);
        target.localScale = baseScale * mult;
        yield return null;
      }

      if (target != null) target.localScale = baseScale;
      _scaleRoutines.Remove(target);
      _originalScales.Remove(target);
    }

    private void StartBoatWobble(Transform target, float angleDeg, float duration)
    {
      if (_wobbleRoutines.TryGetValue(target, out Coroutine running) && running != null)
      {
        StopCoroutine(running);
        if (_originalRots.TryGetValue(target, out Quaternion saved))
          target.rotation = saved;
      }
      else
      {
        _originalRots[target] = target.rotation;
      }

      _wobbleRoutines[target] = StartCoroutine(BoatWobbleRoutine(target, angleDeg, duration));
    }

    private IEnumerator BoatWobbleRoutine(Transform target, float angleDeg, float duration)
    {
      Quaternion baseRot = _originalRots[target];
      float elapsed = 0f;

      while (elapsed < duration)
      {
        if (target == null) yield break;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float angle = Mathf.Sin(t * Mathf.PI * 5f) * angleDeg * (1f - t);
        target.rotation = baseRot * Quaternion.Euler(0f, angle, angle * 0.45f);
        yield return null;
      }

      if (target != null) target.rotation = baseRot;
      _wobbleRoutines.Remove(target);
      _originalRots.Remove(target);
    }

    private void StartCameraShake(float intensity, float duration)
    {
      Camera cam = GetMainCamera();
      if (cam == null) return;

      if (_isShakingCam && _camShakeRoutine != null)
      {
        StopCoroutine(_camShakeRoutine);
        cam.transform.position = _camOrigin;
      }

      _camOrigin = cam.transform.position;
      _isShakingCam = true;
      _camShakeRoutine = StartCoroutine(CameraShakeRoutine(cam, intensity, duration));
    }

    private IEnumerator CameraShakeRoutine(Camera cam, float intensity, float duration)
    {
      float elapsed = 0f;
      while (elapsed < duration)
      {
        if (cam == null) yield break;
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float amp = intensity * (1f - t);

        Vector3 offset = cam.transform.right * Random.Range(-amp, amp)
                       + cam.transform.up * Random.Range(-amp, amp);
        cam.transform.position = _camOrigin + offset;
        yield return null;
      }

      if (cam != null) cam.transform.position = _camOrigin;
      _isShakingCam = false;
      _camShakeRoutine = null;
    }

    private static Sprite CreateRingSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      var pixels = new Color32[size * size];
      for (int y = 0; y < size; y++)
      {
        float ny = (y / (float)(size - 1)) * 2f - 1f;
        for (int x = 0; x < size; x++)
        {
          float nx = (x / (float)(size - 1)) * 2f - 1f;
          float r = Mathf.Sqrt(nx * nx + ny * ny);
          float distFromRing = Mathf.Abs(r - 0.84f);
          float alpha = Mathf.Clamp01(1f - distFromRing / 0.085f);
          alpha *= alpha;
          pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static Sprite CreateStarSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      var pixels = new Color32[size * size];
      for (int y = 0; y < size; y++)
      {
        float ny = Mathf.Abs((y / (float)(size - 1)) * 2f - 1f);
        for (int x = 0; x < size; x++)
        {
          float nx = Mathf.Abs((x / (float)(size - 1)) * 2f - 1f);
          float d = Mathf.Pow(nx, 0.55f) + Mathf.Pow(ny, 0.55f);
          float alpha = Mathf.Clamp01((0.92f - d) / 0.14f);
          pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private Sprite GetActiveParticleSprite()
    {
      if (string.Equals(_activeParticleShape, "petal", System.StringComparison.Ordinal))
        return _petalSprite != null ? _petalSprite : _starSprite;
      if (string.Equals(_activeParticleShape, "firefly", System.StringComparison.Ordinal))
        return _fireflySprite != null ? _fireflySprite : _starSprite;
      return _starSprite;
    }

    private static Sprite CreatePetalSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      var pixels = new Color32[size * size];
      for (int y = 0; y < size; y++)
      {
        float ny = (y / (float)(size - 1)) * 2f - 1f;
        for (int x = 0; x < size; x++)
        {
          float nx = (x / (float)(size - 1)) * 2f - 1f;
          float r = Mathf.Sqrt(nx * nx + ny * ny);
          float ang = Mathf.Atan2(ny, nx);
          float lobe = 0.52f + 0.34f * Mathf.Cos(5f * ang);
          float alpha = Mathf.Clamp01((lobe - r) / 0.12f);
          pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static Sprite CreateFireflySprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      var pixels = new Color32[size * size];
      for (int y = 0; y < size; y++)
      {
        float ny = (y / (float)(size - 1)) * 2f - 1f;
        for (int x = 0; x < size; x++)
        {
          float nx = (x / (float)(size - 1)) * 2f - 1f;
          float r = Mathf.Sqrt(nx * nx + ny * ny);
          float core = Mathf.Clamp01((0.36f - r) / 0.18f);
          float halo = Mathf.Clamp01((0.94f - r) / 0.58f) * 0.55f;
          float alpha = Mathf.Clamp01(Mathf.Max(core, halo));
          pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
  }
}