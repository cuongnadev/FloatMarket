using GheGame.Contracts.Cosmetics;
using GheGame.Contracts.Localization;
using GheGame.Game.Localization;
using TMPro;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>
  /// Circular order badge (1, 2, 3) floating above each boat roof and continuously facing the Camera (billboard).
  /// - Switches to a countdown badge (~2 -> ~1) when paused on an Anchor before restoring the boat number.
  /// - Also renders the "ĐÍCH" / "GOAL" banner on the Mother Boat, updating automatically via ILocalizationService.
  /// </summary>
  public sealed class BoatNumberBadge : MonoBehaviour, IBoatBadgeHandle
  {
    private static Sprite _circleSprite;
    private static Sprite _goalPillSprite;
    private static ILocalizationService _localization;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      _circleSprite = null;
      _goalPillSprite = null;
      _localization = null;
    }

    public static void BindLocalization(ILocalizationService localization)
    {
      _localization = localization;
    }

    private int _boatN;
    private bool _isMotherGoal;
    private Vector3 _baseLocalPos;
    private SpriteRenderer _bgRenderer;
    private TextMeshPro _tmp;
    private Camera _mainCam;
    private bool _mainCamLookedUp;

    private void OnEnable()
    {
      if (_isMotherGoal && _localization != null)
      {
        _localization.OnLanguageChanged += RefreshGoalText;
        RefreshGoalText();
      }
    }

    private void OnDisable()
    {
      if (_isMotherGoal && _localization != null)
      {
        _localization.OnLanguageChanged -= RefreshGoalText;
      }
    }

    /// <summary>Attaches a numbered badge above a small boat roof.</summary>
    public static BoatNumberBadge Attach(Transform boatRoot, int boatN)
    {
      if (boatRoot == null) return null;
      if (_circleSprite == null) _circleSprite = CreateCircleBadgeSprite(64);

      var root = new GameObject($"Badge_{boatN}");
      root.transform.SetParent(boatRoot, false);
      root.transform.localPosition = new Vector3(0.05f, 0.78f, 0f);
      var badge = root.AddComponent<BoatNumberBadge>();

      // 1. Color-coded circular backing per boat number
      var bgGo = new GameObject("Bg");
      bgGo.transform.SetParent(root.transform, false);
      bgGo.transform.localScale = Vector3.one * 0.52f;
      var sr = bgGo.AddComponent<SpriteRenderer>();
      sr.sprite = _circleSprite;
      sr.color = GetBadgeColor(boatN);
      sr.sortingOrder = 25;

      // 2. Crisp 3D TextMeshPro digit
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
      return badge;
    }

    /// <summary>Attaches the golden "ĐÍCH" / "GOAL" banner floating above the Mother Boat.</summary>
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
      tmp.color = new Color(0.176f, 0.129f, 0.094f, 1f); // Deep brown ink #2D2118 over gold pill
      tmp.sortingOrder = 28;

      RectTransform rt = tmp.GetComponent<RectTransform>();
      rt.sizeDelta = new Vector2(1.1f, 0.55f);

      badge._bgRenderer = sr;
      badge._tmp = tmp;
      badge.RefreshGoalText();
      if (_localization != null)
      {
        _localization.OnLanguageChanged -= badge.RefreshGoalText;
        _localization.OnLanguageChanged += badge.RefreshGoalText;
      }
    }

    private void RefreshGoalText()
    {
      if (_tmp != null)
      {
        _tmp.text = _localization != null ? _localization.Get(LocKey.BoardGoalBadge) : LocKey.BoardGoalBadge;
      }
    }

    /// <summary>Displays remaining Anchor wait ticks (~N) when paused on an Anchor (waitTicks > 0).</summary>
    public void SetWaitCount(int waitTicks)
    {
      if (_isMotherGoal || _bgRenderer == null || _tmp == null) return;
      if (waitTicks > 0)
      {
        _bgRenderer.color = new Color(0.20f, 0.29f, 0.37f, 1f); // Anchor iron slate blue
        _tmp.text = $"~{waitTicks}";
      }
      else
      {
        _bgRenderer.color = GetBadgeColor(_boatN);
        _tmp.text = _boatN.ToString();
      }
    }

    /// <summary>Shows or hides the boat number badge (e.g. while submerged inside a Culvert tunnel).</summary>
    public void SetVisible(bool visible)
    {
      if (gameObject.activeSelf != visible)
      {
        gameObject.SetActive(visible);
      }
    }

    private void LateUpdate()
    {
      if (!_mainCamLookedUp && _mainCam == null)
      {
        _mainCamLookedUp = true;
        _mainCam = Camera.main;
      }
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
        case 1: return new Color(0.86f, 0.27f, 0.21f, 1f); // Watermelon red
        case 2: return new Color(0.90f, 0.65f, 0.14f, 1f); // Pineapple yellow
        case 3: return new Color(0.18f, 0.53f, 0.78f, 1f); // River blue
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

      Color outlineCol = new Color(0.176f, 0.129f, 0.094f, 1f); // Dark ink #2D2118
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