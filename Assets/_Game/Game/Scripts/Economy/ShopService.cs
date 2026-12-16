using System;
using System.Collections.Generic;

namespace GheGame.Game.Economy
{
  /// <summary>
  /// Data-driven Shop catalog service handling item queries, Soft Currency purchases,
  /// consumable cap enforcement, cosmetic equipping, and equipped spec resolution.
  /// </summary>
  public sealed class ShopService
  {
    private static readonly ShopItemDef[] EmptyItems = new ShopItemDef[0];

    private readonly EconomyService _economy;
    private readonly ShopCatalogConfig _catalog;
    private readonly Dictionary<string, ShopItemDef> _itemsById = new Dictionary<string, ShopItemDef>(32, StringComparer.Ordinal);
    private readonly Dictionary<string, List<ShopItemDef>> _itemsByTab = new Dictionary<string, List<ShopItemDef>>(8, StringComparer.Ordinal);

    public ShopCatalogConfig Catalog => _catalog;
    public IReadOnlyList<ShopItemDef> AllItems => _catalog.items;

    public ShopService(EconomyService economy, ShopCatalogConfig catalog)
    {
      _economy = economy ?? throw new ArgumentNullException(nameof(economy));
      _catalog = catalog != null && catalog.items != null && catalog.items.Count > 0
        ? catalog
        : BuildFallbackCatalog();
      RebuildIndexes();
    }

    public ShopService(EconomyService economy, string catalogJson)
      : this(economy, EconomyJson.Deserialize<ShopCatalogConfig>(catalogJson))
    {
    }

    public ShopItemDef GetItem(string itemId)
    {
      if (string.IsNullOrEmpty(itemId)) return null;
      return _itemsById.TryGetValue(itemId, out ShopItemDef def) ? def : null;
    }

    public IReadOnlyList<ShopItemDef> GetItemsByTab(string tabId)
    {
      if (!string.IsNullOrEmpty(tabId) && _itemsByTab.TryGetValue(tabId, out List<ShopItemDef> list))
      {
        return list;
      }
      return EmptyItems;
    }

    public bool IsEquipped(string itemId)
    {
      ShopItemDef item = GetItem(itemId);
      if (item == null || item.category == ShopCategories.Consumable) return false;
      return string.Equals(_economy.GetEquippedItemId(item.category), item.id, StringComparison.Ordinal);
    }

    public ShopItemDef GetEquippedItem(string category)
    {
      string equippedId = _economy.GetEquippedItemId(category);
      return GetItem(equippedId);
    }

    public RiverThemeSpec GetEquippedRiverTheme()
    {
      ShopItemDef item = GetEquippedItem(ShopCategories.RiverTheme) ?? GetItem(EconomyDefaults.RiverDefaultId);
      return item != null && item.river != null ? item.river : new RiverThemeSpec();
    }

    public BoatSkinSpec GetEquippedBoatSkin()
    {
      ShopItemDef item = GetEquippedItem(ShopCategories.BoatSkin) ?? GetItem(EconomyDefaults.BoatDefaultId);
      return item != null && item.boat != null ? item.boat : new BoatSkinSpec();
    }

    public BoatPropSpec GetEquippedBoatProp()
    {
      ShopItemDef item = GetEquippedItem(ShopCategories.BoatProp) ?? GetItem(EconomyDefaults.PropDefaultId);
      return item != null && item.prop != null ? item.prop : new BoatPropSpec();
    }

    public WakeVfxSpec GetEquippedWakeVfx()
    {
      ShopItemDef item = GetEquippedItem(ShopCategories.WakeVfx) ?? GetItem(EconomyDefaults.VfxDefaultId);
      return item != null && item.vfx != null ? item.vfx : new WakeVfxSpec();
    }

    /// <summary>
    /// Purchases a cosmetic or consumable item using Coins.
    /// Zero allocations during failed checks; saves atomically on success.
    /// </summary>
    public PurchaseResult TryPurchase(string itemId, bool autoEquipCosmetic = true)
    {
      ShopItemDef item = GetItem(itemId);
      if (item == null)
      {
        return new PurchaseResult { Status = PurchaseStatus.ItemNotFound, RemainingCoins = _economy.Coins };
      }

      if (string.Equals(item.category, ShopCategories.Consumable, StringComparison.Ordinal))
      {
        int maxStack = item.consumable != null && item.consumable.maxStack > 0
          ? item.consumable.maxStack
          : _economy.MaxStreakFreezes;
        int grant = item.consumable != null && item.consumable.grantAmount > 0
          ? item.consumable.grantAmount
          : 1;

        if (_economy.StreakFreezes >= maxStack)
        {
          return new PurchaseResult
          {
            Status = PurchaseStatus.StackFull,
            Item = item,
            RemainingCoins = _economy.Coins
          };
        }

        if (!_economy.HasCoins(item.priceCoins))
        {
          return new PurchaseResult
          {
            Status = PurchaseStatus.InsufficientCoins,
            Item = item,
            MissingCoins = Math.Max(0, item.priceCoins - _economy.Coins),
            RemainingCoins = _economy.Coins
          };
        }

        _economy.TrySpendCoins(item.priceCoins, saveImmediately: false);
        _economy.AddStreakFreezes(grant, out _, out _, saveImmediately: false);
        _economy.Save();

        return new PurchaseResult
        {
          Status = PurchaseStatus.Success,
          Item = item,
          CoinsSpent = item.priceCoins,
          RemainingCoins = _economy.Coins
        };
      }

      if (_economy.IsOwned(item.id))
      {
        return new PurchaseResult
        {
          Status = PurchaseStatus.AlreadyOwned,
          Item = item,
          RemainingCoins = _economy.Coins
        };
      }

      if (!_economy.HasCoins(item.priceCoins))
      {
        return new PurchaseResult
        {
          Status = PurchaseStatus.InsufficientCoins,
          Item = item,
          MissingCoins = Math.Max(0, item.priceCoins - _economy.Coins),
          RemainingCoins = _economy.Coins
        };
      }

      _economy.TrySpendCoins(item.priceCoins, saveImmediately: false);
      _economy.GrantItem(item.id, saveImmediately: false);
      if (autoEquipCosmetic)
      {
        _economy.TryEquip(item.category, item.id, saveImmediately: true);
      }
      else
      {
        _economy.Save();
      }

      return new PurchaseResult
      {
        Status = PurchaseStatus.Success,
        Item = item,
        CoinsSpent = item.priceCoins,
        RemainingCoins = _economy.Coins
      };
    }

