using System;
using System.Collections.Generic;
using GheGame.Contracts.Economy;
using GheGame.Game.Economy;

namespace GheGame.Game.Shop
{
  /// <summary>Pure C# presentation logic extracted from ShopSceneController.</summary>
  public sealed class ShopPresenter
  {
    private readonly IEconomyService _economy;
    private readonly IShopService _shop;

    public string PreviewRiverId { get; private set; }
    public string PreviewBoatId { get; private set; }
    public string PreviewPropId { get; private set; }
    public string PreviewVfxId { get; private set; }
    public string SelectedPreviewCardId { get; private set; } = string.Empty;

    public ShopPresenter(IEconomyService economy, IShopService shop)
    {
      _economy = economy;
      _shop = shop;
      ResetPreviewToEquipped();
    }

    public void ResetPreviewToEquipped()
    {
      PreviewRiverId = _economy != null ? _economy.EquippedRiverTheme : EconomyDefaults.RiverDefaultId;
      PreviewBoatId = _economy != null ? _economy.EquippedBoatSkin : EconomyDefaults.BoatDefaultId;
      PreviewPropId = _economy != null ? _economy.EquippedBoatProp : EconomyDefaults.PropDefaultId;
      PreviewVfxId = _economy != null ? _economy.EquippedWakeVfx : EconomyDefaults.VfxDefaultId;
      SelectedPreviewCardId = string.Empty;
    }

    public IReadOnlyList<ShopItemDef> GetItemsForTab(string tabId)
    {
      return _shop != null ? _shop.GetItemsByTab(tabId) : Array.Empty<ShopItemDef>();
    }

    public void SelectPreview(ShopItemDef item)
    {
      if (item == null) return;
      SelectedPreviewCardId = item.id;
      switch (item.category)
      {
        case ShopCategories.RiverTheme: PreviewRiverId = item.id; break;
        case ShopCategories.BoatSkin: PreviewBoatId = item.id; break;
        case ShopCategories.BoatProp: PreviewPropId = item.id; break;
        case ShopCategories.WakeVfx: PreviewVfxId = item.id; break;
      }
    }

    public bool IsOwned(string itemId) => _economy != null && _economy.IsOwned(itemId);

    public PurchaseResult TryPurchase(string itemId, bool autoEquipCosmetic = true)
    {
      return _shop != null
        ? _shop.TryPurchase(itemId, autoEquipCosmetic)
        : new PurchaseResult { Status = PurchaseStatus.InvalidOperation };
    }

    public bool TryEquip(string itemId) => _shop != null && _shop.TryEquip(itemId);
  }
}
