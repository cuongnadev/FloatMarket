using System;
using UnityEngine;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Automatically fits a RectTransform within Screen.safeArea
  /// to clear notches, camera cutouts, and rounded corners on Android/iOS (Portrait vertical axis prioritized).
  /// </summary>
  [RequireComponent(typeof(RectTransform))]
  public sealed class SafeAreaFitter : MonoBehaviour
  {
    public static event Action OnSafeAreaChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
      OnSafeAreaChanged = null;
    }

    [SerializeField] private bool conformX = false;
    [SerializeField] private bool conformY = true;

    private RectTransform _rect;
    private Rect _lastSafeArea = Rect.zero;
    private Vector2Int _lastScreenSize = Vector2Int.zero;

    private void Awake()
    {
      _rect = GetComponent<RectTransform>();
      ApplySafeArea(notifyIfChanged: false);
    }

    private void OnEnable()
    {
      ApplySafeArea(notifyIfChanged: false);
    }

    private void Update()
    {
      if (_lastSafeArea != Screen.safeArea ||
          _lastScreenSize.x != Screen.width ||
          _lastScreenSize.y != Screen.height)
      {
        ApplySafeArea(notifyIfChanged: true);
      }
    }

    public void SetConformAxes(bool x, bool y)
    {
      conformX = x;
      conformY = y;
      if (_rect == null) _rect = GetComponent<RectTransform>();
      ApplySafeArea(notifyIfChanged: true, force: true);
    }

    public static void GetSafeViewportFractions(out float left, out float right, out float bottom, out float top)
    {
      int w = Screen.width;
      int h = Screen.height;
      if (w <= 0 || h <= 0)
      {
        left = right = bottom = top = 0f;
        return;
      }

      Rect safe = Screen.safeArea;
      if (safe.width <= 0f || safe.height <= 0f)
      {
        left = right = bottom = top = 0f;
        return;
      }

      left = Mathf.Clamp01(safe.x / w);
      right = Mathf.Clamp01((w - safe.xMax) / w);
      bottom = Mathf.Clamp01(safe.y / h);
      top = Mathf.Clamp01((h - safe.yMax) / h);
    }

    private void ApplySafeArea(bool notifyIfChanged, bool force = false)
    {
      if (_rect == null || Screen.width <= 0 || Screen.height <= 0) return;

      Rect safe = Screen.safeArea;
      bool changed = force ||
                     _lastSafeArea != safe ||
                     _lastScreenSize.x != Screen.width ||
                     _lastScreenSize.y != Screen.height;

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

      if (notifyIfChanged && changed)
      {
        OnSafeAreaChanged?.Invoke();
      }
    }
  }
}