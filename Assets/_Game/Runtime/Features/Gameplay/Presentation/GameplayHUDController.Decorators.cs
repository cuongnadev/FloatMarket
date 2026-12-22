using System;
using System.Collections;
using System.Collections.Generic;
using GheGame.Contracts.Audio;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Gameplay;
using GheGame.Contracts.Localization;
using GheGame.Contracts.Navigation;
using GheGame.Contracts.Tutorial;
using GheGame.Contracts.UI;
using GheGame.Core;
using GheGame.Game.Board;
using GheGame.Game.Gameplay;
using GheGame.Game.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.UI
{
  public partial class GameplayHUDController : MonoBehaviour
  {
    private void DecorateHudButton(Button btn, float iconScale, float iconOffsetY)
    {
      if (btn == null || btn.image == null || sprHudButtonSlot == null) return;
      if (btn.image.sprite == sprHudButtonSlot) return;

      Sprite originalSprite = btn.image.sprite;
      if (originalSprite == null) return;

      // Move the original icon sprite to a child node drawn above the wooden slot (and before Badge if present)
      var iconGo = new GameObject("Icon_Auto");
      iconGo.transform.SetParent(btn.transform, false);
      iconGo.transform.SetAsFirstSibling();

      var iconImg = iconGo.AddComponent<Image>();
      iconImg.sprite = originalSprite;
      iconImg.preserveAspect = true;
      iconImg.raycastTarget = false;
      iconImg.color = ColorActive;

      RectTransform rt = iconImg.rectTransform;
      rt.anchorMin = Vector2.zero;
      rt.anchorMax = Vector2.one;
      rt.offsetMin = Vector2.zero;
      rt.offsetMax = Vector2.zero;
      rt.anchoredPosition = new Vector2(0f, iconOffsetY);
      rt.localScale = Vector3.one * iconScale;

      btn.image.sprite = sprHudButtonSlot;
      btn.image.type = Image.Type.Simple;
      btn.image.preserveAspect = false;
      btn.image.color = ColorSlotEnabled;
      btn.transition = Selectable.Transition.None;

      EnsureDropShadow(btn.gameObject, -5f);

      _slotFrames[btn] = btn.image;
      _slotIcons[btn] = iconImg;
    }

    private void SetSlotButtonInteractable(Button btn, bool interactable)
    {
      if (btn == null) return;
      btn.interactable = interactable;

      if (_slotFrames.TryGetValue(btn, out Image frame) && frame != null)
      {
        frame.color = interactable ? ColorSlotEnabled : ColorSlotDisabled;
      }
      if (_slotIcons.TryGetValue(btn, out Image icon) && icon != null)
      {
        icon.color = interactable ? ColorActive : ColorIconDisabled;
      }
    }

    private void CreateModeHalo(Button btn, Color accentTint)
    {
      if (btn == null || btn.transform.parent == null) return;
      if (_modeHaloSprite == null) _modeHaloSprite = CreateSoftRoundedSprite(64);

      RectTransform btnRt = btn.GetComponent<RectTransform>();
      if (btnRt == null) return;

      var haloGo = new GameObject(btn.name + "_ActiveHalo");
      haloGo.transform.SetParent(btn.transform.parent, false);
      haloGo.transform.SetSiblingIndex(btn.transform.GetSiblingIndex());

      var haloImg = haloGo.AddComponent<Image>();
      haloImg.sprite = _modeHaloSprite;
      haloImg.color = accentTint;
      haloImg.raycastTarget = false;

      RectTransform haloRt = haloImg.rectTransform;
      haloRt.anchorMin = btnRt.anchorMin;
      haloRt.anchorMax = btnRt.anchorMax;
      haloRt.pivot = btnRt.pivot;
      haloRt.anchoredPosition = btnRt.anchoredPosition;
      haloRt.sizeDelta = btnRt.sizeDelta + new Vector2(18f, 18f);

      haloGo.SetActive(false);
      _modeHalos[btn] = haloGo;
    }

    private void SetModeButtonHighlight(Button btn, bool active)
    {
      if (btn == null) return;
      if (btn.image != null) btn.image.color = active ? ColorActive : ColorInactiveMode;

      if (_modeHalos.TryGetValue(btn, out GameObject halo) && halo != null)
      {
        halo.SetActive(active);
      }

      float targetScale = active ? 1.08f : 0.94f;
      if (btn.TryGetComponent(out UIButtonPunch punch))
        punch.SetBaseScale(targetScale);
      else
        btn.transform.localScale = Vector3.one * targetScale;
    }

    private static void EnsureDropShadow(GameObject go, float offsetY)
    {
      if (go == null || go.GetComponent<Shadow>() != null) return;
      var shadow = go.AddComponent<Shadow>();
      shadow.effectColor = new Color(0.12f, 0.08f, 0.05f, 0.34f);
      shadow.effectDistance = new Vector2(0f, offsetY);
      shadow.useGraphicAlpha = true;
    }

    private static Sprite CreateSoftRoundedSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      Color fillCol = new Color(1.00f, 1.00f, 1.00f, 0.30f);
      Color ringCol = new Color(1.00f, 1.00f, 1.00f, 0.94f);
      var pixels = new Color32[size * size];

      const float halfBox = 0.88f;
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

          float outerAlpha = Mathf.Clamp01(-sd / 0.06f);
          if (outerAlpha <= 0.001f)
          {
            pixels[y * size + x] = new Color32(0, 0, 0, 0);
            continue;
          }

          float ring = Mathf.Clamp01(1f - Mathf.Abs(sd + 0.06f) / 0.06f);
          Color c = Color.Lerp(fillCol, ringCol, ring);
          c.a *= outerAlpha;
          pixels[y * size + x] = c;
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static void EnsurePunch(Button btn)
    {
      if (btn != null && btn.GetComponent<UIButtonPunch>() == null)
      {
        btn.gameObject.AddComponent<UIButtonPunch>();
      }
    }

    private void DecorateResetCameraButton()
    {
      if (btnResetCamera == null || btnResetCamera.image == null) return;
      if (btnResetCamera.image.sprite == null)
      {
        if (_resetCameraIconSprite == null) _resetCameraIconSprite = CreateResetCameraIconSprite(64);
        btnResetCamera.image.sprite = _resetCameraIconSprite;
      }
      DecorateHudButton(btnResetCamera, iconScale: 0.62f, iconOffsetY: 4f);
    }

    private void DecoratePanCameraButton()
    {
      if (btnPanCamera == null || btnPanCamera.image == null) return;
      if (btnPanCamera.image.sprite == null)
      {
        if (_panCameraIconSprite == null) _panCameraIconSprite = CreatePanCameraIconSprite(64);
        btnPanCamera.image.sprite = _panCameraIconSprite;
      }
      DecorateHudButton(btnPanCamera, iconScale: 0.64f, iconOffsetY: 4f);
    }

    private static Sprite CreatePanCameraIconSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      Color ink = ColorTextNormal; // #2D2118
      var pixels = new Color32[size * size];

      for (int y = 0; y < size; y++)
      {
        float ny = (y / (float)(size - 1)) * 2f - 1f;
        float ay = Mathf.Abs(ny);
        for (int x = 0; x < size; x++)
        {
          float nx = (x / (float)(size - 1)) * 2f - 1f;
          float ax = Mathf.Abs(nx);

          // 4-way pan arrows (+ cross shafts and 4 outward arrowheads)
          float crossH = (ay < 0.11f && ax < 0.70f) ? 1f : 0f;
          float crossV = (ax < 0.11f && ay < 0.70f) ? 1f : 0f;
          float arrowLR = (ax > 0.48f && ax < 0.82f && ay < (0.82f - ax) * 0.95f) ? 1f : 0f;
          float arrowUD = (ay > 0.48f && ay < 0.82f && ax < (0.82f - ay) * 0.95f) ? 1f : 0f;

          float alpha = Mathf.Clamp01(Mathf.Max(Mathf.Max(crossH, crossV), Mathf.Max(arrowLR, arrowUD)));
          Color c = ink;
          c.a = alpha;
          pixels[y * size + x] = c;
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static Sprite CreateResetCameraIconSprite(int size)
    {
      var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
      {
        wrapMode = TextureWrapMode.Clamp,
        filterMode = FilterMode.Bilinear
      };

      Color ink = ColorTextNormal; // #2D2118
      var pixels = new Color32[size * size];

      for (int y = 0; y < size; y++)
      {
        float ny = (y / (float)(size - 1)) * 2f - 1f;
        float ay = Mathf.Abs(ny);
        for (int x = 0; x < size; x++)
        {
          float nx = (x / (float)(size - 1)) * 2f - 1f;
          float ax = Mathf.Abs(nx);

          // 4 overview corner brackets + center focus dot
          float cornerBand = (ax > 0.34f && ay > 0.34f && ax < 0.78f && ay < 0.78f &&
            (Mathf.Abs(ax - 0.68f) < 0.09f || Mathf.Abs(ay - 0.68f) < 0.09f)) ? 1f : 0f;
          float centerDot = Mathf.Clamp01((0.20f - Mathf.Sqrt(nx * nx + ny * ny)) / 0.06f);
          float alpha = Mathf.Clamp01(Mathf.Max(cornerBand, centerDot));
          Color c = ink;
          c.a = alpha;
          pixels[y * size + x] = c;
        }
      }

      tex.SetPixels32(pixels);
      tex.Apply();
      return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

  }
}
