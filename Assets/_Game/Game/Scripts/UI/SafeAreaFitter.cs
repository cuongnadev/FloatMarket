using UnityEngine;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Tự động co giãn RectTransform nằm gọn trong vùng an toàn Screen.safeArea
  /// để tránh tai thỏ, camera nốt ruồi và bo góc màn hình trên Android/iOS.
  /// </summary>
  [RequireComponent(typeof(RectTransform))]
  public sealed class SafeAreaFitter : MonoBehaviour
  {
    [SerializeField] private bool conformX = true;
    [SerializeField] private bool conformY = true;

    private RectTransform _rect;
    private Rect _lastSafeArea = Rect.zero;
    private Vector2Int _lastScreenSize = Vector2Int.zero;

    private void Awake()
    {
      _rect = GetComponent<RectTransform>();
      ApplySafeArea();
    }

    private void OnEnable()
    {
      ApplySafeArea();
    }

    private void Update()
    {
      if (_lastSafeArea != Screen.safeArea ||
          _lastScreenSize.x != Screen.width ||
          _lastScreenSize.y != Screen.height)
      {
        ApplySafeArea();
      }
    }

    private void ApplySafeArea()
    {
      if (_rect == null || Screen.width <= 0 || Screen.height <= 0) return;

      Rect safe = Screen.safeArea;
      _lastSafeArea = safe;
      _lastScreenSize = new Vector2Int(Screen.width, Screen.height);

      Vector2 anchorMin = safe.position;
      Vector2 anchorMax = safe.position + safe.size;

      anchorMin.x = conformX ? Mathf.Clamp01(anchorMin.x / Screen.width) : 0f;
      anchorMax.x = conformX ? Mathf.Clamp01(anchorMax.x / Screen.width) : 1f;
      anchorMin.y = conformY ? Mathf.Clamp01(anchorMin.y / Screen.height) : 0f;
      anchorMax.y = conformY ? Mathf.Clamp01(anchorMax.y / Screen.height) : 1f;

      _rect.anchorMin = anchorMin;
      _rect.anchorMax = anchorMax;
      _rect.offsetMin = Vector2.zero;
      _rect.offsetMax = Vector2.zero;
    }
  }
}