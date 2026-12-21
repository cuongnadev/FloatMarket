using System;
using System.Collections;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Localization;
using GheGame.Core.Unity.UI;
using GheGame.Game.Economy;
using GheGame.Game.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.Shop
{
  /// <summary>
  /// Reusable Shop item card View authored directly in ShopItemCard.prefab and pooled by ShopSceneController.
  /// Displays item preview illustration, localized copy, exclusive/stack badge, and 9-sliced CTA button.
  /// </summary>
  public sealed class ShopItemCardView : MonoBehaviour
  {
    public sealed class StyleAssets
    {
      public Sprite BtnGreen;
      public Sprite BtnAmber;
      public Sprite BtnCream;
      public Sprite IconCoin;
      public Sprite IconCheck;
    }

    private static readonly Color InkDark = new Color(0.176f, 0.129f, 0.094f, 1f);
    private static readonly Color InkMuted = new Color(0.42f, 0.34f, 0.28f, 1f);
    private static readonly Color CardBgNormal = new Color(1.00f, 0.985f, 0.945f, 1f);
    private static readonly Color CardBgPreview = new Color(1.00f, 0.955f, 0.840f, 1f);
    private static readonly Color BorderNormal = new Color(0.82f, 0.71f, 0.54f, 1f);
    private static readonly Color BorderPreview = new Color(0.95f, 0.72f, 0.14f, 1f);
    private static readonly Color MutedBtnColor = new Color(0.84f, 0.80f, 0.75f, 1f);

    [Header("Card Hierarchy References")]
    [SerializeField] private Image borderImg;
    [SerializeField] private Button cardBtn;
    [SerializeField] private Image cardBgImg;
    [SerializeField] private Image swatchBgImg;
    [SerializeField] private Image swatchAccentImg;
    [SerializeField] private Image swatchIconImg;
    [SerializeField] private GameObject tagRoot;
    [SerializeField] private TMP_Text txtTag;
    [SerializeField] private TMP_Text txtName;
    [SerializeField] private TMP_Text txtDesc;
    [SerializeField] private Button btnAction;
    [SerializeField] private Image btnActionImg;
    [SerializeField] private Image actionIconImg;
    [SerializeField] private TMP_Text txtAction;

    private ILocalizationService _loc;
    private ShopItemDef _item;
    private Action<ShopItemDef> _onPreviewClicked;
    private Action<ShopItemDef> _onActionClicked;
    private Coroutine _shakeRoutine;
    private bool _listenersWired;

    public ShopItemDef BoundItem => _item;

    public void Initialize(Action<ShopItemDef> onPreviewClicked, Action<ShopItemDef> onActionClicked)
    {
      _onPreviewClicked = onPreviewClicked;
      _onActionClicked = onActionClicked;

      if (_listenersWired) return;
      _listenersWired = true;

      if (cardBtn != null)
      {
        cardBtn.onClick.AddListener(() => { if (_item != null) _onPreviewClicked?.Invoke(_item); });
      }
      if (btnAction != null)
      {
        btnAction.onClick.AddListener(() => { if (_item != null) _onActionClicked?.Invoke(_item); });
      }
    }

    public void Bind(
      ShopItemDef item,
      Sprite itemIcon,
      StyleAssets assets,
      IEconomyService economy,
      bool isPreviewing,
      ILocalizationService localization = null)
    {
      _loc = localization;
      _item = item;
      if (item == null) return;

      if (borderImg != null) borderImg.color = isPreviewing ? BorderPreview : BorderNormal;
      if (cardBgImg != null) cardBgImg.color = isPreviewing ? CardBgPreview : CardBgNormal;

      if (swatchBgImg != null)
      {
        Color bgCol = ColorHexParser.Parse(item.previewSwatchHex, new Color(0.25f, 0.55f, 0.62f, 1f));
        swatchBgImg.color = new Color(bgCol.r, bgCol.g, bgCol.b, 0.24f);
      }
      if (swatchAccentImg != null)
      {
        swatchAccentImg.color = ColorHexParser.Parse(item.previewAccentHex, Color.white);
      }
      if (swatchIconImg != null)
      {
        swatchIconImg.sprite = itemIcon;
        swatchIconImg.gameObject.SetActive(itemIcon != null);
      }

      if (txtName != null) txtName.text = _loc != null ? _loc.Get(item.nameKey) : item.nameKey;
      if (txtDesc != null) txtDesc.text = _loc != null ? _loc.Get(item.descKey) : item.descKey;

      bool isConsumable = string.Equals(item.category, ShopCategories.Consumable, StringComparison.Ordinal);
      if (isConsumable)
      {
        int maxStack = item.consumable != null && item.consumable.maxStack > 0
          ? item.consumable.maxStack
          : economy.MaxStreakFreezes;
        int owned = economy.StreakFreezes;

        if (tagRoot != null) tagRoot.SetActive(true);
        if (txtTag != null) txtTag.text = _loc != null ? _loc.Format(LocKey.ShopOwnedCount, owned, maxStack) : $"{owned}/{maxStack}";

        if (owned >= maxStack)
        {
          ApplyActionStyle(assets.BtnCream, MutedBtnColor, InkMuted, _loc != null ? _loc.Format(LocKey.ShopBtnStackFull, maxStack) : LocKey.ShopBtnStackFull, assets.IconCheck, interactable: true);
        }
        else if (economy.HasCoins(item.priceCoins))
        {
          ApplyActionStyle(assets.BtnGreen, Color.white, Color.white, _loc != null ? _loc.Format(LocKey.ShopBtnBuy, item.priceCoins) : item.priceCoins.ToString(), assets.IconCoin, interactable: true);
        }
        else
        {
          ApplyActionStyle(assets.BtnCream, MutedBtnColor, InkMuted, _loc != null ? _loc.Format(LocKey.ShopBtnLockedPrice, item.priceCoins) : item.priceCoins.ToString(), assets.IconCoin, interactable: true);
        }
        return;
      }

      bool showDay7Badge = string.Equals(item.exclusiveTag, "daily_day7", StringComparison.Ordinal) && !economy.IsOwned(item.id);
      if (tagRoot != null) tagRoot.SetActive(showDay7Badge);
      if (showDay7Badge && txtTag != null)
      {
        txtTag.text = _loc != null ? _loc.Get(LocKey.ShopExclusiveDay7) : LocKey.ShopExclusiveDay7;
      }

      bool isOwned = economy.IsOwned(item.id);
      bool isEquipped = string.Equals(economy.GetEquippedItemId(item.category), item.id, StringComparison.Ordinal);

      if (isEquipped)
      {
        ApplyActionStyle(assets.BtnAmber, Color.white, InkDark, _loc != null ? _loc.Get(LocKey.ShopBtnEquipped) : LocKey.ShopBtnEquipped, assets.IconCheck, interactable: false);
      }
      else if (isOwned)
      {
        ApplyActionStyle(assets.BtnCream, Color.white, InkDark, _loc != null ? _loc.Get(LocKey.ShopBtnEquip) : LocKey.ShopBtnEquip, null, interactable: true);
      }
      else if (economy.HasCoins(item.priceCoins))
      {
        ApplyActionStyle(assets.BtnGreen, Color.white, Color.white, _loc != null ? _loc.Format(LocKey.ShopBtnBuy, item.priceCoins) : item.priceCoins.ToString(), assets.IconCoin, interactable: true);
      }
      else
      {
        ApplyActionStyle(assets.BtnCream, MutedBtnColor, InkMuted, _loc != null ? _loc.Format(LocKey.ShopBtnLockedPrice, item.priceCoins) : item.priceCoins.ToString(), assets.IconCoin, interactable: true);
      }
    }

    private void OnDisable()
    {
      StopAllCoroutines();
      _shakeRoutine = null;
      if (cardBgImg != null) cardBgImg.rectTransform.anchoredPosition = Vector2.zero;
    }

    public void PlayShakeFeedback()
    {
      if (!gameObject.activeInHierarchy) return;
      if (_shakeRoutine != null) StopCoroutine(_shakeRoutine);
      _shakeRoutine = StartCoroutine(ShakeRoutine());
    }

    private IEnumerator ShakeRoutine()
    {
      RectTransform shakeTarget = cardBgImg != null ? cardBgImg.rectTransform : null;
      if (shakeTarget == null)
      {
        _shakeRoutine = null;
        yield break;
      }

      float dur = 0.24f;
      float elapsed = 0f;
      while (elapsed < dur)
      {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / dur);
        float offsetX = Mathf.Sin(t * Mathf.PI * 5f) * 10f * (1f - t);
        shakeTarget.anchoredPosition = new Vector2(offsetX, 0f);
        yield return null;
      }
      shakeTarget.anchoredPosition = Vector2.zero;
      _shakeRoutine = null;
    }

    private void ApplyActionStyle(Sprite sprite, Color imgColor, Color txtColor, string label, Sprite actionIcon, bool interactable)
    {
      if (btnActionImg != null)
      {
        if (sprite != null)
        {
          btnActionImg.sprite = sprite;
          btnActionImg.type = sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
          btnActionImg.pixelsPerUnitMultiplier = 1.80f;
        }
        btnActionImg.color = imgColor;
      }

      if (actionIconImg != null)
      {
        actionIconImg.gameObject.SetActive(actionIcon != null);
        if (actionIcon != null) actionIconImg.sprite = actionIcon;
      }

      if (txtAction != null)
      {
        txtAction.color = txtColor;
        txtAction.text = label;
      }

      if (btnAction != null) btnAction.interactable = interactable;
    }
  }
}
