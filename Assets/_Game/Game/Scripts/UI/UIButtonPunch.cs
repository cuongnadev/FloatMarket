using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GheGame.Game.Audio;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Gắn lên bất kỳ Button nào để tạo cảm giác bấm nảy đàn hồi (Squash &amp; Stretch).
  /// Tối ưu hiệu năng: chỉ chạy coroutine theo sự kiện (không dùng Update chạy rỗng mỗi frame).
  /// </summary>
  public class UIButtonPunch : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
  {
    [SerializeField] private float hoverScale = 1.05f;
    [SerializeField] private float pressScale = 0.90f;
    [SerializeField] private float smoothSpeed = 16f;

    private Selectable _selectable;
    private Vector3 _baseScale;
    private float _targetMult = 1f;
    private bool _isHovered;
    private bool _isPressed;
    private Coroutine _punchRoutine;
    private Coroutine _smoothRoutine;

    private void Awake()
    {
      _selectable = GetComponent<Selectable>();
      _baseScale = transform.localScale;
      if (_baseScale == Vector3.zero) _baseScale = Vector3.one;
    }

    private void OnEnable()
    {
      _isHovered = false;
      _isPressed = false;
      _targetMult = 1f;
    }

    private void OnDisable()
    {
      StopAllMotion();
      _isHovered = false;
      _isPressed = false;
      _targetMult = 1f;
    }

    /// <summary>Cho phép script ngoài (ví dụ nút Đặt/Xóa) đổi kích thước gốc mà không bị xung đột.</summary>
    public void SetBaseScale(float uniformScale)
    {
      _baseScale = Vector3.one * uniformScale;
      if (!_isPressed && _punchRoutine == null)
      {
        StopSmooth();
        transform.localScale = _baseScale * _targetMult;
      }
    }

    private bool IsInteractable() => _selectable == null || _selectable.interactable;

    public void OnPointerEnter(PointerEventData eventData)
    {
      if (!IsInteractable()) return;
      _isHovered = true;
      if (!_isPressed)
      {
        _targetMult = hoverScale;
        StartSmoothScale();
      }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
      _isHovered = false;
      if (!_isPressed)
      {
        _targetMult = 1f;
        StartSmoothScale();
      }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
      if (!IsInteractable()) return;
      StopAllMotion();
      _isPressed = true;
      _targetMult = pressScale;
      AudioManager.PlayButtonClick();
      StartSmoothScale();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
      if (!_isPressed) return;
      _isPressed = false;
      _targetMult = _isHovered && IsInteractable() ? hoverScale : 1f;

      if (gameObject.activeInHierarchy)
      {
        StopAllMotion();
        _punchRoutine = StartCoroutine(ReleaseBounceRoutine());
      }
      else
      {
        transform.localScale = _baseScale * _targetMult;
      }
    }

    private void StartSmoothScale()
    {
      if (!gameObject.activeInHierarchy || _punchRoutine != null) return;
      StopSmooth();
      _smoothRoutine = StartCoroutine(SmoothScaleRoutine());
    }

    private IEnumerator SmoothScaleRoutine()
    {
      while (true)
      {
        Vector3 target = _baseScale * _targetMult;
        if ((transform.localScale - target).sqrMagnitude <= 0.00001f)
        {
          transform.localScale = target;
          break;
        }
        transform.localScale = Vector3.Lerp(transform.localScale, target, Time.unscaledDeltaTime * smoothSpeed);
        yield return null;
      }
      _smoothRoutine = null;
    }

    private IEnumerator ReleaseBounceRoutine()
    {
      // Nảy bung qua đích một chút rồi dịu về (EaseOutBack)
      float duration = 0.16f;
      float elapsed = 0f;
      Vector3 start = transform.localScale;
      Vector3 end = _baseScale * _targetMult;

      while (elapsed < duration)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float overshoot = 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f);
        transform.localScale = Vector3.LerpUnclamped(start, end, overshoot);
        yield return null;
      }

      transform.localScale = end;
      _punchRoutine = null;
    }

    private void StopSmooth()
    {
      if (_smoothRoutine != null)
      {
        StopCoroutine(_smoothRoutine);
        _smoothRoutine = null;
      }
    }

    private void StopAllMotion()
    {
      StopSmooth();
      if (_punchRoutine != null)
      {
        StopCoroutine(_punchRoutine);
        _punchRoutine = null;
      }
    }
  }
}
