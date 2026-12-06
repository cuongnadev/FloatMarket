using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  /// <summary>
  /// Thành phần UI cho 1 ô nhạc trên bánh xe Radio (dùng cho Prefab RadioSlot_Item).
  /// Xử lý Tap, Nhấn giữ (Long Press 0.45s), Chuột phải và Hover; tự khóa khi ô đang trống.
  /// </summary>
  public sealed class RadioSlotItemView : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerEnterHandler
  {
    [Header("Tham chiếu thành phần con (Kéo trong Prefab RadioSlot_Item)")]
    [SerializeField] private RectTransform rootRect;
    [SerializeField] private Image bgImage;
    [SerializeField] private Image ringImage;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text badgeText;
    [SerializeField] private GameObject activeHighlight;
    [SerializeField] private UIButtonPunch buttonPunch;

    private int _slotIndex;
    private float _longPressDuration = 0.45f;
    private bool _interactable = true;
    private bool _holding;
    private float _holdTimer;
    private bool _longTriggered;

    private Action<int> _onTap;
    private Action<int> _onLongPressOrRightClick;
    private Action<int> _onHoverEnter;
    private Action _onHoverExit;

    public RectTransform RootRect
    {
      get
      {
        if (rootRect == null) rootRect = transform as RectTransform;
        return rootRect;
      }
    }

    private void Reset()
    {
      rootRect = transform as RectTransform;
      buttonPunch = GetComponent<UIButtonPunch>();
    }

    public void Configure(
      int slotIndex,
      float longPressDuration,
      Action<int> onTap,
      Action<int> onLongPressOrRightClick,
      Action<int> onHoverEnter,
      Action onHoverExit)
    {
      _slotIndex = slotIndex;
      _longPressDuration = Mathf.Max(0.25f, longPressDuration);
      _onTap = onTap;
      _onLongPressOrRightClick = onLongPressOrRightClick;
      _onHoverEnter = onHoverEnter;
      _onHoverExit = onHoverExit;
      if (buttonPunch == null) buttonPunch = GetComponent<UIButtonPunch>();
    }

    public void SetInteractable(bool interactable)
    {
      _interactable = interactable;
      if (!interactable)
      {
        _holding = false;
        _longTriggered = false;
      }
      if (buttonPunch != null) buttonPunch.enabled = interactable;
    }

    public void ApplyVisual(
      Color bgColor,
      Color ringColor,
      Sprite iconSprite,
      Color iconColor,
      bool showIcon,
      string badge,
      Color badgeColor,
      bool isActive,
      float baseScale)
    {
      if (activeHighlight != null) activeHighlight.SetActive(isActive);
      if (bgImage != null) bgImage.color = bgColor;
      if (ringImage != null) ringImage.color = ringColor;

      if (iconImage != null)
      {
        iconImage.enabled = showIcon && iconSprite != null;
        if (iconSprite != null) iconImage.sprite = iconSprite;
        iconImage.color = iconColor;
        RectTransform iconRt = iconImage.rectTransform;
        if (iconRt != null)
        {
          bool centeredOnlyIcon = showIcon && string.IsNullOrEmpty(badge);
          iconRt.anchoredPosition = centeredOnlyIcon ? Vector2.zero : new Vector2(0f, 15f);
          iconRt.sizeDelta = centeredOnlyIcon ? new Vector2(52f, 52f) : new Vector2(44f, 44f);
        }
      }

      if (badgeText != null)
      {
        badgeText.text = badge ?? string.Empty;
        badgeText.color = badgeColor;
      }

      if (buttonPunch != null && buttonPunch.enabled)
      {
        buttonPunch.SetBaseScale(baseScale);
      }
      else if (RootRect != null)
      {
        RootRect.localScale = Vector3.one * baseScale;
      }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
      if (!_interactable) return;
      _onHoverEnter?.Invoke(_slotIndex);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
      _holding = false;
      if (!_interactable) return;
      _onHoverExit?.Invoke();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
      if (!_interactable) return;

      if (eventData.button == PointerEventData.InputButton.Right)
      {
        _holding = false;
        _longTriggered = true;
        _onLongPressOrRightClick?.Invoke(_slotIndex);
        return;
      }

      if (eventData.button != PointerEventData.InputButton.Left) return;
      _holding = true;
      _holdTimer = 0f;
      _longTriggered = false;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
      if (!_interactable || eventData.button != PointerEventData.InputButton.Left) return;
      bool wasHolding = _holding;
      _holding = false;
      if (wasHolding && !_longTriggered)
      {
        _onTap?.Invoke(_slotIndex);
      }
    }

    private void Update()
    {
      if (!_interactable || !_holding || _longTriggered) return;
      _holdTimer += Time.unscaledDeltaTime;
      if (_holdTimer >= _longPressDuration)
      {
        _holding = false;
        _longTriggered = true;
        _onLongPressOrRightClick?.Invoke(_slotIndex);
      }
    }
  }
}
