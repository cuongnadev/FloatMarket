using GheGame.Game.Localization;
using TMPro;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>
  /// Huy hiệu tròn mang số thứ tự (1, 2, 3) nổi phía trên mui ghe và luôn xoay hướng về Camera (Billboard).
  /// - Khi ghe đứng chờ Mỏ Neo, huy hiệu đổi sang báo số nhịp chờ (~2 -> ~1) rồi trả lại số ghe.
  /// - Hỗ trợ chế độ nhãn "ĐÍCH" / "GOAL" cho Ghe Sỉ (U1), tự đổi ngôn ngữ theo LocalizationUtils.
  /// </summary>
  public sealed class BoatNumberBadge : MonoBehaviour
  {
    private static Sprite _circleSprite;
    private static Sprite _goalPillSprite;

    private int _boatN;
    private bool _isMotherGoal;
    private Vector3 _baseLocalPos;
    private SpriteRenderer _bgRenderer;
    private TextMeshPro _tmp;
    private Camera _mainCam;

    private void OnEnable()
    {
      if (_isMotherGoal)
      {
        LocalizationUtils.OnLanguageChanged += RefreshGoalText;
        RefreshGoalText();
      }
    }

    private void OnDisable()
    {
      if (_isMotherGoal)
      {
        LocalizationUtils.OnLanguageChanged -= RefreshGoalText;
      }
    }

    /// <summary>Tự động gắn huy hiệu số N lên phía trên chiếc ghe con.</summary>
    public static void Attach(Transform boatRoot, int boatN)
    {
      if (boatRoot == null) return;
      if (_circleSprite == null) _circleSprite = CreateCircleBadgeSprite(64);

      var root = new GameObject($"Badge_{boatN}");
      root.transform.SetParent(boatRoot, false);
      root.transform.localPosition = new Vector3(0.05f, 0.78f, 0f);
      var badge = root.AddComponent<BoatNumberBadge>();

      // 1. Nền tròn theo màu ghe (to rõ hơn cho Mobile - U1)
      var bgGo = new GameObject("Bg");
      bgGo.transform.SetParent(root.transform, false);
      bgGo.transform.localScale = Vector3.one * 0.52f;
      var sr = bgGo.AddComponent<SpriteRenderer>();
      sr.sprite = _circleSprite;
      sr.color = GetBadgeColor(boatN);
      sr.sortingOrder = 25;

      // 2. Chữ số 3D TextMeshPro sắc nét
      var txtGo = new GameObject("Number");
      txtGo.transform.SetParent(root.transform, false);
      txtGo.transform.localPosition = new Vector3(0f, 0f, -0.01f);

      var tmp = txtGo.AddComponent<TextMeshPro>();
      tmp.text = boatN.ToString();
      tmp.fontSize = 3.55f;
      tmp.fontStyle = FontStyles.Bold;
      tmp.alignment = TextAlignmentOptions.Center;
      tmp.color = Color.white;
      tmp.sortingOrder = 26;

      RectTransform rt = tmp.GetComponent<RectTransform>();
      rt.sizeDelta = new Vector2(0.9f, 0.9f);

      badge._boatN = boatN;
      badge._bgRenderer = sr;
      badge._tmp = tmp;
    }

    /// <summary>Gắn biển hiệu vàng "ĐÍCH" / "GOAL" nổi phía trên Ghe Sỉ (U1).</summary>
    public static void AttachMotherGoal(Transform motherRoot)
    {
      if (motherRoot == null) return;
      if (_goalPillSprite == null) _goalPillSprite = CreateGoalPillSprite(128, 64);

      float invScale = 1f / Mathf.Max(0.2f, motherRoot.localScale.x);

      var root = new GameObject("Badge_MotherGoal");
      root.transform.SetParent(motherRoot, false);
      Vector3 localPos = new Vector3(0f, 0.98f * invScale, 0f);
      root.transform.localPosition = localPos;
      root.transform.localScale = Vector3.one * invScale;

      var badge = root.AddComponent<BoatNumberBadge>();
      badge._isMotherGoal = true;
      badge._baseLocalPos = localPos;

      var bgGo = new GameObject("Bg");
      bgGo.transform.SetParent(root.transform, false);
      bgGo.transform.localScale = Vector3.one * 0.44f;
      var sr = bgGo.AddComponent<SpriteRenderer>();
      sr.sprite = _goalPillSprite;
      sr.color = Color.white;
      sr.sortingOrder = 27;

      var txtGo = new GameObject("Label");
      txtGo.transform.SetParent(root.transform, false);
      txtGo.transform.localPosition = new Vector3(0f, 0f, -0.01f);

      var tmp = txtGo.AddComponent<TextMeshPro>();
      tmp.fontSize = 2.45f;
      tmp.fontStyle = FontStyles.Bold;
      tmp.alignment = TextAlignmentOptions.Center;
      tmp.color = new Color(0.176f, 0.129f, 0.094f, 1f); // Nâu đậm #2D2118 nổi trên nền vàng
      tmp.sortingOrder = 28;

      RectTransform rt = tmp.GetComponent<RectTransform>();
      rt.sizeDelta = new Vector2(1.1f, 0.55f);

      badge._bgRenderer = sr;
      badge._tmp = tmp;
      badge.RefreshGoalText();
      LocalizationUtils.OnLanguageChanged += badge.RefreshGoalText;
    }

    private void RefreshGoalText()
    {
      if (_tmp != null)
      {
        _tmp.text = LocalizationUtils.Get(LocKey.BoardGoalBadge);
      }
    }

    /// <summary>Khi ghe đang đứng chờ ở Mỏ Neo (waitTicks > 0), đổi huy hiệu báo số nhịp chờ còn lại.</summary>
    public void SetWaitCount(int waitTicks)
    {
      if (_isMotherGoal || _bgRenderer == null || _tmp == null) return;
      if (waitTicks > 0)
      {
        _bgRenderer.color = new Color(0.20f, 0.29f, 0.37f, 1f); // Xanh xám sắt mỏ neo
        _tmp.text = $"~{waitTicks}";
      }
      else
      {
        _bgRenderer.color = GetBadgeColor(_boatN);
        _tmp.text = _boatN.ToString();
      }
    }

    private void LateUpdate()
    {
      if (_mainCam == null) _mainCam = Camera.main;
      if (_mainCam != null)
      {
        transform.rotation = _mainCam.transform.rotation;
      }

      if (_isMotherGoal)
      {
        float bob = Mathf.Sin(Time.unscaledTime * 2.8f) * 0.045f;
        transform.localPosition = _baseLocalPos + Vector3.up * bob;
      }
    }

    private static Color GetBadgeColor(int boatN)
    {
      switch (boatN)
      {
        case 1: return new Color(0.86f, 0.27f, 0.21f, 1f); // Đỏ dưa hấu
        case 2: return new Color(0.90f, 0.65f, 0.14f, 1f); // Vàng nghệ khóm
        case 3: return new Color(0.18f, 0.53f, 0.78f, 1f); // Xanh sông nước
        default: return new Color(0.86f, 0.27f, 0.21f, 1f);
      }
    }

    private static Sprite CreateCircleBadgeSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      Color outlineCol = new Color(0.176f, 0.129f, 0.094f, 1f); // Nâu đậm #2D2118
      var pixels = new Color32[size * size];

      for (int y = 0; y < size; y++)
      {
        float ny = (y / (float)(size - 1)) * 2f - 1f;
        for (int x = 0; x < size; x++)
        {
          float nx = (x / (float)(size - 1)) * 2f - 1f;
          float r = Mathf.Sqrt(nx * nx + ny * ny);

          float outerAlpha = Mathf.Clamp01((0.96f - r) / 0.07f);
          if (outerAlpha <= 0.001f)
          {
            pixels[y * size + x] = new Color32(0, 0, 0, 0);
            continue;
          }

          float borderT = Mathf.Clamp01((r - 0.74f) / 0.08f);
          Color c = Color.Lerp(Color.white, outlineCol, borderT);
          c.a = outerAlpha;
          pixels[y * size + x] = c;
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static Sprite CreateGoalPillSprite(int texW, int texH)
    {
      var tex = new Texture2D(texW, texH, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      Color outlineCol = new Color(0.176f, 0.129f, 0.094f, 1f); // #2D2118
      Color goldTop = new Color(1.000f, 0.900f, 0.380f, 1f);
      Color goldBot = new Color(0.955f, 0.735f, 0.190f, 1f);

      var pixels = new Color32[texW * texH];
      float aspect = (float)texW / texH;
      const float segHalf = 0.92f;
      const float radius = 0.78f;

      for (int y = 0; y < texH; y++)
      {
        float ny = (y / (float)(texH - 1)) * 2f - 1f;
        for (int x = 0; x < texW; x++)
        {
          float nx = ((x / (float)(texW - 1)) * 2f - 1f) * aspect;
          float dx = Mathf.Max(Mathf.Abs(nx) - segHalf, 0f);
          float d = Mathf.Sqrt(dx * dx + ny * ny);

          float outerAlpha = Mathf.Clamp01((radius - d) / 0.08f);
          if (outerAlpha <= 0.001f)
          {
            pixels[y * texW + x] = new Color32(0, 0, 0, 0);
            continue;
          }

          float borderT = Mathf.Clamp01((d - (radius - 0.16f)) / 0.07f);
          Color fillCol = Color.Lerp(goldBot, goldTop, Mathf.Clamp01((ny + 0.75f) / 1.5f));
          Color c = Color.Lerp(fillCol, outlineCol, borderT);
          c.a = outerAlpha;
          pixels[y * texW + x] = c;
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, texW, texH), new Vector2(0.5f, 0.5f), texH);
    }
  }
}