using System;
using System.Collections;
using System.Collections.Generic;
using GheGame.Core.Unity;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  /// <summary>
  /// 3-layer hand-painted parallax cloud curtain transition (Railbound-style).
  /// Auto-initializes as DontDestroyOnLoad on first call and serves both scene loads and level swaps.
  /// </summary>
  public sealed class CloudTransition : MonoBehaviour
  {
    private struct CloudNode
    {
      public RectTransform Rect;
      public Vector2 BasePos;
      public float BaseRot;
      public float BaseScaleX;
      public float BobAmp;
      public float BobFreq;
      public float Phase;
      public float PulseAmp;
    }

    private static CloudTransition _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      _instance = null;
    }

    public static bool IsTransitioning => _instance != null && _instance._isRunning;

    private static CloudTransition Instance
    {
      get
      {
        if (_instance == null)
        {
          var go = new GameObject("CloudTransition_System");
          DontDestroyOnLoad(go);
          _instance = go.AddComponent<CloudTransition>();
          _instance.BuildOverlayUI();
        }
        return _instance;
      }
    }

    private Canvas _canvas;
    private RectTransform _canvasRect;
    private RectTransform _wallRect;
    private RectTransform _farLayer;
    private RectTransform _midLayer;
    private RectTransform _frontLayer;
    private Sprite[] _cloudSprites;
    private readonly List<CloudNode> _nodes = new List<CloudNode>();
    private bool _isRunning;
    private float _lifeClock;

    private const float WallWidth = 2200f;
    private const float BaseWallHeight = 2680f;
    private const float FarParallax = 0.90f;
    private const float MidParallax = 1.00f;
    private const float FrontParallax = 1.18f;
    private const float MaxCloudHalfExtent = 1860f;

    /// <summary>Sweeps clouds over the screen -> loads target scene async -> parts clouds smoothly.</summary>
    public static void TransitionToScene(string sceneName, bool unloadUnusedAssets = false)
    {
      if (IsTransitioning) return;
      if (!Application.CanStreamedLevelBeLoaded(sceneName))
      {
        GameLog.Error($"[CloudTransition] Scene '{sceneName}' is not added to Build Settings!");
        return;
      }
      Instance.StartCoroutine(Instance.RunSceneTransition(sceneName, unloadUnusedAssets));
    }

    /// <summary>Sweeps clouds over the screen -> runs transition callback -> parts clouds smoothly.</summary>
    public static void TransitionAction(Action onCovered)
    {
      if (IsTransitioning) return;
      Instance.StartCoroutine(Instance.RunActionTransition(onCovered));
    }

    private void BuildOverlayUI()
    {
      _cloudSprites = LoadCloudSprites();

      _canvas = gameObject.AddComponent<Canvas>();
      _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
      _canvas.sortingOrder = 999;
      _canvasRect = _canvas.GetComponent<RectTransform>();

      var scaler = gameObject.AddComponent<CanvasScaler>();
      scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
      scaler.referenceResolution = new Vector2(1080f, 1920f);
      scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

      gameObject.AddComponent<GraphicRaycaster>();

      var blockerGo = new GameObject("InputBlocker");
      blockerGo.transform.SetParent(transform, false);
      var raycastBlocker = blockerGo.AddComponent<Image>();
      raycastBlocker.color = new Color(0f, 0f, 0f, 0f);
      raycastBlocker.raycastTarget = true;
      StretchFull(raycastBlocker.rectTransform);

      // Layer 1 (Far): Warm cream-tan sea of clouds distributed top-to-bottom for background depth
      _farLayer = CreateLayer("Clouds_Far");
      SpawnCloudField(
        _farLayer,
        topY: 1420f,
        bottomY: -1420f,
        rows: 9,
        colsPerRow: 4,
        spanX: 1580f,
        widthRange: new Vector2(780f, 1040f),
        tintLight: new Color(0.960f, 0.912f, 0.822f, 0.96f),
        tintWarm: new Color(0.925f, 0.862f, 0.758f, 0.96f),
        seed: 11,
        speedBias: 0.72f,
        jitterY: 55f);

      // Layer 2 (Mid): 100% opaque soft mist wall + 11 overlapping puff rows covering the entire screen
      _midLayer = CreateLayer("Clouds_Mid");
      CreateSolidCloudWall(_midLayer, new Color(0.990f, 0.965f, 0.900f, 1f));
      SpawnCloudField(
        _midLayer,
        topY: 1380f,
        bottomY: -1380f,
        rows: 11,
        colsPerRow: 5,
        spanX: 1560f,
        widthRange: new Vector2(640f, 890f),
        tintLight: new Color(1.000f, 0.986f, 0.945f, 1.00f),
        tintWarm: new Color(0.976f, 0.934f, 0.848f, 0.98f),
        seed: 37,
        speedBias: 1.00f,
        jitterY: 48f);

      // Layer 3 (Front): Brighter clouds drifting faster across the foreground for lively parallax depth
      _frontLayer = CreateLayer("Clouds_Front");
      SpawnCloudField(
        _frontLayer,
        topY: 1260f,
        bottomY: -1260f,
        rows: 7,
        colsPerRow: 4,
        spanX: 1540f,
        widthRange: new Vector2(540f, 760f),
        tintLight: new Color(1.000f, 0.998f, 0.985f, 0.94f),
        tintWarm: new Color(0.992f, 0.968f, 0.918f, 0.90f),
        seed: 79,
        speedBias: 1.32f,
        jitterY: 65f);

      _canvas.enabled = false;
    }

    private void EnsureWallCoversScreen(out float sweepDist)
    {
      Canvas.ForceUpdateCanvases();
      float cw = _canvasRect != null && _canvasRect.rect.width > 1f ? _canvasRect.rect.width : 1080f;
      float ch = _canvasRect != null && _canvasRect.rect.height > 1f ? _canvasRect.rect.height : 1920f;

      float targetW = Mathf.Max(WallWidth, cw + 800f);
      float targetH = Mathf.Max(BaseWallHeight, ch + 340f);
      if (_wallRect != null)
      {
        _wallRect.sizeDelta = new Vector2(targetW, BaseWallHeight);
      }

      float layerScaleY = targetH / BaseWallHeight;
      Vector3 layerScale = new Vector3(1f, layerScaleY, 1f);
      if (_farLayer != null) _farLayer.localScale = layerScale;
      if (_midLayer != null) _midLayer.localScale = layerScale;
      if (_frontLayer != null) _frontLayer.localScale = layerScale;

      sweepDist = Mathf.Ceil((ch * 0.5f + MaxCloudHalfExtent * layerScaleY + 140f) / FarParallax);
    }

    private void ApplyLayerSweepPositions(float y, float driftX)
    {
      _farLayer.anchoredPosition = new Vector2(driftX * 0.35f, y * FarParallax);
      _midLayer.anchoredPosition = new Vector2(driftX * 0.65f, y * MidParallax);
      _frontLayer.anchoredPosition = new Vector2(-driftX, y * FrontParallax);
    }

    private IEnumerator RunSceneTransition(string sceneName, bool unloadUnusedAssets)
    {
      _isRunning = true;
      _lifeClock = 0f;
      _canvas.enabled = true;
      EnsureWallCoversScreen(out float sweepDist);
      ApplyLayerSweepPositions(-sweepDist, 0f);
      CoreUiSfxHooks.PlayCloudWhoosh?.Invoke();

      yield return HoldCloudsRoutine(0.06f);

      // Phase 1: Sweep clouds upward smoothly to cover the screen (0.78s)
      yield return SweepRoutine(-sweepDist, 0f, duration: 0.78f, easeOut: true);

      // Phase 2: Load the target scene behind the drifting cloud blanket
      AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
      while (op != null && !op.isDone)
      {
        AnimateClouds(Time.unscaledDeltaTime);
        yield return null;
      }

      if (unloadUnusedAssets)
      {
        AsyncOperation unloadOp = Resources.UnloadUnusedAssets();
        while (unloadOp != null && !unloadOp.isDone)
        {
          AnimateClouds(Time.unscaledDeltaTime);
          yield return null;
        }
      }

      yield return HoldCloudsRoutine(0.24f);

      // Phase 3: Drift clouds onward upward to reveal the new scene (0.85s)
      yield return SweepRoutine(0f, sweepDist, duration: 0.85f, easeOut: false);

      _canvas.enabled = false;
      _isRunning = false;
    }

    private IEnumerator RunActionTransition(Action onCovered)
    {
      _isRunning = true;
      _lifeClock = 0f;
      _canvas.enabled = true;
      EnsureWallCoversScreen(out float sweepDist);
      ApplyLayerSweepPositions(-sweepDist, 0f);
      CoreUiSfxHooks.PlayCloudWhoosh?.Invoke();

      // Phase 1: Sweep clouds upward over the old river board (0.72s)
      yield return SweepRoutine(-sweepDist, 0f, duration: 0.72f, easeOut: true);

      // Phase 2: Build next level behind gentle drifting clouds (0.20s)
      onCovered?.Invoke();
      yield return HoldCloudsRoutine(0.20f);

      // Phase 3: Clear clouds upward to reveal the next board (0.78s)
      yield return SweepRoutine(0f, sweepDist, duration: 0.78f, easeOut: false);

      _canvas.enabled = false;
      _isRunning = false;
    }

    private IEnumerator HoldCloudsRoutine(float duration)
    {
      yield return null;
      yield return null;
      float elapsed = 0f;
      while (elapsed < duration)
      {
        float dt = Time.unscaledDeltaTime;
        elapsed += dt;
        AnimateClouds(dt);
        yield return null;
      }
    }

    private IEnumerator SweepRoutine(float fromY, float toY, float duration, bool easeOut)
    {
      float elapsed = 0f;
      while (elapsed < duration)
      {
        float dt = Time.unscaledDeltaTime;
        elapsed += dt;
        AnimateClouds(dt);

        float t = Mathf.Clamp01(elapsed / duration);
        // Gentle deceleration on entry (EaseOut), smooth acceleration on exit
        float eased = easeOut
          ? 1f - Mathf.Pow(1f - t, 3.6f)
          : Mathf.Pow(t, 2.3f);

        float y = Mathf.Lerp(fromY, toY, eased);
        float driftX = Mathf.Sin(t * Mathf.PI) * 24f;
        ApplyLayerSweepPositions(y, driftX);
        yield return null;
      }

      ApplyLayerSweepPositions(toY, 0f);
    }

    private void AnimateClouds(float dt)
    {
      _lifeClock += dt;
      for (int i = 0; i < _nodes.Count; i++)
      {
        CloudNode n = _nodes[i];
        if (n.Rect == null) continue;

        float phase = _lifeClock * n.BobFreq + n.Phase;
        float dy = Mathf.Sin(phase) * n.BobAmp;
        float dx = Mathf.Cos(phase * 0.7f) * (n.BobAmp * 0.45f);
        float rot = n.BaseRot + Mathf.Sin(phase * 0.85f) * 2.2f;
        float sc = 1f + Mathf.Sin(phase * 1.15f) * n.PulseAmp;

        n.Rect.anchoredPosition = n.BasePos + new Vector2(dx, dy);
        n.Rect.localRotation = Quaternion.Euler(0f, 0f, rot);
        n.Rect.localScale = new Vector3(sc * n.BaseScaleX, sc, 1f);
      }
    }

    private RectTransform CreateLayer(string layerName)
    {
      var go = new GameObject(layerName);
      go.transform.SetParent(transform, false);
      var rt = go.AddComponent<RectTransform>();
      rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
      rt.sizeDelta = Vector2.zero;
      return rt;
    }

    private void CreateSolidCloudWall(RectTransform parent, Color color)
    {
      var go = new GameObject("CloudWall");
      go.transform.SetParent(parent, false);
      var img = go.AddComponent<Image>();
      img.sprite = CreateSoftWallSprite();
      img.color = color;
      img.raycastTarget = false;
      _wallRect = img.rectTransform;
      _wallRect.sizeDelta = new Vector2(WallWidth, BaseWallHeight);
    }

    private static Sprite CreateSoftWallSprite()
    {
      const int texW = 4;
      const int texH = 256;
      const float fadeFrac = 0.045f;

      var tex = new Texture2D(texW, texH, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      var pixels = new Color32[texW * texH];
      for (int y = 0; y < texH; y++)
      {
        float v = y / (float)(texH - 1);
        float edgeDist = Mathf.Min(v, 1f - v);
        float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edgeDist / fadeFrac));
        byte a = (byte)Mathf.RoundToInt(alpha * 255f);
        var c = new Color32(255, 255, 255, a);
        for (int x = 0; x < texW; x++)
        {
          pixels[y * texW + x] = c;
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, texW, texH), new Vector2(0.5f, 0.5f), 100f);
    }

    private void SpawnCloudField(
      RectTransform parent,
      float topY,
      float bottomY,
      int rows,
      int colsPerRow,
      float spanX,
      Vector2 widthRange,
      Color tintLight,
      Color tintWarm,
      int seed,
      float speedBias,
      float jitterY)
    {
      var rng = new System.Random(seed);
      float stepX = colsPerRow > 1 ? spanX / (colsPerRow - 1) : 0f;
      float staggerOffset = stepX * 0.52f;
      int spriteOffset = 0;

      for (int r = 0; r < rows; r++)
      {
        float rowT = rows > 1 ? (float)r / (rows - 1) : 0.5f;
        float baseY = Mathf.Lerp(topY, bottomY, rowT);
        float rowShift = (r & 1) == 0 ? -staggerOffset * 0.5f : staggerOffset * 0.5f;

        for (int c = 0; c < colsPerRow; c++)
        {
          spriteOffset = (spriteOffset + 1 + rng.Next(Mathf.Max(1, _cloudSprites.Length - 1))) % _cloudSprites.Length;
          Sprite spr = _cloudSprites[spriteOffset];

          float colT = colsPerRow > 1 ? (float)c / (colsPerRow - 1) : 0.5f;
          float x = Mathf.Lerp(-spanX * 0.5f, spanX * 0.5f, colT) + rowShift + (float)(rng.NextDouble() * 110 - 55);
          float y = baseY + (float)(rng.NextDouble() * jitterY * 2f - jitterY);

          float w = Mathf.Lerp(widthRange.x, widthRange.y, (float)rng.NextDouble());
          float aspect = (spr != null && spr.rect.width > 1f) ? (spr.rect.height / spr.rect.width) : 0.52f;
          float h = w * Mathf.Max(aspect * 1.18f, 0.54f);

          var go = new GameObject($"Cloud_{r}_{c}");
          go.transform.SetParent(parent, false);
          var img = go.AddComponent<Image>();
          img.sprite = spr;
          float warmBlend = ((r + c) & 1) == 0 ? 0.15f + (float)rng.NextDouble() * 0.25f : 0.60f + (float)rng.NextDouble() * 0.40f;
          img.color = Color.Lerp(tintLight, tintWarm, warmBlend);
          img.raycastTarget = false;
          img.preserveAspect = false;

          RectTransform rt = img.rectTransform;
          rt.sizeDelta = new Vector2(w, h);

          float baseScaleX = rng.Next(2) == 0 ? 1f : -1f;
          float baseRot = (float)(rng.NextDouble() * 14 - 7);
          var node = new CloudNode
          {
            Rect = rt,
            BasePos = new Vector2(x, y),
            BaseRot = baseRot,
            BaseScaleX = baseScaleX,
            BobAmp = (float)(10 + rng.NextDouble() * 14),
            BobFreq = (float)(2.1 + rng.NextDouble() * 1.3) * speedBias,
            Phase = (float)(rng.NextDouble() * Mathf.PI * 2.0),
            PulseAmp = (float)(0.020 + rng.NextDouble() * 0.025)
          };
          rt.anchoredPosition = node.BasePos;
          rt.localRotation = Quaternion.Euler(0f, 0f, baseRot);
          rt.localScale = new Vector3(baseScaleX, 1f, 1f);
          _nodes.Add(node);
        }
      }
    }

    private static void StretchFull(RectTransform rt)
    {
      rt.anchorMin = Vector2.zero;
      rt.anchorMax = Vector2.one;
      rt.offsetMin = Vector2.zero;
      rt.offsetMax = Vector2.zero;
    }

    private static Sprite[] LoadCloudSprites()
    {
      var loaded = new List<Sprite>();
      for (int i = 1; i <= 3; i++)
      {
        string path = $"Sprites/UI/cloud_puff_{i}";
        Sprite spr = Resources.Load<Sprite>(path);
        if (spr == null)
        {
          Texture2D tex = Resources.Load<Texture2D>(path);
          if (tex != null)
          {
            spr = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
          }
        }
        if (spr != null) loaded.Add(spr);
      }

      if (loaded.Count == 0)
      {
        loaded.Add(CreateFallbackCloudSprite());
      }
      return loaded.ToArray();
    }

    private static Sprite CreateFallbackCloudSprite()
    {
      const int texW = 256;
      const int texH = 160;
      var tex = new Texture2D(texW, texH, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      Vector3[] puffs =
      {
        new Vector3(-0.46f, -0.14f, 0.34f),
        new Vector3( 0.00f, -0.18f, 0.40f),
        new Vector3( 0.46f, -0.14f, 0.34f),
        new Vector3(-0.24f,  0.16f, 0.36f),
        new Vector3( 0.24f,  0.14f, 0.34f),
        new Vector3( 0.00f,  0.26f, 0.32f)
      };

      Color topCol = new Color(1.000f, 0.992f, 0.965f, 1f);
      Color botCol = new Color(0.945f, 0.895f, 0.805f, 1f);

      var pixels = new Color32[texW * texH];
      float aspect = (float)texW / texH;

      for (int y = 0; y < texH; y++)
      {
        float ny = (y / (float)(texH - 1)) * 2f - 1f;
        for (int x = 0; x < texW; x++)
        {
          float nx = ((x / (float)(texW - 1)) * 2f - 1f) * aspect * 0.62f;

          float minDist = 99f;
          for (int p = 0; p < puffs.Length; p++)
          {
            float dx = nx - puffs[p].x;
            float dy = ny - puffs[p].y;
            float d = Mathf.Sqrt(dx * dx + dy * dy) - puffs[p].z;
            if (d < minDist) minDist = d;
          }

          float alpha = Mathf.Clamp01(-minDist / 0.04f);
          if (alpha <= 0.001f)
          {
            pixels[y * texW + x] = new Color32(0, 0, 0, 0);
            continue;
          }

          Color c = Color.Lerp(botCol, topCol, Mathf.Clamp01((ny + 0.45f) / 0.75f));
          c.a = alpha;
          pixels[y * texW + x] = c;
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, texW, texH), new Vector2(0.5f, 0.5f), 100f);
    }
  }
}