    public bool TryEquip(string itemId)
    {
      ShopItemDef item = GetItem(itemId);
      if (item == null || item.category == ShopCategories.Consumable) return false;
      return _economy.TryEquip(item.category, item.id, saveImmediately: true);
    }

    public bool CanAffordAnyUnownedCosmetic()
    {
      int balance = _economy.Coins;
      for (int i = 0; i < _catalog.items.Count; i++)
      {
        ShopItemDef item = _catalog.items[i];
        if (item == null || item.category == ShopCategories.Consumable || item.isDefault) continue;
        if (!_economy.IsOwned(item.id) && balance >= item.priceCoins)
        {
          return true;
        }
      }
      return false;
    }

    private void RebuildIndexes()
    {
      _itemsById.Clear();
      _itemsByTab.Clear();
      if (_catalog.items == null) return;

      for (int i = 0; i < _catalog.items.Count; i++)
      {
        ShopItemDef item = _catalog.items[i];
        if (item == null || string.IsNullOrEmpty(item.id)) continue;

        _itemsById[item.id] = item;
        string tab = item.tab ?? string.Empty;
        if (!_itemsByTab.TryGetValue(tab, out List<ShopItemDef> tabList))
        {
          tabList = new List<ShopItemDef>(6);
          _itemsByTab[tab] = tabList;
        }
        tabList.Add(item);
      }
    }

    public static ShopCatalogConfig BuildFallbackCatalog()
    {
      return new ShopCatalogConfig
      {
        schemaVersion = 1,
        tabs = new List<string>
        {
          ShopTabs.RiverTheme,
          ShopTabs.BoatSkin,
          ShopTabs.BoatProp,
          ShopTabs.VfxAndPerk
        },
        items = new List<ShopItemDef>
        {
          new ShopItemDef
          {
            id = EconomyDefaults.RiverDefaultId, tab = ShopTabs.RiverTheme, category = ShopCategories.RiverTheme,
            nameKey = "shop.item.river_default.name", descKey = "shop.item.river_default.desc",
            priceCoins = 0, isDefault = true, river = new RiverThemeSpec()
          },
          new ShopItemDef
          {
            id = "river_sunset", tab = ShopTabs.RiverTheme, category = ShopCategories.RiverTheme,
            nameKey = "shop.item.river_sunset.name", descKey = "shop.item.river_sunset.desc",
            priceCoins = 450,
            river = new RiverThemeSpec
            {
              highDeepHex = "#59206B", highShallowHex = "#AD3B6E", lowDeepHex = "#8F2D5C",
              lowShallowHex = "#E3685B", sandBedHex = "#F0AC7D", rippleHex = "#FFE07D",
              sparkleHex = "#FFF5BA", shadowTintHex = "#6E3E69", shoalBaseHex = "#E88F6B",
              shoalShadowHex = "#B35642", bankSandBaseHex = "#F5A472", bankSandShadowHex = "#BF604A",
              lightColorHex = "#FFD2A6", cameraBgHex = "#59206B"
            }
          },
          new ShopItemDef
          {
            id = EconomyDefaults.BoatDefaultId, tab = ShopTabs.BoatSkin, category = ShopCategories.BoatSkin,
            nameKey = "shop.item.boat_default.name", descKey = "shop.item.boat_default.desc",
            priceCoins = 0, isDefault = true, boat = new BoatSkinSpec()
          },
          new ShopItemDef
          {
            id = EconomyDefaults.PropDefaultId, tab = ShopTabs.BoatProp, category = ShopCategories.BoatProp,
            nameKey = "shop.item.prop_fruit_default.name", descKey = "shop.item.prop_fruit_default.desc",
            priceCoins = 0, isDefault = true, prop = new BoatPropSpec()
          },
          new ShopItemDef
          {
            id = EconomyDefaults.LotusPropItemId, tab = ShopTabs.BoatProp, category = ShopCategories.BoatProp,
            nameKey = "shop.item.prop_lotus.name", descKey = "shop.item.prop_lotus.desc",
            priceCoins = 500, exclusiveTag = "daily_day7",
            prop = new BoatPropSpec { propKey = "Pole_Lotus", attachTarget = "both" }
          },
          new ShopItemDef
          {
            id = EconomyDefaults.VfxDefaultId, tab = ShopTabs.VfxAndPerk, category = ShopCategories.WakeVfx,
            nameKey = "shop.item.vfx_default.name", descKey = "shop.item.vfx_default.desc",
            priceCoins = 0, isDefault = true, vfx = new WakeVfxSpec()
          },
          new ShopItemDef
          {
            id = EconomyDefaults.StreakFreezeItemId, tab = ShopTabs.VfxAndPerk, category = ShopCategories.Consumable,
            nameKey = "shop.item.perk_streak_freeze.name", descKey = "shop.item.perk_streak_freeze.desc",
            priceCoins = 100,
            consumable = new ConsumableSpec { consumableKind = "streak_freeze", maxStack = 3, grantAmount = 1 }
          }
        }
      };
    }
  }
}
