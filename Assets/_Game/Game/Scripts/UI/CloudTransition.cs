using System;
using System.Collections;
using System.Collections.Generic;
using GheGame.Game.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Hiệu ứng Mây bông vẽ tay 3 tầng Parallax bồng bềnh quét ngang màn hình kiểu Railbound.
  /// Tự khởi tạo DontDestroyOnLoad khi được gọi lần đầu, dùng chung cho cả đổi Scene và đổi Màn chơi.
  /// </summary>
  public sealed class CloudTransition : MonoBehaviour
  {
    private struct CloudNode
    {
      public RectTransform Rect;
      public Vector2 BasePos;
      public float BaseRot;
      public float BobAmp;
      public float BobFreq;
      public float Phase;
      public float PulseAmp;
    }

    private static CloudTransition _instance;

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
    private RectTransform _farLayer;
    private RectTransform _midLayer;
    private RectTransform _frontLayer;
    private Sprite[] _cloudSprites;
    private readonly List<CloudNode> _nodes = new List<CloudNode>();
    private bool _isRunning;
    private float _lifeClock;

    private const float WallWidth = 2700f;
    private const float WallHeight = 1650f;
    private const float SweepDistance = 3850f;

    /// <summary>Mây quét che màn hình -> nạp Scene mới bất đồng bộ -> mây tản ra êm ái.</summary>
    public static void TransitionToScene(string sceneName)
    {
      if (IsTransitioning) return;
      if (!Application.CanStreamedLevelBeLoaded(sceneName))
      {
        GameLog.Error($"[CloudTransition] Scene '{sceneName}' chưa có trong Build Settings!");
        return;
      }
      Instance.StartCoroutine(Instance.RunSceneTransition(sceneName));
    }

    /// <summary>Mây quét che màn hình -> chạy hành động đổi màn chơi -> mây tản ra êm ái.</summary>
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

      var scaler = gameObject.AddComponent<CanvasScaler>();
      scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
      scaler.referenceResolution = new Vector2(1920f, 1080f);
      scaler.matchWidthOrHeight = 0.5f;

      gameObject.AddComponent<GraphicRaycaster>();

      var blockerGo = new GameObject("InputBlocker");
      blockerGo.transform.SetParent(transform, false);
      var raycastBlocker = blockerGo.AddComponent<Image>();
      raycastBlocker.color = new Color(0f, 0f, 0f, 0f);
      raycastBlocker.raycastTarget = true;
      StretchFull(raycastBlocker.rectTransform);

      // Tầng 1 (Xa): Cụm mây nền kem ấm cỡ đại
      _farLayer = CreateLayer("Clouds_Far");
      SpawnPuffBand(_farLayer, -WallWidth * 0.48f, count: 6, widthRange: new Vector2(900f, 1180f), new Color(0.955f, 0.905f, 0.810f, 1f), seed: 11, speedBias: 0.7f);
      SpawnPuffBand(_farLayer, WallWidth * 0.48f, count: 6, widthRange: new Vector2(900f, 1180f), new Color(0.955f, 0.905f, 0.810f, 1f), seed: 19, speedBias: 0.7f);

      // Tầng 2 (Giữa): Màn sương kem ấm che kín hoàn toàn + hai rìa mây dày chồng lớp
      _midLayer = CreateLayer("Clouds_Mid");
      CreateSolidCloudWall(_midLayer, new Color(0.992f, 0.968f, 0.905f, 1f));
      SpawnPuffBand(_midLayer, -WallWidth * 0.47f, count: 8, widthRange: new Vector2(720f, 980f), new Color(0.992f, 0.965f, 0.902f, 1f), seed: 29, speedBias: 1.0f);
      SpawnPuffBand(_midLayer, WallWidth * 0.47f, count: 8, widthRange: new Vector2(720f, 980f), new Color(0.992f, 0.965f, 0.902f, 1f), seed: 41, speedBias: 1.0f);
      // Cụm mây nhẹ che ranh giới trong lòng màn hình cho cảm giác biển mây bồng bềnh
      SpawnPuffBand(_midLayer, -WallWidth * 0.22f, count: 5, widthRange: new Vector2(820f, 1100f), new Color(1.000f, 0.985f, 0.940f, 0.72f), seed: 59, speedBias: 0.85f);
      SpawnPuffBand(_midLayer, WallWidth * 0.22f, count: 5, widthRange: new Vector2(820f, 1100f), new Color(1.000f, 0.985f, 0.940f, 0.72f), seed: 67, speedBias: 0.85f);

      // Tầng 3 (Tiền cảnh): Mây trắng ngà bay lướt nhanh hơn tạo chiều sâu Parallax rõ nét
      _frontLayer = CreateLayer("Clouds_Front");
      SpawnPuffBand(_frontLayer, -WallWidth * 0.42f, count: 7, widthRange: new Vector2(600f, 840f), Color.white, seed: 79, speedBias: 1.35f);
      SpawnPuffBand(_frontLayer, WallWidth * 0.42f, count: 7, widthRange: new Vector2(600f, 840f), Color.white, seed: 97, speedBias: 1.35f);

      _canvas.enabled = false;
    }

    private IEnumerator RunSceneTransition(string sceneName)
    {
      _isRunning = true;
      _lifeClock = 0f;
      _canvas.enabled = true;
      AudioManager.PlayCloudWhoosh();

      yield return new WaitForSecondsRealtime(0.06f);

      // Giai đoạn 1: Mây quét êm từ phải vào che kín màn hình (0.78s)
      yield return SweepRoutine(SweepDistance, 0f, duration: 0.78f, easeOut: true);

      // Giai đoạn 2: Nạp Scene mới ngay phía sau biển mây bồng bềnh
      AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
      while (op != null && !op.isDone)
      {
        AnimateClouds(Time.unscaledDeltaTime);
        yield return null;
      }

      yield return HoldCloudsRoutine(0.24f);

      // Giai đoạn 3: Mây tiếp tục trôi sang trái để lộ Scene mới (0.85s)
      yield return SweepRoutine(0f, -SweepDistance, duration: 0.85f, easeOut: false);

      _canvas.enabled = false;
      _isRunning = false;
    }

    private IEnumerator RunActionTransition(Action onCovered)
    {
      _isRunning = true;
      _lifeClock = 0f;
      _canvas.enabled = true;
      AudioManager.PlayCloudWhoosh();

      // Giai đoạn 1: Mây quét vào che dòng sông cũ (0.72s)
      yield return SweepRoutine(SweepDistance, 0f, duration: 0.72f, easeOut: true);

      // Giai đoạn 2: Dựng màn chơi mới & cho mây trôi bồng bềnh nhẹ (0.20s)
      onCovered?.Invoke();
      yield return HoldCloudsRoutine(0.20f);

      // Giai đoạn 3: Mây tản sang trái để lộ bàn chơi mới (0.78s)
      yield return SweepRoutine(0f, -SweepDistance, duration: 0.78f, easeOut: false);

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

    private IEnumerator SweepRoutine(float fromX, float toX, float duration, bool easeOut)
    {
      float elapsed = 0f;
      while (elapsed < duration)
      {
        float dt = Time.unscaledDeltaTime;
        elapsed += dt;
        AnimateClouds(dt);

        float t = Mathf.Clamp01(elapsed / duration);
        // Vào hãm rất êm (EaseOutQuart), thoát tăng tốc mềm mại (EaseInCubic/Quad pha)
        float eased = easeOut
          ? 1f - Mathf.Pow(1f - t, 3.6f)
          : Mathf.Pow(t, 2.3f);

        float x = Mathf.Lerp(fromX, toX, eased);
        float driftY = Mathf.Sin(t * Mathf.PI) * 24f;

        _farLayer.anchoredPosition = new Vector2(x * 0.90f, driftY * 0.35f);
        _midLayer.anchoredPosition = new Vector2(x * 1.00f, driftY * 0.65f);
        _frontLayer.anchoredPosition = new Vector2(x * 1.24f, -driftY);
        yield return null;
      }

      _farLayer.anchoredPosition = new Vector2(toX * 0.90f, 0f);
      _midLayer.anchoredPosition = new Vector2(toX * 1.00f, 0f);
      _frontLayer.anchoredPosition = new Vector2(toX * 1.24f, 0f);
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
        n.Rect.localScale = new Vector3(sc, sc, 1f);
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
      img.color = color;
      img.raycastTarget = false;
      img.rectTransform.sizeDelta = new Vector2(WallWidth, WallHeight);
    }

    private void SpawnPuffBand(
      RectTransform parent,
      float centerX,
      int count,
      Vector2 widthRange,
      Color tint,
      int seed,
      float speedBias)
    {
      var rng = new System.Random(seed);
      float spanY = 1280f;

      for (int i = 0; i < count; i++)
      {
        Sprite spr = _cloudSprites[(i + seed) % _cloudSprites.Length];
        float norm = count > 1 ? (float)i / (count - 1) : 0.5f;
        float y = Mathf.Lerp(-spanY * 0.5f, spanY * 0.5f, norm) + (float)(rng.NextDouble() * 90 - 45);
        float x = centerX + (float)(rng.NextDouble() * 170 - 85);

        float w = Mathf.Lerp(widthRange.x, widthRange.y, (float)rng.NextDouble());
        float aspect = (spr != null && spr.rect.width > 1f) ? (spr.rect.height / spr.rect.width) : 0.52f;
        float h = w * aspect * 1.12f;

        var go = new GameObject($"Cloud_{i}");
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = spr;
        img.color = tint;
        img.raycastTarget = false;
        img.preserveAspect = true;

        RectTransform rt = img.rectTransform;
        rt.sizeDelta = new Vector2(w, h);

        float baseRot = (float)(rng.NextDouble() * 14 - 7);
        var node = new CloudNode
        {
          Rect = rt,
          BasePos = new Vector2(x, y),
          BaseRot = baseRot,
          BobAmp = (float)(12 + rng.NextDouble() * 16),
          BobFreq = (float)(2.2 + rng.NextDouble() * 1.4) * speedBias,
          Phase = (float)(rng.NextDouble() * Mathf.PI * 2.0),
          PulseAmp = (float)(0.025 + rng.NextDouble() * 0.025)
        };
        rt.anchoredPosition = node.BasePos;
        rt.localRotation = Quaternion.Euler(0f, 0f, baseRot);
        _nodes.Add(node);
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