using System;
using System.Collections;
using System.Collections.Generic;
using GheGame.Contracts.Audio;
using GheGame.Contracts.Cosmetics;
using GheGame.Contracts.Economy;
using GheGame.Contracts.Localization;
using GheGame.Contracts.Navigation;
using GheGame.Contracts.UI;
using GheGame.Game.Economy;
using GheGame.Game.Gameplay;
using GheGame.Game.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GheGame.Game.Shop
{
  [Serializable]
  public struct ShopItemIconEntry
  {
    public string itemId;
    public Sprite icon;
  }

  /// <summary>
  /// Coordinates Shop.unity: Scene-authored HUD &amp; tabs, Live 3D Stage preview,
  /// Object-Pooled ShopItemCard.prefab instances, Try-Before-You-Buy preview,
  /// and atomic Soft Currency purchases &amp; auto-equip.
  /// </summary>
  public sealed class ShopSceneController : MonoBehaviour
  {
    private static readonly string[] TabOrder =
    {
      ShopTabs.RiverTheme,
      ShopTabs.BoatSkin,
      ShopTabs.BoatProp,
      ShopTabs.VfxAndPerk
    };

    private static readonly string[] TabLabelKeys =
    {
      LocKey.ShopTabRiver,
      LocKey.ShopTabBoat,
      LocKey.ShopTabProp,
      LocKey.ShopTabVfx
    };

    private static readonly Color InkDark = new Color(0.176f, 0.129f, 0.094f, 1f);

    [Header("Scene & Stage References")]
    [SerializeField] private ShopPreviewStage3D previewStage;
    [SerializeField] private MonoBehaviour radioWheel;
    [SerializeField] private string mainMenuSceneName = SceneNames.MainMenu;

    [Header("Scene-Authored Top & Stage Controls")]
    [SerializeField] private Button btnBack;
    [SerializeField] private TMP_Text txtTitle;
    [SerializeField] private TMP_Text txtCoins;
    [SerializeField] private TMP_Text txtPreviewLabel;

    [Header("Category Tabs (Length 4)")]
    [SerializeField] private Button[] tabButtons = new Button[4];
    [SerializeField] private Image[] tabImages = new Image[4];
    [SerializeField] private TMP_Text[] tabTexts = new TMP_Text[4];

    [Header("Pooled Card Grid")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private Transform gridContent;
    [SerializeField] private ShopItemCardView cardPrefab;

    [Header("Toast Banner")]
    [SerializeField] private GameObject toastGo;
    [SerializeField] private CanvasGroup toastGroup;
    [SerializeField] private TMP_Text txtToast;

    [Header("Style Sprites & Item Icons")]
    [SerializeField] private Sprite sprBtnGreen;
    [SerializeField] private Sprite sprBtnAmber;
    [SerializeField] private Sprite sprBtnCream;
    [SerializeField] private Sprite sprIconCoin;
    [SerializeField] private Sprite sprIconCheck;
    [SerializeField] private Sprite sprIconFallback;
    [SerializeField] private ShopItemIconEntry[] itemIcons;

    private IEconomyService _economy;
    private IShopService _shop;
    private ISceneNavigator _sceneNavigator;
    private IAudioService _audio;
    private ILocalizationService _loc;
    private IModalStateRegistry _modalStates;
    private ICosmeticVisualService _cosmetics;
    private IWakeVfxService _wakeVfx;
    private ShopPresenter _presenter;
    private bool _eventsSubscribed;
    private ShopItemCardView.StyleAssets _cardAssets;

    private IRadioWheelView RadioWheelView => radioWheel as IRadioWheelView;
    private readonly Dictionary<string, Sprite> _iconMap = new Dictionary<string, Sprite>(20, StringComparer.Ordinal);
    private readonly List<ShopItemCardView> _cardPool = new List<ShopItemCardView>(8);

    private Coroutine _toastRoutine;
    private int _activeTabIndex;
    private string _previewRiverId;
    private string _previewBoatId;
    private string _previewPropId;
    private string _previewVfxId;
    private string _selectedPreviewCardId = string.Empty;

    public void InitializeServices(
      IEconomyService economy,
      IShopService shop,
      ISceneNavigator sceneNavigator,
      ShopPreviewStage3D stage,
      IAudioService audio = null,
      ILocalizationService localization = null,
      IModalStateRegistry modalStates = null,
      ICosmeticVisualService cosmetics = null,
      IWakeVfxService wakeVfx = null)
    {
      UnsubscribeEvents();
      _economy = economy;
      _shop = shop;
      _sceneNavigator = sceneNavigator;
      _audio = audio;
      _loc = localization;
      _modalStates = modalStates;
      _cosmetics = cosmetics;
      _wakeVfx = wakeVfx;
      _presenter = new ShopPresenter(economy, shop);
      if (previewStage == null && stage != null) previewStage = stage;
      RadioWheelView?.SetToastCallback((msg, duration) => ShowToast(msg, duration));
      if (isActiveAndEnabled) SubscribeEvents();
    }

    private void SubscribeEvents()
    {
      if (_eventsSubscribed) return;
      _eventsSubscribed = true;
      if (_economy != null)
      {
        _economy.OnBalanceChanged += HandleBalanceChanged;
        _economy.OnLoadoutChanged += HandleLoadoutChanged;
      }
      if (_loc != null) _loc.OnLanguageChanged += ApplyLocalization;
    }

    private void UnsubscribeEvents()
    {
      if (!_eventsSubscribed) return;
      _eventsSubscribed = false;
      if (_economy != null)
      {
        _economy.OnBalanceChanged -= HandleBalanceChanged;
        _economy.OnLoadoutChanged -= HandleLoadoutChanged;
      }
      if (_loc != null) _loc.OnLanguageChanged -= ApplyLocalization;
    }

    private void Awake()
    {
      if (radioWheel == null)
      {
        MonoBehaviour[] mbs = GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < mbs.Length; i++)
        {
          if (mbs[i] is IRadioWheelView) { radioWheel = mbs[i]; break; }
        }
      }

      _cardAssets = new ShopItemCardView.StyleAssets
      {
        BtnGreen = sprBtnGreen,
        BtnAmber = sprBtnAmber,
        BtnCream = sprBtnCream,
        IconCoin = sprIconCoin,
        IconCheck = sprIconCheck
      };

      if (itemIcons != null)
      {
        for (int i = 0; i < itemIcons.Length; i++)
        {
          if (!string.IsNullOrEmpty(itemIcons[i].itemId) && itemIcons[i].icon != null)
          {
            _iconMap[itemIcons[i].itemId] = itemIcons[i].icon;
          }
        }
      }

      if (btnBack != null) btnBack.onClick.AddListener(OnBackClicked);

      for (int i = 0; i < tabButtons.Length; i++)
      {
        if (tabButtons[i] == null) continue;
        int idx = i;
        tabButtons[i].onClick.AddListener(() => SelectTab(idx, refreshStage: true));
      }

      if (toastGo != null) toastGo.SetActive(false);

      RadioWheelView?.SetToastCallback((msg, duration) => ShowToast(msg, duration));
    }

    private void OnEnable()
    {
      SubscribeEvents();
    }

    private void OnDisable()
    {
      UnsubscribeEvents();
    }

    private void OnDestroy()
    {
      if (btnBack != null) btnBack.onClick.RemoveAllListeners();
      if (tabButtons != null)
      {
        for (int i = 0; i < tabButtons.Length; i++)
        {
          if (tabButtons[i] != null) tabButtons[i].onClick.RemoveAllListeners();
        }
      }

      // Ensure any unowned Try-Before-You-Buy Wake VFX preview never leaks into Gameplay
      if (_shop != null)
      {
        _wakeVfx?.ApplyWakeVfxSpec(_shop.GetEquippedWakeVfx());
      }
      _cosmetics?.ClearMaterialCache();
    }

    private void Start()
    {
      if (_economy == null || _shop == null) return;
      ResetPreviewToEquipped();
      SelectTab(0, refreshStage: true);
      UpdateCoinsDisplay(_economy.Coins);
      ApplyLocalization();
    }

    private void Update()
    {
      bool transitioning = _sceneNavigator != null && _sceneNavigator.IsTransitioning;
      bool modalOpen = _modalStates != null && _modalStates.IsAnyModalOpen;
      if (Input.GetKeyDown(KeyCode.Escape) && !transitioning && !modalOpen)
      {
        OnBackClicked();
      }
    }

    private void SelectTab(int tabIndex, bool refreshStage)
    {
      _activeTabIndex = Mathf.Clamp(tabIndex, 0, TabOrder.Length - 1);
      if (refreshStage)
      {
        ResetPreviewToEquipped();
      }

      for (int i = 0; i < tabButtons.Length; i++)
      {
        bool active = i == _activeTabIndex;
        if (i < tabImages.Length && tabImages[i] != null)
        {
          if (active && sprBtnGreen != null) tabImages[i].sprite = sprBtnGreen;
          else if (!active && sprBtnCream != null) tabImages[i].sprite = sprBtnCream;
          tabImages[i].type = tabImages[i].sprite != null && tabImages[i].sprite.border.sqrMagnitude > 0f
            ? Image.Type.Sliced
            : Image.Type.Simple;
          tabImages[i].pixelsPerUnitMultiplier = 1.56f;
          tabImages[i].color = active ? Color.white : new Color(0.96f, 0.92f, 0.84f, 0.96f);
        }
        if (i < tabTexts.Length && tabTexts[i] != null)
        {
          tabTexts[i].color = active ? Color.white : InkDark;
        }
      }

      if (previewStage != null)
      {
        bool onVfxTab = string.Equals(TabOrder[_activeTabIndex], ShopTabs.VfxAndPerk, StringComparison.Ordinal);
        previewStage.SetShowAmbientVfx(onVfxTab);
      }

      RebuildGridCards();
      if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
    }

    private void RebuildGridCards()
    {
      if (cardPrefab == null || gridContent == null) return;

      string tabId = TabOrder[_activeTabIndex];
      IReadOnlyList<ShopItemDef> items = _shop.GetItemsByTab(tabId);

      // Pure Object Pool: reuse instantiated ShopItemCard.prefab views across tab switches
      while (_cardPool.Count < items.Count)
      {
        ShopItemCardView card = Instantiate(cardPrefab, gridContent);
        card.name = $"ShopItemCard_{_cardPool.Count}";
        card.Initialize(OnCardPreviewClicked, OnCardActionClicked);
        _cardPool.Add(card);
      }

      for (int i = 0; i < _cardPool.Count; i++)
      {
        bool visible = i < items.Count;
        _cardPool[i].gameObject.SetActive(visible);
        if (visible)
        {
          ShopItemDef item = items[i];
          bool isPreview = string.Equals(item.id, _selectedPreviewCardId, StringComparison.Ordinal);
          Sprite icon = ResolveItemIcon(item.id);
          _cardPool[i].Bind(item, icon, _cardAssets, _economy, isPreview, _loc);
        }
      }
    }

    private Sprite ResolveItemIcon(string itemId)
    {
      if (!string.IsNullOrEmpty(itemId) && _iconMap.TryGetValue(itemId, out Sprite spr) && spr != null)
      {
        return spr;
      }
      return sprIconFallback;
    }

    private void OnCardPreviewClicked(ShopItemDef item)
    {
      if (item == null) return;
      _audio?.PlayButtonClick();

      _selectedPreviewCardId = item.id;
      switch (item.category)
      {
        case ShopCategories.RiverTheme:
          _previewRiverId = item.id;
          break;
        case ShopCategories.BoatSkin:
          _previewBoatId = item.id;
          break;
        case ShopCategories.BoatProp:
          _previewPropId = item.id;
          break;
        case ShopCategories.WakeVfx:
          _previewVfxId = item.id;
          break;
      }

      PushPreviewToStage();
      if (item.category == ShopCategories.WakeVfx && previewStage != null)
      {
        previewStage.SetShowAmbientVfx(true);
        previewStage.TriggerPreviewCelebration();
      }
      RebuildGridCards();
    }

    private void OnCardActionClicked(ShopItemDef item)
    {
      if (item == null) return;

      _selectedPreviewCardId = item.id;

      if (string.Equals(item.category, ShopCategories.Consumable, StringComparison.Ordinal))
      {
        HandleConsumablePurchase(item);
        return;
      }

      if (_economy.IsOwned(item.id))
      {
        if (_shop.TryEquip(item.id))
        {
          _audio?.PlayDock();
          ResetPreviewToEquipped();
          _selectedPreviewCardId = item.id;
          RebuildGridCards();
          ShowToast(_loc.Format(LocKey.ShopToastEquipped, _loc.Get(item.nameKey)));
          previewStage?.TriggerPreviewCelebration();
        }
        return;
      }

      PurchaseResult res = _shop.TryPurchase(item.id, autoEquipCosmetic: true);
      if (res.Status == PurchaseStatus.Success)
      {
        _audio?.PlayCoinReward(0.88f);
        HapticFeedback.MediumTap();
        ResetPreviewToEquipped();
        _selectedPreviewCardId = item.id;
        RebuildGridCards();
        ShowToast(_loc.Format(LocKey.ShopToastBought, _loc.Get(item.nameKey)));
        previewStage?.TriggerPreviewCelebration();
      }
      else if (res.Status == PurchaseStatus.InsufficientCoins)
      {
        _audio?.PlayBudgetEmpty();
        HapticFeedback.ErrorBuzz();
        ShakeCardForItem(item.id);
        ShowToast(_loc.Format(LocKey.ShopToastNeedCoins, res.MissingCoins));
      }
    }

    private void HandleConsumablePurchase(ShopItemDef item)
    {
      PurchaseResult res = _shop.TryPurchase(item.id, autoEquipCosmetic: false);
      if (res.Status == PurchaseStatus.Success)
      {
        _audio?.PlayDock();
        HapticFeedback.MediumTap();
        int maxStack = item.consumable != null && item.consumable.maxStack > 0
          ? item.consumable.maxStack
          : _economy.MaxStreakFreezes;
        ShowToast(_loc.Format(LocKey.ShopToastFreezeBought, _economy.StreakFreezes, maxStack));
        RebuildGridCards();
      }
      else if (res.Status == PurchaseStatus.StackFull)
      {
        _audio?.PlayBudgetEmpty();
        ShakeCardForItem(item.id);
        int maxStack = item.consumable != null && item.consumable.maxStack > 0
          ? item.consumable.maxStack
          : _economy.MaxStreakFreezes;
        ShowToast(_loc.Format(LocKey.ShopToastFreezeFull, maxStack));
      }
      else if (res.Status == PurchaseStatus.InsufficientCoins)
      {
        _audio?.PlayBudgetEmpty();
        HapticFeedback.ErrorBuzz();
        ShakeCardForItem(item.id);
        ShowToast(_loc.Format(LocKey.ShopToastNeedCoins, res.MissingCoins));
      }
    }

    private void ShakeCardForItem(string itemId)
    {
      for (int i = 0; i < _cardPool.Count; i++)
      {
        if (_cardPool[i].gameObject.activeSelf &&
            _cardPool[i].BoundItem != null &&
            string.Equals(_cardPool[i].BoundItem.id, itemId, StringComparison.Ordinal))
        {
          _cardPool[i].PlayShakeFeedback();
          break;
        }
      }
    }

    private void OnBackClicked()
    {
      if ((_sceneNavigator != null && _sceneNavigator.IsTransitioning)) return;
      _audio?.PlayButtonClick();
      _sceneNavigator?.TransitionToScene(mainMenuSceneName, unloadUnusedAssets: true);
    }

    private void ResetPreviewToEquipped()
    {
      _previewRiverId = _economy.EquippedRiverTheme;
      _previewBoatId = _economy.EquippedBoatSkin;
      _previewPropId = _economy.EquippedBoatProp;
      _previewVfxId = _economy.EquippedWakeVfx;
      _selectedPreviewCardId = GetEquippedIdForActiveTab();
      PushPreviewToStage();
    }

    private string GetEquippedIdForActiveTab()
    {
      switch (TabOrder[_activeTabIndex])
      {
        case ShopTabs.RiverTheme: return _economy.EquippedRiverTheme;
        case ShopTabs.BoatSkin: return _economy.EquippedBoatSkin;
        case ShopTabs.BoatProp: return _economy.EquippedBoatProp;
        case ShopTabs.VfxAndPerk: return _economy.EquippedWakeVfx;
        default: return string.Empty;
      }
    }

    private void PushPreviewToStage()
    {
      if (previewStage == null) return;
      ShopItemDef riverItem = _shop.GetItem(_previewRiverId);
      ShopItemDef boatItem = _shop.GetItem(_previewBoatId);
      ShopItemDef propItem = _shop.GetItem(_previewPropId);
      ShopItemDef vfxItem = _shop.GetItem(_previewVfxId);

      previewStage.PreviewLoadout(
        riverItem != null ? riverItem.river : _shop.GetEquippedRiverTheme(),
        _previewBoatId,
        boatItem != null ? boatItem.boat : _shop.GetEquippedBoatSkin(),
        _previewPropId,
        propItem != null ? propItem.prop : _shop.GetEquippedBoatProp(),
        vfxItem != null ? vfxItem.vfx : _shop.GetEquippedWakeVfx());

      UpdatePreviewNameLabel();
    }

    private void HandleBalanceChanged(int coins)
    {
      UpdateCoinsDisplay(coins);
      RebuildGridCards();
    }

    private void HandleLoadoutChanged()
    {
      RebuildGridCards();
    }

    private void UpdateCoinsDisplay(int coins)
    {
      if (txtCoins != null) txtCoins.text = coins.ToString("N0");
    }

    private void ApplyLocalization()
    {
      _loc.Apply(txtTitle, LocKey.ShopTitle);
      for (int i = 0; i < tabTexts.Length && i < TabLabelKeys.Length; i++)
      {
        _loc.Apply(tabTexts[i], TabLabelKeys[i]);
      }
      UpdatePreviewNameLabel();
      RebuildGridCards();
    }

    private void UpdatePreviewNameLabel()
    {
      if (txtPreviewLabel == null) return;
      ShopItemDef active = _shop.GetItem(_selectedPreviewCardId)
        ?? _shop.GetEquippedItem(ShopCategories.RiverTheme);
      string name = active != null ? _loc.Get(active.nameKey) : string.Empty;
      txtPreviewLabel.text = _loc.Format(LocKey.ShopPreviewing, name);
    }

    private void ShowToast(string message, float holdDuration = 2.0f)
    {
      if (toastGo == null || txtToast == null) return;
      txtToast.text = message ?? string.Empty;
      if (_toastRoutine != null) StopCoroutine(_toastRoutine);
      _toastRoutine = StartCoroutine(ToastRoutine(Mathf.Max(0.8f, holdDuration)));
    }

    private IEnumerator ToastRoutine(float hold)
    {
      toastGo.SetActive(true);
      if (toastGroup != null) toastGroup.alpha = 0f;

      float fadeIn = 0.16f;
      float e = 0f;
      while (e < fadeIn)
      {
        e += Time.unscaledDeltaTime;
        if (toastGroup != null) toastGroup.alpha = Mathf.Clamp01(e / fadeIn);
        yield return null;
      }
      if (toastGroup != null) toastGroup.alpha = 1f;

      e = 0f;
      while (e < hold)
      {
        e += Time.unscaledDeltaTime;
        yield return null;
      }

      float fadeOut = 0.22f;
      e = 0f;
      while (e < fadeOut)
      {
        e += Time.unscaledDeltaTime;
        if (toastGroup != null) toastGroup.alpha = 1f - Mathf.Clamp01(e / fadeOut);
        yield return null;
      }

      toastGo.SetActive(false);
      _toastRoutine = null;
    }
  }
}
