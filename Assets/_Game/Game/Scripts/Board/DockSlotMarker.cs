using GheGame.Core;
using TMPro;
using UnityEngine;

namespace GheGame.Game.Board
{
  /// <summary>
  /// Vòng đánh dấu thứ tự bến ghép (1, 2, 3) đặt ngay trên mặt nước trước Ghe Sỉ (U1):
  /// - Nhấp nhô nhẹ theo màu tương ứng của từng ghe (1 Đỏ, 2 Vàng, 3 Xanh) để người chơi nhìn là biết ngay ghe nào vào ô nào.
  /// - Khi ghe cập bến khớp ô, vòng chuyển sang màu xanh ngọc hoàn thành và ẩn số nền dưới đáy ghe.
  /// </summary>
  public sealed class DockSlotMarker : MonoBehaviour
  {
    private static Sprite _dashedFrameSprite;
    private static Sprite _numberPipSprite;

    private int _orderN;
    private SpriteRenderer _frameSr;
    private GameObject _pipRoot;
    private Color _idleColor;
    private bool _isDocked;

    private static readonly Color ColorDocked = new Color(0.18f, 0.84f, 0.46f, 0.95f);

    public static DockSlotMarker Attach(Transform parent, Cell slotCell, int orderN, float cameraYaw)
    {
      if (_dashedFrameSprite == null) _dashedFrameSprite = CreateDashedFrameSprite(128);
      if (_numberPipSprite == null) _numberPipSprite = CreateCirclePipSprite(64);

      var root = new GameObject($"DockSlotMarker_{orderN}");
      root.transform.SetParent(parent, false);
      root.transform.position = GridCoords.CellToWorld(slotCell, -0.0425f);
      root.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

      var marker = root.AddComponent<DockSlotMarker>();
      marker._orderN = orderN;
      marker._idleColor = GetOrderColor(orderN);

      // 1. Khung nét đứt bo góc màu theo số ghe
      var frameGo = new GameObject("Frame");
      frameGo.transform.SetParent(root.transform, false);
      frameGo.transform.localScale = Vector3.one * 0.86f;
      var frameSr = frameGo.AddComponent<SpriteRenderer>();
      frameSr.sprite = _dashedFrameSprite;
      frameSr.color = marker._idleColor;
      frameSr.sortingOrder = 2;
      marker._frameSr = frameSr;

      // 2. Nút số tròn nằm phẳng trên mặt nước, xoay thẳng góc nhìn Camera
      var pipGo = new GameObject("OrderPip");
      pipGo.transform.SetParent(root.transform, false);
      pipGo.transform.localPosition = new Vector3(0f, 0f, -0.0008f);
      pipGo.transform.rotation = Quaternion.Euler(90f, cameraYaw, 0f);

      var bgGo = new GameObject("Bg");
      bgGo.transform.SetParent(pipGo.transform, false);
      bgGo.transform.localScale = Vector3.one * 0.40f;
      var bgSr = bgGo.AddComponent<SpriteRenderer>();
      bgSr.sprite = _numberPipSprite;
      bgSr.color = marker._idleColor;
      bgSr.sortingOrder = 3;

      var txtGo = new GameObject("Number");
      txtGo.transform.SetParent(pipGo.transform, false);
      txtGo.transform.localPosition = new Vector3(0f, 0f, -0.001f);
      var tmp = txtGo.AddComponent<TextMeshPro>();
      tmp.text = orderN.ToString();
      tmp.fontSize = 2.65f;
      tmp.fontStyle = FontStyles.Bold;
      tmp.alignment = TextAlignmentOptions.Center;
      tmp.color = Color.white;
      tmp.sortingOrder = 4;

      RectTransform rt = tmp.GetComponent<RectTransform>();
      rt.sizeDelta = new Vector2(0.7f, 0.7f);

      marker._pipRoot = pipGo;
      return marker;
    }

    public void SetCameraYaw(float cameraYaw)
    {
      if (_pipRoot != null)
      {
        _pipRoot.transform.rotation = Quaternion.Euler(90f, cameraYaw, 0f);
      }
    }

    public void SetDocked(bool docked)
    {
      _isDocked = docked;
      if (_pipRoot != null) _pipRoot.SetActive(!docked);
      if (_frameSr != null)
      {
        _frameSr.color = docked ? ColorDocked : _idleColor;
        _frameSr.transform.localScale = Vector3.one * (docked ? 0.92f : 0.86f);
      }
    }

    private void Update()
    {
      if (_isDocked || _frameSr == null) return;

      float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.6f - _orderN * 0.75f);
      float sc = Mathf.Lerp(0.83f, 0.90f, pulse);
      _frameSr.transform.localScale = Vector3.one * sc;

      Color c = _idleColor;
      c.a = Mathf.Lerp(0.68f, 0.98f, pulse);
      _frameSr.color = c;
    }

    private static Color GetOrderColor(int orderN)
    {
      switch (orderN)
      {
        case 1: return new Color(0.88f, 0.28f, 0.22f, 0.92f); // Đỏ dưa hấu
        case 2: return new Color(0.94f, 0.68f, 0.14f, 0.92f); // Vàng nghệ khóm
        case 3: return new Color(0.18f, 0.56f, 0.84f, 0.92f); // Xanh sông nước
        default: return new Color(0.88f, 0.28f, 0.22f, 0.92f);
      }
    }

    private static Sprite CreateDashedFrameSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      var pixels = new Color32[size * size];
      const float halfBox = 0.84f;
      const float cornerR = 0.22f;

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

          float ring = Mathf.Clamp01(1f - Mathf.Abs(sd) / 0.068f);
          float angle = Mathf.Atan2(ny, nx);
          float dash = Mathf.SmoothStep(-0.18f, 0.18f, Mathf.Sin(angle * 12f));
          float fill = Mathf.Clamp01(-sd / 0.08f) * 0.15f;

          float alpha = Mathf.Clamp01(Mathf.Max(ring * (0.30f + 0.70f * dash), fill));
          pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static Sprite CreateCirclePipSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      Color outlineCol = new Color(0.176f, 0.129f, 0.094f, 1f); // #2D2118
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

          // Viền trắng sáng bên trong + viền mực #2D2118 bên ngoài cho cực nổi trên nước
          float darkBorder = Mathf.Clamp01((r - 0.80f) / 0.07f);
          Color c = Color.Lerp(Color.white, outlineCol, darkBorder);
          c.a = outerAlpha * 0.95f;
          pixels[y * size + x] = c;
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
  }
}