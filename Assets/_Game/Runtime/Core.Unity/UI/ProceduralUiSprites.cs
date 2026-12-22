using UnityEngine;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Lazily generated and cached procedural UI sprites shared across HUD and Tutorial systems
  /// to eliminate duplicate Texture2D allocations and SDF pixel loops.
  /// </summary>
  public static class ProceduralUiSprites
  {
    private static Sprite _roundedCard;
    private static Sprite _roundedPill;
    private static Sprite _softDisc;
    private static Sprite _softRing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      _roundedCard = null;
      _roundedPill = null;
      _softDisc = null;
      _softRing = null;
    }

    public static Sprite RoundedCard => _roundedCard ??= CreateRoundedRect(64, 18f);
    public static Sprite RoundedPill => _roundedPill ??= CreateRoundedRect(48, 16f);
    public static Sprite SoftDisc => _softDisc ??= CreateRadialSprite(48, isRing: false);
    public static Sprite SoftRing => _softRing ??= CreateRadialSprite(64, isRing: true);

    private static Sprite CreateRoundedRect(int size, float borderPx)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      var pixels = new Color32[size * size];
      const float halfBox = 0.94f;
      const float cornerR = 0.28f;

      for (int y = 0; y < size; y++)
      {
        float ny = (y / (float)(size - 1)) * 2f - 1f;
        for (int x = 0; x < size; x++)
        {
          float nx = (x / (float)(size - 1)) * 2f - 1f;
          float ax = Mathf.Abs(nx);
          float ay = Mathf.Abs(ny);
          float qx = Mathf.Max(ax - (halfBox - cornerR), 0f);
          float qy = Mathf.Max(ay - (halfBox - cornerR), 0f);
          float outside = Mathf.Sqrt(qx * qx + qy * qy);
          float inside = Mathf.Min(Mathf.Max(ax - (halfBox - cornerR), ay - (halfBox - cornerR)), 0f);
          float sd = outside + inside - cornerR;

          float alpha = Mathf.Clamp01(-sd / 0.06f);
          pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(
        tex,
        new Rect(0, 0, size, size),
        new Vector2(0.5f, 0.5f),
        100f,
        0,
        SpriteMeshType.FullRect,
        new Vector4(borderPx, borderPx, borderPx, borderPx));
    }

    private static Sprite CreateRadialSprite(int size, bool isRing)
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
          float alpha;
          if (isRing)
          {
            alpha = Mathf.Clamp01(1f - Mathf.Abs(r - 0.72f) / 0.14f);
          }
          else
          {
            float core = Mathf.Clamp01((0.58f - r) / 0.18f);
            float glow = Mathf.Clamp01((0.96f - r) / 0.45f) * 0.45f;
            alpha = Mathf.Clamp01(Mathf.Max(core, glow));
          }
          pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
  }
}
